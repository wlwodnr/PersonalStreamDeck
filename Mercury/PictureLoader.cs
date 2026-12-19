using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using Windows.Graphics.Imaging;

static class PictureLoader {
    public static bool IsAvif(string file)=>Path.GetExtension(file).Equals(".avif",StringComparison.OrdinalIgnoreCase);
    public static Image Load(string file)=>IsAvif(file)?Decode(File.ReadAllBytes(file)):Upright(Image.FromFile(file));
    // Phones store photos sideways with a note about how to turn them.
    public static Image Upright(Image image){
        if(!image.PropertyIdList.Contains(0x112))return image;
        var turn=image.GetPropertyItem(0x112)?.Value is {Length:>0} value?value[0] switch{
            2=>RotateFlipType.RotateNoneFlipX,3=>RotateFlipType.Rotate180FlipNone,4=>RotateFlipType.Rotate180FlipX,5=>RotateFlipType.Rotate90FlipX,
            6=>RotateFlipType.Rotate90FlipNone,7=>RotateFlipType.Rotate270FlipX,8=>RotateFlipType.Rotate270FlipNone,_=>RotateFlipType.RotateNoneFlipNone
        }:RotateFlipType.RotateNoneFlipNone;
        if(turn!=RotateFlipType.RotateNoneFlipNone){image.RotateFlip(turn);image.RemovePropertyItem(0x112);}
        return image;
    }
    public static bool IsAvif(ReadOnlySpan<byte> bytes)=>bytes.Length>=12&&bytes[4..8].SequenceEqual("ftyp"u8)&&
        (bytes[8..12].SequenceEqual("avif"u8)||bytes[8..12].SequenceEqual("avis"u8));
    public static Bitmap Decode(byte[] data){
        // Keep WinRT decoding off the WinForms synchronization context.
        try{return Task.Run(()=>DecodeAsync(data)).GetAwaiter().GetResult();}
        catch(Exception ex)when(ex is not InvalidDataException){
            throw new InvalidDataException("AVIF를 열지 못했어요. 파일과 Windows AV1 및 HEIF 확장 설치 상태를 확인하세요.",ex);
        }
    }
    static async Task<Bitmap> DecodeAsync(byte[] data){
        using var input=new MemoryStream(data,false);
        using var stream=input.AsRandomAccessStream();
        var decoder=await BitmapDecoder.CreateAsync(stream);
        int w=checked((int)decoder.OrientedPixelWidth),h=checked((int)decoder.OrientedPixelHeight);
        if(w<1||h<1||(long)w*h>32000000)throw new InvalidDataException("3,200만 픽셀 이하의 AVIF를 선택하세요.");
        var pixels=await decoder.GetPixelDataAsync(BitmapPixelFormat.Bgra8,BitmapAlphaMode.Straight,
            new BitmapTransform(),ExifOrientationMode.RespectExifOrientation,ColorManagementMode.ColorManageToSRgb);
        byte[] raw=pixels.DetachPixelData();
        if(raw.Length!=w*h*4)throw new InvalidDataException("AVIF 픽셀 크기가 맞지 않아요.");
        var bmp=new Bitmap(w,h,PixelFormat.Format32bppArgb);
        try{
            var locked=bmp.LockBits(new Rectangle(0,0,w,h),ImageLockMode.WriteOnly,PixelFormat.Format32bppArgb);
            try{Marshal.Copy(raw,0,locked.Scan0,raw.Length);}
            finally{bmp.UnlockBits(locked);}
            return bmp;
        }catch{bmp.Dispose();throw;}
    }
    public static byte[] FramePng(byte[] data){
        using var src=Decode(data);
        double ratio=Math.Min(1,1024d/Math.Max(src.Width,src.Height));
        using var bitmap=new Bitmap(Math.Max(1,(int)Math.Round(src.Width*ratio)),Math.Max(1,(int)Math.Round(src.Height*ratio)));
        using(var g=Graphics.FromImage(bitmap)){
            Art.Quality(g);g.DrawImage(src,new Rectangle(0,0,bitmap.Width,bitmap.Height));
        }
        using var output=new MemoryStream();bitmap.Save(output,ImageFormat.Png);
        return output.ToArray();
    }
}
