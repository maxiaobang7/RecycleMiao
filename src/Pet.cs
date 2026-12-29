using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Collections.Generic;
using System.Globalization;

namespace RecycleMiao
{
    // This class owns animation only. It never touches a dropped path.
    internal sealed class Pet : FrameworkElement
    {
        internal const int W=320, H=268;
        internal BitmapSource Portrait;
        internal bool Eager;
        internal double Now;
        internal double FedAt = -100, CleanedAt = -100, PettedAt = -100;
        internal bool Full;
        internal bool Busy { get { return Now - FedAt < 2.35 || Now - CleanedAt < .56; } }
        internal bool CanEat { get { return !Full && !Busy; } }
        internal bool CanScoop { get { return Full && !Busy; } }
        internal string Hint;
        internal double HintUntil;
        internal double Shift
        {
            get { return -38 * (Full ? Ease((Now-FedAt-1.70)/.62) : 1-Ease((Now-CleanedAt)/.50)); }
        }
        static double Ease(double t) { t=Math.Min(1,Math.Max(0,t)); return t*t*(3-2*t); }
        internal bool OverCat(Point p)
        {
            double dx=(p.X-153-Shift)/91, dy=(p.Y-141)/103;
            return dx*dx+dy*dy < 1.08;
        }
        internal bool OverLitter(Point p) { return CanScoop && Math.Abs(p.X-238)<35 && Math.Abs(p.Y-217)<32; }
        internal bool Feed()
        {
            if (!CanEat) return false;
            Eager=false; Full=true; FedAt=Now; Hint=null; return true;
        }
        internal bool Scoop()
        {
            if (!CanScoop) return false;
            Full=false; CleanedAt=Now; Hint=null; return true;
        }
        internal void PetCat() { PettedAt=Now; }
        internal void Say(string message, double seconds)
        {
            Hint=message; HintUntil=Now+seconds;
        }
        internal void Tick(double now) { Now=now; InvalidateVisual(); }
        internal Pet()
        {
            Width=W; Height=H;
            RenderOptions.SetBitmapScalingMode(this,BitmapScalingMode.HighQuality);
        }

        const string Ink="#462F32", Milk="#FFF6DF", Orange="#F5A14D", Light="#FFFCEF", Dark="#DE732F";
        static readonly Dictionary<string,Brush> BrushesByHex = new Dictionary<string,Brush>();
        static readonly Dictionary<string,Geometry> Shapes = new Dictionary<string,Geometry>();
        static readonly Dictionary<string,Pen> Strokes = new Dictionary<string,Pen>();
        static Brush B(string hex)
        {
            if (hex==null) return null;
            Brush b;
            if (!BrushesByHex.TryGetValue(hex,out b))
            {
                b=(Brush)new BrushConverter().ConvertFromString(hex); b.Freeze(); BrushesByHex[hex]=b;
            }
            return b;
        }
        static Pen P(double w, string line)
        {
            if (w<=0) return null;
            string key=line+w;
            Pen p;
            if (!Strokes.TryGetValue(key,out p))
            {
                p=new Pen(B(line),w) { LineJoin=PenLineJoin.Round, StartLineCap=PenLineCap.Round, EndLineCap=PenLineCap.Round };
                p.Freeze(); Strokes[key]=p;
            }
            return p;
        }
        DrawingContext d;
        void Path(string data, string fill, double w=0, string line=Ink)
        {
            Geometry g;
            if (!Shapes.TryGetValue(data,out g)) { g=Geometry.Parse(data); g.Freeze(); Shapes[data]=g; }
            d.DrawGeometry(B(fill),P(w,line),g);
        }
        void Dot(double x,double y,double a,double b,string fill,double w=0,string line=Ink)
        { d.DrawEllipse(B(fill),P(w,line),new Point(x,y),a,b); }
        void Move(double x,double y) { d.PushTransform(new TranslateTransform(x,y)); }
        void Scale(double k,double x,double y) { d.PushTransform(new ScaleTransform(k,k,x,y)); }
        void Turn(double a,double x,double y) { d.PushTransform(new RotateTransform(a,x,y)); }
        void Pop(int n=1) { while(n-->0) d.Pop(); }

