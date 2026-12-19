using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Diagnostics;

// Drawing helpers run on the UI thread. GDI objects are cached because the touch panel repaints at 60 fps while animating.
static class Art {
    static readonly Dictionary<string,Color> colors=new();
    public static Color C(string s){
        if(!colors.TryGetValue(s,out var c)){
            if(colors.Count>=512)colors.Clear();
            colors[s]=c=ColorTranslator.FromHtml(s);
        }
        return c;
    }
    public static string Hex(Color c)=>$"#{c.R:X2}{c.G:X2}{c.B:X2}";
    public static readonly Color Night=C("#171721"),Panel=C("#1e1e2a"),Ink=C("#ededf3"),Soft=C("#c3c3cc"),Blue=C("#5266eb"),Control=C("#35364a"),
        Hover=C("#464860"),Track=C("#3a3a47"),Slate=C("#70707d"),Focus=C("#9cb4e8"),Plum=C("#4b4876"),Warn=C("#f2afc0");
    static readonly Dictionary<(string,int),Font> fonts=new();
    public static Font Font(int pixels,string family="korean"){
        if(!fonts.TryGetValue((family,pixels),out var f))fonts[(family,pixels)]=f=Fonts.Create(family,pixels);
        return f;
    }
    static readonly Dictionary<int,SolidBrush> brushes=new();
    public static SolidBrush Brush(Color c){
        if(!brushes.TryGetValue(c.ToArgb(),out var b)){
            if(brushes.Count>=256){foreach(var old in brushes.Values)old.Dispose();brushes.Clear();}
            brushes[c.ToArgb()]=b=new SolidBrush(c);
        }
        return b;
    }
    static readonly StringFormat centered=new(){Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center,
        FormatFlags=StringFormatFlags.NoWrap,Trimming=StringTrimming.EllipsisCharacter};
    public static void Quality(Graphics g){
        g.SmoothingMode=SmoothingMode.AntiAlias;
        g.TextRenderingHint=TextRenderingHint.AntiAlias;
        g.InterpolationMode=InterpolationMode.HighQualityBicubic;
    }
    public static GraphicsPath Shape(Rectangle r,int radius){
        int d=Math.Min(Math.Min(r.Width,r.Height),radius*2);
        var p=new GraphicsPath();
        if(d<2)p.AddRectangle(r);
        else{
            p.AddArc(r.X,r.Y,d,d,180,90);p.AddArc(r.Right-d,r.Y,d,d,270,90);
            p.AddArc(r.Right-d,r.Bottom-d,d,d,0,90);p.AddArc(r.X,r.Bottom-d,d,d,90,90);
            p.CloseFigure();
        }
        return p;
    }
    public static void Box(Graphics g,Rectangle r,int radius,Color c,Color? stroke=null){
        using var p=Shape(r,radius);
        g.FillPath(Brush(c),p);
        if(stroke.HasValue){using var pen=new Pen(stroke.Value,2);g.DrawPath(pen,p);}
    }
    public static void Text(Graphics g,string text,Rectangle r,int size,Color c,string? font=null)=>
        g.DrawString(text,Font(size,font??Fonts.For(text)),Brush(c),r,centered);
    static readonly StringFormat leading=new(){LineAlignment=StringAlignment.Center,FormatFlags=StringFormatFlags.NoWrap,Trimming=StringTrimming.EllipsisCharacter};
    public static void Label(Graphics g,string text,Rectangle r,int size,Color c)=>g.DrawString(text,Font(size,Fonts.For(text)),Brush(c),r,leading);
    static readonly StringFormat tight=new(StringFormat.GenericTypographic){FormatFlags=StringFormatFlags.NoWrap|StringFormatFlags.NoClip};
    // Draws at an exact position and returns where the text ends, so two colors can share a line.
    public static float Run(Graphics g,string text,float x,float y,int size,Color c){
        var font=Font(size,Fonts.For(text));
        g.DrawString(text,font,Brush(c),x,y,tight);
        return x+g.MeasureString(text,font,PointF.Empty,tight).Width;
    }
    // Base64 images are long strings. Look them up by reference first so a repaint does not hash every image again.
    static readonly Dictionary<string,Bitmap> byReference=new(ReferenceEqualityComparer.Instance);
    static readonly Dictionary<string,Bitmap> images=new();
    static readonly Dictionary<(Bitmap,int,int),Bitmap> scaled=new();
    public static Bitmap DecodeImage(string data){
        if(byReference.TryGetValue(data,out var img))return img;
        if(!images.TryGetValue(data,out img)){
            if(images.Count>=96)ClearImages();
            using var ms=new MemoryStream(Convert.FromBase64String(data));
            using var source=Image.FromStream(ms);
            images[data]=img=new Bitmap(source);
        }
        if(byReference.Count>=1024)byReference.Clear();
        byReference[data]=img;
        return img;
    }
    static void ClearImages(){
        foreach(var b in scaled.Values)b.Dispose();
        foreach(var b in images.Values)b.Dispose();
        scaled.Clear();images.Clear();byReference.Clear();
    }
    // Resample once per size instead of running bicubic scaling on every frame.
    public static Bitmap Scaled(Bitmap source,int w,int h){
        if(w<1||h<1||source.Width==w&&source.Height==h)return source;
        if(!scaled.TryGetValue((source,w,h),out var bmp)){
            if(scaled.Count>=256){foreach(var b in scaled.Values)b.Dispose();scaled.Clear();}
            bmp=new Bitmap(w,h);
            using(var g=Graphics.FromImage(bmp)){Quality(g);g.DrawImage(source,0,0,w,h);}
            scaled[(source,w,h)]=bmp;
        }
        return bmp;
    }
    // Fit an image into a width x height PNG and return it as Base64. Cover crops, otherwise the image keeps a margin.
    public static string Thumbnail(Image src,int width,int height,bool cover=false,int margin=0){
        using var bmp=new Bitmap(width,height);
        using(var g=Graphics.FromImage(bmp)){
            Quality(g);
            float fx=(float)(width-2*margin)/src.Width,fy=(float)(height-2*margin)/src.Height;
            float scale=cover?Math.Max(fx,fy):Math.Min(fx,fy);
            float w=src.Width*scale,h=src.Height*scale;
            g.DrawImage(src,(width-w)/2,(height-h)/2,w,h);
        }
        return Png(bmp);
    }
    public static string Jpeg(Image image){
        using var ms=new MemoryStream();
        using var options=new System.Drawing.Imaging.EncoderParameters(1);
        options.Param[0]=new(System.Drawing.Imaging.Encoder.Quality,90L);
        image.Save(ms,System.Drawing.Imaging.ImageCodecInfo.GetImageEncoders().First(c=>c.MimeType=="image/jpeg"),options);
        return Convert.ToBase64String(ms.ToArray());
    }
    public static string Png(Image image){
        using var ms=new MemoryStream();
        image.Save(ms,System.Drawing.Imaging.ImageFormat.Png);
        return Convert.ToBase64String(ms.ToArray());
    }
    public static void Key(Graphics g,Rectangle r,Tile t,bool selected,bool editor){
        if(t.Empty){
            if(editor||selected){
                Box(g,r,12,Panel,selected?Focus:null);
                Text(g,"+",r,24,Soft);
            }
            return;
        }
        var ink=C(t.Ink);
        Box(g,r,t.Radius,C(t.Fill),selected?Focus:null);
        bool icon=(t.Style!=2||t.Name=="") && (t.Icon!=0||t.Image!="");
        bool caption=(t.Style!=1||!icon) && t.Name!="";
        int gap=caption&&icon? t.Size+10:0;
        int side=Math.Min(62,Math.Min(r.Width-12,r.Height-gap-10));
        int cy=r.Y+(r.Height-gap)/2+2;
        if(icon){
            var area=new Rectangle(r.X+(r.Width-side)/2,cy-side/2,side,side);
            if(t.Image!=""){
                var picture=Scaled(DecodeImage(t.Image),side,side);
                g.DrawImage(picture,area);
            }else if(t.Icon==2){
                using var pen=new Pen(ink,2){LineJoin=LineJoin.Round};
                int x=r.X+r.Width/2,w=side*35/100,h=side/4;
                g.DrawPolygon(pen,new Point[]{new(x-w,cy-h),new(x-3,cy-h),new(x+1,cy-h+4),new(x+w,cy-h+4),new(x+w,cy+h),new(x-w,cy+h)});
            }else Text(g,((char)Tile.Glyphs[t.Icon]).ToString(),new Rectangle(r.X,cy-side/2,r.Width,side),Math.Max(14,(int)(side*.72)),ink,"Segoe MDL2 Assets");
        }
        if(caption)Text(g,t.Name,icon?new Rectangle(r.X+3,r.Bottom-gap-5,r.Width-6,gap):Rectangle.Inflate(r,-4,0),t.Size,ink);
        if(!caption&&!icon)Text(g,"•",r,24,ink);
    }
}

