using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace HardwarePanel
{
    internal sealed class DisplayData
    {
        internal int Index;
        internal bool Custom,Charts=true;
        internal int[] Panel={4,8,5,9,6,10,13,15,17,12};
        internal int[] Bar={0,1};
        internal bool HardwareBar {get{return Bar.Any(i=>i>=4&&i<18);}}
        internal bool NeedsFrames(bool mini){return (mini?Bar:Panel).Any(i=>i>=18)&&(mini||Custom);}
        internal bool ThermalBar {get{return Bar.Any(i=>i>4 && i<17 && i!=13 && i!=14);}}
        internal string Encode()
        {
            return (Custom?"1":"0")+";"+(Charts?"1":"0")+";"+string.Join(",",Panel)+";"+string.Join(",",Bar);
        }
        static int[] List(string input)
        {
            var ids=new List<int>();
            foreach(var part in input.Split(','))
            {
                int id;
                if(int.TryParse(part,out id)&&id>=0&&id<Fields.Names.Length&&!ids.Contains(id))ids.Add(id);
            }
            return ids.ToArray();
        }
        internal void Decode(string input)
        {
            string[] s=input.Split(';');
            if(s.Length!=4)return;
            var values=List(s[2]);var mini=List(s[3]);
            if(values.Length>0){Panel=values;Custom=s[0]=="1";Charts=s[1]!="0";}
            if(mini.Length==2)Bar=mini;
        }
    }
    internal static class Fields
    {
        internal static readonly string[] Names={"下载速度","上传速度","累计下载","累计上传","CPU 占用","CPU 温度","CPU 风扇","CPU 频率",
            "GPU 占用","GPU 温度","GPU 风扇","GPU 频率","GPU 功耗","内存占用","已用内存","显存占用","已用显存","屏幕刷新率","前台帧率","平均帧时","前台程序","绘图状态"};
        internal static readonly string[] Icons={"rx","tx","rx","tx","chip","chip","fan","freq","gpu","gpu","fan","freq","power","ram","ram","layers","layers","display","meter","clock","details","play"};
        static readonly string[] Short={"","","总下载","总上传","CPU","CPU","CPU","CPU","GPU","GPU","GPU","GPU","GPU","内存","内存","显存","显存","屏幕","","帧时","",""};
        internal static string Read(int id,Widget view,bool compact=false)
        {
            var sample=view.LastSample;
            var frame=view.History.Current;
            string value="—";
            if(id<4 && frame!=null)
            {
                if(id<2)value=RateLabel.Rate(id==0?frame.Down:frame.Up,view.Bits).ToString();
                else value=RateLabel.Bytes(id==2?frame.Downloaded:frame.Uploaded);
            }
            var live=view.Frames;
            if(id==18)value=RateLabel.Numeric(live.Fps," FPS","0.0");
            if(id==19)value=RateLabel.Numeric(live.Ms," ms","0.00");
            if(id==20)value=live.Name.Length>0?live.Name:"—";
            if(id==21)value=L.T(live.Status);
            if(sample!=null)switch(id){
                case 4:value=RateLabel.Numeric(sample.CpuLoad,"%");break;
                case 5:value=RateLabel.Numeric(sample.CpuTemp,"°C");break;
                case 6:value=RateLabel.Numeric(sample.CpuRpm," RPM");break;
                case 7:value=RateLabel.Numeric(sample.CpuGHz," GHz","0.00");break;
                case 8:value=RateLabel.Numeric(sample.GpuLoad,"%");break;
                case 9:value=RateLabel.Numeric(sample.GpuTemp,"°C");break;
                case 10:value=RateLabel.Numeric(sample.GpuRpm," RPM");break;
                case 11:value=RateLabel.Numeric(sample.GpuMHz," MHz");break;
                case 12:value=RateLabel.Numeric(sample.Watts," W","0.0");break;
                case 13:value=RateLabel.Numeric(sample.RamPct,"%");break;
                case 14:value=RateLabel.Numeric(sample.RamUsed," GB","0.0");break;
                case 15:value=RateLabel.Numeric(sample.VramPct,"%");break;
                case 16:value=RateLabel.Numeric(sample.VramUsed," GB","0.0");break;
                case 17:value=sample.Hz>0?sample.Hz+" Hz":"—";break;
            }
            return compact && Short[id]!=""?L.T(Short[id])+" "+value:value;
        }
        internal static Brush Color(int i){return (i>=8&&i<=12)||i==1||i==3||i==15||i==16?U.Lilac:U.Teal;}
        internal static bool Warn(int i,Warnings w)
        {
            return w!=null&&((i==4&&w.Active(0))||((i==13||i==14)&&w.Active(1))||(i==5&&w.Active(2))||(i==9&&w.Active(3)));
        }
        internal static Viewbox Fit(UIElement el)
        {
            return new Viewbox{Child=el,StretchDirection=StretchDirection.DownOnly,Stretch=Stretch.Uniform};
        }
    }

    internal sealed class FieldMenu
    {
        readonly DisplayData prefs;
        readonly Action commit,dismiss;
        readonly List<int> panel,bar;
        bool mini,charts,standard;
        readonly Button[] items=new Button[Fields.Names.Length];
        Button first,second,curves,apply;
        TextBlock help;
        internal FieldMenu(DisplayData layout,Action done,Action close)
        {
            prefs=layout;commit=done;dismiss=close;
            panel=layout.Panel.ToList();bar=layout.Bar.ToList();charts=layout.Charts;standard=!layout.Custom;
        }
        void Select(int i)
        {
            var list=mini?bar:panel;
            if(!list.Remove(i))
            {
                if(mini&&bar.Count==2)bar.RemoveAt(0);
                list.Add(i);
            }
            if(!mini)standard=false;
            Draw();
        }
        void Default()
        {
            var def=Layouts.Default(prefs.Index);
            if(mini){bar.Clear();bar.AddRange(def.Bar);}
            else{standard=!def.Custom;charts=def.Charts;panel.Clear();panel.AddRange(def.Panel);}
            Draw();
        }
        void Save()
        {
            if(panel.Count==0||bar.Count!=2)return;
            prefs.Panel=panel.ToArray();prefs.Bar=bar.ToArray();
            prefs.Custom=!standard;prefs.Charts=charts;dismiss();commit();
        }
        void Draw()
        {
            first.Background=!mini?U.Soft:Brushes.Transparent;
            second.Background=mini?U.Soft:Brushes.Transparent;
            first.Content=U.T(L.T("主面板"),13,!mini?U.Teal:U.Muted,true);
            second.Content=U.T(L.T("迷你条"),13,mini?U.Teal:U.Muted,true);
            var list=mini?bar:panel;
            for(int i=0;i<items.Length;i++)
            {
                int pos=list.IndexOf(i);
                var row=U.Grid(22,-1,23);row.Width=137;
                U.Place(row,U.Icon(Fields.Icons[i],pos<0?U.Muted:Fields.Color(i),15));
                U.Place(row,U.T(Fields.Names[i],12.5,pos<0?U.Muted:U.White),1);
                U.Place(row,U.Right(U.T(pos<0?"+":(pos+1).ToString(),12,pos<0?U.Muted:U.Teal,true,true)),2);
                items[i].Content=row;
                items[i].Background=pos<0?U.Canvas:U.Soft;
            }
            curves.Visibility=mini?Visibility.Collapsed:Visibility.Visible;
            curves.Content=U.Label(charts?"check":"grid",charts?L.T("保留网速曲线"):L.T("显示网速曲线"),charts?U.Teal:U.Muted,12,15);
            bool valid=panel.Count>0&&bar.Count==2;
            apply.IsEnabled=valid;apply.Opacity=valid?1:.4;
            help.Text=panel.Count==0?L.T("主面板至少需要一项数据。"):bar.Count!=2?L.T("请为迷你条选择两项数据。"):
                mini?L.T("选两项，按顺序从左到右显示。再选一项会替换最早选中的一项。"):
                standard?L.T("当前使用经典布局。点击项目切换到自选布局，数字表示显示顺序。"):
                L.T("已选 ")+panel.Count+L.T(" 项，按数字排序。取消后再选可移到末尾。隐藏数据不影响报警。");
        }
        internal Border Build()
        {
            var host=U.Stack(false);
            var title=U.Grid(24,-1,30);
            U.Place(title,U.Icon("grid",U.Teal,18));
            U.Place(title,U.Pad(U.T(L.T("自定义显示"),15,U.White,true),5),1);
            U.Place(title,U.Btn(U.Icon("close",U.Muted,16),L.T("关闭窗口"),dismiss,30,30),2);
            host.Children.Add(title);
            first=U.Btn(null,L.T("主面板"),()=>{mini=false;Draw();},158,28);
            second=U.Btn(null,L.T("迷你条"),()=>{mini=true;Draw();},158,28);
            host.Children.Add(U.Pad(U.Box(U.Stack(true,first,second),U.Canvas,9,3,3),0,8,0,8));
            help=U.T("",11.6,U.Muted);help.TextWrapping=TextWrapping.Wrap;help.LineHeight=18;help.Height=L.English?54:38;
            host.Children.Add(U.Pad(help,3,0,3,6));
            for(int i=0;i<items.Length;i++)
            {
                int n=i;
                items[i]=U.Btn(null,Fields.Names[i],()=>Select(n),157,31);items[i].ToolTip=null;
                if(i%2==1)host.Children.Add(U.Pad(U.Stack(true,items[i-1],U.Pad(items[i],7)),0,0,0,5));
            }
            curves=U.Btn(null,L.T("切换网速曲线"),()=>{standard=false;charts=!charts;Draw();},double.NaN,28);
            host.Children.Add(curves);host.Children.Add(U.Pad(U.RuleH(),0,6,0,10));
            apply=U.Btn(U.T(L.T("应用"),13,U.Ink,true),L.T("应用"),Save,157,33,U.Teal,U.Good);
            host.Children.Add(U.Stack(true,U.Btn(U.T(L.T("恢复默认"),12.5,U.Text),L.T("恢复当前页默认值"),Default,157,33,U.Soft),U.Pad(apply,7)));
            Draw();
            var box=U.Box(host,U.Top,14,13,12,U.Track);box.Width=350;
            return box;
        }
    }
}
