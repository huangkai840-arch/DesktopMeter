using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Management;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace HardwarePanel
{
    // Only numeric readings enter the export buffer. No device paths,
    // application names, sensor maps, or references to live samples.
    internal sealed class DashboardLog
    {
        internal readonly List<Sample> Rows=new List<Sample>();
        internal void Trim(long now)
        {
            int n=0;
            while(n<Rows.Count&&(now<Rows[n].Millis||now-Rows[n].Millis>900000))n++;
            if(n>0)Rows.RemoveRange(0,n);
        }
        internal void Add(Sample s,NetFrame net)
        {
            Trim(s.Millis);
            var p=Rows.Count==0?null:Rows[Rows.Count-1];
            if(p!=null && p.Millis>=s.Millis)return;
            bool fresh=net!=null&&!net.Gap&&Math.Abs(net.Millis-s.Millis)<=2500;
            var row=new Sample{Time=s.Time,Millis=s.Millis,Gap=p!=null&&s.Millis-p.Millis>6500,
                CpuTemp=s.CpuTemp,GpuTemp=s.GpuTemp,CpuRpm=s.CpuRpm,GpuRpm=s.GpuRpm,
                CpuLoad=s.CpuLoad,GpuLoad=s.GpuLoad,CpuGHz=s.CpuGHz,GpuMHz=s.GpuMHz,Watts=s.Watts,
                RamTotal=s.RamTotal,RamUsed=s.RamUsed,VramUsed=s.VramUsed,VramTotal=s.VramTotal,
                Hz=s.Hz,Width=s.Width,Height=s.Height,Down=fresh?net.Down:null,Up=fresh?net.Up:null};
            VisualPolicy.ReadPower(row);
            Rows.Add(row);
            if(Rows.Count>500)Rows.RemoveAt(0);
        }
    }

    internal sealed class Volume
    {
        internal string Letter;
        internal double Total, Free;
        internal double UsedPercent { get { return 100.0 * (Total - Free) / Total; } }
    }

    internal sealed class Inventory
    {
        internal readonly string Bios,WindowsName;
        internal readonly int Logical = Environment.ProcessorCount;
        internal string CoreCount, Memory;
        internal readonly string SystemVolume = Path.GetPathRoot(Environment.SystemDirectory).Substring(0,2);
        static string Get(string key, string field, string fallback)
        {
            try { return (Convert.ToString(Registry.GetValue(@"HKEY_LOCAL_MACHINE\" + key,field,fallback))??"").Trim(); }
            catch { return fallback; }
        }
        internal Inventory()
        {
            const string bios = @"HARDWARE\DESCRIPTION\System\BIOS", win = @"SOFTWARE\Microsoft\Windows NT\CurrentVersion";
            Bios = Get(bios,"BIOSVersion","—");
            int build;
            int.TryParse(Get(win,"CurrentBuildNumber",""),out build);
            WindowsName = (build>=22000?"Windows 11":build>=10240?"Windows 10":"Windows") + "  " + Get(win,"DisplayVersion","") + "  ·  " + build;
            int cores = CountCores();
            CoreCount = (cores>0?cores+L.T(" 核心  /  "):"")+Logical+L.T(" 线程");
            ulong installed;
            Memory = GetPhysicallyInstalledSystemMemory(out installed) ?
                (installed / 1048576.0).ToString("0.#") + " GB" : "—";
        }

        // Optional inventory. Sensor sampling does not depend on the WMI service.
        internal void ReadSpecs()
        {
            try
            {
                int cores = 0;
                using(var search = new ManagementObjectSearcher("SELECT NumberOfCores FROM Win32_Processor"))
                using(var items = search.Get())
                foreach(ManagementObject o in items) using(o) cores += Convert.ToInt32(o["NumberOfCores"]);
                if(cores>0) CoreCount = cores + L.T(" 核心  /  ") + Logical + L.T(" 线程");
            } catch { }
            try
            {
                int n=0, mhz=0, type=0; double gb=0;
                using(var search = new ManagementObjectSearcher("SELECT Capacity, ConfiguredClockSpeed, SMBIOSMemoryType FROM Win32_PhysicalMemory"))
                using(var items = search.Get())
                foreach(ManagementObject o in items) using(o)
                {
                    n++; gb += Convert.ToDouble(o["Capacity"])/Native.GiB;
                    mhz=Convert.ToInt32(o["ConfiguredClockSpeed"]); type=Convert.ToInt32(o["SMBIOSMemoryType"]);
                }
                string name = type==26?"DDR4":type==34?"DDR5":type==24?"DDR3":type==30?"LPDDR4":type==35?"LPDDR5":"";
                if(n>0 && gb>0) Memory = gb.ToString("0.#")+" GB  ·  "+name+(mhz>0?" "+mhz+" MT/s":"")+"  ·  "+n+L.T(" 条");
            } catch { }
        }
        internal static List<Volume> ReadVolumes()
        {
            var result = new List<Volume>();
            try
            {
                foreach(var disk in DriveInfo.GetDrives())
                try
                {
                    if(disk.DriveType!=DriveType.Fixed || !disk.IsReady) continue;
                    var item = new Volume { Letter=disk.Name.Substring(0,2), Total=disk.TotalSize/Native.GiB, Free=disk.AvailableFreeSpace/Native.GiB };
                    if(item.Total>0)result.Add(item);
                } catch { }
            } catch { }
            return result;
        }
        [DllImport("kernel32.dll",SetLastError=true)]
        static extern bool GetLogicalProcessorInformationEx(int relation,IntPtr data,ref uint length);
        internal static int CountCores()
        {
            uint n=0;
            GetLogicalProcessorInformationEx(0,IntPtr.Zero,ref n);
            if(n<8||n>1048576)return 0;
            var buf=Marshal.AllocHGlobal((int)n);
            try
            {
                if(!GetLogicalProcessorInformationEx(0,buf,ref n))return 0;
                int result=0;
                for(int offset=0;offset+8<=n;)
                {
                    int size=Marshal.ReadInt32(buf,offset+4);
                    if(size<8 || size>n-offset)return 0;
                    if(Marshal.ReadInt32(buf,offset)==0)result++;
                    offset+=size;
                }
                return result;
            }
            finally {Marshal.FreeHGlobal(buf);}
        }
        [DllImport("kernel32.dll")] static extern bool GetPhysicallyInstalledSystemMemory(out ulong kilobytes);
    }
}
