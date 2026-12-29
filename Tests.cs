using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace HardwarePanel
{
    internal static class Tests
    {
        static void Check(bool ok,string message)
        {
            if(!ok)throw new InvalidOperationException(message);
        }
        internal static void Save(FrameworkElement visual,string name,double scale=1.5)
        {
            int w=(int)visual.Width,h=(int)visual.Height;
            visual.Measure(new Size(w,h));
            visual.Arrange(new Rect(0,0,w,h));
            visual.UpdateLayout();
            var target=new RenderTargetBitmap((int)(w*scale),(int)(h*scale),96*scale,96*scale,PixelFormats.Pbgra32);
            target.Render(visual);
            var encoder=new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(target));
            using(var stream=File.Create(name+".png"))encoder.Save(stream);
        }
        static void Validate()
        {
            NetworkTests.Run();
            AlarmTests.Check();
            SensorTests.Check();
            Check(RateLabel.Rate(0,false).ToString()=="0 B/s","idle");
            Check(RateLabel.Rate(1024,false).ToString()=="1.00 KB/s","KB/s");
            Check(RateLabel.Rate(1048576,false).ToString()=="1.00 MB/s","MB/s");
            Check(RateLabel.Rate(125000,true).ToString()=="1.00 Mbps","bit rate");
            Check(RateLabel.Rate(null,true).ToString()=="—","unavailable");
            var history=new TrafficHistory();
            for(int i=0;i<=65;i++)history.Add(new NetFrame{Millis=i*1000,Down=i+2,Up=i});
            Check(history.Items.Count==61 && history.Items[0].Millis==5000,"60 second window");
            history.Add(new NetFrame{Millis=70000,Up=4,Down=1});
            Check(history.Current.Gap,"no lines over gaps");
            var opts=new Preferences("test-options.ini"){Pinned=false,Bits=true,Compact=true,Left=15.25,Top=212,Opacity=85};
            opts.Save();
            var reread=new Preferences("test-options.ini");reread.Read();
            Check(!reread.Pinned && reread.Bits && reread.Compact && reread.Left==15.25 && reread.Top==212 && reread.Opacity==85,"preference round trip");
            Console.WriteLine("PASS network, edge cases, unit conversion, history, settings");
        }
        static void Render(int count)
        {
            var widget=new Widget(delegate{},delegate{},delegate{},delegate{});
            widget.Appearance(true,1,false);
            widget.Theme(new VisualPolicy{Kind=1},100);
            var net=new NetworkMeter();
            var start=(long)Native.GetTickCount64();
            using(var monitor=new Monitor(widget.Machine))
            {
                int frames=0;
                for(int i=0;i<count;i++)
                {
                    long delay=start+i*1000L-(long)Native.GetTickCount64();
                    if(delay>0)Thread.Sleep((int)delay);
                    var previous=widget.History.Current;
                    var frame=net.Read();
                    widget.Accept(frame);
                    if(i%2==1||i==count-1)widget.Accept(monitor.Read());
                    if(frame.Down.HasValue && frame.Up.HasValue)
                    {
                        frames++;
                        double elapsed=(frame.Millis-previous.Millis)/1000.0;
                        Check(Math.Abs(frame.Down.Value*elapsed-(frame.Downloaded-previous.Downloaded))<0.01,"RX reconciles");
                        Check(Math.Abs(frame.Up.Value*elapsed-(frame.Uploaded-previous.Uploaded))<0.01,"TX reconciles");
                    }
                    if(i%7==0 || i==count-1)
                        Console.WriteLine("{0:HH:mm:ss} {1} RX {2}, TX {3}, totals {4}/{5}",frame.Time,frame.Link,
                            RateLabel.Rate(frame.Down,false),RateLabel.Rate(frame.Up,false),frame.Downloaded,frame.Uploaded);
                }
                var s=widget.LastSample;
                Check(s.Sensors!=null,"sensor detection");
                foreach(var h in s.Sensors.Devices)Console.WriteLine("Detected "+h);
                Console.WriteLine("Active managed readings {0}",s.Sensors.Items.Count(r=>r.Source=="内置 LHM"));
                SensorTests.Render(s,"sensors-real");
                Console.WriteLine("Sources: {0}",string.Join(", ",s.Sensors.Selected.Select(r=>r==null?"-":r.Source)));
                Console.WriteLine("CPU {0} C, {1} RPM / GPU {2} C, {3} RPM / {4} Hz / {5} valid intervals",
                    s.CpuTemp,s.CpuRpm,s.GpuTemp,s.GpuRpm,s.Hz,frames);
            }
            Save(widget.Full,"desktop");
            Save(widget.Strip,"strip");
            Save(widget.Full,"desktop100",1);
            widget.Appearance(false,0.85,true);
            Save(widget.Full,"bit-display");
            Save(widget.Strip,"bit-strip");
            widget.Accept(new NetFrame{Millis=widget.History.Current.Millis+1000,Time=DateTime.Now,Link="未连接",Description="没有活动网卡",Gap=true});
            Save(widget.Full,"offline");
            Console.WriteLine("PASS live sampling, totals and rendering");
        }
        static void Press(Button button)
        {
            button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        }
        static int Live(Application app)
        {
            var settings=new Preferences("test-layout.ini");
            var win=new PanelWindow(settings,true){Opacity=0};
            int index=0,hardwareRead=0;
            long measured=0;
            Exception failure=null;
            var timer=new DispatcherTimer {Interval=TimeSpan.FromMilliseconds(2250)};
            timer.Tick+=delegate
            {
                try
                {
                    index++;
                    var frame=win.View.History.Current;
                    Check(frame!=null && frame.Millis>measured,"traffic must keep updating");
                    measured=frame.Millis;
                    Console.WriteLine("step {0}: visible={1} strip={2} samples={3} hardware={4} net={5}/{6}",index,win.IsVisible,settings.Compact,
                        win.View.History.Items.Count,win.HardwareReads,frame.Downloaded,frame.Uploaded);
                    if(index==1)
                    {
                        Check(win.IsVisible && win.HardwareReads>0,"started");
                        Press(win.View.Pin);Check(!settings.Pinned,"unpin");
                        win.SetBits(true);win.SetOpacity(70);
                        hardwareRead=win.HardwareReads;Press(win.View.Mode);
                        Check(settings.Compact && win.Width==Widget.StripWidth && win.Content==win.View.Strip,"compact");
                    }
                    if(index==2)
                    {
                        Check(win.HardwareReads>hardwareRead,"monitoring in strip");
                        Press(win.View.Expand);
                        Check(!settings.Compact && win.Content==win.View.Full,"expand");
                    }
                    if(index==3)
                    {
                        Check(win.HardwareReads>hardwareRead,"hardware restarted");
                        hardwareRead=win.HardwareReads;win.HideToTray();
                    }
                    if(index==4)
                    {
                        Check(!win.IsVisible && win.HardwareReads>hardwareRead,"alarms keep working when hidden");
                        for(int k=0;k<4;k++)settings.Alarms.Enabled[k]=false;
                        win.UpdateAlarms();hardwareRead=win.HardwareReads;
                    }
                    if(index==5)
                    {
                        Check(win.HardwareReads==hardwareRead,"hidden alarm-free suspension");
                        win.Reveal();
                    }
                    if(index==6)
                    {
                        Check(win.IsVisible && win.HardwareReads>hardwareRead,"show again");
                        var persisted=new Preferences("test-layout.ini");persisted.Read();
                        Check(!persisted.Compact && !persisted.Pinned && persisted.Opacity==70 && persisted.Bits,"saved choices");
                        timer.Stop();Press(win.View.Exit);
                    }
                }catch(Exception e){failure=e;timer.Stop();win.Close();}
            };
            timer.Start();
            app.Run(win);
            if(failure!=null)throw failure;
            Check(index==6,"lifecycle interrupted");
            Console.WriteLine("PASS window lifecycle");
            return 0;
        }
        [STAThread]
        static int Main(string[] args)
        {
            try
            {
                Bundled.Load();
                if(args.Length==3 && args[0]=="relay")return DisplayTests.Relay(args[1],args[2]);
                if(args.Length>0&&args[0]!="draw"&&args[0]!="cross")
                    RenderOptions.ProcessRenderMode=System.Windows.Interop.RenderMode.SoftwareOnly;
                var app=new Application();
                Validate();
                DisplayTests.CheckLayouts();
                if(args.Length!=0&&args[0]=="dashboard"){DashboardTests.Offline();return 0;}
                if(args.Length!=0&&args[0]=="dashboard-live"){DashboardTests.Live(app);return 0;}
                if(args.Length!=0&&args[0]=="perf"){DesignTests.CompareStyles(app);return 0;}
                if(args.Length!=0&&args[0]=="design"){DesignTests.Check();return 0;}
                if(args.Length!=0&&args[0]=="glass"){DesignTests.Glass(app);return 0;}
                if(args.Length!=0 && args[0]=="upgrade"){UpgradeTests.Run();return 0;}
                if(args.Length!=0 && args[0]=="cross"){UpgradeTests.Cross();return 0;}
                if(args.Length!=0 && args[0]=="draw"){UpgradeTests.Drawing(app);return 0;}
                if(args.Length!=0 && args[0]=="alarms"){AlarmTests.Preview();return 0;}
                if(args.Length!=0 && args[0]=="fields"){AlarmTests.Custom();return 0;}
                if(args.Length!=0 && args[0]=="sensors"){SensorTests.Preview();return 0;}
                if(args.Length!=0 && args[0]=="screens")return DisplayTests.Run();
                if(args.Length!=0 && args[0]=="live")return Live(app);
                Render(args.Length>0?Math.Max(3,Math.Min(180,int.Parse(args[0]))):15);
                return 0;
            }
            catch(Exception e){Console.Error.WriteLine(e);return 1;}
        }
    }
}
