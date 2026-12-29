using System;
using System.Linq;
using System.Diagnostics;
using System.Net.NetworkInformation;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using System.Windows.Automation;
using System.Runtime.InteropServices;

namespace HardwarePanel
{
    internal static class DesignTests
    {
        static void Assert(bool pass,string check){if(!pass)throw new InvalidOperationException(check);}
        static void Render(Border box,string name){
            box.Measure(new Size(double.IsNaN(box.Width)?300:box.Width,1300));
            if(double.IsNaN(box.Width))box.Width=Math.Ceiling(box.DesiredSize.Width);
            box.Height=Math.Ceiling(box.DesiredSize.Height);Tests.Save(box,name);
        }
        static void Rates(){
            var managed=NetworkInterface.GetAllNetworkInterfaces()
                .Where(n=>n.OperationalStatus==OperationalStatus.Up&&NetworkMeter.Eligible(n.NetworkInterfaceType,n.Description)).ToArray();
            var before=managed.Select(n=>n.GetIPStatistics()).ToArray();
            var watch=Stopwatch.StartNew();
            var current=NetworkMeter.Interfaces();
            watch.Stop();
            Assert(current!=null,"native adapter API");
            for(int i=0;i<managed.Length;i++){
                var nic=managed[i];
                var hit=current.Single(n=>Guid.Parse(n.Id)==Guid.Parse(nic.Id));
                var after=nic.GetIPStatistics();
                Assert(hit.Description==nic.Description && hit.Rx>=before[i].BytesReceived&&hit.Rx<=after.BytesReceived&&
                       hit.Tx>=before[i].BytesSent&&hit.Tx<=after.BytesSent,"counter parity");
            }
            Console.WriteLine("PASS active interfaces {0} vs {1}, native read {2} ms",current.Length,managed.Length,watch.ElapsedMilliseconds);
            Assert(current.Length==managed.Length,"unexpected interface duplication");
        }
        internal static void Check()
        {
            Rates();
            var prefs=new Preferences("visual-check.ini"){Language="en",Style=2,Motion=false};
            prefs.Save();var loaded=new Preferences("visual-check.ini");loaded.Read();
            Assert(!loaded.Motion&&loaded.Style==2&&loaded.Language=="en","saved visual preferences");
            Assert(L.Resolve("auto","zh-HK")==2&&L.Resolve("auto","zh-CHT")==2&&
                L.Resolve("auto","zh-Hant")==2&&L.Resolve("auto","fr-FR")==3&&L.Resolve("auto","zh-CN")==1&&L.Resolve("auto","en-US")==3,"automatic language");
            prefs.Motion=true;
            Func<VisualPolicy> policy=()=>VisualPolicy.Plan(prefs,true,true,false,false);
            Assert(policy().Kind==2&&policy().Animate,"desktop");
            prefs.Profile=1;Assert(policy().Kind==0&&!policy().Animate,"game reduction");
            prefs.Profile=0;prefs.OnBattery=true;prefs.Eco=false;
            Assert(prefs.Efficient&&policy().Kind==0&&!policy().Animate,"battery override");
            prefs.OnBattery=false;Assert(!prefs.Efficient&&policy().Kind==2,"restore");
            Assert(VisualPolicy.Plan(prefs,false,true,false,false).Kind==1,"unsupported system");
            Assert(VisualPolicy.Plan(prefs,true,false,false,false).Kind==1,"system transparency");
            Assert(VisualPolicy.Plan(prefs,true,true,true,false).Kind==0,"contrast");
            Assert(!VisualPolicy.Plan(prefs,true,true,false,true).Animate,"reduce motion");
            prefs.Opacity=0;Assert(policy().Kind==0,"fully transparent");
            prefs.Style=1;prefs.Opacity=100;
            var w=new PanelWindow(prefs,true);
            var data=new Sample{CpuLoad=26,CpuTemp=57,GpuLoad=46,GpuTemp=48,CpuRpm=2380,GpuRpm=2090,
                    RamUsed=10,RamTotal=16,VramUsed=4,VramTotal=8,Hz=144};
            for(int i=0;i<=60;i++){
                double wave=(1+Math.Sin(i*.65))*.5;
                w.View.Accept(new NetFrame{Link="Wi-Fi",Connected=true,Time=DateTime.Now,Millis=i*1000,Uploaded=68000000,Downloaded=1270000000,
                    Down=(1.2+wave*4+1.4*Math.Sin(i*.5)+((i>24&&i<37)||i>53?5:0))*1000000,
                    Up=(4+Math.Sin(i*.22)+Math.Sin(i*.94)*.4+wave*2+(i>13&&i<26?4:0))*80000});
            }
            w.View.Accept(data);var history=w.View.History;
            foreach(string code in new[]{"en","zh-TW","zh-CN"}){
                var edit=new OptionMenu(w);
                var root=(StackPanel)edit.StylePage().Child;
                var languages=(StackPanel)((Border)root.Children[2]).Child;
                ((Button)languages.Children[Array.IndexOf(L.Codes,code)]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                var view=w.View;
                Assert(history==view.History&&history.Items.Count==61&&view.LastSample==data,"preserve readings");
                Assert(view.Pin.ToolTip.ToString().Length>0,"pin");
                var menu=new OptionMenu(w);
                Render(menu.StylePage(),"appearance-"+code);
                Render(menu.Build(w.Screens()),"menu-"+code);
                Render(new FieldMenu(prefs.Data,delegate{},delegate{}).Build(),"custom-"+code);
                Render(Layouts.Page(prefs,delegate{},delegate{},delegate{},delegate{}),"layouts-"+code);
                Render(new WarningPanel(prefs.Alarms,delegate{},delegate{},delegate{}).Build("",data),"alerts-"+code);
                Render(new SensorPanel(prefs,delegate{},delegate{},delegate{}).Build(data,"Example"),"sensors-"+code);
                Render(new HistoryPage(w.Trends,delegate{}).Build(),"trend-"+code);
                Tests.Save(view.Full,"panel-"+code);
                Tests.Save(view.Strip,"bar-"+code);
                if(code=="en"){
                    Assert(Fields.Names.All(x=>L.T(x)!=x),"English metric names");
                    Assert(w.Title=="DesktopMeter"&&L.Alert("CPU 占用 97%（持续 10 秒）")=="CPU load 97% (for 10 s)","alert language");
                }
                if(code=="zh-TW")Assert(L.T("内存占用")=="記憶體使用率","traditional labels");
            }
            w.SelectStyle(0);Tests.Save(w.View.Full,"minimal");
            w.SetOpacity(0);Assert(w.View.Strip.Background.Opacity==0&&w.View.Full.Background.Opacity==0,"transparent");
            w.SetOpacity(77);Assert(w.View.Strip.Background.Opacity==.77,"opacity restored");
            w.Close();
            Console.WriteLine("PASS visual policy, 3 languages, saved settings and live language switching");
        }

        // Optional local comparison with the normal collectors and no tray or saved settings.
        // It measures this test process only, not the shared Windows compositor.
        internal static void CompareStyles(Application app)
        {
            var prefs=new Preferences(null);
            var win=new PanelWindow(prefs,true);
            var process=Process.GetCurrentProcess();
            var timer=new DispatcherTimer{Interval=TimeSpan.FromSeconds(1)};
            var clock=new Stopwatch();
            int phase=0, ticks=0, initialReads=0;
            long memory=0;
            double startCpu=0;
            Exception failure=null;
            timer.Tick+=delegate{
                try{
                    ticks++;
                    if(ticks==1)win.SelectStyle(phase);
                    if(ticks==6){
                        initialReads=win.HardwareReads;
                        process.Refresh();startCpu=process.TotalProcessorTime.TotalMilliseconds;
                        memory=0;
                        clock.Restart();
                    }
                    if(ticks>6){
                        process.Refresh();memory+=process.WorkingSet64;
                    }
                    if(ticks==26){
                        double ms=clock.Elapsed.TotalMilliseconds;
                        double cpu=(process.TotalProcessorTime.TotalMilliseconds-startCpu)*100/ms/Environment.ProcessorCount;
                        Console.WriteLine(string.Format(System.Globalization.CultureInfo.InvariantCulture,
                            "Selected {0} active {1} blur {2}, {3:F2} s, CPU {4:F3} %, mean WS {5:F2} MiB, hardware reads {6}",
                            phase,win.StyleNow.Kind,win.GlassActive,ms/1000,cpu,memory/20.0/1048576,win.HardwareReads-initialReads));
                        Assert(win.HardwareReads>initialReads,"sensor polling stopped");
                        phase++;ticks=0;
                    }
                }catch(Exception e){failure=e;}
                if(failure!=null||phase==3){timer.Stop();win.Close();}
            };
            timer.Start();app.Run(win);
            process.Dispose();
            if(failure!=null)throw failure;
            Assert(phase==3,"style comparison interrupted");
        }

        // Compare only a line inside our own synthetic pattern, never record the desktop.
        [DllImport("user32.dll")]static extern IntPtr GetDC(IntPtr w);
        [DllImport("user32.dll")]static extern int ReleaseDC(IntPtr w,IntPtr h);
        [DllImport("gdi32.dll")]static extern uint GetPixel(IntPtr dc,int x,int y);
        static int Contrast(Window w,bool mean=false,bool outside=false){
            var a=w.PointToScreen(new Point(36,outside?6:48));
            IntPtr dc=GetDC(IntPtr.Zero);
            try{
                int min=255,max=0,total=0;
                for(int i=0;i<120;i++){
                    uint value=GetPixel(dc,(int)a.X+i,(int)a.Y);
                    if(value==uint.MaxValue)continue;
                    int brightness=(int)(((value>>16)&255)+((value>>8)&255)+(value&255))/3;
                    total+=brightness;min=Math.Min(min,brightness);max=Math.Max(max,brightness);
                }
                return mean?total/120:max-min;
            }finally{ReleaseDC(IntPtr.Zero,dc);}
        }
        internal static void Glass(Application app)
        {
            var testBrush=new LinearGradientBrush{MappingMode=BrushMappingMode.Absolute,StartPoint=new Point(0,0),EndPoint=new Point(12,0),SpreadMethod=GradientSpreadMethod.Repeat};
            testBrush.GradientStops.Add(new GradientStop(Colors.Black,.49));testBrush.GradientStops.Add(new GradientStop(Colors.White,.5));
            var behind=new Window{Width=392,Height=334,WindowStyle=WindowStyle.None,Background=testBrush,
                ShowInTaskbar=false,ShowActivated=false,ResizeMode=ResizeMode.NoResize,Topmost=true,WindowStartupLocation=WindowStartupLocation.CenterScreen};
            behind.Show();
            bool battery=false;
            var prefs=new Preferences(null){Style=1,Opacity=35,Left=behind.Left+15,Top=behind.Top+15};
            var w=new PanelWindow(prefs,true){BatteryOverride=()=>battery,Topmost=true};
            Exception fail=null;
            var timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(720)};
            int step=0,normal=0,blur=0,dark=0;
            timer.Tick+=delegate{
                try{
                    step++;
                    if(step==1){normal=Contrast(w);w.SelectStyle(2);}
                    if(step==2){
                        blur=Contrast(w);
                        Console.WriteLine("Acrylic {0}, active {1}, pattern contrast normal {2} / acrylic {3}",Backdrop.Supported,w.GlassActive,normal,blur);
                        Assert(w.GlassActive,"native acrylic");
                        Assert(normal>=80&&blur<normal*.65,"pattern blur");
                        behind.Background=Brushes.Black;
                    }
                    if(step==3){dark=Contrast(w,true);Console.WriteLine("Source A: "+Contrast(behind,true,true));behind.Background=Brushes.White;}
                    if(step==4){
                        int bright=Contrast(w,true);Console.WriteLine("Source B: "+Contrast(behind,true,true));
                        Console.WriteLine("Backdrop response to synthetic black/white: {0} to {1}",dark,bright);
                        Assert(Math.Abs(bright-dark)>3,"native surface responds to the background");
                        w.ToggleMode();w.Left+=5;
                    }
                    if(step==5){Assert(w.GlassActive,"attached mini");battery=true;w.SelectStyle(2);Assert(!w.GlassActive&&prefs.Style==2&&prefs.Efficient,"battery release");}
                    if(step==6){battery=false;w.SelectStyle(2);Assert(w.GlassActive,"reconnect");w.SelectPlan(1);Assert(!w.GlassActive,"game release");}
                    if(step==7){w.SelectPlan(0);Assert(w.GlassActive,"restore after gaming");w.HideToTray();Assert(!w.GlassActive,"hide");}
                    if(step==8){w.Reveal();Assert(w.GlassActive,"restore");w.SetOpacity(0);Assert(!w.GlassActive,"transparent release");}
                }catch(Exception e){fail=e;}
                if(fail!=null||step>=8){timer.Stop();w.Close();behind.Close();}
            };
            timer.Start();app.Run(w);
            if(fail!=null)throw fail;
            Assert(step==8&&!w.GlassActive,"cleanup");
            Console.WriteLine("PASS live native blur, mini bar, battery, gaming, opacity and tray transitions");
        }
    }
}
