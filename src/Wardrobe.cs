using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace RecycleMiao
{
    internal sealed class Wardrobe : Window
    {
        readonly SkinLibrary library;
        readonly string initial;
        readonly ComboBox list=new ComboBox();
        readonly Image sprite=new Image {Width=260,Height=214,Stretch=Stretch.Uniform};
        readonly TextBlock status=Text("",12);
        readonly Button apply;
        readonly Button[] poses=new Button[4];
        readonly Stopwatch clock=new Stopwatch();
        readonly DispatcherTimer timer=new DispatcherTimer {Interval=TimeSpan.FromMilliseconds(70)};
        int action;
        bool refresh;
        internal Atlas Preview {get;private set;}
        internal string Chosen {get;private set;}
        static readonly Brush Green=ColorOf("#176351"),Muted=ColorOf("#50665F"),Pale=ColorOf("#E3EFE9");
        static Brush ColorOf(string color)
        {
            var b=(Brush)new BrushConverter().ConvertFromString(color);b.Freeze();return b;
        }
        static TextBlock Text(string text,int size,bool bold=false)
        {
            return new TextBlock {Text=text,FontSize=size,FontWeight=bold?FontWeights.Bold:FontWeights.Normal,
                TextWrapping=TextWrapping.Wrap,Foreground=bold?Green:Muted};
        }
        static Button ButtonOf(string label,double w,bool primary=false)
        {
            var button=new Button{Content=label,Padding=new Thickness(5,4,5,4),Width=w,
                Height=primary?40:34,Cursor=Cursors.Hand,Background=primary?Green:Brushes.White,
                FontWeight=primary?FontWeights.Bold:FontWeights.Normal,FontSize=14,Foreground=primary?Brushes.White:Green};
            var edge=new FrameworkElementFactory(typeof(Border));
            edge.SetValue(Border.CornerRadiusProperty,new CornerRadius(10));
            edge.SetBinding(Border.BackgroundProperty,new System.Windows.Data.Binding("Background"){RelativeSource=System.Windows.Data.RelativeSource.TemplatedParent});
            var title=new FrameworkElementFactory(typeof(ContentPresenter));
            title.SetValue(VerticalAlignmentProperty,VerticalAlignment.Center);title.SetValue(HorizontalAlignmentProperty,HorizontalAlignment.Center);
            edge.AppendChild(title);
            button.Template=new ControlTemplate(typeof(Button)){VisualTree=edge};
            button.MouseEnter+=delegate{button.Opacity=.77;};button.MouseLeave+=delegate{button.Opacity=button.IsEnabled?1:.4;};
            button.IsEnabledChanged+=delegate{button.Opacity=button.IsEnabled?1:.4;};
            return button;
        }

        internal Wardrobe(Window owner,SkinLibrary lib,string current)
        {
            library=lib;initial=current;Owner=owner;
            Title="回收喵 · 更换整只猫";
            WindowStartupLocation=WindowStartupLocation.CenterScreen;
            Topmost=true;ShowInTaskbar=false;ResizeMode=ResizeMode.NoResize;
            Background=ColorOf("#F3F5EF");FontFamily=new FontFamily("Microsoft YaHei UI");
            Width=466;MaxHeight=SystemParameters.WorkArea.Height-12;SizeToContent=SizeToContent.Height;
            var panel=new StackPanel{Margin=new Thickness(23,18,23,20)};
            Content=new ScrollViewer{Background=Background,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Content=panel};
            var titleRow=new DockPanel();
            var reset=ButtonOf("恢复原版",94);
            reset.Click+=delegate{list.SelectedIndex=0;};
            DockPanel.SetDock(reset,Dock.Right);titleRow.Children.Add(reset);
            titleRow.Children.Add(Text("今天养哪只？",23,true));panel.Children.Add(titleRow);
            var canvas=new Border{CornerRadius=new CornerRadius(22),Background=ColorOf("#FFF9EB"),
                Margin=new Thickness(0,14,0,12),Padding=new Thickness(8,4,8,13)};
            var inner=new StackPanel();canvas.Child=inner;inner.Children.Add(sprite);panel.Children.Add(canvas);
            RenderOptions.SetBitmapScalingMode(sprite,BitmapScalingMode.HighQuality);
            var strip=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Center};
            var labels=new[]{"打招呼","小跑","吃东西","打盹"};
            for(int j=0;j<4;j++){
                int idx=j;var button=ButtonOf(labels[j],85);
                button.Margin=new Thickness(4,0,4,0);
                button.Click+=delegate{SetAction(idx);};strip.Children.Add(button);poses[j]=button;
            }
            inner.Children.Add(strip);
            var row=new DockPanel();panel.Children.Add(row);
            var reload=ButtonOf("刷新",68);reload.Margin=new Thickness(10,0,0,0);
            reload.Click+=delegate{Reload(Chosen??initial);};
            DockPanel.SetDock(reload,Dock.Right);row.Children.Add(reload);
            list.VerticalContentAlignment=VerticalAlignment.Center;list.Height=34;list.FontSize=14;
            list.Foreground=Green;list.MaxDropDownHeight=255;list.SelectionChanged+=delegate{if(!refresh)LoadSelection();};
            row.Children.Add(list);
            status.Margin=new Thickness(2,8,2,0);status.MinHeight=34;panel.Children.Add(status);
            var actions=new DockPanel{Margin=new Thickness(0,12,0,0)};
            panel.Children.Add(actions);
            var open=ButtonOf("打开皮肤目录",125);
            open.Click+=delegate{
                try{
                    library.EnsureFolder();
                    Process.Start(new ProcessStartInfo(library.Root){UseShellExecute=true});
                }catch(Exception ex){MessageBox.Show(this,SkinLibrary.Problem(ex));}
            };
            DockPanel.SetDock(open,Dock.Left);actions.Children.Add(open);
            apply=ButtonOf("就选这只",140,true);apply.IsDefault=true;
            apply.Click+=delegate{if(Preview!=null)DialogResult=true;};
            DockPanel.SetDock(apply,Dock.Right);actions.Children.Add(apply);
            var cancel=ButtonOf("取消",78);cancel.IsCancel=true;
            actions.Children.Add(cancel);
            timer.Tick+=delegate{ShowPose();};
            Loaded+=delegate{Reload(initial);timer.Start();};Closed+=delegate{timer.Stop();};
            SetAction(0);
        }
        void Reload(string wanted)
        {
            refresh=true;
            list.Items.Clear();int index=0;
            List<string> names;
            string warning=null;
            try{names=library.Names();}
            catch(Exception ex){names=new List<string>{SkinLibrary.Default};warning=SkinLibrary.Problem(ex);}
            foreach(string id in names)
            {
                string label=SkinLibrary.Label(id);
                if(id!=label&&!SkinLibrary.IsDefault(id))label+="   /   "+id;
                if(String.Equals(id,initial,StringComparison.OrdinalIgnoreCase))label+="    ·  当前";
                if(String.Equals(id,wanted,StringComparison.OrdinalIgnoreCase))index=list.Items.Count;
                list.Items.Add(new ComboBoxItem{Content=label,Tag=id,Padding=new Thickness(9,6,9,6)});
            }
            list.SelectedIndex=index;refresh=false;LoadSelection();
            if(warning!=null)status.Text=warning;
        }
        void LoadSelection()
        {
            var selected=list.SelectedItem as ComboBoxItem;
            if(selected==null)return;
            Chosen=(string)selected.Tag;
            try{
                Preview=library.Load(Chosen);clock.Restart();
                status.Foreground=Muted;status.Text="新皮肤放进 skins 的独立子目录，点「刷新」即可预览。";
                apply.IsEnabled=true;ShowPose();
            }catch(Exception ex){
                Preview=null;sprite.Source=null;apply.IsEnabled=false;
                status.Foreground=ColorOf("#AB4622");status.Text=SkinLibrary.Problem(ex);
            }
        }
        void SetAction(int index)
        {
            action=index;clock.Restart();
            for(int i=0;i<4;i++){
                poses[i].Foreground=i==index?Brushes.White:Green;
                poses[i].Background=i==index?Green:Pale;
            }
            ShowPose();
        }
        static readonly int[][] Sequences={
            new[]{0,0,0,0,1,2,1,0,8,9,9,8,9,9,8,2,0,0,3,3,3,3,3,0},
            new[]{24,25,26,27},
            new[]{0,4,4,4,5,5,6,6,5,6,6,7,7,2,2,0,0},
            new[]{12,12,12,13,13,13,14,14,14,14,14,14,14,14,14,14,13,13,15,15,15,15}
        };
        void ShowPose()
        {
            if(Preview==null)return;
            var sequence=Sequences[action];
            var frame=sequence[(clock.ElapsedMilliseconds/(action==1?125:142))%sequence.Length];
            sprite.Source=Preview.Images[frame];
        }
    }
}
