using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Security.Cryptography;

// A photo, GIF or video in a frame.
sealed class FrameArt:IDisposable {
    static string Folder=>Path.Combine(Deck.Folder,"Frames");
    readonly MemoryStream? bytes;
    readonly Image? image;
    readonly VideoClip? clip;
    readonly long[] ends=[0];
    readonly long start=Environment.TickCount64;
    int frame;
    internal bool Animated=>clip!=null||ends.Length>1;
    internal int Index=>frame;
    // Null until the first frame of a video is ready.
    internal Image? Picture=>clip!=null?clip.Frame:image;
    internal bool Failed=>clip?.Failed==true;
    internal bool Sound {get=>clip?.Sound==true;set{if(clip!=null)clip.Sound=value;}}
    internal bool Playing=>clip?.Playing==true;
    internal VideoClip? Clip=>clip;
    // Paused by the user in the large view.
    bool held;
    internal bool Held {get=>held;set{held=value;clip?.Play(!value);}}
    internal void Play(bool on)=>clip?.Play(on&&!held);
    FrameArt(VideoClip video)=>clip=video;
    FrameArt(byte[] data){
        bytes=new MemoryStream(data,false);
        image=Image.FromStream(bytes);
        try{
            int count=image.FrameDimensionsList.Contains(FrameDimension.Time.Guid)?image.GetFrameCount(FrameDimension.Time):1;
            if((long)image.Width*image.Height>32000000||count>3000)throw new InvalidDataException("이미지 크기나 프레임 수가 너무 커요.");
            ends=new long[count];
            byte[]? times=count>1&&image.PropertyIdList.Contains(0x5100)?image.GetPropertyItem(0x5100)?.Value:null;
            for(int i=0;i<count;i++){
                long delay=times!=null&&times.Length>=4*(i+1)?BitConverter.ToUInt32(times,4*i)*10L:100;
                ends[i]=(i==0?0:ends[i-1])+(delay<20?100:delay);
            }
            if(count==1)PictureLoader.Upright(image);
        }catch{image.Dispose();bytes.Dispose();throw;}
    }
    static byte[] Read(string file){
        if(new FileInfo(file).Length>32*1024*1024)throw new InvalidDataException("32 MB 이하의 이미지를 선택하세요.");
        return File.ReadAllBytes(file);
    }
    public static string Import(string file){
        if(VideoClip.IsVideo(file))return ImportVideo(file);
        var data=Read(file);
        if(PictureLoader.IsAvif(file)||PictureLoader.IsAvif(data))data=PictureLoader.FramePng(data);
        using var test=new FrameArt(data);
        string name=Convert.ToHexString(SHA256.HashData(data))+(test.Animated?".gif":".img");
        Directory.CreateDirectory(Folder);
        string path=Path.Combine(Folder,name);
        if(!File.Exists(path))File.WriteAllBytes(path,data);
        return name;
    }
    internal static FileInfo[] Library(){
        var folder=new DirectoryInfo(Folder);
        if(!folder.Exists)return [];
        return folder.GetFiles().Where(f=>f.Extension is ".img" or ".gif"&&f.Name.Length==68).OrderByDescending(f=>f.LastWriteTimeUtc).ToArray();
    }
    // Videos can be huge, so they play from where they are. The frame keeps the path instead of a copy.
    static string ImportVideo(string file){
        file=Path.GetFullPath(file);
        if(!Task.Run(()=>VideoClip.Playable(file)).GetAwaiter().GetResult())
            throw new InvalidDataException("이 영상은 Windows에서 재생할 수 없어요. MP4(H.264) 영상으로 바꿔서 다시 선택해 주세요.");
        return file;
    }
    internal static bool Original(string asset)=>VideoClip.IsVideo(asset)&&Path.IsPathFullyQualified(asset);
    public static FrameArt Open(string name){
        if(Original(name))return File.Exists(name)?new FrameArt(new VideoClip(name)):throw new FileNotFoundException(name);
        // Earlier versions copied videos into the folder as well. Those copies still play.
        bool video=name.Length>64&&VideoClip.IsVideo(name[64..]);
        if(name.Length<68||!name[..64].All(Uri.IsHexDigit)||!video&&name[64..] is not (".gif" or ".img")||video&&name.LastIndexOf('.')!=64)throw new InvalidDataException();
        string path=Path.Combine(Folder,name);
        if(!video)return new FrameArt(Read(path));
        if(!File.Exists(path))throw new FileNotFoundException(path);
        return new FrameArt(new VideoClip(path));
    }
    internal bool Advance(long elapsed){
        if(ends.Length<2)return false;
        var t=elapsed%ends[^1];
        int next=Array.BinarySearch(ends,t);
        next=next<0?~next:next+1;
        if(frame==next)return false;
        image!.SelectActiveFrame(FrameDimension.Time,next);
        frame=next;return true;
    }
    public bool Tick()=>clip!=null?clip.Tick():Advance(Environment.TickCount64-start);

