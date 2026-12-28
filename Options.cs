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
        internal int Target=Displays.Auto;
        internal double DockX=-19,DockY=-19;
        readonly string file;
        internal Preferences(string path){file=path;}
        internal static string Location
        {
            get
            {
                string root=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                return string.IsNullOrEmpty(root)?null:Path.Combine(root,"DesktopMeter","layout.ini");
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
                if(string.IsNullOrEmpty(file)||!File.Exists(file)||new FileInfo(file).Length>2048)return;
                foreach(string line in File.ReadAllLines(file))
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
                        case "opacity": Opacity=value=="70"?70:value=="85"?85:100;break;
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
                    "dockX="+DockX.ToString("0.##",CultureInfo.InvariantCulture),
                    "dockY="+DockY.ToString("0.##",CultureInfo.InvariantCulture),
                    "opacity="+Opacity.ToString(CultureInfo.InvariantCulture)});
            }catch(IOException){}catch(UnauthorizedAccessException){}
        }
    }

    internal sealed class OptionMenu
    {
        readonly Popup flyout=new Popup {AllowsTransparency=true,StaysOpen=false};
        readonly PanelWindow owner;
        SensorPanel sensors;
        StackPanel content;
        internal OptionMenu(PanelWindow host){owner=host;flyout.Closed+=delegate{sensors=null;};}
        internal void Dismiss(){flyout.IsOpen=false;}
        internal void RefreshSensors()
        {
            if(flyout.IsOpen && sensors!=null)sensors.Refresh(owner.View.LastSample);
        }
        internal void OpenSensors(){SensorsPage(-1);}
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
            var row=U.Grid(26,-1,0);row.Width=194;
            U.Place(row,U.Icon(icon,selected?U.Teal:U.Muted,16));
            U.Place(row,U.Pad(U.T(name,12.5,selected?U.Teal:U.White),6),1);
            U.Place(row,U.Pad(U.T(shortcut,11.5,U.Muted,false,true),0,0,4),2);
            var item=U.Btn(row,name,delegate{Dismiss();action();},212,33);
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
            Item(options.Compact?"full":"fold",options.Compact?"展开完整面板":"切换到网速条","Ctrl+M",owner.ToggleMode);
            Item("pin",options.Pinned?"已置顶 · 点击取消":"窗口置顶","Ctrl+T",owner.TogglePin,options.Pinned);
            Item("chip","主板与传感器","Ctrl+S",owner.OpenSensors);
            Line();
            int target=options.Target;
            var current=Displays.Requested(screens,target);
            string status=target==Displays.Auto?"显示位置":current==null?"显示位置  ·  等待副屏连接":"显示位置  ·  屏幕 "+current.Number;
            if(target==Displays.Auto)
                target=Displays.At(screens,new Rect(owner.Left,owner.Top,owner.Width,owner.Height)).Primary?Displays.Primary:Displays.Secondary;
            content.Children.Add(U.Pad(U.T(status,11.5,current==null && options.Target!=Displays.Auto?U.Amber:U.Muted),11,3,0,4));
            Item("display","主屏","Ctrl+1",delegate{owner.MoveTo(Displays.Primary);},target==Displays.Primary);
            Item("display","优先副屏","Ctrl+2",delegate{owner.MoveTo(Displays.Secondary);},target==Displays.Secondary);
            if(screens.Length>2 || options.Target>0)
            foreach(var s in screens)
            {
                if(s.Primary && options.Target!=s.Number)continue;
                var n=s.Number;
                Item("display","屏幕 "+n,s.SizeText,delegate{owner.MoveTo(n);},target==n);
            }
            Line();
            Group("网速单位",new[]{"KB/s · MB/s","Kbps · Mbps"},options.Bits?1:0,x=>owner.SetBits(x==1));
            Group("背景不透明度",new[]{"70%","85%","100%"},(options.Opacity-70)/15,x=>owner.SetOpacity(70+15*x));
            Line();
            Item("hide","隐藏到系统托盘","Ctrl+H",owner.HideToTray);
            Item("close","退出桌面监控","Alt+F4",owner.Close);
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
            if(panel.Child.DesiredSize.Height==0)panel.Measure(new Size(240,double.PositiveInfinity));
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
