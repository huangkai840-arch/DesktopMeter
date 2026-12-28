using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using Forms=System.Windows.Forms;

namespace HardwarePanel
{
    // Read-only, per-process present statistics on the foreground window's display.
    // x64 layouts from Windows SDK d3dkmthk.h (D3DKMT_QUERYSTATISTICS).
    internal sealed class FrameMeter
    {
        [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
        struct Adapter
        {
            [MarshalAs(UnmanagedType.ByValTStr,SizeConst=32)] public string Name;
            public uint Handle,Low,High,Source;
        }
        [StructLayout(LayoutKind.Explicit,Size=0x328)]
        struct Query
        {
            [FieldOffset(0)] public int Type;
            [FieldOffset(4)] public uint Low;
            [FieldOffset(8)] public uint High;
            [FieldOffset(16)] public IntPtr Process;
            [FieldOffset(24)] public uint Frames;
            [FieldOffset(32)] public uint Queued;
            [FieldOffset(0x320)] public uint Source;
        }
        [DllImport("gdi32.dll")] static extern int D3DKMTOpenAdapterFromGdiDisplayName(ref Adapter adapter);
        [DllImport("gdi32.dll")] static extern int D3DKMTQueryStatistics(ref Query query);
        [DllImport("gdi32.dll")] static extern int D3DKMTCloseAdapter(ref uint handle);
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hwnd,out int pid);
        [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(uint access,bool inherit,int id);
        [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr handle);
        static readonly int self=Process.GetCurrentProcess().Id;
        internal static bool Count(int id,string display,out uint frames,out uint queued)
        {
            frames=queued=0;
            var adapter=new Adapter{Name=display};
            IntPtr proc=OpenProcess(0x0400,false,id);
            if(proc==IntPtr.Zero)return false;
            try
            {
                if(D3DKMTOpenAdapterFromGdiDisplayName(ref adapter)!=0)return false;
                try
                {
                    var q=new Query{Type=8,Low=adapter.Low,High=adapter.High,Process=proc,Source=adapter.Source};
                    if(D3DKMTQueryStatistics(ref q)!=0)return false;
                    frames=q.Frames;queued=q.Queued;return true;
                }
                finally{D3DKMTCloseAdapter(ref adapter.Handle);}
            }
            finally{CloseHandle(proc);}
        }

        int pid;
        string device,name;
        long at;
        uint count;
        internal void Reset(){pid=0;at=0;name=null;}
        internal FrameSample Observe(int id,string display,string app,long now,uint value)
        {
            long dt=now-at,delta=(long)value-count;
            var s=new FrameSample{Name=app,Status="采样中"};
            if(id==pid && device==display && dt>=400 && dt<3500)
            {
                if(delta>0 && delta*1000.0/dt<=4000)
                {
                    s.Fps=delta*1000.0/dt;s.Ms=(double)dt/delta;s.Status="渲染中";
                }
                else s.Status="无帧数据";
            }
            pid=id;device=display;name=app;at=now;count=value;
            return s;
        }
        internal FrameSample Read()
        {
            try
            {
                var window=GetForegroundWindow();
                int id;GetWindowThreadProcessId(window,out id);
                if(id>0 && id!=self)
                {
                    string app=name;
                    if(pid!=id)using(var p=Process.GetProcessById(id))app=p.ProcessName;
                    string screen=Forms.Screen.FromHandle(window).DeviceName.TrimEnd('\0');
                    uint value,queued;
                    if(Count(id,screen,out value,out queued))
                        return Observe(id,screen,app,(long)Native.GetTickCount64(),value);
                    Reset();return new FrameSample{Name=app,Status="无法读取"};
                }
            }catch(Exception){}
            Reset();return new FrameSample{Status="等待前台"};
        }
    }
    internal sealed class FrameSample
    {
        internal double? Fps,Ms;
        internal string Name="",Status="等待前台";
    }
}
