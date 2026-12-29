using System;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace RecycleMiao
{
    // The camera is described in percentages of the original image, so it also works on smaller previews.
    internal sealed class Framing : Window
    {
        readonly BitmapSource photo;
        readonly Slider zoom;
        readonly Image preview;
        Point down;
        double x=50,y=50,startX,startY;
        internal static BitmapSource FromArgument(BitmapSource photo,string spec)
        {
            string[] parts=spec.Split(',');
            if (parts.Length!=3) throw new FormatException();
            double[] n=new double[3];
            for(int i=0;i<3;i++)
                if (!Double.TryParse(parts[i],NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out n[i]) ||
                    !(n[i]>=0 && n[i]<=100)) throw new FormatException();
            if (n[2]<=0) throw new FormatException();
            return Region(photo,n[0],n[1],n[2]);
        }
        static BitmapSource Region(BitmapSource source,double cx,double cy,double width)
        {
            int w=source.PixelWidth,h=source.PixelHeight;
            int cols=Math.Max(4,(int)Math.Round(Math.Min(w*width/100,h*4.0/3)));
            cols=Math.Min(w,cols);
            int rows=Math.Min(h,(int)Math.Round(cols*.75));
            int left=Math.Min(w-cols,Math.Max(0,(int)Math.Round(w*cx/100-cols*.5)));
            int top=Math.Min(h-rows,Math.Max(0,(int)Math.Round(h*cy/100-rows*.5)));
            var view=new CroppedBitmap(source,new Int32Rect(left,top,cols,rows));
            view.Freeze(); return view;
        }
        double ViewWidth { get { return Math.Min(photo.PixelWidth,photo.PixelHeight*4.0/3)/zoom.Value; } }
        internal BitmapSource View() { return Region(photo,x,y,100*ViewWidth/photo.PixelWidth); }
        void Refresh()
        {
            double dx=50*ViewWidth/photo.PixelWidth,dy=37.5*ViewWidth/photo.PixelHeight;
            x=Math.Max(dx,Math.Min(100-dx,x)); y=Math.Max(dy,Math.Min(100-dy,y));
            preview.Source=View();
        }
        internal Framing(Window owner,BitmapSource image)
        {
            photo=image;
            Owner=owner; Title="回收喵 · 调整猫咪头像"; Topmost=true;
            WindowStartupLocation=WindowStartupLocation.CenterScreen;
            ResizeMode=ResizeMode.NoResize; Background=Brushes.White;
            ShowInTaskbar=false; Width=408; SizeToContent=SizeToContent.Height;
            var panel=new StackPanel { Margin=new Thickness(22,18,22,20) };
            Content=panel;
            panel.Children.Add(new TextBlock { Text="让猫脸对准圆框", FontSize=21, FontWeight=FontWeights.Bold });
            panel.Children.Add(new TextBlock { Text="拖动照片调整位置，滚轮或滑块放大。", FontSize=14, Margin=new Thickness(0,5,0,14) });
            preview=new Image { Width=320, Height=240, Stretch=Stretch.Fill, Clip=new EllipseGeometry(new Point(160,120),160,120) };
            var frame=new Grid { Width=320, Height=240, Background=Brushes.Linen, Cursor=Cursors.SizeAll };
            frame.Children.Add(preview);
            panel.Children.Add(frame);
            zoom=new Slider { Minimum=1, Maximum=16, Value=1, Margin=new Thickness(10,16,10,18) };
            panel.Children.Add(zoom);
            zoom.ValueChanged+=delegate { Refresh(); };
            frame.MouseLeftButtonDown+=delegate(object sender,MouseButtonEventArgs e)
            {
                down=e.GetPosition(frame); startX=x; startY=y; frame.CaptureMouse();
            };
            frame.MouseMove+=delegate(object sender,MouseEventArgs e)
            {
                if (!frame.IsMouseCaptured) return;
                Vector delta=e.GetPosition(frame)-down;
                x=startX-delta.X*ViewWidth/320/photo.PixelWidth*100;
                y=startY-delta.Y*ViewWidth/320/photo.PixelHeight*100;
                Refresh();
            };
            frame.MouseLeftButtonUp+=delegate { frame.ReleaseMouseCapture(); };
            frame.MouseWheel+=delegate(object sender,MouseWheelEventArgs e)
            { zoom.Value=Math.Max(1,Math.Min(16,zoom.Value*Math.Pow(1.14,e.Delta/120.0))); };
            var row=new StackPanel { Orientation=Orientation.Horizontal, HorizontalAlignment=HorizontalAlignment.Center };
            var cancel=new Button { Content="取消", IsCancel=true, Width=82, Height=34 };
            var reset=new Button { Content="重置", Width=82, Height=34, Margin=new Thickness(12,0,12,0) };
            var accept=new Button { Content="用这张头像", IsDefault=true, Width=120, Height=34 };
            accept.Click+=delegate { DialogResult=true; };
            reset.Click+=delegate { x=y=50; zoom.Value=1; Refresh(); };
            row.Children.Add(cancel); row.Children.Add(reset); row.Children.Add(accept);
            panel.Children.Add(row); Refresh();
        }
    }
}
