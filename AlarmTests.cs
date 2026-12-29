using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Automation;

namespace HardwarePanel
{
    internal static class AlarmTests
    {
        static void Require(bool condition,string name)
        {
            if(!condition)throw new InvalidOperationException("alarm test "+name);
        }
        static Sample Frame(long t,double load=97,double ram=94,double? cpu=96,double? gpu=89)
        {
            return new Sample{Millis=t*1000,CpuLoad=load,RamUsed=ram,RamTotal=100,CpuTemp=cpu,GpuTemp=gpu,GpuLoad=35,Hz=144,VramTotal=10,VramUsed=6};
        }
        internal static void Check()
        {
            var c=new AlarmSettings();
            var w=new Warnings();
            Require(w.Observe(Frame(0),c)==""&&w.Observe(Frame(2),c)=="","short spike");
            Require(w.Observe(Frame(4),c).Split('\n').Length==2 && w.Active(2)&&w.Active(3)&&!w.Active(0),"both temperatures");
            Require(w.Observe(Frame(6),c)==""&&w.Observe(Frame(8),c)=="","no repeat");
            Require(w.Observe(Frame(10),c).Split('\n').Length==2 && w.Active(0)&&w.Active(1),"CPU and RAM");
            Require(w.Observe(Frame(12,89,89,89,84),c)==""&&w.Active(0)&&w.Active(3),"hysteresis");
            w.Observe(Frame(14,85,85,85,80),c);Require(w.Current=="","recovered");
            w.Observe(Frame(16),c);Require(w.Observe(Frame(20),c)==""&&w.Active(2),"cooldown");
            w.Observe(Frame(22,0,0,null,null),c);Require(w.Current=="","missing data");
            Require(w.Observe(Frame(85),c)==""&&w.Observe(Frame(91),c)!="","resume");
            Require(w.Recent.Split('\n').Length==5,"rolling alert history");
            w.Reset();Require(w.Current.Length==0&&w.Recent.Length>0,"reset retains history");
            using(var lite=new Monitor(new Machine(),null,true))
            {
                var data=lite.Read();Require(data.Sensors==null&&data.RamPct!=null&&data.CpuTemp==null,"resource-only sampling");
            }
            w=new Warnings();
            w.Observe(Frame(1),c);
            Require(w.Observe(Frame(20),c)=="","gap resets timers");
            for(int i=0;i<4;i++)c.Enabled[i]=false;
            Require(w.Observe(Frame(22),c)==""&&w.Current=="","disabled");
            var p=new Preferences("test-alarms.ini");
            p.Alarms.Enabled[2]=false;p.Alarms.Limit[3]=72;p.Alarms.LoadSeconds=18;p.Alarms.HeatSeconds=6;
            p.Opacity=43;p.Save();
            var r=new Preferences("test-alarms.ini");r.Read();
            Require(r.Alarms.Encode()==p.Alarms.Encode()&&r.Opacity==43,"round trip");
            Console.WriteLine("PASS 4 thresholds, delays, short spikes, hysteresis, cooldown, data loss, resume, preferences");
        }
        internal static void Custom()
        {
            var prefs=new Preferences("test-fields.ini");
            var win=new PanelWindow(prefs,true);
            var widget=win.View;
            var sample=Frame(20,34,59,61,49);
            sample.CpuRpm=2650;sample.GpuRpm=2310;sample.Watts=47.6;sample.CpuGHz=3.8;sample.GpuMHz=1280;
            widget.Accept(sample);
            widget.Accept(new NetFrame{Time=DateTime.Now,Millis=1000,Down=215040,Up=39936,Connected=true,Link="Wi-Fi"});
            int applied=0;
            var editor=new FieldMenu(prefs.Data,delegate{applied++;widget.Configure(prefs.Data);},delegate{});
            var page=editor.Build();
            page.Measure(new Size(page.Width,1400));page.Height=Math.Ceiling(page.DesiredSize.Height);
            var stack=(StackPanel)page.Child;
            var buttons=stack.Children.OfType<StackPanel>().SelectMany(x=>x.Children.OfType<Button>()).ToList();
            Action<string> click=name=>buttons.First(b=>AutomationProperties.GetName(b)==name).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            click("下载速度");click("上传速度");
            stack.Children.OfType<Button>().Single().RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Tests.Save(page,"fields-page");
            ((StackPanel)stack.Children.OfType<Border>().First().Child).Children.OfType<Button>().Last().RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            click("CPU 温度");click("GPU 温度");click("应用");
            Require(applied==1&&prefs.Data.Custom&&!prefs.Data.Charts&&prefs.Data.Bar.SequenceEqual(new[]{5,9}),"mini picker");
            Tests.Save(widget.Full,"fields-demo");
            Tests.Save(widget.Strip,"fields-mini");
            prefs.Save();var check=new Preferences("test-fields.ini");check.Read();
            Require(check.Data.Encode()==prefs.Data.Encode(),"field settings round trip");
            Require(widget.Full.Height<Widget.Height,"collapse unused rows");
            prefs.Data.Panel=Enumerable.Range(0,Fields.Names.Length).ToArray();prefs.Data.Charts=true;
            widget.Configure(prefs.Data);
            Require(widget.Full.Height>Widget.Height,"layout grows");
            Tests.Save(widget.Full,"fields-all");
            prefs.Data.Panel=new[]{5};prefs.Data.Charts=false;
            widget.Configure(prefs.Data);Tests.Save(widget.Full,"fields-one");
            prefs.Data.Custom=false;widget.Configure(prefs.Data);
            Require(widget.Full.Height==Widget.Height,"return to original");
            widget.Configure(new DisplayData());Tests.Save(widget.Strip,"fields-reset");
            win.ApplyFields();Require(win.Height==Widget.Height,"apply fields in actual window");
            prefs.Data.Custom=true;prefs.Data.Panel=new[]{4,5,9};win.ApplyFields();
            Require(win.Height<Widget.Height&&win.Height==widget.Full.Height,"window fit after customization");
            var invalid=new DisplayData();invalid.Decode("1;1;-4,800,99;3,3");
            Require(!invalid.Custom&&invalid.Bar.SequenceEqual(new[]{0,1}),"invalid settings");
            win.Close();
            Console.WriteLine("PASS display picker, reorder, mini temperature bar, single/all rows, default reset and persistence");
        }
        internal static void Preview()
        {
            int changes=0,notified=0;
            var config=new AlarmSettings();
            var page=new WarningPanel(config,()=>changes++,delegate{},()=>notified++).Build();
            page.Measure(new Size(page.Width,1200));page.Height=Math.Ceiling(page.DesiredSize.Height);
            Tests.Save(page,"alarm-panel");
            var stack=(StackPanel)page.Child;
            var sliders=stack.Children.OfType<Slider>().ToArray();
            Require(sliders.Length==6,"6 sliders");
            for(int i=0;i<sliders.Length;i++)
            {
                var s=sliders[i];
                s.Value=s.Maximum-3;
                var track=(Track)s.Template.FindName("PART_Track",s);
                Require(track.Thumb.ActualWidth>0 && track.Value==s.Value && track.Maximum==s.Maximum,"track binding");
            }
            var toggle=stack.Children.OfType<Grid>().SelectMany(x=>x.Children.OfType<Button>()).First(b=>AutomationProperties.GetName(b).Contains("CPU 占用"));
            toggle.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Require(changes==7&&!config.Enabled[0]&&!sliders[0].IsEnabled,"toggle");
            stack.Children.OfType<Button>().Single().RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Require(notified==1,"test notification callback");
            var pref=new Preferences(null);
            var window=new PanelWindow(pref,true);
            var panel=new OptionMenu(window).Build(window.Screens());
            var opacity=((StackPanel)panel.Child).Children.OfType<StackPanel>().SelectMany(g=>g.Children.OfType<Slider>()).Single();
            opacity.Value=37;Require(pref.Opacity==63&&Math.Abs(window.View.Full.Background.Opacity-.63)<.001&&window.View.Strip.Background.Opacity==.63,"transparency");
            panel.Measure(new Size(240,1200));panel.Width=Math.Ceiling(panel.DesiredSize.Width);panel.Height=Math.Ceiling(panel.DesiredSize.Height);
            Tests.Save(panel,"opacity-panel");
            var widget=window.View;
            widget.Accept(new NetFrame{Time=DateTime.Now,Millis=1000,Down=215040,Up=39936,Connected=true,Link="Wi-Fi"});
            var resting=widget.Full.BorderBrush;
            var a=new Warnings();var settings=new AlarmSettings();
            for(int t=0;t<=12;t+=2){var sample=Frame(t);widget.Accept(sample);a.Observe(sample,settings);}
            widget.SetBackgroundOpacity(1);widget.PaintWarnings(a);
            Require(widget.Full.BorderBrush==U.Red&&widget.Strip.BorderBrush==U.Red,"highlight");
            Tests.Save(widget.Full,"alarm-demo");
            a.Reset();widget.PaintWarnings(a);Require(widget.Full.BorderBrush==resting&&widget.Strip.BorderBrush==resting,"restore selected style");
            window.Close();
            Console.WriteLine("PASS slider binding, 4-channel switch, transparency and alert rendering");
        }
    }
}
