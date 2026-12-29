using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using Microsoft.Win32;

namespace HardwarePanel
{
    internal partial class Widget
    {
        static Color Rgba(byte r,byte g,byte b,byte alpha=255){return Color.FromArgb(alpha,r,g,b);}
        internal static Brush Material(int id)
        {
            if(id==0)return new SolidColorBrush(Rgba(13,20,31));
            byte a=(byte)(id==2?143:255);
            var brush=new LinearGradientBrush{StartPoint=new Point(.02,0),EndPoint=new Point(.92,1)};
            brush.GradientStops.Add(new GradientStop(Rgba(34,61,73,a),0));
            brush.GradientStops.Add(new GradientStop(Rgba(24,39,57,a),.25));
            brush.GradientStops.Add(new GradientStop(Rgba(18,27,44,a),.57));
            brush.GradientStops.Add(new GradientStop(Rgba(33,33,57,a),1));
            return brush;
        }
        int theme=-1;
        bool animate;
        Brush edge=U.Track;
        internal void Theme(VisualPolicy mode,int opacity)
        {
            if(theme!=mode.Kind){
                theme=mode.Kind;
                surface=Material(theme);
                Full.Background=Strip.Background=surface;
                if(theme==0)edge=U.Track;
                else{
                    var bevel=new LinearGradientBrush(Rgba(194,252,253,146),Rgba(172,156,245,110),60);
                    bevel.GradientStops.Add(new GradientStop(Rgba(185,215,240,38),.48));
                    bevel.Freeze();edge=bevel;
                }
                Full.CornerRadius=new CornerRadius(theme==0?12:theme==1?19:8);
                Strip.CornerRadius=new CornerRadius(theme==0?10:theme==1?15:8);
            }
            animate=mode.Animate;
            if(!animate){
                foreach(var button in new[]{Pin,Mode,More,Exit,Expand,Maximize,MaximizeBar})button.BeginAnimation(UIElement.OpacityProperty,null);
                FinishPulse();
            }
            SetBackgroundOpacity(mode.Contrast?1:opacity/100.0);
            PaintEdge();
        }
        void PaintEdge(){
            Full.BorderBrush=Strip.BorderBrush=activeAlarm.Length>0?U.Red:surface.Opacity==0?Brushes.Transparent:edge;
        }
        void Fade(object sender,System.Windows.Input.MouseEventArgs args)
        {
            if(!animate)return;
            var fade=new DoubleAnimation(.78,1,TimeSpan.FromMilliseconds(145)){FillBehavior=FillBehavior.Stop};
            Timeline.SetDesiredFrameRate(fade,30);
            ((Button)sender).BeginAnimation(UIElement.OpacityProperty,fade);
        }
        SolidColorBrush pulse;
        void FinishPulse()
        {
            if(pulse!=null){pulse.BeginAnimation(SolidColorBrush.ColorProperty,null);pulse=null;}
            PaintEdge();
        }
        internal void Pulse()
        {
            if(!animate||activeAlarm.Length==0)return;
            FinishPulse();
            var brush=pulse=new SolidColorBrush(U.Red.Color);
            Full.BorderBrush=Strip.BorderBrush=brush;
            var blink=new ColorAnimation(U.Red.Color,Rgba(255,217,200),TimeSpan.FromMilliseconds(330)){
                 AutoReverse=true,RepeatBehavior=new RepeatBehavior(2),FillBehavior=FillBehavior.Stop};
            Timeline.SetDesiredFrameRate(blink,24);
            blink.Completed+=delegate{if(pulse==brush)FinishPulse();};
            brush.BeginAnimation(SolidColorBrush.ColorProperty,blink);
        }
    }

    internal sealed partial class PanelWindow
    {
        readonly Backdrop backdrop=new Backdrop();
        internal bool GlassActive{get{return backdrop.Active;}}
        internal VisualPolicy StyleNow{get;private set;}
        internal Func<bool> BatteryOverride{get;set;}
        bool clear=true,support;
        void ReadSystemStyle()
        {
            Options.OnBattery=BatteryOverride==null?VisualPolicy.Saving():BatteryOverride();
            clear=VisualPolicy.Transparency();
            support=Backdrop.Supported;
            RefreshStyle();
        }
        internal void RefreshStyle()
        {
            if(closing)return;
            var policy=VisualPolicy.Plan(Options,support,clear,SystemParameters.HighContrast,!SystemParameters.ClientAreaAnimation);
            bool visible=IsVisible && WindowState!=WindowState.Minimized;
            if(policy.Kind!=2||!visible)backdrop.Dispose();
            else if(!backdrop.Enable(this)){
                backdrop.Dispose();
                policy=VisualPolicy.Plan(Options,false,clear,false,!SystemParameters.ClientAreaAnimation);
            }
            if(!visible)policy.Animate=false;
            StyleNow=policy;
            View.Theme(policy,Options.Opacity);
            menu.RefreshStyleInfo();
        }
        void PowerChanged(object sender,PowerModeChangedEventArgs e){Post(ReadSystemStyle);}
        void SystemStyleChanged(object sender,UserPreferenceChangedEventArgs e){Post(ReadSystemStyle);}
        internal void SelectStyle(int value)
        {
            if(value<0||value>2)return;
            Options.Style=value;ReadSystemStyle();SaveSoon();
        }
        internal void SetLanguage(string code)
        {
            if(Array.IndexOf(L.Codes,code)<0)return;
            Options.Language=code;L.Use(code);Title=L.T("桌面监控");FontFamily=U.Body;
            var old=View;
            View=new Widget(TogglePin,ToggleMode,delegate{menu.Open(false);},Close,old,ShowDashboard);
            View.Configure(Options.Data);SetView();ApplyStyle();
            if(View.LastSample!=null)View.Accept(View.LastSample);
            View.PaintWarnings(warnings);
            if(loaded&&!testing){DisposeTray();CreateTray();UpdateTray();}
            RefreshScreen();Save();
        }
    }

