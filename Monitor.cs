using System;
using System.Runtime.InteropServices;

[assembly: DefaultDllImportSearchPaths(DllImportSearchPath.System32)]

namespace HardwarePanel
{
    internal sealed class Monitor : IDisposable
    {
        readonly Machine machine;
        readonly Nvidia nvidia = new Nvidia();
        readonly BoardSensors board;
        readonly SensorSources sources;
        readonly Preferences prefs;
        IntPtr query,counter;
        ulong prevIdle,prevKernel,prevUser;
        internal Monitor(Machine m,Preferences options=null,bool loadOnly=false)
        {
            machine=m;prefs=options;
            if(!loadOnly){board=new BoardSensors(m);sources=new SensorSources(m);}
            try
            {
                if(Native.PdhOpenQuery(null,IntPtr.Zero,out query)==0 &&
                    Native.PdhAddEnglishCounter(query,@"\Processor Information(_Total)\% Processor Performance",IntPtr.Zero,out counter)==0)
                    Native.PdhCollectQueryData(query);
            } catch { }
            Native.GetSystemTimes(out prevIdle,out prevKernel,out prevUser);

        }

        void Cpu(Sample s)
        {
            ulong idle,kernel,user;
            if(Native.GetSystemTimes(out idle,out kernel,out user))
            {
                if(kernel>=prevKernel && user>=prevUser && idle>=prevIdle)
                {
                    ulong total=kernel-prevKernel+user-prevUser;
                    if(total>0 && prevKernel>0)s.CpuLoad=Math.Max(0.0,100.0*(1.0-(double)(idle-prevIdle)/total));
                }
                prevIdle=idle;prevKernel=kernel;prevUser=user;
            }
            if(counter==IntPtr.Zero || machine.BaseHz<=0)return;
            Native.CounterValue val;
            if(Native.PdhCollectQueryData(query)==0 && Native.PdhGetFormattedCounterValue(counter,0x8200,IntPtr.Zero,out val)==0 &&
                val.Status<=1 && val.Value>0 && val.Value<600)
                s.CpuGHz=machine.BaseHz * val.Value/100000.0;
        }
        internal Sample Read(DisplaySlot screen=null)
        {
            var s = new Sample {Time=DateTime.Now,Millis=(long)Native.GetTickCount64()};
            try {Cpu(s);} catch { }
            var mem = new Native.Memory { Size=(uint)Marshal.SizeOf(typeof(Native.Memory)) };
            if(Native.GlobalMemoryStatusEx(ref mem) && mem.Total>0 && mem.Total>=mem.Avail)
            {
                s.RamTotal=mem.Total/Native.GiB;
                s.RamUsed=(mem.Total-mem.Avail)/Native.GiB;
            }
            Displays.ReadMode(s,screen);
            if(sources==null)return s;
            nvidia.ReadInto(s);
            try {board.ReadInto(s,prefs==null||!prefs.Efficient||prefs.Details?0:(prefs.OnBattery||prefs.Quiet?7700:3700));} catch {s.EcStatus="机械革命传感器暂不可用";}
            sources.Apply(s,prefs);

            return s;
        }
        public void Dispose()
        {
            if(query!=IntPtr.Zero)Native.PdhCloseQuery(query);
            if(sources!=null)sources.Dispose();
            if(board!=null)board.Dispose();
            nvidia.Dispose();
        }
    }
}

