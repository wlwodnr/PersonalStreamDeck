using System.Drawing.Drawing2D;
using System.Globalization;

sealed partial class Widgets:IDisposable {
    public static readonly Rectangle VolumeBar=new(72,428,190,54);
    public static readonly Rectangle Mute=new(22,428,50,54);
    public static readonly Rectangle Transport=new(16,353,320,75);
    public static int VolumeAt(int x)=>Math.Clamp((int)Math.Round((x-83)*100d/168),0,100);
    static readonly string[] Names=["CPU","GPU","RAM"];
    static readonly CultureInfo Korean=CultureInfo.GetCultureInfo("ko-KR");
    readonly Telemetry telemetry=new();
    readonly MasterVolume audio=new();
    readonly Player player=new();
    readonly Queue<Metrics> history=new();
    readonly System.Windows.Forms.Timer tick=new(){Interval=1000};
    readonly TouchPanel window;
    readonly Bitmap background;
    bool closed,busy;
    int counter;
    public int Details=-1;
    public bool Sliding;
    // Taps on the balance widget move on from the reading chosen in the editor.
    internal int Metric;
    internal Func<int,bool> Used=_=>true;
    Metrics current;
    public Widgets(TouchPanel window){
        this.window=window;ApplyApp=volumes.Set;
        using var stream=typeof(Widgets).Assembly.GetManifestResourceStream("preview")!;
        using var image=Image.FromStream(stream);
        background=new Bitmap(320,262);
        using var g=Graphics.FromImage(background);
        g.Clear(Art.C("#34264e"));
        g.DrawImage(image,new Rectangle(0,78,320,201),new Rectangle(16,137,320,201),GraphicsUnit.Pixel);
        using var veil=new LinearGradientBrush(new Rectangle(0,77,320,90),Art.C("#34264e"),Color.Transparent,90f);
        g.FillRectangle(veil,0,77,320,90);
        using var fade=new LinearGradientBrush(new Rectangle(0,185,320,78),Color.Transparent,Art.C("#251f39"),90f);
        g.FillRectangle(fade,0,186,320,77);
        animation.Tick+=(_,_)=>Animate();
        tick.Tick+=(_,_)=>Refresh();
    }
    public void Start(){tick.Start();Refresh();}
    async void Refresh(){
        Focus.Poll();
        if(busy||closed)return;
        busy=true;
        try{
            if(!Sliding)ReadVolume();
            if(counter++%2==0)_=UpdateMedia();
            else if(Used(PanelLayout.Mixer))_=UpdateApps();
            var sample=await Task.Run(telemetry.Read);
            if(closed)return;
            Record(sample);
            window.Invalidate();
        }finally{busy=false;if(closed)telemetry.Dispose();}
    }
    async Task UpdateMedia(){
        await player.Refresh();
        if(!closed)window.Invalidate();
    }
    internal void Record(Metrics sample){
        current=sample;history.Enqueue(sample);
        if(history.Count>60)history.Dequeue();
    }
    internal int? ReadVolume()=>audio.Refresh()?audio.Percent:null;
    // The clock repaints every second. Render the cropped, rounded and shaded photo once per size.
    (Bitmap Source,Part Style,Bitmap Face)? face;
    Bitmap ClockFace(Bitmap image,int w,int h,Part part){
        var style=new Part(new(0,0,w,h),Radius:part.Radius,Zoom:part.Zoom,PanX:part.PanX,PanY:part.PanY,Angle:part.Angle);
        if(face is {} f&&ReferenceEquals(f.Source,image)&&f.Style==style)return f.Face;
        face?.Face.Dispose();
        var bmp=new Bitmap(Math.Max(1,w),Math.Max(1,h));
        using(var g=Graphics.FromImage(bmp)){
            Art.Quality(g);
            using var photo=new Bitmap(bmp.Width,bmp.Height);
            using(var p=Graphics.FromImage(photo)){Art.Quality(p);FrameArt.DrawPlaced(p,style.Area,FrameArt.Place(image.Size,style.Area.Size,style,true),image);}
            using var brush=new TextureBrush(photo);
            using var path=Art.Shape(style.Area,part.Radius);
            g.FillPath(brush,path);
            using var shade=new SolidBrush(Color.FromArgb(52,10,8,25));g.FillPath(shade,path);
        }
        face=(image,style,bmp);
        return bmp;
    }
    public bool Volume(int? value){
        bool ok=audio.Adjust(value);
        window.Invalidate();return ok;
    }
    public async Task<bool> TransportKey(int index){
        bool ok=await player.Control(index);
        if(!closed)await UpdateMedia();
        return ok;
    }
    public void Paint(Graphics g,int id,Part part){
        var ink=part.Text;
        int w=part.Area.Width-10,h=part.Area.Height-10;
        var box=new Rectangle(0,0,w,h);
        if(PanelLayout.Repeatable(id)){DrawPhoto(g,id,part,box);return;}
        if(id==PanelLayout.Dusk){Dusk(g,part,w,h,DateTime.Now);return;}
        if(id==PanelLayout.Clock&&!part.Plain&&part.Design==0){
            var image=background;
            if(part.Picture!=""){
                try{image=Art.DecodeImage(part.Picture);}
                catch(Exception ex) when(ex is FormatException or ArgumentException){image=background;}
            }
            g.DrawImage(ClockFace(image,w,h,part),0,0,w,h);
        }else if(id<PanelLayout.Cpu||!part.Plain||Details==id-PanelLayout.Cpu)
            Art.Box(g,box,part.Radius,part.Background,id>=PanelLayout.Cpu&&Details==id-PanelLayout.Cpu?part.Highlight:null);
        if(id==PanelLayout.Balance){Balance(g,part,w,h);return;}
        if(id==PanelLayout.Mixer){Mixer(g,part,w,h);return;}
        if(id==PanelLayout.Focus){Timer(g,part,w,h);return;}
        if(id==PanelLayout.Dial){Dial(g,part,w,h,DateTime.Now);return;}
        if(id==PanelLayout.Calendar){Calendar(g,part,w,h,DateTime.Now);return;}
        if(id>=PanelLayout.Cpu){
            int i=id-PanelLayout.Cpu;
            if(part.Design!=0){
                int y=h/2;
                var valText=current.At(i) is int percent?$"{percent}%":"—";
                Art.Text(g,Names[i],new(0,y-39,w/2,36),part.Font(w<130?14:19),ink);
                Art.Text(g,valText,new(w/2,y-39,w/2,36),part.Font(w<130?16:23),part.Highlight);
                if(part.Design==1){
                    int n=w<130?10:20;
                    for(int k=0;k<n;k++)Art.Box(g,new(10+k*(w-20)/n,y+7,(w-20)/n-2,20),3,k*100<(current.At(i)??0)*n?part.Highlight:Art.Track);
                }else{
                    using var stroke=new Pen(part.Highlight,2);
                    using var baseLine=new Pen(Color.FromArgb(100,part.Highlight));
                    g.DrawLine(baseLine,10,y+31,w-10,y+31);
                    PointF? prev=null;int n=60-history.Count;
                    foreach(var sample in history){
                        var point=new PointF(10+(w-20)*n++/59f,y+31-(sample.At(i)??0)*.29f);
                        if(prev.HasValue)g.DrawLine(stroke,prev.Value,point);prev=point;
                    }
                }
                return;
            }
            bool wide=w>=1.6*h&&!part.Plain;
            if(wide){
                string detail=i switch{
                    0=>$"{Environment.ProcessorCount} 스레드",
                    1=>current.Temp is uint t?$"{t} °C":"그래픽",
                    _=>current.Total>0?$"{current.Used/1073741824d:0.0} GB":"메모리"
                };
                Art.Text(g,Names[i],new(w/2,h/2-32,w/2-8,36),part.Font(21),ink);
                Art.Text(g,detail,new(w/2,h/2+3,w/2-8,28),part.Font(14),part.Highlight);
            }
            float scale=Math.Min(wide?w/2:w,h)/120f;
            g.TranslateTransform(wide?w/4:w/2,h/2);g.ScaleTransform(scale,scale);
            using var pen=new Pen(Art.Track,6){StartCap=LineCap.Round,EndCap=LineCap.Round};
            var ring=new Rectangle(-49,-49,98,98);
            g.DrawEllipse(pen,ring);
            int? val=current.At(i);
            if(val>0){pen.Color=part.Highlight;g.DrawArc(pen,ring,-90f,Math.Min(val.Value,100)*3.6f);}
            if(!wide)Art.Text(g,Names[i],new(-48,-32,96,28),part.Font(17),ink);
            Art.Text(g,val==null?"—":$"{val}%",new(-48,wide?-21:-8,96,42),part.Font(wide?29:25),ink);
        }else if(id==PanelLayout.Clock){
            var now=DateTime.Now;
            int size=Math.Min(part.Font(60),Math.Min(w/3,h/2));
            if(part.Design==1){
                for(int k=0;k<2;k++){
                    var tile=new Rectangle(4+k*w/2,h/2-size/2-7,w/2-8,size+14);
                    Art.Box(g,tile,10,Color.FromArgb(34,255,255,255));
                    Art.Text(g,now.ToString(k==0?"HH":"mm"),tile,(int)(size*.78f),k==0?ink:part.Highlight);
                }
                return;
            }
            if(part.Design==2){
                Art.Text(g,now.ToString("HH:mm"),new(0,h/2-size/2-17,w,size+12),Math.Min(size,w/4),part.Highlight);
                Art.Box(g,new(12,h/2+size/2+3,w-24,4),2,Art.Panel);
                Art.Box(g,new(12,h/2+size/2+3,(w-24)*(now.Second+1)/60,4),2,part.Highlight);return;
            }
            int top=Math.Max(0,(h-size-32)/4);
            Art.Text(g,now.ToString(w<160?"M.d ddd":"M월 d일 dddd",Korean),new(0,top,w,24),part.Font(w<160?12:16),ink);
            Art.Text(g,now.ToString("HH:mm"),new(0,top+23,w,size+14),size,ink);
        }else if(id==PanelLayout.Media){
            bool compact=h<100;
            int y=h*72/100,radius=compact?19:28;
            if(!compact&&part.Design!=2){
                var cover=new Rectangle(14,h/4-28,56,56);
                if(part.Design==1){
                    Art.Box(g,cover,28,Art.Night,part.Highlight);Art.Box(g,Rectangle.Inflate(cover,-18,-18),10,part.Highlight);
                }else if(player.Cover!=null)g.DrawImage(player.Cover,cover);
                else{
                    Art.Box(g,cover,12,Art.Plum);
                    Art.Text(g,"\uE8D6",cover,26,ink,"Segoe MDL2 Assets");
                }
                if(player.Artist!="")Art.Text(g,player.Artist,new(75,h/4,w-80,28),part.Font(14),Art.Soft);
            }
            var title=compact?new Rectangle(6,0,w-12,34):new Rectangle(75,h/4-(player.Artist==""?18:32),w-80,36);
            if(!compact&&part.Design==2)title=new(6,h/4-16,w-12,36);
            Art.Text(g,player.Title,title,part.Font(compact?14:18),ink);
            Art.Box(g,new(w/2-radius,y-radius,2*radius,2*radius),radius,part.Highlight);
            for(int i=0;i<3;i++)Art.Text(g,i switch{0=>"\uE892",1=>player.Playing?"\uE769":"\uE768",_=>"\uE893"},
                new(w*i/3,y-22,w/3,44),compact?18:24,ink,"Segoe MDL2 Assets");
        }else{
            int volume=audio.Percent??0;
            Color accent=audio.Muted?ink:part.Highlight;
            int x=w*67/320,bar=w*168/320;
            Art.Text(g,audio.Muted?"\uE74F":"\uE767",new(0,0,w/5,h),22,accent,"Segoe MDL2 Assets");
            Slider(g,part.Design,x,h/2,bar,volume,accent,audio.Percent==null?null:ink);
            Art.Text(g,audio.Percent==null?"—":$"{volume}%",new(w*3/4,0,w/4,h),part.Font(w<250?14:17),ink);
        }
    }
    static void Slider(Graphics g,int design,int x,int y,int bar,int percent,Color accent,Color? knob){
        if(design==1){
            for(int k=0;k<20;k++)Art.Box(g,new(x+k*bar/20,y-11,bar/20-1,22),2,k*5<percent?accent:Art.Track);
            return;
        }
        Art.Box(g,new(x,y-4,bar,8),4,Art.Track);
        int length=(int)Math.Round(bar*percent/100d);
        if(design==2&&length>0){
            using var gradient=new LinearGradientBrush(new Rectangle(x,y-5,bar,10),Art.Blue,accent,0f);
            using var shape=Art.Shape(new(x,y-4,length,8),4);g.FillPath(gradient,shape);
        }else if(length>0)Art.Box(g,new(x,y-4,length,8),4,accent);
        if(knob is Color color)Art.Box(g,new(x+length-9,y-9,18,18),9,color);
    }
    void Balance(Graphics g,Part part,int w,int h){
        bool low=h<120,wide=w>=300;
        int i=(part.Design+Metric)%3,pad=low?14:18;
        var faint=Color.FromArgb(140,part.Text);
        Art.Label(g,wide||!low?Names[i]+" 사용률":Names[i],new(pad-2,low?8:12,w/2,26),part.Font(15),Art.Soft);
        if(wide)Art.Text(g,"최근 60초",new(w-96,low?8:12,82,26),part.Font(15),Art.Soft);
        int size=low?part.Font(26):Math.Min(part.Font(44),w/5);
        float x=low?wide?112:62:pad,y=low?6:40;
        if(current.Exact(i) is double value){
            // NVML reports whole percentages, so GPU has no decimals.
            string text=value.ToString(i==1?"0":"0.0",CultureInfo.InvariantCulture);
            int dot=text.IndexOf('.');
            x=Art.Run(g,dot<0?text:text[..dot],x,y,size,part.Text);
            Art.Run(g,(dot<0?"":text[dot..])+"%",x,y,size,faint);
        }else Art.Run(g,"—",x,y,size,faint);
        if(!low)for(int k=0;k<3;k++)Art.Box(g,new(w-50+k*12,54,6,6),3,k==i?part.Highlight:Art.Track);
        Trend(g,part,i,w,h,low?h*52/100:Math.Max(h*53/100,y+size+12));
    }
    // The filled chart follows the rounded corners of the card, so it needs no clipping.
    void Trend(Graphics g,Part part,int metric,int w,int h,float top){
        int radius=Math.Min(part.Radius,h/4),n=60-history.Count;
        float bottom=h-Math.Max(radius,8)-2;
        var points=new List<PointF>(60);
        foreach(var sample in history){
            if(sample.Exact(metric) is double value)points.Add(new(w*n/59f,bottom-(bottom-top)*(float)value/100));
            n++;
        }
        if(points.Count<2)return;
        using var line=new GraphicsPath();line.AddLines(points.ToArray());
        using var area=(GraphicsPath)line.Clone();
        float start=points[0].X,end=points[^1].X;
        if(radius>0&&end>w-1)area.AddArc(w-2*radius,h-2*radius,2*radius,2*radius,0,90);else area.AddLine(end,h-1,end,h);
        if(radius>0&&start<radius)area.AddArc(0,h-2*radius,2*radius,2*radius,90,90);else area.AddLine(start,h,start,h-1);
        area.CloseFigure();
        g.FillPath(Art.Brush(Color.FromArgb(51,Art.Blue)),area);
        using var pen=new Pen(part.Highlight,2){LineJoin=LineJoin.Round};
        g.DrawPath(pen,line);
    }
    public void PaintDetails(Graphics g,Color highlight){
        int id=Details;
        Art.Box(g,new(348,148,660,368),12,Art.Panel);
        Art.Text(g,Names[id]+" 사용률",new(367,166,160,40),22,Art.Ink);
        Art.Text(g,"최근 60초",new(773,169,130,36),16,Art.Soft);
        Art.Text(g,"\uE8BB",new(934,155,64,64),19,Art.Ink,"Segoe MDL2 Assets");
        using var line=new Pen(Art.Track);
        for(int i=0;i<=4;i++){
            int y=231+48*i;
            g.DrawLine(line,420,y,980,y);
            Art.Text(g,$"{100-25*i}%",new(354,y-14,66,28),14,Art.Soft);
        }
        using var stroke=new Pen(highlight,3){LineJoin=LineJoin.Round};
        using var dot=new SolidBrush(highlight);
        int n=60-history.Count;
        PointF? previous=null;
        foreach(var sample in history){
            var value=sample.At(id);
            float x=420+560*n++/59f;
            if(value==null){previous=null;continue;}
            var p=new PointF(x,423-1.92f*value.Value);
            if(previous.HasValue)g.DrawLine(stroke,previous.Value,p);
            else g.FillEllipse(dot,x-2,p.Y-2,4,4);
            previous=p;
        }
        string text=current.Detail(id);
        Art.Text(g,text==""?"측정값 없음":text,new(355,442,646,56),19,Art.Ink);
    }
    public void Dispose(){
        animation.Dispose();foreach(var photo in photos.Values)photo.Image?.Dispose();
        closed=true;tick.Dispose();player.Dispose();audio.Dispose();background.Dispose();face?.Face.Dispose();face=null;dusk?.Scene.Dispose();dusk=null;volumes.Dispose();
        if(!busy)telemetry.Dispose();
    }
}
