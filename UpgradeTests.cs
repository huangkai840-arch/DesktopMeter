using System;
using System.Diagnostics;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Automation;
using System.Windows.Threading;

namespace HardwarePanel
{
    internal static class UpgradeTests
    {
        static void Check(bool pass,string test){if(!pass)throw new InvalidOperationException(test);}
        static void Render(Border page,string name)
        {
            page.Height=double.NaN;page.Measure(new Size(page.Width,1500));page.Height=Math.Ceiling(page.DesiredSize.Height);
            Tests.Save(page,name);
        }
        internal static void Run()
        {
            var p=new Preferences("test-layout14.ini");
            var win=new PanelWindow(p,true);
            var a=new DisplaySlot{Number=1,Primary=true,Width=2560,Height=1440,Hz=240,Work=new Rect(0,0,1600,900)};
            var b=new DisplaySlot{Number=2,Width=1920,Height=1080,Hz=75,Work=new Rect(-1280,0,1280,720)};
            win.ScreenProvider=()=>new[]{a,b};
            win.PlaceOnScreen();
            var sample=new Sample{CpuLoad=43,GpuLoad=83,CpuTemp=72,GpuTemp=64,RamUsed=11,RamTotal=32,VramUsed=6,VramTotal=8,CpuRpm=2440,GpuRpm=2090};
            var w=win.View;
            w.Accept(sample);
            w.Accept(new NetFrame{Time=DateTime.Now,Millis=1000,Connected=true,Link="Wi-Fi",Down=80000,Up=12000});
            p.Data.Custom=true;p.Data.Panel=new[]{5,9,4,13};
            string mine=p.Data.Encode();
            var page=Layouts.Page(p,win.SelectPlan,win.SetEco,win.SetFollow,delegate{});
            var game=((StackPanel)page.Child).Children.OfType<Button>().Single(btn=>AutomationProperties.GetName(btn)=="游戏");
            game.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check(p.Profile==1&&p.Data.NeedsFrames(false)&&p.Data.NeedsFrames(true),"game selection");
            var rate=new FrameMeter();
            Check(rate.Observe(17,"D1","Demo",1000,420).Fps==null,"first sample");
            var live=rate.Observe(17,"D1","Demo",2000,540);
            Check(live.Fps==120&&Math.Abs(live.Ms.Value-8.333)<0.001,"frame deltas");
            Displays.ReadMode(sample,a);w.Accept(sample);w.SetFrames(live);
            Check(Fields.Read(18,w).Contains("120")&&Fields.Read(19,w).Contains("8.33"),"game text");
            Tests.Save(w.Full,"game");Tests.Save(w.Strip,"game-mini");
            Render(Layouts.Page(p,delegate{},delegate{},delegate{},delegate{}),"profiles");
            Check(rate.Observe(17,"D2","Demo",3000,640).Fps==null,"device change");
            Check(rate.Observe(18,"D2","Demo",4000,800).Fps==null,"process change");
            Check(rate.Observe(18,"D2","Demo",5000,800).Fps==null,"no frames");
            Check(rate.Observe(18,"D2","Demo",6000,5).Fps==null,"counter reset");
            Check(rate.Observe(18,"D2","Demo",14000,505).Fps==null,"wake");
            p.Data.Bar=new[]{19,20};
            win.SelectPlan(2);Check(!p.Data.NeedsFrames(false)&&p.Data.Charts,"office");
            win.SelectPlan(3);Check(p.Compact&&!p.Data.NeedsFrames(true),"simple");
            win.SelectPlan(4);Check(!p.Compact&&win.Left<0&&w.LastSample.Hz==75,"secondary 75");
            win.SetFollow(false);Check(w.LastSample.Hz==240,"primary fixed");
            win.SetFollow(true);Check(w.LastSample.Hz==75,"follow");
            win.ScreenProvider=()=>new[]{a};win.PlaceOnScreen();Check(w.LastSample.Hz==240,"disconnect");
            win.ScreenProvider=()=>new[]{a,b};win.PlaceOnScreen();Check(w.LastSample.Hz==75,"restore");
            win.SelectPlan(0);Check(p.Data.Encode()==mine&&w.LastSample.Hz==240,"restore personal");
            win.SelectPlan(1);p.Eco=false;p.Save();
            var saved=new Preferences("test-layout14.ini");saved.Read();
            Check(saved.Profile==1&&!saved.Eco&&saved.Follow&&saved.Data.Bar[0]==19&&saved.Plans[0].Encode()==mine,"profiles persist");
            win.Close();
            Console.WriteLine("PASS five layouts, profile persistence, 22 fields, FPS source resets and 240/75 Hz routing");
            var h=new HistoryBuffer();
            var time=new DateTime(2026,1,1,18,0,0);
            long now=3900000;
            var panel=new HistoryPage(h,delegate{}){Clock=()=>now};
            var chart=panel.Build();
            for(int i=0;i<=1950;i++){
                double wave=5*Math.Sin(i/47.0)+3*Math.Sin(i/17.0)+1.3*Math.Cos(i/4.0);
                int burst=i>780&&i<1300?19:0;
                h.Add(new Sample{Time=time.AddSeconds(i*2),Millis=i*2000,
                    CpuTemp=58+burst+wave,GpuTemp=i>425&&i<495?(double?)null:47+burst+.78*wave+4*Math.Cos(i/90.0),
                    CpuLoad=28+burst+wave*2,GpuLoad=18+burst*2.5+wave*1.4,RamUsed=16+i/380.0,RamTotal=32});
            }
            Check(h.Recent(now,60).Length==1801&&h.Recent(now,5).Length==151&&h.Recent(now,15).Length==451,"history trim");
            panel.Update();Render(chart,"history");
            var switches=(Grid)((StackPanel)chart.Child).Children[1];
            ((StackPanel)switches.Children[0]).Children.OfType<Button>().Last().RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Render(chart,"history-load");
            h.Trim(now+3600001);Check(h.Recent(now+3600001,60).Length==0,"history expiry");
            Console.WriteLine("PASS 65 simulated minutes, missing measurements, empty state, duration filters, temperature and load charts");
            var before=new List<ProcessStats.Entry>();var after=new List<ProcessStats.Entry>();
            for(int i=1;i<=5;i++){
                before.Add(new ProcessStats.Entry{Id=i,Name="Demo"+i,Started=i,Cpu=200});
                after.Add(new ProcessStats.Entry{Id=i,Name="Demo"+i,Started=i==5?11:i,Cpu=200+100*i,Memory=(6-i)*1048576L});
            }
            var top=ProcessStats.Rank(before,after,1000,2,true);
            Check(top.Cpu.StartsWith("1   Demo4    20.0%")&&!top.Cpu.Contains("Demo5")&&top.Memory.StartsWith("1   Demo1")&&top.Memory.Split('\n').Length==3,"PID reuse and rankings");
            var alarms=new Warnings();var cfg=new AlarmSettings();
            for(int i=0;i<=10;i+=2)alarms.Observe(new Sample{Time=time,Millis=i*1000,CpuLoad=96,RamUsed=94,RamTotal=100},cfg);
            Check(alarms.CpuAlert&&alarms.RamAlert,"load alarm event");
            alarms.Observe(new Sample{Time=time,Millis=12000,CpuLoad=96,RamUsed=94,RamTotal=100},cfg);
            Check(!alarms.CpuAlert&&!alarms.RamAlert,"no repeated profiling");
            var real=ProcessStats.Capture(true,true);
            Check(real.Memory.Split('\n').Length==3&&real.Cpu.Contains("%"),"real process capture");
            var warning=new WarningPanel(cfg,delegate{},delegate{},delegate{});
            Render(warning.Build(alarms.Recent+"\n\nCPU 占用前三   ·   18:00:00\n"+top.Cpu+"\n\n内存工作集前三   ·   18:00:00\n"+top.Memory,sample),"ranks");
            Console.WriteLine("PASS process ranking and alert gating, real CPU and RAM samples (names withheld)");
            var machine=new Machine();
            var prefs=new Preferences(null);
            using(var reader=new Monitor(machine,prefs))
            {
                var eco=reader.Read();
                if(machine.Matched&&eco.GpuLoad.HasValue&&eco.GpuTemp.HasValue&&eco.CpuTemp.HasValue&&eco.GpuRpm.HasValue&&eco.CpuRpm.HasValue){
                    Check(eco.Sensors.Items.All(x=>x.Source!="内置 LHM"),"eco native source");
                    Console.WriteLine("PASS live native-only readings CPU {0} C GPU {1} C, {2}/{3} RPM, {4} Hz",eco.CpuTemp,eco.GpuTemp,eco.CpuRpm,eco.GpuRpm,eco.Hz);
                }
                prefs.Details=true;
                var full=reader.Read();
                for(int i=0;i<10&&full.Sensors.Devices.Count==0;i++){System.Threading.Thread.Sleep(450);full=reader.Read();}
                if(machine.Matched)Check(full.Sensors.Devices.Count>0,"extended sources on demand");
                Console.WriteLine("Extended sensor inventory: {0} devices",full.Sensors.Devices.Count);
            }
        }

