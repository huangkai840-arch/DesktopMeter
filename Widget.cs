using System;
using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

namespace HardwarePanel
{
    internal sealed class TrafficColumn
    {
        readonly bool down;
        readonly TrafficHistory history;
        readonly TextBlock number,unit,totalLabel,total;
        readonly Spark chart;
        bool bits;
        internal readonly Grid Body;
        internal TrafficColumn(TrafficHistory data,bool download)
        {
            history=data;down=download;
            var c=down?U.Teal:U.Lilac;
            Body=U.Grid();U.Rows(Body,22,39,39,24);
            var title=U.Stack(true,U.Icon(down?"rx":"tx",c,16,2.45),U.Pad(U.T(down?L.T("下载速度"):L.T("上传速度"),12.5,c,true),5));
            U.Place(Body,title);
            number=U.T("—",31,U.White,true,true);
            unit=U.T("",13,U.Text,true,true);
            var rate=U.Stack(true,number,U.Pad(unit,6,10));
            var fit=new Viewbox { StretchDirection=StretchDirection.DownOnly,Stretch=Stretch.Uniform,Child=rate,
                HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Center };
            U.Place(Body,fit,0,1);
            chart=U.Place(Body,new Spark(history,down,c),0,2);
            totalLabel=U.T(L.T("本次累计"),11.5,U.Muted); total=U.T("—",12,U.Text,true,true);
            var totals=U.Place(Body,U.Pad(U.Stack(true,totalLabel,U.Pad(total,7)),0,3),0,3);
            totals.ToolTip=L.T("本次启动以来的")+(down?L.T("下载"):L.T("上传"))+L.T("流量，退出时清零");
            chart.Highlight=Highlight;
            Body.VerticalAlignment=VerticalAlignment.Center;
        }
        void Highlight(NetFrame frame)
        {
            var latest=history.Current;
            if(latest==null)return;
            totalLabel.FontFamily=frame!=null?U.Number:U.Body;
            totalLabel.Text=frame!=null?frame.Time.ToString("HH:mm:ss"):L.T("本次累计");
            total.Text=frame!=null?RateLabel.Rate(down?frame.Down:frame.Up,bits).ToString():
                RateLabel.Bytes(down?latest.Downloaded:latest.Uploaded);
        }
        internal void Draw(bool inBits)
        {
            bits=inBits;
            var f=history.Current;
            if(f==null)return;
            var label=RateLabel.Rate(down?f.Down:f.Up,bits);
            number.Text=label.Value;unit.Text=label.Unit;
            chart.Refresh();
        }
    }

    internal sealed class ResourceRow
    {
        internal readonly Grid Body;
        readonly bool cpu;
        readonly TextBlock usage,temp,rpm;
        readonly Border fill;
        internal ResourceRow(bool isCpu)
        {
            cpu=isCpu;
            var color=cpu?U.Teal:U.Lilac;
            Body=U.Grid(61,42,-1,61,104);
            U.Place(Body,U.Stack(true,U.Icon(cpu?"chip":"gpu",color,17),U.Pad(U.T(cpu?"CPU":"GPU",13.5,U.White,true,true),8)));
            usage=U.Place(Body,U.Right(U.T("—",13.5,U.Text,true,true)),1);
            fill=U.Box(null,color,2.5);fill.HorizontalAlignment=HorizontalAlignment.Left;fill.Width=0;
            var track=U.Pad(U.Box(fill,U.Track,2.5),10,0,4);
            track.Height=5;track.VerticalAlignment=VerticalAlignment.Center;
            U.Place(Body,track,2);
            track.SizeChanged+=delegate{fill.Width=track.ActualWidth*fraction;};
            temp=U.Place(Body,U.Right(U.T("—",14,U.White,true,true)),3);
            rpm=U.T("—",13.5,U.White,true,true);
            U.Place(Body,U.Right(U.Stack(true,U.Icon("fan",U.Muted,15.5),U.Pad(rpm,5),U.Pad(U.T("RPM",10.5,U.Muted,true,true),4,2))),4);
        }
        double fraction;
        internal void Alarm(bool busy,bool hot)
        {
            usage.Foreground=busy?U.Red:U.Text;
            temp.Foreground=hot?U.Red:U.White;
        }
        internal void Draw(Sample s,Machine machine)
        {
            double? load=cpu?s.CpuLoad:s.GpuLoad,heat=cpu?s.CpuTemp:s.GpuTemp;
            usage.Text=RateLabel.Numeric(load,"%");fraction=Math.Max(0,Math.Min(1,load.GetValueOrDefault()/100.0));
            fill.Width=((Border)fill.Parent).ActualWidth*fraction;
            temp.Text=RateLabel.Numeric(heat,"°C");temp.Foreground=heat>=95?U.Amber:U.White;
            rpm.Text=RateLabel.Numeric(cpu?s.CpuRpm:s.GpuRpm,"","#,##0");
            string hardware=cpu?machine.Processor+"  ·  "+RateLabel.Numeric(s.CpuGHz," GHz","0.00"):
                s.Card+"  ·  "+RateLabel.Numeric(s.GpuMHz," MHz")+"  ·  "+RateLabel.Numeric(s.Watts," W","0.0");
            int slot=cpu?0:2;
            Body.ToolTip=hardware+"\n"+L.T(machine.Mainboard)+"\n"+(s.Sensors==null?L.T(cpu?s.EcStatus:s.GpuStatus):
                L.T("温度   ")+s.Sensors.Describe(slot)+L.T("\n风扇   ")+s.Sensors.Describe(slot+1)+L.T("\nCtrl + S   主板与传感器"));
        }
    }

