using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Management;
using System.Text.RegularExpressions;
using System.Threading;

namespace HardwarePanel
{
    internal sealed class SensorSources : IDisposable
    {
        readonly Machine machine;
        sealed class Snapshot
        {
            internal SensorMap Map=new SensorMap();
            internal long Started;
        }
        volatile Snapshot last;
        Integrated direct;
        volatile bool closed;
        int pending;
        internal SensorSources(Machine m){machine=m;}
        internal static string Manufacturer(string name)
        {
            string s=(name??"").Trim();
            if(Regex.IsMatch(s,@"^LENOVO\b",RegexOptions.IgnoreCase))return "Lenovo";
            if(Regex.IsMatch(s,@"^(HP\b|Hewlett.Packard\b)",RegexOptions.IgnoreCase))return "HP";
            if(Regex.IsMatch(s,@"^Dell\b",RegexOptions.IgnoreCase))return "Dell";
            return "";
        }
        static bool Running(string name)
        {
            Process[] all=Process.GetProcessesByName(name);
            foreach(var p in all)p.Dispose();
            return all.Length>0;
        }
        static object Get(ManagementBaseObject row,string key)
        {
            try{return row[key];}catch(ManagementException){return null;}
        }
        static double? Numeric(object raw)
        {
            if(raw==null||raw==DBNull.Value)return null;
            double n;
            return double.TryParse(Convert.ToString(raw,CultureInfo.InvariantCulture),NumberStyles.Float,CultureInfo.InvariantCulture,out n)?(double?)n:null;
        }
        static void Query(string scope,string type,Action<ManagementObject> consume)
        {
            var opts=new EnumerationOptions{ReturnImmediately=true,Rewindable=false,Timeout=TimeSpan.FromMilliseconds(1200)};
            using(var searcher=new ManagementObjectSearcher(new ManagementScope(scope),new ObjectQuery("SELECT * FROM "+type),opts))
            using(var list=searcher.Get())
            {
                foreach(ManagementObject row in list)
                using(row)consume(row);
            }
        }
        static void Method(ManagementObject obj,SensorMap map,string method,string label,int fan=-1)
        {
            try
            {
                using(var input=fan<0?null:obj.GetMethodParameters(method))
                {
                    if(fan>=0)input["FanID"]=(byte)fan;
                    using(var response=obj.InvokeMethod(method,input,new InvokeMethodOptions{Timeout=TimeSpan.FromSeconds(1)}))
                    {
                        if(response==null || Numeric(Get(response,"ReturnValue")).GetValueOrDefault()!=0)return;
                        double? value=Numeric(Get(response,fan<0?"Data":"CurrentFanSpeed"));
                        map.Add("Lenovo WMI","Lenovo",map.Board,method+fan,label,fan<0?Metric.Temperature:Metric.Fan,value,110);
                    }
                }
            }catch(ManagementException){}catch(UnauthorizedAccessException){}catch(ArgumentException){}
        }
        static void Lenovo(SensorMap map)
        {
            try
            {
                Query(@"root\WMI","LENOVO_GAMEZONE_DATA",row=>{
                    Method(row,map,"GetCPUTemp","CPU 温度");
                    Method(row,map,"GetGPUTemp","GPU 温度");
                });
            }catch(ManagementException){}catch(UnauthorizedAccessException){}
            // Fan IDs can be reversed across BIOS revisions. Expose both for
            // explicit assignment instead of hard-coding 0=CPU and 1=GPU.
            Query(@"root\WMI","LENOVO_FAN_METHOD",row=>{
                Method(row,map,"Fan_GetCurrentFanSpeed","Fan 0",0);
                Method(row,map,"Fan_GetCurrentFanSpeed","Fan 1",1);
            });
        }
        internal static void NumericSensor(SensorMap map,string manufacturer,string label,string id,double? raw,double? units,double? scale)
        {
            if(!raw.HasValue||!units.HasValue||Math.Abs(scale.GetValueOrDefault())>6)return;
            double x=raw.Value*Math.Pow(10,scale.GetValueOrDefault());
            if(units==3)x=(x-32)*5/9;
            else if(units==4)x-=273.15;
            else if(units!=2 && units!=19)return;
            map.Add(manufacturer+" WMI",manufacturer,map.Board,string.IsNullOrEmpty(id)?label:id,label,units==19?Metric.Fan:Metric.Temperature,x,80);
        }
        static void Oem(SensorMap map,string vendor)
        {
            if(vendor=="Lenovo"){Lenovo(map);return;}
            if(vendor!="HP"&&vendor!="Dell")return;
            string space=vendor=="HP"?@"root\HP\InstrumentedBIOS":@"root\dcim\sysman";
            string type=vendor=="HP"?"HPBIOS_BIOSNumericSensor":"DCIM_NumericSensor";
            Query(space,type,row=>{
                string name=Convert.ToString(Get(row,vendor=="HP"?"Name":"ElementName"));
                if(string.IsNullOrWhiteSpace(name))name=Convert.ToString(Get(row,"Name"));
                NumericSensor(map,vendor,name,Convert.ToString(Get(row,"DeviceID")),
                    Numeric(Get(row,"CurrentReading")),Numeric(Get(row,"BaseUnits")),Numeric(Get(row,"UnitModifier")));
            });
        }
        static void ReadWmiBridge(SensorMap map,string app)
        {
            string path=@"root\"+app;
            var names=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                Query(path,"Hardware",row=>names[Convert.ToString(Get(row,"Identifier"))]=Convert.ToString(Get(row,"Name")));
            }catch(ManagementException){}
            Query(path,"Sensor",row=>{
                string parent=Convert.ToString(Get(row,"Parent"));
                string name;names.TryGetValue(parent,out name);
                SharedSensors.FromLibre(map,app=="LibreHardwareMonitor"?"LHM":"OHM",parent,name,
                    Convert.ToString(Get(row,"Identifier")),Convert.ToString(Get(row,"Name")),
                    Convert.ToString(Get(row,"SensorType")),Numeric(Get(row,"Value")));
            });
        }
        static void Bridge(SensorMap map,string app)
        {
            int before=map.Items.Count;
            if(app=="LibreHardwareMonitor")
            {
                try{SharedSensors.ReadLocal(map);}catch(Exception){}
                if(map.Items.Count>before)return;
            }
            try{ReadWmiBridge(map,app);}catch(Exception){}
            if(map.Items.Count==before && app=="LibreHardwareMonitor")map.Status="LHM 未连接，请检查本机 8085 端口";
        }
        long nextProbe;
        bool libre,openHardware;
        void Start()
        {
            if(closed || Interlocked.CompareExchange(ref pending,1,0)!=0)return;
            ThreadPool.QueueUserWorkItem(delegate
            {
                try
                {
                    var current=new Snapshot{Started=(long)Native.GetTickCount64()};
                    current.Map.Board=machine.Mainboard;
                    if(closed)return;
                    try{if(direct==null)direct=new Integrated();direct.Read(current.Map);}catch(Exception){current.Map.Status="内置采集暂不可用";}
                    if(closed)return;
                    string vendor=Manufacturer(machine.Oem);
                    try{Oem(current.Map,vendor);}catch(Exception){}
                    if(current.Started>=nextProbe)
                    {
                        try{libre=Running("LibreHardwareMonitor");}catch(Exception){libre=false;}
                        try{openHardware=Running("OpenHardwareMonitor");}catch(Exception){openHardware=false;}
                        nextProbe=current.Started+(libre||openHardware?2000:12000);
                    }
                    if(libre)try{Bridge(current.Map,"LibreHardwareMonitor");}catch(Exception){}
                    if(openHardware)try{Bridge(current.Map,"OpenHardwareMonitor");}catch(Exception){}
                    last=current;
                }
                catch(Exception){last=null;}
                finally{Interlocked.Exchange(ref pending,0);if(closed)Dispose();}
            });
        }
        public void Dispose()
        {
            closed=true;
            if(Interlocked.CompareExchange(ref pending,2,0)==0 && direct!=null)direct.Dispose();
        }
        internal void Apply(Sample s,Preferences prefs)
        {
            var map=new SensorMap{Board=machine.Mainboard};
            map.NativeReadings(s);
            bool native=prefs!=null && prefs.Efficient && !prefs.Details && machine.Matched &&
                s.CpuTemp.HasValue && s.GpuTemp.HasValue && s.CpuRpm.HasValue && s.GpuRpm.HasValue && s.GpuLoad.HasValue &&
                Array.TrueForAll(prefs.SensorKeys,string.IsNullOrEmpty);
            if(native){map.Resolve(s,prefs);return;}
            try{SharedSensors.TryShared(map);}catch(Exception){}
            var copy=last;
            if(copy!=null && s.Millis-copy.Started<=3800)
            {
                map.Items.AddRange(copy.Map.Items);
                map.Devices.AddRange(copy.Map.Devices);
                map.Status=copy.Map.Status;
            }
            if(copy==null || s.Millis-copy.Started>=850)Start();
            map.Resolve(s,prefs);
        }
    }
}
