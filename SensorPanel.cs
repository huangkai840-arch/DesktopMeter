using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace HardwarePanel
{
    internal sealed class SensorPanel
    {
        readonly Preferences preferences;
        readonly Action<int> page;
        readonly Action<int,string> choose;
        readonly Action dismiss;
        readonly TextBlock[] names=new TextBlock[4], values=new TextBlock[4];
        TextBlock summary,hint,devices;
        internal SensorPanel(Preferences prefs,Action<int> go,Action<int,string> set,Action close)
        {
            preferences=prefs;page=go;choose=set;dismiss=close;
        }
        internal Border Build(Sample sample,string board,int slot=-1)
        {
            var stack=U.Stack(false);
            var header=U.Grid(32,-1,32);
            if(slot<0)U.Place(header,U.Center(U.Icon("chip",U.Teal,20)));
            else U.Place(header,U.Btn(U.Icon("back",U.Teal),L.T("返回"),()=>page(-1),30,30));
            U.Place(header,U.Pad(U.T(slot<0?L.T("主板与传感器"):L.T("选择 ")+L.T(SensorMap.Labels[slot]),15,U.White,true),4),1);
            U.Place(header,U.Btn(U.Icon("close",U.Muted,16),L.T("关闭窗口"),dismiss,30,30),2);
            stack.Children.Add(U.Pad(header,3,0,1,7));
            if(slot<0)
            {
                var info=U.Stack(false);
                var model=U.T(board,13,U.White,true);
                model.ToolTip=board;
                info.Children.Add(model);
                devices=U.T("",11.5,U.Text);
                info.Children.Add(U.Pad(devices,0,4));
                summary=U.T("",11.5,U.Teal);
                info.Children.Add(U.Pad(summary,0,5));
                stack.Children.Add(U.Pad(U.Box(info,U.Soft,9,12,10),4,0,4,8));
                for(int i=0;i<4;i++)
                {
                    if(i==2)stack.Children.Add(U.Pad(U.RuleH(),11,4,11,4));
                    int index=i;
                    var color=i<2?U.Teal:U.Lilac;
                    var row=U.Grid(27,-1,0,21);row.Width=307;
                    U.Place(row,U.Icon(SensorMap.Fan(i)?"fan":i==0?"chip":"gpu",color,17));
                    var main=U.Stack(false);
                    main.Children.Add(U.T(SensorMap.Labels[i],13,U.White,true));
                    names[i]=U.T("",11.2,U.Muted);main.Children.Add(U.Pad(names[i],0,3));
                    U.Place(row,main,1);
                    values[i]=U.T("",14,color,true,true);
                    U.Place(row,U.Pad(values[i],6),2);
                    var caret=U.Icon("down",U.Muted,14);
                    caret.LayoutTransform=new RotateTransform(-90);
                    U.Place(row,U.Right(caret),3);
                    var b=U.Btn(row,L.T("选择 ")+L.T(SensorMap.Labels[i]),()=>page(index),332,52);
                    b.ToolTip=null;stack.Children.Add(b);
                }
                stack.Children.Add(U.Pad(U.RuleH(),10,6,10,9));
                hint=U.T("",11.5,U.Muted);
                hint.TextWrapping=TextWrapping.Wrap;hint.LineHeight=18;
                stack.Children.Add(U.Pad(hint,11,0,10,5));
                Refresh(sample);
            }
            else
            {
                var map=sample==null?null:sample.Sensors;
                var mode=preferences.SensorKeys[slot];
                Action<string> apply=key=>{choose(slot,key);page(-1);};
                stack.Children.Add(Choice(L.T("自动识别"),L.T("按传感器名称与来源匹配"),"",string.IsNullOrEmpty(mode),()=>apply(null)));
                stack.Children.Add(U.Pad(U.RuleH(),10,6,10,6));
                var kind=SensorMap.Fan(slot)?Metric.Fan:Metric.Temperature;
                int count=0;
                if(map!=null)
                foreach(var reading in map.Items.Where(r=>r.Kind==kind).OrderByDescending(r=>r.Key==mode).ThenBy(r=>r.Source).ThenBy(r=>r.Label))
                {
                    var item=reading;
                    stack.Children.Add(Choice(L.T(item.Label),L.T(item.Source)+"  ·  "+item.Device,item.Number,item.Key==mode,()=>apply(item.Key)));
                    count++;
                }
                var desc=U.T(count==0?L.T("暂无可选读数。连接本机传感器后，返回并重新打开此列表。"):
                    L.T("仅指定这一项的来源。请选择对应部件，所选来源离线时显示“—”。"),11.5,U.Muted);
                desc.TextWrapping=TextWrapping.Wrap;
                stack.Children.Add(U.Pad(desc,12,7,12,8));
            }
            var surface=U.Box(stack,U.Top,14,9,9,U.Track);
            surface.Width=352;
            return surface;
        }
        Button Choice(string name,string source,string number,bool selected,Action chooseItem)
        {
            var row=U.Grid(23,-1,0);row.Width=310;
            if(selected)U.Place(row,U.Icon("check",U.Teal,17));
            var text=U.Stack(false,U.T(name,12.8,selected?U.Teal:U.White,true),U.Pad(U.T(source,11,U.Muted),0,3));
            U.Place(row,text,1);
            U.Place(row,U.Pad(U.T(number,13,U.Text,true,true),5),2);
            return U.Btn(row,name+"\n"+source,chooseItem,332,50,selected?U.Soft:Brushes.Transparent);
        }
        internal void Refresh(Sample sample)
        {
            if(summary==null)return;
            var map=sample==null?null:sample.Sensors;
            int count=0;
            string[] parts=map==null?new string[0]:map.Devices.Where(n=>!n.StartsWith("Motherboard")).Select(n=>n.Split('|').Last().Trim()).ToArray();
            devices.Text=string.Join("\n",parts);
            devices.ToolTip=devices.Text;
            devices.Visibility=parts.Length==0?Visibility.Collapsed:Visibility.Visible;
            for(int i=0;i<4;i++)
            {
                var r=map==null?null:map.Selected[i];
                if(r!=null)count++;
                names[i].Text=map==null?L.T("正在检测"):(string.IsNullOrEmpty(map.Override[i])?"":L.T("已指定  ·  "))+map.Describe(i);
                names[i].ToolTip=r==null?names[i].Text:r.Detail+"\n"+r.Device;
                values[i].Text=r==null?"—":r.Number;
            }
            summary.Text=map==null?L.T("正在读取本机传感器"):L.T("已匹配 ")+count+" / 4  ·  "+map.Items.Count(r=>r.Kind==Metric.Fan)+L.T(" 个风扇读数可选");
            summary.Foreground=count==4?U.Teal:U.Amber;
            hint.Text=count==4?L.T("点击上方项目可更换传感器。选择会保存在本机，程序不会调整风扇转速。"):
                map!=null && !string.IsNullOrEmpty(map.Status)?L.T(map.Status)+L.T("。也可启用 HWiNFO 的共享内存。"):
                L.T("点击项目手动匹配。缺少读数时，可启用 HWiNFO 共享内存，或在 Libre Hardware Monitor 开启本机 Web 服务（127.0.0.1:8085）。");
        }
    }
}
