using System;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

namespace HardwarePanel
{
    internal sealed class Preferences
    {
        internal bool Pinned=true,Compact,Bits;
        internal readonly string[] SensorKeys=new string[4];
        internal double Left=double.NaN,Top=double.NaN;
        internal int Opacity=100;
        internal readonly AlarmSettings Alarms=new AlarmSettings();
        internal int Profile;
        internal volatile bool Eco=true,Details,Quiet,OnBattery;
        internal bool Efficient {get{return Eco||OnBattery;}}
        internal string Language="auto";
        internal int Style=1;
        internal bool Motion=true;
        internal bool Follow=true;
        internal int ReturnScreen=Displays.Primary;
        internal readonly DisplayData[] Plans={Layouts.Default(0),Layouts.Default(1),Layouts.Default(2),Layouts.Default(3),Layouts.Default(4)};
        internal DisplayData Data{get{return Plans[Profile];}}
        internal int Target=Displays.Auto;
        internal double DockX=-19,DockY=-19;
        readonly string file;
        internal Preferences(string path){file=path;}
        internal static string Location
        {
            get
            {
                string root=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                return string.IsNullOrEmpty(root)?null:Path.Combine(root,"DesktopMeter","layout-1.6.ini");
            }
        }
        static double Coordinate(string text)
        {
            double n;
            return double.TryParse(text,NumberStyles.Float,CultureInfo.InvariantCulture,out n)&&Math.Abs(n)<100000?n:double.NaN;
        }
        internal void Read()
        {
            try
            {
                if(string.IsNullOrEmpty(file))return;
                var input=file;
                if(!File.Exists(input)&&file==Location){
                    var directory=Path.GetDirectoryName(file);
                    input=Path.Combine(directory,"layout-1.5.ini");
                    if(!File.Exists(input))input=Path.Combine(directory,"layout-1.4.ini");
                    if(!File.Exists(input))input=Path.Combine(directory,"layout.ini");
                }
                if(!File.Exists(input)||new FileInfo(input).Length>4096)return;
                foreach(string line in File.ReadAllLines(input))
                {
                    string[] parts=line.Split('=');
                    if(parts.Length!=2)continue;
                    string value=parts[1];
                    if(parts[0].Length==7 && parts[0].StartsWith("sensor") && parts[0][6]>='0' && parts[0][6]<='3' &&
                        System.Text.RegularExpressions.Regex.IsMatch(value,"^[0-9A-F]{32}$"))
                        SensorKeys[parts[0][6]-'0']=value;
                    switch(parts[0])
                    {
                        case "x": Left=Coordinate(value);break;
                        case "y": Top=Coordinate(value);break;
                        case "top": Pinned=value!="0";break;
                        case "strip": Compact=value=="1";break;
                        case "bits": Bits=value=="1";break;
                        case "opacity":
                            int level;if(int.TryParse(value,out level)&&level>=0&&level<=100)Opacity=level;
                            break;
                        case "alarms": Alarms.Decode(value);break;
                        case "fields": Plans[0].Decode(value);break;
                        case "game": Plans[1].Decode(value);break;
                        case "office": Plans[2].Decode(value);break;
                        case "simple": Plans[3].Decode(value);break;
                        case "second": Plans[4].Decode(value);break;
                        case "profile":
                            int index;if(int.TryParse(value,out index)&&index>=0&&index<Plans.Length)Profile=index;
                            break;
                        case "return":
                            int home;if(int.TryParse(value,out home)&&home>=-2&&home<=9999&&home!=0)ReturnScreen=home;
                            break;
                        case "follow": Follow=value!="0";break;
                        case "eco": Eco=value!="0";break;
                        case "style":
                            int style;if(int.TryParse(value,out style)&&style>=0&&style<=2)Style=style;
                            break;
                        case "motion": Motion=value!="0";break;
                        case "language": if(Array.IndexOf(L.Codes,value)>=0)Language=value;break;
                        case "screen":
                            int screen;
                            if(int.TryParse(value,out screen) && screen>=-2 && screen<=9999)Target=screen;
                            break;
                        case "dockX": DockX=Coordinate(value);if(double.IsNaN(DockX))DockX=-19;break;
                        case "dockY": DockY=Coordinate(value);if(double.IsNaN(DockY))DockY=-19;break;
                    }
                }
            }catch(IOException){}catch(UnauthorizedAccessException){}
        }
        internal void Save()
        {
            if(string.IsNullOrEmpty(file))return;
            try
            {
                string dir=Path.GetDirectoryName(file);
                if(!string.IsNullOrEmpty(dir))Directory.CreateDirectory(dir);
                File.WriteAllLines(file,new[]{
                    "x="+Left.ToString("0.##",CultureInfo.InvariantCulture),
                    "y="+Top.ToString("0.##",CultureInfo.InvariantCulture),
                    "top="+(Pinned?"1":"0"),"strip="+(Compact?"1":"0"),"bits="+(Bits?"1":"0"),
                    "screen="+Target.ToString(CultureInfo.InvariantCulture),
                    "sensor0="+SensorKeys[0],"sensor1="+SensorKeys[1],"sensor2="+SensorKeys[2],"sensor3="+SensorKeys[3],
                    "alarms="+Alarms.Encode(),
                    "fields="+Plans[0].Encode(),"game="+Plans[1].Encode(),"office="+Plans[2].Encode(),
                    "simple="+Plans[3].Encode(),"second="+Plans[4].Encode(),"profile="+Profile,"return="+ReturnScreen,
                    "follow="+(Follow?1:0),"eco="+(Eco?1:0),
                    "language="+Language,"style="+Style,"motion="+(Motion?1:0),
                    "dockX="+DockX.ToString("0.##",CultureInfo.InvariantCulture),
                    "dockY="+DockY.ToString("0.##",CultureInfo.InvariantCulture),
                    "opacity="+Opacity.ToString(CultureInfo.InvariantCulture)});
            }catch(IOException){}catch(UnauthorizedAccessException){}
        }
    }

