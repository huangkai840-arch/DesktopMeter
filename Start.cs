using System;
using System.Reflection;
using System.IO;
using System.IO.MemoryMappedFiles;
using System.Threading;
using System.Windows;

[assembly: AssemblyTitle("桌面监控")]
[assembly: AssemblyProduct("桌面监控")]
[assembly: AssemblyDescription("实时查看网速、传输流量与电脑硬件状态")]
[assembly: AssemblyVersion("1.6.0.0")]
namespace HardwarePanel
{
    internal static class Start
    {
        [STAThread]
        static int Main(string[] args)
        {
            // Avoid a permanent WPF Direct3D device for a tiny 1 Hz monitoring window.
            // The optional acrylic layer is composited separately by DWM.
            System.Windows.Media.RenderOptions.ProcessRenderMode=System.Windows.Interop.RenderMode.SoftwareOnly;
            Bundled.Load();
            L.Use("auto");
            int requested;
            if(!Displays.Parse(args,out requested))
            {
                MessageBox.Show(L.T("请使用 --screen secondary、--screen primary 或 --screen 2。"),L.T("桌面监控"));
                return 2;
            }
            return Run(requested);
        }
        internal static int Run(int requested,string isolated="",PanelWindow testWindow=null)
        {
            string mapping=@"Local\DesktopMeter.Screen.57BAE41C"+isolated;
            bool created;
            using(var wake=new EventWaitHandle(false,EventResetMode.AutoReset,@"Local\DesktopMeter.Wake.57BAE41C"+isolated,out created))
            {
                if(created && isolated.Length>0 && testWindow==null)return 3;
                if(!created)
                {
                    for(int i=0;i<10;i++)
                    try
                    {
                        using(var other=MemoryMappedFile.OpenExisting(mapping))
                        using(var command=other.CreateViewAccessor(0,4))
                        {
                            command.Write(0,requested);
                            wake.Set();return 0;
                        }
                    }
                    catch(FileNotFoundException){Thread.Sleep(60);}
                    wake.Set();
                    if(requested!=Displays.Auto)
                        MessageBox.Show(L.T("请先从托盘退出旧版桌面监控，再启动本版本。"),L.T("桌面监控"));
                    return 1;
                }
                RegisteredWaitHandle wait=null;
                using(var commands=MemoryMappedFile.CreateOrOpen(mapping,4))
                using(var view=commands.CreateViewAccessor(0,4))
                try
                {
                    var app=Application.Current??new Application();
                    var settings=testWindow==null?new Preferences(Preferences.Location):testWindow.Options;
                    if(testWindow==null){settings.Read();L.Use(settings.Language);}
                    if(requested!=Displays.Auto&&requested!=Displays.Dashboard){settings.Target=requested;settings.DockX=settings.DockY=-19;}
                    var win=testWindow??new PanelWindow(settings);
                    if(requested!=Displays.Auto)win.Loaded+=delegate{win.MoveTo(requested);};
                    wait=ThreadPool.RegisterWaitForSingleObject(wake,delegate{
                        try{
                            int selection=view.ReadInt32(0);
                            if(selection>=Displays.Dashboard && selection<=9999 && !win.Dispatcher.HasShutdownStarted)
                                win.Dispatcher.BeginInvoke(new Action(delegate{win.MoveTo(selection);}));
                        }catch(ObjectDisposedException){}
                    },null,Timeout.Infinite,false);
                    return app.Run(win);
                }
                catch(Exception e)
                {
                    if(testWindow!=null)throw;
                    MessageBox.Show(L.T("无法运行桌面监控。\n")+e.GetBaseException().Message,L.T("桌面监控"),MessageBoxButton.OK,MessageBoxImage.Error);
                    return 1;
                }
                finally {if(wait!=null)wait.Unregister(null);}
            }
        }
    }
}
