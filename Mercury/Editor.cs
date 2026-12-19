class Pill:Button {
    public bool Accent;
    public Color? Swatch;
    public Pill(){
        FlatStyle=FlatStyle.Flat;FlatAppearance.BorderSize=0;Cursor=Cursors.Hand;
        DoubleBuffered=true;
    }
    protected override void OnPaint(PaintEventArgs e){
        var g=e.Graphics;Art.Quality(g);g.Clear(Parent!.BackColor);
        var r=Rectangle.Inflate(ClientRectangle,-1,-1);
        var c=Accent?Art.Blue:Art.Control;
        if(ClientRectangle.Contains(PointToClient(Cursor.Position)))c=ControlPaint.Light(c,.14f);
        Art.Box(g,r,Math.Min(19,r.Height/2),c,Focused?Art.Soft:null);
        if(Swatch is Color color){
            Art.Box(g,new(10,9,20,20),10,color,Art.Soft);
            r.X+=25;r.Width-=25;
        }
        string text=Text;
        // The bundled fonts have no small triangle, so menus get a chevron icon.
        if(text.EndsWith('▾')){
            text=text[..^1].TrimEnd();
            Art.Text(g,"\uE70D",new(r.Right-31,r.Y,22,r.Height),10,Art.Soft,"Segoe MDL2 Assets");
            r.Width-=18;
        }
        Art.Text(g,text,r,15,Enabled?Color.White:Art.Slate);
    }
}