    // Where the picture goes: its scale, its offset along its own sides, and how far it can move before a gap appears.
    internal readonly record struct Placement(float Scale,float X,float Y,float Angle,float RoomX,float RoomY);
    internal static Placement Place(SizeF picture,SizeF area,Part part,bool cover){
        double a=part.Angle*Math.PI/180,c=Math.Abs(Math.Cos(a)),s=Math.Abs(Math.Sin(a));
        // Size of the area as seen from the rotated picture.
        double w=area.Width*c+area.Height*s,h=area.Width*s+area.Height*c;
        double scale=cover?Math.Max(w/picture.Width,h/picture.Height):
            Math.Min(area.Width/(picture.Width*c+picture.Height*s),area.Height/(picture.Width*s+picture.Height*c));
        scale*=part.Zoom/100d;
        double rx=Math.Max(0,(picture.Width*scale-w)/2),ry=Math.Max(0,(picture.Height*scale-h)/2);
        return new((float)scale,(float)(rx*part.PanX/1000),(float)(ry*part.PanY/1000),part.Angle,(float)rx,(float)ry);
    }
    // Enlarged, the whole picture shows in its own proportions. Only the rotation is kept from the cell.
    internal static Placement Whole(SizeF picture,SizeF area,Part part)=>Place(picture,area,part with{Zoom=100,PanX=0,PanY=0},false);
    internal static void DrawPlaced(Graphics g,RectangleF area,Placement at,Image image){
        var state=g.Save();
        g.PixelOffsetMode=PixelOffsetMode.Half;
        g.TranslateTransform(area.X+area.Width/2,area.Y+area.Height/2);g.RotateTransform(at.Angle);
        // Half a pixel more on each side hides the soft edge that scaling leaves.
        float w=image.Width*at.Scale+1,h=image.Height*at.Scale+1;
        g.DrawImage(image,at.X-w/2,at.Y-h/2,w,h);
        g.Restore(state);
    }
    // p runs from 0, the picture in its cell, to 1, the picture over the whole panel.
    internal static void DrawGrowing(Graphics g,RectangleF cell,RectangleF full,float p,Part part,Image image){
        float Mix(float a,float b)=>a+(b-a)*p;
        float pad=part.Design==2?Math.Max(5,(int)Math.Min(cell.Width,cell.Height)/16):0;
        var start=Place(image.Size,new SizeF(cell.Width-2*pad,cell.Height-2*pad),part,part.Design!=1);
        var end=p>0?Whole(image.Size,full.Size,part):start;
        var at=start with{Scale=Mix(start.Scale,end.Scale),X=Mix(start.X,end.X),Y=Mix(start.Y,end.Y)};
        var box=new RectangleF(Mix(cell.X,full.X),Mix(cell.Y,full.Y),Mix(cell.Width,full.Width),Mix(cell.Height,full.Height));
        int radius=(int)Math.Round(part.Radius*(1-p));
        Art.Box(g,Rectangle.Round(box),radius,Widgets.Mix(part.Background,Art.Night,p));
        pad*=1-p;
        var area=RectangleF.Inflate(box,-pad,-pad);
        using var mask=Art.Shape(Rectangle.Round(area),Math.Max(0,radius-(int)pad));
        var state=g.Save();g.SetClip(mask,CombineMode.Intersect);
        DrawPlaced(g,area,at,image);
        g.Restore(state);
        if(pad>=1){using var pen=new Pen(part.Highlight,2);g.DrawPath(pen,mask);}
    }
    internal static void DrawImage(Graphics g,Rectangle box,Part part,Image image)=>DrawGrowing(g,box,box,0,part,image);

