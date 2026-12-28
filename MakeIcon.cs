using System;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
namespace HardwarePanel
{
    internal static class MakeIcon
    {
        internal static byte[] Png(FrameworkElement e,int w,int h)
        {
            e.Measure(new Size(w,h));e.Arrange(new Rect(0,0,w,h));e.UpdateLayout();
            var target=new RenderTargetBitmap(w,h,96,96,PixelFormats.Pbgra32);
            target.Render(e);
            var enc=new PngBitmapEncoder();enc.Frames.Add(BitmapFrame.Create(target));
            using(var ms=new MemoryStream()){enc.Save(ms);return ms.ToArray();}
        }
        [STAThread]
        static void Main()
        {
            int[] sizes={16,24,32,48,64,128,256};
            var images=new byte[sizes.Length][];
            using(var writer=new BinaryWriter(File.Create("DesktopMeter.ico")))
            {
                writer.Write((short)0);writer.Write((short)1);writer.Write((short)sizes.Length);
                int pos=6+16*sizes.Length;
                for(int i=0;i<sizes.Length;i++)
                {
                    int n=sizes[i];
                    images[i]=Png(U.Mark(n),n,n);
                    writer.Write((byte)n);writer.Write((byte)n);writer.Write((short)0);
                    writer.Write((short)1);writer.Write((short)32);writer.Write(images[i].Length);
                    writer.Write(pos);pos+=images[i].Length;
                }
                foreach(var image in images)writer.Write(image);
            }
        }
    }
}
