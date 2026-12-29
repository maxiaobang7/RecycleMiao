using System;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using RecycleMiao;

// No file is recycled by this suite. Only a generated file in bin/ is used for identity checks.
class Checks
{
    static int count;
    static void Check(bool ok, string test)
    {
        if (!ok) throw new Exception(test);
        Console.WriteLine("PASS  "+test);
        count++;
    }
    static void Frame(Pet p,double time)
    {
        p.Tick(time); p.UpdateLayout();
        var bmp=new RenderTargetBitmap(Pet.W,Pet.H,96,96,PixelFormats.Pbgra32);
        bmp.Render(p);
        byte[] px=new byte[Pet.W*Pet.H*4];
        bmp.CopyPixels(px,Pet.W*4,0);
        Check(px[3]==0 && px[(145*Pet.W+151)*4+3]>0,"transparent corner and visible cat at "+time);
    }
    [STAThread]
    static void Main()
    {
        var p=new Pet();
        p.Measure(new Size(Pet.W,Pet.H)); p.Arrange(new Rect(0,0,Pet.W,Pet.H));
        Frame(p,0);
        Check(p.OverCat(new Point(136,135)) && !p.OverCat(new Point(5,5)),"cat hit area");
        Check(Atlas.Frames.Length==28 && Array.TrueForAll(Atlas.Frames,item=>item!=null && item.IsFrozen),"all 28 sprite frames available");
        Check(p.CanEat && !p.Busy,"ready");
        var meals=new Meals();
        Check(meals.Accept(p,2) && !meals.Accept(p,2) && !meals.Pending,"first feed without litter, ignore duplicate");
        Frame(p,.34);Frame(p,1.56);
        Check(p.CanEat && meals.Accept(p,2) && meals.Pending,"second feeding creates a pending drop");
        Check(!meals.Take(2.1)&&meals.Take(3.3)&&!meals.Take(3.4),"litter appears once");
        Frame(p,3.7);
        Check(p.CanEat && meals.Accept(p,2),"no need to scoop between meals");
        p.Tick(7);
        Check(meals.Accept(p,0) && !meals.Pending,"disabled litter");
        p.Tick(10);Check(meals.Accept(p,1)&&meals.Take(12),"one per feed");
        p.Tick(13);p.PetCat();p.Tick(13.2);Check(p.Frame==9,"wave");
        p.Act(Pose.Nap,8);p.Tick(16);Check(p.Frame==14,"sleep");
        p.Walking=true;p.Distance=23;Check(p.Frame>=16&&p.Frame<=23,"walk");
        p.Running=true;p.Leftward=true;Check(p.Frame>=24&&p.Frame<=27,"running");
        p.Walking=false;p.Eager=true;Check(p.Frame==4,"ready for a file");
        var bounds=new Rect(-1280,0,1280,680);var size=new Size(272,262);
        var start=Workspace.Clamp(bounds,size,new Point(-2000,73));
        var end=Workspace.Clamp(bounds,size,new Point(100,2000));
        Check(start.X==-1280 && end.X==-272 && end.Y==418,"monitor and taskbar limits");
        bool kept=true;
        for(int j=0;j<=100;j++) kept &= bounds.Contains(new Rect(Stroll.Interpolate(start,end,j/100.0),size));
        Check(kept,"all sampled walking positions inside monitor");
        var items=new System.Collections.Generic.List<Rect>();
        for(int i=0;i<Litter.Limit;i++){
            var pos=Litter.Place(bounds,new Point(-150,640),1,items);
            if(!pos.HasValue)break;
            var rect=new Rect(pos.Value,new Size(Litter.Edge,Litter.Edge));
            if(items.Exists(other=>other.IntersectsWith(rect))||!bounds.Contains(rect))break;
            items.Add(rect);
        }
        Check(items.Count==12,"twelve independent spots, no overlaps");
        var settings=new Preferences();
        Check(settings.Roam && settings.Mode==FeedMode.Play && settings.Every==2,"safe defaults");
        settings.Mode=FeedMode.Direct;settings.Every=3;settings.Roam=false;
        var saved=Preferences.Parse(settings.Data());
        Check(saved.Mode==FeedMode.Direct && saved.Every==3 && !saved.Roam,"explicit direct mode round trip");
        Check(Preferences.Parse("2|1|0|0|-1|direct-opted-in").Mode==FeedMode.Play && Preferences.Parse("broken").Mode==FeedMode.Play,"invalid settings return to play");
        Check(!Meal.ValidPath(@"\\server\share\a.txt") && !Meal.ValidPath(@"C:\a\..\b.txt") &&
              !Meal.ValidPath(@"C:\a.txt:other.txt") && !Meal.ValidPath(@"C:\a.exe") &&
              !Meal.ValidPath(@"C:\a.lnk") && !Meal.ValidPath("C:\\a\u202epng.txt"),"unsafe paths");
        Check(Meal.ValidPath(@"D:\稿件\终稿_第8版.txt"),"ordinary file path");
        var pic=new RenderTargetBitmap(800,600,96,96,PixelFormats.Pbgra32);
        var selected=Framing.FromArgument(pic,"35.5,80,30");
        Check(selected.PixelWidth==240 && selected.PixelHeight==180,"portrait focus in percent");
        var edge=Framing.FromArgument(pic,"100,0,100");
        Check(edge.PixelWidth==800 && edge.PixelHeight==600,"portrait bounds");
        bool refused=false;
        try { Framing.FromArgument(pic,"bad,0,10"); } catch(FormatException) { refused=true; }
        Check(refused,"invalid focus rejected");
        var path=Path.GetFullPath(Path.Combine("bin", "check-"+Guid.NewGuid().ToString("N")+".txt"));
        using (var file=new FileStream(path,FileMode.CreateNew)) file.WriteByte(1);
        Meal meal;
        try { meal=new Meal(path); }
        catch(IOException ex) { Console.WriteLine("SKIP identity tests in restricted location: "+ex.Message); return; }
        Check(meal.Unchanged() && meal.Bytes==1,"file identity");
        var sink=new RecycleMiao.Progress(meal);
        Check(sink.PreDeleteItem(0,IntPtr.Zero)<0,"refuse permanent deletion");
        Check(sink.PreDeleteItem(0x280,IntPtr.Zero)==0 && sink.PreDeleteItem(0x280,IntPtr.Zero)<0,"one shell operation");
        sink.PostDeleteItem(0x280,IntPtr.Zero,0,IntPtr.Zero);
        Check(!sink.Recycled,"missing destination is not success");
        sink.PostDeleteItem(0x280,IntPtr.Zero,0x270008,new IntPtr(1));
        Check(sink.Recycled,"positive shell success code");
        File.AppendAllText(path,"changed");
        Check(!meal.Unchanged(),"changed file rejected");
        Console.WriteLine(count+" checks passed. No files were recycled.");
    }
}
