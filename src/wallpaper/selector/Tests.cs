using System;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
namespace LakePicker {
    internal class Fake:IHost{
        internal bool broken=false;
        int state=0;
        public int Tell(string op){
            if(op=="--status")return state;
            if(op=="--start")state=0;else if(op=="--stop")state=2;
            return 0;
        }
        public void SetImage(string path){
            if(broken){broken=false;throw new IOException("mock error");}
        }
    }
    internal class Tests {
        static void Assert(bool b,string m){if(!b)throw new Exception(m);Console.WriteLine("PASS "+m);}
        [STAThread] static void Main(){
            string root=Path.Combine(Environment.CurrentDirectory,"check-"+Guid.NewGuid().ToString("N"));
            string folder=Path.Combine(root,"版本");
            Directory.CreateDirectory(folder);
            var item=new Pick(root,"Magic","湖畔 · 流光","增强版");
            string still=Path.Combine(root,"Moonlake.jpg"),vid=Path.Combine(root,"Moonlake.mp4");
            File.WriteAllText(still,"old");File.WriteAllText(vid,"was");
            File.WriteAllText(item.Still,"new");File.WriteAllText(item.Video,"now");
            var fake=new Fake{broken=true};
            bool thrown=false;
            try{Switch.Apply(root,item,fake);}catch(IOException){thrown=true;}
            Assert(thrown&&File.ReadAllText(still)=="old"&&File.ReadAllText(vid)=="was"&&fake.Tell("--status")==0,"rollback after mock SPI failure");
            Assert(Switch.Apply(root,item,fake)==0&&File.ReadAllText(still)=="new"&&File.ReadAllText(vid)=="now","apply");
            Assert(Directory.GetFiles(root).Length==2,"no dangling backup files");
            int id=0;
            foreach(string key in new[]{"Ripple","NightMail","Letter","Magic","Quiet"}){
                string img=key=="Letter"?@"..\Letter.jpg":key=="Magic"?@"..\Magic.jpg":@"..\wall\Moonlake.jpg";
                if(key=="Ripple")img=@"..\Ripple.jpg";
                if(key=="NightMail")img=@"..\NightMail.jpg";
                if(key=="Letter"&&!File.Exists(img))img=@"..\second-full.png";
                string output=Path.Combine(folder,key+".jpg");
                if(File.Exists(img))File.Copy(Path.GetFullPath(img),output,true);
                else{
                    byte[] pixels=new byte[640];
                    for(int j=0;j<pixels.Length;j++)pixels[j]=(byte)(25+45*id);
                    var sample=BitmapSource.Create(16,10,96,96,PixelFormats.Bgr32,null,pixels,64);
                    var jpeg=new JpegBitmapEncoder();
                    jpeg.Frames.Add(BitmapFrame.Create(sample));
                    using(var f=File.Create(output))jpeg.Save(f);
                }
                File.WriteAllText(Path.Combine(folder,key+".mp4"),"stub");
                id++;
            }
            var picker=new Picker(root);
            Assert(picker.InstalledIndex()==0,"fallback to first edition when no frame matches");
            foreach(string key in new[]{"Quiet","Magic","Letter","NightMail","Ripple"}){
                var choice=new Pick(root,key,"","");
                Assert(Switch.Apply(root,choice,fake)==0,"install mock "+key);
                int index=picker.InstalledIndex();
                Assert(index==(key=="Quiet"?4:key=="Magic"?3:key=="Letter"?2:key=="NightMail"?1:0),"identify "+key);
                picker.Select(index,false);
            }
            var panel=(FrameworkElement)picker.Content;
            panel.Measure(new Size(928,785));panel.Arrange(new Rect(0,0,928,785));panel.UpdateLayout();
            var bmp=new RenderTargetBitmap(928,785,96,96,PixelFormats.Pbgra32);
            bmp.Render(panel);
            var enc=new PngBitmapEncoder();enc.Frames.Add(BitmapFrame.Create(bmp));
            using(var f=File.Create("layout.png"))enc.Save(f);
            picker.Close();
            Console.WriteLine("PASS layout rendered without opening actual window");
        }
    }
}
