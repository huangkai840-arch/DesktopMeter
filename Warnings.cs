using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace HardwarePanel
{
    internal class AlarmSettings
    {
        internal static readonly string[] Labels={"CPU 占用","内存占用","CPU 温度","GPU 温度"};
        internal readonly int[] Limit={90,90,90,85};
        internal readonly bool[] Enabled={true,true,true,true};
        internal bool Any { get { return Enabled.Any(x=>x); } }
        internal int LoadSeconds=10,HeatSeconds=4;
        internal static int Max(int i){return i==2?110:100;}
        internal static int Min(int i){return i<2?20:40;}
        internal string Encode()
        {
            return string.Join(",",Limit.Select((n,i)=>(Enabled[i]?n:-n).ToString(CultureInfo.InvariantCulture)))+
                ","+LoadSeconds+","+HeatSeconds;
        }
        internal void Decode(string text)
        {
            string[] v=text.Split(',');
            if(v.Length!=6)return;
            for(int i=0;i<6;i++)
            {
                int n;
                if(!int.TryParse(v[i],out n)||n< -110||n>120)continue;
                if(i<4 && Math.Abs(n)>=Min(i) && Math.Abs(n)<=Max(i)){Enabled[i]=n>0;Limit[i]=Math.Abs(n);}
                else if(i==4 && n>=2 && n<=120)LoadSeconds=n;
                else if(i==5 && n>=2 && n<=60)HeatSeconds=n;
            }
        }
    }

    internal sealed class Warnings
    {
        readonly long[] since={-1,-1,-1,-1},next=new long[4];
        readonly bool[] active=new bool[4];
        readonly string[] lastSource=new string[4];
        long previous=-1;
        internal bool CpuAlert,RamAlert;
        internal string Current="";
        readonly Queue<string> recent=new Queue<string>();
        internal string Recent {get{return string.Join("\n",recent.Reverse());}}
        internal bool Active(int i){return active[i];}
        internal void Clear(int i)
        {
            since[i]=-1;active[i]=false;lastSource[i]=null;
        }
        internal void Reset()
        {
            for(int i=0;i<4;i++)Clear(i);
            Current="";previous=-1;
        }
        internal string Observe(Sample s,AlarmSettings cfg)
        {
            CpuAlert=RamAlert=false;
            if(previous>=0 && (s.Millis<previous||s.Millis-previous>6500))Reset();
            previous=s.Millis;
            var values=new double?[]{s.CpuLoad,s.RamPct,s.CpuTemp,s.GpuTemp};
            var notify=new List<string>();var live=new List<string>();
            for(int i=0;i<4;i++)
            {
                int threshold=cfg.Limit[i];
                double value=values[i].GetValueOrDefault();
                if(!cfg.Enabled[i]||!values[i].HasValue||double.IsNaN(value)||value<0||value>(i<2?100:125)||
                   (i>1 && value==0)){Clear(i);continue;}
                if(i>=2&&s.Sensors!=null)
                {
                    var sensor=s.Sensors.Selected[i==2?0:2];
                    string id=sensor==null?"":sensor.Key;
                    if(id!=lastSource[i]){Clear(i);lastSource[i]=id;}
                }
                if(active[i] && value<=threshold-5){Clear(i);continue;}
                if(!active[i] && value<threshold){since[i]=-1;continue;}
                if(since[i]<0)since[i]=s.Millis;
                int wait=i<2?cfg.LoadSeconds:cfg.HeatSeconds;
                if(s.Millis-since[i]<wait*1000L)continue;
                string message=AlarmSettings.Labels[i]+" "+value.ToString("0")+(i<2?"%":" °C");
                if(!active[i] && s.Millis>=next[i])
                {
                    if(i==0)CpuAlert=true;
                    if(i==1)RamAlert=true;
                    next[i]=s.Millis+60000;
                    notify.Add(message+"（持续 "+wait+" 秒）");
                    recent.Enqueue(s.Time.ToString("HH:mm:ss")+"    "+message);
                    if(recent.Count>5)recent.Dequeue();
                }
                active[i]=true;live.Add(message);
            }
            Current=string.Join(" · ",live);
            return string.Join("\n",notify);
        }
    }
}
