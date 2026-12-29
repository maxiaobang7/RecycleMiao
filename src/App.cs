using System;
using System.IO;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using System.Reflection;
using System.Collections.Generic;
using Microsoft.Win32;

[assembly: AssemblyTitle("回收喵 · RecycleMiao")]
[assembly: AssemblyProduct("RecycleMiao")]
[assembly: AssemblyVersion("2.1.0.0")]
[assembly: AssemblyFileVersion("2.1.0.0")]

namespace RecycleMiao
{
    internal sealed class Desktop : Window
    {
        readonly Pet cat=new Pet();
        readonly Stopwatch clock=Stopwatch.StartNew();
        readonly DispatcherTimer timer=new DispatcherTimer();
        bool dialog, moving;
        readonly Stroll stroll=new Stroll();
        readonly Meals meals=new Meals();
        readonly List<Litter> spots=new List<Litter>();
        Preferences prefs;
        Point down, origin;
        double scale=1;
        readonly ContextMenu menu=new ContextMenu();
        readonly MenuItem reset,clear,mode;
        readonly SkinLibrary library;
        string skinId;
        bool skinError;

        [STAThread] static void Main(string[] args)
        {
            // A separate validation process can run while the desktop pet is open.
            if(args.Length>0 && (args[0]=="--preview-skin" || args[0]=="--check-skin"))
            {
                Environment.ExitCode=CheckSkin(args);return;
            }
            bool switching=args.Length>0 && args[0]=="--skin";
            if(switching && args.Length!=2){Environment.ExitCode=1;return;}
            bool first;
            using (var single=new System.Threading.Mutex(true,@"Local\RecycleMiao.Miao.2",out first))
            {
                if (!first) {
                    if(switching)Environment.ExitCode=SkinSwitch.Send(args[1]);
                    else MessageBox.Show("回收喵已经在桌面上啦。右键小猫可以退出。","回收喵");
                    return;
                }
                var app=new Application();
                var desktop=new Desktop();
                if(switching) {
                    int code=desktop.SelectSkin(args[1]);
                    if(code!=0){Environment.ExitCode=code;return;}
                }
                if (args.Length==2 && args[0]=="--portrait") desktop.UseLocalPhoto(args[1],null);
                if (args.Length==4 && args[0]=="--portrait" && args[2]=="--focus") desktop.UseLocalPhoto(args[1],args[3]);
                app.Run(desktop);
            }
        }
        internal static int CheckSkin(string[] args)
        {
            if(args.Length==0 || (args[0]=="--preview-skin" ? args.Length!=3 :
                args[0]!="--check-skin" || args.Length!=2))return 1;
            Atlas skin;
            try {skin=new SkinLibrary().Load(args[1]);}catch{return 2;}
            try {if(args.Length==3)skin.WritePreview(args[2]);}catch{return 3;}
            return 0;
        }
        internal Desktop() : this(new SkinLibrary(),Preferences.Load(),Portrait.Load()) {}
        internal Desktop(SkinLibrary skins,Preferences settings,System.Windows.Media.Imaging.BitmapSource portrait)
        {
            library=skins;
            prefs=settings;
            SourceInitialized+=delegate{
                SkinSwitch.Listen((HwndSource)PresentationSource.FromVisual(this),SelectSkin);
            };
            Title="回收喵";
            WindowStyle=WindowStyle.None; ResizeMode=ResizeMode.NoResize;
            AllowsTransparency=true; Background=Brushes.Transparent; Topmost=true;
            ShowInTaskbar=true; ShowActivated=false; AllowDrop=true;
            Content=cat; Width=Pet.W; Height=Pet.H;
            Rect work=SystemParameters.WorkArea;
            Left=work.Right-Width-12; Top=work.Bottom-Height-6;
            Atlas.Active=library.Restore(out skinId,out skinError);
            cat.Portrait=portrait;
            Apply();
            menu.FontFamily=new FontFamily("Microsoft YaHei UI");menu.FontSize=14;
            mode=Item("设置…",delegate { OpenSettings(); });
            Item("更换整只猫…",delegate { PickSkin(); });
            menu.Items.Add(new Separator());
            Item("喂一张纸条  ·  试玩",delegate { TryPaper(); });
            Item("逗逗猫",delegate { if(cat.CanEat)cat.Act(Pose.Play,1.7); });
            Item("睡个懒觉",delegate { if(cat.CanEat)cat.Act(Pose.Nap,12); });
            clear=Item("一键铲屎",delegate { Sweep(); });
            menu.Items.Add(new Separator());
            Item("选择猫咪照片挂件…",delegate { PickPortrait(); });
            reset=Item("收起照片挂件",delegate { ChangePortrait(null); });
            Item("玩法与注意事项",delegate { Help(); });
            Item("退出回收喵",delegate { Close(); });
            MouseRightButtonUp+=delegate(object sender, MouseButtonEventArgs e) {
                if (dialog || cat.IsMouseCaptured) return;
                stroll.Rest(cat,2);
                reset.IsEnabled=cat.Portrait!=null;
                mode.Header="设置  ·  "+prefs.ModeLabel;
                clear.Header="一键铲屎  ·  "+spots.Count+" 坨";
                clear.IsEnabled=spots.Count>0;
                menu.PlacementTarget=cat;
                menu.Placement=System.Windows.Controls.Primitives.PlacementMode.MousePoint;
                menu.IsOpen=true;
                e.Handled=true;
            };
            cat.MouseLeftButtonDown+=Press;
            cat.MouseMove+=MovePet;
            cat.MouseLeftButtonUp+=Release;
            DragEnter+=Hover; DragOver+=Hover;
            DragLeave+=delegate { cat.Eager=false; };
            Drop+=Receive;
            timer.Tick+=delegate { Animate(); };
            timer.Interval=TimeSpan.FromMilliseconds(40);
            Loaded+=delegate {
                Constrain();timer.Start();
                cat.Say((skinError?"已恢复原版 · ":"")+prefs.ModeLabel+(skinError?"":" · 右键设置"),4.2);
            };
            Closed+=delegate {timer.Stop();menu.IsOpen=false;Sweep();};
        }
        void Animate()
        {
            if(!IsVisible || WindowState==WindowState.Minimized)return;
            cat.Tick(clock.Elapsed.TotalSeconds);
            if(meals.Take(cat.Now)) LeaveLitter();
            bool pause=dialog||menu.IsOpen||cat.IsMouseCaptured||cat.Busy||cat.Eager||cat.Active&&!cat.Walking||
                Workspace.ButtonDown||Workspace.Near(this);
            stroll.Update(this,cat,prefs,pause);
            double ms=cat.Walking?16:cat.Active?30:63;
            if(timer.Interval.TotalMilliseconds!=ms)timer.Interval=TimeSpan.FromMilliseconds(ms);
        }
        void ApplySkin(string id,Atlas loaded)
        {
            library.Remember(id);
            Atlas.Active=loaded;skinId=id;skinError=false;
            cat.InvalidateVisual();cat.PetCat();cat.Say("换好啦！",1.8);
        }
        internal int SelectSkin(string id)
        {
            if(dialog||cat.Busy||cat.Eager||cat.IsMouseCaptured||menu.IsOpen)return SkinSwitch.Unavailable;
            try {
                var next=library.Load(id);
                ApplySkin(id,next);
                stroll.Rest(cat,2);
                return 0;
            } catch(Exception) {return 2;}
        }
        void PickSkin()
        {
            dialog=true;
            try {
                var picker=new Wardrobe(this,library,skinId);
                if(picker.ShowDialog()==true)ApplySkin(picker.Chosen,picker.Preview);
            }
            catch(Exception ex){Warn(SkinLibrary.Problem(ex));}
            finally{dialog=false;stroll.Rest(cat,2);}
        }
        void OpenSettings()
        {
            dialog=true;
            try {
                var panel=new Options(this,prefs);
                if(panel.ShowDialog()==true)
                {
                    if(prefs.Every!=panel.Result.Every)meals.Reset();
                    prefs=panel.Result;Apply();Constrain();
                    cat.Say(prefs.ModeLabel,3.5);
                }
            }
            finally{dialog=false;}
        }
        void Apply()
        {
            var old=scale;scale=prefs.Scale;
            cat.Direct=prefs.Mode==FeedMode.Direct;cat.HoverText=prefs.ModeLabel;
            Width=Pet.W*scale;Height=Pet.H*scale;
            cat.LayoutTransform=new ScaleTransform(scale,scale);
            Left+=Pet.W*(old-scale)/2;Top+=Pet.Foot*(old-scale);
        }
        void LeaveLitter()
        {
            if(spots.Count>=Litter.Limit){cat.Say("便便满啦 · 右键可一键铲屎",2);return;}
            var pos=new List<Rect>();
            foreach(var s in spots)pos.Add(new Rect(s.Left,s.Top,Litter.Edge,Litter.Edge));
            var where=Litter.Place(Workspace.Screen(this),new Point(Left+Width/2,Top+Pet.Foot*scale),scale,pos);
            if(!where.HasValue)return;
            var item=new Litter(this,where.Value,delegate{cat.Cleaned();});
            item.Closed+=delegate{spots.Remove(item);};
            spots.Add(item);item.Show();
        }
        void Sweep()
        {
            foreach(var s in spots.ToArray())if(s.IsLoaded)s.Close();
            spots.Clear();cat.Cleaned();
        }
        MenuItem Item(string label, RoutedEventHandler click)
        {
            var m=new MenuItem { Header=label, Padding=new Thickness(9,7,12,7) };
            m.Click+=click; menu.Items.Add(m); return m;
        }
        void Constrain()
        {
            var pos=Workspace.Clamp(Workspace.Screen(this),new Size(Width,Height),new Point(Left,Top));
            Left=pos.X;Top=pos.Y;
        }
        void Press(object sender, MouseButtonEventArgs e)
        {
            if (dialog) return;
            var p=e.GetPosition(cat);
            stroll.Rest(cat,2);
            if (!cat.OverCat(p)) return;
            down=cat.PointToScreen(p);
            origin=new Point(Left,Top);
            moving=false;
            cat.CaptureMouse(); e.Handled=true;
        }
        void MovePet(object sender, MouseEventArgs e)
        {
            var p=e.GetPosition(cat);
            cat.Cursor=cat.OverCat(p) ? Cursors.SizeAll : Cursors.Arrow;
            if (!cat.IsMouseCaptured) return;
            if (e.LeftButton!=MouseButtonState.Pressed) { cat.ReleaseMouseCapture(); return; }
            Vector delta=PresentationSource.FromVisual(this).CompositionTarget.TransformFromDevice.Transform(cat.PointToScreen(p)-down);
            if (delta.Length>4) moving=true;
            if (moving) { Left=origin.X+delta.X; Top=origin.Y+delta.Y; }
        }
        void Release(object sender, MouseButtonEventArgs e)
        {
            if (!cat.IsMouseCaptured) return;
            cat.ReleaseMouseCapture();
            if (moving) Constrain(); else cat.PetCat();
        }
        void TryPaper()
        {
            if(!meals.Accept(cat,prefs.Every)) cat.Say("等我咽下去喵",1);
        }
        static string SingleFile(DragEventArgs e)
        {
            if ((e.AllowedEffects & DragDropEffects.Copy)==0 || !e.Data.GetDataPresent(DataFormats.FileDrop,false)) return null;
            var files=e.Data.GetData(DataFormats.FileDrop,false) as string[];
            return files!=null && files.Length==1 ? files[0] : null;
        }
        void Hover(object sender,DragEventArgs e)
        {
            e.Handled=true; e.Effects=DragDropEffects.None; cat.Eager=false;
            if (dialog || !cat.OverCat(e.GetPosition(cat))) return;
            if (!cat.CanEat) { cat.Say("等我咽下去喵",1); return; }
            try {
                if (SingleFile(e)==null) { cat.Say("一次只接一个文件",1.3); return; }
                cat.Eager=true; e.Effects=DragDropEffects.Copy;
            } catch { cat.Say("请从文件资源管理器拖入",2); }
        }
        void Receive(object sender, DragEventArgs e)
        {
            e.Handled=true; e.Effects=DragDropEffects.None; cat.Eager=false;
            if (dialog || !cat.CanEat || !cat.OverCat(e.GetPosition(cat))) return;
            try
            {
                string file=SingleFile(e);
                if (file==null) return;
                // Never return Move. Let the OLE drag finish before opening a modal dialog.
                e.Effects=DragDropEffects.Copy;
                if (prefs.Mode==FeedMode.Play) { TryPaper(); cat.Say("试玩 · 文件还在原位",1.5); return; }
                dialog=true;
                Dispatcher.BeginInvoke(new Action(delegate { ConfirmAndFeed(file); }));
            }
            catch { dialog=false; cat.Say("没有接到这份文件",2); }
        }
        void ConfirmAndFeed(string path)
        {
            try
            {
                var meal=new Meal(path);
                if (prefs.Mode==FeedMode.Play || !cat.CanEat || (prefs.Mode==FeedMode.Confirm && !Confirm.Ask(this,meal))) { cat.Say("没吃，留着吧",2); return; }
                if (Bin.Recycle(meal,new WindowInteropHelper(this).Handle)) {
                    meals.Accept(cat,prefs.Every); cat.Say("已移入系统回收站",1.5);
                } else Warn("没有确认回收成功。请先检查原位置和回收站，别重复操作。");
            }
            catch (IOException ex) { Warn(ex.Message); }
            catch { Warn("无法确认回收结果。请检查原位置和回收站。"); }
            finally { dialog=false; }
        }
        void Warn(string message) { MessageBox.Show(this,message,"回收喵",MessageBoxButton.OK,MessageBoxImage.Information); }
        // Optional one-run photo. No command-line option can enable recycling or feed a file.
        internal void UseLocalPhoto(string path,string focus)
        {
            try {
                if (path.Length < 4 || path[1]!=':' || path[2]!='\\' || path.IndexOf(':',2)>=0 ||
                    new DriveInfo(path.Substring(0,3)).DriveType!=DriveType.Fixed ||
                    (File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0) throw new IOException();
                var image=Portrait.Decode(path);
                cat.Portrait=focus==null ? image : Framing.FromArgument(image,focus);
            }
            catch { Loaded+=delegate { cat.Say("头像没读到 · 右键重新选择",6); }; }
        }
        void PickPortrait()
        {
            dialog=true;
            try {
                var picker=new OpenFileDialog { Filter="猫咪图片|*.png;*.jpg;*.jpeg",Title="选择猫咪照片，下一步可调整取景（仅本机）" };
                if (picker.ShowDialog(this)==true) ChangePortrait(picker.FileName);
            }
            finally { dialog=false; }
        }
        void ChangePortrait(string path)
        {
            try {
                var photo=path==null?null:Portrait.Decode(path);
                if (photo!=null)
                {
                    var frame=new Framing(this,photo);
                    if (frame.ShowDialog()!=true) return;
                    photo=frame.View();
                }
                Portrait.Save(photo); cat.Portrait=photo; cat.PetCat(); cat.Say("喵，我回来啦",2);
            } catch { Warn("换装失败，请使用本地 PNG 或 JPG 正脸照，大小不超过 12 MB，并检查缓存目录是否可写。"); }
        }
        void Help()
        {
            Warn("左键摸头，按住拖动。右键第一项进入设置。鼠标靠近或按住鼠标时小猫会停下散步。\n\n右键「更换整只猫」可试穿皮肤。换猫请用皮肤目录，别把照片拖到小猫身上。\n\n试玩不会移动文件。真回收仅限本地固定 NTFS 磁盘上单个 20 MB 内的普通文档或图片。选「直接移入回收站」会跳过程序确认，重启仍有效。如果 Windows 提示永久删除，请取消。还原请到系统回收站，不要用重要文件测试。\n\n便便最多保留 12 坨，不影响继续投喂。点击单独铲掉，或右键一键铲屎。清理和退出只移除桌面动画。");
        }
    }

