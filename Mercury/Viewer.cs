using System.Diagnostics;
using System.Drawing.Drawing2D;

// Tapping a photo or video grows it from its cell to the whole panel. Another tap shrinks it back.
partial class DisplayView {
    const double ViewTime=320;
    static readonly Rectangle Full=new(0,0,1024,600);
    readonly System.Windows.Forms.Timer viewTimer=new(){Interval=15};
    readonly Stopwatch viewClock=new();
    int viewId=-1;
    double viewFrom,viewTo;
    bool viewDown;
    // The panel behind the photo, drawn once so every animation frame stays cheap.
    Bitmap? backdrop;
    internal bool Viewing=>viewId>=0;
    internal double ViewProgress {
        get{
            double t=Math.Min(1,viewClock.Elapsed.TotalMilliseconds/ViewTime);
            return viewFrom+(viewTo-viewFrom)*(t<.5?4*t*t*t:1-Math.Pow(2-2*t,3)/2);
        }
    }
    void OpenViewer(int id,Part[] parts){
        if(!widgets.CanView(id,parts[id])){Feedback("파일을 열 수 없어요. PC에서 다시 선택해 주세요");return;}
        timer.Stop();message="";offset=0;pressed=-1;widgets.Details=-1;
        Part[] rest=[..parts];rest[id]=rest[id] with{Hidden=true};
        backdrop?.Dispose();backdrop=new Bitmap(Full.Width,Full.Height,System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
        using(var g=Graphics.FromImage(backdrop)){Art.Quality(g);g.Clear(Art.Night);Render(g,rest);}
        viewId=id;viewFrom=0;viewTo=1;
        widgets.View(id,parts[id],true);
        viewClock.Restart();viewTimer.Start();window.Invalidate();
    }
    internal void ToggleViewer(){
        if(!Viewing)return;
        // A tap during the animation turns around from the current size.
        viewFrom=ViewProgress;viewTo=1-viewTo;
        if(viewTo==0)DropBar();
        widgets.Sound(viewId,viewTo==1);
        viewClock.Restart();viewTimer.Start();window.Invalidate();
    }
    void StepViewer(){
        window.Invalidate();
        if(viewClock.Elapsed.TotalMilliseconds<ViewTime)return;
        viewTimer.Stop();
        if(viewTo==0)CloseViewer();
    }
    void CloseViewer(){
        if(!Viewing)return;
        DropBar();
        widgets.View(viewId,null,false);
        viewId=-1;viewDown=false;viewTimer.Stop();
        backdrop?.Dispose();backdrop=null;window.Invalidate();
    }
    void PaintViewer(Graphics g){
        double p=ViewProgress;
        var part=Compose()[viewId];
        if(p<1&&backdrop!=null){
            var state=g.Save();
            g.CompositingMode=CompositingMode.SourceCopy;g.InterpolationMode=InterpolationMode.NearestNeighbor;
            g.DrawImage(backdrop,Full);g.Restore(state);
            g.FillRectangle(Art.Brush(Color.FromArgb((int)(220*p),Art.Night)),Full);
        }
        widgets.DrawView(g,viewId,part,Rectangle.Inflate(part.Area,-5,-5),Full,(float)p);
        PaintBar(g);
        DrawBanner(g);
    }
    // Only the cell of a moving picture needs repainting, unless something else is moving too.
    Rectangle FrameArea(int id)=>offset!=0||Viewing||Home!=null||Guide!=null||Draft!=null?Full:Compose()[id].Area;
}

sealed partial class Widgets {
    internal Func<int,Rectangle> FrameArea=_=>Rectangle.Empty;
    internal Image DefaultPhoto=>background;
    internal FrameArt? Photo(int id)=>photos.TryGetValue(id,out var entry)?entry.Image:null;
    internal bool Missing(int id)=>photos.TryGetValue(id,out var entry)&&entry.Image is null or {Failed:true};
    internal bool CanView(int id,Part part)=>part.Asset==""||Photo(id)?.Picture!=null;
    internal void View(int id,Part? part,bool sound){
        if(Photo(id) is not FrameArt art)return;
        if(part!=null)art.Enlarge(part);else art.Large=false;
        art.Sound=sound;
    }
    internal void Sound(int id,bool on){if(Photo(id) is FrameArt art)art.Sound=on;}
    internal void DrawView(Graphics g,int id,Part part,Rectangle cell,Rectangle full,float p){
        var state=g.Save();
        // Bilinear is fast enough for every animation frame. The picture at rest is drawn in full quality.
        if(p is >0 and <1)g.InterpolationMode=InterpolationMode.Bilinear;
        FrameArt.DrawGrowing(g,cell,full,p,part,Photo(id)?.Enlarged??background);
        g.Restore(state);
    }
}
