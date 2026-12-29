using System;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using Forms=System.Windows.Forms;

namespace HardwarePanel
{
    internal sealed class DisplaySlot
    {
        internal int Number;
        internal bool Primary;
        internal Rect Work;
        internal int Width,Height,Hz=0;
        internal string Device;
        internal string SizeText {get{return Width+" × "+Height;}}
    }
    internal static class Displays
    {
        internal const int Auto=0,Primary=-2,Secondary=-1,Dashboard=-3;
        internal static bool Parse(string[] args,out int target)
        {
            target=Auto;
            if(args.Length==0)return true;
            if(args.Length==1&&args[0].Equals("--dashboard",StringComparison.OrdinalIgnoreCase)){target=Dashboard;return true;}
            string word;
            if(args.Length==2 && args[0].Equals("--screen",StringComparison.OrdinalIgnoreCase))word=args[1];
            else if(args.Length==1 && args[0].StartsWith("--screen=",StringComparison.OrdinalIgnoreCase))word=args[0].Substring(9);
            else return false;
            if(word.Equals("secondary",StringComparison.OrdinalIgnoreCase))target=Secondary;
            else if(word.Equals("primary",StringComparison.OrdinalIgnoreCase))target=Primary;
            else if(!int.TryParse(word,NumberStyles.None,CultureInfo.InvariantCulture,out target)||target<1||target>9999)return false;
            return true;
        }
        internal static DisplaySlot[] Current(Visual window)
        {
            var src=PresentationSource.FromVisual(window);
            var matrix=src==null||src.CompositionTarget==null?Matrix.Identity:src.CompositionTarget.TransformFromDevice;
            var list=Forms.Screen.AllScreens.Select((s,index)=>{
                var a=s.WorkingArea;
                var rect=new Rect(a.Left,a.Top,a.Width,a.Height);
                rect.Transform(matrix);
                var id=s.DeviceName.TrimEnd('\0');
                int i=id.Length,number;
                while(i>0&&char.IsDigit(id[i-1]))i--;
                if(!int.TryParse(id.Substring(i),out number)||number<=0)number=1000+index;
                return new DisplaySlot{Device=id,Number=number,Primary=s.Primary,Work=rect,
                    Width=s.Bounds.Width,Height=s.Bounds.Height};
            }).OrderBy(x=>x.Number).ToArray();
            return list.Length>0?list:new[]{new DisplaySlot{Number=1,Primary=true,Work=SystemParameters.WorkArea}};
        }
        internal static void ReadMode(Sample s,DisplaySlot screen)
        {
            var mode=new Native.Mode{Size=220};
            s.Display=screen==null?L.T("主屏"):L.T("屏幕 ")+screen.Number+(screen.Primary?L.T(" · 主屏"):L.T(" · 副屏"));
            if(screen!=null && screen.Device==null){
                s.Width=screen.Width;s.Height=screen.Height;s.Hz=screen.Hz;return;
            }
            if(Native.EnumDisplaySettings(screen==null?null:screen.Device,-1,ref mode)){
                s.Width=mode.Width;s.Height=mode.Height;s.Hz=mode.Frequency>1?mode.Frequency:0;
            }
        }
        internal static DisplaySlot Home(DisplaySlot[] screens){return screens.FirstOrDefault(s=>s.Primary)??screens[0];}
        internal static DisplaySlot Requested(DisplaySlot[] screens,int target)
        {
            if(target==Primary)return Home(screens);
            if(target==Secondary)return screens.FirstOrDefault(s=>!s.Primary);
            return screens.FirstOrDefault(s=>s.Number==target);
        }
        internal static DisplaySlot At(DisplaySlot[] screens,Rect bounds)
        {
            DisplaySlot selected=Home(screens);
            double max=0;
            foreach(var screen in screens)
            {
                var overlap=Rect.Intersect(screen.Work,bounds);
                if(overlap.IsEmpty)continue;
                var size=overlap.Width*overlap.Height;
                if(size>max){max=size;selected=screen;}
            }
            return selected;
        }
        internal static Point Fit(Rect work,Rect window)
        {
            return new Point(Math.Max(work.Left,Math.Min(window.Left,work.Right-window.Width)),
                Math.Max(work.Top,Math.Min(window.Top,work.Bottom-window.Height)));
        }
        // Nonnegative distances refer to the left/top edges. -1 is flush right/bottom.
        static double Dock(double position,double begin,double end,double size)
        {
            double near=Math.Max(0,position-begin),far=Math.Max(0,end-position-size);
            return near<=far?near:-1-far;
        }
        internal static Point Locate(DisplaySlot[] screens,Preferences opt,Size size)
        {
            var home=Home(screens);
            if(opt.Target==Auto)
            {
                var old=new Rect(double.IsNaN(opt.Left)?home.Work.Right-size.Width-18:opt.Left,
                    double.IsNaN(opt.Top)?home.Work.Bottom-size.Height-18:opt.Top,size.Width,size.Height);
                return Fit(At(screens,old).Work,old);
            }
            var selected=Requested(screens,opt.Target);
            var area=(selected??home).Work;
            double dx=selected==null?-19:opt.DockX,dy=selected==null?-19:opt.DockY;
            double x=dx<0?area.Right-size.Width+dx+1:area.Left+dx;
            double y=dy<0?area.Bottom-size.Height+dy+1:area.Top+dy;
            return Fit(area,new Rect(x,y,size.Width,size.Height));
        }
        internal static void Remember(DisplaySlot[] screens,Preferences opt,Rect window)
        {
            var here=At(screens,window);
            var requested=Requested(screens,opt.Target);
            // Keep the preferred monitor's placement while it is unplugged.
            if(requested==null && opt.Target!=Auto && here.Primary)return;
            if(here!=requested)opt.Target=here.Primary?Primary:here.Number;
            opt.DockX=Dock(window.X,here.Work.Left,here.Work.Right,window.Width);
            opt.DockY=Dock(window.Y,here.Work.Top,here.Work.Bottom,window.Height);
        }
    }
}