partial class DisplayView:IDisposable {
    readonly TouchPanel window=new();
    readonly System.Windows.Forms.Timer hold=new(){Interval=700};
    internal HomeEditor? Home;
    internal Guide? Guide;
    internal void StartGuide(){
        CancelGesture();
        Guide=new Guide(Guide.PanelPages(Compose()),new Size(1024,600),true,()=>Guide=null);
        Guide.Mark("panel");
    }
    internal Func<Part[],bool>? SaveHome;
    bool CanArrange(Point point){
        if(Editing||Draft!=null||widgets.Details>=0)return false;
        int id=PanelLayout.Hit(Compose(),point);
        return id is not (PanelLayout.Volume or PanelLayout.Ram or PanelLayout.Focus);
    }
    internal Part[] Compose()=>PanelLayout.Compose(Data.Layout,Data.Profiles[Current]);
    internal string? LayoutError(Part[] parts,bool pin=false)=>PanelLayout.Error(parts)??PanelLayout.Conflict(Data,Current,parts,pin);
    internal bool Pinned(int id)=>id<PanelLayout.Buttons&&!Data.Profiles[Current].Own.ContainsKey(id)&&(!Data.Layout[id].Hidden||Draft?[id].Interaction!=null);
    // A new item needs an ID that no other profile shows.
    internal int Allocate(Part[] parts,int template)=>PanelLayout.Allocate(parts.Select((p,i)=>
        i<PanelLayout.Buttons&&p.Hidden&&Data.Profiles.Any(x=>x.Own.TryGetValue(i,out var own)&&!own.Hidden)?p with{Hidden=false}:p).ToArray(),template);
    // Animated pictures advance only while visible. Other profiles' pictures stay loaded for the next slide.
    bool FrameVisible(int id)=>Viewing?id==viewId:offset!=0||Home?.PreviewFrames==true||!(Home?.Parts??Draft??Compose())[id].Hidden;
    bool FrameNeeded(int id,string asset)=>Data.Profiles.Any(p=>p.Own.TryGetValue(id,out var own)&&!own.Hidden&&own.Asset==asset);
    bool Used(int id)=>Home!=null||!Data.Layout[id].Hidden||Data.Profiles.Any(p=>p.Own.TryGetValue(id,out var own)&&!own.Hidden);
    internal void FitButtons(Part[] parts)=>PanelLayout.FitButtons(parts,Data.Profiles[Current]);
    internal string PartName(int i,Part[] parts)=>parts[i].Interaction?.Name is {Length:>0} name?name:
        parts[i].Interaction!=null?"버튼":parts[i].Caption is {Length:>0} title?title:PanelLayout.Label(i);
    internal void StartHome(){
        hold.Stop();
        if(origin is not Point p||moved||!CanArrange(p))return;
        CancelGesture();
        Home=new HomeEditor(this,PanelLayout.Hit(Compose(),p));
        window.Invalidate();
    }
    internal readonly Widgets widgets;
    int? lastVolume;
    readonly System.Windows.Forms.Timer timer=new(){Interval=16};
    readonly Stopwatch clock=new();
    Point? origin;
    bool moved;
    int maxTravel;
    IntPtr target;
    internal readonly ShortcutQueue shortcuts;
    internal readonly StepRunner runner;
    internal readonly AppFollower follower;
    // Nothing is being touched, shown on top or moving.
    internal bool Idle=>!Editing&&Home==null&&Guide==null&&!Viewing&&origin==null&&offset==0&&widgets.Details<0;
    internal long touchStart;
    long nextCleanup;
    bool cleaning;
    internal Func<Task<string>> Cleanup=()=>Task.Run(MemoryCleanup.Run);
    int offset,initial,pressed=-1;
    string message="";
    long until;
    public Deck Data=new();
    public Part[]? Draft;
    Part[] Layout=>Draft??Compose();
    // The app whose slider is being dragged, or null for the master volume.
    string? slideApp;
    static Point Local(Part part,Point p)=>new(p.X-part.Area.X-5,p.Y-part.Area.Y-5);
    int SlideValue(Point p){
        var parts=Layout;
        return slideApp!=null?Widgets.AppPercent(parts[PanelLayout.Mixer],Local(parts[PanelLayout.Mixer],p)):
            Widgets.VolumeAt(PanelLayout.Map(parts,PanelLayout.Volume,p).X);
    }
    bool Slides(Point p){
        slideApp=null;
        if(widgets.Details>=0)return false;
        var parts=Layout;int id=PanelLayout.Hit(parts,p);
        if(id==PanelLayout.Mixer&&widgets.AppAt(parts[id],Local(parts[id],p)) is {Bar:true} row)slideApp=row.App.Name;
        return slideApp!=null||id==PanelLayout.Volume&&Widgets.VolumeBar.Contains(PanelLayout.Map(parts,id,p));
    }
    public int Current;
    public Action<int>? Changed;
    public bool Editing=true;
    public TouchPanel Window=>window;
    public DisplayView(){
        widgets=new(window){FrameVisible=FrameVisible,FrameNeeded=FrameNeeded,Used=Used,FrameArea=FrameArea};
        viewTimer.Tick+=(_,_)=>StepViewer();
        tapTimer.Tick+=(_,_)=>{tapTimer.Stop();if(Viewing)ToggleViewer();};
        barTimer.Tick+=(_,_)=>StepBar();
        widgets.Focus.Saved=SaveWork;
        widgets.Focus.Finished=text=>{
            Chime();
            if(origin==null&&!Editing&&Home==null&&Guide==null)Banner(text,6000);
            window.Invalidate();
        };
        shortcuts=new(window,text=>{if(origin==null&&!Editing)Feedback(text);});
        runner=new(shortcuts,window,()=>!Editing&&Home==null&&Guide==null,text=>{if(origin==null&&!Editing)Banner(text,4000);});
        follower=new(this);
        window.Text="Mercury · 터치 패널";
        window.FormBorderStyle=FormBorderStyle.None;
        window.ShowInTaskbar=false;
        window.StartPosition=FormStartPosition.Manual;
        window.Paint+=PaintPanel;
        hold.Tick+=(_,_)=>StartHome();
        window.MouseDown+=(_,e)=>{
            if(e.Button!=MouseButtons.Left)return;
            if(Guide!=null){Guide.Down(e.Location);return;}
            if(Viewing){ViewerDown(e.Location);return;}
            if(Home!=null){Home.Down(e.Location);return;}
            widgets.Sliding=Slides(e.Location);
            if(!widgets.Sliding&&CanArrange(e.Location))hold.Start();
            target=shortcuts.Foreground();
            maxTravel=0;
            touchStart=Environment.TickCount64;
            lastVolume=null;
            origin=e.Location;moved=false;offset=0;slideFrom=-1;initial=0;pressed=-1;message="";timer.Stop();window.Invalidate();
        };
        window.MouseCaptureChanged+=(_,_)=>{if(!window.Capture){viewDown=false;EndSeek();Home?.Interrupt();if(origin!=null)CancelGesture();}};
        window.MouseMove+=(_,e)=>{if(Viewing)ViewerMove(e.Location);else if(Home!=null)Home.Move(e.Location);else if(origin!=null)Drag(e.Location);};
        window.MouseUp+=(_,e)=>{if(e.Button!=MouseButtons.Left)return;
            hold.Stop();
            if(Guide!=null){Guide.Up(e.Location);window.Invalidate();return;}
            if(Viewing){if(viewDown)ViewerUp(e.Location);viewDown=false;return;}
            if(Home!=null)Home.Up(e.Location);else if(origin!=null)Release(e.Location);};
        timer.Tick+=(_,_)=>{
            double t=Math.Min(1,clock.Elapsed.TotalMilliseconds/160.0);
            offset=(int)(initial*Math.Pow(1-t,3));
            long left=until-Environment.TickCount64;
            if(t>=1){
                // Once the slide settles, wait for the message to expire without repainting every frame.
                if(left<=0){timer.Stop();pressed=-1;message="";}
                else timer.Interval=(int)Math.Min(left,int.MaxValue);
            }
            window.Invalidate();
        };
    }
    public void CancelGesture(){CloseViewer();hold.Stop();Home=null;Guide=null;shortcuts.Clear();widgets.Details=-1;widgets.Metric=0;widgets.Focus.Discard();widgets.Sliding=false;origin=null;offset=initial=0;pressed=-1;message="";timer.Stop();window.Invalidate();}
    // Show feedback or a pressed state until the given time. initial is the slide offset to animate back from.
    void Animate(long duration,int from=0){
        until=duration<0?0:Environment.TickCount64+duration;initial=from;slideFrom=-1;
        clock.Restart();timer.Interval=16;timer.Start();window.Invalidate();
    }
    public void Open(Screen screen){window.Bounds=screen.Bounds;window.Show();widgets.Start();follower.Start();}
    void Drag(Point point){
        var a=origin!.Value;
        if(widgets.Sliding){
            int value=SlideValue(point);
            if(!Editing&&lastVolume!=value&&(slideApp!=null?widgets.SetApp(slideApp,value):widgets.Volume(value)))lastVolume=value;
            return;
        }
        int x=a.X-point.X,y=Math.Abs(a.Y-point.Y);
        maxTravel=Math.Max(maxTravel,Math.Max(Math.Abs(x),y));
        moved|=maxTravel>12;
        if(!moved)return;
        hold.Stop();
        if(maxTravel>=48)widgets.Details=-1;
        offset=Math.Abs(x)>1.5*y?Math.Clamp(x,-672,672):0;
        if(Current+Math.Sign(x) is <0 or >2)offset=Math.Clamp(offset/5,-32,32);
        window.Invalidate();
    }
    // The profile that slides out when the new one is not next to it.
    int slideFrom=-1;
    internal void SlideTo(int profile){
        if(profile==Current)return;
        int from=Current;
        widgets.Focus.Commit();
        Current=profile;offset=Math.Sign(from-profile)*672;
        Changed?.Invoke(Current);
        Animate(-1,offset);slideFrom=from;
    }
    bool SameShortcut(Point start,Point end){
        if(widgets.Details>=0||maxTravel>32)return false;
        var parts=Compose();
        int i=PanelLayout.Hit(parts,start);
        return i>=0&&PanelLayout.Hit(parts,end)==i&&parts[i].Interaction?.Action>=3;
    }
    void Release(Point point){
        var a=origin!.Value;
        Drag(point);origin=null;
        if(widgets.Sliding){
            widgets.Sliding=false;
            if(Editing)Feedback("사용 모드에서 음량을 조절할 수 있어요");
            else if(lastVolume!=SlideValue(point))Feedback(slideApp!=null?"앱이 종료되어 조절할 수 없어요":"오디오 출력 장치를 확인하세요");
            return;
        }
        if(!moved||SameShortcut(a,point)){offset=0;Tap(a);return;}
        int delta=Math.Sign(offset);
        if(Math.Abs(offset)>=48 && Current+delta is >=0 and <=2){
            widgets.Focus.Commit();
            Current+=delta;offset-=delta*672;
            Changed?.Invoke(Current);
        }
        Animate(-1,offset);
    }
    bool asBanner;
    void Feedback(string text,bool banner=false){
        asBanner=banner;
        message=text;Animate(950);
    }
    async Task CleanMemory(){
        if(cleaning){Feedback("메모리 정리 중…",true);return;}
        long wait=nextCleanup-Environment.TickCount64;
        if(wait>0){Feedback($"{(wait+999)/1000}초 후 다시 정리할 수 있어요",true);return;}
        cleaning=true;
        Feedback("메모리 정리 중…",true);
        string result;
        try{result=await Cleanup();}
        catch(Exception){result="메모리 정리 실패";}
        finally{cleaning=false;nextCleanup=Environment.TickCount64+10000;}
        if(!window.IsDisposed&&origin==null&&!Editing){
            Banner(result,4500);
        }
    }
    void Banner(string text,long duration){asBanner=true;message=text;Animate(duration);}
    internal Action Chime=System.Media.SystemSounds.Asterisk.Play;
    void SaveWork(int minutes){
        var parts=Compose();
        if(parts[PanelLayout.Focus].Hidden)return;
        parts[PanelLayout.Focus]=parts[PanelLayout.Focus] with{Work=minutes};
        if(SaveHome?.Invoke(parts)!=true)Feedback("저장하지 못했어요");
        window.Invalidate();
    }
    void TapFocus(Part part,Point p){
        if(Editing){Feedback("사용 모드에서 타이머를 시작할 수 있어요");return;}
        var timer=widgets.Focus;
        bool held=Environment.TickCount64-touchStart>=600;
        if(timer.Draft!=null){if(held)timer.Commit();else timer.Step(p.X<(part.Area.Width-10)/2?-1:1);}
        else if(!held)timer.Toggle(part);
        else if(timer.Active)timer.Reset();
        else timer.Edit(part.Work);
        window.Invalidate();
    }
    void TapMixer(Part part,Point p){
        if(widgets.AppAt(part,p) is not {Bar:false} row)return;
        if(Editing)Feedback("사용 모드에서 앱 음량을 조절할 수 있어요");
        else widgets.SetApp(row.App.Name,null);
    }
    async void Tap(Point p){
        var parts=Draft??Compose();
        int id=PanelLayout.Hit(parts,p);
        if(widgets.Details>=0&&(new Rectangle(348,148,660,368).Contains(p)||id<PanelLayout.Cpu||id>PanelLayout.Ram)){
            widgets.Details=-1;window.Invalidate();return;
        }
        if(id<0)return;
        if(parts[id].Interaction is Tile tile){RunButton(id,tile);return;}
        if(id==PanelLayout.Focus){TapFocus(parts[id],Local(parts[id],p));return;}
        if(id==PanelLayout.Mixer){TapMixer(parts[id],Local(parts[id],p));return;}
        if(id==PanelLayout.Balance){widgets.Metric++;window.Invalidate();return;}
        if(PanelLayout.Repeatable(id)){OpenViewer(id,parts);return;}
        if(id>=PanelLayout.Frame)return;
        p=PanelLayout.Map(parts,id,p);
        if(id is >=PanelLayout.Cpu and <=PanelLayout.Ram){
            if(id==PanelLayout.Ram&&!Editing&&Environment.TickCount64-touchStart<600){
                widgets.Details=-1;
                await CleanMemory();return;
            }
            int index=id-PanelLayout.Cpu;
            widgets.Details=widgets.Details==index?-1:index;
            window.Invalidate();return;
        }
        if(Widgets.Mute.Contains(p)||Widgets.Transport.Contains(p)){
            if(Editing){Feedback("사용 모드에서 미디어를 제어할 수 있어요");return;}
            if(Widgets.Mute.Contains(p)){
                if(!widgets.Volume(null))Feedback("오디오 출력 장치를 확인하세요");
            }else if(!await widgets.TransportKey((p.X-Widgets.Transport.Left)*3/Widgets.Transport.Width)&&!window.IsDisposed&&origin==null)
                Feedback("재생 앱에서 지원하지 않는 동작이에요");
            return;
        }
    }
    void RunButton(int index,Tile tile){
        if(tile.Empty)return;
        pressed=index;
        if(!Editing&&tile.Action is 3 or 4){
            shortcuts.Enqueue(tile,target);
            Animate(200);
            return;
        }
        if(!Editing&&tile.Action==5&&Actions.Validate(tile)==null){
            if(!runner.Active){runner.Start(tile,index,Current,target);Feedback(tile.Name);}
            else if(runner.Runs(index,Pinned(index)?null:Current)){runner.Stop();pressed=-1;Feedback("실행을 멈췄어요");}
            else{pressed=-1;Feedback("다른 동작이 실행 중이에요");}
            return;
        }
        asBanner=false;
        try{message=Editing?"편집 중 · 실행 안 함":Actions.Run(tile);}
        catch(Exception ex){message=ex.Message;}
        Animate(650);
    }
    void PaintPanel(object? sender,PaintEventArgs e){
        var g=e.Graphics;Art.Quality(g);
        g.Clear(Art.Night);
        widgets.TrimFrames(Home?.Parts??Draft??Layout,Home?.PreviewFrames==true);
        if(Viewing)PaintViewer(g);else if(Home!=null)Home.Paint(g);else Render(g,Draft??Compose());
        Guide?.Paint(g);
    }
    internal void Render(Graphics g,Part[] parts){
        void Item(int i,Part part,bool down){
            if(!g.IsVisible(part.Area))return; // Moving pictures repaint only their own cell.
            if(part.Interaction is Tile tile){Art.Key(g,Rectangle.Inflate(part.Area,-5,-5),tile,down,false);return;}
            PanelLayout.Draw(g,i,part,()=>{
                if(PanelLayout.Optional(i))widgets.Paint(g,i,part);
                else if(i==PanelLayout.Profiles)DrawProfiles(g,part);
            });
        }
        // Profile buttons and unpinned items move with the finger.
        void Page(Part[] items,int profile,int dx){
            var own=Data.Profiles[profile].Own;
            for(int i=0;i<items.Length;i++){
                var part=items[i];
                if(part.Hidden||part.Area.IsEmpty||i<PanelLayout.Buttons&&!own.ContainsKey(i))continue;
                if(dx!=0)part=part with{Area=part.Area with{X=part.Area.X+dx}};
                Item(i,part,profile==Current&&pressed==i||runner.Runs(i,profile));
            }
        }
        int shift=offset*1024/672;
        Page(parts,Current,-shift);
        int neighbor=slideFrom>=0?slideFrom:Current+Math.Sign(shift);
        if(shift!=0&&neighbor is >=0 and <3)
            Page(PanelLayout.Compose(Data.Layout,Data.Profiles[neighbor]),neighbor,Math.Sign(shift)*1024-shift);
        for(int i=0;i<PanelLayout.Buttons;i++)
            if(!parts[i].Hidden&&Pinned(i))Item(i,parts[i],pressed==i||runner.Runs(i,null));
        if(widgets.Details>=0)widgets.PaintDetails(g,parts[3+widgets.Details].Highlight);
        DrawBanner(g);
    }
    void DrawBanner(Graphics g){
        if(!asBanner||message=="")return;
        Rectangle banner=new(212,516,600,64);
        Art.Box(g,banner,12,Art.Panel,Art.Ink);
        Art.Text(g,message,banner,22,Art.Ink);
    }
    void DrawProfiles(Graphics g,Part part){
        int w=part.Area.Width-10,h=part.Area.Height-10;
        Art.Box(g,new(0,0,w,h),part.Radius,part.Background);
        Art.Box(g,new(Math.Clamp((Current*672+offset*(slideFrom>=0?Math.Abs(slideFrom-Current):1))*w/2016,0,w-w/3),0,w/3,h),part.Radius,part.Highlight);
        for(int i=0;i<3;i++)Art.Text(g,Deck.Names[i],new(w*i/3,0,w/3,h),part.Font(20),part.Text);
        if(!asBanner&&message!=""){Art.Box(g,new(0,0,w,h),part.Radius,Art.Panel);Art.Text(g,message,new(6,0,w-12,h),18,Art.Ink);}
    }
    public void Dispose(){CloseViewer();viewTimer.Dispose();hold.Dispose();follower.Dispose();runner.Dispose();shortcuts.Dispose();timer.Dispose();widgets.Dispose();window.Dispose();}
}
