using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace RecycleMiao
{
    internal sealed class Meals
    {
        int progress;
        internal bool Pending;
        double due;
        internal bool Accept(Pet cat,int every)
        {
            int count=progress+1;
            bool drop=every>0 && count>=every;
            if(!cat.Feed(drop))return false;
            progress=drop||every==0?0:count;
            if(drop){Pending=true;due=cat.Now+1.66;}
            return true;
        }
        internal bool Take(double now)
        {
            if(!Pending || now<due)return false;
            Pending=false;return true;
        }
        internal void Reset(){progress=0;Pending=false;}
    }

    internal sealed class Litter : Window
    {
        internal const int Edge=58;
        internal const int Limit=12;
        readonly ScaleTransform scale=new ScaleTransform(1,1);
        bool removed;
        static readonly Brush Dark=new SolidColorBrush(Color.FromRgb(83,48,39));
        static readonly Brush Cream=new SolidColorBrush(Color.FromRgb(255,225,170));
        static readonly Pen Stroke=new Pen(Dark,2.6){LineJoin=PenLineJoin.Round,StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round};
        internal static DrawingImage Image()
        {
            var drawing=new DrawingGroup();
            using(var dc=drawing.Open())
            {
                var fill=new LinearGradientBrush(Color.FromRgb(237,166,104),Color.FromRgb(167,93,57),90);
                dc.DrawEllipse(new SolidColorBrush(Color.FromArgb(38,44,26,16)),null,new Point(28,48),24,4);
                dc.DrawGeometry(fill,Stroke,Geometry.Parse("M13 47 C1 47 0 34 11 31 C7 25 13 20 19 19 Q26 17 21 9 C31 7 39 13 37 21 Q49 24 45 32 C57 36 54 48 43 48 Z"));
                dc.DrawGeometry(null,Stroke,Geometry.Parse("M11 31 Q19 33 27 30 M18 19 Q22 21 28 19 M25 39 Q28 43 31 39"));
                dc.DrawEllipse(Cream,null,new Point(18,26),3.3,2);
                dc.DrawEllipse(Dark,null,new Point(19,38),2.1,2.9);
                dc.DrawEllipse(Dark,null,new Point(37,38),2.1,2.9);
            }
            drawing.Freeze();var im=new DrawingImage(drawing);im.Freeze();return im;
        }
        internal Litter(Window owner,Point where,Action cleaned)
        {
            Owner=owner;WindowStyle=WindowStyle.None;AllowsTransparency=true;
            Background=Brushes.Transparent;ShowActivated=false;ShowInTaskbar=false;
            Topmost=true;ResizeMode=ResizeMode.NoResize;Width=Height=Edge;
            Left=where.X;Top=where.Y;Cursor=Cursors.Hand;
            var sprite=new Image {Source=Image(),Width=48,Height=48,RenderTransformOrigin=new Point(.5,.85),RenderTransform=scale};
            Content=sprite;
            Loaded+=delegate{Pop(0,1,.24,null);};
            MouseLeftButtonDown+=delegate{
                if(removed)return;
                removed=true;IsHitTestVisible=false;cleaned();Pop(1,0,.14,delegate{if(IsLoaded)Close();});
            };
        }
        void Pop(double from,double to,double seconds,EventHandler done)
        {
            var anim=new DoubleAnimation(from,to,TimeSpan.FromSeconds(seconds));
            anim.EasingFunction=new QuadraticEase{EasingMode=EasingMode.EaseOut};
            var other=anim.Clone();
            if(done!=null)anim.Completed+=done;
            scale.BeginAnimation(ScaleTransform.ScaleXProperty,anim);scale.BeginAnimation(ScaleTransform.ScaleYProperty,other);
        }
        internal static Point? Place(Rect screen,Point feet,double catSize,List<Rect> occupied)
        {
            for(int ring=0;ring<=8;ring++)
            for(int y=-ring;y<=ring;y++)
            for(int sign=-1;sign<=1;sign+=2)
            {
                double dx=sign*(catSize*93+Edge/2+(ring-Math.Abs(y))*(Edge+6));
                var r=new Rect(Math.Round(feet.X+dx-Edge/2),Math.Round(feet.Y-Edge+6+y*(Edge+6)),Edge,Edge);
                if(!screen.Contains(r))continue;
                if(!occupied.Exists(delegate(Rect other){return other.IntersectsWith(r);}))return r.TopLeft;
            }
            return null;
        }
    }
}
