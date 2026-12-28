using System;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

namespace HardwarePanel
{
    internal static class DisplayTests
    {
        static void Test(bool ok,string name)
        {
            if(!ok)throw new InvalidOperationException("Display test failed: "+name);
        }
        static readonly DisplaySlot MainScreen=new DisplaySlot{Number=1,Primary=true,
            Work=new Rect(0,0,1600,860),Width=2400,Height=1350};
        static readonly DisplaySlot LeftScreen=new DisplaySlot{Number=2,
            Work=new Rect(-1280,-120,1280,980),Width=1920,Height=1530};
        static readonly DisplaySlot UpperScreen=new DisplaySlot{Number=3,
            Work=new Rect(20,-1000,1300,960),Width=1950,Height=1440};
        internal static void CheckLayouts()
        {
            int target;
            Test(Displays.Parse(new[]{"--screen","secondary"},out target)&&target==-1,"secondary");
            Test(Displays.Parse(new[]{"--screen=primary"},out target)&&target==-2,"primary");
            Test(Displays.Parse(new[]{"--screen","3"},out target)&&target==3,"number");
            Test(!Displays.Parse(new[]{"--screen","-5"},out target)&&!Displays.Parse(new[]{"--screen=0"},out target),"invalid choice");
            var one=new[]{MainScreen};var dual=new[]{MainScreen,LeftScreen};var three=new[]{MainScreen,LeftScreen,UpperScreen};
            var full=new Size(Widget.Width,Widget.Height);var strip=new Size(Widget.StripWidth,Widget.StripHeight);
            var o=new Preferences("test-display-anchors.ini"){Target=Displays.Secondary};
            Test(Displays.Locate(dual,o,full)==new Point(-380,538),"left of real origin");
            Test(Displays.Locate(one,o,full)==new Point(1220,538),"fallback");
            Test(Displays.Locate(three,o,strip)==new Point(-306,800),"strip chosen screen");
            o.Target=3;
            Test(Displays.Locate(three,o,full)==new Point(940,-362),"above primary");
            Displays.Remember(three,o,new Rect(42,-946,362,304));o.Save();
            var saved=new Preferences("test-display-anchors.ini");saved.Read();
            Test(saved.Target==3 && Displays.Locate(three,saved,strip)==new Point(42,-946),"restore offset");
            Displays.Remember(one,saved,new Rect(22,22,362,304));
            Test(saved.Target==3 && Displays.Locate(three,saved,full)==new Point(42,-946),"reconnect");
            saved.Target=77;
            Test(Displays.Locate(dual,saved,full)==new Point(1220,538),"missing numbered screen");
            saved.Target=Displays.Auto;saved.Left=-10000;saved.Top=0;
            Test(MainScreen.Work.Contains(new Rect(Displays.Locate(one,saved,full),full)),"clamp legacy position");
            Console.WriteLine("PASS screen selection, docking, negative coordinates, disconnection and restore");
        }
        internal static int Relay(string id,string arg)
        {
            int target;Guid guid;
            if(!Guid.TryParseExact(id,"N",out guid)||!Displays.Parse(new[]{"--screen",arg},out target))return 2;
            return Start.Run(target,"."+id);
        }
        static void Send(string id,string arg)
        {
            var spec=new ProcessStartInfo(Assembly.GetExecutingAssembly().Location,"relay "+id+" "+arg){
                UseShellExecute=false,CreateNoWindow=true};
            using(var p=Process.Start(spec))Test(p.WaitForExit(5000)&&p.ExitCode==0,"IPC "+arg);
        }
        static Border Menu(PanelWindow w,string file)
        {
            var card=new OptionMenu(w).Build(w.Screens());
            card.Measure(new Size(250,1000));card.Width=Math.Ceiling(card.DesiredSize.Width);
            card.Height=Math.Ceiling(card.DesiredSize.Height);
            Tests.Save(card,file,1.5);
            return card;
        }
        internal static int Run()
        {
            string session=Guid.NewGuid().ToString("N");
            var o=new Preferences("test-displays.ini");
            var w=new PanelWindow(o,true){Opacity=0};
            int step=0;Exception error=null;
            var timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(1050)};
            timer.Tick+=delegate{
                try{
                    step++;
                    var bounds=new Rect(w.Left,w.Top,w.Width,w.Height);
                    Console.WriteLine("step {0} selection {1}, bounds {2}",step,o.Target,bounds);
                    if(step==1)
                    {
                        var physical=w.Screens();
                        foreach(var s in physical)Console.WriteLine("DISPLAY{0} primary={1} {2} work={3}",s.Number,s.Primary,s.SizeText,s.Work);
                        Test(o.Target==Displays.Secondary,"CLI on startup");
                        Test((Displays.Requested(physical,-1)??Displays.Home(physical)).Work.Contains(bounds),"physical position");
                        var card=Menu(w,"screens-real");
                        var item=((StackPanel)card.Child).Children.OfType<Button>().First(b=>System.Windows.Automation.AutomationProperties.GetName(b)=="主屏");
                        item.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                        Test(o.Target==Displays.Primary,"screen menu");
                        w.ScreenProvider=()=>new[]{MainScreen,LeftScreen,UpperScreen};
                        Send(session,"secondary");
                    }
                    else if(step==2)
                    {
                        Test(o.Target==Displays.Secondary&&LeftScreen.Work.Contains(bounds),"IPC secondary placement");
                        Menu(w,"screens-three");
                        w.ToggleMode();Test(w.Left<0,"keep strip on left");
                        w.ScreenProvider=()=>new[]{MainScreen};w.PlaceOnScreen();
                        Test(w.Left>=0&&o.Target==Displays.Secondary,"primary fallback");
                        w.ScreenProvider=()=>new[]{MainScreen,LeftScreen,UpperScreen};w.PlaceOnScreen();
                        Test(w.Left<0,"return to secondary");
                        w.HideToTray();Send(session,"3");
                    }
                    else if(step==3)
                    {
                        Test(w.IsVisible && o.Target==3 && UpperScreen.Work.Contains(bounds),"show on numbered display");
                        w.ToggleMode();Send(session,"primary");
                    }
                    else if(step==4)
                    {
                        Test(o.Target==Displays.Primary && MainScreen.Work.Contains(bounds),"IPC primary");
                        timer.Stop();w.Close();
                    }
                }catch(Exception ex){error=ex;timer.Stop();w.Close();}
            };
            timer.Start();
            int result=Start.Run(Displays.Secondary,"."+session,w);
            if(error!=null)throw error;
            Test(step==4&&result==0,"completion");
            Console.WriteLine("PASS real screen inventory, menu, simulated displays and live cross-process commands");
            return result;
        }
    }
}
