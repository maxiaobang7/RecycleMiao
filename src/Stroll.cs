using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace RecycleMiao
{
    internal static class Workspace
    {
        [StructLayout(LayoutKind.Sequential)]
        struct XY { public int X,Y; }
        [StructLayout(LayoutKind.Sequential)]
        struct Box {public int L,T,R,B;}
        [StructLayout(LayoutKind.Sequential)]
        struct Monitor {public int Size;public Box Whole,Work;public int Flags;}
        [DllImport("user32.dll")] static extern IntPtr MonitorFromWindow(IntPtr handle,uint flags);
        [DllImport("user32.dll")] static extern bool GetMonitorInfo(IntPtr handle,ref Monitor m);
        [DllImport("user32.dll")] static extern bool GetCursorPos(out XY p);
        [DllImport("user32.dll")] static extern short GetAsyncKeyState(int key);
        internal static bool ButtonDown {get{return GetAsyncKeyState(1)<0 || GetAsyncKeyState(2)<0;}}
        internal static Rect Screen(Window win)
        {
            var src=PresentationSource.FromVisual(win);
            if(src==null)return SystemParameters.WorkArea;
            var m=new Monitor {Size=Marshal.SizeOf(typeof(Monitor))};
            if(!GetMonitorInfo(MonitorFromWindow(new WindowInteropHelper(win).Handle,2),ref m))return SystemParameters.WorkArea;
            var matrix=src.CompositionTarget.TransformFromDevice;
            return new Rect(matrix.Transform(new Point(m.Work.L,m.Work.T)),matrix.Transform(new Point(m.Work.R,m.Work.B)));
        }
        internal static bool Near(Window w)
        {
            XY p;
            if(!GetCursorPos(out p))return false;
            Point q=w.PointFromScreen(new Point(p.X,p.Y));
            return q.X>=-12 && q.Y>=-12 && q.X<=w.Width+12 && q.Y<=w.Height+12;
        }
        internal static Point Clamp(Rect area,Size box,Point p)
        {
            return new Point(Math.Max(area.Left,Math.Min(area.Right-box.Width,p.X)),
                Math.Max(area.Top,Math.Min(area.Bottom-box.Height,p.Y)));
        }
    }

    // Travel by elapsed time, with a soft start/stop. Paw cadence depends on actual distance.
    internal sealed class Stroll
    {
        readonly Random random=new Random();
        Point start,target;
        double since,duration,next=4.5;
        bool walking;
        int action;
        internal void Rest(Pet cat,double seconds)
        {
            walking=false;cat.Walking=false;next=cat.Now+seconds;
        }
        internal static Point Interpolate(Point a,Point b,double u)
        {
            u=Math.Max(0,Math.Min(1,u));
            const double ramp=.12;
            double t=u<ramp?u*u/(2*ramp):u>1-ramp?1-ramp-(1-u)*(1-u)/(2*ramp):u-ramp/2;
            return a+(b-a)*(t/(1-ramp));
        }
        internal void Update(Desktop host,Pet cat,Preferences prefs,bool pause)
        {
            if(pause){Rest(cat,1.25);return;}
            double now=cat.Now;
            if(walking)
            {
                double u=(now-since)/duration;
                Point p=Interpolate(start,target,u);
                cat.Distance=(p-start).Length/prefs.Scale;
                host.Left=Math.Round(p.X);host.Top=Math.Round(p.Y);
                if(u>=1){Rest(cat,2+random.NextDouble()*3);cat.Act(Pose.Curious,1.3);}
                return;
            }
            if(now<next)return;
            if(!prefs.Roam || action++%2==1)
            {
                var acts=new[]{Pose.Curious,Pose.Wave,Pose.Wash,Pose.Stretch,Pose.Nap,Pose.Play};
                var lengths=new[]{1.9,1.1,2.8,2.1,8.4,1.6};
                int i=random.Next(acts.Length);
                cat.Act(acts[i],lengths[i]); next=now+lengths[i]+1.7+random.NextDouble()*2.5;
                return;
            }
            start=new Point(host.Left,host.Top);
            Rect screen=Workspace.Screen(host);
            double dx=random.Next(235,605)*prefs.Scale,dy=random.Next(-152,153)*prefs.Scale;
            int direction=random.Next(2)==0?1:-1;
            var box=new Size(host.Width,host.Height);
            target=Workspace.Clamp(screen,box,start+new Vector(dx*direction,dy));
            if(Math.Abs(target.X-start.X)<145)
                target=Workspace.Clamp(screen,box,start+new Vector(-dx*direction,dy));
            cat.Running=prefs.Speed==2 || (prefs.Speed==1 && random.Next(4)==0);
            double speed=prefs.Speed==0?72:cat.Running?265:118;
            duration=Math.Max(.75,(target-start).Length/(speed*prefs.Scale));
            since=now;cat.Leftward=target.X<start.X;cat.Walking=walking=true;cat.Distance=0;
        }
    }
}
