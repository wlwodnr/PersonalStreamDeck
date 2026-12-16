using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Diagnostics;

static class Art {
    public static Color C(string s)=>ColorTranslator.FromHtml(s);
    public static readonly Color Night=C("#171721"),Panel=C("#222231"),Ink=C("#ededf3"),Soft=C("#c3c3cc"),Blue=C("#5266eb");
    public static void Quality(Graphics g){
        g.SmoothingMode=SmoothingMode.AntiAlias;
        g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;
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
        using var b=new SolidBrush(c);g.FillPath(b,p);
        if(stroke.HasValue){using var pen=new Pen(stroke.Value,2);g.DrawPath(pen,p);}
    }
    public static void Text(Graphics g,string text,Rectangle r,int size,Color c,string font="Malgun Gothic"){
        using var f=new Font(font,size,FontStyle.Regular,GraphicsUnit.Pixel);
        using var b=new SolidBrush(c);
        using var fmt=new StringFormat{Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center,
            FormatFlags=StringFormatFlags.NoWrap,Trimming=StringTrimming.EllipsisCharacter};
        g.DrawString(text,f,b,r,fmt);
    }
    static readonly Dictionary<string,Bitmap> images=new();
    public static Bitmap DecodeImage(string data){
        if(!images.TryGetValue(data,out var img)){
            using var ms=new MemoryStream(Convert.FromBase64String(data));
            using var source=Image.FromStream(ms);
            if(images.Count>=32){
                var oldest=images.First();
                images.Remove(oldest.Key);oldest.Value.Dispose();
            }
            images[data]=img=new Bitmap(source);
        }
        return img;
    }
    public static void Key(Graphics g,Rectangle r,Tile t,bool selected,bool editor){
        if(t.Empty){
            if(editor||selected){
                Box(g,r,12,Panel,selected?Blue:null);
                Text(g,"+",r,24,Soft);
            }
            return;
        }
        var ink=C(t.Ink);
        Box(g,r,t.Radius,C(t.Fill),selected?C("#b6beff"):null);
        bool icon=(t.Style!=2||t.Name=="") && (t.Icon!=0||t.Image!="");
        bool caption=(t.Style!=1||!icon) && t.Name!="";
        int gap=caption&&icon? t.Size+10:0;
        int side=Math.Min(62,Math.Min(r.Width-12,r.Height-gap-10));
        int cy=r.Y+(r.Height-gap)/2+2;
        if(icon){
            var area=new Rectangle(r.X+(r.Width-side)/2,cy-side/2,side,side);
            if(t.Image!=""){
                g.DrawImage(DecodeImage(t.Image),area);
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

class Board:Control {
    public Profile Model=new();
    public List<Slot> Slots=new();
    public int Selected=-1;
    public Action<int>? Pick;
    public Action<int,int>? Swap;
    int from=-1,over=-1;
    Point start;
    public Board(){DoubleBuffered=true;Size=new(660,368);Cursor=Cursors.Hand;BackColor=Art.Night;}
    protected override void OnPaint(PaintEventArgs e){
        Art.Quality(e.Graphics);
        foreach(var s in Slots)Art.Key(e.Graphics,s.Rect,Model.Tiles[s.Index],s.Index==Selected||s.Index==over,true);
    }
    int At(Point p)=>Slots.Find(s=>s.Rect.Contains(p))?.Index??-1;
    protected override void OnMouseDown(MouseEventArgs e){
        if(e.Button!=MouseButtons.Left)return;
        start=e.Location;from=At(start);if(from>=0)Pick?.Invoke(from);
    }
    protected override void OnMouseMove(MouseEventArgs e){
        if(from<0 || e.Button!=MouseButtons.Left)return;
        if(Math.Abs(start.X-e.X)+Math.Abs(start.Y-e.Y)<7)return;
        over=At(e.Location);Cursor=Cursors.SizeAll;Invalidate();
    }
    protected override void OnMouseUp(MouseEventArgs e){
        int to=At(e.Location);
        if(from>=0 && over>=0 && to>=0 && to!=from)Swap?.Invoke(from,to);
        ClearDrag();
    }
    void ClearDrag(){from=over=-1;Cursor=Cursors.Hand;Invalidate();}
    protected override void OnMouseCaptureChanged(EventArgs e){if(!Capture)ClearDrag();}
}

class DisplayView:IDisposable {
    readonly TouchPanel window=new();
    internal readonly Widgets widgets;
    int? lastVolume;
    readonly System.Windows.Forms.Timer timer=new(){Interval=16};
    readonly Stopwatch clock=new();
    Point? origin;
    bool moved;
    int maxTravel;
    IntPtr target;
    internal readonly ShortcutQueue shortcuts;
    internal long touchStart;
    long nextCleanup;
    bool cleaning;
    internal Func<Task<string>> Cleanup=()=>Task.Run(MemoryCleanup.Run);
    int offset,initial,pressed=-1;
    string message="";
    long until;
    public Deck Data=new();
    public Part[]? Draft;
    Part[] Layout=>Draft??Data.Layout;
    int VolumeX(Point p)=>PanelLayout.Map(Layout,PanelLayout.Volume,p).X;
    public int Current;
    public int[] Pages=new int[3];
    public Action<int,int>? Changed;
    public bool Editing=true;
    public TouchPanel Window=>window;
    public DisplayView(){
        widgets=new(window);
        shortcuts=new(window,text=>{if(origin==null&&!Editing)Feedback(text);});
        window.Text="Mercury · 터치 패널";
        window.FormBorderStyle=FormBorderStyle.None;
        window.ShowInTaskbar=false;
        window.StartPosition=FormStartPosition.Manual;
        window.Paint+=PaintPanel;
        window.MouseDown+=(_,e)=>{
            if(e.Button!=MouseButtons.Left)return;
            widgets.Sliding=PanelLayout.Hit(Layout,e.Location)==PanelLayout.Volume&&Widgets.VolumeBar.Contains(PanelLayout.Map(Layout,PanelLayout.Volume,e.Location));
            target=shortcuts.Foreground();
            maxTravel=0;
            touchStart=Environment.TickCount64;
            lastVolume=null;
            origin=e.Location;moved=false;offset=0;initial=0;pressed=-1;message="";timer.Stop();window.Invalidate();
        };
        window.MouseCaptureChanged+=(_,_)=>{if(origin!=null&&!window.Capture)CancelGesture();};
        window.MouseMove+=(_,e)=>{if(origin!=null)Drag(e.Location);};
        window.MouseUp+=(_,e)=>{if(origin!=null&&e.Button==MouseButtons.Left)Release(e.Location);};
        timer.Tick+=(_,_)=>{
            double t=Math.Min(1,clock.Elapsed.TotalMilliseconds/160.0);
            offset=(int)(initial*Math.Pow(1-t,3));
            if(t>=1 && Environment.TickCount64>=until){timer.Stop();pressed=-1;message="";}
            window.Invalidate();
        };
    }
    public void CancelGesture(){shortcuts.Clear();widgets.Details=-1;widgets.Sliding=false;origin=null;offset=initial=0;pressed=-1;message="";timer.Stop();window.Invalidate();}
    public void Open(Screen screen){window.Bounds=screen.Bounds;window.Show();widgets.Start();}
    void Drag(Point point){
        var a=origin!.Value;
        if(widgets.Sliding){
            int value=Widgets.VolumeAt(VolumeX(point));
            if(!Editing&&lastVolume!=value&&widgets.Volume(value))lastVolume=value;
            return;
        }
        int x=a.X-point.X,y=Math.Abs(a.Y-point.Y);
        maxTravel=Math.Max(maxTravel,Math.Max(Math.Abs(x),y));
        moved|=maxTravel>12;
        if(!moved)return;
        if(maxTravel>=48)widgets.Details=-1;
        offset=Math.Abs(x)>1.5*y?Math.Clamp(x,-672,672):0;
        if(Current+Math.Sign(x) is <0 or >2)offset=Math.Clamp(offset/5,-32,32);
        window.Invalidate();
    }
    bool SameShortcut(Point start,Point end){
        if(widgets.Details>=0||maxTravel>32||PanelLayout.Hit(Layout,start)!=PanelLayout.Grid||
            PanelLayout.Hit(Layout,end)!=PanelLayout.Grid)return false;
        Point Local(Point p){
            var mapped=PanelLayout.Map(Layout,PanelLayout.Grid,p);
            return new(mapped.X-348,mapped.Y-148);
        }
        var profile=Data.Profiles[Current];
        var first=Local(start);var last=Local(end);
        return profile.Pages()[Pages[Current]].Any(s=>profile.Tiles[s.Index].Action==3&&
            s.Rect.Contains(first)&&s.Rect.Contains(last));
    }
    void Release(Point point){
        var a=origin!.Value;
        Drag(point);origin=null;
        if(widgets.Sliding){
            widgets.Sliding=false;
            if(Editing)Feedback("사용 모드에서 음량을 조절할 수 있어요");
            else if(lastVolume!=Widgets.VolumeAt(VolumeX(point)))Feedback("오디오 출력 장치를 확인하세요");
            return;
        }
        if(!moved||SameShortcut(a,point)){offset=0;Tap(a);return;}
        int delta=Math.Sign(offset);
        if(Math.Abs(offset)>=48 && Current+delta is >=0 and <=2){
            Current+=delta;offset-=delta*672;
            Changed?.Invoke(Current,Pages[Current]);
        }
        initial=offset;until=0;clock.Restart();timer.Start();
    }
    void Feedback(string text){
        message=text;until=Environment.TickCount64+950;initial=0;clock.Restart();timer.Start();window.Invalidate();
    }
    async Task CleanMemory(){
        if(cleaning){Feedback("메모리 정리 중…");return;}
        long wait=nextCleanup-Environment.TickCount64;
        if(wait>0){Feedback($"{(wait+999)/1000}초 후 다시 정리할 수 있어요");return;}
        cleaning=true;
        Feedback("메모리 정리 중…");
        string result;
        try{result=await Cleanup();}
        catch(Exception){result="메모리 정리 실패";}
        finally{cleaning=false;nextCleanup=Environment.TickCount64+10000;}
        if(!window.IsDisposed&&origin==null&&!Editing){
            Feedback(result);until=Environment.TickCount64+2400;
        }
    }
    async void Tap(Point p){
        int id=PanelLayout.Hit(Layout,p);
        if(id<0)return;
        p=PanelLayout.Map(Layout,id,p);
        if(id is >=PanelLayout.Cpu and <PanelLayout.Grid){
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
            }else if(!await widgets.TransportKey((p.X-Widgets.Transport.Left)/96)&&!window.IsDisposed&&origin==null)
                Feedback("재생 앱에서 지원하지 않는 동작이에요");
            return;
        }
        if(widgets.Details>=0&&p.X>=345&&p.Y>=142&&p.Y<522){
            widgets.Details=-1;window.Invalidate();return;
        }
        var profile=Data.Profiles[Current];
        var pages=profile.Pages();
        if(p.Y>=500 && p.Y<584 && p.X>=16 && p.X<336){
            widgets.Details=-1;
            int change=p.X<108?-1:p.X>=244?1:0;
            Pages[Current]=Math.Clamp(Pages[Current]+change,0,pages.Count-1);
            Changed?.Invoke(Current,Pages[Current]);window.Invalidate();return;
        }
        var key=pages[Pages[Current]].Find(s=>s.Rect.Contains(p.X-348,p.Y-148));
        if(key==null || profile.Tiles[key.Index].Empty)return;
        pressed=key.Index;
        if(!Editing&&profile.Tiles[pressed].Action==3){
            shortcuts.Enqueue(profile.Tiles[pressed],target);
            until=Environment.TickCount64+200;initial=0;clock.Restart();timer.Start();window.Invalidate();
            return;
        }
        try{message=Editing?"편집 중 · 실행 안 함":Actions.Run(profile.Tiles[pressed]);}
        catch(Exception ex){message=ex.Message;}
        until=Environment.TickCount64+650;initial=0;clock.Restart();timer.Start();window.Invalidate();
    }
    void PaintPanel(object? sender,PaintEventArgs e){
        var g=e.Graphics;Art.Quality(g);
        g.Clear(Art.Night);
        Render(g,Layout);
    }
    internal void Render(Graphics g,Part[] parts){
        for(int i=0;i<parts.Length;i++){
            var part=parts[i];
            PanelLayout.Draw(g,i,part,()=>{
                if(i<PanelLayout.Grid)widgets.Paint(g,i,part);
                else if(i==PanelLayout.Grid)DrawGrid(g,parts);
                else if(i==PanelLayout.Profiles)DrawProfiles(g,part);
                else DrawPages(g,part);
            });
        }
    }
    void DrawGrid(Graphics g,Part[] parts){
        if(widgets.Details>=0)widgets.PaintDetails(g,parts[3+widgets.Details].Highlight);
        else for(int i=0;i<3;i++){
            int shift=(i-Current)*672-offset;if(Math.Abs(shift)>=672)continue;
            var profile=Data.Profiles[i];var pages=profile.Pages();
            Pages[i]=Math.Min(Pages[i],pages.Count-1);
            foreach(var s in pages[Pages[i]]){
                var r=s.Rect;r.Offset(348+shift,148);
                Art.Key(g,r,profile.Tiles[s.Index],i==Current&&pressed==s.Index,false);
            }
        }
    }
    void DrawProfiles(Graphics g,Part part){
        Art.Box(g,new(348,528,660,56),part.Radius,part.Background);
        Art.Box(g,new(348+Math.Clamp(Current*220+offset*220/672,0,440),528,220,56),part.Radius,part.Highlight);
        for(int i=0;i<3;i++)Art.Text(g,Deck.Names[i],new(348+220*i,528,220,56),part.Font(20),part.Text);
        if(message!=""){Art.Box(g,new(348,528,660,56),28,Art.Panel);Art.Text(g,message,new(360,528,636,56),18,Art.Ink);}
    }
    void DrawPages(Graphics g,Part part){
        var count=Data.Profiles[Current].Pages().Count;
        Art.Box(g,new(16,500,320,84),part.Radius,part.Background);
        Art.Text(g,"‹",new(16,500,92,84),36,Pages[Current]>0?part.Text:Color.DimGray);
        Art.Text(g,"›",new(244,500,92,84),36,Pages[Current]+1<count?part.Text:Color.DimGray);
        Art.Text(g,$"{Pages[Current]+1}  /  {count}",new(100,508,152,34),part.Font(22),part.Text);
        Art.Text(g,Editing?"편집 미리보기":"버튼 페이지",new(98,544,156,28),part.Font(15),part.Highlight);
    }
    public void Dispose(){shortcuts.Dispose();timer.Dispose();widgets.Dispose();window.Dispose();}
}
