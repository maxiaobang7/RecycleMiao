using System;
using System.IO;
using System.Diagnostics;
using System.Windows.Threading;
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
    static void Reject(Action action,string name)
    {
        try {action();}
        catch(IOException){Check(true,name);return;}
        catch(InvalidDataException){Check(true,name);return;}
        throw new Exception("expected failure: "+name);
    }
    static byte[] Pixels(BitmapSource img)
    {
        var raw=new byte[img.PixelWidth*img.PixelHeight*4];
        img.CopyPixels(raw,img.PixelWidth*4,0);return raw;
    }
    static void Skins()
    {
        var root=Path.GetFullPath("bin/skin-test-"+Guid.NewGuid().ToString("N"));
        var lib=new SkinLibrary(Path.Combine(root,"skins"),Path.Combine(root,"selected.txt"));
        string id;bool error;
        Check(lib.Restore(out id,out error)==Atlas.Original&&!error&&id=="default","skin default, no state");
        Check(lib.Names().Count==1,"missing skin folder");
        lib.EnsureFolder();
        foreach(string s in new[]{"..",@"..\escape","x/y","D:secret","a:b","dir.","\u202eexe"})
            if(SkinLibrary.ValidName(s))throw new Exception("bad skin identifier");
        Reject(delegate{lib.Load(@"..\escape");},"reject paths outside local skins");
        string mine=Path.Combine(lib.Root,"我家的猫");
        Directory.CreateDirectory(mine);
        string recipe=Path.Combine(mine,"skin.json");
        Reject(delegate{lib.Load("我家的猫");},"reject empty skin folder");
        File.WriteAllText(recipe,"{broken");
        Reject(delegate{lib.Load("我家的猫");},"reject broken JSON");
        File.WriteAllText(recipe,"{\"fur\":\"orange\"}");
        Reject(delegate{lib.Load("我家的猫");},"reject invalid colour");
        File.WriteAllText(recipe,"{\"pattern\":\"other\",\"fur\":\"#FAFAFA\"}");
        Reject(delegate{lib.Load("我家的猫");},"reject invalid pattern");
        File.WriteAllText(recipe,"{\"pattern\":\"solid\",\"fur\":\"#938597\"}",System.Text.Encoding.UTF8);
        var user=lib.Load("我家的猫");
        Check(lib.Names().Contains("我家的猫")&&user.Images.Length==28,"UTF-8 BOM recipe and Chinese folder");
        var prior=Atlas.Active;
        foreach(var folder in new[]{"Silver","Cocoa","Tuxedo"})
        {
            // Use release examples, not edited personal copies in bin/skins.
            var kit=new SkinLibrary("examples",Path.Combine(root,"example.txt"));
            Atlas skin=kit.Load(folder);
            for(int j=0;j<28;j++)
            {
                var before=Pixels(Atlas.Original.Images[j]);var after=Pixels(skin.Images[j]);
                int changed=0;
                for(int k=0;k<before.Length;k+=4)
                {
                    if(before[k+3]!=after[k+3])throw new Exception("transparency changed");
                    if(before[k]!=after[k])changed++;
                }
                if(changed<500)throw new Exception("unchanged frame "+j);
            }
            Check(true,folder+" changes all frames and preserves alpha");
        }
        Check(Atlas.Active==prior,"preview leaves live skin untouched");
        var preview=Path.Combine(root,"look.png");
        user.WritePreview(preview);
        Check(File.Exists(preview)&&new FileInfo(preview).Length>1024,"contact sheet exported");
        Reject(delegate{user.WritePreview(preview);},"never overwrite existing preview");
        lib.Remember("我家的猫");
        var loaded=lib.Restore(out id,out error);
        Check(!error&&id=="我家的猫"&&loaded!=Atlas.Original,"restore persisted skin");
        var a=Path.Combine(mine,"mochi.png");var b=Path.Combine(mine,"stride.png");
        File.Copy("art/mochi.png",a);
        Reject(delegate{lib.Load("我家的猫");},"reject partial sheets instead of mixing frames");
        File.Copy("art/mochi.png",b);
        Reject(delegate{lib.Load("我家的猫");},"reject wrong sheet dimensions");
        Check(lib.Restore(out id,out error)==Atlas.Original&&error&&id=="default","invalid stored skin safely falls back");
        File.Copy("art/stride.png",b,true);
        var external=lib.Load("我家的猫");
        Check(external.Images[27].IsFrozen && external.Images.Length==28,"external pair takes precedence");
        using(var exclusive=new FileStream(a,FileMode.Open,FileAccess.ReadWrite,FileShare.None))
            Check(exclusive.Length>0,"skin files released for editing");
        var blank=new RenderTargetBitmap(1254,1254,96,96,PixelFormats.Pbgra32);
        var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(blank));
        using(var file=File.Create(a))encoder.Save(file);
        Reject(delegate{lib.Load("我家的猫");},"reject empty transparent cells");
        Check(Desktop.CheckSkin(new[]{"--check-skin","default"})==0 &&
              Desktop.CheckSkin(new[]{"--check-skin","../bad"})==2,"non-interactive validation codes");
        LiveSwitch(lib);
    }
    static int Request(string id)
    {
        using(var self=Process.GetCurrentProcess())
        using(var child=Process.Start(new ProcessStartInfo(self.MainModule.FileName,"--request "+id)
              {UseShellExecute=false,CreateNoWindow=true,WindowStyle=ProcessWindowStyle.Hidden}))
        {
            var frame=new DispatcherFrame();
            var clock=Stopwatch.StartNew();
            var timer=new DispatcherTimer {Interval=TimeSpan.FromMilliseconds(20)};
            timer.Tick+=delegate{if(child.HasExited||clock.ElapsedMilliseconds>9000)frame.Continue=false;};
            timer.Start();Dispatcher.PushFrame(frame);timer.Stop();
            return child.HasExited?child.ExitCode:-1;
        }
    }
    static void LiveSwitch(SkinLibrary lib)
    {
        var before=Atlas.Active;
        lib.Remember("default");
        string path=Path.Combine(lib.Root,"蓝莓");
        Directory.CreateDirectory(path);
        File.Copy("examples/Silver/skin.json",Path.Combine(path,"skin.json"));
        var pet=new Desktop(lib,new Preferences{Roam=false},null)
            {Opacity=0,AllowDrop=false,IsHitTestVisible=false,Topmost=false,ShowActivated=false};
        try {
            pet.Show();
            int ret=Request("蓝莓");
            string selected;bool failed;
            lib.Restore(out selected,out failed);
            Check(ret==0 && !failed && selected=="蓝莓" && Atlas.Active!=Atlas.Original,"switch live from second process");
            var good=Atlas.Active;
            Check(Request("missing")==2 && Atlas.Active==good,"invalid live request preserves cat");
            var petView=(Pet)pet.Content;
            petView.Eager=true;
            Check(Request("default")==SkinSwitch.Unavailable && Atlas.Active==good,"do not switch during drag");
            petView.Eager=false;
            Check(Request("default")==0 && Atlas.Active==Atlas.Original,"restore original while running");
        } finally {pet.Close();Atlas.Active=before;}
    }
    [STAThread]
    static void Main(string[] args)
    {
        if(args.Length==2 && args[0]=="--request"){Environment.ExitCode=SkinSwitch.Send(args[1]);return;}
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
        Skins();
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
