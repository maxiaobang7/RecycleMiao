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
        Check(!p.CanScoop && !p.Scoop() && p.OverCat(new Point(151,125)), "idle");
        Check(p.Feed() && !p.Feed() && !p.Scoop(),"one meal per cycle");
        Frame(p,.36); Frame(p,1.65); Frame(p,2.5);
        Check(p.OverLitter(new Point(238,219)) && !p.OverLitter(new Point(100,130)), "litter hit box");
        Check(p.Scoop() && !p.Scoop() && !p.Feed(),"clean once and wait for animation");
        Frame(p,3.2);
        Check(p.CanEat && !p.CanScoop && p.Shift==0,"ready for next meal");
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
