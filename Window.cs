using System;
using System.Reflection;
using System.Threading;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Win32;
using Forms=System.Windows.Forms;
using Drawing=System.Drawing;

namespace HardwarePanel
{
    internal sealed partial class PanelWindow : Window
    {
        internal readonly Preferences Options;
        internal Widget View{get;private set;}
        readonly OptionMenu menu;
        readonly Warnings warnings=new Warnings();
        internal readonly HistoryBuffer Trends=new HistoryBuffer();
        volatile DisplaySlot screen;
        volatile bool frameActive;
        string cpuTop="",ramTop="",cpuStamp="",ramStamp="";
        static string Ranking(string title,string time,string data){
            return time==""?"":L.T(title)+time+(data==null?L.T("\n正在统计…"):"\n"+L.T(data));
        }
        internal string RecentAlarms{get{return L.Alert(warnings.Recent)+Ranking("\n\nCPU 占用前三   ·   ",cpuStamp,cpuTop)+Ranking("\n\n内存工作集前三   ·   ",ramStamp,ramTop);}}
        internal void SelectPlan(int index)
        {
            if(index<0||index>=Options.Plans.Length)return;
            int previous=Options.Profile;
            if(index==4&&previous!=4){
                Options.ReturnScreen=Options.Target==Displays.Auto?
                    (Displays.At(Screens(),new Rect(Left,Top,Width,Height)).Primary?Displays.Primary:Displays.At(Screens(),new Rect(Left,Top,Width,Height)).Number):Options.Target;
            }
            Options.Profile=index;
            RefreshStyle();
            if(Options.Compact!=(index==3))ToggleMode();
            ApplyFields();
            if(index==4)MoveTo(Displays.Secondary);
            else if(previous==4&&Options.Target==Displays.Secondary)MoveTo(Options.ReturnScreen);
        }
        internal void SetEco(bool on){Options.Eco=on;SaveSoon();}
        internal void SetFollow(bool on){Options.Follow=on;RefreshScreen();SaveSoon();}
        internal void RefreshScreen()
        {
            var list=Screens();
            screen=Options.Follow?Displays.At(list,ReadingBounds()):Displays.Home(list);
            if(View.LastSample!=null){
                Displays.ReadMode(View.LastSample,screen);
                View.Accept(View.LastSample);View.PaintWarnings(warnings);
            }
        }
        void OnAlarm(string message,bool cpu,bool ram)
        {
            if(!cpu&&!ram){Notify(L.T("桌面监控 · 硬件报警"),message);return;}
            string stamp=DateTime.Now.ToString("HH:mm:ss");
            if(cpu){cpuStamp=stamp;cpuTop=null;}
            if(ram){ramStamp=stamp;ramTop=null;}
            ThreadPool.QueueUserWorkItem(delegate{
                var result=ProcessStats.Capture(cpu,ram);
                Post(delegate{
                    string extra="";
                    if(cpu){
                        string text=string.IsNullOrEmpty(result.Cpu)?"进程数据不可用":result.Cpu;
                        cpuTop=text;extra+="\nCPU\n"+L.T(text);
                    }
                    if(ram){
                        string text=string.IsNullOrEmpty(result.Memory)?"进程数据不可用":result.Memory;
                        ramTop=text;extra+=L.T("\n内存\n")+L.T(text);
                    }
                    menu.RefreshAlarmHistory();
                    Notify(L.T("桌面监控 · 高占用报警"),message+extra);
                });
            });
        }
        volatile bool loadOnly;
        readonly DispatcherTimer persist=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(320)};
        readonly bool testing;
        readonly ManualResetEvent stop=new ManualResetEvent(false);
        readonly AutoResetEvent changed=new AutoResetEvent(false);
        readonly DispatcherTimer watchdog=new DispatcherTimer{Interval=TimeSpan.FromSeconds(3)};
        readonly DispatcherTimer reflow=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(600)};
        internal Func<DisplaySlot[]> ScreenProvider {get;set;}
        internal DisplaySlot[] Screens(){return ScreenProvider==null?Displays.Current(this):ScreenProvider();}
        Forms.NotifyIcon tray;
        Drawing.Icon icon;
        Thread network, hardware;
        volatile bool closing, hardwareActive;
        volatile int hardwareSession;
        bool loaded;
        Point? dragFrom;
        internal int HardwareReads {get;private set;}
        internal PanelWindow(Preferences options,bool forTests=false)
        {
            Options=options;
            persist.Tick+=delegate{persist.Stop();Save();};
            testing=forTests;
            Title=L.T("桌面监控");FontFamily=U.Body;FontSize=13;
            WindowStyle=WindowStyle.None;ResizeMode=ResizeMode.NoResize;
            WindowStartupLocation=WindowStartupLocation.Manual;
            AllowsTransparency=true;Background=Brushes.Transparent;
            ShowActivated=false;ShowInTaskbar=false;
            UseLayoutRounding=true;
            TextOptions.SetTextRenderingMode(this,TextRenderingMode.Grayscale);
            menu=new OptionMenu(this);
            View=new Widget(TogglePin,ToggleMode,delegate{menu.Open(false);},Close,null,ShowDashboard);
            View.Configure(Options.Data);SetView(); ApplyStyle();ReadSystemStyle();
            Rect work=SystemParameters.WorkArea;
            Left=double.IsNaN(Options.Left)?work.Right-Width-18:Options.Left;
            Top=double.IsNaN(Options.Top)?work.Bottom-Height-18:Options.Top;
            SourceInitialized+=delegate{PlaceOnScreen();};
            reflow.Tick+=delegate{reflow.Stop();if(Dashboard!=null){RefreshScreen();Dashboard.RenderLatest(true);}else if(IsVisible && WindowState!=WindowState.Minimized)PlaceOnScreen();};
            Loaded+=delegate
            {
                if(loaded)return;loaded=true;
                if(!testing)
                {
                    CreateTray();
                    SystemEvents.DisplaySettingsChanged+=DisplayChanged;
                    SystemEvents.PowerModeChanged+=PowerChanged;
                    SystemEvents.UserPreferenceChanged+=SystemStyleChanged;
                }
                UpdateActivity();
                BeginSampling();
            };
            IsVisibleChanged+=delegate{if(loaded && !closing)UpdateActivity();};
            StateChanged+=delegate{if(loaded && !closing)UpdateActivity();};
            Closed+=delegate
            {
                if(persist.IsEnabled){persist.Stop();Save();}
                closing=true;stop.Set();watchdog.Stop();reflow.Stop();
                if(!testing){
                    SystemEvents.DisplaySettingsChanged-=DisplayChanged;
                    SystemEvents.PowerModeChanged-=PowerChanged;
                    SystemEvents.UserPreferenceChanged-=SystemStyleChanged;
                }
                if(Dashboard!=null)Dashboard.Close();
                backdrop.Dispose();
                menu.Dismiss();
                DisposeTray();
                if(network!=null)network.Join(300);
                if(hardware!=null)hardware.Join(600);
            };
            MouseRightButtonUp+=delegate(object sender,MouseButtonEventArgs e){e.Handled=true;menu.Open(true);};
            MouseLeftButtonDown+=MouseDownForDrag;
            MouseLeftButtonUp+=delegate{dragFrom=null;};
            MouseMove+=DragIfNeeded;
            PreviewKeyDown+=OnShortcut;
        }

        void OnShortcut(object sender,KeyEventArgs e)
        {
            if(Keyboard.Modifiers!=ModifierKeys.Control || e.IsRepeat)return;
            if(e.Key==Key.Enter)ShowDashboard();
            else if(e.Key==Key.M)ToggleMode();
            else if(e.Key==Key.T)TogglePin();
            else if(e.Key==Key.H)HideToTray();
            else if(e.Key==Key.S)OpenSensors();
            else if(e.Key==Key.A)OpenAlarms();
            else if(e.Key==Key.D)menu.OpenFields();
            else if(e.Key==Key.P)menu.OpenProfiles();
            else if(e.Key==Key.E)menu.OpenAppearance();
            else if(e.Key==Key.L)menu.OpenHistory();
            else if(e.Key==Key.D1 || e.Key==Key.NumPad1)MoveTo(Displays.Primary);
            else if(e.Key==Key.D2 || e.Key==Key.NumPad2)MoveTo(Displays.Secondary);
            else return;
            e.Handled=true;
        }
        void ApplyStyle()
        {
            Topmost=!testing && Options.Pinned;
            View.Appearance(Options.Pinned,Options.Opacity/100.0,Options.Bits);
            if(StyleNow!=null)RefreshStyle();
        }
        void Save()
        {
            Options.Left=Left;Options.Top=Top;
            Options.Save();
        }
        internal void TogglePin(){Options.Pinned=!Options.Pinned;ApplyStyle();Save();}
        internal void SetSensor(int slot,string key)
        {
            Options.SensorKeys[slot]=key;
            if(slot==0||slot==2)warnings.Clear(slot==0?2:3);
            Save();
            if(View.LastSample!=null && View.LastSample.Sensors!=null)
            {
                View.LastSample.Sensors.Resolve(View.LastSample,Options);
                View.Accept(View.LastSample);
            }
        }
        internal void OpenSensors()
        {
            if(Options.Compact)ToggleMode();
            menu.OpenSensors();
        }
        internal void SetBits(bool bits){Options.Bits=bits;ApplyStyle();UpdateTray();Save();}
        void SaveSoon(){persist.Stop();persist.Start();}
        internal void SetOpacity(int percent)
        {
            Options.Opacity=Math.Max(0,Math.Min(100,percent));
            RefreshStyle();
            SaveSoon();
        }
        internal void OpenAlarms(){menu.OpenAlarms();}
        internal void UpdateAlarms()
        {
            warnings.Reset();View.PaintWarnings(warnings);UpdateActivity();UpdateTray();SaveSoon();
        }
        internal void TryAlarm(){Notify(L.T("桌面监控 · 测试通知"),L.T("这是一条测试消息，无需处理。"),true);}
        void Notify(string title,string message,bool demo=false)
        {
            if(testing)return;
            if(tray!=null)
            {
                try{tray.ShowBalloonTip(6000,title,message,demo?Forms.ToolTipIcon.Info:Forms.ToolTipIcon.Warning);return;}
                catch(Exception){}
            }
            if(demo)MessageBox.Show(this,L.T("托盘不可用，真实报警将通过面板高亮提醒。"),L.T("桌面监控"));
        }
        internal void ApplyFields()
        {
            var screen=WorkingArea();
            bool bottom=Top+Height/2>screen.Top+screen.Height/2;
            double oldHeight=Height;
            View.Configure(Options.Data);
            SetView();
            if(bottom)Top+=oldHeight-Height;
            Clamp();RefreshScreen();UpdateActivity();View.PaintWarnings(warnings);Save();
        }
        void SetView()
        {
            Width=Options.Compact?Widget.StripWidth:Widget.Width;
            Height=Options.Compact?Widget.StripHeight:View.Full.Height;
            Content=Options.Compact?View.Strip:View.Full;
            View.Mini=Options.Compact;View.PaintNetwork();
            if(!View.Mini && View.LastSample!=null){View.Accept(View.LastSample);View.PaintWarnings(warnings);}
        }
        internal void ToggleMode()
        {
            menu.Dismiss();dragFrom=null;
            var screen=WorkingArea();
            double x=Left,y=Top,oldW=Width,oldH=Height;
            bool right=x+Width/2>screen.Left+screen.Width/2,bottom=y+Height/2>screen.Top+screen.Height/2;
            Options.Compact=!Options.Compact;
            SetView();
            Left=x+(right?oldW-Width:0);
            Top=y+(bottom?oldH-Height:0);
            Clamp();UpdateActivity();Save();
        }
        internal Rect WorkingArea()
        {
            return Displays.At(Screens(),new Rect(Left,Top,Width,Height)).Work;
        }
        void Clamp()
        {
            var area=WorkingArea();
            Left=Math.Max(area.Left,Math.Min(Left,area.Right-Width));
            Top=Math.Max(area.Top,Math.Min(Top,area.Bottom-Height));
        }
        internal void PlaceOnScreen()
        {
            var pt=Displays.Locate(Screens(),Options,new Size(Width,Height));
            Left=pt.X;Top=pt.Y;RefreshScreen();
        }
        internal void MoveTo(int target)
        {
            if(target==Displays.Dashboard){ShowDashboard();return;}
            if(target==Displays.Auto){if(Dashboard!=null)ShowDashboard();else Reveal();return;}
            menu.Dismiss();
            Options.Target=target;
            Options.DockX=Options.DockY=-19;
            if(!IsVisible&&Dashboard==null)Show();
            if(WindowState==WindowState.Minimized)WindowState=WindowState.Normal;
            PlaceOnScreen();Save();
            if(Dashboard!=null){RelocateDashboard();return;}
            if(!testing && Displays.Requested(Screens(),target)==null)
            {
                var tip=new System.Windows.Controls.ToolTip {Content=L.T("等待副屏连接，暂时显示在主屏。"),PlacementTarget=this,
                    Placement=System.Windows.Controls.Primitives.PlacementMode.Top,StaysOpen=true};
                var timeout=new DispatcherTimer{Interval=TimeSpan.FromSeconds(3)};
                timeout.Tick+=delegate{timeout.Stop();tip.IsOpen=false;};
                tip.IsOpen=true;timeout.Start();
            }
        }
        void DisplayChanged(object sender,EventArgs e)
        {
            Post(delegate{menu.Dismiss();ReadSystemStyle();reflow.Stop();reflow.Start();});
        }
        void MouseDownForDrag(object sender,MouseButtonEventArgs e)
        {
            if(e.Handled)return;
            if(e.ClickCount==2){ToggleMode();e.Handled=true;return;}
            dragFrom=e.GetPosition(this);
        }
        void DragIfNeeded(object sender,MouseEventArgs e)
        {
            if(!dragFrom.HasValue)return;
            if(e.LeftButton!=MouseButtonState.Pressed){dragFrom=null;return;}
            Point pos=e.GetPosition(this);
            if(Math.Abs(dragFrom.Value.X-pos.X)<SystemParameters.MinimumHorizontalDragDistance &&
                Math.Abs(dragFrom.Value.Y-pos.Y)<SystemParameters.MinimumVerticalDragDistance)return;
            dragFrom=null;
            try
            {
                DragMove();Clamp();RefreshScreen();
                Displays.Remember(Screens(),Options,new Rect(Left,Top,Width,Height));
                Save();
            }catch(InvalidOperationException){}
        }
        void CreateTray()
        {
            try
            {
                icon=Drawing.Icon.ExtractAssociatedIcon(Assembly.GetExecutingAssembly().Location);
                if(icon==null)throw new InvalidOperationException();
                var context=new Forms.ContextMenuStrip();
                context.Items.Add(L.T("显示桌面监控"),null,delegate{Reveal();});
                context.Items.Add(L.T("最大化概览"),null,delegate{ShowDashboard();});
                context.Items.Add(L.T("切换面板 / 迷你条"),null,delegate{Reveal();ToggleMode();});
                context.Items.Add(L.T("显示方案"),null,delegate{Reveal();menu.OpenProfiles();});
                context.Items.Add(L.T("历史曲线"),null,delegate{Reveal();menu.OpenHistory();});
                context.Items.Add(L.T("外观与语言")+(L.English?"":" / Language"),null,delegate{Reveal();menu.OpenAppearance();});
                context.Items.Add(L.T("自定义显示"),null,delegate{Reveal();menu.OpenFields();});
                context.Items.Add(L.T("报警设置与记录"),null,delegate{Reveal();OpenAlarms();});
                context.Items.Add(L.T("移回主屏右下角"),null,delegate{MoveTo(Displays.Primary);});
                context.Items.Add(L.T("移到副屏右下角"),null,delegate{MoveTo(Displays.Secondary);});
                context.Items.Add(new Forms.ToolStripSeparator());
                context.Items.Add(L.T("退出"),null,delegate{Close();});
                tray=new Forms.NotifyIcon {Icon=icon,Text=Title,ContextMenuStrip=context,Visible=true};
                tray.MouseClick+=delegate(object sender,Forms.MouseEventArgs e){
                    if(e.Button==Forms.MouseButtons.Left){if(IsVisible)HideToTray();else Reveal();}
                };
            }
            catch{DisposeTray();ShowInTaskbar=true;}
        }
        void DisposeTray()
        {
            if(tray!=null)
            {
                tray.Visible=false;
                if(tray.ContextMenuStrip!=null)tray.ContextMenuStrip.Dispose();
                tray.Dispose();tray=null;
            }
            if(icon!=null){icon.Dispose();icon=null;}
        }
        void UpdateTray()
        {
            if(tray==null)return;
            var f=View.History.Current;
            if(f==null)return;
            string title=L.T("桌面监控 · ")+L.T(f.Link)+"\n↓ "+RateLabel.Rate(f.Down,Options.Bits)+"    ↑ "+RateLabel.Rate(f.Up,Options.Bits);
            if(warnings.Current.Length>0)title=L.T("报警 · ")+L.Alert(warnings.Current);
            tray.Text=title.Length>63?title.Substring(0,63):title;
        }
        internal void HideToTray()
        {
            menu.Dismiss();
            if(tray==null && !testing){ShowInTaskbar=true;WindowState=WindowState.Minimized;return;}
            Hide();
        }
        internal void Reveal()
        {
            if(closing)return;
            if(Dashboard!=null){Dashboard.Close();return;}
            if(!IsVisible)Show();
            if(WindowState==WindowState.Minimized)WindowState=WindowState.Normal;
            PlaceOnScreen();View.PaintNetwork();
            if(!testing)Activate();
        }
        void Post(Action action)
        {
            if(closing || Dispatcher.HasShutdownStarted)return;
            Dispatcher.BeginInvoke(DispatcherPriority.Background,new Action(delegate{if(!closing)action();}));
        }
        void UpdateActivity()
        {
            bool visible=!Options.Compact && IsVisible && WindowState!=WindowState.Minimized;
            bool mini=Options.Compact&&IsVisible&&WindowState!=WindowState.Minimized;
            Options.Quiet=(!visible&&Dashboard==null) || Options.Profile==1;
            RefreshStyle();
            bool frames=(visible||mini)&&Options.Data.NeedsFrames(mini);
            if(frames!=frameActive){frameActive=frames;View.SetFrames(new FrameSample());}
            bool next=Dashboard!=null || Options.Alarms.Any || visible || (mini && Options.Data.HardwareBar);
            bool light=Dashboard==null&&!visible && next && !(mini&&Options.Data.ThermalBar) && !Options.Alarms.Enabled[2] && !Options.Alarms.Enabled[3];
            if(next==hardwareActive && light==loadOnly)return;
            hardwareSession++;
            loadOnly=light;
            hardwareActive=next;
            if(next && View.LastSample!=null)
                View.Accept(new Sample{EcStatus=L.T("正在更新"),GpuStatus=L.T("正在更新")});
            changed.Set();
        }
        void BeginSampling()
        {
            watchdog.Tick+=delegate
            {
                long now=(long)Native.GetTickCount64();
                Trends.Trim(now);Log.Trim(now);
                if(BatteryOverride==null&&Options.OnBattery!=VisualPolicy.Saving())ReadSystemStyle();
                if(hardwareActive && View.LastSample!=null && now-View.LastSample.Millis>6500 && View.LastSample.Millis>0)
                {
                    View.Accept(new Sample{EcStatus=L.T("等待硬件更新"),GpuStatus=L.T("等待硬件更新")});
                    warnings.Reset();View.PaintWarnings(warnings);UpdateTray();
                    if(Dashboard!=null)Dashboard.RenderLatest(true);
                    menu.RefreshSensors();
                }
                var f=View.History.Current;
                if(f!=null && now-f.Millis>5000)
                {
                    View.Accept(new NetFrame{Time=DateTime.Now,Millis=now,Link=L.T("待更新"),Description=L.T("等待网卡更新"),Gap=true,
                        Downloaded=f.Downloaded,Uploaded=f.Uploaded});
                    UpdateTray();
                }
            };
            watchdog.Start();
            network=new Thread(ReadNetwork){IsBackground=true,Name="Network traffic"};
            hardware=new Thread(ReadHardware){IsBackground=true,Name="Desktop sensors"};
            network.Start();hardware.Start();
        }
        void ReadNetwork()
        {
            var meter=new NetworkMeter();
            var frames=new FrameMeter();
            while(!closing)
            {
                long start=(long)Native.GetTickCount64();
                var frame=meter.Read();
                FrameSample rendering=frameActive?frames.Read():null;
                if(rendering==null)frames.Reset();
                Post(delegate{
                    if(frameActive&&rendering!=null)View.SetFrames(rendering);
                    if(IsVisible)View.Accept(frame);else View.History.Add(frame);
                    if(Dashboard!=null)Dashboard.UpdateNetwork(frame);
                    UpdateTray();
                });
                var elapsed=(long)Native.GetTickCount64()-start;
                if(stop.WaitOne((int)Math.Max(100,1000-elapsed)))return;
            }
        }
        void ReadHardware()
        {
            var signals=new WaitHandle[]{stop,changed};
            while(!closing)
            {
                if(!hardwareActive){if(WaitHandle.WaitAny(signals)==0)return;continue;}
                changed.Reset();
                int session=hardwareSession;
                try
                {
                    using(var reader=new Monitor(View.Machine,Options,loadOnly))
                    {
                        if(stop.WaitOne(320))return;
                        while(!closing && hardwareActive && session==hardwareSession)
                        {
                            long start=(long)Native.GetTickCount64();
                            var sourceScreen=screen;
                            var sample=reader.Read(sourceScreen);
                            Post(delegate{
                                if(hardwareActive && session==hardwareSession)
                                {
                                    if(sourceScreen!=screen)Displays.ReadMode(sample,screen);
                                    Trends.Add(sample);Log.Add(sample,View.History.Current);
                                    if(IsVisible)View.Accept(sample);else View.LastSample=sample;
                                    menu.RefreshSensors();HardwareReads++;
                                    string warning=warnings.Observe(sample,Options.Alarms);
                                    View.PaintWarnings(warnings);UpdateTray();
                                    if(Dashboard!=null)Dashboard.RenderLatest();
                                    if(warning.Length>0){if(IsVisible)View.Pulse();OnAlarm(L.Alert(warning),warnings.CpuAlert,warnings.RamAlert);}
                                }
                            });
                            long elapsed=(long)Native.GetTickCount64()-start;
                            if(WaitHandle.WaitAny(signals,(int)Math.Max(200,2000-elapsed))==0)return;
                        }
                    }
                }
                catch(Exception)
                {
                    Post(delegate{
                        if(hardwareActive && session==hardwareSession)
                        {
                            warnings.Reset();View.PaintWarnings(warnings);UpdateTray();
                            View.Accept(new Sample{EcStatus=L.T("暂时无法读取主板数据"),GpuStatus=L.T("暂时无法读取显卡数据")});
                            if(Dashboard!=null)Dashboard.RenderLatest(true);
                        }
                    });
                    if(WaitHandle.WaitAny(signals,5000)==0)return;
                }
            }
        }
    }
}
