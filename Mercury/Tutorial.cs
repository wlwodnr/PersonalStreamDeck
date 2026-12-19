using System.Drawing.Drawing2D;

record GuidePage(string Title,string[] Lines,Rectangle Spot=default);

// A step-by-step guide: dims the screen, lights up one area and explains it on a card next to it.
// The PC editor and the touch panel use the same guide. The touch version has larger text and buttons.
sealed class Guide {
    readonly GuidePage[] pages;
    readonly Size bounds;
    readonly bool touch;
    readonly Action closed;
    readonly Action? turned;
    Point? down;
    public int Index {get;private set;}
    public int Count=>pages.Length;
    // closed runs when the user finished or skipped. turned runs before another page is shown.
    public Guide(GuidePage[] pages,Size bounds,bool touch,Action closed,Action? turned=null){
        this.pages=pages;this.bounds=bounds;this.touch=touch;this.closed=closed;this.turned=turned;
    }
    int Pad=>touch?26:22;
    int LineHeight=>touch?32:27;
    int ButtonHeight=>touch?56:38;
    int BodySize=>touch?18:15;
    int CardWidth=>touch?540:470;
    internal void Aim(int page,Rectangle spot)=>pages[page]=pages[page] with{Spot=spot};
    GuidePage Page=>pages[Index];
    // Put the card on a side where it covers neither the lit area nor the screen edge.
    internal Rectangle Card {
        get{
            const int gap=16;
            var size=new Size(CardWidth,2*Pad+(touch?44:38)+Page.Lines.Length*LineHeight+18+ButtonHeight);
            var spot=Page.Spot;
            var middle=new Rectangle((bounds.Width-size.Width)/2,(bounds.Height-size.Height)/2,size.Width,size.Height);
            if(spot.IsEmpty)return middle;
            int x=Math.Clamp(spot.X+(spot.Width-size.Width)/2,gap,Math.Max(gap,bounds.Width-size.Width-gap));
            int y=Math.Clamp(spot.Y+(spot.Height-size.Height)/2,gap,Math.Max(gap,bounds.Height-size.Height-gap));
            foreach(var corner in new Point[]{new(spot.Right+gap,y),new(spot.X-size.Width-gap,y),new(x,spot.Bottom+gap),new(x,spot.Y-size.Height-gap)}){
                var card=new Rectangle(corner,size);
                if(card.X>=gap/2&&card.Y>=gap/2&&card.Right<=bounds.Width-gap/2&&card.Bottom<=bounds.Height-gap/2)return card;
            }
            return middle;
        }
    }
    bool Last=>Index==pages.Length-1;
    Rectangle Button(int n){
        var card=Card;int w=touch?124:92,y=card.Bottom-Pad-ButtonHeight;
        return n switch{
            0=>new(card.Right-Pad-w,y,w,ButtonHeight),
            1=>new(card.Right-Pad-2*w-10,y,w,ButtonHeight),
            _=>new(card.X+Pad,y,w,ButtonHeight)
        };
    }
    // 0 next, 1 back, 2 skip
    internal int Hit(Point p){
        if(Button(0).Contains(p)||Page.Spot.Contains(p)&&!Card.Contains(p))return 0;
        if(Index>0&&Button(1).Contains(p))return 1;
        return !Last&&Button(2).Contains(p)?2:-1;
    }
    public void Down(Point p)=>down=p;
    public void Up(Point p){
        if(down is not Point start)return;
        down=null;int hit=Hit(start);
        if(hit>=0&&Hit(p)==hit)Press(hit);
    }
    public void Press(int button){
        if(button==2||button==0&&Last){closed();return;}
        if(button==1&&Index==0)return;
        Index+=button==0?1:-1;turned?.Invoke();
    }
    internal bool Fits(Graphics g)=>pages.All(p=>
        p.Lines.All(s=>g.MeasureString(s,Art.Font(BodySize,Fonts.For(s))).Width<=CardWidth-2*Pad)&&
        g.MeasureString(p.Title,Art.Font(touch?26:21,Fonts.For(p.Title))).Width<=CardWidth-2*Pad-70);
    public void Paint(Graphics g){
        using(var shade=new GraphicsPath(FillMode.Alternate)){
            shade.AddRectangle(new Rectangle(Point.Empty,bounds));
            if(!Page.Spot.IsEmpty)using(var hole=Art.Shape(Page.Spot,14))shade.AddPath(hole,false);
            g.FillPath(Art.Brush(Color.FromArgb(200,12,12,18)),shade);
        }
        if(!Page.Spot.IsEmpty)using(var edge=Art.Shape(Page.Spot,14))using(var pen=new Pen(Art.Focus,touch?3:2))g.DrawPath(pen,edge);
        var card=Card;
        Art.Box(g,card,12,Art.Panel,Art.Control);
        int x=card.X+Pad-3,w=card.Width-2*Pad+6,y=card.Y+Pad-4;
        Art.Label(g,Page.Title,new(x,y,w-64,34),touch?26:21,Art.Ink);
        Art.Text(g,$"{Index+1} / {pages.Length}",new(card.Right-Pad-60,y,64,34),touch?17:14,Art.Soft);
        y+=touch?48:42;
        foreach(string line in Page.Lines){Art.Label(g,line,new(x,y,w,LineHeight),BodySize,Art.Soft);y+=LineHeight;}
        void Draw(int n,string text,bool primary){
            var r=Button(n);
            Art.Box(g,r,r.Height/2,primary?Art.Blue:Art.Control);
            Art.Text(g,text,r,touch?18:15,Art.Ink);
        }
        Draw(0,Last?"시작하기":"다음",true);
        if(Index>0)Draw(1,"이전",false);
        if(!Last)Draw(2,"건너뛰기",false);
    }
    // Guides are listed next to the settings as soon as they appear, so they open by themselves only once
    // even if the window is closed halfway.
    static string FileName=>Path.Combine(Deck.Folder,"guide.txt");
    public static bool Seen(string name){
        try{return File.Exists(FileName)&&File.ReadAllLines(FileName).Contains(name);}
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException){return false;}
    }
    public static void Mark(string name){
        if(Seen(name))return;
        try{Directory.CreateDirectory(Deck.Folder);File.AppendAllLines(FileName,[name]);}
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException){}
    }
    // Explains only what is on the panel right now.
    internal static GuidePage[] PanelPages(Part[] parts){
        var pages=new List<GuidePage>{new("터치 화면 사용법",["손가락으로 쓰는 방법을 하나씩 알려 드릴게요.","다음을 누르면 넘어가요."])};
        void Add(int id,string title,params string[] lines){
            if(id>=0&&!parts[id].Hidden)pages.Add(new(title,lines,Rectangle.Inflate(parts[id].Area,-2,-2)));
        }
        Add(PanelLayout.Profiles,"프로필 넘기기","화면을 왼쪽이나 오른쪽으로 밀면 프로필이 바뀌어요.","고정한 칸은 그대로 남고 나머지만 함께 넘어가요.");
        int button=Array.FindLastIndex(parts,p=>!p.Hidden&&p.Interaction!=null);
        Add(button,"버튼 누르기","짧게 누르면 정해 둔 일을 해요. 여러 동작은 다시 누르면 멈춰요.","할 일은 PC 편집 창에서 정해요.");
        Add(PanelLayout.Volume,"음량","막대를 밀면 PC 전체 음량이 바뀌어요.","스피커 그림을 누르면 음소거돼요.");
        Add(PanelLayout.Media,"음악과 영상","재생 중인 곡을 보여 주고 이전, 재생, 다음을 조작해요.");
        Add(Enumerable.Range(0,PanelLayout.Buttons).Where(i=>PanelLayout.Repeatable(i)&&!parts[i].Hidden&&parts[i].Interaction==null).DefaultIfEmpty(-1).First(),
            "사진 크게 보기","사진이나 영상을 누르면 화면에 꽉 차게 커져요.","커진 영상은 소리도 나와요. 다시 누르면 원래 크기로 돌아가요.","커진 영상을 두 번 누르면 재생바가 나와요.");
        int cpu=Enumerable.Range(PanelLayout.Cpu,2).Where(i=>!parts[i].Hidden).DefaultIfEmpty(-1).First();
        Add(cpu,"사용률 그래프","CPU나 GPU를 누르면 최근 60초 그래프가 열려요.","한 번 더 누르면 닫혀요.");
        Add(PanelLayout.Ram,"메모리 정리","RAM을 짧게 누르면 쉬고 있는 앱의 메모리를 정리해요.","0.6초 이상 길게 누르면 그래프가 열려요.");
        Add(PanelLayout.Balance,"시스템 잔고","누를 때마다 CPU, GPU, RAM 순서로 바뀌어요.");
        Add(PanelLayout.Mixer,"앱별 음량","막대를 밀면 그 앱의 소리만 바뀌어요.","앱 이름을 누르면 그 앱만 음소거돼요.");
        Add(PanelLayout.Focus,"집중 타이머","누르면 시작하고 다시 누르면 멈춰요.","시작 전에 길게 누르면 시간을 바꿔요.","시작한 뒤에 길게 누르면 처음으로 돌아가요.");
        Add(button,"화면에서 바로 고치기","버튼이나 빈 곳을 0.7초 누르고 있으면 편집 화면이 열려요.","끌어서 옮기고, 다 되면 완료를 누르세요.");
        return pages.ToArray();
    }
}

