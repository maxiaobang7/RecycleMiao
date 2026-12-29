using System;
using System.Globalization;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Reflection;

namespace RecycleMiao
{
    // Frames keep the same world-space foot anchor, including the two low sleeping poses.
    internal static class Atlas
    {
        internal static readonly BitmapSource[] Frames = new BitmapSource[28];
        static readonly int[] Floor = {291,291,291,291,603,602,603,604,920,920,920,920,1234,1203,1203,1235,
            294,294,294,294,634,634,637,635,979,946,979,979};
        static Atlas()
        {
            Read("mochi",4,0); Read("stride",3,16);
        }
        static void Read(string name,int rows,int start)
        {
            using(var input=Assembly.GetExecutingAssembly().GetManifestResourceStream(name))
            {
                var decoder=new PngBitmapDecoder(input, BitmapCreateOptions.PreservePixelFormat,BitmapCacheOption.OnLoad);
                var img=new FormatConvertedBitmap(decoder.Frames[0],PixelFormats.Bgra32,null,0);
                int w=img.PixelWidth,h=img.PixelHeight;
                byte[] px=new byte[w*h*4];
                img.CopyPixels(px,w*4,0);
                // Suppress nearly invisible alpha speckles to keep transparent pixels click-through.
                for(int i=0;i<px.Length;i+=4)
                {
                    int a=Math.Min(255,Math.Max(0,(px[i+3]-24)*255/211));
                    for(int c=0;c<3;c++) px[i+c]=(byte)((px[i+c]*a+127)/255);
                    px[i+3]=(byte)a;
                }
                var sheet=BitmapSource.Create(w,h,96,96,PixelFormats.Pbgra32,null,px,w*4);
                sheet.Freeze();
                for(int j=0;j<rows*4;j++)
                {
                    int x=j%4,y=j/4;
                    var frame=new CroppedBitmap(sheet,new Int32Rect(x*w/4,y*h/rows,
                        (x+1)*w/4-x*w/4,(y+1)*h/rows-y*h/rows));
                    frame.Freeze(); Frames[start+j]=frame; Floor[start+j]-=y*h/rows;
                }
            }
        }
        internal static void Paint(DrawingContext dc,int frame,double x,double floor,double scale,bool mirror)
        {
            var image=Frames[frame];
            double center=frame>=16 ? 198 : 155;
            if(mirror) dc.PushTransform(new ScaleTransform(-1,1,x,0));
            dc.DrawImage(image,new Rect(x-center*scale,floor-Floor[frame]*scale,image.PixelWidth*scale,image.PixelHeight*scale));
            if(mirror) dc.Pop();
        }
    }

