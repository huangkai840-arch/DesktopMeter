using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Shell;
using System.Windows.Interop;
using System.Runtime.InteropServices;
using System.Windows.Threading;
using Microsoft.Win32;

namespace HardwarePanel
{
    internal sealed partial class DashboardWindow : Window
    {
        internal const double NormalWidth=1104,NormalHeight=752;
        readonly PanelWindow host;
        internal readonly Machine MachineData;
        readonly Inventory inventory=new Inventory();
        internal readonly List<Sample> History=new List<Sample>();
        internal readonly Dashboard Overview;
        internal readonly DetailPage Details;
        internal readonly Grid MainPanel;
        readonly Grid container;
        readonly WindowChrome chrome;
        readonly ScaleTransform scale=new ScaleTransform(1,1);
        readonly Button[] tabs=new Button[2];
        readonly Border[] lines=new Border[2];
        Button pause,period,maximize,storage;
        TextBlock power,updated,online,rx,tx,uptime,diskText;
        Ellipse lamp;
        Border toast;
        readonly DispatcherTimer toastTimer=new DispatcherTimer { Interval=TimeSpan.FromSeconds(2.8) };
        int page;
        internal DashboardWindow(PanelWindow owner,Rect work)
        {
            host=owner;MachineData=host.View.Machine;
            Title=L.T("硬件监控");
            Background=U.Canvas;Foreground=U.White;
            WindowStyle=WindowStyle.None;ResizeMode=ResizeMode.CanResize;
            chrome=new WindowChrome{CaptionHeight=0,ResizeBorderThickness=new Thickness(6),GlassFrameThickness=new Thickness(0),
                CornerRadius=new CornerRadius(0),UseAeroCaptionButtons=false};
            WindowChrome.SetWindowChrome(this,chrome);
            SourceInitialized+=delegate{
                var src=PresentationSource.FromVisual(this) as HwndSource;
                if(src!=null)src.AddHook(FitWorkArea);
            };
            WindowStartupLocation=WindowStartupLocation.Manual;
            double f=Math.Min(1,Math.Min((work.Width-22)/NormalWidth,(work.Height-20)/NormalHeight));
            Width=NormalWidth*f;Height=NormalHeight*f;
            Left=work.Left+(work.Width-Width)/2;Top=work.Top+(work.Height-Height)/2;
            MinWidth=Math.Min(860,Width);MinHeight=Math.Min(586,Height);
            FontFamily=U.Body;FontSize=13; UseLayoutRounding=true;
            TextOptions.SetTextRenderingMode(this,TextRenderingMode.ClearType);
            container=U.Grid();
            Content=container;
            MainPanel=U.Place(container,U.Grid());
            MainPanel.Background=U.Canvas;
            MainPanel.LayoutTransform=scale;
            U.Rows(MainPanel,64,56,-1,46);
            U.Place(MainPanel,TopBar());
            U.Place(MainPanel,Toolbar(),0,1);
            Overview=new Dashboard(MachineData,History);
            Details=new DetailPage(MachineData,inventory);
            U.Place(MainPanel,U.Pad(Overview.Content,24,0,24),0,2);
            U.Place(MainPanel,U.Pad(Details.Content,24,0,24),0,2);
            U.Place(MainPanel,Footer(),0,3);
            toast=U.Place(container,U.Box(null,U.Soft,10,19,12,U.Border));
            toast.VerticalAlignment=VerticalAlignment.Bottom; toast.HorizontalAlignment=HorizontalAlignment.Center;
            toast.Margin=new Thickness(0,0,0,48);toast.Visibility=Visibility.Collapsed;
            toastTimer.Tick+=delegate{toast.Visibility=Visibility.Collapsed;toastTimer.Stop();};
            Switch(0); SetPeriod(2); UpdatePause();
            container.SizeChanged+=delegate{Fit();};
            StateChanged+=delegate{
                bool max=WindowState==WindowState.Maximized;
                container.Margin=new Thickness(max?2:0);
                maximize.Content=U.Icon(max?"restore":"max",U.Text,17,1.5);
                maximize.ToolTip=L.T(max?"还原":"最大化");
                AutomationProperties.SetName(maximize,(string)maximize.ToolTip);
                if(IsLoaded&&!IsIconic)RenderLatest(true);
            };
            PreviewKeyDown+=delegate(object sender,KeyEventArgs e)
            {
                if(e.IsRepeat)return;
                if(e.Key==Key.Escape){Close();e.Handled=true;return;}
                if(Keyboard.Modifiers!=ModifierKeys.Control)return;
                if(e.Key==Key.M||e.Key==Key.Enter)Close();
                else if(e.Key==Key.P)TogglePause();
                else if(e.Key==Key.S)Export();
                else if(e.Key==Key.D1||e.Key==Key.NumPad1)Switch(0);
                else if(e.Key==Key.D2||e.Key==Key.NumPad2)Switch(1);
                else return;
                e.Handled=true;
            };
            Loaded+=delegate{StartInventory();RenderLatest(true);};
            Closed+=delegate{stopped=true;diskTimer.Stop();toastTimer.Stop();};
        }
        // A borderless window would otherwise cover the taskbar when maximized.
        // Both WM_GETMINMAXINFO and Screen.WorkingArea use monitor pixels.
        [StructLayout(LayoutKind.Sequential)]
        struct Limits
        {
            public System.Drawing.Point Reserved,MaxSize,MaxPosition,MinTrack,MaxTrack;
        }
        IntPtr FitWorkArea(IntPtr hwnd,int message,IntPtr wParam,IntPtr lParam,ref bool handled)
        {
            if(message==0x0024&&lParam!=IntPtr.Zero){
                var monitor=System.Windows.Forms.Screen.FromHandle(hwnd);
                var area=monitor.WorkingArea;
                var limits=(Limits)Marshal.PtrToStructure(lParam,typeof(Limits));
                limits.MaxPosition=new System.Drawing.Point(area.Left-monitor.Bounds.Left,area.Top-monitor.Bounds.Top);
                limits.MaxSize=new System.Drawing.Point(area.Width,area.Height);
                Marshal.StructureToPtr(limits,lParam,false);handled=true;
            }
            return IntPtr.Zero;
        }
        void Fit()
        {
            if(container.ActualHeight<=0 || container.ActualWidth<=0)return;
            double f=Math.Min(container.ActualWidth/NormalWidth,container.ActualHeight/NormalHeight);
            f=Math.Max(0.45,Math.Min(1.8,f));
            scale.ScaleX=scale.ScaleY=f;
        }
        void Drag(object sender,MouseButtonEventArgs e)
        {
            if(e.ChangedButton!=MouseButton.Left || e.Handled)return;
            if(e.ClickCount==2){Maximize();return;}
            if(WindowState==WindowState.Maximized)
            {
                var pt=e.GetPosition(this);
                double fraction=pt.X/ActualWidth;
                var pos=PointToScreen(pt);
                WindowState=WindowState.Normal;
                var src=PresentationSource.FromVisual(this);
                if(src!=null)pos=src.CompositionTarget.TransformFromDevice.Transform(pos);
                Left=pos.X-ActualWidth*fraction; Top=pos.Y-pt.Y;
            }
            if(Mouse.LeftButton==MouseButtonState.Pressed){try{DragMove();}catch(InvalidOperationException){}}
        }
        internal void Maximize(){WindowState=WindowState==WindowState.Maximized?WindowState.Normal:WindowState.Maximized;}
        internal void Switch(int n)
        {
            page=n;Overview.Content.Visibility=n==0?Visibility.Visible:Visibility.Collapsed;
            Details.Content.Visibility=n==1?Visibility.Visible:Visibility.Collapsed;
            for(int i=0;i<tabs.Length;i++)
            {
                var brush=n==i?U.Teal:U.Muted;
                tabs[i].Content=U.Label(i==0?"grid":"details",i==0?"实时概览":"硬件详情",brush,14,17);
                lines[i].Background=n==i?U.Teal:Brushes.Transparent;
            }
            if(last!=null)Refresh(last);
        }
        Border TopBar()
        {
            var bar=U.Grid(0,0,0,-1,0,0);
            bar.Background=U.Top;bar.MouseLeftButtonDown+=Drag;
            U.Place(bar,U.Pad(U.Stack(true,U.Mark(32),U.Pad(U.T("硬件监控",18,U.White,true),11)),24,0,28));
            for(int i=0;i<2;i++)
            {
                int selected=i;
                var tab=U.Place(bar,U.Grid(),i+1);
                tabs[i]=U.Place(tab,U.Btn(null,i==0?L.T("实时概览")+"  Ctrl+1":L.T("硬件详情")+"  Ctrl+2",delegate{Switch(selected);},124,38));
                var underline=new Border{Height=3,Width=86,CornerRadius=new CornerRadius(1.5),VerticalAlignment=VerticalAlignment.Bottom};
                lines[i]=U.Place(tab,underline);
            }
            var actions=U.Stack(true,
                U.Btn(U.Label("export","导出记录",U.Text),"导出最近 15 分钟的数据  Ctrl+S",Export,110,34),
                U.Pad(U.Btn(U.Label("mini","悬浮窗",U.Teal),"返回悬浮窗  Esc",Close,107,34,U.Faint(U.Teal,20),U.Faint(U.Teal,38),9),10),
                U.Pad(U.RuleV(20),20,0,9));
            U.Place(bar,actions,4);
            maximize=U.Btn(U.Icon("max",U.Text,17,1.5),"最大化",Maximize,42,36);
            var controls=U.Stack(true,U.Btn(U.Icon("min",U.Text,19,1.6),"最小化",delegate{WindowState=WindowState.Minimized;},42,36),
                maximize,U.Btn(U.Icon("close",U.Text,18,1.7),"返回悬浮窗  Esc",Close,42,36,null,U.RedButton));
            U.Place(bar,U.Pad(controls,0,0,9),5);
            var bg=U.Box(bar,U.Top,0);bg.BorderBrush=U.Border;bg.BorderThickness=new Thickness(0,0,0,1);
            return bg;
        }
        Grid Toolbar()
        {
            var row=U.Pad(U.Grid(-1,0),24,0,24);
            power=U.T("读取电源状态",12.5,U.Muted);
            string product=MachineData.Oem+"  "+(MachineData.Matched?MachineData.Board:MachineData.Model);
            var device=U.Stack(true,U.Pad(U.Icon("laptop",U.Muted,18),0,0,8),
                ProductLabel(product),U.Pad(U.RuleV(13),15,0,15),U.Pad(U.Icon("battery",U.Muted,18),0,0,7),power);
            device.ToolTip=MachineData.Oem+" "+MachineData.Model;
            U.Place(row,device);
            lamp=U.Dot(U.Good);
            online=U.T("正在连接",12.5,U.Text);updated=U.T("--:--:--",13,U.Muted,false,true);
            period=U.Btn(null,"调整大窗刷新间隔",ShowPeriods,113,31,U.Top);
            pause=U.Btn(null,"冻结画面，报警继续运行  Ctrl+P",TogglePause,85,31,U.Top);
            U.Place(row,U.Stack(true,lamp,U.Pad(online,8),U.Pad(updated,9),U.Pad(U.RuleV(14),14,0,12),period,U.Pad(pause,6)),1);
            return row;
        }
        Grid Footer()
        {
            var row=U.Pad(U.Grid(0,0,-1,0),24,0,24);
            rx=U.T("—",12.5,U.Text,true,true);tx=U.T("—",12.5,U.Text,true,true);
            var net=U.Stack(true,U.Icon("rx",U.Teal,15,2.2),U.Pad(rx,5),U.Pad(U.Icon("tx",U.Lilac,15,2.2),19),U.Pad(tx,5),U.Pad(U.RuleV(13),18,0,8));
            net.ToolTip=L.T("当前有线与无线网络接口合计下载 / 上传速率");
            U.Place(row,net);
            diskText=U.T("读取系统盘",12.5,U.Muted);
            storage=U.Btn(U.Pad(U.Stack(true,U.Icon("storage",U.Muted,16),U.Pad(diskText,7,0,5),U.Icon("chev",U.Muted,13)),9,0,7),
                "查看所有本地磁盘",delegate{Switch(1);});
            U.Place(row,storage,1);
            alarm=U.Place(row,U.Pad(U.Center(U.T("",12.5,U.Red,true)),10,0,10),2);
            uptime=U.T("—",12.5,U.Muted);
            U.Place(row,U.Stack(true,U.Pad(U.Icon("clock",U.Muted,15),0,0,7),uptime),3);
            return row;
        }
        internal void SetVolumes(List<Volume> items)
        {
            var os=items.FirstOrDefault(v=>v.Letter==inventory.SystemVolume);
            diskText.Text=os!=null?L.T("系统盘剩余 ")+Fmt.Size(os.Free):L.T("查看磁盘");
            diskText.Foreground=os!=null && os.UsedPercent>90?U.Amber:U.Muted;
            Details.SetVolumes(items);
        }
        internal void Refresh(Sample s)
        {
            updated.Text=s.Time.ToString("HH:mm:ss");
            if(page==0)Overview.Update(s);else Details.Update(s);
            uptime.Text=L.T("已开机 ")+Fmt.Uptime(s);
            var row=History.LastOrDefault();
            if(row!=null){
                power.Text=L.T(row.OnAC?(row.Charging?"正在充电":"已接电源"):(row.Battery>=0?"使用电池":"电源状态未知"))+
                    (row.Battery>=0?"  "+row.Battery+"%":"");
            }
            Status(s);
        }
        void Message(string msg)
        {
            toast.Child=U.T(msg,13,U.White);
            toast.Visibility=Visibility.Visible;toastTimer.Stop();toastTimer.Start();
        }
    }
}
