using System;
using System.IO;
using System.Threading;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Threading;
using System.Reflection;

[assembly:AssemblyTitle("壁纸对比")]
[assembly:AssemblyProduct("月夜壁纸")]
namespace LakePicker {
    internal sealed class Picker : Window {
        readonly string dir;
        readonly List<Pick> items=new List<Pick>();
        readonly List<Border> cards=new List<Border>();
        readonly TextBlock title=Text("",22,"#FFE4B7");
        readonly TextBlock note=Text("",13,"#B9CBDF");
        readonly Grid screen=new Grid{Width=928,Height=580,ClipToBounds=true};
        readonly Button apply=ButtonOf("设为桌面",139,true);
        readonly Button pause=ButtonOf("暂停",94,false);
        readonly UniformGrid tabs=new UniformGrid{Rows=1,Height=94,Margin=new Thickness(-6,0,-6,0)};
        MediaElement player;
        int current=-1;
        bool pending,paused;
        static SolidColorBrush Ink(string s){return new SolidColorBrush((Color)ColorConverter.ConvertFromString(s));}
        static TextBlock Text(string s,int px,string c){
            return new TextBlock{Text=s,Foreground=Ink(c),FontSize=px,VerticalAlignment=VerticalAlignment.Center};
        }
        static Button ButtonOf(string label,int w,bool primary){
            var b=new Button{Content=label,Width=w,Height=44,Cursor=Cursors.Hand,FontSize=15,
                Background=Ink(primary?"#F3CA8E":"#1C3046"),Foreground=Ink(primary?"#101A24":"#D5E6F6"),
                Margin=new Thickness(12,0,0,0)};
            var t=new ControlTemplate(typeof(Button));
            var box=new FrameworkElementFactory(typeof(Border));
            box.SetValue(Border.CornerRadiusProperty,new CornerRadius(7));
            box.SetValue(Border.BackgroundProperty,new TemplateBindingExtension(Button.BackgroundProperty));
            var cp=new FrameworkElementFactory(typeof(ContentPresenter));
            cp.SetValue(FrameworkElement.HorizontalAlignmentProperty,HorizontalAlignment.Center);
            cp.SetValue(FrameworkElement.VerticalAlignmentProperty,VerticalAlignment.Center);
            box.AppendChild(cp);t.VisualTree=box;b.Template=t;
            b.MouseEnter+=delegate{b.Background=Ink(primary?"#FFE3AD":"#28415C");};
            b.MouseLeave+=delegate{b.Background=Ink(primary?"#F3CA8E":"#1C3046");};
            b.IsEnabledChanged+=delegate{b.Opacity=b.IsEnabled?1:.44;};
            return b;
        }
        static Image Photo(string path,int w){
            var bmp=new BitmapImage();
            using(var f=File.OpenRead(path)){
                bmp.BeginInit();bmp.CacheOption=BitmapCacheOption.OnLoad;bmp.DecodePixelWidth=w;bmp.StreamSource=f;bmp.EndInit();
            }
            bmp.Freeze();
            return new Image{Source=bmp,Stretch=Stretch.UniformToFill};
        }
        void Add(string file,string name,string hint){
            var item=new Pick(dir,file,name,hint);
            if(!item.Valid)return;
            var content=new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(8)};
            var thumb=Photo(item.Still,200);thumb.Width=56;thumb.Height=42;
            content.Children.Add(thumb);
            var labels=new StackPanel{VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(6,0,0,0)};
            labels.Children.Add(Text(name,13,"#EBF2FB"));
            var small=Text(hint,11,"#A7BBD2");small.Margin=new Thickness(0,6,0,0);
            labels.Children.Add(small);content.Children.Add(labels);
            var card=new Border{CornerRadius=new CornerRadius(8),BorderThickness=new Thickness(1.6),
                Margin=new Thickness(6,0,6,0),Child=content,Cursor=Cursors.Hand};
            int k=items.Count;
            card.MouseLeftButtonUp+=delegate{if(!pending)Select(k);};
            card.MouseEnter+=delegate{if(k!=current)card.BorderBrush=Ink("#567292");};
            card.MouseLeave+=delegate{if(k!=current)card.BorderBrush=Ink("#293B51");};
            items.Add(item);cards.Add(card);tabs.Children.Add(card);
        }
        static bool SameFrame(string path,string sample){
            try{
                // Installed stills are exact copies of the selected edition.
                using(var a=File.OpenRead(path))
                using(var b=File.OpenRead(sample)){
                    if(a.Length!=b.Length)return false;
                    var x=new byte[65536];var y=new byte[x.Length];
                    int n;
                    while((n=a.Read(x,0,x.Length))>0){
                        if(b.Read(y,0,n)!=n)return false;
                        for(int i=0;i<n;i++)if(x[i]!=y[i])return false;
                    }
                    return true;
                }
            }catch(IOException){return false;}catch(UnauthorizedAccessException){return false;}
        }
        internal int InstalledIndex(){
            string installed=Path.Combine(dir,"Moonlake.jpg");
            for(int i=0;i<items.Count;i++)if(SameFrame(installed,items[i].Still))return i;
            return 0;
        }
        internal Picker(string root){
            dir=root;
            Title="壁纸对比";FontFamily=new FontFamily("Microsoft YaHei UI, Segoe UI");Background=Ink("#0B1624");
            WindowStartupLocation=WindowStartupLocation.CenterScreen;
            double ratio=Math.Min(1,Math.Min((SystemParameters.WorkArea.Height-70)/785.0,(SystemParameters.WorkArea.Width-40)/928.0));
            Width=928*ratio+16;Height=785*ratio+39;
            var layout=new StackPanel{Width=928,Height=785};
            layout.Children.Add(screen);
            var body=new StackPanel{Margin=new Thickness(22,0,22,0)};
            var details=new Grid{Height=89};
            var name=new StackPanel{VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Left};
            title.FontWeight=FontWeights.SemiBold;name.Children.Add(title);name.Children.Add(note);note.Margin=new Thickness(0,4,0,0);
            var actions=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right};
            actions.Children.Add(pause);actions.Children.Add(apply);
            details.Children.Add(name);details.Children.Add(actions);body.Children.Add(details);body.Children.Add(tabs);
            layout.Children.Add(body);Content=new Viewbox{Child=layout,Stretch=Stretch.Uniform};
            Add("Ripple","湖畔 · 回响","掠水与开场联动");
            Add("NightMail","湖畔 · 夜邮","列车与猫头鹰");
            Add("Letter","湖畔 · 来信","男巫背影与流光");
            Add("Magic","湖畔 · 流光","女巫背影与流光");
            Add("Quiet","湖畔 · 微光","柔和窗光与倒影");
            if(items.Count==0)throw new IOException("在“版本”文件夹中找不到完整的壁纸视频和预览图。");
            pause.Click+=delegate{Toggle();};
            apply.Click+=delegate{Set();};
            Loaded+=delegate{Select(InstalledIndex());};
            Closing+=delegate(object s,System.ComponentModel.CancelEventArgs ev){ev.Cancel=pending;};
            Closed+=delegate{Reset();};
            PreviewKeyDown+=delegate(object s,KeyEventArgs ev){
                if(pending)return;
                if(ev.Key==Key.Left||ev.Key==Key.Right){Select((current+items.Count+(ev.Key==Key.Right?1:-1))%items.Count);ev.Handled=true;}
                else if(ev.Key==Key.Space){Toggle();ev.Handled=true;}
                else if(ev.Key==Key.Escape)Close();
            };
        }
        void Reset(){
            var previous=player;player=null;
            if(previous!=null){previous.Stop();previous.Close();}
            screen.Children.Clear();
        }
        void Toggle(){
            if(player==null||!pause.IsEnabled)return;
            paused=!paused;if(paused)player.Pause();else player.Play();
            pause.Content=paused?"继续":"暂停";
        }
        internal void Select(int k,bool play=true){
            if(k==current||pending)return;
            Reset();current=k;paused=false;pause.Content="暂停";
            for(int j=0;j<cards.Count;j++){
                cards[j].Background=Ink(j==k?"#20334A":"#101F31");
                cards[j].BorderBrush=Ink(j==k?"#EEC78A":"#293B51");
            }
            var item=items[k];title.Text=item.Label;note.Text="正在载入预览…";
            pause.IsEnabled=apply.IsEnabled=false;
            screen.Children.Add(Photo(item.Still,1550));
            if(!play){note.Text=item.Note;pause.IsEnabled=apply.IsEnabled=true;return;}
            var clip=new MediaElement{LoadedBehavior=MediaState.Manual,UnloadedBehavior=MediaState.Close,IsMuted=true,Volume=0,
                Stretch=Stretch.Uniform,Opacity=0};
            player=clip;
            clip.MediaOpened+=delegate{
                if(clip!=player)return;
                clip.Opacity=1;
                note.Text="左右方向键切换预览，空格键暂停。选中后点击“设为桌面”即可应用。";
                pause.IsEnabled=apply.IsEnabled=true;
            };
            clip.MediaEnded+=delegate{if(clip==player&&!paused){clip.Position=TimeSpan.Zero;clip.Play();}};
            clip.MediaFailed+=delegate{if(clip==player){note.Text="无法播放这段视频，已显示静态图。";clip.Opacity=0;pause.IsEnabled=apply.IsEnabled=false;}};
            screen.Children.Add(clip);clip.Source=new Uri(item.Video);clip.Play();
        }
        void Set(){
            if(pending||current<0)return;
            pending=true;tabs.IsEnabled=pause.IsEnabled=apply.IsEnabled=false;
            var item=items[current];note.Text="正在应用到桌面…";
            ThreadPool.QueueUserWorkItem(delegate{
                string error=null;int status=-1;
                try{status=Switch.Apply(dir,item,new Wallpaper(dir));}catch(Exception e){error=e.Message;}
                Dispatcher.BeginInvoke(new Action(delegate{
                    pending=false;tabs.IsEnabled=pause.IsEnabled=apply.IsEnabled=true;
                    note.Text=error!=null?"切换没有完成。":status==3?"已设为桌面。暂停原因可在月夜壁纸面板查看。":"已设为桌面，按 Win + D 查看。";
                    if(error!=null)MessageBox.Show(this,error,"壁纸对比",MessageBoxButton.OK,MessageBoxImage.Warning);
                }));
            });
        }
        [STAThread] static int Main(){
            try{
                bool own;
                using(var gate=new Mutex(true,@"Local\Moonlake.Compare.46813",out own)){
                    if(!own){MessageBox.Show("壁纸对比已打开。");return 0;}
                    var app=new Application();
                    return app.Run(new Picker(AppDomain.CurrentDomain.BaseDirectory));
                }
            }catch(Exception ex){MessageBox.Show(ex.Message,"壁纸对比");return 1;}
        }
    }
}