    // A still photo is resampled once per size and style. Moving pictures change, so they are drawn directly.
    Bitmap? still,large;
    (Size,Part)? stillKey;
    public void Draw(Graphics g,Rectangle box,Part part){
        if(clip!=null&&!Large)clip.Need(Shown(Place(clip.Natural,box.Size,part,part.Design!=1),box.Size));
        if(Picture is not Image picture){Art.Box(g,box,part.Radius,part.Background);return;}
        if(Animated||box.Width<1||box.Height<1){DrawImage(g,box,part,picture);return;}
        var key=(box.Size,part with{Area=Rectangle.Empty,Caption=""});
        if(still==null||stillKey!=key){
            still?.Dispose();
            still=new Bitmap(box.Width,box.Height);
            using(var s=Graphics.FromImage(still)){Art.Quality(s);DrawImage(s,new Rectangle(Point.Empty,box.Size),part,picture);}
            stillKey=key;
        }
        g.DrawImage(still,box.X,box.Y,box.Width,box.Height);
    }
    Size Shown(Placement at,Size area)=>clip!.Natural.IsEmpty?area:new((int)(clip.Natural.Width*at.Scale),(int)(clip.Natural.Height*at.Scale));
    // While enlarged, small previews elsewhere must not lower the resolution again.
    internal bool Large {get;set;}
    internal void Enlarge(Part part){
        Large=true;
        if(clip!=null)clip.Need(Shown(Whole(clip.Natural,new(1024,600),part),new(1024,600)));
        else if(!Animated)large??=Shrink(image!,2048);
    }
    internal Image? Enlarged=>large??Picture;
    // A copy in the pixel format that GDI+ draws fastest.
    internal static Bitmap Shrink(Image source,int longest){
        double ratio=Math.Min(1,(double)longest/Math.Max(source.Width,source.Height));
        var copy=new Bitmap(Math.Max(1,(int)(source.Width*ratio)),Math.Max(1,(int)(source.Height*ratio)),PixelFormat.Format32bppPArgb);
        using var g=Graphics.FromImage(copy);
        Art.Quality(g);g.PixelOffsetMode=PixelOffsetMode.Half;g.DrawImage(source,0,0,copy.Width,copy.Height);
        return copy;
    }
    public void Dispose(){still?.Dispose();large?.Dispose();clip?.Dispose();image?.Dispose();bytes?.Dispose();}
}

