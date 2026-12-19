// Selection, layout changes and the preview of the editing window.
partial class Editor {
    internal Part[] Parts;
    int id;
    Part item=>Parts[id];
    Tile? key=>item.Interaction;
    Tile? copied;
    readonly Surface canvas;
    readonly WidgetList library;
    readonly Toggle grid;
    readonly ContextMenuStrip choices=Theme.Menu();

    void Note(string text,bool warn=false){
        hint.ForeColor=warn?Art.Warn:Art.Soft;hint.Text=text;
    }
    internal void SelectPart(int n){id=n;spent=-1;typing=null;display.Draft=null;RefreshPreview();}
    // Invalid layouts are never stored, so the deck can be saved at any time.
    bool Set(Part[] parts,Control? field=null,bool pin=false){
        if(parts.SequenceEqual(Parts)){display.Draft=null;RefreshPreview(field);return true;}
        if(display.LayoutError(parts,pin) is string error){display.Draft=null;RefreshPreview();Note(error,true);return false;}
        Change(()=>PanelLayout.Store(data,display.Current,parts,pin),field);
        return true;
    }
    // Pinned items stay in place in every profile. Unpinned ones belong to the profile on screen.
    internal void TogglePin(int n){
        SelectPart(n);
        if(id!=n||item.Hidden||n<PanelLayout.Buttons&&!PanelLayout.Optional(n))return;
        if(n>=PanelLayout.Buttons){
            int slot=display.Allocate(Parts,PanelLayout.Extra);
            if(slot<0){Note("고정할 수 있는 버튼 수를 모두 사용했어요.",true);return;}
            Part[] next=[..Parts];
            next[slot]=PanelLayout.Defaults[slot] with{Hidden=false,Area=item.Area,Interaction=key};
            next[n]=item with{Interaction=new Tile(),Hidden=true};
            id=slot;
            if(!Set(next)){string reason=hint.Text;SelectPart(n);Note(reason,true);}
        }else if(display.Pinned(n))Change(()=>PanelLayout.Unpin(data,display.Current,n));
        else{
            var trial=Clone();
            if(PanelLayout.Pin(trial,display.Current,n) is string error){Note(error+" 자리를 옮긴 뒤 고정하세요.",true);return;}
            Change(()=>PanelLayout.Pin(data,display.Current,n));
        }
    }
    internal void UpdatePart(Part value,Control? field=null){
        if(loading)return;
        Part[] next=[..Parts];next[id]=value;
        if(id>=PanelLayout.Buttons&&!value.Hidden&&value.Area!=item.Area){
            int other=PanelLayout.Hit(Parts,value.Area.Location);
            if(other>=PanelLayout.Buttons&&other!=id)next[other]=Parts[other] with{Area=item.Area};
        }else display.FitButtons(next);
        Set(next,field);
    }
    void Place(Rectangle area)=>UpdatePart(item with{Area=area});
    void Flip(Func<Rectangle,Rectangle> mirror)=>Set(Parts.Select(p=>p.Area.IsEmpty?p:p with{Area=mirror(p.Area)}).ToArray());
    // Undo snapshots can share tiles, so edit a copy.
    void EditTile(Action<Tile> edit,Control? field=null){
        if(loading||key==null)return;
        var tile=key with{};edit(tile);
        if(tile.Empty){RefreshPreview();Note("이름, 아이콘, 동작 중 하나는 필요해요. 지우려면 버튼 삭제를 누르세요.",true);return;}
        UpdatePart(item with{Interaction=tile},field);
    }
    internal void ToggleWidget(int n){
        if(n<PanelLayout.Buttons&&!PanelLayout.Optional(n))return;
        SelectPart(n);
        if(n>=PanelLayout.Buttons)UpdatePart(item with{Interaction=new Tile(),Hidden=true});
        else if(!item.Hidden)UpdatePart(PanelLayout.Repeatable(n)?PanelLayout.Defaults[n]:item with{Hidden=true});
        else if(PanelLayout.FreeArea(Parts,n) is Rectangle area)UpdatePart(item with{Hidden=false,Area=area});
        else Note("빈 공간이 부족해요. 다른 위젯을 줄이거나 옮긴 뒤 다시 추가하세요.",true);
    }
    // Deleting moves the selection to another item. That one is only deleted after it has been picked.
    int spent=-1;
    protected override bool ProcessCmdKey(ref Message msg,Keys keys){
        // In a text field the key edits the text, and shortcut fields record it.
        if(keys!=Keys.Delete||tour!=null||Control.FromHandle(msg.HWnd) is TextBoxBase)return base.ProcessCmdKey(ref msg,keys);
        // A key that is held down repeats.
        bool repeated=(msg.LParam.ToInt64()&1L<<30)!=0;
        if(!repeated&&!canvas.Dragging&&!library.Dragging)DeleteSelected();
        return true;
    }
    void DeleteSelected(){
        if(id==spent||item.Hidden){Note("지울 항목을 먼저 선택하세요.",true);return;}
        if(id<PanelLayout.Buttons&&!PanelLayout.Optional(id)){Note("프로필 표시줄은 지울 수 없어요.",true);return;}
        string name=display.PartName(id,Parts);
        ToggleWidget(id);spent=id;
        Note($"{name} 항목을 지웠어요. 실행 취소를 누르면 되돌아와요.");
    }
    void AddButton(int n,Tile tile){
        if(n<0){Note("이 프로필의 버튼 24개를 모두 사용했어요. 고정 버튼을 추가하거나 쓰지 않는 버튼을 삭제하세요.",true);return;}
        int cell=PanelLayout.FreeCell(Parts);
        if(cell<0){Note("빈칸이 없어요. 위젯을 줄이거나 버튼을 삭제하세요.",true);return;}
        Part[] next=[..Parts];
        next[n]=next[n] with{Area=PanelLayout.Cell(cell),Hidden=false,Interaction=tile with{Stored=false}};
        display.FitButtons(next);id=n;Set(next);
    }
    internal void AddProfileButton(){
        int slot=display.Allocate(Parts,PanelLayout.Buttons);
        var fresh=PanelLayout.Create(PanelLayout.Buttons,PanelLayout.Buttons).Interaction!;
        var stored=Enumerable.Range(PanelLayout.Buttons,Profile.Capacity).Where(n=>Parts[n].Interaction!.Stored).ToArray();
        if(copied==null&&stored.Length==0){AddButton(slot,fresh);return;}
        var entries=new List<(string,Action)>{("새 버튼",()=>AddButton(slot,fresh))};
        if(copied is Tile copy)entries.Add(("복사한 버튼 붙여넣기  ·  "+copy.Name,()=>AddButton(slot,copy)));
        foreach(int n in stored){var tile=Parts[n].Interaction!;entries.Add(("보관된 버튼  ·  "+tile.Name,()=>AddButton(n,tile)));}
        var at=library.PointToClient(Cursor.Position);
        OpenMenu(library,at.X,at.Y,ToolStripDropDownDirection.Default,entries);
    }
    void OpenMenu(Control owner,int x,int y,ToolStripDropDownDirection direction,IEnumerable<(string Text,Action Run)> entries){
        var menu=Theme.Menu();
        foreach(var entry in entries)menu.Items.Add(entry.Text,null,(_,_)=>entry.Run());
        menu.Closed+=(_,_)=>BeginInvoke(menu.Dispose);menu.Show(owner,new Point(x,y),direction);
    }
    void ChoosePreset()=>OpenMenu(canvas,0,568,ToolStripDropDownDirection.AboveRight,
        [("사진 중심  ·  3 × 3",()=>Preset(0)),("달력과 시계",()=>Preset(1)),("플립과 그래프",()=>Preset(2))]);
    void ChooseReset()=>OpenMenu(canvas,768,568,ToolStripDropDownDirection.AboveLeft,[
        ("위젯 배치 초기화  ·  모든 프로필",()=>{
            if(Confirm("모든 프로필의 위젯을 처음 배치로 되돌리고 고정 버튼과 사진을 화면에서 지울까요?"))
                Change(()=>{data.Layout=[..PanelLayout.Defaults];foreach(var p in data.Profiles)p.Own.Clear();});
        }),
        (Deck.Names[display.Current]+" 프로필 버튼 초기화",()=>{
            if(Confirm($"{Deck.Names[display.Current]} 프로필의 버튼을 처음 상태로 되돌릴까요?"))
                Change(()=>{
                    var own=data.Profiles[display.Current].Own;
                    foreach(var (n,part) in own.ToArray())if(part.Interaction!=null)own[n]=PanelLayout.Defaults[n];
                    data.Profiles[display.Current]=new Profile(display.Current==2?20:16){Own=own};
                });
        })]);
    bool Confirm(string text)=>MessageBox.Show(this,text,"초기화",MessageBoxButtons.YesNo)==DialogResult.Yes;
    internal void Preset(int n){
        Part[] p=[..Parts];
        for(int i=0;i<PanelLayout.Buttons;i++){
            var d=PanelLayout.Defaults[i];
            p[i]=PanelLayout.Repeatable(i)&&p[i].Interaction!=null?d:p[i] with{Area=d.Area,Hidden=d.Hidden,Design=0};
        }
        if(n==0){
            p[0]=p[0] with{Hidden=true};
            p[1]=p[1] with{Area=PanelLayout.Cells(0,3,3,1)};
            p[8]=p[8] with{Area=PanelLayout.Cells(0,0,3,3),Hidden=false};
        }else if(n==1){
            p[0]=p[0] with{Hidden=true};
            p[12]=p[12] with{Area=PanelLayout.Cells(0,0,2,2),Hidden=false};
            p[13]=p[13] with{Area=PanelLayout.Cells(2,0,1,1),Hidden=false};
            p[8]=p[8] with{Area=PanelLayout.Cells(2,1,1,1),Hidden=false};
            p[1]=p[1] with{Design=1};
            p[2]=p[2] with{Design=2};
        }else{
            p[0]=p[0] with{Design=1};
            p[2]=p[2] with{Design=1};
            p[3]=p[3] with{Design=2};p[4]=p[4] with{Design=1};p[5]=p[5] with{Design=2};
        }
        display.FitButtons(p);
        id=n==0?8:n==1?12:0;
        // An example replaces shared widgets, so what it adds is shared too.
        Set(p,pin:true);
    }
    void OpenChoices(){
        choices.Items.Clear();
        for(int i=0;i<Parts.Length;i++){
            if(Parts[i].Hidden)continue;
            int index=i;
            choices.Items.Add(display.PartName(i,Parts),null,(_,_)=>SelectPart(index));
        }
        choices.Show(picker,0,picker.Height);
    }
    // While dragging, the preview and the touch panel show parts that are not stored yet.
    void ShowDraft(Part[] parts){Parts=parts;display.Draft=parts;RefreshPreview();}

