using System;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Win32;
using Microsoft.Win32.SafeHandles;

namespace HardwarePanel
{
    internal sealed class Sample
    {
        internal DateTime Time;
        internal long Millis;

        internal double? CpuTemp, GpuTemp, CpuRpm, GpuRpm, CpuLoad, GpuLoad, CpuGHz, GpuMHz,
            Watts, RamUsed, RamTotal, VramUsed, VramTotal;
        internal int Width, Height, Hz;
        internal string Display="主屏";
        internal bool EcGpu,OnAC,Charging,Gap;
        internal int Battery=-1;
        internal double? Down,Up;
        internal double? Value(int mode, bool cpu)
        {
            if (mode == 1) return cpu ? CpuRpm : GpuRpm;
            if (mode == 2) return cpu ? CpuLoad : GpuLoad;
            return cpu ? CpuTemp : GpuTemp;
        }
        internal SensorMap Sensors;
        internal double? NvidiaFan;
        internal string EcStatus = "等待读取", GpuStatus = "等待读取", Card, Driver;
        internal double? RamPct { get { return RamTotal > 0 ? 100 * RamUsed / RamTotal : null; } }
        internal double? VramPct { get { return VramTotal > 0 ? 100 * VramUsed / VramTotal : null; } }
    }

    internal class Machine
    {
        internal readonly string Oem, Board, Model, Processor, BoardMaker;
        internal string Mainboard
        {
            get
            {
                string brand=string.IsNullOrWhiteSpace(BoardMaker)?Oem:BoardMaker;
                string board=Regex.IsMatch(Board,@"^(?:Default string|To be filled by O\.E\.M\.|Base Board Product Name|Not Applicable|Unknown)?$",RegexOptions.IgnoreCase)?Model:Board;
                string label=(brand+"  "+board).Trim();
                return label.Length==0?"未报告主板型号":label;
            }
        }
        internal readonly double BaseHz;
        internal bool Matched { get { return Oem == "MECHREVO" && Board == "GM7MG7M"; } }
        static string Get(string key, string field, string fallback)
        {
            try { return (Convert.ToString(Registry.GetValue(@"HKEY_LOCAL_MACHINE\" + key,field,fallback))??"").Trim(); }
            catch { return fallback; }
        }
        internal Machine()
        {
            const string bios = @"HARDWARE\DESCRIPTION\System\BIOS", cpu = @"HARDWARE\DESCRIPTION\System\CentralProcessor\0";
            Oem = Get(bios,"SystemManufacturer","");
            BoardMaker = Get(bios,"BaseBoardManufacturer","");
            Board = Get(bios,"BaseBoardProduct","");
            Model = Get(bios,"SystemProductName",Board);
            string raw = Get(cpu,"ProcessorNameString","处理器").Split('@')[0].Replace("(R)","").Replace("(TM)","").Replace(" CPU","").Trim();
            Processor = Regex.Replace(raw,@"\s+"," ");
            int frequency;
            if(int.TryParse(Get(cpu,"~MHz",""),out frequency)) BaseHz = frequency;
        }
    }

    internal static class Native
    {
        internal const double GiB=1073741824.0;
        [DllImport("kernel32.dll")] internal static extern bool GetSystemTimes(out ulong idle,out ulong kernel,out ulong user);
        [DllImport("kernel32.dll")] internal static extern ulong GetTickCount64();
        [StructLayout(LayoutKind.Sequential)]
        internal struct Memory { public uint Size,Load; public ulong Total,Avail,TotalPage,AvailPage,TotalVirt,AvailVirt,AvailEx; }
        [DllImport("kernel32.dll")] internal static extern bool GlobalMemoryStatusEx(ref Memory m);
        // DEVMODEW. Current primary display mode in physical pixels, even under DPI scaling.
        [StructLayout(LayoutKind.Explicit,Size=220)]
        internal struct Mode
        {
            [FieldOffset(68)] public ushort Size;
            [FieldOffset(172)] public int Width;
            [FieldOffset(176)] public int Height;
            [FieldOffset(184)] public int Frequency;
        }
        [DllImport("user32.dll",CharSet=CharSet.Unicode)]
        internal static extern bool EnumDisplaySettings(string device,int mode,ref Mode dm);
        [DllImport("pdh.dll", CharSet=CharSet.Unicode)] internal static extern uint PdhOpenQuery(string data,IntPtr user,out IntPtr query);
        [DllImport("pdh.dll", CharSet=CharSet.Unicode)] internal static extern uint PdhAddEnglishCounter(IntPtr query,string path,IntPtr user,out IntPtr counter);
        [DllImport("pdh.dll")] internal static extern uint PdhCollectQueryData(IntPtr query);
        [DllImport("pdh.dll")] internal static extern uint PdhGetFormattedCounterValue(IntPtr counter,uint format,IntPtr type,out CounterValue value);
        [DllImport("pdh.dll")] internal static extern uint PdhCloseQuery(IntPtr query);
        [StructLayout(LayoutKind.Explicit)]
        internal struct CounterValue { [FieldOffset(0)]public uint Status; [FieldOffset(8)]public double Value; }
    }

    // Only the sensor registers used on the verified GM7MG7M board are readable here.
    // No driver deployment, generic register access UI, or EC write operations.
    internal sealed class BoardSensors : IDisposable
    {
        const int BufferSize = 4*1024*1024;
        const uint EcRead = 0x9c40a488;
        // Both tachometers are big-endian on this firmware. 0x046b stays constant
        // on GM7MG7M and must not be used as the low byte of the GPU tachometer.
        const int CpuSensor=0x043e, GpuSensor=0x044f, CpuHi=0x0464, CpuLo=0x0465, GpuHi=0x046c, GpuLo=0x046d;
        readonly bool supported;
        readonly byte[] block;
        GCHandle pin;
        IntPtr memory;
        internal BoardSensors(Machine machine)
        {
            supported=machine.Matched;
            if(!supported)return;
            block=new byte[BufferSize];
            pin=GCHandle.Alloc(block,GCHandleType.Pinned);
            memory=pin.AddrOfPinnedObject();
        }
        [DllImport("kernel32.dll",SetLastError=true,CharSet=CharSet.Unicode)]
        static extern SafeFileHandle CreateFile(string name,uint access,uint share,IntPtr sec,uint open,uint flags,IntPtr template);
        [DllImport("kernel32.dll",SetLastError=true)]
        static extern bool DeviceIoControl(SafeFileHandle device,uint op,IntPtr input,int nInput,IntPtr output,int nOutput,out uint returned,IntPtr overlapped);
        int? Read(SafeFileHandle h,int reg)
        {
            Marshal.WriteInt32(memory,reg);
            uint size;
            if (!DeviceIoControl(h,EcRead,memory,BufferSize,memory,BufferSize,out size,IntPtr.Zero) || size==0) return null;
            return block[0];
        }
        internal static double? Rpm(int? hi,int? lo)
        {
            if(!hi.HasValue || !lo.HasValue)return null;
            int rpm=hi.Value*256+lo.Value;
            return rpm==0 || (rpm>=100 && rpm<=12000) ? (double?)rpm : null;
        }
        double? Tachometer(SafeFileHandle h,int high,int low)
        {
            int? a=Read(h,high),b=Read(h,low);
            if(!a.HasValue || !b.HasValue)return null;
            // If the fan crossed a 256 RPM boundary between the two reads,
            // take a fresh low byte from the new range.
            int? again=Read(h,high);
            if(again!=a)b=Read(h,low);
            return Rpm(again,b);
        }
        double? previousCpu,previousGpu;
        long lastFan;
        internal void ReadInto(Sample s,int fanInterval=0)
        {
            if(!supported){s.EcStatus="";return;}
            // The OEM handle requires both access flags even for its read-only sensor request.
            using(var h=CreateFile(@"\\.\ACPIDriver",0xC0000000,3,IntPtr.Zero,3,0,IntPtr.Zero))
            {
                if(h.IsInvalid)
                {
                    previousCpu=previousGpu=null;
                    int code=Marshal.GetLastWin32Error();
                    s.EcStatus=code==5?"传感器访问被拒绝，请检查控制台驱动":"未连接机械革命控制台驱动（"+code+"）";
                    return;
                }
                int? cpu=Read(h,CpuSensor);
                if(cpu>0 && cpu<=125)s.CpuTemp=cpu;
                if(!s.GpuTemp.HasValue)
                {
                    int? gpu=Read(h,GpuSensor);
                    if(gpu>0 && gpu<=125){s.GpuTemp=gpu;s.EcGpu=true;}
                }
                // Never reuse temperature data. Poll fan tachometers less often in economy mode.
                if(fanInterval>0 && previousCpu.HasValue && previousGpu.HasValue &&
                    s.Millis>=lastFan && s.Millis-lastFan<fanInterval && s.CpuTemp.HasValue){
                    s.CpuRpm=previousCpu;s.GpuRpm=previousGpu;
                }else{
                    previousCpu=s.CpuRpm=Tachometer(h,CpuHi,CpuLo);
                    previousGpu=s.GpuRpm=Tachometer(h,GpuHi,GpuLo);
                    lastFan=s.Millis;
                }
                if(!s.CpuTemp.HasValue && s.CpuRpm==0 && s.GpuRpm==0) s.CpuRpm=s.GpuRpm=null;
                s.EcStatus=s.CpuTemp.HasValue && s.CpuRpm.HasValue && s.GpuRpm.HasValue ?
                    "机械革命 EC  ·  已连接":"部分传感器未返回有效读数";
            }
        }
        public void Dispose(){ if(pin.IsAllocated)pin.Free(); }
    }

    internal sealed class Nvidia : IDisposable
    {
        [StructLayout(LayoutKind.Sequential)] struct Util { internal uint Gpu, Memory; }
        [StructLayout(LayoutKind.Sequential)] struct Memory { internal ulong Total, Free, Used; }
        const string Lib="nvml.dll";
        [DllImport(Lib)] static extern int nvmlInit_v2();
        [DllImport(Lib)] static extern int nvmlShutdown();
        [DllImport(Lib)] static extern int nvmlDeviceGetHandleByIndex_v2(uint index,out IntPtr handle);
        [DllImport(Lib)] static extern int nvmlDeviceGetName(IntPtr d,StringBuilder name,uint len);
        [DllImport(Lib)] static extern int nvmlSystemGetDriverVersion(StringBuilder version,uint len);
        [DllImport(Lib)] static extern int nvmlDeviceGetTemperature(IntPtr d,uint sensor,out uint temp);
        [DllImport(Lib)] static extern int nvmlDeviceGetUtilizationRates(IntPtr d,out Util rates);
        [DllImport(Lib)] static extern int nvmlDeviceGetMemoryInfo(IntPtr d,out Memory memory);
        [DllImport(Lib)] static extern int nvmlDeviceGetClockInfo(IntPtr d,uint domain,out uint clock);
        [DllImport(Lib)] static extern int nvmlDeviceGetPowerUsage(IntPtr d,out uint milliwatts);
        [StructLayout(LayoutKind.Sequential)] struct FanInfo { internal uint Version,Index,Speed; }
        [DllImport(Lib)] static extern int nvmlDeviceGetFanSpeedRPM(IntPtr d,ref FanInfo fan);
        bool rpmApi=true;
        IntPtr device;
        bool active;
        long nextAttempt;
        string name="独立显卡",driver="—";
        void Connect()
        {
            if(!active)active=nvmlInit_v2()==0;
            if(!active || nvmlDeviceGetHandleByIndex_v2(0,out device)!=0){device=IntPtr.Zero;return;}
            var b=new StringBuilder(128);
            if(nvmlDeviceGetName(device,b,128)==0)name=b.ToString();
            b.Length=0;
            if(nvmlSystemGetDriverVersion(b,128)==0)driver=b.ToString();
        }
        internal void ReadInto(Sample s)
        {
            try
            {
                if(device==IntPtr.Zero && s.Millis>=nextAttempt){nextAttempt=s.Millis+15000; Connect();}
                if(device!=IntPtr.Zero)
                {
                    uint v; Memory m; Util u;
                    if(nvmlDeviceGetTemperature(device,0,out v)==0 && v>0 && v<130) s.GpuTemp=v;
                    if(nvmlDeviceGetUtilizationRates(device,out u)==0 && u.Gpu<=100) s.GpuLoad=u.Gpu;
                    if(nvmlDeviceGetMemoryInfo(device,out m)==0 && m.Total>0 && m.Used<=m.Total)
                    {s.VramTotal=m.Total/Native.GiB;s.VramUsed=m.Used/Native.GiB;}
                    if(nvmlDeviceGetClockInfo(device,0,out v)==0 && v<20000)s.GpuMHz=v;
                    if(nvmlDeviceGetPowerUsage(device,out v)==0 && v<2000000)s.Watts=v/1000.0;
                    if(rpmApi)
                    {
                        try
                        {
                            var fan=new FanInfo{Version=0x0100000c,Index=0};
                            if(nvmlDeviceGetFanSpeedRPM(device,ref fan)==0 && fan.Speed<=20000)s.NvidiaFan=fan.Speed;
                        }catch(EntryPointNotFoundException){rpmApi=false;}
                    }
                    if(!s.GpuTemp.HasValue && !s.GpuLoad.HasValue && !s.VramUsed.HasValue)Dispose();
                }
            }
            catch { Dispose(); }
            s.Card=device==IntPtr.Zero?"显卡":name; s.Driver=driver;
            s.GpuStatus=device!=IntPtr.Zero?"NVIDIA NVML  ·  "+driver:"";
        }
        public void Dispose()
        {
            if(active){try{nvmlShutdown();}catch{}}
            device=IntPtr.Zero;active=false;
        }
    }
}