        void Ear(bool flip, double wiggle)
        {
            if (flip) d.PushTransform(new ScaleTransform(-1,1,151,0));
            Turn(wiggle,104,87);
            Path("M74 111 Q64 83 77 50 Q81 39 94 45 Q116 54 129 77 L121 101 Z",Orange,5);
            Path("M83 90 Q80 72 86 58 Q100 62 113 80 L93 97 Z","#FFB8A9",3);
            Path("M78 95 L80 83 89 89 93 81 100 96",Milk);
            Pop(flip ? 2 : 1);
        }
        void Eye(double x,bool closed,bool right,bool hungry)
        {
            Move(x,125);
            if (closed) Path("M-12 1 Q-2 -11 12 1",null,5);
            else
            {
                if (hungry) Scale(1.19,0,0);
                Dot(0,0,12.4,15.6,Ink);
                Dot(1,6,8,6.4,"#955533");
                Dot(-4,-6,4.9,5.1,"#FFFFFF");
                Dot(5,3,2.3,2.4,Light);
                if (hungry) Pop();
            }
            Pop();
        }
        void Face(bool blink,bool hungry,bool closed,double bite,double wiggle)
        {
            Ear(false,wiggle);
            Ear(true,-wiggle);
            const string face="M74 103 C86 72 117 65 151 65 C188 65 218 74 230 105 Q239 111 234 124 L242 122 Q243 133 236 140 L242 144 C232 172 200 181 151 181 C101 181 72 171 60 144 L67 140 Q59 133 60 122 L68 124 Q64 112 74 103 Z";
            Path(face,Milk);
            d.PushClip(Shapes[face]);
            Path("M57 130 Q83 128 105 101 Q114 91 131 92 Q155 94 163 62 L64 41 Z",Orange);
            Path("M183 60 Q180 90 196 92 Q215 95 239 126 L238 49 Z",Orange);
            Path("M116 65 Q112 89 120 85 Q125 82 131 65 M135 63 Q131 81 139 79 Q144 75 149 60 M204 71 Q201 90 210 88 L216 77",Dark);
            Path("M52 140 Q84 176 151 172 Q220 175 246 133 L246 190 54 190 Z","#FFE8C1");
            Pop(); Path(face,null,5);
            Path("M77 132 L54 127 M77 142 L52 147 M225 132 L248 126 M225 142 L250 147",null,3.4);
            Dot(93,143,12.8,6.8,"#FFB6A2"); Dot(209,143,12.8,6.8,"#FFB6A2");
            Path("M89 140 L86 145 M97 140 L94 145 M205 140 L202 145 M213 140 L210 145",null,1.8,"#F28774");
            if (Portrait!=null)
            {
                var clip = new EllipseGeometry(new Point(151,123),76,54);
                d.PushClip(clip);
                var edge=new RadialGradientBrush();
                edge.GradientStops.Add(new GradientStop(Brushes.Black.Color,0.65));
                edge.GradientStops.Add(new GradientStop(Brushes.Transparent.Color,1));
                edge.Freeze();
                d.PushOpacityMask(edge);
                double k=Math.Max(152.0/Portrait.PixelWidth,114.0/Portrait.PixelHeight);
                double w=Portrait.PixelWidth*k,h=Portrait.PixelHeight*k;
                d.DrawRectangle(B(Milk),null,new Rect(75,66,152,114));
                d.DrawImage(Portrait,new Rect(151-w/2,123-h/2,w,h));
                Pop(2);
                if (bite>.04) { Star(64,164,.65*bite); Star(239,157,.8*bite); }
                return;
            }
            Eye(111,blink || closed,false,hungry);
            Eye(191,blink || closed,true,hungry);
            Path("M146 131 Q151 129 156 131 Q155 136 151 136 Q147 136 146 131","#F48D76",2.6);
            if (bite>.04 || hungry)
            {
                double open=hungry ? 1 : bite;
                Dot(151,145+4*open,11+open*4,5+open*9,"#6D3337",3.4);
                Dot(151,148+8*open,8,3.1+open*1.5,"#FF8887");
                Path("M139 142 L143 148 146 142 M156 142 L159 148 163 142",Light);
            }
            else Path("M139 140 C139 146 148 147 151 138 C154 147 163 146 163 140",null,3.5);
        }
        void Paw(double x,double y,double tilt)
        {
            Move(x,y); Turn(tilt,0,0);
            Path("M-18 2 Q-17 -12 -2 -12 Q15 -13 18 2 Q20 12 11 13 L-10 13 Q-20 13 -18 2",Light,4);
            Path("M-6 7 L-6 12 M3 7 L3 12",null,2.5); Pop(2);
        }
        void Bell()
        {
            Path("M107 167 Q151 181 197 167 L192 182 Q151 202 111 182 Z","#EE454A",4);
            Dot(151,192,11,11,"#FFD052",3.8);
            Path("M142 189 L160 189 M151 196 L151 202",null,2.3);
            Dot(151,196,2.6,2.6,Ink); Dot(148,185,2,1.4,Light);
        }
        void Litter(double k)
        {
            Move(238,239); Scale(k,0,0);
            Dot(0,0,29,5,"#306B4037");
            Path("M-18 0 Q-34 -3 -26 -15 Q-23 -19 -18 -19 Q-22 -29 -9 -31 Q-2 -33 -6 -41 Q11 -43 13 -30 Q23 -27 19 -18 Q33 -15 27 -4 Q25 1 14 1 Z","#BA7146",4);
            Path("M-18 -19 Q-5 -16 6 -20 M-9 -31 Q-5 -29 2 -31",null,3,"#743F34");
            Path("M-20 -12 L-18 -13 M-12 -25 L-9 -26",null,3.5,"#F8BC7A");
            Dot(-8,-10,2.3,3,Ink); Dot(9,-10,2.3,3,Ink);
            Path("M-3 -8 Q0 -5 3 -8",null,2.2);
            Pop(2);
        }
        void Star(double x,double y,double k)
        {
            Move(x,y); Scale(k,0,0);
            Path("M0 -13 Q2 -2 10 0 Q2 2 0 13 Q-2 2 -10 0 Q-2 -2 0 -13 Z","#FFDC62",2.4);
            Pop(2);
        }
        void Heart(double x,double y,double k)
        {
            Move(x,y); Scale(k,0,0);
            Path("M0 10 C-20 -1 -7 -15 0 -7 C7 -15 20 -1 0 10 Z","#FF6575",2.7);
            Pop(2);
        }
        void Paper(double t)
        {
            double u=Ease(t/.66);
            Move(77+75*u,191-44*u-38*Math.Sin(u*Math.PI));
            Scale((1-u)*.88+.12,0,0); Turn(-27+39*u,0,0);
            Path("M-21 -27 H9 L21 -15 V27 H-21 Z",Light,3.6);
            Path("M9 -27 L9 -15 21 -15","#FFCE75",3);
            Path("M-12 -7 L7 -7 M-12 0 L12 0 M-12 7 L2 7",null,3,"#81A7C2");
            Path("M4 15 Q1 10 5 8 Q10 7 9 16 Q16 10 17 14 Q19 18 4 20 Z","#FA6771");
            Pop(3);
        }
        void Bubble(string message)
        {
            var text=new FormattedText(message,CultureInfo.GetCultureInfo("zh-CN"),FlowDirection.LeftToRight,
                new Typeface(new FontFamily("Microsoft YaHei UI"),FontStyles.Normal,FontWeights.Bold,FontStretches.Normal),14,B(Light),VisualTreeHelper.GetDpi(this).PixelsPerDip);
            double w=text.Width+34;
            d.DrawRoundedRectangle(B("#F03A2830"),P(1.5,Milk),new Rect(160-w/2,2,w,32),16,16);
            d.DrawText(text,new Point(160-text.Width/2,17-text.Height/2));
        }