sealed partial class Widgets {
    readonly Dictionary<int,(string Asset,FrameArt? Image)> photos=new();
    readonly System.Windows.Forms.Timer animation=new(){Interval=32};
    internal event Action? FrameChanged;
    internal Func<int,bool> FrameVisible=_=>true;
    internal Func<int,string,bool> FrameNeeded=(_,_)=>false;
    void Animate(){
        bool changed=false;
        foreach(var (id,photo) in photos){
            if(photo.Image is not {Animated:true} image)continue;
            bool visible=FrameVisible(id);
            image.Play(visible);
            if(!visible||!image.Tick())continue;
            changed=true;
            var area=FrameArea(id);
            if(area.IsEmpty)window.Invalidate();else window.Invalidate(area);
        }
        if(changed)FrameChanged?.Invoke();
    }
    internal void TrimFrames(Part[] parts,bool preview){
        foreach(var i in photos.Keys.ToArray())if((!preview&&parts[i].Hidden||photos[i].Asset!=parts[i].Asset)&&!FrameNeeded(i,photos[i].Asset)){
            photos[i].Image?.Dispose();photos.Remove(i);
        }
        if(!photos.Values.Any(p=>p.Image?.Animated==true))animation.Stop();
    }
    void DrawPhoto(Graphics g,int id,Part part,Rectangle box){
        if(!photos.TryGetValue(id,out var entry)||entry.Asset!=part.Asset){
            entry.Image?.Dispose();
            FrameArt? art=null;
            if(part.Asset!="")try{art=FrameArt.Open(part.Asset);}catch(Exception){}
            photos[id]=entry=(part.Asset,art);
            if(art?.Animated==true)animation.Start();
        }
        if(part.Asset==""){FrameArt.DrawImage(g,box,part,background);return;}
        if(entry.Image is {Failed:false} shown){shown.Draw(g,box,part);return;}
        Art.Box(g,box,part.Radius,part.Background);
        Art.Text(g,"\uE91B",new(0,box.Height/2-33,box.Width,36),26,part.Highlight,"Segoe MDL2 Assets");
        Art.Text(g,"파일 확인",new(0,box.Height/2+4,box.Width,28),14,part.Text);
    }
    internal static string[] Styles(int id)=>id switch{
        PanelLayout.Clock=>["풍경 시계","플립 시계","네온 시계"],
        PanelLayout.Calendar=>["월간 달력","오늘 날짜","이번 주"],
        PanelLayout.Dial=>["클래식","미니멀","숫자판"],
        PanelLayout.Media=>["앨범","레코드","미니멀"],
        PanelLayout.Volume=>["슬라이더","눈금","그라데이션"],
        PanelLayout.Balance=>["CPU부터","GPU부터","RAM부터"],
        PanelLayout.Dusk=>["해 따라가기","항상 노을","항상 밤"],
        PanelLayout.Mixer=>["슬라이더","눈금","그라데이션"],
        PanelLayout.Focus=>["링","막대","숫자"],
        _ when PanelLayout.Repeatable(id)=>["채우기","맞추기","액자"],
        _=>["링","막대","그래프"]
    };
    static void Dial(Graphics g,Part part,int w,int h,DateTime now){
        var state=g.Save();g.TranslateTransform(w/2f,h/2f);
        float r=Math.Min(w,h)*.45f;
        PointF At(double angle,float length)=>new((float)Math.Sin(angle*Math.PI/30)*r*length,-(float)Math.Cos(angle*Math.PI/30)*r*length);
        using var line=new Pen(part.Text,2){StartCap=LineCap.Round,EndCap=LineCap.Round};
        for(int n=0;n<60;n++){
            if(n%5!=0&&part.Design!=0)continue;
            line.Width=n%5==0?2:1;
            line.Color=Color.FromArgb(n%5==0?215:80,part.Text);
            if(part.Design==2){
                var p=At(n,.84f);
                Art.Text(g,(n==0?12:n/5).ToString(),new((int)p.X-20,(int)p.Y-14,40,28),Math.Clamp((int)(r*.2f),10,18),part.Text);
            }else g.DrawLine(line,At(n,n%5==0?.84f:.95f),At(n,1));
        }
        void Hand(double value,float length,float width,Color color){
            line.Color=color;line.Width=width;g.DrawLine(line,At(value,-.07f),At(value,length));
        }
        Hand(now.Hour*5+now.Minute/12d,.5f,Math.Max(3,r*.07f),part.Text);
        Hand(now.Minute+now.Second/60d,.73f,Math.Max(2,r*.045f),part.Text);
        if(part.Design!=1)Hand(now.Second,.88f,1.5f,part.Highlight);
        using var dot=new SolidBrush(part.Highlight);g.FillEllipse(dot,-3,-3,6,6);g.Restore(state);
    }
    static void Calendar(Graphics g,Part p,int w,int h,DateTime now){
        if(p.Design==1||w<200){
            Art.Text(g,now.ToString("M월 ddd",Korean),new(0,h/2-38,w,26),p.Font(15),p.Highlight);
            Art.Text(g,now.Day.ToString(),new(0,h/2-18,w,56),p.Font(38),p.Text);return;
        }
        bool week=p.Design==2||h<150;
        int start=(int)new DateTime(now.Year,now.Month,1).DayOfWeek;
        int days=DateTime.DaysInMonth(now.Year,now.Month);
        int rows=week?1:(days+start+6)/7;
        int dx=(w-16)/7,dy=(h-35)/(rows+1);
        Art.Text(g,now.ToString("yyyy년 M월",Korean),new(0,1,w,32),p.Font(16),p.Text);
        for(int n=0;n<7;n++){
            int x=(w-7*dx)/2+n*dx;
            Art.Text(g,"일월화수목금토"[n].ToString(),new(x,32,dx,dy),12,p.Highlight);
            for(int row=0;row<rows;row++){
                int day=week?now.Day-(int)now.DayOfWeek+n:row*7+n-start+1;
                if(day<1||day>days)continue;
                var cell=new Rectangle(x,32+(row+1)*dy,dx,dy);
                if(day==now.Day)Art.Box(g,cell,99,p.Highlight);
                Art.Text(g,day.ToString(),cell,Math.Clamp(dy-4,12,17),day==now.Day?Art.Night:p.Text);
            }
        }
    }
}
