using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Automation;

namespace HardwarePanel
{
    internal static class U
    {
        static SolidColorBrush Hex(string value)
        {
            var b=new SolidColorBrush((Color)ColorConverter.ConvertFromString("#"+value));b.Freeze();return b;
        }
        internal static readonly SolidColorBrush
            Canvas=Hex("0B1017"), Top=Hex("10161F"), Tile=Hex("131B26"), Border=Hex("263141"),
            Rule=Hex("273343"), White=Hex("F2F6FC"), Text=Hex("C2CDDD"), Muted=Hex("95A5BB"),
            Subtle=Hex("8294AD"), Hover=Hex("233043"), Track=Hex("293648"),
            Teal=Hex("45E0C1"), Lilac=Hex("AB99FF"), Blue=Hex("6DBBFF"), 
            Amber=Hex("FFBC73"), Red=Hex("FF797A"), Good=Hex("58DBA6"), 
            RedButton=Hex("BA3945"), Ink=Hex("092329"), Soft=Hex("1D2938");
        internal static FontFamily Body {get{return L.Traditional?TraditionalBody:L.English?Number:ChineseBody;}}
        static readonly FontFamily TraditionalBody=new FontFamily("Microsoft JhengHei UI"),ChineseBody=new FontFamily("Microsoft YaHei UI");
        internal static readonly FontFamily
            Number=new FontFamily("Segoe UI"), Strong=new FontFamily("Segoe UI Semibold");
        internal static SolidColorBrush Faint(SolidColorBrush c,byte a)
        {
            Color color=c.Color;color.A=a;
            var b=new SolidColorBrush(color);b.Freeze();return b;
        }
        internal static TextBlock T(string str,double size,Brush brush,bool bold=false,bool numeric=false)
        {
            return new TextBlock { Text=L.T(str),FontFamily=numeric?(bold?Strong:Number):Body,FontWeight=bold && !numeric?FontWeights.Bold:FontWeights.Normal,
                Foreground=brush,FontSize=size,VerticalAlignment=VerticalAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis };
        }
        internal static StackPanel Stack(bool horizontal, params UIElement[] items)
        {
            var p=new StackPanel {Orientation=horizontal?Orientation.Horizontal:Orientation.Vertical,VerticalAlignment=VerticalAlignment.Center};
            foreach(var item in items)p.Children.Add(item);
            return p;
        }
        internal static Grid Grid(params double[] widths)
        {
            var g=new Grid();
            foreach(double w in widths)g.ColumnDefinitions.Add(new ColumnDefinition {Width=Len(w)});
            return g;
        }
        static GridLength Len(double v){return v<0?new GridLength(-v,GridUnitType.Star):v==0?GridLength.Auto:new GridLength(v);}
        internal static void Rows(Grid g,params double[] heights)
        {
            foreach(double h in heights)g.RowDefinitions.Add(new RowDefinition {Height=Len(h)});
        }
        internal static T Place<T>(Grid g,T el,int col=0,int row=0,int span=1) where T:FrameworkElement
        {
            System.Windows.Controls.Grid.SetColumn(el,col);
            System.Windows.Controls.Grid.SetRow(el,row);
            if(span>1)System.Windows.Controls.Grid.SetColumnSpan(el,span);
            g.Children.Add(el); return el;
        }
        internal static T Right<T>(T el) where T: FrameworkElement {el.HorizontalAlignment=HorizontalAlignment.Right;return el;}
        internal static T Center<T>(T el) where T: FrameworkElement {el.HorizontalAlignment=HorizontalAlignment.Center;return el;}
        internal static T Pad<T>(T el,double l,double t=0,double r=0,double b=0) where T: FrameworkElement {el.Margin=new Thickness(l,t,r,b);return el;}
        internal static Border Box(UIElement child,Brush bg,double radius,double x=0,double y=0,Brush stroke=null)
        {
            return new Border { Child=child,CornerRadius=new CornerRadius(radius),Background=bg,Padding=new Thickness(x,y,x,y),
                BorderBrush=stroke,BorderThickness=new Thickness(stroke==null?0:1) };
        }
        internal static Border Card(UIElement child,double x=20,double y=15){return Box(child,Tile,15,x,y,Border);}
        internal static Border RuleV(double height=18){return new Border{Background=Rule,Width=1,Height=height,VerticalAlignment=VerticalAlignment.Center};}
        internal static Border RuleH(){return new Border{Background=Rule,Height=1,VerticalAlignment=VerticalAlignment.Center};}
        internal static Ellipse Dot(Brush brush,int d=7){return new Ellipse{Width=d,Height=d,Fill=brush,VerticalAlignment=VerticalAlignment.Center};}

