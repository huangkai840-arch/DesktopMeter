using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using Microsoft.Win32;

namespace HardwarePanel
{
    internal sealed class VisualPolicy
    {
        internal int Kind;
        internal bool Animate,Contrast;
        internal string Reason="";
        internal static VisualPolicy Plan(Preferences p,bool support,bool systemClear,bool contrast,bool reduce)
        {
            var mode=new VisualPolicy{Kind=p.Style,Contrast=contrast};
            if(contrast){mode.Kind=0;mode.Reason="高对比度模式，使用纯色背景";}
            else if(p.OnBattery){mode.Kind=0;mode.Reason="电池供电，暂用极简效果与节能采样";}
            else if(p.Profile==1){mode.Kind=0;mode.Reason="游戏方案，暂时关闭视觉特效";}
            else if(p.Style==2){
                if(p.Opacity==0){mode.Kind=0;mode.Reason="背景完全透明，已暂停模糊";}
                else if(!support){mode.Kind=1;mode.Reason="系统不支持毛玻璃，使用轻盈玻璃";}
                else if(!systemClear){mode.Kind=1;mode.Reason="开启 Windows 透明效果后可用";}
            }
            mode.Animate=mode.Kind!=0 && p.Motion && !reduce;
            return mode;
        }
        [StructLayout(LayoutKind.Sequential)]
        struct SystemPower
        {
            public byte AC,Flags,Percent,Saver;
            public uint Remaining,Full;
        }
        [DllImport("kernel32.dll")]static extern bool GetSystemPowerStatus(out SystemPower p);
        internal static void ReadPower(Sample s){
            SystemPower power;
            if(!GetSystemPowerStatus(out power))return;
            s.OnAC=power.AC==1;
            if(power.Percent<=100&&(power.Flags&128)==0)s.Battery=power.Percent;
            s.Charging=power.Flags!=255&&(power.Flags&8)!=0;
        }
        internal static bool Saving(){
            SystemPower power;
            return GetSystemPowerStatus(out power)&&(power.AC==0||power.Saver==1);
        }
        internal static bool Transparency(){
            try{
                object key=Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize","EnableTransparency",1);
                return Convert.ToInt32(key)==1;
            }catch{return false;}
        }
    }

    // Attach the optional effect to the existing window. No auxiliary surface,
    // position hooks, screenshots or continuous rendering are needed.
    internal sealed class Backdrop : IDisposable
    {
        const int AccentPolicy=19, Acrylic=4;
        [StructLayout(LayoutKind.Sequential)]
        struct Accent { internal int Kind,Flags; internal uint Color; internal int Animation; }
        [StructLayout(LayoutKind.Sequential)]
        struct AttributeData { internal int Key; internal IntPtr Pointer; internal UIntPtr Size; }

        [DllImport("user32.dll")]
        static extern int SetWindowCompositionAttribute(IntPtr hwnd,ref AttributeData data);
        [DllImport("dwmapi.dll")]
        static extern int DwmIsCompositionEnabled(out bool enabled);

        HwndSource host;
        internal bool Active { get { return host!=null&&!host.IsDisposed; } }
        internal static bool Supported{
            get{
                try{
                    bool enabled;
                    return Environment.OSVersion.Version.Build>=22621 && !System.Windows.Forms.SystemInformation.TerminalServerSession &&
                        DwmIsCompositionEnabled(out enabled)==0 && enabled;
                }catch{return false;}
            }
        }
        static bool Apply(IntPtr window,bool enable)
        {
            // Use a dark tint for legibility even over bright windows.
            var accent=enable ? new Accent{Kind=Acrylic,Flags=2,Color=0x301e1210} : new Accent();
            int size=Marshal.SizeOf(typeof(Accent));
            var data=new AttributeData{Key=AccentPolicy,Size=(UIntPtr)size,Pointer=Marshal.AllocHGlobal(size)};
            try{
                Marshal.StructureToPtr(accent,data.Pointer,false);
                return SetWindowCompositionAttribute(window,ref data)!=0;
            }catch(EntryPointNotFoundException){return false;}
            catch(DllNotFoundException){return false;}
            finally{Marshal.FreeHGlobal(data.Pointer);}
        }
        internal bool Enable(Window owner)
        {
            if(Active)return true;
            var source=PresentationSource.FromVisual(owner) as HwndSource;
            if(source==null||source.IsDisposed||!Supported||!Apply(source.Handle,true))return false;
            host=source;
            return true;
        }
        public void Dispose()
        {
            if(Active)Apply(host.Handle,false);
            host=null;
        }
    }
}
