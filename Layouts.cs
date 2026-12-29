using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace HardwarePanel
{
    internal static class Layouts
    {
        internal static readonly string[] Names={"我的面板","游戏","办公","极简","副屏"};
        internal static DisplayData Default(int index)
        {
            var data=new DisplayData{Index=index,Custom=index!=0,Charts=index==0||index==2||index==4};
            switch(index)
            {
                case 1:data.Panel=new[]{18,19,20,21,8,9,4,5,15,17};data.Bar=new[]{18,19};break;
                case 2:data.Panel=new[]{4,13,7,14};data.Bar=new[]{4,13};break;
                case 3:data.Panel=new[]{4,13,0,1};data.Bar=new[]{0,1};break;
                case 4:data.Panel=new[]{4,8,5,9,6,10,7,11,13,15,12,17};data.Bar=new[]{5,9};break;
            }
            return data;
        }
        internal static Grid Heading(string icon,string text,Action close)
        {
            var line=U.Grid(25,-1,30);
            U.Place(line,U.Icon(icon,U.Teal,18));
            U.Place(line,U.T(text,15,U.White,true),1);
            U.Place(line,U.Btn(U.Icon("close",U.Muted,16),L.T("关闭窗口"),close,30,30),2);
            return line;
        }
        internal static Border Page(Preferences options,Action<int> choose,Action<bool> economy,Action<bool> follow,Action dismiss)
        {
            string[] icons={"grid","play","laptop","mini","display"};
            string[] info={L.T("保留原来的布局与自选项目"),L.T("前台帧率、平均帧时、温度与负载"),L.T("网络曲线、CPU 与内存"),L.T("单行网速条，双击展开精简面板"),L.T("移到副屏，展示网络与硬件数据")};
            var host=U.Stack(false,Heading("layers",L.T("显示方案"),dismiss));
            host.Children.Add(U.Pad(U.T(L.T("每套方案单独记住自选数据。"),12,U.Muted),0,6,0,12));
            for(int i=0;i<Names.Length;i++)
            {
                int index=i;
                bool active=options.Profile==i;
                var line=U.Grid(34,-1,22);line.Width=300;
                U.Place(line,U.Icon(icons[i],active?U.Teal:U.Muted,18));
                U.Place(line,U.Stack(false,U.T(Names[i],13,active?U.Teal:U.White,true),
                    U.Pad(U.T(info[i],11.5,U.Muted),0,3)),1);
                if(active)U.Place(line,U.Icon("check",U.Teal,15),2);
                var button=U.Btn(line,Names[i],delegate{dismiss();choose(index);},324,53,active?U.Soft:U.Tile);
                button.ToolTip=null;host.Children.Add(U.Pad(button,0,0,0,5));
            }
            host.Children.Add(U.Pad(U.RuleH(),0,9,0,9));
            host.Children.Add(Switch(L.T("刷新率跟随小窗所在屏幕"),options.Follow,follow));
            var power=Switch(L.T("节能采样"),options.Efficient,economy);power.IsEnabled=!options.OnBattery;host.Children.Add(power);
            var note=U.T(options.OnBattery?L.T("当前使用电池，节能采样已自动开启。"):L.T("节能时优先使用齐全的原厂读数，减少重复采集。报警和手动绑定保持有效。"),11.5,U.Muted);
            note.TextWrapping=TextWrapping.Wrap;note.LineHeight=18;
            host.Children.Add(U.Pad(note,2,6,2,2));
            var page=U.Box(host,U.Top,14,14,12,U.Track);page.Width=354;return page;
        }
        static Button Switch(string title,bool enabled,Action<bool> apply)
        {
            var line=U.Grid(-1,62);line.Width=306;
            U.Place(line,U.T(title,12.5,U.Text));
            var value=U.Place(line,U.Right(U.T("",12,U.Teal,true)),1);
            Action draw=delegate{value.Text=enabled?L.T("已开启"):L.T("已关闭");value.Foreground=enabled?U.Teal:U.Muted;};
            draw();
            return U.Btn(line,title,delegate{enabled=!enabled;draw();apply(enabled);},324,32);
        }
    }
}