    internal sealed partial class OptionMenu
    {
        static readonly string[] StyleNames={"极简透明","轻盈玻璃","系统毛玻璃"};
        TextBlock status,reason;
        readonly Button[] choices=new Button[3];
        internal void RefreshStyleInfo()
        {
            if(status==null||owner.StyleNow==null)return;
            var current=owner.StyleNow;
            status.Text=L.T(StyleNames[current.Kind]);
            reason.Text=L.T(current.Reason!=""?current.Reason:"使用电池或游戏方案时自动切换到极简效果，结束后恢复。");
            reason.Foreground=current.Reason==""?U.Muted:U.Amber;
            for(int i=0;i<3;i++){
                bool on=i==owner.Options.Style;
                var item=choices[i];
                item.Background=on?U.Soft:U.Tile;
                var check=(FrameworkElement)((Grid)item.Content).Children[2];
                check.Visibility=on?Visibility.Visible:Visibility.Hidden;
            }
        }
        internal void OpenAppearance(){OpenPage(StylePage());}
        internal Border StylePage()
        {
            var prefs=owner.Options;
            var content=U.Stack(false,Layouts.Heading("layers",L.T("外观与语言"),Dismiss));
            content.Children.Add(U.Pad(U.T("界面语言",12,U.Muted,true),1,10,1,7));
            var langs=U.Stack(true);
            for(int i=0;i<L.Codes.Length;i++){
                string code=L.Codes[i],title=i==0?L.T("跟随系统"):L.Names[i];
                bool active=code==prefs.Language;
                var b=U.Btn(U.T(title,12.5,active?U.Teal:U.Text,true),title,delegate{
                    owner.SetLanguage(code);
                    if(flyout.IsOpen)OpenAppearance();
                },80,31,active?U.Soft:U.Canvas);
                b.ToolTip=i==0?L.Names[L.Resolve("auto",System.Globalization.CultureInfo.CurrentUICulture.Name)]:null;langs.Children.Add(b);
            }
            content.Children.Add(U.Box(langs,U.Canvas,10,4,4));
            content.Children.Add(U.Pad(U.T("视觉效果",12,U.Muted,true),1,15,1,8));
            string[] desc={"纯色背景，无过渡动画","静态渐变和高光，推荐日常使用","由 Windows 合成背景模糊"};
            for(int i=0;i<3;i++)
            {
                int index=i;
                var line=U.Grid(67,-1,21);line.Width=305;
                var tint=Widget.Material(i);
                var tile=U.Grid();
                U.Place(tile,U.Box(null,i==2?new LinearGradientBrush(U.Blue.Color,U.Lilac.Color,35):(Brush)U.Canvas,9));
                U.Place(tile,U.Box(null,tint,9,0,0,i==0?U.Track:U.Faint(U.White,80)));
                var spark=U.Icon(i==0?"min":i==1?"chart":"layers",i==0?U.Text:i==1?U.Teal:U.White,19);
                U.Place(tile,U.Center(spark));tile.Width=54;tile.Height=36;tile.HorizontalAlignment=HorizontalAlignment.Left;
                U.Place(line,tile);
                U.Place(line,U.Stack(false,U.T(StyleNames[i],13,U.White,true),U.Pad(U.T(desc[i],11.5,U.Muted),0,3)),1);
                U.Place(line,U.Icon("check",U.Teal,17),2);
                choices[i]=U.Btn(line,StyleNames[i],delegate{owner.SelectStyle(index);},328,55,U.Tile);
                choices[i].ToolTip=null;
                content.Children.Add(U.Pad(choices[i],0,0,0,5));
            }
            var motion=U.Grid(-1,56);motion.Width=307;
            U.Place(motion,U.Stack(false,U.T("交互动效",12.5,U.White,true),U.Pad(U.T("悬停渐变和短暂报警提示",11.3,U.Muted),0,3)));
            var switchLabel=U.Place(motion,U.Right(U.T("",12,U.Teal,true)),1);
            Action update=delegate{
                switchLabel.Text=L.T(prefs.Motion?"已开启":"已关闭");
                switchLabel.Foreground=prefs.Motion?U.Teal:U.Muted;
            };
            update();
            content.Children.Add(U.Btn(motion,L.T("交互动效"),delegate{prefs.Motion=!prefs.Motion;owner.SelectStyle(prefs.Style);update();},328,47));
            content.Children.Add(U.Pad(U.RuleH(),0,6,0,6));
            content.Children.Add(WarningPanel.Transparency(prefs,owner.SetOpacity));
            var summary=U.Grid(-1,0);U.Place(summary,U.T("当前效果",12,U.Text));
            status=U.Place(summary,U.T("",12,U.Teal,true),1);
            reason=U.T("",11.5,U.Muted);reason.TextWrapping=TextWrapping.Wrap;reason.LineHeight=18;
            content.Children.Add(U.Pad(U.Box(U.Stack(false,summary,U.Pad(reason,0,5)),U.Canvas,9,11,10),0,10));
            RefreshStyleInfo();
            var page=U.Box(content,U.Top,15,14,12,U.Track);page.Width=358;
            return page;
        }
    }
}