        static readonly Dictionary<string,string> Symbols = new Dictionary<string,string>{
            {"pin","M8,3 H16 M9,3 L8,11 5,14 V15 H19 V14 L16,11 15,3 M12,15 V22"},
            {"strip","M3,4 H21 M3,20 H21 M7,10 L12,15 17,10"},
            {"fold","M5,6 L12,12 19,6 M5,17 H19"},
            {"unfold","M5,16 L12,9 19,16"},
            {"menu","M5,12 H5.1 M12,12 H12.1 M19,12 H19.1"},
            {"hide","M3,7 H21 V18 H3 Z M8,14 H16"},
            {"opacity","M12,2 A10,10 0 1 1 11.99,2 M12,2 V22 M12,7 H20 M12,12 H22 M12,17 H20"},
            {"units","M2,8 H21 L16,3 M22,16 H3 L8,21"},
            {"back","M11,4 L3,12 11,20 M3,12 H21"},
            {"chip","M6,4 H18 Q20,4 20,6 V18 Q20,20 18,20 H6 Q4,20 4,18 V6 Q4,4 6,4 Z M8,8 H16 V16 H8 Z M8,1 V4 M12,1 V4 M16,1 V4 M8,20 V23 M12,20 V23 M16,20 V23 M1,8 H4 M1,12 H4 M1,16 H4 M20,8 H23 M20,12 H23 M20,16 H23"},
            {"gpu","M1,4 H3 V20 M3,6 H21 Q22,6 22,7 V16 Q22,17 21,17 H3 M7,17 V20 H12 V17 M15,17 V19 H18 V17 M8.3,8.9 A2.6,2.6 0 1 1 8.29,8.9 M16.6,8.9 A2.6,2.6 0 1 1 16.59,8.9"},
            {"fan","M12,10.1 A1.9,1.9 0 1 1 11.99,10.1 M10.7,9.1 C8.6,6.7 9.3,2 13.5,2 C19,2.4 18.7,7.6 14.6,9.8 M14.95,10.8 C17.3,8.6 22,9.4 22,13.5 C21.6,19 16.4,18.7 14.3,14.6 M13.3,14.9 C15.4,17.3 14.7,22 10.5,22 C5,21.6 5.3,16.4 9.4,14.3 M9.05,13.2 C6.7,15.4 2,14.6 2,10.5 C2.4,5 7.6,5.3 9.7,9.4"},
            {"freq","M2,12 H6 L9,4 14,20 17,12 H22"},
            {"power","M14,2 L4,14 H11 L10,22 20,10 H13 Z"},
            {"meter","M3,18 A10,10 0 1 1 21,18 M12,14 L17,9 M6,18 H18 M5,11 L6,12 M12,6 V7"},
            {"ram","M2,6 H22 V17 H2 Z M5,9 V13 M8.5,9 V13 M12,9 V13 M15.5,9 V13 M19,9 V13 M4,17 V19 M7,17 V19 M10,17 V19 M15,17 V19 M18,17 V19 M21,17 V19"},
            {"layers","M12,3 L22,8 12,13 2,8 Z M2,12 L12,17 22,12 M2,16 L12,21 22,16"},
            {"display","M4,4 H20 Q22,4 22,6 V16 Q22,18 20,18 H4 Q2,18 2,16 V6 Q2,4 4,4 Z M12,18 V21 M8,21 H16"},
            {"laptop","M4,16 V5 Q4,4 5,4 H19 Q20,4 20,5 V16 M2,17 H22 L21,20 H3 Z M10,17 V18 H14 V17"},
            {"battery","M3,6.5 H18 Q20,6.5 20,8.5 V15.5 Q20,17.5 18,17.5 H3 Q1,17.5 1,15.5 V8.5 Q1,6.5 3,6.5 Z M23,10 V14 M5,10 V14 M8.5,10 V14 M12,10 V14 M15.5,10 V14"},
            {"clock","M12,2 A10,10 0 1 1 11.99,2 M12,6 V12 L16,14"},
            {"grid","M3,3 H10 V10 H3 Z M14,3 H21 V10 H14 Z M3,14 H10 V21 H3 Z M14,14 H21 V21 H14 Z"},
            {"details","M5,4 H19 Q21,4 21,6 V18 Q21,20 19,20 H5 Q3,20 3,18 V6 Q3,4 5,4 Z M7,8.5 H8 M11,8.5 H17 M7,12 H8 M11,12 H17 M7,15.5 H8 M11,15.5 H17"},
            {"export","M3,15 V19 Q3,21 5,21 H19 Q21,21 21,19 V15 M12,3 V15 M7,10 L12,15 17,10"},
            {"mini","M4,4 H20 Q22,4 22,6 V18 Q22,20 20,20 H4 Q2,20 2,18 V6 Q2,4 4,4 Z M12,11 H19 V17 H12 Z"},
            {"full","M4,10 V4 H10 M4,4 L11,11 M20,14 V20 H14 M20,20 L13,13"},
            {"min","M5,12 H19"},{"max","M5,5 H19 V19 H5 Z"},{"restore","M8,8 V4 H20 V16 H16 M4,8 H16 V20 H4 Z"},
            {"close","M5,5 L19,19 M5,19 L19,5"},{"down","M6,9 L12,15 18,9"},
            {"pause","M8,5 V19 M16,5 V19"},{"play","M7,4 L20,12 7,20 Z"},
            {"chart","M3,4 V20 H22 M6,14 L11,9 15,12 21,5"},
            {"storage","M4,5 H20 L22,14 V18 Q22,20 20,20 H4 Q2,20 2,18 V14 Z M2,14 H22 M16,17 H16.2 M19,17 H19.2"},
            {"rx","M12,3 V20 M5,13 L12,20 19,13"},{"tx","M12,21 V4 M5,11 L12,4 19,11"},
            {"chev","M9,5 L16,12 9,19"},{"info","M12,2 A10,10 0 1 1 11.99,2 M12,11 V17 M12,7 V7.3"},
            {"copy","M9,9 H21 V21 H9 Z M15,6 V3 H3 V15 H6"},
            {"check","M4,12 L9,17 20,6"}
        };
        internal static Viewbox Icon(string name,Brush brush,double size=18,double stroke=1.8)
        {
            var g=new Grid{Width=24,Height=24};
            g.Children.Add(new Path{Data=Geometry.Parse(Symbols[name]),Stroke=brush,StrokeThickness=stroke,
                StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round,StrokeLineJoin=PenLineJoin.Round,
                Fill=name=="play"?brush:null});
            return new Viewbox {Width=size,Height=size,Child=g,VerticalAlignment=VerticalAlignment.Center};
        }
        internal static Viewbox Mark(double size)
        {
            var g=new Grid {Width=32,Height=32};
            g.Children.Add(Box(null,new LinearGradientBrush(Color.FromRgb(99,249,206),Color.FromRgb(97,172,255),57),8));
            g.Children.Add(new Path {Data=Geometry.Parse("M10.5,7 V24 M5.5,19 L10.5,24 15.5,19 M21.5,25 V8 M16.5,13 L21.5,8 26.5,13"),
                Stroke=Ink,StrokeThickness=2.9,StrokeLineJoin=PenLineJoin.Round,StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round});
            return new Viewbox {Child=g,Width=size,Height=size,VerticalAlignment=VerticalAlignment.Center};
        }
        static ControlTemplate basicTemplate;
        static ControlTemplate Template(Brush over,double radius)
        {
            bool basic=over==Hover&&radius==7;
            if(basic&&basicTemplate!=null)return basicTemplate;
            var t=new ControlTemplate(typeof(Button));
            var b=new FrameworkElementFactory(typeof(Border));
            b.Name="Surface";
            b.SetValue(System.Windows.Controls.Border.CornerRadiusProperty,new CornerRadius(radius));
            b.SetValue(System.Windows.Controls.Border.BackgroundProperty,new TemplateBindingExtension(Control.BackgroundProperty));
            b.SetValue(System.Windows.Controls.Border.PaddingProperty,new TemplateBindingExtension(Control.PaddingProperty));
            var cp=new FrameworkElementFactory(typeof(ContentPresenter));
            cp.SetValue(FrameworkElement.HorizontalAlignmentProperty,HorizontalAlignment.Center);
            cp.SetValue(FrameworkElement.VerticalAlignmentProperty,VerticalAlignment.Center);
            b.AppendChild(cp);t.VisualTree=b;
            var highlight=new Trigger{Property=UIElement.IsMouseOverProperty,Value=true};
            highlight.Setters.Add(new Setter(System.Windows.Controls.Border.BackgroundProperty,over,"Surface"));t.Triggers.Add(highlight);
            var pressed=new Trigger{Property=Button.IsPressedProperty,Value=true};
            pressed.Setters.Add(new Setter(UIElement.OpacityProperty,0.72));t.Triggers.Add(pressed);
            if(basic)basicTemplate=t;
            return t;
        }
        internal static Button Btn(UIElement content,string label,Action action,double w=double.NaN,double h=32,Brush bg=null,Brush hover=null,double r=7)
        {
            var b=new Button { Content=content,Width=w,Height=h,Background=bg??Brushes.Transparent,Cursor=Cursors.Hand,
                Template=Template(hover??Hover,r),ToolTip=L.T(label),VerticalAlignment=VerticalAlignment.Center,Focusable=true };
            AutomationProperties.SetName(b,L.T(label));
            ToolTipService.SetInitialShowDelay(b,550);
            b.Click+=delegate { action(); };
            return b;
        }
        internal static StackPanel Label(string icon,string text,Brush color,double size=13,double iconSize=17)
        {
            return Stack(true,Pad(Icon(icon,color,iconSize),0,0,7),T(text,size,color));
        }
    }
}
