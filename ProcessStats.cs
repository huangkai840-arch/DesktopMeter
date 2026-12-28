using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;

namespace HardwarePanel
{
    // Capture a baseline only when the alarm fires. No continuous process log.
    internal sealed class ProcessStats
    {
        internal sealed class Entry
        {
            internal int Id;
            internal string Name;
            internal long Started,Memory;
            internal double Cpu=-1;
        }
        internal sealed class Result
        {
            internal string Cpu="",Memory="";
        }
        static List<Entry> Snapshot(bool cpu,bool memory)
        {
            var rows=new List<Entry>();
            foreach(var p in Process.GetProcesses())
            using(p)
            {
                try
                {
                    if(p.Id==0)continue;
                    var e=new Entry{Id=p.Id,Name=p.ProcessName};
                    if(memory)try{e.Memory=p.WorkingSet64;}catch(Exception){}
                    if(cpu)try{e.Started=p.StartTime.Ticks;e.Cpu=p.TotalProcessorTime.TotalMilliseconds;}catch(Exception){}
                    if(e.Memory>0||e.Cpu>=0)rows.Add(e);
                }catch(Exception){}
            }
            return rows;
        }
        static string Top(IEnumerable<Entry> source,Func<Entry,double> value,bool cpu)
        {
            var lines=source.Select(p=>new{Name=p.Name,Number=value(p)}).Where(p=>p.Number>0)
                .OrderByDescending(p=>p.Number).Take(3).Select((p,i)=>
                (i+1)+"   "+(p.Name.Length<=18?p.Name:p.Name.Substring(0,17)+"…")+"    "+
                (cpu?Math.Min(100,p.Number).ToString("0.0")+"%":p.Number.ToString("#,##0")+" MiB")).ToArray();
            return lines.Length==0?"暂无可比较的进程":string.Join("\n",lines);
        }
        internal static Result Rank(List<Entry> before,List<Entry> after,double elapsed,int cores,bool memory)
        {
            var result=new Result();
            if(memory)result.Memory=Top(after,p=>p.Memory/1048576.0,false);
            if(before!=null && elapsed>0 && cores>0)
            {
                var byId=before.ToDictionary(p=>p.Id);
                result.Cpu=Top(after,delegate(Entry p){
                    Entry b;
                    return byId.TryGetValue(p.Id,out b)&&b.Started==p.Started&&b.Cpu>=0 ?
                        (p.Cpu-b.Cpu)*100/(elapsed*cores):0;
                },true);
            }
            return result;
        }
        internal static Result Capture(bool cpu,bool ram)
        {
            try
            {
                var first=cpu?Snapshot(true,false):null;
                var timer=Stopwatch.StartNew();
                if(cpu)System.Threading.Thread.Sleep(1000);
                var second=Snapshot(cpu,ram);
                return Rank(first,second,timer.Elapsed.TotalMilliseconds,Environment.ProcessorCount,ram);
            }catch(Exception){return new Result();}
        }
    }
}