    sealed class Surface:Control {
        readonly Editor host;
        Part[]? start;
        internal bool Dragging=>start!=null;
        Point origin;
        bool scale;
        public Surface(Editor editor){host=editor;DoubleBuffered=true;BackColor=Art.Night;AccessibleName="화면 미리보기";}
        static Point PointOnPanel(Point p)=>new(p.X*4/3,p.Y*4/3);
        static Rectangle HandleBox(Rectangle r)=>new(r.Right-17,r.Bottom-17,17,17);
        protected override void OnPaint(PaintEventArgs e){
            var g=e.Graphics;Art.Quality(g);g.ScaleTransform(.75f,.75f);
            if(host.grid.Checked)PanelLayout.Guides(g);
            host.display.Render(g,host.Parts);
            using var edge=new Pen(Color.FromArgb(75,Art.Soft),1);
            foreach(var part in host.Parts)if(!part.Hidden)g.DrawRectangle(edge,part.Area);
            for(int i=0;i<PanelLayout.Buttons;i++){
                var part=host.Parts[i];
                if(part.Hidden||!PanelLayout.Optional(i)||!host.display.Pinned(i))continue;
                var badge=new Rectangle(part.Area.X+5,part.Area.Y+5,26,26);
                Art.Box(g,badge,13,Art.Plum);
                Art.Text(g,"\uE718",badge,14,Art.Ink,"Segoe MDL2 Assets");
            }
            if(host.item.Hidden||host.item.Area.IsEmpty)return;
            var r=host.item.Area;
            using var border=new Pen(host.display.LayoutError(host.Parts)==null?Art.Focus:Art.Warn,3);
            using var outline=Art.Shape(Rectangle.Inflate(r,-2,-2),14);g.DrawPath(border,outline);
            if(host.key==null)Art.Box(g,HandleBox(r),5,border.Color);
        }
        protected override void OnMouseDown(MouseEventArgs e){
            if(e.Button==MouseButtons.Right&&start==null){
                int n=PanelLayout.Hit(host.Parts,PointOnPanel(e.Location));
                if(n>=0&&(n>=PanelLayout.Buttons||PanelLayout.Optional(n))){
                    host.SelectPart(n);
                    host.OpenMenu(this,e.X,e.Y,ToolStripDropDownDirection.Default,[
                        (host.display.Pinned(n)?"고정 해제  ·  이 프로필에만 두기":"모든 프로필에 고정",()=>host.TogglePin(n)),
                        ("삭제  ·  Delete 키",()=>host.ToggleWidget(n))]);
                }
                return;
            }
            if(e.Button!=MouseButtons.Left)return;
            Focus();
            origin=PointOnPanel(e.Location);
            int hit=PanelLayout.Hit(host.Parts,origin);
            if(hit<0)return;
            host.SelectPart(hit);
            start=host.Parts;scale=host.key==null&&HandleBox(host.item.Area).Contains(origin);Capture=true;
        }
        protected override void OnMouseDoubleClick(MouseEventArgs e){
            if(e.Button!=MouseButtons.Left||!host.item.Area.Contains(PointOnPanel(e.Location)))return;
            CancelDrag();
            if(host.key is {Action:1})host.PickApp();
            else if(host.key!=null)host.caption.Focus();
            else if(PanelLayout.Repeatable(host.id))host.ChoosePhoto(this,e.X,e.Y);
        }
        protected override void OnMouseMove(MouseEventArgs e){
            var p=PointOnPanel(e.Location);
            Cursor=host.key==null&&!host.item.Hidden&&HandleBox(host.item.Area).Contains(p)?Cursors.SizeNWSE:Cursors.SizeAll;
            if(start==null)return;
            var next=PanelLayout.Drag(start,host.id,origin,p,scale);
            if(host.id<PanelLayout.Buttons)host.display.FitButtons(next);
            if(!next.SequenceEqual(host.Parts))host.ShowDraft(next);
        }
        protected override void OnMouseUp(MouseEventArgs e){
            if(start==null)return;
            var after=host.Parts;host.Parts=start;start=null;Capture=false;
            host.Set(after);
        }
        protected override void OnMouseCaptureChanged(EventArgs e){if(!Capture)CancelDrag();}
        internal void CancelDrag(){
            if(start==null)return;
            host.Parts=start;start=null;Capture=false;host.SelectPart(host.id);
        }
    }
}