    internal sealed partial class OptionMenu
    {
        readonly Popup flyout=new Popup {AllowsTransparency=true,StaysOpen=false};
        readonly PanelWindow owner;
        SensorPanel sensors;
        StackPanel content;
        HistoryPage history;
        WarningPanel alarmPage;
        internal void RefreshAlarmHistory(){if(flyout.IsOpen&&alarmPage!=null)alarmPage.ShowRecent(owner.RecentAlarms);}
        internal OptionMenu(PanelWindow host){owner=host;flyout.Closed+=delegate{sensors=null;history=null;alarmPage=null;owner.Options.Details=false;status=reason=null;Array.Clear(choices,0,choices.Length);};}
        internal void Dismiss(){flyout.IsOpen=false;}
        internal void RefreshSensors()
        {
            if(flyout.IsOpen && sensors!=null)sensors.Refresh(owner.View.LastSample);
            if(flyout.IsOpen && history!=null)history.Update();
        }
        internal void OpenSensors(){owner.Options.Details=true;SensorsPage(-1);}
        internal void OpenProfiles(){
            OpenPage(Layouts.Page(owner.Options,owner.SelectPlan,owner.SetEco,owner.SetFollow,Dismiss));
        }
        internal void OpenHistory(){
            history=new HistoryPage(owner.Trends,Dismiss);
            OpenPage(history.Build());
        }
        internal void OpenAlarms()
        {
            alarmPage=new WarningPanel(owner.Options.Alarms,owner.UpdateAlarms,Dismiss,owner.TryAlarm);
            var page=alarmPage.Build(owner.RecentAlarms,owner.View.LastSample);
            OpenPage(page);
        }
        internal void OpenFields()
        {
            OpenPage(new FieldMenu(owner.Options.Data,owner.ApplyFields,Dismiss).Build());
        }
        void OpenPage(Border page)
        {
            sensors=null;
            page.PreviewKeyDown+=delegate(object sender,KeyEventArgs e){if(e.Key==Key.Escape){e.Handled=true;Dismiss();}};
            page.Measure(new Size(page.Width,double.PositiveInfinity));
            double height=Math.Max(160,owner.WorkingArea().Height-30);
            if(page.DesiredSize.Height>height)flyout.Child=new ScrollViewer{Content=page,Height=height,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
            else flyout.Child=page;
            flyout.PlacementTarget=owner;flyout.Placement=PlacementMode.Bottom;
            flyout.HorizontalOffset=0;flyout.VerticalOffset=4;
            flyout.IsOpen=true;page.Focusable=true;page.Focus();
        }
        void SensorsPage(int slot)
        {
            var previous=owner.View.LastSample;
            sensors=new SensorPanel(owner.Options,SensorsPage,owner.SetSensor,Dismiss);
            var panel=sensors.Build(previous,owner.View.Machine.Mainboard,slot);
            panel.PreviewKeyDown+=delegate(object sender,KeyEventArgs e){
                if(e.Key==Key.Escape){e.Handled=true;if(slot>=0)OpenSensors();else Dismiss();}
            };
            panel.Measure(new Size(panel.Width,double.PositiveInfinity));
            double limit=Math.Max(180,owner.WorkingArea().Height-32);
            if(panel.DesiredSize.Height>limit)
                flyout.Child=new ScrollViewer{Content=panel,Height=limit,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
            else flyout.Child=panel;
            flyout.PlacementTarget=owner;
            flyout.Placement=PlacementMode.Bottom;
            flyout.HorizontalOffset=0;flyout.VerticalOffset=4;
            flyout.IsOpen=true;
            panel.Focusable=true;panel.Focus();
        }
        void Item(string icon,string name,string shortcut,Action action,bool selected=false)
        {
            var row=U.Grid(26,-1,0);row.Width=L.English?224:194;
            U.Place(row,U.Icon(icon,selected?U.Teal:U.Muted,16));
            U.Place(row,U.Pad(U.T(name,12.5,selected?U.Teal:U.White),6),1);
            U.Place(row,U.Pad(U.T(shortcut,11.5,U.Muted,false,true),0,0,4),2);
            var item=U.Btn(row,name,delegate{Dismiss();action();},L.English?242:212,33);
            item.ToolTip=null;content.Children.Add(item);
        }
        void Line(){content.Children.Add(U.Pad(U.RuleH(),8,5,8,5));}
        void Group(string title,string[] names,int choice,Action<int> pick)
        {
            content.Children.Add(U.Pad(U.T(title,11.5,U.Muted),11,4,0,7));
            var strip=U.Stack(true);
            for(int i=0;i<names.Length;i++)
            {
                int index=i;
                var b=U.Btn(U.T(names[i],12.5,i==choice?U.Teal:U.Text,true,true),names[i],
                    delegate{Dismiss();pick(index);},198.0/names.Length,27,i==choice?U.Soft:Brushes.Transparent);
                b.ToolTip=null;strip.Children.Add(b);
            }
            content.Children.Add(U.Pad(U.Box(strip,U.Canvas,8,3,3),4,0,4,5));
        }
        internal Border Build(DisplaySlot[] screens)
        {
            var options=owner.Options;
            content=U.Stack(false);
            Item("max",L.T("最大化概览"),"Ctrl+Enter",owner.ShowDashboard);
            Item(options.Compact?"full":"fold",options.Compact?L.T("展开完整面板"):L.T("切换到迷你条"),"Ctrl+M",owner.ToggleMode);
            Item("pin",options.Pinned?L.T("已置顶 · 点击取消"):L.T("窗口置顶"),"Ctrl+T",owner.TogglePin,options.Pinned);
            Item("layers",L.T("显示方案 · ")+L.T(Layouts.Names[options.Profile]),"Ctrl+P",OpenProfiles);
            Item("grid",L.T("自定义显示"),"Ctrl+D",OpenFields);
            Item("layers",L.English?"Language & style":L.T("外观与语言")+" / EN","Ctrl+E",OpenAppearance);
            Item("chart",L.T("历史曲线"),"Ctrl+L",OpenHistory);
            Item("chip",L.T("主板与传感器"),"Ctrl+S",owner.OpenSensors);
            Item("meter",L.T("报警设置"),"Ctrl+A",owner.OpenAlarms);
            Line();
            int target=options.Target;
            var current=Displays.Requested(screens,target);
            string status=target==Displays.Auto?L.T("显示位置"):current==null?L.T("显示位置  ·  等待副屏连接"):L.T("显示位置  ·  屏幕 ")+current.Number;
            if(target==Displays.Auto)
                target=Displays.At(screens,new Rect(owner.Left,owner.Top,owner.Width,owner.Height)).Primary?Displays.Primary:Displays.Secondary;
            content.Children.Add(U.Pad(U.T(status,11.5,current==null && options.Target!=Displays.Auto?U.Amber:U.Muted),11,3,0,4));
            Item("display",L.T("主屏"),"Ctrl+1",delegate{owner.MoveTo(Displays.Primary);},target==Displays.Primary);
            Item("display",L.T("优先副屏"),"Ctrl+2",delegate{owner.MoveTo(Displays.Secondary);},target==Displays.Secondary);
            if(screens.Length>2 || options.Target>0)
            foreach(var s in screens)
            {
                if(s.Primary && options.Target!=s.Number)continue;
                var n=s.Number;
                Item("display",L.T("屏幕 ")+n,s.SizeText,delegate{owner.MoveTo(n);},target==n);
            }
            Line();
            Group(L.T("网速单位"),new[]{"KB/s · MB/s","Kbps · Mbps"},options.Bits?1:0,x=>owner.SetBits(x==1));
            content.Children.Add(WarningPanel.Transparency(options,owner.SetOpacity));
            Line();
            Item("hide",L.T("隐藏到系统托盘"),"Ctrl+H",owner.HideToTray);
            Item("close",L.T("退出桌面监控"),"Alt+F4",owner.Close);
            content.PreviewKeyDown+=delegate(object sender,KeyEventArgs e)
            {
                if(e.Key==Key.Escape){Dismiss();e.Handled=true;}
            };
            return U.Box(content,U.Top,12,5,5,U.Track);
        }
        internal void Open(bool byCursor)
        {
            if(flyout.IsOpen){Dismiss();return;}
            var panel=Build(owner.Screens());
            if(panel.Child.DesiredSize.Height==0)panel.Measure(new Size(L.English?270:240,double.PositiveInfinity));
            var height=Math.Max(180,owner.WorkingArea().Height-28);
            if(panel.DesiredSize.Height>height)
                flyout.Child=new ScrollViewer {Content=panel,Height=height,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
            else flyout.Child=panel;
            flyout.PlacementTarget=byCursor?(UIElement)owner:owner.View.More;
            flyout.Placement=byCursor?PlacementMode.MousePoint:PlacementMode.Bottom;
            flyout.VerticalOffset=byCursor?2:4;
            flyout.HorizontalOffset=byCursor?0:-182;
            flyout.IsOpen=true;
            content.Children[0].Focus();
        }
    }
}