    internal sealed class Confirm : Window
    {
        internal static bool Ask(Window owner,Meal meal) { return new Confirm(owner,meal).ShowDialog()==true; }
        Confirm(Window owner, Meal meal)
        {
            Owner=owner; Title="回收喵  ·  真回收"; WindowStartupLocation=WindowStartupLocation.CenterScreen;
            Topmost=true; ShowInTaskbar=false; ResizeMode=ResizeMode.NoResize; Background=Brushes.White;
            Width=446; SizeToContent=SizeToContent.Height; FontFamily=new FontFamily("Microsoft YaHei UI");
            var box=new StackPanel { Margin=new Thickness(24,20,24,22) };
            Content=box;
            box.Children.Add(Line("确定移入 Windows 回收站？",21,true));
            box.Children.Add(Line(Path.GetFileName(meal.FullPath),16,true));
            box.Children.Add(Line(meal.FullPath+"   ·   "+meal.Bytes.ToString("N0")+" 字节",13,false));
            box.Children.Add(Line("若系统提示永久删除，请取消。铲屎只清理动画。",14,false));
            var row=new StackPanel { Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right, Margin=new Thickness(0,10,0,0) };
            var cancel=new Button { Content="取消", IsDefault=true, IsCancel=true, MinWidth=86, Height=36 };
            var yes=new Button { Content="移入回收站", MinWidth=120, Height=36, Margin=new Thickness(10,0,0,0) };
            cancel.Click+=delegate { DialogResult=false; }; yes.Click+=delegate { DialogResult=true; };
            row.Children.Add(cancel); row.Children.Add(yes); box.Children.Add(row);
            Loaded+=delegate { cancel.Focus(); };
        }
        TextBlock Line(string t,int size,bool bold)
        {
            return new TextBlock { Text=t, TextWrapping=TextWrapping.Wrap,FontSize=size, Foreground=Brushes.Black,
                FontWeight=bold ? FontWeights.Bold : FontWeights.Normal, Margin=new Thickness(0,0,0,12) };
        }
    }
}
