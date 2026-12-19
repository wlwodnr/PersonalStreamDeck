// All changes stay in a draft until the user taps Done.
sealed class HomeEditor {
    const float Scale=.78f;
    const int Left=113,Top=66;
    static readonly Rectangle Canvas=new(Left,Top,799,468);
    static readonly Rectangle Cancel=new(18,8,98,50),Undo=new(128,8,120,50),Done=new(890,8,116,50);
    static readonly Rectangle Add=new(18,541,151,51),Remove=new(866,541,140,51);
    static readonly string[] Colors=["#9CB4E8","#7181ED","#BDB4E8","#D9B0C6","#C3C3CC"];
    static readonly string[] Fills=["#1E1E2A","#262A4D","#2C283F","#3A2C42","#2B2B36"];
    readonly DisplayView view;
    readonly Stack<Part[]> history=new();
    const int PageSize=8;
    internal Part[] Parts {get;private set;}
    int selected;
    bool gallery,resizing;
    internal bool PreviewFrames=>gallery&&tab==1;
    int tab;
    static readonly Rectangle Next=new(795,8,208,50),Style=new(204,540,244,52);
    string notice="";
    Point? down;
    Part[]? start;
    Part Item=>Parts[selected];
    public HomeEditor(DisplayView display,int id){
        view=display;Parts=view.Compose();selected=id;
    }
    static Point Local(Point p)=>new((int)((p.X-Left)/Scale),(int)((p.Y-Top)/Scale));
    static Rectangle Handle(Rectangle r)=>new(r.Right-46,r.Bottom-46,46,46);
    static Rectangle Card(int i)=>new(20+i%4*248,80+i/4*248,240,232);
    static Rectangle Chip(int i)=>new(488+i*60,540,56,56);
    public void Interrupt(){
        if(start!=null)Parts=start;
        start=null;down=null;view.Window.Invalidate();
    }
    public void Down(Point p){
        down=p;notice="";
        if(gallery||!Canvas.Contains(p))return;
        var pos=Local(p);
        selected=PanelLayout.Hit(Parts,pos);
        if(selected>=0){
            resizing=Item.Interaction==null&&Handle(Item.Area).Contains(pos);
            start=Parts;
        }
        view.Window.Invalidate();
    }
    public void Move(Point p){
        if(start==null||down==null)return;
        Parts=PanelLayout.Drag(start,selected,Local(down.Value),Local(p),resizing);
        if(selected<PanelLayout.Buttons)view.FitButtons(Parts);
        view.Window.Invalidate();
    }
    public void Up(Point p){
        if(down is not Point a)return;
        Move(p);
        down=null;
        if(start!=null){
            if(view.LayoutError(Parts) is string error){Parts=start;notice=error;}
            else if(!Parts.SequenceEqual(start))history.Push(start);
            start=null;
        }else if(Math.Abs(a.X-p.X)<18&&Math.Abs(a.Y-p.Y)<18)Tap(a);
        view.Window.Invalidate();
    }
    void Replace(Part part){
        if(Item==part)return;
        var next=(Part[])Parts.Clone();next[selected]=part;
        view.FitButtons(next);
        if(view.LayoutError(next) is string error){notice=error;return;}
        history.Push(Parts);Parts=next;
    }
    void Tap(Point p){
        if(gallery){
            if(Cancel.Contains(p)){gallery=false;return;}
            if(Next.Contains(p)){tab=1-tab;return;}
            for(int k=0;k<PageSize&&tab*PageSize+k<PanelLayout.Gallery.Length;k++){
                int i=view.Allocate(Parts,PanelLayout.Gallery[tab*PageSize+k]);
                if(!Card(k).Contains(p)||PanelLayout.Gallery[tab*PageSize+k]==PanelLayout.Extra)continue;
                if(i<0)return;
                selected=i;
                if(Item.Hidden){
                    var area=PanelLayout.FreeArea(Parts,i);
                    if(area==null){notice="공간이 부족해요. 다른 위젯을 줄여 주세요";selected=-1;return;}
                    Replace(Item with{Hidden=false,Area=area.Value});
                    if(Item.Hidden){selected=-1;return;}
                    if(PanelLayout.Repeatable(i)&&Item.Asset=="")notice="PC 화면 배치에서 사진이나 영상을 선택하세요";
                }
                gallery=false;return;
            }
            return;
        }
        if(Cancel.Contains(p)){view.Home=null;return;}
        if(Done.Contains(p)){
            if(view.SaveHome?.Invoke(Parts)==true)view.Home=null;
            else notice="저장하지 못했어요. 다시 시도해 주세요";
            return;
        }
        if(Undo.Contains(p)&&history.TryPop(out var prev)){Parts=prev;selected=-1;return;}
        if(Add.Contains(p)){gallery=true;return;}
        if(selected<0)return;
        if(PanelLayout.Optional(selected)&&Remove.Contains(p)){
            Replace(PanelLayout.Repeatable(selected)?PanelLayout.Defaults[selected]:Item with{Hidden=true});selected=-1;return;
        }
        if(Item.Interaction!=null)return;
        if(PanelLayout.Optional(selected)&&Style.Contains(p)){Replace(Item with{Design=(Item.Design+1)%3});return;}
        for(int i=0;i<Colors.Length;i++)if(Chip(i).Contains(p)){
            Replace(Item with{Fill=Fills[i],Accent=Colors[i],Ink="#FFFFFF",Plain=selected==0||PanelLayout.Repeatable(selected)&&Item.Plain});
            return;
        }
        if(new Rectangle(790,540,70,56).Contains(p)){
            var style=PanelLayout.Defaults[selected];
            Replace(style with{Area=Item.Area,Picture=Item.Picture,Asset=Item.Asset,Caption=Item.Caption,Work=Item.Work,Rest=Item.Rest,Plain=PanelLayout.Repeatable(selected)&&Item.Plain,
                Zoom=Item.Zoom,PanX=Item.PanX,PanY=Item.PanY,Angle=Item.Angle,Hidden=false});
        }
    }
    static void Button(Graphics g,Rectangle area,string label,bool primary=false,bool enabled=true){
        Art.Box(g,area,26,primary?Art.Blue:Art.Control);
        Art.Text(g,label,area,18,enabled?Art.Ink:Art.Slate);
    }
    public void Paint(Graphics g){
        Button(g,Cancel,gallery?"뒤로":"취소");
        string? invalid=view.LayoutError(Parts);
        string error=invalid??notice;
        string title=gallery?"위젯 목록":selected<0?"홈 화면 편집":view.PartName(selected,Parts)+"   ·   "+PanelLayout.Span(Item.Area);
        Art.Text(g,error==""?title:error,new(252,6,538,52),error==""?22:18,error==""?Art.Ink:Art.Warn);
        if(gallery){Button(g,Next,tab==0?"PC 상태 · 사진  ›":"‹  시계 · 소리");PaintGallery(g);return;}
        Button(g,Undo,"실행 취소",false,history.Count>0);Button(g,Done,"완료",true);
        var state=g.Save();g.TranslateTransform(Left,Top);g.ScaleTransform(Scale,Scale);
        PanelLayout.Guides(g);
        view.Render(g,Parts);
        if(selected>=0){
            var r=Item.Area;
            Color color=invalid==null?Art.Focus:Art.Warn;
            using var pen=new Pen(color,4);
            using var path=Art.Shape(Rectangle.Inflate(r,-2,-2),14);
            g.DrawPath(pen,path);
            if(Item.Interaction==null){
            Art.Box(g,Handle(r),23,color);
            Art.Text(g,"\uE740",Handle(r),20,Art.Night,"Segoe MDL2 Assets");
            }
        }
        g.Restore(state);
        Button(g,Add,"＋ 위젯");
        if(selected<0||Item.Interaction!=null)
            Art.Text(g,selected>=0?"버튼을 빈칸으로 옮기거나 다른 버튼과 자리를 바꾸세요":"끌어서 옮기고 오른쪽 아래 화살표로 크기를 바꾸세요",new(180,539,654,56),17,Art.Soft);
        else{
            if(PanelLayout.Optional(selected))Button(g,Style,Widgets.Styles(selected)[Item.Design]+"  ›");
            else Art.Text(g,"9 × 6    ·    모든 프로필",new(177,539,286,56),16,Art.Soft);
            for(int i=0;i<Colors.Length;i++){
                var chip=Rectangle.Inflate(Chip(i),-9,-9);
                Art.Box(g,chip,19,Art.C(Colors[i]),Item.Fill==Fills[i]?Color.White:null);
            }
            Art.Text(g,"기본",new(790,540,70,56),17,Art.Ink);
        }
        if(selected>=0&&PanelLayout.Optional(selected))Button(g,Remove,"제거");
    }
    void PaintGallery(Graphics g){
        for(int k=0;k<PageSize&&tab*PageSize+k<PanelLayout.Gallery.Length;k++){
            int i=PanelLayout.Gallery[tab*PageSize+k];
            if(i==PanelLayout.Extra)continue;
            var card=Card(k);var part=PanelLayout.Repeatable(i)?PanelLayout.Defaults[i]:Parts[i];
            Art.Box(g,card,12,Art.Panel);
            var preview=new Rectangle(card.X+14,card.Y+14,212,118);
            var area=part.Area;
            float factor=Math.Min(212f/area.Width,118f/area.Height);
            int w=(int)(area.Width*factor),h=(int)(area.Height*factor);
            var state=g.Save();
            g.TranslateTransform(preview.X+(212-w)/2,preview.Y+(118-h)/2);
            g.ScaleTransform(factor,factor);g.TranslateTransform(-area.X,-area.Y);
            PanelLayout.Draw(g,i,part with{Hidden=false},()=>view.widgets.Paint(g,i,part));
            g.Restore(state);
            Art.Text(g,(PanelLayout.Repeatable(i)?"사진 · 영상":PanelLayout.Names[i])+"   "+PanelLayout.Span(area),new(card.X+4,card.Y+138,232,32),17,Art.Ink);
            Button(g,new(card.X+20,card.Y+176,200,44),part.Hidden?"＋ 추가":"선택",part.Hidden);
        }
    }
}
