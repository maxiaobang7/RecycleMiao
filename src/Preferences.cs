using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace RecycleMiao
{
    internal enum FeedMode { Play, Confirm, Direct }
    internal sealed class Preferences
    {
        internal FeedMode Mode;
        internal bool Roam=true;
        internal int Size=1,Speed=1,Every=2;
        internal double Scale { get { return Size==0?.73:Size==1?1:1.32; } }
        static readonly string Folder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"RecycleMiao");
        static readonly string PathName=Path.Combine(Folder,"options-v2.txt");
        internal static Preferences Load()
        {
            try {return Parse(File.ReadAllText(PathName));} catch { return new Preferences(); }
        }
        internal static Preferences Parse(string data)
        {
            var p=new Preferences();
            string[] v=data.Split('|');
            int s,b,e;
            if(v.Length!=6 || v[0]!="2" || (v[1]!="0"&&v[1]!="1") ||
                !Int32.TryParse(v[2],out s)||s<0||s>2||!Int32.TryParse(v[3],out b)||b<0||b>2||
                !Int32.TryParse(v[4],out e)||e<0||e>3)return p;
            p.Roam=v[1]=="1";p.Size=s;p.Speed=b;p.Every=e;
            if(v[5]=="confirm")p.Mode=FeedMode.Confirm;
            if(v[5]=="direct-opted-in")p.Mode=FeedMode.Direct;
            return p;
        }
        internal string Data()
        {
            return "2|"+(Roam?"1":"0")+"|"+Size+"|"+Speed+"|"+Every+"|"+
                (Mode==FeedMode.Direct?"direct-opted-in":Mode==FeedMode.Confirm?"confirm":"play");
        }
        internal void Save()
        {
            Directory.CreateDirectory(Folder);
            File.WriteAllText(PathName,Data());
        }
        internal string ModeLabel {get{return Mode==FeedMode.Play?"试玩 · 文件留在原位":Mode==FeedMode.Confirm?"回收 · 每次确认":"直接回收 · 松手生效";}}
    }

    internal sealed class Options : Window
    {
        readonly CheckBox roam;
        readonly ComboBox size, speed, frequency;
        readonly RadioButton play, ask, direct;
        internal readonly Preferences Result=new Preferences();
        static Brush B(string c) {return (Brush)new BrushConverter().ConvertFromString(c);}
        static TextBlock T(string t,int n,bool bold=false)
        {
            return new TextBlock {Text=t,FontSize=n,FontWeight=bold?FontWeights.Bold:FontWeights.Normal,TextWrapping=TextWrapping.Wrap,
                Foreground=B(bold?"#253C36":"#52635D"),VerticalAlignment=VerticalAlignment.Center};
        }
        static StackPanel Card(StackPanel outer)
        {
            var stack=new StackPanel();
            outer.Children.Add(new Border{Background=Brushes.White,CornerRadius=new CornerRadius(16),Padding=new Thickness(18,15,18,15),
                Margin=new Thickness(0,0,0,12),Child=stack});
            return stack;
        }
        static RadioButton Radio(StackPanel outer,string title,bool value)
        {
            var b=new RadioButton{Content=title,IsChecked=value,FontSize=14,VerticalContentAlignment=VerticalAlignment.Center,
                Padding=new Thickness(5,0,0,0),Margin=new Thickness(0,10,0,0)};
            outer.Children.Add(b);return b;
        }
        static ComboBox Choices(StackPanel outer,string label,int value,params string[] choices)
        {
            var row=new DockPanel {Margin=new Thickness(0,9,0,0)};
            var c=new ComboBox{ItemsSource=choices,SelectedIndex=value,Width=175,Height=30,VerticalContentAlignment=VerticalAlignment.Center};
            DockPanel.SetDock(c,Dock.Right);row.Children.Add(c);row.Children.Add(T(label,14));outer.Children.Add(row);return c;
        }
        internal Options(Window owner,Preferences current)
        {
            Owner=owner; Title="回收喵 · 设置";Topmost=true;ShowInTaskbar=false;
            WindowStartupLocation=WindowStartupLocation.CenterScreen;ResizeMode=ResizeMode.NoResize;
            SizeToContent=SizeToContent.Height;MaxHeight=SystemParameters.WorkArea.Height-12;Width=436;
            Background=B("#F2F4EF");Foreground=B("#283A36");FontFamily=new FontFamily("Microsoft YaHei UI");FontSize=14;
            var wrapper=new StackPanel{Margin=new Thickness(20,14,20,18)};
            Content=new ScrollViewer{VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Content=wrapper};
            var title=new DockPanel{Margin=new Thickness(4,0,0,10)};
            var logo=new Image{Source=Atlas.Frames[9],Width=68,Height=68};
            DockPanel.SetDock(logo,Dock.Right);title.Children.Add(logo);
            title.Children.Add(T("回收喵的日常",23,true));wrapper.Children.Add(title);
            var activity=Card(wrapper);
            roam=new CheckBox{Content="允许小猫在桌面散步",IsChecked=current.Roam,VerticalContentAlignment=VerticalAlignment.Center,
                FontWeight=FontWeights.Bold,Padding=new Thickness(5,0,0,0)};
            activity.Children.Add(roam);
            speed=Choices(activity,"散步速度",current.Speed,"慢悠悠","正常","活泼");
            size=Choices(activity,"小猫大小",current.Size,"小号","中号","大号");
            frequency=Choices(activity,"便便频率",current.Every,"不留便便","每喂 1 次","每喂 2 次","每喂 3 次");
            var food=Card(wrapper);
            food.Children.Add(T("拖进来的文件怎么处理？",16,true));
            play=Radio(food,"试玩，原文件留在原位",current.Mode==FeedMode.Play);
            ask=Radio(food,"每次确认后移入回收站",current.Mode==FeedMode.Confirm);
            direct=Radio(food,"直接移入回收站，跳过应用确认",current.Mode==FeedMode.Direct);
            var warning=T("设置会保留到下次启动。直接回收会移动真实文件，若系统提示永久删除，请取消。建议先用无用副本测试。",12);
            warning.Margin=new Thickness(0,12,0,0);warning.Foreground=B("#945832");food.Children.Add(warning);
            var actions=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right};
            var cancel=new Button{Content="取消",IsCancel=true,Width=90,Height=36,Background=Brushes.White,BorderBrush=B("#CDDBD5")};
            var save=new Button{Content="保存设置",Width=134,Height=36,Margin=new Thickness(12,0,0,0),Background=B("#216E58"),
                BorderThickness=new Thickness(0),Foreground=Brushes.White,FontWeight=FontWeights.Bold};
            actions.Children.Add(cancel); actions.Children.Add(save);wrapper.Children.Add(actions);
            save.Click+=delegate {
                Result.Mode=direct.IsChecked==true?FeedMode.Direct:ask.IsChecked==true?FeedMode.Confirm:FeedMode.Play;
                if(Result.Mode==FeedMode.Direct && current.Mode!=FeedMode.Direct &&
                    MessageBox.Show(this,"以后把符合条件的文件松手拖到猫身上，就会直接移入系统回收站。此设置重启后仍有效。确认开启？",
                       "开启直接回收",MessageBoxButton.YesNo,MessageBoxImage.Warning,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
                Result.Roam=roam.IsChecked==true; Result.Size=size.SelectedIndex;Result.Speed=speed.SelectedIndex;Result.Every=frequency.SelectedIndex;
                try {Result.Save();}
                catch {MessageBox.Show(this,"设置保存失败，原选项保持不变。请检查本机应用数据目录。");return;}
                DialogResult=true;
            };
        }
    }
}
