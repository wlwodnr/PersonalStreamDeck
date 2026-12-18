partial class Editor {
    void EditLayout(){
        display.CancelGesture();
        using var dialog=new LayoutEditor(this);
        try{
            if(dialog.ShowDialog(this)==DialogResult.OK&&!dialog.Parts.SequenceEqual(display.Compose()))
                Change(()=>PanelLayout.Store(data,display.Current,dialog.Parts));
        }finally{display.Draft=null;display.CancelGesture();}
    }

    internal sealed partial class LayoutEditor:Form {
        internal Part[] Parts;
        readonly DisplayView view;
        readonly Surface canvas;
        readonly Pill picker,picture,design,editButton;
        readonly TextBox caption;
        readonly Label summary;
        readonly Label[] labels=new Label[6];
        readonly WidgetList library;
        readonly ContextMenuStrip choices=new();
        readonly NumericUpDown[] fields=new NumericUpDown[6];
        readonly CheckBox plain,snap;
        readonly Pill visible;
        readonly Panel side;
        readonly Pill fill,ink,accent,apply,undo,redo;
        readonly Label hint;
        readonly Stack<Part[]> past=new(),future=new();
        readonly System.Windows.Forms.Timer timer=new(){Interval=1000};
        bool syncing;
        int id;
        Part item=>Parts[id];
        internal LayoutEditor(Editor owner){
            view=owner.display;
            Parts=view.Compose();
            Text="Mercury Deck  ·  화면 배치";BackColor=Art.Night;ForeColor=Art.Ink;Font=owner.Font;
            ClientSize=new(Math.Min(1344,Screen.FromControl(owner).WorkingArea.Width-30),664);AutoScroll=true;AutoScaleMode=AutoScaleMode.None;
            StartPosition=FormStartPosition.CenterParent;FormBorderStyle=FormBorderStyle.FixedDialog;
            MaximizeBox=MinimizeBox=false;
            Lab(this,"화면 배치",24,16,150,44,26);
            Lab(this,Deck.Names[view.Current]+"   ·   9 × 6",174,20,160,38,16,true);
            snap=Put(this,new CheckBox{Text="격자 표시",Checked=true},344,20,144,38);

            undo=Btn(this,"실행 취소",496,20,98,()=>History(past,future));
            redo=Btn(this,"다시 실행",600,20,98,()=>History(future,past));
            Btn(this,"초기화",704,20,88,()=>Set(PanelLayout.Compose(PanelLayout.Defaults,view.Data.Profiles[view.Current])));
            canvas=Put(this,new Surface(this),24,80,768,450);
            snap.CheckedChanged+=(_,_)=>canvas.Invalidate();
            hint=Lab(this,"",24,538,768,36,15);
            Btn(this,"좌우 반전",24,596,114,()=>Set(Parts.Select(p=>p with{Area=new(1024-p.Area.Right,p.Area.Y,p.Area.Width,p.Area.Height)}).ToArray()));
            Btn(this,"상하 반전",146,596,114,()=>Set(Parts.Select(p=>p with{Area=new(p.Area.X,600-p.Area.Bottom,p.Area.Width,p.Area.Height)}).ToArray()));
            Btn(this,"배치 예시  ▾",272,596,136,ChoosePreset);
            Lab(this,"적용 후 편집기에서 저장하세요.",421,596,369,38,14,true);
            Btn(this,"취소",1054,596,116,()=>DialogResult=DialogResult.Cancel).DialogResult=DialogResult.Cancel;
            apply=Btn(this,"배치 적용",1178,596,142,()=>{
                for(int i=0;i<PanelLayout.Buttons;i++){
                    if(Parts[i].Hidden||Parts[i].Interaction is not Tile t)continue;
                    if(t.Action!=0&&Actions.Validate(t)==null)continue;
                    SelectPart(i);hint.ForeColor=Color.LightSalmon;
                    hint.Text=Actions.Validate(t)??"상호작용 버튼에 실행 동작을 지정하세요.";return;
                }
                DialogResult=DialogResult.OK;
            });apply.Accent=true;
            CancelButton=Controls.OfType<Pill>().Single(b=>b.Text=="취소");
            side=Put(this,new Panel{BackColor=Art.Panel},1054,20,266,554);
            Lab(side,"편집할 항목",16,12,220,28,16);
            picker=Btn(side,"",16,44,234,OpenChoices);
            visible=Btn(side,"위젯 삭제",16,85,234,()=>ToggleWidget(id));
            library=Put(this,new WidgetList(this),810,20,226,554);
            Lab(this,"끌어서 화면에 놓으세요",810,596,226,38,15,true);
            string[] titles=["시작 열","시작 행","너비 (칸)","높이 (칸)","모서리 반경","글자 크기 (%)"];
            for(int i=0;i<6;i++){
                int index=i,x=16+i%2*122,y=i>=4?397:128+i/2*72;
                labels[i]=Lab(side,titles[i],x,y,114,24,14,true);
                fields[i]=Put(side,new NumericUpDown{Minimum=0,Maximum=1024,BackColor=Art.Control,ForeColor=Art.Ink},x,y+26,112,30);
                fields[i].ValueChanged+=(_,_)=>NumberChanged(index);
            }
            fill=Btn(side,"배경",16,278,112,()=>ColorPick(0));
            ink=Btn(side,"글자",138,278,112,()=>ColorPick(1));
            accent=Btn(side,"강조색",16,324,112,()=>ColorPick(2));
            picture=Btn(side,"사진 선택",16,324,112,ImportPhoto);
            design=Btn(side,"디자인",138,324,112,()=>UpdatePart(item with{Design=(item.Design+1)%3}));
            plain=Put(side,new CheckBox(),16,364,234,32);
            plain.CheckedChanged+=(_,_)=>UpdatePart(item with{Plain=plain.Checked});
            editButton=Btn(side,"버튼 디자인 · 실행 동작",16,278,234,EditButton);
            editButton.Accent=true;
            summary=Lab(side,"",16,323,234,128,14,true);summary.AutoEllipsis=true;
            Lab(side,"이름",16,455,42,29,14,true);
            caption=Input(side,60,456,190);caption.MaxLength=32;
            caption.TextChanged+=(_,_)=>{
                if(syncing)return;
                UpdatePart(item.Interaction is Tile t?item with{Interaction=t with{Name=caption.Text}}:item with{Caption=caption.Text});
            };
            Btn(side,"선택 항목 초기화",16,492,234,()=>{
                if(PanelLayout.Repeatable(id))UpdatePart(PanelLayout.Create(item.Interaction==null?PanelLayout.Frame:PanelLayout.Extra,id) with{Hidden=false,Area=item.Area});
                else if(id<PanelLayout.Buttons)UpdatePart(PanelLayout.Defaults[id]);
                else UpdatePart(view.Compose()[id]);
            });
            view.widgets.FrameChanged+=RefreshFrame;
            timer.Tick+=(_,_)=>canvas.Invalidate();
            Shown+=(_,_)=>timer.Start();
            SelectPart(0);
        }
        void RefreshFrame()=>canvas.Invalidate();
        protected override void Dispose(bool disposing){
            if(disposing){view.widgets.FrameChanged-=RefreshFrame;timer.Dispose();choices.Dispose();}
            base.Dispose(disposing);
        }
        internal void ToggleWidget(int n){
            if(!PanelLayout.Optional(n))return;
            SelectPart(n);
            if(item.Hidden){
                var area=PanelLayout.FreeArea(Parts,n);
                if(area==null){
                    hint.ForeColor=Color.LightSalmon;
                    hint.Text="빈 공간이 부족해요. 다른 위젯을 줄이거나 옮긴 뒤 다시 추가하세요.";
                    return;
                }
                UpdatePart(item with{Hidden=false,Area=area.Value});

            }else UpdatePart(PanelLayout.Repeatable(id)?PanelLayout.Defaults[id]:item with{Hidden=true});
        }
        void ChoosePreset(){
            var menu=new ContextMenuStrip();
            string[] labels=["사진 중심  ·  3 × 3","달력과 시계","플립과 그래프"];
            for(int i=0;i<labels.Length;i++){
                int index=i;
                menu.Items.Add(labels[i],null,(_,_)=>Preset(index));
            }
            menu.Closed+=(_,_)=>BeginInvoke(menu.Dispose);menu.Show(this,272,592);
        }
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
            view.FitButtons(p);
            id=n==0?8:n==1?12:0;
            Set(p);RefreshPreview();
        }
        void OpenChoices(){
            choices.Items.Clear();
            for(int i=0;i<Parts.Length;i++){
                if(Parts[i].Hidden)continue;
                int index=i;
                choices.Items.Add(view.PartName(i,Parts),null,(_,_)=>SelectPart(index));
            }
            choices.Show(picker,0,picker.Height);
        }
        void EditButton(){
            if(item.Interaction is not Tile tile)return;
            var draft=new Deck();
            draft.Profiles[0].Tiles[0]=tile with{};
            using var dialog=new Editor(draft,true);
            if(dialog.ShowDialog(this)==DialogResult.OK)
                UpdatePart(item with{Interaction=dialog.key with{}});
        }
        void ImportPhoto(){
            bool frame=PanelLayout.Repeatable(id)&&item.Interaction==null;
            using var file=new OpenFileDialog{Filter=frame?"사진 또는 GIF|*.gif;*.avif;*.png;*.jpg;*.jpeg;*.bmp":"시계 배경|*.avif;*.png;*.jpg;*.jpeg;*.bmp"};
            if(file.ShowDialog(this)!=DialogResult.OK)return;
            try{
                if(frame){
                    string asset=FrameArt.Import(file.FileName);
                    if(item.Hidden){
                        var area=PanelLayout.FreeArea(Parts,id);
                        if(area==null){MessageBox.Show(this,"위젯을 줄여 빈칸을 만들어 주세요.");return;}
                        UpdatePart(item with{Caption=Path.GetFileName(file.FileName),Asset=asset,Area=area.Value,Hidden=false});
                    }else UpdatePart(item with{Caption=Path.GetFileName(file.FileName),Asset=asset});
                    return;
                }
                using var image=PictureLoader.Load(file.FileName);
                UpdatePart(item with{Picture=Art.Thumbnail(image,320,262,cover:true),Plain=false});
            }catch(Exception ex){MessageBox.Show(this,ex.Message,"사진을 열 수 없어요");}
        }
        void NumberChanged(int index){
            if(syncing)return;
            int n=(int)fields[index].Value;
            var r=item.Area;
            switch(index){
                case 0:r.X=PanelLayout.Left+(n-1)*PanelLayout.W;break;
                case 1:r.Y=PanelLayout.Top+(n-1)*PanelLayout.H;break;
                case 2:r.Width=n*PanelLayout.W;break;
                case 3:r.Height=n*PanelLayout.H;break;
                case 5:UpdatePart(item with{FontPercent=n});return;
                default:UpdatePart(item with{Radius=n});return;
            }
            UpdatePart(item with{Area=r});
        }
        void ColorPick(int index){
            using var dlg=new ColorDialog{FullOpen=true,Color=index switch{0=>item.Background,1=>item.Text,_=>item.Highlight}};
            if(dlg.ShowDialog(this)!=DialogResult.OK)return;
            string hex=Art.Hex(dlg.Color);
            UpdatePart(index switch{
                0=>item with{Fill=hex,Plain=id==0},
                1=>item with{Ink=hex},
                _=>item with{Accent=hex}
            });
        }
        internal void SelectPart(int n){id=n;RefreshPreview();}
        void History(Stack<Part[]> src,Stack<Part[]> dst){
            if(!src.TryPop(out var prev))return;
            dst.Push(Parts);Parts=prev;RefreshPreview();
        }
        void Set(Part[] parts){
            if(parts.SequenceEqual(Parts)){RefreshPreview();return;}
            past.Push(Parts);future.Clear();Parts=parts;RefreshPreview();
        }
        internal void UpdatePart(Part value){
            if(syncing)return;
            Part[] next=[..Parts];next[id]=value;
            if(id<PanelLayout.Buttons)view.FitButtons(next);
            else{
                int target=PanelLayout.Hit(Parts,value.Area.Location);
                if(target>=PanelLayout.Buttons&&target!=id)next[target]=Parts[target] with{Area=item.Area};
            }
            Set(next);
        }
        void RefreshPreview(){
            syncing=true;
            try{SyncSelection();}finally{syncing=false;}
        }
        void SyncSelection(){
            if(id>=PanelLayout.Buttons&&(item.Hidden||item.Area.IsEmpty)||PanelLayout.Repeatable(id)&&item.Hidden)
                id=Array.FindIndex(Parts,p=>!p.Hidden);
            var tile=item.Interaction;
            bool button=tile!=null;
            editButton.Visible=summary.Visible=button;
            labels[4].Visible=labels[5].Visible=fields[4].Visible=fields[5].Visible=!button;
            if(tile!=null){
                string kind=tile.Action switch{1=>"프로그램 · 파일 · 폴더",2=>"웹사이트",3=>"단축키",_=>"동작 없음"};
                string target=tile.Action==3?Actions.ShortcutText(tile):tile.Target;
                summary.Text=(id<PanelLayout.Buttons?"전체 프로필 공통":Deck.Names[view.Current]+" 프로필")+"  ·  "+kind+"\n"+(target==""?"실행 동작을 지정하세요.":target);
            }
            caption.PlaceholderText=button?"버튼 이름":"편집용 이름";
            string title=tile?.Name??item.Caption;
            if(caption.Text!=title)caption.Text=title;
            string label=view.PartName(id,Parts);
            picker.Text=(label.Length>11?label[..10]+"…":label)+"   "+PanelLayout.Span(item.Area)+"   ▾";
            bool frame=PanelLayout.Repeatable(id)&&item.Interaction==null;
            picture.Visible=id==0||frame;
            picture.Text=frame?"사진 · GIF":"사진 선택";
            design.Visible=!button&&PanelLayout.Optional(id);
            design.Text=Widgets.Styles(id)[item.Design];
            visible.Visible=PanelLayout.Optional(id);visible.Text=item.Hidden?"위젯 추가":"위젯 삭제";
            library.Invalidate();
            bool gauge=id is >=3 and <=5;
            plain.Visible=id==0||gauge;plain.Text=gauge?"배경 숨기기":"사진 대신 단색 사용";plain.Checked=item.Plain;
            fill.Visible=ink.Visible=fields[2].Enabled=fields[3].Enabled=fields[4].Enabled=fields[5].Enabled=!button;
            accent.Visible=!button&&id!=0&&!frame;
            fill.Swatch=item.Background;ink.Swatch=item.Text;accent.Swatch=item.Highlight;
            fill.Invalidate();ink.Invalidate();accent.Invalidate();
            var r=item.Area;var min=id>=PanelLayout.Buttons?item.Area.Size:PanelLayout.Min[id];
            void Field(int i,int value,int low,int high){
                var c=fields[i];
                high=Math.Max(low,high);
                c.Minimum=low;c.Maximum=high;
                c.Value=Math.Clamp(value,low,high);
            }
            int x=(r.X-PanelLayout.Left)/PanelLayout.W,y=(r.Y-PanelLayout.Top)/PanelLayout.H;
            // Start positions are one-based. A one-cell widget may start in column 9 or row 6.
            Field(0,x+1,1,PanelLayout.Cols-r.Width/PanelLayout.W+1);
            Field(1,y+1,1,PanelLayout.Rows-r.Height/PanelLayout.H+1);
            Field(2,r.Width/PanelLayout.W,min.Width/PanelLayout.W,Math.Min(frame?3:9,PanelLayout.Cols-x));
            Field(3,r.Height/PanelLayout.H,min.Height/PanelLayout.H,Math.Min(frame?3:6,PanelLayout.Rows-y));
            Field(4,item.Radius,0,48);Field(5,item.FontPercent,75,115);
            undo.Enabled=past.Count>0;redo.Enabled=future.Count>0;
            var error=view.LayoutError(Parts);
            apply.Enabled=error==null;
            hint.ForeColor=error==null?Art.Soft:Color.LightSalmon;
            bool spill=PanelLayout.FreeCount(Parts)<view.Data.Profiles.Max(p=>p.Tiles.Take(p.Rows*p.Columns).Count(t=>!t.Empty));
            hint.Text=error??(button?"오른쪽에서 이름을 수정하거나 ‘버튼 디자인 · 실행 동작’을 눌러 앱, 웹사이트, 단축키를 지정하세요.":spill?"공간이 부족한 탭에서는 뒤쪽 버튼이 숨겨져요. 위젯을 줄이면 다시 나타나요.":frame?"사진 · GIF를 눌러 파일을 선택하세요. 오른쪽 디자인 버튼으로 채우기, 맞추기, 액자를 전환해요.":id>=PanelLayout.Buttons?"버튼은 1 × 1 고정입니다. 빈칸이나 다른 버튼 위에 끌어 놓으세요.":"버튼과 위젯을 끌어서 이동하세요. 위젯 크기는 오른쪽 아래 점으로 바꿀 수 있어요.");
            view.Draft=Parts;view.Window.Invalidate();canvas.Invalidate();
        }

        sealed class Surface:Control {
            readonly LayoutEditor host;
            Part[]? start;
            Point origin;
            bool scale;
            public Surface(LayoutEditor editor){host=editor;DoubleBuffered=true;BackColor=Art.Night;}
            static Point PointOnPanel(Point p)=>new(p.X*4/3,p.Y*4/3);
            static Rectangle HandleBox(Rectangle r)=>new(r.Right-17,r.Bottom-17,17,17);
            protected override void OnPaint(PaintEventArgs e){
                var g=e.Graphics;Art.Quality(g);g.ScaleTransform(.75f,.75f);
                if(host.snap.Checked)PanelLayout.Guides(g);
                host.view.Render(g,host.Parts);
                using var edge=new Pen(Color.FromArgb(75,Art.Soft),1);
                foreach(var part in host.Parts)if(!part.Hidden)g.DrawRectangle(edge,part.Area);
                if(host.item.Hidden||host.item.Area.IsEmpty)return;
                var r=host.item.Area;
                using var border=new Pen(host.apply.Enabled?Color.FromArgb(144,174,255):Color.LightSalmon,3);
                g.DrawRectangle(border,Rectangle.Inflate(r,-2,-2));
                if(host.item.Interaction==null)Art.Box(g,HandleBox(r),5,border.Color);
            }
            protected override void OnMouseDown(MouseEventArgs e){
                if(e.Button!=MouseButtons.Left)return;
                origin=PointOnPanel(e.Location);
                int hit=PanelLayout.Hit(host.Parts,origin);
                if(!host.item.Hidden&&host.item.Area.Contains(origin))hit=host.id;
                if(hit<0)return;
                host.SelectPart(hit);
                start=host.Parts;scale=host.item.Interaction==null&&HandleBox(host.item.Area).Contains(origin);Capture=true;
            }
            protected override void OnMouseDoubleClick(MouseEventArgs e){
                if(e.Button!=MouseButtons.Left||!host.item.Area.Contains(PointOnPanel(e.Location)))return;
                start=null;Capture=false;
                if(host.item.Interaction!=null)host.EditButton();
                else if(PanelLayout.Repeatable(host.id))host.ImportPhoto();
            }
            protected override void OnMouseMove(MouseEventArgs e){
                var p=PointOnPanel(e.Location);
                Cursor=(host.item.Interaction==null&&!host.item.Hidden&&HandleBox(host.item.Area).Contains(p))?Cursors.SizeNWSE:Cursors.SizeAll;
                if(start==null)return;
                host.Parts=PanelLayout.Drag(start,host.id,origin,p,scale);
                if(host.id<PanelLayout.Buttons)host.view.FitButtons(host.Parts);
                host.RefreshPreview();
            }
            protected override void OnMouseUp(MouseEventArgs e){
                if(start==null)return;
                var after=host.Parts;host.Parts=start;start=null;Capture=false;
                if(host.view.LayoutError(after)==null)host.Set(after);
                else host.RefreshPreview();
            }
            protected override void OnMouseCaptureChanged(EventArgs e){
                if(!Capture&&start!=null){host.Parts=start;start=null;host.RefreshPreview();}
            }
        }
    }
}
