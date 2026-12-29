using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace HardwarePanel
{
    internal static class Selection
    {
        internal static void Open(Button anchor,string[] choices,int current,Action<int> pick)
        {
            var panel=U.Stack(false);
            var popup=new Popup {PlacementTarget=anchor,Placement=PlacementMode.Bottom,VerticalOffset=5,
                StaysOpen=false,AllowsTransparency=true,Child=U.Box(panel,U.Top,10,4,4,U.Border)};
            for(int n=0;n<choices.Length;n++)
            {
                int i=n;
                var item=U.Grid(-1,20);
                item.Width=112;
                U.Place(item,U.Pad(U.T(choices[i],13,n==current?U.Teal:U.White),6));
                if(n==current)U.Place(item,U.Icon("check",U.Teal,15),1);
                var b=U.Btn(item,choices[i],delegate{popup.IsOpen=false;pick(i);anchor.Focus();},124,34);
                panel.Children.Add(b);
            }
            panel.PreviewKeyDown+=delegate(object sender,KeyEventArgs e){
                if(e.Key==Key.Escape){popup.IsOpen=false;anchor.Focus();e.Handled=true;}
                if(e.Key==Key.Up||e.Key==Key.Down)
                {
                    int n=panel.Children.IndexOf(Keyboard.FocusedElement as UIElement);
                    panel.Children[(n+choices.Length+(e.Key==Key.Up?-1:1))%choices.Length].Focus();
                    e.Handled=true;
                }
            };
            popup.Opened+=delegate{panel.Children[current].Focus();};
            popup.IsOpen=true;
        }
    }

    internal class DetailPage
    {
        internal readonly Grid Content;
        readonly Inventory machine;
        readonly Dictionary<string,TextBlock> fields=new Dictionary<string,TextBlock>();
        readonly StackPanel volumes;
        readonly TextBlock volumeCount;
        readonly string[] labels={"主机型号","操作系统","BIOS 版本","处理器","核心与线程","已安装内存","主板型号","显卡型号","显卡核心频率","显卡驱动","当前显示器"};
        internal DetailPage(Machine m,Inventory inventory)
        {
            machine=inventory;
            Content=U.Grid(-1.07,14,-1);
            var left=U.Grid();
            U.Rows(left,-1,14,122);
            U.Place(Content,left);
            var info=U.Grid();
            U.Rows(info,34,8,-1);
            U.Place(left,U.Card(info));
            U.Place(info,Heading("laptop","设备参数",U.Teal));
            var specs=U.Grid(130,-1);
            U.Place(info,specs,0,2);
            for(int i=0;i<labels.Length;i++)
            {
                U.Rows(specs,-1);
                U.Place(specs,U.T(labels[i],13.5,U.Muted),0,i);
                fields[labels[i]]=U.Place(specs,U.Right(U.T("—",13.5,U.White)),1,i);
            }
            var sensor=U.Grid(85,-1,28,85,-1);
            U.Rows(sensor,30,-1,-1);
            U.Place(left,U.Card(sensor,20,13),0,2);
            U.Place(sensor,Heading("freq","传感器来源",U.Lilac),0,0,5);
            for(int i=0;i<4;i++){
                int row=i%2+1,col=i<2?0:3;
                U.Place(sensor,U.T(SensorMap.Labels[i],13,U.Muted),col,row);
                fields["source"+i]=U.Place(sensor,U.Pad(U.Right(U.T("—",13.5,U.Teal)),0,0,0),col+1,row);
            }
            var right=U.Grid(); U.Rows(right,34,12,-1,31);
            U.Place(Content,U.Card(right),2);
            U.Place(right,Heading("storage","本地磁盘",U.Blue));
            volumeCount=U.Place(right,U.Right(U.T("正在读取",13,U.Muted)));
            volumes=U.Stack(false);volumes.VerticalAlignment=VerticalAlignment.Top;
            var scroll=new ScrollViewer {Content=volumes,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,PanningMode=PanningMode.VerticalOnly};
            U.Place(right,scroll,0,2);
            U.Place(right,U.Label("info","橙色表示该分区的可用空间不足 10%",U.Muted,12,15),0,3);
            Set("主机型号",m.Oem+"  "+m.Model);Set("操作系统",inventory.WindowsName);
            Set("BIOS 版本",inventory.Bios);Set("处理器",m.Processor);Set("主板型号",m.Mainboard);
        }
        static StackPanel Heading(string icon,string text,Brush accent)
        {
            return U.Stack(true,U.Pad(U.Icon(icon,accent,20),0,0,9),U.T(text,16,U.White,true));
        }
        void Set(string key,string value){fields[key].Text=string.IsNullOrWhiteSpace(value)?"—":value;fields[key].ToolTip=value;}
        internal void Update(Sample s)
        {
            Set("核心与线程",machine.CoreCount);
            Set("已安装内存",machine.Memory);
            Set("显卡型号",s.Card);Set("显卡核心频率",Fmt.N(s.GpuMHz,"0"," MHz"));
            Set("显卡驱动",s.Driver);Set("当前显示器",Fmt.Pixels(s)+"  ·  "+Fmt.Hz(s)+" Hz");
            for(int i=0;i<4;i++){
                var r=s.Sensors==null?null:s.Sensors.Selected[i];
                string id="source"+i;
                Set(id,r==null?"—":L.T(r.Source));
                fields[id].ToolTip=r==null?null:r.Detail;
                fields[id].Foreground=r==null?U.Muted:i<2?U.Teal:U.Lilac;
            }
        }
        internal void SetVolumes(List<Volume> list)
        {
            volumes.Children.Clear();
            volumeCount.Text=list.Count==0?L.T("暂无数据"):list.Count+L.T(" 个分区");
            foreach(var v in list)
            {
                var g=U.Grid();
                g.Height=58;U.Rows(g,30,12,16);
                bool low=v.UsedPercent>90;
                var accent=low?U.Amber:U.Blue;
                var drive=U.Stack(true,U.T(v.Letter,15,U.White,true,true));
                if(v.Letter==machine.SystemVolume)drive.Children.Add(U.Pad(U.Box(U.T("系统",11,U.Text),U.Soft,4,6,1),8));
                U.Place(g,drive);
                U.Place(g,U.Right(U.Stack(true,U.T("可用  ",12,U.Muted),U.T(Fmt.Size(v.Free),13.5,low?U.Amber:U.White,true,true),
                    U.T("   /   "+Fmt.Size(v.Total),13.5,U.Muted,false,true))));
                var bar=U.Place(g,new LevelBar(accent,6),0,1);bar.Show(v.UsedPercent);
                g.ToolTip=L.T("已使用  ")+Fmt.N(v.UsedPercent,"0.0","%")+"   ·   "+L.T("可用  ")+Fmt.N(v.Free,"0.00"," GB");
                volumes.Children.Add(U.Pad(g,0,0,6));
            }
        }
    }

}
