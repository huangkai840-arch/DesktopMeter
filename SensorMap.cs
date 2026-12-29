using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace HardwarePanel
{
    internal enum Metric { Temperature, Fan, Load }

    internal sealed class Reading
    {
        internal string Source, Device, Group, Label, Id;
        internal Metric Kind;
        internal double Value;
        internal int Priority;
        string key;
        internal string Key
        {
            get
            {
                if(key==null)
                using(var hash=SHA256.Create())
                {
                    var bytes=Encoding.UTF8.GetBytes(Source+"\n"+Group+"\n"+Device+"\n"+Id+"\n"+Kind);
                    key=BitConverter.ToString(hash.ComputeHash(bytes),0,16).Replace("-","");
                }
                return key;
            }
        }
        internal string Detail {get{return L.T(Source)+"  ·  "+L.T(Label);}}
        internal string Number
        {
            get{return RateLabel.Numeric(Value,Kind==Metric.Temperature?" °C":Kind==Metric.Fan?" RPM":" %",Kind==Metric.Fan?"#,##0":"0");}
        }
        internal static string Clean(string value)
        {
            if(string.IsNullOrEmpty(value))return "";
            return Regex.Replace(value.Substring(0,Math.Min(160,value.Length)),@"\s+"," ").Trim();
        }
    }

    // Each poll builds an independent map. Absent sensors must not inherit old numbers.
    internal sealed class SensorMap
    {
        internal static readonly string[] Labels={"CPU 温度","CPU 风扇","GPU 温度","GPU 风扇"};
        internal readonly List<Reading> Items=new List<Reading>();
        internal readonly List<string> Devices=new List<string>();
        internal readonly Reading[] Selected=new Reading[4];
        internal readonly string[] Override=new string[4];
        internal string Board, Status="";
        internal static bool Fan(int slot){return slot==1||slot==3;}
        internal void Add(string source,string group,string device,string id,string label,Metric kind,double? value,int priority=0)
        {
            if(!value.HasValue || Items.Count>=768 || string.IsNullOrWhiteSpace(id) || string.IsNullOrWhiteSpace(label))return;
            double x=value.Value;
            if(double.IsNaN(x)||double.IsInfinity(x))return;
            if(kind==Metric.Temperature && (x<=0||x>125))return;
            if(kind==Metric.Fan && (x<0||x>20000||(x>0&&x<50)))return;
            if(kind==Metric.Load && (x<0||x>100))return;
            Items.Add(new Reading{Source=source,Group=Reading.Clean(group),Device=Reading.Clean(device),
                Id=Reading.Clean(id),Label=Reading.Clean(label),Value=x,Kind=kind,Priority=priority});
        }
        static string Token(string text){return Regex.Replace(text.ToLowerInvariant(),@"[^a-z0-9\u4e00-\u9fff]","");}
        static bool GpuGroup(Reading r)
        {
            string g=r.Group.ToLowerInvariant();
            return g.StartsWith("/gpu")||g.StartsWith("/atigpu")||g.StartsWith("/nvidiagpu")||g.StartsWith("gpu:");
        }
        static bool IsNvidia(Reading r)
        {
            return Regex.IsMatch(r.Group+" "+r.Device,@"nvidia|geforce|quadro",RegexOptions.IgnoreCase);
        }
        static int GraphicsScore(Reading r)
        {
            string g=(r.Group+" "+r.Device).ToLowerInvariant();
            if(IsNvidia(r)||g.Contains("radeon rx")||g.Contains("radeon pro")||g.Contains("arc a")||g.Contains("arc b"))return 40;
            if(g.Contains("amd")||g.Contains("ati"))return 15;
            return 5;
        }
        static int Score(Reading r,int slot)
        {
            string n=Token(r.Label);
            bool gpu=GpuGroup(r);
            if(slot==0 && !gpu)
            {
                if(n=="coretdie" || n=="cputdie")return 96;
                if(n=="coretctl")return 70;
                if(Regex.IsMatch(n,@"^(cpupackage|cpu包|cpu封装|处理器封装|cputctltdie|coretctltdie|cputdie|tdie|tctltdie)$"))return 95;
                if(Regex.IsMatch(n,@"^(cpu|cpu0|cpu1|cputemp|cputemperature|cpucore|cpu温度|处理器温度|processortemperature|processortemp|cpudietemp|cpudieaverage|cputhermal|cputhermalsensor|cputemp1|cpupeci|cputctl|cputemppeci|cputemp0)$"))return 80;
                if(Regex.IsMatch(n,@"^(coremax|cpucoresmax|cpucoremax|cpumax|coreaverage|cpucoresaverage)$") &&
                   Regex.IsMatch(r.Group,@"cpu",RegexOptions.IgnoreCase))return 55;
            }
            if(slot==1 && !gpu && Regex.IsMatch(n,@"^(cpu|cpu0|cpu1|cpufan|cpu0fan|cpu1fan|cpufan0|cpufan1|cpufanspeed|cpufanrpm|processorfan|cpu风扇|处理器风扇|cpu风扇转速|cpufan1rpm|cpufan1speed)$"))return 85;
            if(slot==2)
            {
                if(Regex.IsMatch(n,@"^(gpu|gpu0|gpu1|gputemperature|gputemp|gpucore|gpucoretemperature|gpu温度|显卡温度|gputhermal|gpuedge|gpu核心)$"))return 90;
                if(gpu && (n=="core"||n=="edge"||n=="核心"))return 75;
            }
            if(slot==3)
            {
                if(Regex.IsMatch(n,@"^(gpufan|gpufan0|gpufan1|gpufanspeed|gpufanrpm|gpu风扇|显卡风扇|gpu|gpu0|gpu1|gpu风扇转速)$"))return 85;
                if(gpu && Regex.IsMatch(n,@"^(fan|fan0|fan1|风扇|风扇1)$"))return 70;
            }
            return 0;
        }
        static bool CoreLoad(Reading r)
        {
            return r.Kind==Metric.Load && Regex.IsMatch(Token(r.Label),
                @"^(gpucore|gpuutilization|gpuload|gpuusage|gpu3d|gpu核心|gpu使用率|gpu总使用率|d3d3d|gpucomputerender)$");
        }
        internal void Resolve(Sample s,Preferences prefs)
        {
            // Use a single GPU for automatic core load, temperature and fan.
            bool nv=s.GpuStatus.StartsWith("NVIDIA",StringComparison.Ordinal);
            string nativeCard=s.Card??"";
            var primary=Items.Where(r=>GpuGroup(r) && r.Source!="NVML" &&
                (!nv || (IsNvidia(r) && (string.IsNullOrEmpty(r.Device) || Token(r.Device)==Token(nativeCard)))) &&
                (CoreLoad(r)||Score(r,2)>0||Score(r,3)>0))
                .OrderByDescending(r=>GraphicsScore(r)+(CoreLoad(r)?2:0)).ThenBy(r=>r.Group,StringComparer.Ordinal).FirstOrDefault();
            if(primary!=null)
            {
                if(!nv)
                {
                    s.Card=primary.Device.Length>0?primary.Device:"显卡";
                    s.GpuStatus=primary.Source;
                }
                var load=Items.FirstOrDefault(r=>r.Group==primary.Group && r.Source==primary.Source && CoreLoad(r));
                if(s.GpuLoad==null && load!=null)s.GpuLoad=load.Value;
            }
            for(int slot=0;slot<4;slot++)
            {
                Selected[slot]=null;
                string manual=prefs==null?null:prefs.SensorKeys[slot];
                Override[slot]=manual;
                var kind=Fan(slot)?Metric.Fan:Metric.Temperature;
                int best=0;
                foreach(var r in Items)
                {
                    if(r.Kind!=kind)continue;
                    if(!string.IsNullOrEmpty(manual))
                    {
                        if(r.Key==manual){Selected[slot]=r;break;}
                        continue;
                    }
                    if(slot>=2 && GpuGroup(r) && r.Source!="NVML" &&
                       (primary==null||r.Group!=primary.Group||r.Source!=primary.Source))continue;
                    int rank=Score(r,slot);
                    if(rank>0 && rank+r.Priority>best){best=rank+r.Priority;Selected[slot]=r;}
                }
            }
            s.CpuTemp=Value(0);s.CpuRpm=Value(1);s.GpuTemp=Value(2);s.GpuRpm=Value(3);
            s.Sensors=this;
        }
        double? Value(int i){return Selected[i]==null?(double?)null:Selected[i].Value;}
        internal string Describe(int slot)
        {
            var p=Selected[slot];
            return p!=null?p.Detail:string.IsNullOrEmpty(Override[slot])?L.T("未检测到  ·  点击选择"):L.T("所选传感器离线");
        }
        internal void NativeReadings(Sample s)
        {
            const string board="机械革命 EC";
            if(s.CpuTemp.HasValue)Add(board,"EC",Board,"cpu-temp","CPU 温度",Metric.Temperature,s.CpuTemp,300);
            if(s.GpuTemp.HasValue)Add(s.EcGpu?board:"NVML",s.EcGpu?"EC":"gpu:nvidia",s.Card,"gpu-temp","GPU 温度",Metric.Temperature,s.GpuTemp,300);
            Add(board,"EC",Board,"cpu-fan","CPU 风扇",Metric.Fan,s.CpuRpm,300);
            Add(board,"EC",Board,"gpu-fan","GPU 风扇",Metric.Fan,s.GpuRpm,300);
            Add("NVML","gpu:nvidia",s.Card,"gpu-fan","GPU Fan 1",Metric.Fan,s.NvidiaFan,190);
        }
    }
}
