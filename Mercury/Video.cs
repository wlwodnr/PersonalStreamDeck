using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.WindowsRuntime;
using Windows.Graphics.DirectX;
using Windows.Graphics.Imaging;
using Windows.Media;
using Windows.Media.Core;
using Windows.Media.Playback;

// A looping, muted video. Windows decodes it, and each frame is copied into a bitmap that the panel draws like a photo.
sealed class VideoClip:IDisposable {
    static readonly string[] Types=[".mp4",".m4v",".mov",".wmv",".avi",".mkv",".webm"];
    public static bool IsVideo(string file)=>Types.Contains(Path.GetExtension(file).ToLowerInvariant());
    readonly MediaPlayer player=new(){IsVideoFrameServerEnabled=true,IsLoopingEnabled=true,IsMuted=true,AutoPlay=false};
    readonly object gate=new();
    VideoFrame? surface,pixels;
    byte[] bytes=[];
    Bitmap? front,back;
    bool fresh,closed,playing;
    Size want=new(320,180);
    public bool Playing=>playing;
    public bool Failed {get;private set;}
    // Size of the video itself. Empty until Windows has opened the file.
    public Size Natural {get;private set;}
    public Bitmap? Frame=>front;
    public VideoClip(string path){
        // Keep this player out of the Windows media controls, which the media widget shows.
        player.CommandManager.IsEnabled=false;
        player.MediaOpened+=(_,_)=>{if(player.PlaybackSession.NaturalVideoWidth==0)Failed=true;};
        player.MediaFailed+=(_,_)=>Failed=true;
        player.PlaybackSession.SeekCompleted+=(_,_)=>Arrived();
        player.VideoFrameAvailable+=(_,_)=>Copy();
        player.Source=MediaSource.CreateFromUri(new Uri(path));
    }
    // Runs on a Windows media thread.
    void Copy(){
        lock(gate){
            if(closed)return;
            try{
                int nw=(int)player.PlaybackSession.NaturalVideoWidth,nh=(int)player.PlaybackSession.NaturalVideoHeight;
                if(nw<1||nh<1)return;
                Natural=new(nw,nh);
                // Never copy more pixels than the panel shows.
                double scale=Math.Min(Math.Min(1,1920d/Math.Max(nw,nh)),Math.Max((double)want.Width/nw,(double)want.Height/nh));
                var size=new Size(Math.Max(16,(int)Math.Round(nw*scale)),Math.Max(16,(int)Math.Round(nh*scale)));
                bool resize=surface==null||Math.Abs(pixels!.SoftwareBitmap.PixelWidth-size.Width)>size.Width/10;
                if(fresh&&!resize&&playing)return; // The last frame has not been drawn yet. After a seek only the newest one counts.
                if(resize){
                    surface?.Dispose();pixels?.Dispose();
                    surface=VideoFrame.CreateAsDirect3D11SurfaceBacked(DirectXPixelFormat.B8G8R8A8UIntNormalized,size.Width,size.Height);
                    pixels=new VideoFrame(BitmapPixelFormat.Bgra8,size.Width,size.Height,BitmapAlphaMode.Premultiplied);
                    bytes=new byte[size.Width*size.Height*4];
                }
                int w=pixels!.SoftwareBitmap.PixelWidth,h=pixels.SoftwareBitmap.PixelHeight;
                player.CopyFrameToVideoSurface(surface!.Direct3DSurface);
                surface.CopyToAsync(pixels).AsTask().GetAwaiter().GetResult();
                pixels.SoftwareBitmap.CopyToBuffer(bytes.AsBuffer());
                if(back?.Width!=w||back.Height!=h){back?.Dispose();back=new Bitmap(w,h,PixelFormat.Format32bppPArgb);}
                var data=back.LockBits(new(0,0,w,h),ImageLockMode.WriteOnly,PixelFormat.Format32bppPArgb);
                try{Marshal.Copy(bytes,0,data.Scan0,bytes.Length);}finally{back.UnlockBits(data);}
                fresh=true;missing=false;
            }catch(Exception){Failed=front==null;} // The graphics device can be lost. The next frame tries again.
        }
    }
    // Called on the UI thread. Returns true when there is a new frame to draw.
    public bool Tick(){
        if(missing&&!playing&&!seeking&&Environment.TickCount64-begun>90){missing=false;Task.Run(Copy);}
        if(!System.Threading.Monitor.TryEnter(gate))return false;
        try{
            if(!fresh)return false;
            (front,back)=(back,front);fresh=false;return true;
        }finally{System.Threading.Monitor.Exit(gate);}
    }
    public void Need(Size size){if(size.Width>0&&size.Height>0)want=size;}
    public void Play(bool on){
        if(on==playing||closed)return;
        playing=on;
        if(on)player.Play();else player.Pause();
    }
    public double Length=>closed?0:player.PlaybackSession.NaturalDuration.TotalSeconds;
    public double Position {
        get{lock(order)if(seeking)return wanted;return closed?0:player.PlaybackSession.Position.TotalSeconds;}
        set{
            if(closed||Length<=0)return;
            lock(order){
                // The very end would start the loop again.
                wanted=Math.Clamp(value,0,Math.Max(0,Length-.1));
                // Windows can skip the picture of a move that interrupts another one, so they run one after the other.
                if(seeking&&Environment.TickCount64-begun<1000)return;
                seeking=true;
            }
            Jump();
        }
    }
    readonly object order=new();
    double wanted,sent;
    bool seeking;
    // Windows sometimes sends no picture after a move while paused. Then it is fetched once more.
    volatile bool missing;
    long begun;
    void Jump(){
        double to;lock(order){to=sent=wanted;begun=Environment.TickCount64;missing=true;}
        player.PlaybackSession.Position=TimeSpan.FromSeconds(to);
    }
    // Runs on a Windows media thread.
    void Arrived(){
        lock(order){
            if(!seeking)return;
            if(closed||wanted==sent){seeking=false;return;}
        }
        try{Jump();}catch(Exception){lock(order)seeking=false;} // The player was closed meanwhile.
    }
    public bool Sound {get=>!player.IsMuted;set{if(!closed)player.IsMuted=!value;}}
    // Makes sure Windows can decode the file before it is added to the deck.
    public static bool Playable(string path){
        using var clip=new VideoClip(path);
        clip.Play(true);
        for(int i=0;i<160&&!clip.Failed;i++){
            if(clip.Tick())return true;
            System.Threading.Thread.Sleep(50);
        }
        return false;
    }
    public void Dispose(){
        lock(gate){if(closed)return;closed=true;}
        player.Dispose();surface?.Dispose();pixels?.Dispose();front?.Dispose();back?.Dispose();
        front=back=null;
    }
}
