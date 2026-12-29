using System;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace RecycleMiao
{
    // All actions use one complete immutable set. Never swap either sheet on its own.
    internal sealed class Atlas
    {
        internal const int Count=28;
        static readonly int[] Floor={291,291,291,291,603,602,603,604,920,920,920,920,1234,1203,1203,1235,
            294,294,294,294,634,634,637,635,979,946,979,979};
        internal static readonly Atlas Original=Create(null,null);
        internal static Atlas Active=Original;
        internal static BitmapSource[] Frames { get { return Active.Images; } }
        internal readonly BitmapSource[] Images=new BitmapSource[Count];
        readonly int[] baseline=new int[Count];
        internal static Atlas Create(string folder,Coat coat)
        {
            var atlas=new Atlas();
            atlas.Read(folder,"mochi",4,0,1254,1254,coat);
            atlas.Read(folder,"stride",3,16,1536,1024,coat);
            return atlas;
        }
        static Stream Source(string folder,string name)
        {
            if(folder==null)return Assembly.GetExecutingAssembly().GetManifestResourceStream(name);
            return SkinLibrary.Open(Path.Combine(folder,name+".png"),16*1024*1024);
        }
        void Read(string folder,string name,int rows,int first,int w,int h,Coat coat)
        {
            byte[] px=new byte[w*h*4];
            using(var input=Source(folder,name))
            {
                // Check IHDR before decoding any user-supplied pixels.
                var header=new byte[24];
                if(input.Read(header,0,24)!=24 || BitConverter.ToUInt64(header,0)!=0x0a1a0a0d474e5089UL ||
                    BitConverter.ToUInt32(header,12)!=0x52444849 || Dimension(header,16)!=w || Dimension(header,20)!=h)
                    throw new InvalidDataException(name+".png 应为 "+w+" × "+h+" 的透明 PNG。");
                input.Position=0;
                var decoder=new PngBitmapDecoder(input,BitmapCreateOptions.PreservePixelFormat,BitmapCacheOption.OnLoad);
                var img=decoder.Frames[0];
                if(img.PixelWidth!=w||img.PixelHeight!=h)throw new InvalidDataException("图片尺寸不符。");
                new FormatConvertedBitmap(img,PixelFormats.Bgra32,null,0).CopyPixels(px,w*4,0);
            }
            for(int j=0;j<rows*4;j++)
            {
                int index=first+j,x=j%4,y=j/4;
                int left=x*w/4,top=y*h/rows,right=(x+1)*w/4,bottom=(y+1)*h/rows;
                int visible=0,feet=0;
                for(int v=top;v<bottom;v++)
                for(int u=left;u<right;u++)
                {
                    int i=(v*w+u)*4;
                    int a=Math.Min(255,Math.Max(0,(px[i+3]-24)*255/211));
                    if(a>=128){visible++;feet=v-top;}
                    if(a>0&&coat!=null)coat.Tint(index,u-left,v-top,px,i);
                    for(int c=0;c<3;c++)px[i+c]=(byte)((px[i+c]*a+127)/255);
                    px[i+3]=(byte)a;
                }
                int area=(right-left)*(bottom-top);
                if(visible<area/20 || visible>area*.90)
                    throw new InvalidDataException(name+".png 第 "+(j+1)+" 格为空或缺少透明背景。");
                // Each sheet has its own local coordinates. Do not mutate shared anchors during reload.
                baseline[index]=folder==null?Floor[index]-top:feet;
            }
            var sheet=BitmapSource.Create(w,h,96,96,PixelFormats.Pbgra32,null,px,w*4);
            sheet.Freeze();
            for(int j=0;j<rows*4;j++)
            {
                int x=j%4,y=j/4;
                var frame=new CroppedBitmap(sheet,new Int32Rect(x*w/4,y*h/rows,
                    (x+1)*w/4-x*w/4,(y+1)*h/rows-y*h/rows));
                frame.Freeze();Images[first+j]=frame;
            }
        }
        static int Dimension(byte[] b,int i){return b[i]<<24|b[i+1]<<16|b[i+2]<<8|b[i+3];}

        internal static void Paint(DrawingContext dc,int frame,double x,double floor,double scale,bool mirror)
        {
            var image=Frames[frame];
            double center=frame>=16?198:155;
            if(mirror)dc.PushTransform(new ScaleTransform(-1,1,x,0));
            dc.DrawImage(image,new Rect(x-center*scale,floor-Active.baseline[frame]*scale,image.PixelWidth*scale,image.PixelHeight*scale));
            if(mirror)dc.Pop();
        }
        internal void WritePreview(string file)
        {
            // 4 columns, 7 rows in animation-index order. The preview never touches app state.
            if(!String.Equals(Path.GetExtension(file),".png",StringComparison.OrdinalIgnoreCase))
                throw new IOException("预览文件请使用 .png 后缀。");
            var v=new DrawingVisual();
            using(var dc=v.RenderOpen())
            {
                dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(226,235,231)),null,new Rect(0,0,1080,1680));
                for(int j=0;j<Count;j++)
                {
                    var img=Images[j];double k=Math.Min(246.0/img.PixelWidth,218.0/img.PixelHeight);
                    int x=j%4*270,y=j/4*240;
                    dc.DrawRoundedRectangle(Brushes.FloralWhite,null,new Rect(x+5,y+5,260,230),16,16);
                    dc.DrawImage(img,new Rect(x+135-k*img.PixelWidth/2,y+120-k*img.PixelHeight/2,k*img.PixelWidth,k*img.PixelHeight));
                }
            }
            var target=new RenderTargetBitmap(1080,1680,96,96,PixelFormats.Pbgra32);
            target.Render(v);
            var enc=new PngBitmapEncoder();enc.Frames.Add(BitmapFrame.Create(target));
            using(var output=new FileStream(file,FileMode.CreateNew,FileAccess.Write))enc.Save(output);
        }
    }
}
