using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using System.Windows.Media;
using System.Windows.Media.Imaging;
namespace HardwarePanel
{
    internal static class DashboardTests
    {
        static void Check(bool pass,string text){if(!pass)throw new InvalidOperationException(text);}
        static void Save(DashboardWindow win,string name,int width=1104,int height=752)
        {
            var root=(Grid)win.Content;
            MakeIcon.Png(root,width,height);
            File.WriteAllBytes(name+".png",MakeIcon.Png(root,width,height));
        }
        static void Capture(DashboardWindow win,string name)
        {
            var root=win.MainPanel;
            var shot=new RenderTargetBitmap((int)Math.Ceiling(root.ActualWidth),(int)Math.Ceiling(root.ActualHeight),96,96,PixelFormats.Pbgra32);
            var drawing=new DrawingVisual();
            using(var dc=drawing.RenderOpen())
            {
                dc.DrawRectangle(new VisualBrush(root),null,new Rect(0,0,root.ActualWidth,root.ActualHeight));
            }
            shot.Render(drawing);
            var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(shot));
            using(var f=File.Create(name+".png"))encoder.Save(f);
        }
        internal static void Offline()
        {
            int target;
            Check(Displays.Parse(new[]{"--dashboard"},out target)&&target==Displays.Dashboard,"direct launch");
            foreach(var code in new[]{"zh-CN","en","zh-TW"}){
                L.Use(code);
                var prefs=new Preferences(null);
                var host=new PanelWindow(prefs,true);
                var board=new DashboardWindow(host,new Rect(0,0,1500,1000));
                var clock=new DateTime(2026,11,14,16,27,0);
                for(int i=0;i<=500;i++){
                    long t=64000000L+i*2000;
                    double a=Math.Sin(i*.25),b=Math.Sin(i*.62),c=Math.Cos(i*.91);
                    var s=new Sample{CpuTemp=63+7*a+2*b+c,GpuTemp=49+3*b+3*c,CpuRpm=2550+450*a,GpuRpm=1980+130*b,
                        CpuLoad=36+20*a,GpuLoad=13+8*c,RamTotal=31.9,RamUsed=17.5,VramUsed=3.4,VramTotal=8,
                        Card="NVIDIA GeForce RTX 3070 Laptop GPU",Watts=32.7,GpuMHz=1050,CpuGHz=4.08,
                        Millis=t,Time=clock.AddSeconds(2*i),Hz=240,Width=2560,Height=1440,GpuStatus="NVIDIA"};
                    var sensor=new SensorMap();sensor.NativeReadings(s);sensor.Resolve(s,prefs);
                    var net=new NetFrame{Time=s.Time,Millis=t,Down=5242880,Up=271360,Link="Wi-Fi",Connected=true};
                    host.Log.Add(s,net);
                    host.Log.Rows.Last().OnAC=true;host.Log.Rows.Last().Battery=92;
                    host.View.Accept(net);host.View.LastSample=s;
                }
                board.SetVolumes(new List<Volume>{new Volume{Letter="C:",Total=512,Free=82.7}});
                board.RenderLatest();
                Check(board.History.Count==451&&board.History.All(s=>s.Sensors==null&&s.Card==null),"15 minute numeric log");
                Check(board.Overview.Graph.VisibleSamples().Count==31,"one minute of data");
                Save(board,"dashboard-"+code);
                board.Overview.Select(1);board.Overview.SetRange(300);
                Check(board.Overview.Graph.VisibleSamples().Count==151,"five minute fan data");
                if(code=="zh-CN")Save(board,"dashboard-fans",1366,768);
                board.Overview.Select(2);board.Overview.SetRange(900);
                Check(board.Overview.Graph.VisibleSamples().Count==451,"load series");
                if(code=="en")Save(board,"dashboard-small",860,586);
                board.Switch(1);
                board.SetVolumes(new List<Volume>{
                    new Volume{Letter="C:",Total=512,Free=82.7},new Volume{Letter="D:",Total=1024,Free=302},
                    new Volume{Letter="E:",Total=256,Free=10.4}
                });
                Save(board,"dashboard-specs-"+code);
                board.TogglePause();
                var time=board.History.Last().Millis;
                host.Log.Add(new Sample{Time=clock.AddSeconds(1014),Millis=time+14000},null);
                board.RenderLatest();
                Check(board.Frozen&&time==board.History.Last().Millis,"freeze snapshot");
                board.TogglePause();
                Check(!board.Frozen&&board.History.Last().Gap&&board.History.Last().CpuTemp==null,"resume and gap");
                DashboardWindow.SaveLog("samples-"+code+".csv",board.History);
                var text=File.ReadAllLines("samples-"+code+".csv");
                Check(text.Length==board.History.Count+1&&text.All(row=>row.Split(',').Length==21)&&text.Last().EndsWith(",1"),"CSV rows");
                if(code=="en")Check(text[0].StartsWith("Local time")&&board.Title=="DesktopMeter","English export");
                board.Close();host.Close();
            }
            L.Use("zh-CN");
            Console.WriteLine("PASS dashboard, three languages, time ranges, frozen snapshot, data gaps and 21-column CSV");
        }
        static void Press(Button button){button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));}
        internal static void Live(Application app)
        {
            var prefs=new Preferences(null){Compact=true};
            var host=new PanelWindow(prefs,true);
            var timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(1000)};
            int i=0,read=0;
            int start=0;
            Exception failure=null;
            Point pos=new Point();
            timer.Tick+=delegate{
                try{
                    i++;
                    var win=host.Dashboard;
                    if(i==1){
                        pos=new Point(host.Left,host.Top);
                        Press(host.View.MaximizeBar);
                    }
                    if(i==2){
                        Check(win!=null&&win.WindowState==WindowState.Maximized&&!host.IsVisible&&prefs.Compact,"mini -> maximized");
                        Console.WriteLine("Maximized window {0} x {1}, dashboard content {2} x {3}",win.ActualWidth,win.ActualHeight,win.MainPanel.ActualWidth,win.MainPanel.ActualHeight);
                        var top=win.MainPanel.PointToScreen(new Point());
                        var end=win.MainPanel.PointToScreen(new Point(win.MainPanel.ActualWidth,win.MainPanel.ActualHeight));
                        var work=System.Windows.Forms.Screen.FromHandle(new System.Windows.Interop.WindowInteropHelper(win).Handle).WorkingArea;
                        Console.WriteLine("Dashboard bounds {0} - {1}, work area {2}",top,end,work);
                        Check(top.X>=work.Left-1&&top.Y>=work.Top-1&&end.X<=work.Right+1&&end.Y<=work.Bottom+1&&
                            end.X-top.X>work.Width*.94&&end.Y-top.Y>work.Height*.94,"maximize respects work area");
                        read=host.HardwareReads;
                    }
                    if(i==5){
                        Check(host.HardwareReads>read&&win.History.Count>0,"shared sampling");
                        win.TogglePause();start=win.History.Count;read=host.HardwareReads;
                    }
                    if(i==8){
                        Check(host.HardwareReads>read&&win.History.Count==start,"monitoring while frozen");
                        win.TogglePause();win.Switch(1);
                    }
                    if(i==9){Check(win.CurrentPage==1,"details");Capture(win,"dashboard-live-specs");win.Switch(0);}
                    if(i==12){
                        Capture(win,"dashboard-live");
                        win.Maximize();Check(win.WindowState==WindowState.Normal,"restore size");
                        var s=host.View.LastSample;
                        Console.WriteLine("Live {0} C {1} RPM / {2} C {3} RPM / {4} Hz, {5} rows",s.CpuTemp,s.CpuRpm,s.GpuTemp,s.GpuRpm,s.Hz,win.History.Count);
                        win.Close();
                    }
                    if(i==13){
                        Check(host.Dashboard==null&&host.IsVisible&&prefs.Compact&&Math.Abs(pos.X-host.Left)<2&&Math.Abs(pos.Y-host.Top)<2,"restore mini position");
                        host.ToggleMode();Press(host.View.Maximize);
                    }
                    if(i==14){Check(win!=null&&win.WindowState==WindowState.Maximized,"widget -> dashboard");win.Close();}
                    if(i==15){
                        Check(host.IsVisible&&!prefs.Compact&&host.Dashboard==null,"restore full panel");
                        host.MoveTo(Displays.Dashboard);
                    }
                    if(i==16)Check(win!=null&&win.IsVisible,"launch via command");
                }catch(Exception e){failure=e;}
                if(failure!=null||i==16){timer.Stop();host.Close();}
            };
            timer.Start();app.Run(host);
            if(failure!=null)throw failure;
            Check(i==16,"live dashboard cancelled");
            Console.WriteLine("PASS maximize, restore, freeze, live inventory, return to both layouts and close");
        }
    }
}