        protected override void OnRender(DrawingContext dc)
        {
            d=dc;
            double t=Now-FedAt, s=Now-CleanedAt, pet=Now-PettedAt;
            bool eating=t<1.45, squat=t>=1.45 && t<2.06;
            bool hungry=Eager && CanEat;
            double chomp=t<.65 ? 1 : t<1.38 ? Math.Max(0,Math.Sin((t-.65)*26)) : 0;
            double bob=1.6*Math.Sin(Now*3.2), press=squat ? Math.Sin((t-1.45)*Math.PI/.61) : 0;
            double happy=pet<.78 ? 1 : 0;
            double jump=s<.52 ? Math.Sin(s*Math.PI/.52)*12 : 0;
            if (Full && t>1.88) Litter(Ease((t-1.88)/.31)*(1+.13*Math.Sin(Ease((t-1.88)/.5)*Math.PI)));
            if (s<.25) Litter(1-Ease(s/.25));
            Move(Shift,0);
            Dot(155,239,77,10,"#30412824");
            Move(0,-jump);
            Turn(7+11*Math.Sin(Now*3.9),198,217);
            Path("M184 200 Q225 220 233 183 C240 151 278 165 261 200 Q244 239 189 225 Z",Orange,5);
            Path("M232 191 C239 173 238 166 252 168 C266 170 264 187 259 198 Q250 189 232 191 Z",Milk);
            Path("M221 202 L233 219 M210 207 L214 222",null,7,Dark);
            Pop();
            Dot(151,196+press*6,62,40-press*6,Orange,5);
            Dot(151,205,43,29,Milk);
            Bell();
            bool paws=hungry || eating;
            if (!paws) { Paw(111,224,0); Paw(191,224,0); }
            Move(0,bob + 14*press + (hungry?-6:0) + (eating ? chomp*5:0));
            Turn((happy>0 ? 7 : hungry ? -5 : 1.2*Math.Sin(Now*1.7)),151,149);
            Face(Now%4.6>4.44,hungry,(eating && t>.5) || squat || happy>0 || s<.6,chomp,
                 (hungry? -9 : 2*Math.Sin(Now*3))+(Math.Sin(Now*5)>.95?6:0));
            Pop(2);
            if (paws)
            {
                double lift=hungry?15:30+5*chomp;
                Paw(111,222-lift,27); Paw(191,222-lift,-27);
            }
            if (t<.66) Paper(t);
            if (hungry) { Star(55,87,1.1); Star(248,65,.82); }
            if (happy>0) Heart(247,72-39*pet,1.25*Math.Sin(pet*Math.PI/.78));
            if (t>1.12 && t<1.95) Heart(250,104-45*(t-1.12),Math.Sin((t-1.12)*Math.PI/.83));
            Pop(2);
            if (s<.78)
            {
                double k=Math.Sin(Math.PI*s/.78);
                Star(246+19*s,207-65*s,1.2*k); Star(226-10*s,218-60*s,.9*k); Star(267,223-40*s,.7*k);
            }
            if (hungry) Bubble("啊——");
            else if (Hint!=null && Now<HintUntil) Bubble(Hint);
            else if (CanScoop && t<6.4) Bubble("点一下便便，帮我铲掉");
            d=null;
        }
    }
}
