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
using System.Windows.Threading;
using Microsoft.Win32;

namespace HardwarePanel
{
    internal sealed partial class DashboardWindow
    {
        readonly DispatcherTimer diskTimer=new DispatcherTimer{Interval=TimeSpan.FromSeconds(15)};
        bool busy,scanned,stopped,paused;
        int interval=2;
        Sample last;
        TextBlock alarm;
        internal bool Frozen {get{return paused;}}
        internal bool IsIconic {get{return WindowState==WindowState.Minimized;}}
        internal int CurrentPage {get{return page;}}
        static System.Windows.Controls.TextBlock ProductLabel(string name)
        {
            var text=U.T(name,13,U.Text,true,true);
            text.MaxWidth=350;return text;
        }
        void StartInventory()
        {
            diskTimer.Tick+=delegate{ReadInventory();};
            diskTimer.Start();ReadInventory();
        }
        void ReadInventory()
        {
            if(busy||paused||stopped||IsIconic)return;
            busy=true;
            ThreadPool.QueueUserWorkItem(delegate{
                if(!scanned){inventory.ReadSpecs();scanned=true;}
                var volumes=Inventory.ReadVolumes();
                if(!Dispatcher.HasShutdownStarted)Dispatcher.BeginInvoke(new Action(delegate{
                    busy=false;
                    if(stopped||paused||IsIconic)return;
                    SetVolumes(volumes);
                    if(page==1&&last!=null)Details.Update(last);
                }));
            });
        }
        void ShowPeriods()
        {
            Selection.Open(period,new[]{"每 2 秒","每 4 秒","每 10 秒"},interval==2?0:interval==4?1:2,
                i=>SetPeriod(i==0?2:i==1?4:10));
        }
        internal void SetPeriod(int seconds)
        {
            interval=seconds;
            period.Content=U.Stack(true,U.T("每 "+interval+" 秒",12.5,U.Text),U.Pad(U.Icon("down",U.Muted,14),10));
        }
        internal void TogglePause()
        {
            paused=!paused;
            UpdatePause();
            if(!paused){RenderLatest(true);ReadInventory();}
        }
        void UpdatePause()
        {
            pause.Content=U.Label(paused?"play":"pause",paused?"继续刷新":"冻结画面",paused?U.Teal:U.Text,12.5,14);
            pause.ToolTip=L.T(paused?"继续刷新":"冻结画面，报警继续运行  Ctrl+P");
            AutomationProperties.SetName(pause,(string)pause.ToolTip);
            Status(last);
        }
        void Status(Sample s)
        {
            bool missing=s!=null && (!s.CpuTemp.HasValue||!s.GpuTemp.HasValue||!s.CpuRpm.HasValue||!s.GpuRpm.HasValue);
            online.Text=L.T(paused?"已冻结":s==null?"连接中":s.Millis==0?"待更新":missing?"有缺项":"监测中");
            lamp.Fill=paused||missing||s==null||s.Millis==0?U.Amber:U.Good;
            online.ToolTip=paused?L.T("冻结画面，报警继续运行  Ctrl+P"):s==null?null:L.T(s.EcStatus)+"\n"+L.T(s.GpuStatus);
        }
        internal void UpdateNetwork(NetFrame net)
        {
            if(stopped||paused||IsIconic||net==null)return;
            rx.Text=RateLabel.Rate(net.Down,host.Options.Bits).ToString();
            tx.Text=RateLabel.Rate(net.Up,host.Options.Bits).ToString();
        }
        internal void RenderLatest(bool force=false)
        {
            if(stopped||IsIconic)return;
            alarm.Text=host.AlertText;
            alarm.ToolTip=alarm.Text;
            if(paused)return;
            var s=host.View.LastSample;
            UpdateNetwork(host.View.History.Current);
            if(s==null)return;
            if(!force&&last!=null&&s.Millis>0&&s.Millis>=last.Millis&&s.Millis-last.Millis<interval*1000-180)return;
            History.Clear();History.AddRange(host.Log.Rows);
            last=s;
            Refresh(s);
        }
        void Export()
        {
            // Snapshot before showing the file dialog. New samples continue while it is open.
            var rows=History.ToArray();
            if(rows.Length==0){Message(L.T("正在等待读数，请稍后再导出"));return;}
            var dialog=new SaveFileDialog {
                Title=L.T("导出最近 15 分钟的数据  Ctrl+S"),Filter="CSV (*.csv)|*.csv",
                FileName="DesktopMeter_"+DateTime.Now.ToString("yyyyMMdd_HHmmss")+".csv",
                AddExtension=true,DefaultExt=".csv",OverwritePrompt=true
            };
            if(dialog.ShowDialog(this)!=true)return;
            try
            {
                SaveLog(dialog.FileName,rows);
                Message(string.Format(L.T("已导出 {0} 条采样记录"),rows.Length));
            }
            catch(Exception ex){MessageBox.Show(this,L.T("无法保存文件。")+"\n"+ex.Message,L.T("导出记录"),MessageBoxButton.OK,MessageBoxImage.Warning);}
        }
        internal static void SaveLog(string file,IList<Sample> items)
        {
            using(var w=new StreamWriter(file,false,new UTF8Encoding(true)))
            {
                w.WriteLine(L.T("本地时间,CPU温度(°C),GPU温度(°C),CPU风扇(RPM),GPU风扇(RPM),CPU使用率(%),GPU使用率(%),CPU估算频率(GHz),GPU核心频率(MHz),GPU功耗(W),已用内存(GB),总内存(GB),已用显存(GB),总显存(GB),刷新率(Hz),水平像素,垂直像素,下载(KB/s),上传(KB/s),电量(%),采样中断"));
                foreach(Sample s in items)
                {
                    var numbers=new double?[]{s.CpuTemp,s.GpuTemp,s.CpuRpm,s.GpuRpm,s.CpuLoad,s.GpuLoad,s.CpuGHz,s.GpuMHz,s.Watts,
                        s.RamUsed,s.RamTotal,s.VramUsed,s.VramTotal,s.Hz>0?(double?)s.Hz:null,s.Width>0?(double?)s.Width:null,
                        s.Height>0?(double?)s.Height:null,s.Down/1024,s.Up/1024,s.Battery>=0?(double?)s.Battery:null};
                    w.WriteLine(s.Time.ToString("yyyy-MM-dd HH:mm:ss.fff",CultureInfo.InvariantCulture)+","+
                        string.Join(",",numbers.Select(n=>n.HasValue?n.Value.ToString("0.###",CultureInfo.InvariantCulture):""))+","+(s.Gap?"1":"0"));
                }
            }
        }
    }
}