    internal enum Pose { Sit, Curious, Wash, Wave, Nap, Stretch, Play }
    internal sealed class Pet : FrameworkElement
    {
        internal const int W=272,H=262;
        internal const double Foot=234;
        internal double Now, FedAt=-100, PettedAt=-100, CleanedAt=-100;
        internal double Distance;
        internal bool Walking, Leftward, Running, Eager;
        internal BitmapSource Portrait;
        internal Pose Activity;
        internal bool Direct;
        internal string HoverText="试玩 · 原件保留";
        double awakeAt, idleAt, until;
        string hint;
        bool leaveLitter;
        internal bool Busy { get { return Now-FedAt < (leaveLitter?1.92:1.49); } }
        internal bool CanEat { get { return !Busy; } }
        internal bool Active { get { return Busy||Walking||Eager||Now-PettedAt<1.2||Now-CleanedAt<.7||Now<awakeAt; } }
        internal bool OverCat(Point p)
        {
            if(Walking) return p.X>23 && p.X<W-23 && p.Y>52 && p.Y<243;
            double x=(p.X-136)/89,y=(p.Y-139)/104;
            return x*x+y*y<1.06;
        }
        internal Pet() {
            Width=W; Height=H;
            RenderOptions.SetBitmapScalingMode(this,BitmapScalingMode.HighQuality);
        }
        internal void Act(Pose action,double duration)
        {
            Activity=action; idleAt=Now; awakeAt=Now+duration; Walking=false;
        }
        internal bool Feed(bool litter)
        {
            if(!CanEat) return false;
            Act(Pose.Sit,0); Eager=false; FedAt=Now; hint=null;
            leaveLitter=litter; PettedAt=-100; return true;
        }
        internal void PetCat() { Walking=false; Act(Pose.Wave,1.15); PettedAt=Now; }
        internal void Cleaned() { CleanedAt=Now; }
        internal void Say(string text,double duration) { hint=text; until=Now+duration; }
        internal void Tick(double now)
        {
            Now=now;
            if(now>=awakeAt) Activity=Pose.Sit;
            InvalidateVisual();
        }
        internal static readonly int[] Steps={17,22,16,19,23,18,21,20};
        static readonly int[] Run={24,25,26,27};
        internal int Frame
        {
            get
            {
                double t=Now-FedAt, a=Now-idleAt;
                if(Busy) return t<.13?4:t<.48?5:t<.74?6:t<.83?5:t<1.08?6:t<1.35?7:t<1.50?2:13;
                if(Eager) return 4;
                if(Walking)
                    return Running ? Run[(int)(Distance/31)%4] : Steps[(int)(Distance/10.5)%8];
                switch(Activity)
                {
                    case Pose.Wave: return a<.13?8:a<.34?9:a<.5?8:a<.77?9:a<.88?8:2;
                    case Pose.Curious:return a<.14?1:awakeAt-Now<.17?2:3;
                    case Pose.Wash: return a<.22?7:(a-.22)%.82<.32?10:11;
                    case Pose.Play: return a<.52?12:a<.67?8:a<1.05?9:a<1.22?8:2;
                    case Pose.Stretch:return a<.27?13:a<1.28?12:15;
                    case Pose.Nap:
                        if(awakeAt-Now<.52)return 15;
                        if(awakeAt-Now<1)return 13;
                        return a<.30?1:a<.82?13:14;
                }
                double blink=Now%4.08;
                return blink>3.8&&blink<3.88?1:blink>=3.88&&blink<4?2:blink>=4?1:0;
            }
        }
        static Brush BrushOf(string color)
        {
            var brush=(Brush)new BrushConverter().ConvertFromString(color);brush.Freeze();return brush;
        }
        static readonly Brush Brown=BrushOf("#502E2B"), Cream=BrushOf("#FFFAED"), Coral=BrushOf("#FF6474"),
            Shadow=BrushOf("#36261C1A"), Teal=BrushOf("#23594E"), Ink=BrushOf("#F327242A");
        static readonly Pen Line=new Pen(Brown,2.6) {LineJoin=PenLineJoin.Round,StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round};
        static readonly Geometry heart=Geometry.Parse("M0 10 C-24 -4 -8 -17 0 -8 C8 -17 24 -4 0 10 Z");
        static readonly Geometry paper=Geometry.Parse("M-18 -25 H6 L18 -13 V25 H-18 Z");
        static double Ease(double t){t=Math.Max(0,Math.Min(1,t));return t*t*(3-2*t);}
        void Heart(DrawingContext dc,double t,double x,double y)
        {
            if(t<=0||t>=1)return;
            double k=Math.Sin(t*Math.PI)*1.18;
            dc.PushTransform(new TranslateTransform(x+7*Math.Sin(t*6),y-53*t));
            dc.PushTransform(new ScaleTransform(k,k));dc.DrawGeometry(Coral,Line,heart);dc.Pop();dc.Pop();
        }
        void Paper(DrawingContext dc,double t)
        {
            double k=Ease(t/.52);
            if(k>=1)return;
            dc.PushTransform(new TranslateTransform(44+104*k,184-69*k-54*Math.Sin(k*Math.PI)));
            dc.PushTransform(new RotateTransform(23-46*k));
            dc.PushTransform(new ScaleTransform(1.1-k,1.1-k));
            dc.DrawGeometry(Cream,Line,paper);
            for(int j=0;j<3;j++)dc.DrawRoundedRectangle(Teal,null,new Rect(-11,9*j-10,j==2?13:21,3),1.5,1.5);
            dc.Pop();dc.Pop();dc.Pop();
        }
        internal static void Bubble(DrawingContext dc,string msg,double dpi,bool orange)
        {
            var text=new FormattedText(msg,CultureInfo.GetCultureInfo("zh-CN"),FlowDirection.LeftToRight,
                new Typeface(new FontFamily("Microsoft YaHei UI"),FontStyles.Normal,FontWeights.Bold,FontStretches.Normal),13,Cream,dpi);
            double w=text.Width+30;
            dc.DrawRoundedRectangle(orange?Brown:Ink,new Pen(Cream,1.2),new Rect((W-w)*.5,2,w,30),15,15);
            dc.DrawText(text,new Point((W-text.Width)*.5,16.5-text.Height*.5));
        }
        protected override void OnRender(DrawingContext dc)
        {
            int f=Frame;
            double t=Now-FedAt, a=Now-idleAt;
            bool walk=f>=16;
            double arc=Math.Max(0,Math.Cos((Distance/31-1.5)*Math.PI/2));
            double motion=walk ? Running ? -24*arc*arc : -2.8*Math.Pow(Math.Sin(Math.PI*Distance/42),2) :
                Busy ? -3*Math.Sin(Math.Min(1,t/1.35)*Math.PI*4) :
                Activity==Pose.Play&&a>.50&&a<1.2 ? -14*Math.Sin(Math.PI*(a-.5)/.7) :
                Activity==Pose.Wave ? -4*Math.Sin(a*6) : -1.3*Math.Sin(Now*2.6);
            dc.DrawEllipse(Shadow,null,new Point(136,Foot-1),walk?68:64,6);
            Atlas.Paint(dc,f,136,Foot+motion,walk?.65:.64,walk&&Leftward);
            // A portrait lives in its own medallion rather than obscuring animated eyes or paws.
            if(Portrait!=null && !walk && !Busy && !Eager && Activity!=Pose.Nap)
            {
                var medal=new EllipseGeometry(new Point(224,193),32,32);
                dc.DrawGeometry(Cream,new Pen(Teal,3.5),medal);dc.PushClip(medal);
                double k=64.0/Math.Min(Portrait.PixelWidth,Portrait.PixelHeight);
                double w=Portrait.PixelWidth*k,h=Portrait.PixelHeight*k;
                dc.DrawImage(Portrait,new Rect(224-w/2,193-h/2,w,h));dc.Pop();
            }
            if(Busy)Paper(dc,t);
            Heart(dc,(Now-PettedAt)/1.12,217,109);
            Heart(dc,(Now-CleanedAt)/.78,208,108);
            Heart(dc,(t-.75)/.86,224,108);
            string msg=Eager?HoverText:Now<until?hint:null;
            if(msg!=null) Bubble(dc,msg,VisualTreeHelper.GetDpi(this).PixelsPerDip,Direct&&Eager);
        }
    }
}
