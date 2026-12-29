using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace HardwarePanel
{
    // Numeric samples only. Do not retain full sensor maps or any application names.
    internal sealed class HistoryBuffer
    {
        internal struct PointData
        {
            internal long Tick;
            internal DateTime Time;
            internal double? Cpu,Gpu,Load,Graphics,Ram;
            internal double? Get(int n){return n==0?Cpu:n==1?Gpu:n==2?Load:n==3?Graphics:Ram;}
        }
        readonly Queue<PointData> rows=new Queue<PointData>();
        internal void Trim(long now)
        {
            while(rows.Count>0 && (now-rows.Peek().Tick>3600000||now<rows.Peek().Tick))rows.Dequeue();
        }
        internal void Add(Sample s)
        {
            Trim(s.Millis);
            rows.Enqueue(new PointData{Tick=s.Millis,Time=s.Time,Cpu=s.CpuTemp,Gpu=s.GpuTemp,Load=s.CpuLoad,Graphics=s.GpuLoad,Ram=s.RamPct});
            while(rows.Count>1900)rows.Dequeue();
        }
        internal PointData[] Recent(long now,int minutes)
        {
            Trim(now);return rows.Where(r=>now-r.Tick<=minutes*60000L).ToArray();
        }
    }

    internal sealed class HistoryPlot:FrameworkElement
    {
        internal HistoryBuffer.PointData[] Points=new HistoryBuffer.PointData[0];
        internal long Start,End;
        internal int Mode;
        internal static readonly SolidColorBrush[] Colors={U.Teal,U.Lilac,U.Amber};
        internal Action<int> Hover;
        int cursor=-1;
        internal int CursorIndex{get{return cursor;}}
        internal HistoryPlot()
        {
            Height=158;ClipToBounds=true;
            MouseMove+=delegate(object sender,System.Windows.Input.MouseEventArgs e){
                if(Points.Length==0||ActualWidth<1)return;
                double tick=Start+(End-Start)*e.GetPosition(this).X/ActualWidth;
                int best=0;for(int i=1;i<Points.Length;i++)
                    if(Math.Abs(Points[i].Tick-tick)<Math.Abs(Points[best].Tick-tick))best=i;
                Select(best);
            };
            MouseLeave+=delegate{Select(-1);};
        }
        internal void Select(int i){cursor=i;Hover(i);InvalidateVisual();}
        double X(long time){return (time-Start)*ActualWidth/Math.Max(1,End-Start);}
        double Y(double val){return 5+(ActualHeight-10)*(1-Math.Max(0,Math.Min(1,val/(Mode==0?125.0:100.0))));}
        protected override void OnRender(DrawingContext dc)
        {
            dc.DrawRectangle(U.Canvas,null,new Rect(RenderSize));
            var grid=new Pen(U.Rule,1);
            for(int i=0;i<=4;i++){
                double y=5+i*(ActualHeight-10)/4;
                dc.DrawLine(grid,new Point(0,y),new Point(ActualWidth,y));
            }
            for(int j=0;j<(Mode==0?2:3);j++){
                var line=new StreamGeometry();
                Point? last=null;
                using(var geo=line.Open())
                {
                    long prev=0;
                    foreach(var sample in Points)
                    {
                        var value=sample.Get(Mode*2+j);
                        if(!value.HasValue||double.IsNaN(value.Value)){prev=0;continue;}
                        Point pt=new Point(X(sample.Tick),Y(value.Value));
                        if(prev==0||sample.Tick-prev>6500)geo.BeginFigure(pt,false,false);
                        else geo.LineTo(pt,true,false);
                        prev=sample.Tick;last=pt;
                    }
                }
                line.Freeze();dc.DrawGeometry(null,new Pen(Colors[j],1.6),line);
                if(last.HasValue)dc.DrawEllipse(Colors[j],null,last.Value,2.6,2.6);
            }
            if(cursor<0||cursor>=Points.Length)return;
            double x=X(Points[cursor].Tick);
            dc.DrawLine(new Pen(U.Muted,1),new Point(x,0),new Point(x,ActualHeight));
            for(int j=0;j<(Mode==0?2:3);j++){
                double? v=Points[cursor].Get(Mode*2+j);
                if(v.HasValue)dc.DrawEllipse(Colors[j],new Pen(U.Canvas,1),new Point(x,Y(v.Value)),4,4);
            }
        }
    }

    internal sealed class HistoryPage
    {
        readonly HistoryBuffer data;
        readonly Action close;
        readonly HistoryPlot plot=new HistoryPlot();
        readonly TextBlock note=U.T("",11.5,U.Muted),begin=U.T("",11.5,U.Muted,false,true),
            end=U.T("",11.5,U.Muted,false,true),stamp=U.T("",12,U.Text,true);
        readonly StackPanel legend=U.Stack(false);
        readonly Button[] modes=new Button[2],spans=new Button[3];
        int span=2;
        internal Func<long> Clock=delegate{return (long)Native.GetTickCount64();};
        internal HistoryPage(HistoryBuffer samples,Action dismiss){data=samples;close=dismiss;}
        Button Choice(string name,int index,bool group)
        {
            return U.Btn(U.T(name,12.5,U.Text,true),name,delegate{
                if(group)plot.Mode=index;else span=index;Update();
            },group?72:61,29);
        }
        internal Border Build()
        {
            var host=U.Stack(false,Layouts.Heading("chart",L.T("历史曲线"),close));
            var row=U.Grid(0,-1,0);
            U.Place(row,U.Stack(true,modes[0]=Choice(L.T("温度"),0,true),modes[1]=Choice(L.T("占用率"),1,true)));
            U.Place(row,U.Stack(true,spans[0]=Choice(L.T("5 分"),0,false),spans[1]=Choice(L.T("15 分"),1,false),spans[2]=Choice(L.T("1 小时"),2,false)),2);
            host.Children.Add(U.Pad(row,0,13,0,13));
            plot.Hover=Inspect;
            host.Children.Add(U.Box(plot,U.Canvas,10,8,6,U.Track));
            var axis=U.Grid(0,-1,0);
            U.Place(axis,begin);U.Place(axis,U.Center(stamp),1);U.Place(axis,end,2);
            host.Children.Add(U.Pad(axis,2,7,2,12));
            host.Children.Add(legend);
            host.Children.Add(U.Pad(U.RuleH(),0,10,0,9));
            host.Children.Add(note);
            host.Children.Add(U.Pad(U.T(L.T("移动鼠标查看读数。缺失的采样留空，退出后清除。"),11.5,U.Muted),0,4));
            var box=U.Box(host,U.Top,14,15,14,U.Track);box.Width=404;Update();return box;
        }
        static void Style(Button[] buttons,int on)
        {
            for(int i=0;i<buttons.Length;i++){
                buttons[i].Background=i==on?U.Soft:U.Canvas;
                ((TextBlock)buttons[i].Content).Foreground=i==on?U.Teal:U.Muted;
            }
        }
        readonly TextBlock[] values=new TextBlock[3];
        internal void Update()
        {
            var now=Clock();int minutes=new[]{5,15,60}[span];
            var set=data.Recent(now,minutes);plot.Points=set;
            plot.Start=set.Length==0?now-60000:Math.Max(now-minutes*60000L,Math.Min(now-30000,set[0].Tick));
            plot.End=now;
            DateTime time=set.Length>0?set[set.Length-1].Time.AddMilliseconds(now-set[set.Length-1].Tick):DateTime.Now;
            begin.Text=time.AddMilliseconds(plot.Start-now).ToString("HH:mm:ss");end.Text=time.ToString("HH:mm:ss");
            Style(modes,plot.Mode);Style(spans,span);
            legend.Children.Clear();
            string unit=plot.Mode==0?" °C":"%";
            for(int j=0;j<(plot.Mode==0?2:3);j++){
                int index=plot.Mode*2+j;
                var line=U.Grid(16,56,-1,0);
                var peak=set.Select(x=>x.Get(index)).Max();
                U.Place(line,U.Dot(HistoryPlot.Colors[j],7));
                U.Place(line,U.T(new[]{"CPU","GPU",L.T("内存")}[j],12.5,U.Text,true),1);
                values[j]=U.Place(line,U.T("",14,HistoryPlot.Colors[j],true,true),2);
                U.Place(line,U.T(L.T("峰值  ")+RateLabel.Numeric(peak,unit),12,U.Muted),3);
                legend.Children.Add(U.Pad(line,4,4,4,4));
            }
            note.Text=set.Length==0?L.T("正在等待硬件采样"):set.Length+L.T(" 个采样点   ·   ")+(plot.Mode==0?L.T("温度  0 – 125 °C"):L.T("占用率  0 – 100%"))+L.T("   ·   最长保留 1 小时");
            plot.Select(plot.CursorIndex>=0&&plot.CursorIndex<set.Length?plot.CursorIndex:-1);
        }
        void Inspect(int index)
        {
            var set=plot.Points;
            stamp.Text=index<0?L.T("最新采样"):set[index].Time.ToString("HH:mm:ss");
            int row=index<0?set.Length-1:index;
            for(int i=0;i<(plot.Mode==0?2:3);i++)
                values[i].Text=row<0?"—":RateLabel.Numeric(set[row].Get(plot.Mode*2+i),plot.Mode==0?" °C":"%");
        }
    }
}
