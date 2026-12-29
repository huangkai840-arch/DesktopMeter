using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

namespace HardwarePanel
{
    internal sealed class WarningPanel
    {
        TextBlock recent;
        internal void ShowRecent(string text){if(recent!=null)recent.Text=text;}
        readonly AlarmSettings config;
        readonly Action change,close,test;
        internal WarningPanel(AlarmSettings settings,Action changed,Action dismiss,Action check)
        {config=settings;change=changed;close=dismiss;test=check;}

        static ControlTemplate Block(Type type,Brush color,double radius,double height)
        {
            var b=new FrameworkElementFactory(typeof(Border));
            b.SetValue(Border.CornerRadiusProperty,new CornerRadius(radius));
            b.SetValue(Border.BackgroundProperty,color);
            b.SetValue(FrameworkElement.HeightProperty,height);
            b.SetValue(FrameworkElement.VerticalAlignmentProperty,VerticalAlignment.Center);
            return new ControlTemplate(type){VisualTree=b};
        }
        static RepeatButton Side(Brush color,RoutedCommand action)
        {
            return new RepeatButton{Template=Block(typeof(RepeatButton),color,2,4),Command=action,Focusable=false};
        }
        internal static Slider Range(int min,int max,int value,string label,Action<int> changed)
        {
            var slider=new Slider{Minimum=min,Maximum=max,Value=value,TickFrequency=1,SmallChange=1,LargeChange=5,
                IsSnapToTickEnabled=true,IsMoveToPointEnabled=true,Height=23,Cursor=Cursors.Hand};
            var grid=new FrameworkElementFactory(typeof(Grid));
            grid.SetValue(Panel.BackgroundProperty,Brushes.Transparent);
            var track=new FrameworkElementFactory(typeof(Track),"PART_Track");
            grid.AppendChild(track);
            slider.Template=new ControlTemplate(typeof(Slider)){VisualTree=grid};
            slider.ApplyTemplate();
            var rail=(Track)slider.Template.FindName("PART_Track",slider);
            rail.DecreaseRepeatButton=Side(U.Teal,Slider.DecreaseLarge);
            rail.Thumb=new Thumb{Template=Block(typeof(Thumb),U.White,7,13),Width=13};
            rail.IncreaseRepeatButton=Side(U.Track,Slider.IncreaseLarge);
            System.Windows.Automation.AutomationProperties.SetName(slider,label);
            slider.ValueChanged+=delegate{changed((int)Math.Round(slider.Value));};
            return slider;
        }
        static Grid Heading(string text,TextBlock number)
        {
            var g=U.Grid(-1,0);U.Place(g,U.T(text,12.5,U.White,true));U.Place(g,number,1);return g;
        }
        internal static StackPanel Transparency(Preferences options,Action<int> set)
        {
            var label=U.T((100-options.Opacity)+"%",12,U.Teal,true,true);
            var heading=Heading(L.T("背景透明度"),label);
            var slider=Range(0,100,100-options.Opacity,L.T("背景透明度"),v=>{label.Text=v+"%";set(100-v);});
            slider.ToolTip=L.T("只改变背景透明度，保留文字和图标");
            return U.Pad(U.Stack(false,heading,U.Pad(slider,0,3)),11,5,11,0);
        }
        internal Border Build(string history="",Sample sample=null)
        {
            var stack=U.Stack(false);
            var header=U.Grid(26,-1,30);
            U.Place(header,U.Icon("meter",U.Teal,19));
            U.Place(header,U.Pad(U.T(L.T("报警设置"),15,U.White,true),4),1);
            U.Place(header,U.Btn(U.Icon("close",U.Muted,16),L.T("关闭窗口"),close,29,29),2);
            stack.Children.Add(U.Pad(header,0,0,0,6));
            stack.Children.Add(U.RuleH());
            for(int j=0;j<4;j++)
            {
                int i=j;
                var line=U.Grid(25,-1,0,58);
                U.Place(line,U.Icon(new[]{"chip","ram","chip","gpu"}[i],i<2?U.Teal:U.Lilac,16));
                U.Place(line,U.T(L.T(AlarmSettings.Labels[i]),13,U.White,true),1);
                string unit=i<2?"%":" °C";
                var number=U.Place(line,U.T(config.Limit[i]+unit,13,U.Text,true,true),2);
                var slider=Range(AlarmSettings.Min(i),AlarmSettings.Max(i),config.Limit[i],L.T(AlarmSettings.Labels[i]),
                    v=>{number.Text=v+unit;config.Limit[i]=v;change();});
                Button button=null;
                Action refresh=delegate{
                    bool enabled=config.Enabled[i];
                    button.Content=U.T(enabled?L.T("开启"):L.T("关闭"),11.5,enabled?U.Teal:U.Muted,true);
                    button.Background=enabled?U.Faint(U.Teal,26):U.Soft;
                    slider.IsEnabled=enabled;slider.Opacity=enabled?1:0.32;number.Opacity=slider.Opacity;
                };
                button=U.Btn(null,L.T("切换")+L.T(AlarmSettings.Labels[i])+L.T("报警"),delegate{
                    config.Enabled[i]=!config.Enabled[i];refresh();change();
                },46,23);
                refresh();U.Place(line,U.Right(button),3);
                stack.Children.Add(U.Pad(line,0,9,0,0));
                stack.Children.Add(U.Pad(slider,0,1));
            }
            stack.Children.Add(U.Pad(U.RuleH(),0,5,0,9));
            for(int j=0;j<2;j++)
            {
                int i=j;
                int current=i==0?config.LoadSeconds:config.HeatSeconds;
                string title=i==0?L.T("高占用持续时间"):L.T("高温持续时间");
                var label=U.T(current+L.T(" 秒"),12,U.Text);
                stack.Children.Add(Heading(title,label));
                stack.Children.Add(U.Pad(Range(2,i==0?120:60,current,title,v=>{
                    if(i==0)config.LoadSeconds=v;else config.HeatSeconds=v;
                    label.Text=v+L.T(" 秒");change();
                }),0,1,0,5));
            }
            var note=U.T(L.T("达到阈值后持续计时。同一项每分钟最多通知一次，回落 5 个百分点或 5 °C 后解除。"),11.5,U.Muted);
            note.LineHeight=18;note.TextWrapping=TextWrapping.Wrap;
            stack.Children.Add(U.Pad(note,0,2,0,10));
            if(sample!=null && ((!sample.CpuTemp.HasValue && config.Enabled[2])||(!sample.GpuTemp.HasValue && config.Enabled[3])))
            {
                var missing=(!sample.CpuTemp.HasValue&&config.Enabled[2]?"CPU ":"")+(!sample.GpuTemp.HasValue&&config.Enabled[3]?"GPU ":"");
                var offline=U.T(missing+L.T("温度暂无读数，无法触发对应报警。"),11.5,U.Amber);
                offline.TextWrapping=TextWrapping.Wrap;
                stack.Children.Add(U.Pad(offline,0,0,0,9));
            }
            if(!string.IsNullOrEmpty(history))
            {
                stack.Children.Add(U.Box(U.Stack(false,U.T(L.T("最近报警  ·  本次运行"),12,U.Text,true),
                    U.Pad(recent=U.T(history,11.5,U.Amber),0,5)),U.Canvas,8,12,8));
                stack.Children.Add(U.Pad(U.RuleH(),0,6,0,6));
            }
            stack.Children.Add(U.Btn(U.T(L.T("发送测试通知"),12.5,U.Teal,true),L.T("发送测试通知"),test,double.NaN,32,U.Soft));
            var box=U.Box(stack,U.Top,14,16,12,U.Track);box.Width=336;
            return box;
        }
    }
}