    internal partial class Widget
    {
        internal const int Width=362,Height=304,StripWidth=288,StripHeight=42;
        internal readonly Border Full,Strip;
        internal readonly TrafficHistory History;
        internal readonly Machine Machine;
        internal readonly Button Pin,Mode,More,Exit,Expand,Maximize,MaximizeBar;
        internal readonly ResourceRow Cpu,Gpu;
        readonly TrafficColumn download,upload;
        readonly TextBlock link,ram,vram,hz,thinDown,thinUp;
        readonly Ellipse dot;
        Brush surface;
        readonly Grid root,bar;
        readonly FrameworkElement[] barCells=new FrameworkElement[2];
        readonly TextBlock[] readings=new TextBlock[Fields.Names.Length];
        DisplayData layout=new DisplayData();
        Grid custom;
        Warnings alarms;
        internal bool Mini;
        internal bool Bits;
        internal Sample LastSample;
        internal FrameSample Frames=new FrameSample();
        internal void SetFrames(FrameSample value){Frames=value;RefreshFields();}
        internal Widget(Action pin,Action toggle,Action menu,Action exit,Widget previous=null,Action showDashboard=null)
        {
            History=previous==null?new TrafficHistory():previous.History;
            Machine=previous==null?new Machine():previous.Machine;
            if(previous!=null){Frames=previous.Frames;LastSample=previous.LastSample;}
            surface=new LinearGradientBrush(Color.FromRgb(22,32,46),Color.FromRgb(13,20,31),87);
            root=U.Grid();U.Rows(root,44,1,139,1,77,1,39);
            Full=U.Box(root,surface,16,0,0,U.Track);
            Full.Width=Width;Full.Height=Height;
            var head=U.Place(root,U.Pad(U.Grid(0,-1,0),16,0,9));
            U.Place(head,U.Stack(true,U.Mark(21),U.Pad(U.T(L.T("桌面监控"),L.English?12.5:14,U.White,true),8)));
            link=U.T(L.T("连接中"),11.5,U.Muted);
            dot=U.Dot(U.Muted,6);
            var network=U.Grid(0,-1);
            U.Place(network,dot);
            U.Place(network,U.Pad(link,6),1);
            U.Place(head,U.Pad(network,L.English?7:14,0,4),1);
            Pin=U.Btn(U.Icon("pin",U.Teal,16.5),L.T("切换置顶"),pin,28,28);
            Mode=U.Btn(U.Icon("fold",U.Text,16),L.T("收起为迷你条   Ctrl+M"),toggle,28,28);
            More=U.Btn(U.Icon("menu",U.Text,18,3.1),L.T("主板与传感器、屏幕位置和显示选项"),menu,28,28);
            Exit=U.Btn(U.Icon("close",U.Text,16),L.T("退出桌面监控"),exit,28,28,null,U.RedButton);
            Action open=showDashboard??delegate{};
            Maximize=U.Btn(U.Icon("max",U.Text,17),L.T("最大化概览")+"   Ctrl+Enter",open,28,28);
            U.Place(head,U.Stack(true,Pin,Mode,More,Maximize,Exit),2);
            U.Place(root,U.Pad(U.RuleH(),15,0,15),0,1);
            var rates=U.Place(root,U.Pad(U.Grid(-1,34,-1),18,0,18),0,2);
            download=new TrafficColumn(History,true);upload=new TrafficColumn(History,false);
            U.Place(rates,download.Body);
            U.Place(rates,U.RuleV(108),1);
            U.Place(rates,upload.Body,2);
            U.Place(root,U.Pad(U.RuleH(),15,0,15),0,3);
            var metrics=U.Place(root,U.Pad(U.Grid(),17,4,17,4),0,4);
            U.Rows(metrics,-1,-1);
            Cpu=new ResourceRow(true);Gpu=new ResourceRow(false);
            U.Place(metrics,Cpu.Body);U.Place(metrics,Gpu.Body,0,1);
            U.Place(root,U.Pad(U.RuleH(),15,0,15),0,5);
            var footer=U.Place(root,U.Pad(U.Grid(-1,1,-1,1,-1),8,0,8),0,6);
            ram=U.T("—",13,U.White,true,true);vram=U.T("—",13,U.White,true,true);
            hz=U.T("—",13,U.White,true,true);
            U.Place(footer,U.Center(U.Stack(true,U.Label("ram",L.T("内存"),U.Muted,11.5,15),U.Pad(ram,6))));
            U.Place(footer,U.RuleV(13),1);
            U.Place(footer,U.Center(U.Stack(true,U.Label("layers",L.Traditional?L.T("顯存"):L.T("显存"),U.Muted,11.5,15),U.Pad(vram,6))),2);
            U.Place(footer,U.RuleV(13),3);
            U.Place(footer,U.Center(U.Stack(true,U.Icon("display",U.Muted,15),U.Pad(hz,7))),4);

            bar=U.Pad(U.Grid(-1,1,-1,29,29),7,0,5);
            Strip=U.Box(bar,surface,13,0,0,U.Track);
            Strip.Width=StripWidth;Strip.Height=StripHeight;
            thinDown=U.T("—",14.5,U.White,true,true);thinUp=U.T("—",14.5,U.White,true,true);
            U.Place(bar,U.Center(U.Stack(true,U.Icon("rx",U.Teal,17,2.55),U.Pad(thinDown,5))));
            U.Place(bar,U.RuleV(16),1);
            U.Place(bar,U.Center(U.Stack(true,U.Icon("tx",U.Lilac,17,2.55),U.Pad(thinUp,5))),2);
            Expand=U.Place(bar,U.Btn(U.Icon("unfold",U.Text,16.5),L.T("展开桌面监控   Ctrl+M"),toggle,27,28,U.Soft),3);
            MaximizeBar=U.Place(bar,U.Btn(U.Icon("full",U.Teal,16),L.T("最大化概览")+"   Ctrl+Enter",open,27,28),4);
            foreach(var button in new[]{Pin,Mode,More,Exit,Expand,Maximize,MaximizeBar})button.MouseEnter+=Fade;
        }
        internal void Configure(DisplayData data)
        {
            layout=data;
            if(custom!=null){root.Children.Remove(custom);custom=null;}
            Array.Clear(readings,0,readings.Length);
            var heights=new int[]{44,1,139,1,77,1,39};
            bool rates=!layout.Custom||layout.Charts;
            if(!rates){heights[1]=0;heights[2]=0;}
            if(layout.Custom){heights[4]=((layout.Panel.Length+1)/2)*36+10;heights[5]=0;heights[6]=0;}
            int sum=2;
            for(int i=0;i<heights.Length;i++){root.RowDefinitions[i].Height=new GridLength(heights[i]);sum+=heights[i];}
            foreach(FrameworkElement part in root.Children)
            {
                int row=Grid.GetRow(part);
                part.Visibility=(row==1||row==2)&&!rates||row>=4&&layout.Custom?Visibility.Collapsed:Visibility.Visible;
            }
            Full.Height=layout.Custom?sum:Height;
            if(layout.Custom)
            {
                custom=U.Place(root,U.Pad(U.Grid(-1,1,-1),9,5,9,5),0,4);
                for(int i=0;i<layout.Panel.Length;i++)
                {
                    int k=layout.Panel[i];
                    if(i%2==0)U.Rows(custom,36);
                    var line=U.Grid(22,0,-1);
                    U.Place(line,U.Icon(Fields.Icons[k],Fields.Color(k),15));
                    U.Place(line,U.T(Fields.Names[k],11.5,U.Muted),1);
                    var number=U.T("—",13.5,U.White,true,true);readings[k]=number;
                    U.Place(line,U.Pad(U.Right(Fields.Fit(number)),5),2);
                    bool single=i%2==0&&i==layout.Panel.Length-1;
                    U.Place(custom,U.Pad(line,7,0,7),i%2*2,i/2,single?3:1);
                    if(i%2==1)U.Place(custom,U.RuleV(17),1,i/2);
                }
            }
            for(int i=0;i<2;i++)
            {
                int id=layout.Bar[i];
                var label=i==0?thinDown:thinUp;
                var parent=label.Parent as Panel;
                if(parent!=null)parent.Children.Remove(label);
                if(barCells[i]==null)barCells[i]=(FrameworkElement)bar.Children[i==0?0:1];
                bar.Children.Remove(barCells[i]);
                var child=Fields.Fit(U.Stack(true,U.Icon(Fields.Icons[id],Fields.Color(id),17,2.2),U.Pad(label,5)));
                child.Margin=new Thickness(3,0,3,0);
                Grid.SetColumn(child,i*2);
                bar.Children.Add(child);barCells[i]=child;
            }
            RefreshFields();PaintNetwork();
        }
        void RefreshFields()
        {
            foreach(int id in layout.Panel)
            {
                var label=readings[id];if(label==null)continue;
                label.Text=Fields.Read(id,this);
                if(id==20)label.ToolTip=Frames.Name;
                if(id==17&&LastSample!=null)label.ToolTip=LastSample.Display;
                if(id==18||id==19||id==21)label.ToolTip=L.T("Windows 前台进程绘图统计 · 最近采样间隔的平均值\n无可用帧计数时显示 —，不以屏幕刷新率代替");
                label.Foreground=Fields.Warn(id,alarms)?U.Red:U.White;
            }
            thinDown.Text=Fields.Read(layout.Bar[0],this,true);
            thinUp.Text=Fields.Read(layout.Bar[1],this,true);
            thinDown.Foreground=Fields.Warn(layout.Bar[0],alarms)?U.Red:U.White;
            thinUp.Foreground=Fields.Warn(layout.Bar[1],alarms)?U.Red:U.White;
        }
        internal void Appearance(bool pinned,double opacity,bool bits)
        {
            SetBackgroundOpacity(opacity);
            Pin.Content=U.Icon("pin",pinned?U.Teal:U.Muted,16.5,pinned?2.1:1.7);
            Pin.Background=pinned?U.Faint(U.Teal,23):Brushes.Transparent;
            Pin.ToolTip=pinned?L.T("取消置顶   Ctrl+T"):L.T("窗口置顶   Ctrl+T");
            AutomationProperties.SetName(Pin,(string)Pin.ToolTip);
            Bits=bits;
            PaintNetwork();
        }
        string activeAlarm="";
        internal void SetBackgroundOpacity(double opacity){surface.Opacity=opacity;PaintEdge();}
        internal void PaintWarnings(Warnings state)
        {
            activeAlarm=L.Alert(state.Current);
            alarms=state;RefreshFields();
            Cpu.Alarm(state.Active(0),state.Active(2));Gpu.Alarm(false,state.Active(3));
            ram.Foreground=state.Active(1)?U.Red:U.White;
            if(activeAlarm.Length==0&&pulse!=null)FinishPulse();else if(pulse==null)PaintEdge();
            if(activeAlarm.Length>0||link.Text==L.T("报警"))PaintNetwork();
        }
        internal void Accept(NetFrame frame)
        {
            History.Add(frame);
            PaintNetwork();
        }
        internal void PaintNetwork()
        {
            var f=History.Current;
            if(f==null)return;
            dot.Fill=f.Connected?U.Good:U.Amber;
            link.Text=L.T(f.Link);
            link.ToolTip=L.T(f.Description)+L.T("\n网速取自本机网卡的实时收发流量");
            if(!Mini&&(!layout.Custom||layout.Charts)){download.Draw(Bits);upload.Draw(Bits);}
            RefreshFields();
            if(activeAlarm.Length>0){link.Text=L.T("报警");link.ToolTip=activeAlarm;dot.Fill=U.Red;}
            Strip.ToolTip=(activeAlarm.Length>0?activeAlarm+"\n":"")+L.T(f.Link)+"   ·   "+L.T(Fields.Names[layout.Bar[0]])+" "+Fields.Read(layout.Bar[0],this)+"    "+L.T(Fields.Names[layout.Bar[1]])+" "+Fields.Read(layout.Bar[1],this)+
                L.T("\n本次下载 ")+RateLabel.Bytes(f.Downloaded)+L.T("    本次上传 ")+RateLabel.Bytes(f.Uploaded)+L.T("\n双击展开，右键设置");
        }
        internal void Accept(Sample s)
        {
            LastSample=s;
            RefreshFields();
            if(layout.Custom||Mini)return;
            Cpu.Draw(s,Machine);Gpu.Draw(s,Machine);
            ram.Text=RateLabel.Numeric(s.RamPct,"%");
            vram.Text=RateLabel.Numeric(s.VramPct,"%");
            hz.Text=s.Hz>0?s.Hz+" Hz":"—";
            ram.ToolTip=L.T("内存  ")+RateLabel.Numeric(s.RamUsed,"","0.0")+" / "+RateLabel.Numeric(s.RamTotal," GB","0.0");
            vram.ToolTip=L.T("显存  ")+RateLabel.Numeric(s.VramUsed,"","0.0")+" / "+RateLabel.Numeric(s.VramTotal," GB","0.0");
            hz.ToolTip=s.Hz>0?s.Display+"  "+s.Width+" × "+s.Height+"   "+s.Hz+" Hz":L.T("屏幕刷新率不可用");
        }
    }
}
