using System;
using System.Windows;
using System.Windows.Threading;

namespace HardwarePanel
{
    internal sealed partial class PanelWindow
    {
        // The dashboard is a second presentation of this window's collectors.
        // Neither the floating layout nor the user's saved position is resized.
        internal readonly DashboardLog Log=new DashboardLog();
        internal DashboardWindow Dashboard {get;private set;}
        internal string AlertText {get{return L.Alert(warnings.Current);}}
        internal void ShowDashboard()
        {
            if(closing)return;
            menu.Dismiss();
            if(Dashboard!=null){
                Dashboard.WindowState=WindowState.Maximized;
                Dashboard.Activate();return;
            }
            var window=new DashboardWindow(this,WorkingArea());
            Dashboard=window;
            window.Closed+=delegate{
                Dashboard=null;
                if(closing)return;
                Reveal();RefreshScreen();UpdateActivity();
            };
            window.LocationChanged+=delegate{
                if(!window.IsLoaded||window.IsIconic||closing)return;
                reflow.Stop();reflow.Start();
            };
            try{
                window.Show();
                window.WindowState=WindowState.Maximized;
                Hide();UpdateActivity();RefreshScreen();window.Activate();
            }
            catch(Exception){
                Dashboard=null;
                if(window.IsVisible)window.Close();
                if(testing)throw;
                Reveal();MessageBox.Show(this,L.T("无法打开硬件概览"),Title);
            }
        }
        void RelocateDashboard()
        {
            if(Dashboard==null)return;
            var area=WorkingArea();
            Dashboard.WindowState=WindowState.Normal;
            Dashboard.Left=area.Left+Math.Max(0,(area.Width-Dashboard.Width)/2);
            Dashboard.Top=area.Top+Math.Max(0,(area.Height-Dashboard.Height)/2);
            Dashboard.WindowState=WindowState.Maximized;
            RefreshScreen();
            Dashboard.Activate();
        }
        Rect ReadingBounds()
        {
            if(Dashboard!=null&&Dashboard.IsLoaded&&!Dashboard.IsIconic&&Dashboard.ActualWidth>0){
                var p=Dashboard.PointToScreen(new Point(0,0));
                var source=PresentationSource.FromVisual(Dashboard);
                if(source!=null)p=source.CompositionTarget.TransformFromDevice.Transform(p);
                return new Rect(p.X,p.Y,Dashboard.ActualWidth,Dashboard.ActualHeight);
            }
            return new Rect(Left,Top,Width,Height);
        }
    }
}
