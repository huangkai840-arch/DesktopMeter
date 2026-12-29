using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace HardwarePanel
{
    internal static class Paint
    {
        internal static FormattedText Words(string str,double size,Brush brush,bool bold=false,bool zh=false)
        {
            return new FormattedText(str,CultureInfo.InvariantCulture,FlowDirection.LeftToRight,
                new Typeface(zh?U.Body:bold?U.Strong:U.Number,FontStyles.Normal,FontWeights.Normal,FontStretches.Normal),size,brush,1.0);
        }
        internal static void Text(DrawingContext dc,string str,double sz,Brush b,double x,double y,double align=0,bool bold=false,bool zh=false)
        {
            var f=Words(str,sz,b,bold,zh);
            dc.DrawText(f,new Point(x-align*f.Width,y-f.Height/2));
        }
        internal static Pen Stroke(Brush b,double w)
        {
            return new Pen(b,w){StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round,LineJoin=PenLineJoin.Round};
        }
    }

    internal sealed class LevelBar : FrameworkElement
    {
        double? amount;
        SolidColorBrush color;
        internal LevelBar(SolidColorBrush accent,double h=6){color=accent;Height=h;VerticalAlignment=VerticalAlignment.Center;}
        internal void Show(double? v,SolidColorBrush accent=null)
        {
            if(v==amount && (accent==null||accent==color))return;
            amount=v; if(accent!=null)color=accent;
            InvalidateVisual();
        }
        protected override void OnRender(DrawingContext dc)
        {
            double w=ActualWidth,h=ActualHeight,r=h/2;
            dc.DrawRoundedRectangle(U.Track,null,new Rect(0,0,w,h),r,r);
            if(amount>0)
            {
                double x=Math.Min(w,Math.Max(h,amount.Value*w/100));
                dc.DrawRoundedRectangle(new LinearGradientBrush(U.Faint(color,185).Color,color.Color,0),null,new Rect(0,0,x,h),r,r);
            }
        }
    }
    internal sealed class Dial : FrameworkElement
    {
        readonly SolidColorBrush accent;
        readonly string caption;
        double? current;
        const double Start=139, Sweep=262, Radius=65;
        internal Dial(SolidColorBrush color,string label)
        {
            Width=166;Height=146;accent=color;caption=L.T(label);
        }
        internal void Show(double? v,string source)
        {
            if(current!=v){current=v;InvalidateVisual();}
            ToolTip=source+"\n"+L.T("表盘范围 0 至 110 °C，数字显示实时读数");
        }
        static Point P(double a,double r)
        {
            double rad=a*Math.PI/180;
            return new Point(83+Math.Cos(rad)*r,82+Math.Sin(rad)*r);
        }
        static StreamGeometry Arc(double sweep)
        {
            var g=new StreamGeometry();
            using(var c=g.Open())
            {
                c.BeginFigure(P(Start,Radius),false,false);
                c.ArcTo(P(Start+sweep,Radius),new Size(Radius,Radius),0,sweep>180,SweepDirection.Clockwise,true,false);
            }
            g.Freeze(); return g;
        }
        protected override void OnRender(DrawingContext dc)
        {
            double f=Math.Max(0,Math.Min(1,current.GetValueOrDefault()/110));
            var hi=current>=95?U.Amber:accent;
            for(int i=0;i<=44;i++)
            {
                bool major=i%4==0;
                double a=Start+Sweep*i/44.0;
                var b=i/44.0<=f && current.HasValue?U.Faint(hi,major?(byte)180:(byte)90):U.Faint(U.Subtle,major?(byte)125:(byte)65);
                dc.DrawLine(Paint.Stroke(b,major?1.6:1),P(a,74),P(a,major?79:77));
            }
            dc.DrawGeometry(null,Paint.Stroke(U.Track,9.5),Arc(Sweep));
            if(f>0)
            {
                var line=new LinearGradientBrush(U.Faint(hi,145).Color,hi.Color,new Point(0.1,1),new Point(0.68,0.2));
                dc.DrawGeometry(null,Paint.Stroke(line,9.5),Arc(Sweep*f));
                dc.DrawEllipse(U.White,null,P(Start+Sweep*f,Radius),2.4,2.4);
            }
            string value=current.HasValue?current.Value.ToString("0"):"—";
            var num=Paint.Words(value,value.Length>2?42:49,U.White,true);
            var unit=Paint.Words("°C",18,hi,true);
            double left=83-(num.Width+unit.Width+3)/2;
            dc.DrawText(num,new Point(left,75-num.Height/2));
            dc.DrawText(unit,new Point(left+num.Width+3,55));
            Paint.Text(dc,caption,12.5,U.Text,83,111,0.5,false,true);
        }
    }

    // A compact illustration of the active display. The adjacent text contains the measured mode.
    internal sealed class DisplayGlyph : FrameworkElement
    {
        internal DisplayGlyph(){Width=93;Height=66;}
        protected override void OnRender(DrawingContext dc)
        {
            var edge=Paint.Stroke(U.Faint(U.Blue,185),1.8);
            dc.DrawLine(edge,new Point(46,51),new Point(46,59));
            dc.DrawLine(edge,new Point(33,60),new Point(59,60));
            dc.DrawRoundedRectangle(U.Faint(U.Blue,10),edge,new Rect(3,3,86,48),5,5);
            dc.PushClip(new RectangleGeometry(new Rect(7,7,78,40),2,2));
            dc.DrawRectangle(new LinearGradientBrush(Color.FromRgb(33,74,112),Color.FromRgb(21,37,68),32),null,new Rect(7,7,78,40));
            for(int i=0;i<13;i++)
            {
                double y=23+i*2.35;
                var line=new StreamGeometry();
                using(var ctx=line.Open())
                {
                    ctx.BeginFigure(new Point(5,y),false,false);
                    ctx.BezierTo(new Point(47,y-28+i*2),new Point(44,y+28-i*3),new Point(89,6+i*2.5),true,false);
                }
                dc.DrawGeometry(null,Paint.Stroke(new LinearGradientBrush(U.Faint(U.Teal,190).Color,U.Faint(U.Blue,185).Color,0),1),line);
            }
            dc.Pop();
        }
    }

    internal class Trend : FrameworkElement
    {
        readonly List<Sample> history;
        int mode, seconds=60;
        double? mouse;
        internal int Mode { get{return mode;} set {mode=value;InvalidateVisual();} }
        internal int Seconds { get{return seconds;} set {seconds=value;InvalidateVisual();} }
        internal Trend(List<Sample> samples)
        {
            history=samples;
            MouseMove+=delegate(object sender,MouseEventArgs e){mouse=e.GetPosition(this).X;InvalidateVisual();};
            MouseLeave+=delegate{mouse=null;InvalidateVisual();};
        }
        internal List<Sample> VisibleSamples()
        {
            if(history.Count==0)return new List<Sample>();
            long from=history[history.Count-1].Millis-seconds*1000L;
            int first=history.FindIndex(x=>x.Millis>=from);
            return history.GetRange(first,history.Count-first);
        }
        internal string Format(double? v)
        {
            return !v.HasValue?"—":v.Value.ToString("0",CultureInfo.InvariantCulture)+(mode==0?" °C":mode==1?" RPM":"%");
        }
        static void PlotSegment(DrawingContext dc,List<Point> pts,SolidColorBrush accent,double floor)
        {
            if(pts.Count==0)return;
            if(pts.Count==1){dc.DrawEllipse(accent,null,pts[0],2.4,2.4);return;}
            var area=new StreamGeometry();
            var path=new StreamGeometry();
            using(var a=area.Open())
            using(var p=path.Open())
            {
                a.BeginFigure(new Point(pts[0].X,floor),true,true);
                a.LineTo(pts[0],false,false);
                p.BeginFigure(pts[0],false,false);
                for(int i=1;i<pts.Count;i++)
                {
                    Point L=pts[i-1],R=pts[i];
                    double offset=Math.Min((R.X-L.X)*0.32,12);
                    var c1=new Point(L.X+offset,L.Y);var c2=new Point(R.X-offset,R.Y);
                    p.BezierTo(c1,c2,R,true,false);
                    a.BezierTo(c1,c2,R,false,false);
                }
                a.LineTo(new Point(pts[pts.Count-1].X,floor),false,false);
            }
            dc.DrawGeometry(new LinearGradientBrush(U.Faint(accent,44).Color,U.Faint(accent,1).Color,90),null,area);
            dc.DrawGeometry(null,Paint.Stroke(accent,2.15),path);
        }
        protected override void OnRender(DrawingContext dc)
        {
            double w=ActualWidth,h=ActualHeight;
            if(w<190||h<70) return;
            dc.DrawRectangle(Brushes.Transparent,null,new Rect(0,0,w,h));
            var samples=VisibleSamples();
            string unit=mode==0?"°C":mode==1?"RPM":"%";
            double left=mode==1?69:47,right=w-9,top=12,bottom=h-25;
            var values=samples.SelectMany(x=>new[]{x.Value(mode,true),x.Value(mode,false)}).Where(x=>x.HasValue).Select(x=>x.Value).ToList();
            double low=0,high=100;
            if(mode!=2 && values.Count>0)
            {
                double min=values.Min(),max=values.Max(),step=mode==1?250:5;
                double spread=Math.Max(step,Math.Ceiling((max-min+step*1.4)/(step*4))*step);
                low=Math.Max(0,Math.Floor(((min+max)/2-2*spread)/step)*step);
                if(low+4*spread<max+step*0.25)low+=step;
                low=Math.Max(0,Math.Min(low,Math.Floor(min/step)*step));
                high=low+spread*4;
            }
            else if(mode==1)high=4000;
            var grid=new Pen(U.Rule,1){DashStyle=new DashStyle(new double[]{4,5},0)};
            for(int i=0;i<=4;i++)
            {
                double y=top+(bottom-top)*i/4;
                double v=high-(high-low)*i/4;
                Paint.Text(dc,v.ToString("0")+" "+unit,11.5,U.Muted,left-11,y,1);
                dc.DrawLine(grid,new Point(left,y),new Point(right,y));
            }
            if(samples.Count==0 || values.Count==0)
            {
                Paint.Text(dc,L.T(samples.Count==0?"正在读取传感器…":"这段时间没有可用读数"),14,U.Muted,(left+right)/2,(top+bottom)/2,0.5,false,true);
                return;
            }
            var last=samples[samples.Count-1];
            long elapsed=last.Millis-samples[0].Millis;
            double range=Math.Max(6000,elapsed);
            Func<Sample,double> xFor=s=>right-(last.Millis-s.Millis)*(right-left)/range;
            Func<double,double> yFor=v=>bottom-(v-low)*(bottom-top)/(high-low);
            int labels=(int)Math.Max(2,Math.Min(6,range/1000));
            for(int i=0;i<=labels;i++)
            {
                string clock=last.Time.AddMilliseconds(-range*(labels-i)/labels).ToString("HH:mm:ss");
                double x=left+(right-left)*i/labels;
                Paint.Text(dc,clock,11.5,U.Muted,x,h-7,i==0?0:i==labels?1:0.5);
            }
            foreach(bool cpu in new[]{false,true})
            {
                var color=cpu?U.Teal:U.Lilac;
                var points=new List<Point>();
                foreach(var item in samples)
                {
                    var v=item.Value(mode,cpu);
                    if(!v.HasValue || item.Gap)
                    {
                        PlotSegment(dc,points,color,bottom);
                        points.Clear();
                    }
                    if(v.HasValue)points.Add(new Point(xFor(item),yFor(v.Value)));
                }
                PlotSegment(dc,points,color,bottom);
                if(points.Count!=0)
                {
                    var pt=points[points.Count-1];
                    dc.DrawEllipse(U.Faint(color,38),null,pt,7,7);
                    dc.DrawEllipse(color,Paint.Stroke(U.Tile,1.5),pt,4,4);
                }
            }
            if(mouse.HasValue && mouse>=left-3 && mouse<=right+4)
            {
                double x=mouse.Value,dist=double.MaxValue;
                var nearest=last;
                foreach(var point in samples)
                {
                    double d=Math.Abs(xFor(point)-x);
                    if(d<dist){dist=d;nearest=point;}
                }
                double at=xFor(nearest);
                dc.DrawLine(new Pen(U.Faint(U.Text,135),1),new Point(at,top),new Point(at,bottom));
                double tx=at+175<right?at+13:at-167,ty=Math.Max(1,(bottom+top-79)/2);
                dc.DrawRoundedRectangle(U.Top,new Pen(U.Track,1),new Rect(tx,ty,154,79),9,9);
                Paint.Text(dc,nearest.Time.ToString("HH:mm:ss"),12,U.Muted,tx+12,ty+16,0,true);
                for(int i=0;i<2;i++)
                {
                    double y=ty+39+22*i;
                    var b=i==0?U.Teal:U.Lilac;
                    double? v=nearest.Value(mode,i==0);
                    if(v.HasValue)dc.DrawEllipse(b,Paint.Stroke(U.Tile,1.5),new Point(at,yFor(v.Value)),4,4);
                    Paint.Text(dc,i==0?"CPU":"GPU",13,b,tx+12,y,0,true);
                    Paint.Text(dc,Format(v),13,U.White,tx+141,y,1,true);
                }
            }
        }
    }
}