        // A short-lived WPF render target for checking real Windows frame counters.
        internal static void Cross()
        {
            var info=new ProcessStartInfo(System.Reflection.Assembly.GetExecutingAssembly().Location,"draw"){
                UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true};
            using(var p=Process.Start(info)){
                var meter=new FrameMeter();
                int pass=0;
                for(int i=0;i<26&&!p.HasExited;i++){
                    System.Threading.Thread.Sleep(560);
                    uint frames,queued;
                    if(p.HasExited)break;
                    foreach(var screen in System.Windows.Forms.Screen.AllScreens){
                        if(!FrameMeter.Count(p.Id,screen.DeviceName,out frames,out queued)||frames==0)continue;
                        var r=meter.Observe(p.Id,screen.DeviceName,"test",(long)Native.GetTickCount64(),frames);
                        Console.WriteLine("external {0}, {1:0.0} FPS, {2:0.00} ms",frames,r.Fps,r.Ms);
                        if(r.Fps>0&&r.Ms>0)pass++;
                        break;
                    }
                }
                Check(p.WaitForExit(3500),"draw timeout");
                Console.WriteLine(p.StandardOutput.ReadToEnd());Console.WriteLine(p.StandardError.ReadToEnd());
                Check(p.ExitCode==0&&pass>=2,"cross process readings");
                Console.WriteLine("PASS external process frame counter test");
            }
        }
        internal static void Drawing(Application app)
        {
            var shape=new System.Windows.Shapes.Rectangle{Fill=U.Teal,Width=16,Height=16,RadiusX=5,RadiusY=5};
            var window=new Window{Width=190,Height=72,ShowActivated=false,ShowInTaskbar=false,ResizeMode=ResizeMode.NoResize,Title="桌面监控 · 帧率检查",Background=U.Top,Content=shape};
            var timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(20)};
            int i=0,ok=0;
            int id=Process.GetCurrentProcess().Id;
            var meter=new FrameMeter();
            timer.Tick+=delegate{
                i++;shape.RenderTransform=new System.Windows.Media.TranslateTransform(60*Math.Sin(i/15.0),0);
                if(i%35==0){
                    uint f,q;
                    var screen=System.Windows.Forms.Screen.FromHandle(new System.Windows.Interop.WindowInteropHelper(window).Handle);
                    if(FrameMeter.Count(id,screen.DeviceName,out f,out q)){
                        var r=meter.Observe(id,screen.DeviceName,"test",(long)Native.GetTickCount64(),f);
                        Console.WriteLine("Frame {0} FPS {1:0.0} avg {2:0.00} ms",f,r.Fps,r.Ms);
                        if(r.Fps>0&&r.Ms>0)ok++;
                    }
                }
                if(i==175){timer.Stop();window.Close();}
            };
            timer.Start();app.Run(window);Check(ok>=2,"live WDDM frames");
            Console.WriteLine("PASS live Windows frame statistics on WPF test window");
        }
    }
}
