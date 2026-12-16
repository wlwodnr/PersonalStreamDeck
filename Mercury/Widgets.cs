using System.Drawing.Drawing2D;
using System.Globalization;

sealed class Widgets:IDisposable {
    public static readonly Rectangle VolumeBar=new(72,428,190,54);
    public static readonly Rectangle Mute=new(22,428,50,54);
    public static readonly Rectangle Transport=new(32,359,288,62);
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
    Metrics current;
    public Widgets(TouchPanel window){
        this.window=window;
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
        tick.Tick+=(_,_)=>Refresh();
    }
    public void Start(){tick.Start();Refresh();}
    async void Refresh(){
        if(busy||closed)return;
        busy=true;
        try{
            if(!Sliding)ReadVolume();
            if(counter++%2==0)_=UpdateMedia();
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
        if(id>=PanelLayout.Cpu){
            int i=id-PanelLayout.Cpu;
            int x=458+220*i;
            if(!part.Plain||Details==i)
                Art.Box(g,Rectangle.Inflate(PanelLayout.Defaults[id].Area,-4,0),part.Radius,part.Background,Details==i?part.Highlight:null);
            var r=part.Area;
            bool wide=r.Width>=1.6*r.Height&&!part.Plain;
            if(wide){
                string detail=i switch{
                    0=>$"{Environment.ProcessorCount} 스레드",
                    1=>current.Temp is uint t?$"{t} °C":"그래픽",
                    _=>current.Total>0?$"{current.Used/1073741824d:0.0} GB":"메모리"
                };
                Art.Text(g,Names[i],new(x-4,39,106,36),part.Font(23),ink,"Segoe UI Semibold");
                Art.Text(g,detail,new(x-4,73,106,28),part.Font(15),part.Highlight);
                x-=52;
            }
            float scale=Math.Min(r.Width/120f,r.Height/120f)*(wide?.78f:.92f);
            g.TranslateTransform(x,76);
            g.ScaleTransform(scale*220/r.Width,scale*120/r.Height);
            g.TranslateTransform(-x,-76);
            using var pen=new Pen(Art.C("#383449"),6){StartCap=LineCap.Round,EndCap=LineCap.Round};
            var ring=new Rectangle(x-49,27,98,98);
            g.DrawEllipse(pen,ring);
            int? val=current.At(i);
            if(val>0){pen.Color=part.Highlight;g.DrawArc(pen,ring,-90f,Math.Min(val.Value,100)*3.6f);}
            if(!wide)Art.Text(g,Names[i],new(x-48,44,96,28),part.Font(16),ink,"Segoe UI");
            Art.Text(g,val==null?"—":$"{val}%",new(x-48,wide?55:68,96,42),part.Font(wide?29:25),ink,"Segoe UI");
            return;
        }
        var box=PanelLayout.Defaults[id].Area;
        if(id==0)box.Height-=6;
        if(id==1)box.Height-=7;
        if(id==0&&!part.Plain){
            var image=background;
            if(part.Picture!=""){
                try{image=Art.DecodeImage(part.Picture);}
                catch(Exception ex) when(ex is FormatException or ArgumentException){image=background;}
            }
            using var brush=new TextureBrush(image);
            brush.TranslateTransform(16,16);
            using var path=Art.Shape(box,part.Radius);
            g.FillPath(brush,path);
        }else Art.Box(g,box,part.Radius,part.Background);
        g.TranslateTransform(16,16);
        if(id==0){
            var now=DateTime.Now;
            Art.Text(g,now.ToString("M월 d일 dddd",Korean),new(0,10,320,30),part.Font(17),ink);
            Art.Text(g,now.ToString("HH:mm"),new(0,31,320,83),part.Font(66),ink,"Segoe UI Light");
        }else if(id==1){
            if(player.Cover!=null)g.DrawImage(player.Cover,new Rectangle(24,275,58,58));
            else{
                Art.Box(g,new(24,275,58,58),12,Art.C("#504272"));
                Art.Text(g,"\uE8D6",new(24,275,58,58),26,ink,"Segoe MDL2 Assets");
            }
            Art.Text(g,player.Title,new(88,player.Artist==""?284:273,213,38),part.Font(18),ink);
            if(player.Artist!="")Art.Text(g,player.Artist,new(88,306,213,26),part.Font(14),ink);
            Art.Box(g,new(133,347,54,54),27,part.Highlight);
            for(int i=0;i<3;i++)Art.Text(g,i switch{0=>"\uE892",1=>player.Playing?"\uE769":"\uE768",_=>"\uE893"},
                new(16+96*i,343,96,62),24,ink,"Segoe MDL2 Assets");
        }else{
            int volume=audio.Percent??0;
            Color accent=audio.Muted?ink:part.Highlight;
            Art.Text(g,audio.Muted?"\uE74F":"\uE767",new(6,411,50,56),23,accent,"Segoe MDL2 Assets");
            Art.Box(g,new(67,435,168,8),4,Art.C("#635b79"));
            int length=(int)Math.Round(1.68*volume);
            if(length>0)Art.Box(g,new(67,435,length,8),4,accent);
            if(audio.Percent!=null)Art.Box(g,new(58+length,430,18,18),9,ink);
            Art.Text(g,audio.Percent==null?"—":$"{volume}%",new(243,414,66,48),part.Font(17),ink);
        }
    }
    public void PaintDetails(Graphics g,Color highlight){
        int id=Details;
        Art.Box(g,new(348,148,660,368),14,Art.Panel);
        Art.Text(g,Names[id]+" 사용률",new(367,166,160,40),22,Art.Ink);
        Art.Text(g,"최근 60초",new(773,169,130,36),16,Art.Soft);
        Art.Text(g,"\uE8BB",new(934,155,64,64),19,Art.Ink,"Segoe MDL2 Assets");
        using var line=new Pen(Art.C("#474357"));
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
        closed=true;tick.Dispose();player.Dispose();audio.Dispose();background.Dispose();
        if(!busy)telemetry.Dispose();
    }
}
