using System;
using System.IO;
using System.Windows.Media.Imaging;

namespace RecycleMiao
{
    internal static class Portrait
    {
        static readonly string Dir=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"RecycleMiao");
        static readonly string Cache=Path.Combine(Dir,"portrait-v2.dat");

        // Decode as a bitmap only. Cache a resized PNG without retaining the original path or metadata.
        internal static BitmapSource Decode(string path)
        {
            var file=new FileInfo(path);
            if (file.Length > 12*1024*1024) throw new IOException("图片请控制在 12 MB 以内。");
            using(var input=file.OpenRead())
            {
                var header=BitmapDecoder.Create(input,BitmapCreateOptions.DelayCreation,BitmapCacheOption.None);
                if (!(header is JpegBitmapDecoder || header is PngBitmapDecoder))
                    throw new IOException("请选 PNG 或 JPG。");
                var frame=header.Frames[0];
                if (frame.PixelWidth>12000 || frame.PixelHeight>12000 || (long)frame.PixelWidth*frame.PixelHeight>50000000 ||
                    (path!=Cache && (frame.PixelWidth<16 || frame.PixelHeight<16))) throw new IOException("请先将图片裁成普通头像大小。");
                input.Position=0;
                var image=new BitmapImage();
                image.BeginInit();
                image.StreamSource=input;
                image.CacheOption=BitmapCacheOption.OnLoad;
                if (frame.PixelWidth>frame.PixelHeight) image.DecodePixelWidth=Math.Min(frame.PixelWidth,2048);
                else image.DecodePixelHeight=Math.Min(frame.PixelHeight,2048);
                image.EndInit();
                image.Freeze();
                return image;
            }
        }
        internal static BitmapSource Load()
        {
            try { return File.Exists(Cache) && new FileInfo(Cache).Length>0 ? Decode(Cache) : null; } catch { return null; }
        }
        internal static void Save(BitmapSource image)
        {
            Directory.CreateDirectory(Dir);
            // Saving the default writes a marker, leaving the original picture untouched.
            if (image==null) { File.WriteAllBytes(Cache,new byte[0]); return; }
            if (image.PixelWidth>768)
            {
                double k=768.0/image.PixelWidth;
                image=new TransformedBitmap(image,new System.Windows.Media.ScaleTransform(k,k));
            }
            var enc=new PngBitmapEncoder();
            enc.Frames.Add(BitmapFrame.Create(image,null,null,null));
            using (var stream=File.Create(Cache)) enc.Save(stream);
        }
    }
}
