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
using Microsoft.Win32;

[assembly: AssemblyTitle("回收喵 · RecycleMiao")]
[assembly: AssemblyProduct("RecycleMiao")]
[assembly: AssemblyVersion("1.1.0.0")]
[assembly: AssemblyFileVersion("1.1.0.0")]

namespace RecycleMiao
{
    internal sealed class Desktop : Window
    {
        readonly Pet cat=new Pet();
        readonly Stopwatch clock=Stopwatch.StartNew();
        readonly DispatcherTimer timer=new DispatcherTimer();
        bool live, dialog, moving;
        Point down, origin;
        double scale=1;
        readonly ContextMenu menu=new ContextMenu();
        readonly MenuItem toggle, reset;

        [STAThread] static void Main(string[] args)
        {
            bool first;
            using (var single=new System.Threading.Mutex(true,@"Local\RecycleMiao.Miao.1",out first))
            {
                if (!first) { MessageBox.Show("回收喵已经在桌面上啦。右键小猫可以退出。","回收喵"); return; }
                var app=new Application();
                var desktop=new Desktop();
                if (args.Length==2 && args[0]=="--portrait") desktop.UseLocalPhoto(args[1],null);
                if (args.Length==4 && args[0]=="--portrait" && args[2]=="--focus") desktop.UseLocalPhoto(args[1],args[3]);
                app.Run(desktop);
            }
        }
        internal Desktop()
        {
            Title="回收喵";
            WindowStyle=WindowStyle.None; ResizeMode=ResizeMode.NoResize;
            AllowsTransparency=true; Background=Brushes.Transparent; Topmost=true;
            ShowInTaskbar=true; ShowActivated=false; AllowDrop=true;
            Content=cat; Width=Pet.W; Height=Pet.H;
            Rect work=SystemParameters.WorkArea;
            Left=work.Right-Width-12; Top=work.Bottom-Height-6;
            cat.Portrait=Portrait.Load();
            menu.FontFamily=new FontFamily("Microsoft YaHei UI"); menu.FontSize=14;
            Item("喂一张小纸条  ·  试玩",delegate { TryPaper(); });
            toggle=Item("真回收  ·  每次确认",delegate {
                live=!live;
                toggle.IsChecked=live;
                cat.Say(live?"真回收已开 · 每次确认":"试玩中 · 不动文件",4);
            });
            menu.Items.Add(new Separator());
            Item("换成我家猫的头像…",delegate { PickPortrait(); });
            reset=Item("换回小橘猫",delegate { ChangePortrait(null); });
            Item("调整大小  ·  小 / 中 / 大",delegate { ResizeCat(); });
            menu.Items.Add(new Separator());
            Item("玩法与注意事项",delegate { Help(); });
            Item("退出回收喵",delegate { Close(); });
            MouseRightButtonUp+=delegate(object sender, MouseButtonEventArgs e) {
                if (dialog || cat.IsMouseCaptured) return;
                reset.IsEnabled=cat.Portrait!=null;
                toggle.IsChecked=live;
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
            timer.Tick+=delegate {
                cat.Tick(clock.Elapsed.TotalSeconds);
                var interval=TimeSpan.FromMilliseconds(cat.Busy || cat.Eager || cat.Now-cat.PettedAt<1 || cat.Now-cat.CleanedAt<1 ? 33 : 75);
                if (timer.Interval!=interval) timer.Interval=interval;
            };
            timer.Interval=TimeSpan.FromMilliseconds(50);
            Loaded+=delegate { timer.Start(); cat.Say("试玩中 · 右键小猫看玩法",6); };
            Closed+=delegate { timer.Stop(); menu.IsOpen=false; };
        }
        MenuItem Item(string label, RoutedEventHandler click)
        {
            var m=new MenuItem { Header=label, Padding=new Thickness(9,7,12,7) };
            m.Click+=click; menu.Items.Add(m); return m;
        }
        void ResizeCat()
        {
            double old=scale;
            scale=scale==1 ? 1.35 : scale>1 ? .72 : 1;
            Width=Pet.W*scale; Height=Pet.H*scale;
            cat.LayoutTransform=new ScaleTransform(scale,scale);
            Left+=Pet.W*(old-scale)/2; Top+=Pet.H*(old-scale);
            Constrain();
        }
        void Constrain()
        {
            double left=SystemParameters.VirtualScreenLeft, top=SystemParameters.VirtualScreenTop;
            Left=Math.Max(left,Math.Min(Left,left+SystemParameters.VirtualScreenWidth-Width));
            Top=Math.Max(top,Math.Min(Top,top+SystemParameters.VirtualScreenHeight-Height));
        }
        void Press(object sender, MouseButtonEventArgs e)
        {
            if (dialog) return;
            var p=e.GetPosition(cat);
            if (cat.OverLitter(p)) { cat.Scoop(); e.Handled=true; return; }
            if (!cat.OverCat(p)) return;
            down=cat.PointToScreen(p);
            origin=new Point(Left,Top);
            moving=false;
            cat.CaptureMouse(); e.Handled=true;
        }
        void MovePet(object sender, MouseEventArgs e)
        {
            var p=e.GetPosition(cat);
            cat.Cursor=cat.OverLitter(p) ? Cursors.Hand : cat.OverCat(p) ? Cursors.SizeAll : Cursors.Arrow;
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
            if (!cat.Feed()) cat.Say(cat.Full?"先帮我铲一下吧":"等一下喵",2);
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
            if (!cat.CanEat) { cat.Say("先帮我铲一下吧",1.3); return; }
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
                if (!live) { cat.Feed(); cat.Say("试玩 · 文件还在原位",2.25); return; }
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
                if (!live || !cat.CanEat || !Confirm.Ask(this,meal)) { cat.Say("没吃，留着吧",2); return; }
                if (Bin.Recycle(meal,new WindowInteropHelper(this).Handle)) {
                    cat.Feed(); cat.Say("已移入系统回收站",2.3);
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
            Warn("左键摸头，按住拖动。右键可喂纸条、换头像、退出。\n\n默认试玩，拖文件只看动画。开启「真回收」后，把一份普通文档或图片拖到猫脸上，核对路径并确认。仅限本地固定 NTFS 磁盘，最大 20 MB。请用无关紧要的副本先试。若系统提示永久删除，请取消。\n\n点击便便只清理动画。还原文件请打开 Windows 回收站。回收站不是备份。重启后回到试玩模式。");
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
