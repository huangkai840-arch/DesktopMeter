using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace HardwarePanel
{
    internal static class Fmt
    {
        internal static string N(double? n,string fmt="0",string unit=""){return n.HasValue?n.Value.ToString(fmt,CultureInfo.InvariantCulture)+unit:"—";}
        internal static string Hz(Sample s){return s.Hz>0?s.Hz.ToString():"—";}
        internal static string Pixels(Sample s){return s.Width>0 && s.Height>0?s.Width+" × "+s.Height:"—";}
        internal static string Size(double free)
        {
            return free<1?(free*1024).ToString("0")+" MB":free.ToString("0.#")+" GB";
        }
        internal static string Uptime(Sample s)
        {
            var t=TimeSpan.FromMilliseconds(s.Millis);
            return (t.Days>0?t.Days+L.T(" 天 "):"")+t.Hours+L.T(" 小时 ")+t.Minutes+L.T(" 分钟");
        }
        internal static string GpuName(string name)
        {
            return (string.IsNullOrWhiteSpace(name)?L.T("显卡"):name).Replace("NVIDIA GeForce ","NVIDIA ").Replace(" Laptop GPU"," Laptop");
        }
    }

    internal class ProcessorPanel
    {
        readonly bool cpu;
        readonly TextBlock model,use,rpm,other,otherUnit;
        readonly Dial gauge;
        readonly LevelBar bar;
        internal readonly Border Content;
        internal ProcessorPanel(bool isCpu,Machine m)
        {
            cpu=isCpu;
            var accent=cpu?U.Teal:U.Lilac;
            var grid=U.Grid();
            U.Rows(grid,32,-1);
            var head=U.Grid(0,0,0,-1);
            U.Place(head,U.Icon(cpu?"chip":"gpu",accent,24,1.85));
            U.Place(head,U.Pad(U.T(cpu?"CPU":"GPU",19,U.White,true,true),10),1);
            U.Place(head,U.Pad(U.RuleV(16),14,0,14),2);
            model=U.Place(head,U.T(cpu?m.Processor:"正在检测显卡",14,U.Text,false,true),3);
            U.Place(grid,head);
            var body=U.Grid(166,26,-1);
            U.Place(grid,U.Pad(body,0,5),0,1);
            gauge=U.Place(body,new Dial(accent,cpu?"处理器温度":"显卡温度"));
            var data=U.Grid();
            U.Rows(data,32,15,3,43,1,42);
            data.VerticalAlignment=VerticalAlignment.Center;
            U.Place(body,U.Pad(data,0,1,2),2);
            U.Place(data,U.Label("meter","使用率",U.Text,13.5,17));
            use=U.Place(data,U.Right(U.T("—",22,U.White,true,true)));
            bar=U.Place(data,new LevelBar(accent,6),0,1);
            U.Place(data,U.Label("fan","风扇转速",U.Text,13.5,17.5),0,3);
            rpm=U.T("—",22,U.White,true,true);
            U.Place(data,U.Right(U.Stack(true,rpm,U.Pad(U.T("RPM",13,U.Muted,true,true),6,6))),0,3);
            U.Place(data,U.RuleH(),0,4);
            var label=U.Label(cpu?"freq":"power",cpu?"运行频率":"显卡功耗",U.Text,13.5,17);
            label.ToolTip=L.T(cpu?"Windows 性能计数器估算值":"NVIDIA 驱动报告的显卡功耗");
            U.Place(data,label,0,5);
            other=U.T("—",21,U.White,true,true);
            otherUnit=U.T(cpu?"GHz":"W",13,U.Muted,true,true);
            U.Place(data,U.Right(U.Stack(true,other,U.Pad(otherUnit,6,5))),0,5);
            Content=U.Card(grid,21,15);
        }
        internal void Update(Sample s)
        {
            if(!cpu){model.Text=Fmt.GpuName(s.Card);model.ToolTip=s.Card+"  ·  "+L.T("显卡核心频率")+" "+Fmt.N(s.GpuMHz,"0"," MHz");}
            string source=cpu?s.EcStatus:s.GpuStatus;
            gauge.Show(cpu?s.CpuTemp:s.GpuTemp,s.Sensors!=null?s.Sensors.Describe(cpu?0:2):L.T(source));
            double? load=cpu?s.CpuLoad:s.GpuLoad;
            use.Text=Fmt.N(load,"0","%");
            bar.Show(load);
            rpm.Text=Fmt.N(cpu?s.CpuRpm:s.GpuRpm,"#,##0");
            rpm.ToolTip=s.Sensors!=null?s.Sensors.Describe(cpu?1:3):L.T(s.EcStatus);
            other.Text=cpu?Fmt.N(s.CpuGHz,"0.00"):Fmt.N(s.Watts,"0.0");
            if(cpu) other.ToolTip=L.T(s.CpuGHz.HasValue?"Windows 性能计数器估算值":"性能计数器暂不可用");
            else other.ToolTip=L.T("显卡核心频率")+"  "+Fmt.N(s.GpuMHz,"0"," MHz");
        }
    }

    internal class MemoryPanel
    {
        readonly bool system;
        readonly TextBlock percent,capacity;
        readonly LevelBar level;
        internal readonly Border Content;
        internal MemoryPanel(bool isRam)
        {
            system=isRam;
            var accent=system?U.Blue:U.Lilac;
            var g=U.Grid();
            U.Rows(g,22,-1,10);
            var label=U.Stack(true,U.Pad(U.Icon(system?"ram":"layers",accent,19),0,0,8),
                U.T(system?"系统内存":"独立显存",13.5,U.Text,true));
            U.Place(g,label);
            percent=U.Place(g,U.T("—",28,U.White,true,true),0,1);
            capacity=U.Place(g,U.Right(U.Pad(U.T("—",14,U.Text,false,true),0,7)),0,1);
            level=U.Place(g,new LevelBar(accent),0,2);
            Content=U.Card(g,20,15);
            Content.ToolTip=L.T(system?"已用内存 / Windows 可用的物理内存总量":"已用显存 / 独立显卡显存总量");
        }
        internal void Update(Sample s)
        {
            double? pct=system?s.RamPct:s.VramPct;
            percent.Text=Fmt.N(pct,"0.0","%");
            capacity.Text=Fmt.N(system?s.RamUsed:s.VramUsed,"0.0")+" / "+Fmt.N(system?s.RamTotal:s.VramTotal,"0.0"," GB");
            level.Show(pct);
        }
    }
    internal class DisplayPanel
    {
        readonly TextBlock hz,pixels;
        internal readonly Border Content;
        internal DisplayPanel()
        {
            var g=U.Grid(-1,98);
            var a=U.Grid();
            U.Rows(a,22,-1,18);
            U.Place(a,U.Stack(true,U.Pad(U.Icon("display",U.Teal,18.5),0,0,8),U.T("显示器刷新率",13.5,U.Text,true)));
            hz=U.T("—",30,U.White,true,true);
            U.Place(a,U.Stack(true,hz,U.Pad(U.T("Hz",16,U.Text,true,true),6,8)),0,1);
            pixels=U.Place(a,U.T("—",13.5,U.Text,false,true),0,2);
            U.Place(g,a);
            U.Place(g,U.Right(new DisplayGlyph()),1);
            Content=U.Card(g,20,15);
            Content.ToolTip=L.T("屏幕刷新率");
        }
        internal void Update(Sample s){hz.Text=Fmt.Hz(s);pixels.Text=Fmt.Pixels(s);Content.ToolTip=s.Display;}
    }

    internal class Dashboard
    {
        readonly ProcessorPanel processor,graphics;
        readonly MemoryPanel ram,vram;
        readonly DisplayPanel display;
        readonly TextBlock cpuPeak,gpuPeak;
        readonly Button[] metrics=new Button[3];
        readonly string[] labels={"温度","风扇转速","使用率"};
        readonly Button range;
        internal readonly Trend Graph;
        internal readonly Grid Content;
        internal Dashboard(Machine machine,List<Sample> history)
        {
            Content=U.Grid();
            U.Rows(Content,-218,14,-114,14,-226);
            var pair=U.Place(Content,U.Grid(-1,14,-1));
            processor=new ProcessorPanel(true,machine);graphics=new ProcessorPanel(false,machine);
            U.Place(pair,processor.Content);
            U.Place(pair,graphics.Content,2);
            var triple=U.Place(Content,U.Grid(-1,14,-1,14,-1),0,2);
            ram=new MemoryPanel(true);vram=new MemoryPanel(false);display=new DisplayPanel();
            U.Place(triple,ram.Content);U.Place(triple,vram.Content,2);U.Place(triple,display.Content,4);
            var card=U.Grid();
            U.Rows(card,36,11,-1);
            var line=U.Place(card,U.Grid(0,0,-1,0,0));
            U.Place(line,U.Stack(true,U.Pad(U.Icon("chart",U.Text,19),0,0,8),U.T("性能趋势",15.5,U.White,true)));
            var segment=U.Stack(true);
            for(int i=0;i<3;i++)
            {
                int index=i;
                metrics[i]=U.Btn(null,L.T(labels[i]),delegate{Select(index);},i==1?84:66,28,null,U.Hover,6);
                segment.Children.Add(metrics[i]);
            }
            U.Place(line,U.Pad(U.Box(segment,U.Canvas,8,3,3),18),1);
            cpuPeak=U.T("—",13.5,U.White,true,true);
            gpuPeak=U.T("—",13.5,U.White,true,true);
            var legend=U.Stack(true,U.Pad(U.T("峰值",12.5,U.Muted),0,0,13),
                U.Dot(U.Teal),U.Pad(U.T("CPU",13,U.Text,true,true),6,0,7),cpuPeak,
                U.Pad(U.Dot(U.Lilac),18),U.Pad(U.T("GPU",13,U.Text,true,true),6,0,7),gpuPeak);
            legend.ToolTip=L.T("图中所选时间段内的最高读数");
            U.Place(line,legend,3);
            range=U.Place(line,U.Pad(U.Btn(null,"选择趋势图的时间范围",ShowRanges,105,32,U.Soft),19),4);
            Graph=U.Place(card,new Trend(history),0,2);
            U.Place(Content,U.Card(card,20,15),0,4);
            Select(0); SetRange(60);
        }
        internal void Select(int i)
        {
            Graph.Mode=i;
            for(int n=0;n<3;n++)
            {
                metrics[n].Background=n==i?U.Track:Brushes.Transparent;
                metrics[n].Content=U.T(labels[n],12.5,n==i?U.White:U.Muted,n==i);
            }
            Peaks();
        }
        void ShowRanges()
        {
            Selection.Open(range,new string[]{"近 1 分钟","近 5 分钟","近 15 分钟"},
                Graph.Seconds==60?0:Graph.Seconds==300?1:2,i=>SetRange(i==0?60:i==1?300:900));
        }
        internal void SetRange(int sec)
        {
            Graph.Seconds=sec;
            range.Content=U.Stack(true,U.T(L.T("近 "+(sec/60)+" 分钟"),12.5,U.Text),U.Pad(U.Icon("down",U.Muted,14),8));
            Peaks();
        }
        internal void Peaks()
        {
            var items=Graph.VisibleSamples();
            cpuPeak.Text=Graph.Format(items.Select(s=>s.Value(Graph.Mode,true)).Max());
            gpuPeak.Text=Graph.Format(items.Select(s=>s.Value(Graph.Mode,false)).Max());
            Graph.InvalidateVisual();
        }
        internal void Update(Sample s)
        {
            processor.Update(s);graphics.Update(s);ram.Update(s);vram.Update(s);display.Update(s);
            Peaks();
        }
    }
}
