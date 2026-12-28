using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Media;

namespace HardwarePanel
{
    internal struct RateLabel
    {
        internal readonly string Value, Unit;
        internal RateLabel(string value,string unit){Value=value;Unit=unit;}
        public override string ToString(){return Unit.Length==0?Value:Value+" "+Unit;}
        static readonly string[] ByteUnits={"B","KB","MB","GB","TB","PB","EB"};
        static readonly string[] BitUnits={"bps","Kbps","Mbps","Gbps","Tbps","Pbps","Ebps"};
        static RateLabel Label(double? n,bool bits,bool rate)
        {
            if(!n.HasValue || n<0 || double.IsNaN(n.Value) || double.IsInfinity(n.Value))
                return new RateLabel("—","");
            double v=n.Value*(bits?8.0:1.0),step=bits?1000:1024;
            int i=0;
            while(v>=step && i<ByteUnits.Length-1){v/=step;i++;}
            string format=i==0||v>=100?"0":v>=10?"0.0":"0.00";
            string value=v.ToString(format,CultureInfo.InvariantCulture);
            if(value==step.ToString(CultureInfo.InvariantCulture) && i<ByteUnits.Length-1){i++;value="1.00";}
            return new RateLabel(value,bits?BitUnits[i]:ByteUnits[i]+(rate?"/s":""));
        }
        internal static RateLabel Rate(double? v,bool bits){return Label(v,bits,true);}
        internal static string Bytes(double n){return Label(n,false,false).ToString();}
        internal static string Numeric(double? n,string unit="",string format="0")
        {
            return n.HasValue?n.Value.ToString(format,CultureInfo.InvariantCulture)+unit:"—";
        }
    }

    internal sealed class TrafficHistory
    {
        internal const long Span=60000;
        internal readonly List<NetFrame> Items=new List<NetFrame>();
        internal NetFrame Current {get{return Items.Count==0?null:Items[Items.Count-1];}}
        internal void Add(NetFrame frame)
        {
            if(Current!=null && frame.Millis<=Current.Millis)return;
            if(Current!=null && frame.Millis-Current.Millis>3500)frame.Gap=true;
            Items.Add(frame);
            Items.RemoveAll(f=>f.Millis<frame.Millis-Span);
        }
        internal double Duration
        {
            get {return Items.Count<2?10000:Math.Max(10000,Current.Millis-Items[0].Millis);}
        }
    }

    internal sealed class Spark : FrameworkElement
    {
        readonly TrafficHistory history;
        readonly bool down;
        readonly SolidColorBrush color;
        readonly LinearGradientBrush fill;
        readonly Pen line;
        readonly Pen grid=new Pen(U.Faint(U.Muted,42),0.8){DashStyle=new DashStyle(new double[]{3,4},0)};
        double? hover;
        internal Action<NetFrame> Highlight;
        internal Spark(TrafficHistory data,bool download,SolidColorBrush accent)
        {
            history=data;down=download;color=accent;
            line=new Pen(color,1.85){StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round,LineJoin=PenLineJoin.Round};
            fill=new LinearGradientBrush(U.Faint(color,70).Color,U.Faint(color,3).Color,90);
            MouseMove+=delegate(object sender,System.Windows.Input.MouseEventArgs e){
                hover=e.GetPosition(this).X;Refresh();};
            MouseLeave+=delegate{hover=null;Refresh();};
        }
        double? Value(NetFrame f){return down?f.Down:f.Up;}
        double X(NetFrame f)
        {
            return ActualWidth-4-(ActualWidth-7)*(history.Current.Millis-f.Millis)/history.Duration;
        }
        NetFrame Nearest()
        {
            if(!hover.HasValue)return null;
            double min=double.MaxValue;
            NetFrame result=null;
            foreach(var f in history.Items)
            {
                double d=Math.Abs(X(f)-hover.Value);
                if(d<min){result=f;min=d;}
            }
            return result;
        }
        internal void Refresh()
        {
            if(Highlight!=null)Highlight(Nearest());
            InvalidateVisual();
        }
        void Trace(DrawingContext dc,List<Point> points,double floor)
        {
            if(points.Count==0)return;
            if(points.Count==1){dc.DrawEllipse(color,null,points[0],1.5,1.5);return;}
            var shape=new StreamGeometry();
            using(var c=shape.Open())
            {
                c.BeginFigure(new Point(points[0].X,floor),true,false);
                c.LineTo(points[0],false,false);
                for(int i=1;i<points.Count;i++)
                {
                    Point prev=points[i-1],pt=points[i];
                    double dx=(pt.X-prev.X)*0.30;
                    c.BezierTo(new Point(prev.X+dx,prev.Y),new Point(pt.X-dx,pt.Y),pt,true,false);
                }
                c.LineTo(new Point(points[points.Count-1].X,floor),false,false);
            }
            dc.DrawGeometry(fill,line,shape);
        }
        protected override void OnRender(DrawingContext dc)
        {
            double w=ActualWidth,h=ActualHeight;
            if(w<15||h<10)return;
            dc.DrawRectangle(Brushes.Transparent,null,new Rect(0,0,w,h));
            double floor=h-4;
            for(int i=0;i<3;i++)
            {
                double y=4+(floor-4)*i*0.5;
                dc.DrawLine(grid,new Point(0,y),new Point(w,y));
            }
            var latest=history.Current;
            if(latest==null)return;
            double max=Math.Max(1,history.Items.Max(f=>Value(f).GetValueOrDefault()));
            Func<NetFrame,Point> pt=f=>new Point(X(f),floor-(floor-9)*Value(f).GetValueOrDefault()/max);
            var points=new List<Point>();
            foreach(var f in history.Items)
            {
                if(f.Gap || !Value(f).HasValue){Trace(dc,points,floor);points.Clear();}
                if(Value(f).HasValue)points.Add(pt(f));
            }
            Trace(dc,points,floor);
            var focus=Nearest();
            if(focus!=null)
                dc.DrawLine(new Pen(U.Faint(color,135),1),new Point(X(focus),2),new Point(X(focus),floor));
            var mark=focus??latest;
            if(Value(mark).HasValue)
            {
                Point target=pt(mark);
                dc.DrawEllipse(U.Faint(color,42),null,target,4.5,4.5);
                dc.DrawEllipse(color,new Pen(U.Top,1),target,2.9,2.9);
            }
        }
    }
}