// The one editing window: screen preview, widget list and the selected item's settings.
partial class Editor:Form {
    internal readonly DisplayView display=new();
    readonly Pill[] tabs=new Pill[3];
    readonly Label status,hint;
    readonly Pill undoButton,redoButton,save,run;
    readonly Stack<Deck> undo=new(),redo=new();
    readonly System.Windows.Forms.Timer clock=new(){Interval=1000};
    Deck data=>display.Data;
    bool loading,dirty,connected;
    string saved;
    public Editor(Deck deck){
        display.Data=deck;saved=deck.Encode();Parts=display.Compose();
        Text="Mercury Deck";BackColor=Art.Night;ForeColor=Art.Ink;
        Font=Art.Font(15);Theme.Frame(this);AutoScaleMode=AutoScaleMode.None;
        FormBorderStyle=FormBorderStyle.FixedSingle;MaximizeBox=false;
        StartPosition=FormStartPosition.Manual;AutoScroll=true;
        var area=Screen.PrimaryScreen!.WorkingArea;
        ClientSize=new(Math.Min(1344,area.Width-30),Math.Min(770,area.Height-50));
        Location=new(area.X+Math.Max(0,(area.Width-Width)/2),area.Y+Math.Max(0,(area.Height-Height)/2));
        SuspendLayout();
        Lab(this,"Mercury Deck",24,16,210,42,28);
        status=Lab(this,"",240,20,480,38,15,true);
        help=Btn(this,"사용법  ▾",732,20,106,ChooseGuide);
        undoButton=Btn(this,"실행 취소",846,20,98,()=>Back(undo,redo));
        redoButton=Btn(this,"다시 실행",952,20,98,()=>Back(redo,undo));
        save=Btn(this,"저장",1058,20,94,()=>SaveChanges());
        run=Btn(this,"",1160,20,160,ToggleMode);run.Accent=true;
        Put(this,new Panel{BackColor=Art.Track},24,70,1296,1);
        for(int i=0;i<3;i++){
            int n=i;tabs[i]=Btn(this,Deck.Names[i],24+96*i,84,88,()=>Switch(n));
        }
        follow=Btn(this,"앱별 자동 전환",320,84,138,EditRules);
        grid=Put(this,new Toggle{Text="격자 표시",Checked=true},678,84,114,38);
        canvas=Put(this,new Surface(this),24,136,768,450);
        grid.CheckedChanged+=(_,_)=>canvas.Invalidate();
        hint=Lab(this,"",24,598,768,58,15);
        Btn(this,"배치 예시  ▾",24,708,136,ChoosePreset);
        Btn(this,"좌우 반전",168,708,108,()=>Flip(r=>r with{X=1024-r.Right}));
        Btn(this,"상하 반전",284,708,108,()=>Flip(r=>r with{Y=600-r.Bottom}));
        Btn(this,"초기화  ▾",684,708,108,ChooseReset);
        library=Put(this,new WidgetList(this),808,84,226,662);
        BuildInspector(Put(this,new Panel{BackColor=Art.Panel},1050,84,270,662));

        display.SaveHome=parts=>{
            if(display.Editing||dirty||display.LayoutError(parts)!=null)return false;
            if(display.Compose().SequenceEqual(parts))return true;
            var before=Clone();
            PanelLayout.Store(data,display.Current,parts);
            try{data.Save();}
            catch(Exception){display.Data=before;return false;}
            saved=data.Encode();undo.Push(before);redo.Clear();Sync();
            return true;
        };
        display.Changed=n=>Switch(n,false);
        display.widgets.FrameChanged+=canvas.Invalidate;
        clock.Tick+=(_,_)=>{if(WindowState!=FormWindowState.Minimized)canvas.Invalidate();};
        FormClosing+=(_,e)=>{
            if(!dirty)return;
            var answer=MessageBox.Show(this,"변경 내용을 저장하고 종료할까요?","Mercury Deck",MessageBoxButtons.YesNoCancel);
            e.Cancel=answer==DialogResult.Cancel || (answer==DialogResult.Yes&&!SaveChanges());
        };
        FormClosed+=(_,_)=>display.Dispose();
        Shown+=(_,_)=>{
            Connect();clock.Start();
            // Started with --use, the window is already minimized by now.
            BeginInvoke(()=>{if(display.Editing&&!Guide.Seen("editor"))StartTour();});
        };
        Resize+=(_,_)=>{
            if(WindowState==FormWindowState.Normal && !display.Editing){
                display.Editing=true;display.CancelGesture();Sync();
            }
        };
        ResumeLayout();Sync();
    }
    protected override void Dispose(bool disposing){
        if(disposing){clock.Dispose();choices.Dispose();}
        base.Dispose(disposing);
    }
    void Connect(){
        var screens=Screen.AllScreens.Where(s=>!s.Primary&&s.Bounds.Size==new Size(1024,600)).ToArray();
        if(screens.Length==1){display.Open(screens[0]);connected=true;}
        Sync();
    }
    static T Put<T>(Control parent,T c,int x,int y,int w,int h) where T:Control{
        c.Bounds=new(x,y,w,h);parent.Controls.Add(c);return c;
    }
    static Label Lab(Control p,string s,int x,int y,int w,int h,int pixels,bool muted=false)=>
        Put(p,new Label{Text=s,TextAlign=ContentAlignment.MiddleLeft,ForeColor=muted?Art.Soft:Art.Ink,
            Font=Art.Font(pixels)},x,y,w,h);
    static Pill Btn(Control p,string s,int x,int y,int w,Action click){
        var b=Put(p,new Pill{Text=s},x,y,w,38);b.Click+=(_,_)=>click();return b;
    }
    static TextBox Input(Control p,int x,int y,int w)=>Put(p,new TextField(),x,y,w,32).Box;
    Dropdown List(Control p,int x,int y,int w,string[] labels,Action<int> change,int[]? glyphs=null){
        var c=Put(p,new Dropdown(labels,glyphs),x,y,w,32);
        c.Picked+=i=>{if(!loading)change(i);};return c;
    }
    Stepper Number(Control p,int x,int y,int min,int max,Action<int> change){
        var c=Put(p,new Stepper{Minimum=min,Maximum=max},x,y,112,32);
        c.ValueChanged+=(_,_)=>{if(!loading)change(c.Value);};return c;
    }
    void Switch(int index,bool cancel=true){
        canvas.CancelDrag();library.CancelDrag();
        if(cancel)display.CancelGesture();
        display.Current=index;Sync();
    }
    Deck Clone()=>new Deck{Layout=[..data.Layout],Apps=[..data.Apps],Follow=data.Follow,Profiles=data.Profiles.Select(p=>new Profile{Cells=[..p.Cells],Own=new(p.Own),Tiles=p.Tiles.Select(k=>k with{}).ToArray()}).ToArray()};
    // Typing in one field is one undo step: keep the snapshot taken before the first keystroke.
    Control? typing;
    (int Profile,int Item) typed;
    void Change(Action edit,Control? field=null){
        if(loading)return;
        bool merge=field!=null&&ReferenceEquals(field,typing)&&typed==(display.Current,id)&&undo.Count>0;
        if(!merge){
            if(undo.Count>=80){var recent=undo.Take(60).Reverse().ToArray();undo.Clear();foreach(var step in recent)undo.Push(step);}
            undo.Push(Clone());
        }
        typing=field;typed=(display.Current,id);
        redo.Clear();edit();dirty=true;display.Editing=true;display.CancelGesture();Sync(field);
    }
    void Back(Stack<Deck> source,Stack<Deck> destination){
        if(!source.TryPop(out var snapshot))return;
        canvas.CancelDrag();library.CancelDrag();
        typing=null;
        destination.Push(Clone());display.Data=snapshot;dirty=data.Encode()!=saved;display.Editing=true;display.CancelGesture();Sync();
    }
    // Reload everything from the deck. The field being typed in keeps its own text and caret.
    internal void Sync(Control? editing=null){
        Parts=display.Compose();display.Draft=null;
        for(int i=0;i<3;i++){
            tabs[i].Accent=i==display.Current;tabs[i].Invalidate();
        }
        undoButton.Enabled=undo.Count>0;redoButton.Enabled=redo.Count>0;
        status.Text=(connected?"Eyoyo 연결됨":"화면 미연결")+"   ·   "+(dirty?"저장 전":display.Editing?"편집 미리보기":"사용 중");
        run.Text=display.Editing?"사용 모드로 전환":"편집 모드로 전환";
        RefreshPreview(editing);
    }
    bool SaveChanges(){
        try{data.Save();saved=data.Encode();dirty=false;typing=null;Sync();status.Text="저장 완료   ·   "+(display.Editing?"편집 미리보기":"사용 중");return true;}
        catch(Exception ex){MessageBox.Show(this,ex.Message,"저장 실패");return false;}
    }
    internal void ToggleMode(){
        if(!connected){Connect();if(!connected){MessageBox.Show(this,"1024×600 보조 화면을 연결해 주세요.");return;}}
        if(display.Editing){
            for(int i=0;i<3;i++){
                var parts=PanelLayout.Compose(data.Layout,data.Profiles[i]);
                int bad=Array.FindIndex(parts,p=>!p.Hidden&&p.Interaction is Tile t&&Actions.Validate(t)!=null);
                if(bad<0)continue;
                Switch(i);SelectPart(bad);
                MessageBox.Show(this,Actions.Validate(key!),"동작 확인  ·  "+display.PartName(bad,Parts));return;
            }
            if(dirty&&!SaveChanges())return;
        }
        display.CancelGesture();display.Editing=!display.Editing;Sync();
        if(display.Editing)return;
        if(!Guide.Seen("panel"))display.StartGuide();
        WindowState=FormWindowState.Minimized;
    }
}
