// The playback bar of an enlarged video. Two quick taps show or hide it, one tap shrinks the video.
partial class DisplayView {
    const int DoubleTap=300,BarStay=4000;
    const double BarSlide=180;
    static readonly Rectangle Bar=new(24,492,976,84);
    internal static readonly Rectangle BarPlay=new(Bar.X+14,Bar.Y+14,56,56);
    // The middle line of the track. X is the start and Width the length.
    internal static readonly Rectangle BarTrack=new(Bar.X+184,Bar.Y+42,Bar.Width-296,0);
    // A single tap has to wait until a second one can no longer follow.
    readonly System.Windows.Forms.Timer tapTimer=new(){Interval=DoubleTap},barTimer=new(){Interval=100};
    readonly System.Diagnostics.Stopwatch barClock=new();
    bool bar,second,barPress,resume;
    double? seek;
    long barUntil,lastSeek;
    internal bool BarShown=>bar;
    VideoClip? ViewClip=>Viewing?widgets.Photo(viewId)?.Clip:null;
    static bool OnTrack(Point p)=>Bar.Contains(p)&&p.X>=BarTrack.X-24&&p.X<=BarTrack.Right+24;
    void ViewerDown(Point p){
        viewDown=true;
        if(bar&&Bar.Contains(p)){
            barPress=true;
            if(OnTrack(p)&&ViewClip is {Length:>0}){
                var art=widgets.Photo(viewId)!;
                resume=!art.Held;art.Held=true;lastSeek=0;Seek(p);
            }
            return;
        }
        second=tapTimer.Enabled;tapTimer.Stop();
    }
    void ViewerMove(Point p){if(seek!=null)Seek(p);}
    void Seek(Point p){
        seek=Math.Clamp((p.X-BarTrack.X)/(double)BarTrack.Width,0,1);
        // Every step makes Windows decode a new picture, so a fast finger is followed in steps.
        if(Environment.TickCount64-lastSeek>=100)ApplySeek();
        window.Invalidate();
    }
    void ApplySeek(){
        if(ViewClip is VideoClip clip&&seek is double at)clip.Position=at*clip.Length;
        lastSeek=Environment.TickCount64;
    }
    void EndSeek(){
        barPress=false;
        if(seek==null)return;
        ApplySeek();seek=null;
        if(resume&&Viewing&&widgets.Photo(viewId) is FrameArt art)art.Held=false;
        Stay();
    }
    void ViewerUp(Point p){
        if(barPress){
            if(seek!=null){Seek(p);EndSeek();return;}
            barPress=false;
            if(BarPlay.Contains(p)&&widgets.Photo(viewId) is FrameArt art)art.Held=!art.Held;
            Stay();return;
        }
        // Photos have no bar, and a tap during the animation turns it around at once.
        if(ViewClip==null||viewTo==0||ViewProgress<1){second=false;ToggleViewer();return;}
        if(!second){tapTimer.Start();return;}
        second=false;ShowBar(!bar);
    }
    void Stay(){barUntil=Environment.TickCount64+BarStay;window.Invalidate();}
    void ShowBar(bool on){
        bar=on;barClock.Restart();barTimer.Interval=15;barTimer.Start();Stay();
    }
    void StepBar(){
        window.Invalidate();
        if(barClock.Elapsed.TotalMilliseconds<BarSlide)return;
        if(!bar){barTimer.Stop();return;}
        barTimer.Interval=100;
        if(Environment.TickCount64>=barUntil&&!barPress&&widgets.Photo(viewId) is {Held:false})ShowBar(false);
    }
    // The video leaves the large view, so it plays on in its cell.
    void DropBar(){
        tapTimer.Stop();barTimer.Stop();barClock.Reset();bar=second=barPress=false;seek=null;
        if(widgets.Photo(viewId) is {Held:true} art)art.Held=false;
    }
    static string Clock(double seconds){
        var t=TimeSpan.FromSeconds(Math.Max(0,seconds));
        return t.TotalHours>=1?$"{(int)t.TotalHours}:{t:mm\\:ss}":$"{t.Minutes}:{t:ss}";
    }
    void PaintBar(Graphics g){
        if(ViewClip is not VideoClip clip||!bar&&!barTimer.Enabled)return;
        double t=Math.Min(1,barClock.Elapsed.TotalMilliseconds/BarSlide);t=1-Math.Pow(1-t,3);
        var state=g.Save();
        // It slides in from below the screen.
        g.TranslateTransform(0,(float)((bar?1-t:t)*(600-Bar.Y)));
        Art.Box(g,Bar,12,Color.FromArgb(235,Art.Panel));
        Art.Box(g,BarPlay,28,Art.Plum);
        bool paused=seek!=null?!resume:widgets.Photo(viewId)!.Held;
        Art.Text(g,paused?"\uE768":"\uE769",BarPlay,22,Art.Ink,"Segoe MDL2 Assets");
        double length=clip.Length,at=seek??(length>0?Math.Clamp(clip.Position/length,0,1):0);
        int y=BarTrack.Y,x=BarTrack.X+(int)(at*BarTrack.Width),knob=seek!=null?16:12;
        Art.Text(g,Clock(at*length),new(BarPlay.Right+6,y-16,84,32),17,Art.Ink);
        Art.Text(g,Clock(length),new(BarTrack.Right+16,y-16,84,32),17,Art.Soft);
        Art.Box(g,new(BarTrack.X,y-4,BarTrack.Width,8),4,Art.Track);
        if(x-BarTrack.X>=8)Art.Box(g,new(BarTrack.X,y-4,x-BarTrack.X,8),4,Art.Focus);
        Art.Box(g,new(x-knob,y-knob,2*knob,2*knob),knob,Art.Ink);
        g.Restore(state);
    }
}
