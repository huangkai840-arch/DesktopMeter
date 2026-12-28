using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using LibreHardwareMonitor.Hardware;

namespace HardwarePanel
{
    // Only the managed assemblies pinned by Build.ps1 are bundled. No driver
    // installer or DLL is extracted to the user profile.
    internal static class Bundled
    {
        static readonly Dictionary<string,Assembly> Libraries=new Dictionary<string,Assembly>(StringComparer.OrdinalIgnoreCase);
        internal static void Load()
        {
            var app=Assembly.GetExecutingAssembly();
            foreach(var name in app.GetManifestResourceNames())
            {
                if(!name.StartsWith("Bundled.")||!name.EndsWith(".dll"))continue;
                using(var src=app.GetManifestResourceStream(name))
                using(var buffer=new MemoryStream())
                {
                    src.CopyTo(buffer);
                    var a=Assembly.Load(buffer.ToArray());
                    Libraries[a.GetName().Name]=a;
                }
            }
            AppDomain.CurrentDomain.AssemblyResolve+=delegate(object sender,ResolveEventArgs arg){
                Assembly a;
                return Libraries.TryGetValue(new AssemblyName(arg.Name).Name,out a)?a:null;
            };
        }
    }

    internal sealed class Integrated : IDisposable
    {
        Computer computer;
        bool initialized;
        static void Collect(IHardware item,SensorMap map)
        {
            string group=item.Identifier.ToString(),name=item.Name;
            bool gpu=item.HardwareType==HardwareType.GpuNvidia || item.HardwareType==HardwareType.GpuAmd || item.HardwareType==HardwareType.GpuIntel;
            if(item.HardwareType==HardwareType.Cpu || item.HardwareType==HardwareType.Motherboard || gpu)
                map.Devices.Add(item.HardwareType+" | "+Reading.Clean(name));
            try{item.Update();}
            catch(Exception){return;}
            foreach(var r in item.Sensors)
            {
                if(!r.Value.HasValue)continue;
                Metric kind;
                if(r.SensorType==SensorType.Temperature)
                {
                    if(r.Name.IndexOf("Distance to",StringComparison.OrdinalIgnoreCase)>=0)continue;
                    kind=Metric.Temperature;
                }
                else if(r.SensorType==SensorType.Fan)kind=Metric.Fan;
                else if(gpu && r.SensorType==SensorType.Load)kind=Metric.Load;
                else continue;
                map.Add("内置 LHM",group,name,r.Identifier.ToString(),r.Name,kind,r.Value,15);
            }
            foreach(var child in item.SubHardware)
                try{Collect(child,map);}catch(Exception){}
        }
        internal void Read(SensorMap map)
        {
            if(!initialized)
            {
                initialized=true;
                computer=new Computer();
                computer.Open();
                // A missing board provider must not prevent CPU or GPU detection.
                try{computer.IsMotherboardEnabled=true;}catch(Exception){}
                try{computer.IsCpuEnabled=true;}catch(Exception){}
                try{computer.IsGpuEnabled=true;}catch(Exception){}
            }
            foreach(var item in computer.Hardware)
                try{Collect(item,map);}catch(Exception){}
            if(map.Devices.Count==0)map.Status="内置采集未发现设备";
        }
        public void Dispose()
        {
            if(computer!=null)try{computer.Close();}catch(Exception){}
            computer=null;
        }
    }
}