partial class Editor {
    Tour? tour;
    Pill help=null!;
    void ChooseGuide()=>OpenMenu(help,0,help.Height,ToolStripDropDownDirection.BelowRight,[
        ("이 창 둘러보기",()=>StartTour()),("터치 화면 사용법",ShowPanelGuide)]);
    void ShowPanelGuide(){
        if(!connected)Connect();
        if(!connected){Note("터치 화면이 연결되어 있지 않아요. 1024 × 600 화면을 연결한 뒤 다시 눌러 주세요.",true);return;}
        display.StartGuide();Note("터치 화면에 사용법을 띄웠어요. 터치 화면을 봐 주세요.");
    }
    internal void StartTour(){
        if(tour!=null)return;
        canvas.CancelDrag();library.CancelDrag();
        AutoScrollPosition=Point.Empty;
        Guide.Mark("editor");
        tour=new Tour(this){Bounds=ClientRectangle};
        Controls.Add(tour);tour.BringToFront();tour.Focus();
    }
    void EndTour(){
        if(tour==null)return;
        var old=tour;tour=null;
        Controls.Remove(old);old.Dispose();
        AutoScrollPosition=Point.Empty;canvas.Focus();
    }
    // Covers the window with a picture of it, so nothing can be changed by accident during the tour.
    internal sealed class Tour:Control {
        readonly Editor host;
        readonly (Control[] Targets,Action? Prepare)[] stops;
        internal readonly Guide Guide;
        Bitmap? shot;
        public Tour(Editor editor){
            host=editor;DoubleBuffered=true;TabStop=true;AccessibleName="사용법 둘러보기";
            var list=new List<(GuidePage Page,Control[] Targets,Action? Prepare)>();
            void Add(string title,string[] lines,Control[] targets,Action? prepare=null)=>list.Add((new(title,lines),targets,prepare));
            void Select(Predicate<Part> match){
                int n=Array.FindIndex(host.Parts,p=>!p.Hidden&&match(p));
                if(n>=0)host.SelectPart(n);
            }
            var side=host.pin.Parent!;
            Add("Mercury Deck 시작하기",["7인치 터치 화면을 나만의 단축 버튼판으로 쓰는 프로그램이에요.","이 창에서 화면을 꾸미고, 사용 모드로 바꾼 뒤 터치해서 써요.","1분이면 다 둘러볼 수 있어요."],[]);
            Add("터치 화면 미리보기",["여기 보이는 그대로 터치 화면에 나와요.","누르면 선택되고, 끌면 자리를 옮겨요.","위젯은 오른쪽 아래 점을 끌어 크기를 바꾸고, Delete 키로 지워요."],[host.canvas],()=>Select(p=>p.Interaction==null));
            Add("위젯과 버튼 추가하기",["＋를 누르면 빈칸에 들어가고, −를 누르면 빠져요.","원하는 자리로 끌어다 놓아도 돼요.","빈칸이 없으면 다른 위젯을 먼저 빼거나 줄여 주세요."],[host.library]);
            Add("버튼이 할 일 정하기",["버튼을 선택하면 여기에 설정이 나와요.","실행 동작에서 프로그램, 단축키, 텍스트, 여러 동작 등을 골라요.","이름과 아이콘, 색도 여기서 바꿔요."],[side],()=>Select(p=>p.Interaction!=null));
            Add("위젯 모양 바꾸기",["위젯을 선택하면 크기와 색을 바꿀 수 있어요.","디자인 이름이 적힌 버튼을 누를 때마다 모양이 바뀌어요."],[host.widgetBox],()=>Select(p=>p.Interaction==null));
            Add("프로필 세 가지",["기본, 게임, 작업마다 버튼을 다르게 둘 수 있어요.","터치 화면에서는 옆으로 밀어서 넘겨요.","앱별 자동 전환에서 앱을 정하면 저절로 넘어가요."],[..host.tabs,host.follow]);
            Add("넘겨도 그대로 둘 칸",["켜면 세 프로필에서 모두 같은 자리에 보여요.","끄면 지금 고른 프로필에만 보여요. 새 위젯은 꺼져 있어요.","미리보기에 핀이 붙은 칸이 고정된 칸이에요."],[host.pin]);
            Add("되돌리기와 저장",["잘못 바꿔도 실행 취소로 되돌릴 수 있어요.","바꾼 내용은 저장을 눌러야 남아요."],[host.undoButton,host.redoButton,host.save]);
            Add("터치 화면에서 쓰기",["사용 모드로 바꾸면 저장한 뒤 이 창이 내려가요.","다시 고치려면 작업 표시줄에서 이 창을 여세요.","처음 바꿀 때 터치 화면에도 사용법이 나와요."],[host.run]);
            Add("언제든 다시 보기",["사용법 버튼에서 이 안내를 다시 볼 수 있어요.","터치 화면 사용법도 여기에 있어요."],[host.help]);
            stops=list.Select(s=>(s.Targets,s.Prepare)).ToArray();
            Guide=new Guide(list.Select(s=>s.Page).ToArray(),host.ClientSize,false,host.EndTour,Turn);
        }
        protected override void OnHandleCreated(EventArgs e){base.OnHandleCreated(e);Turn();}
        void Turn(){
            var (targets,prepare)=stops[Guide.Index];
            prepare?.Invoke();
            // On small screens the window scrolls, so bring the explained part into view first.
            if(targets.Length>0)host.ScrollControlIntoView(targets[0]);
            Location=Point.Empty;
            shot?.Dispose();shot=new Bitmap(Math.Max(1,Width),Math.Max(1,Height));
            using(var g=Graphics.FromImage(shot))g.Clear(Art.Night);
            foreach(Control c in host.Controls)if(c!=this&&c.Bounds.IntersectsWith(ClientRectangle))Copy(c);
            if(targets.Length>0)Guide.Aim(Guide.Index,Rectangle.Intersect(ClientRectangle,
                Rectangle.Inflate(targets.Select(c=>host.RectangleToClient(c.RectangleToScreen(c.ClientRectangle))).Aggregate(Rectangle.Union),6,6)));
            Invalidate();
        }
        void Copy(Control c){
            using var part=new Bitmap(c.Width,c.Height);
            c.DrawToBitmap(part,new(Point.Empty,c.Size));
            using var g=Graphics.FromImage(shot!);g.DrawImageUnscaled(part,c.Location);
        }
        protected override void OnPaint(PaintEventArgs e){
            if(shot!=null)e.Graphics.DrawImageUnscaled(shot,0,0);
            Art.Quality(e.Graphics);Guide.Paint(e.Graphics);
        }
        protected override void OnMouseDown(MouseEventArgs e){if(e.Button==MouseButtons.Left)Guide.Down(e.Location);}
        protected override void OnMouseUp(MouseEventArgs e){if(e.Button==MouseButtons.Left)Guide.Up(e.Location);}
        protected override void OnMouseMove(MouseEventArgs e)=>Cursor=Guide.Hit(e.Location)>=0?Cursors.Hand:Cursors.Default;
        protected override void OnMouseWheel(MouseEventArgs e){if(e is HandledMouseEventArgs wheel)wheel.Handled=true;}
        protected override bool ProcessCmdKey(ref Message msg,Keys key){
            switch(key){
                case Keys.Right or Keys.Enter or Keys.Space:Guide.Press(0);return true;
                case Keys.Left:Guide.Press(1);return true;
                case Keys.Escape:Guide.Press(2);return true;
                case Keys.Tab or (Keys.Tab|Keys.Shift):return true;
            }
            return base.ProcessCmdKey(ref msg,key);
        }
        protected override void Dispose(bool disposing){if(disposing)shot?.Dispose();base.Dispose(disposing);}
    }
}
