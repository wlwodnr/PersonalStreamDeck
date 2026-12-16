partial class Editor {
    void EditLayout(){
        display.CancelGesture();
        using var dialog=new LayoutEditor(this);
        try{
            if(dialog.ShowDialog(this)==DialogResult.OK&&!dialog.Parts.SequenceEqual(data.Layout))
                Change(()=>data.Layout=dialog.Parts);
        }finally{display.Draft=null;display.CancelGesture();}
    }

    internal sealed class LayoutEditor:Form {
        internal Part[] Parts;
        readonly DisplayView view;
        readonly Surface canvas;
        readonly Pill picker,picture;
        readonly ContextMenuStrip choices=new();
        readonly NumericUpDown[] fields=new NumericUpDown[6];
        readonly CheckBox plain,snap;
        readonly Pill visible;
        readonly Panel library,side;
        readonly Pill[] toggles=new Pill[PanelLayout.Grid];
        readonly Pill fill,ink,accent,apply,undo,redo;
        readonly Label hint;
        readonly Stack<Part[]> past=new(),future=new();
        readonly System.Windows.Forms.Timer timer=new(){Interval=1000};
        bool syncing;
        int id;
        Part item=>Parts[id];
        internal LayoutEditor(Editor owner){
            view=owner.display;
            Parts=[..view.Data.Layout];
            Text="Mercury Deck  ·  화면 배치";BackColor=Art.Night;ForeColor=Art.Ink;Font=owner.Font;
            ClientSize=new(1104,664);AutoScaleMode=AutoScaleMode.None;
            StartPosition=FormStartPosition.CenterParent;FormBorderStyle=FormBorderStyle.FixedDialog;
            MaximizeBox=MinimizeBox=false;
            Lab(this,"위젯 편집",24,16,150,44,26);
            Btn(this,"＋ 위젯 목록",174,20,144,ShowLibrary).Accent=true;
            snap=Put(this,new CheckBox{Text="격자 맞춤",Checked=true},344,20,144,38);

            undo=Btn(this,"실행 취소",496,20,98,()=>History(past,future));
            redo=Btn(this,"다시 실행",600,20,98,()=>History(future,past));
            Btn(this,"초기화",704,20,88,()=>Set([..PanelLayout.Defaults]));
            canvas=Put(this,new Surface(this),24,80,768,450);
            snap.CheckedChanged+=(_,_)=>canvas.Invalidate();
            hint=Lab(this,"",24,538,768,36,15);
            Btn(this,"좌우 반전",24,596,114,()=>Set(Parts.Select(p=>p with{Area=new(1024-p.Area.Right,p.Area.Y,p.Area.Width,p.Area.Height)}).ToArray()));
            Btn(this,"상하 반전",146,596,114,()=>Set(Parts.Select(p=>p with{Area=new(p.Area.X,600-p.Area.Bottom,p.Area.Width,p.Area.Height)}).ToArray()));
            Lab(this,"변경 사항은 적용 후 편집기에서 저장하세요.",276,596,440,38,14,true);
            Btn(this,"취소",814,596,116,()=>DialogResult=DialogResult.Cancel).DialogResult=DialogResult.Cancel;
            apply=Btn(this,"배치 적용",938,596,142,()=>DialogResult=DialogResult.OK);apply.Accent=true;
            CancelButton=Controls.OfType<Pill>().Single(b=>b.Text=="취소");
            side=Put(this,new Panel{BackColor=Art.Panel},814,20,266,554);
            Lab(side,"편집할 항목",16,12,220,28,16);
            picker=Btn(side,"",16,44,234,OpenChoices);
            for(int i=0;i<PanelLayout.Names.Length;i++){
                int index=i;
                choices.Items.Add(PanelLayout.Names[i],null,(_,_)=>SelectPart(index));
            }
            visible=Btn(side,"위젯 삭제",16,85,234,()=>ToggleWidget(id));
            library=Put(this,new Panel{BackColor=Art.Panel},814,20,266,554);
            Lab(library,"위젯 목록",16,10,180,42,21);
            Lab(library,"모든 프로필에서 함께 사용해요.",16,52,236,32,14,true);
            for(int i=0;i<PanelLayout.Grid;i++){
                int n=i,y=96+62*i;
                var choose=Btn(library,PanelLayout.Names[i],12,y,142,()=>{SelectPart(n);ShowProperties();});
                choose.Swatch=Parts[i].Highlight;
                toggles[i]=Btn(library,"",160,y,94,()=>ToggleWidget(n));
            }
            Btn(library,"선택 항목 꾸미기",16,492,234,ShowProperties);
            library.Hide();
            string[] labels=["가로 위치","세로 위치","너비","높이","모서리 반경","글자 크기 (%)"];
            for(int i=0;i<6;i++){
                int index=i,x=16+i%2*122,y=i>=4?397:128+i/2*72;
                Lab(side,labels[i],x,y,114,24,14,true);
                fields[i]=Put(side,new NumericUpDown{Minimum=0,Maximum=1024,BackColor=Art.C("#333347"),ForeColor=Art.Ink},x,y+26,112,30);
                fields[i].ValueChanged+=(_,_)=>NumberChanged(index);
            }
            fill=Btn(side,"배경",16,278,112,()=>ColorPick(0));
            ink=Btn(side,"글자",138,278,112,()=>ColorPick(1));
            accent=Btn(side,"강조색",16,324,112,()=>ColorPick(2));
            picture=Btn(side,"사진 선택",138,324,112,ImportPhoto);
            plain=Put(side,new CheckBox(),16,364,234,32);
            plain.CheckedChanged+=(_,_)=>UpdatePart(item with{Plain=plain.Checked});
            Btn(side,"선택 항목 초기화",16,492,234,()=>UpdatePart(PanelLayout.Defaults[id]));
            timer.Tick+=(_,_)=>canvas.Invalidate();
            Shown+=(_,_)=>timer.Start();
            SelectPart(0);
        }
        protected override void Dispose(bool disposing){
            if(disposing){timer.Dispose();choices.Dispose();}
            base.Dispose(disposing);
        }
        internal void ShowLibrary(){
            side.Hide();library.BringToFront();library.Show();
            RefreshPreview();
        }
        void ShowProperties(){library.Hide();side.Show();}
        internal void ToggleWidget(int n){
            if(n>=PanelLayout.Grid)return;
            SelectPart(n);
            if(item.Hidden){
                var area=PanelLayout.FreeArea(Parts,n);
                if(area==null){
                    hint.ForeColor=Color.LightSalmon;
                    hint.Text="빈 공간이 부족해요. 다른 위젯을 줄이거나 옮긴 뒤 다시 추가하세요.";
                    return;
                }
                UpdatePart(item with{Hidden=false,Area=area.Value});
            }else UpdatePart(item with{Hidden=true});
        }
        void OpenChoices()=>choices.Show(picker,0,picker.Height);
        void ImportPhoto(){
            using var file=new OpenFileDialog{Filter="시계 배경|*.png;*.jpg;*.jpeg;*.bmp"};
            if(file.ShowDialog(this)!=DialogResult.OK)return;
            try{
                using var image=Image.FromFile(file.FileName);
                using var bmp=new Bitmap(320,262);
                using(var g=Graphics.FromImage(bmp)){
                    Art.Quality(g);
                    float zoom=Math.Max(320f/image.Width,262f/image.Height);
                    float w=image.Width*zoom,h=image.Height*zoom;
                    g.DrawImage(image,(320-w)/2,(262-h)/2,w,h);
                }
                using var buffer=new MemoryStream();
                bmp.Save(buffer,System.Drawing.Imaging.ImageFormat.Png);
                UpdatePart(item with{Picture=Convert.ToBase64String(buffer.ToArray()),Plain=false});
            }catch(Exception ex){MessageBox.Show(this,ex.Message,"사진을 열 수 없어요");}
        }
        void NumberChanged(int index){
            if(syncing)return;
            int n=(int)fields[index].Value;
            var r=item.Area;
            switch(index){
                case 0:r.X=n;break;
                case 1:r.Y=n;break;
                case 2:r.Width=n;break;
                case 3:r.Height=n;break;
                case 5:UpdatePart(item with{FontPercent=n});return;
                default:UpdatePart(item with{Radius=n});return;
            }
            UpdatePart(item with{Area=r});
        }
        void ColorPick(int index){
            using var dlg=new ColorDialog{FullOpen=true,Color=index switch{0=>item.Background,1=>item.Text,_=>item.Highlight}};
            if(dlg.ShowDialog(this)!=DialogResult.OK)return;
            string hex=$"#{dlg.Color.R:X2}{dlg.Color.G:X2}{dlg.Color.B:X2}";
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
            if(parts.SequenceEqual(Parts))return;
            past.Push(Parts);future.Clear();Parts=parts;RefreshPreview();
        }
        internal void UpdatePart(Part value){
            if(syncing)return;
            Part[] next=[..Parts];next[id]=value;Set(next);
        }
        void RefreshPreview(){
            syncing=true;
            picker.Text=PanelLayout.Names[id]+"     ▾";
            picture.Visible=id==0;
            visible.Visible=id<PanelLayout.Grid;visible.Text=item.Hidden?"위젯 추가":"위젯 삭제";
            for(int i=0;i<toggles.Length;i++){
                toggles[i].Text=Parts[i].Hidden?"＋ 추가":"삭제";
                toggles[i].Accent=Parts[i].Hidden;toggles[i].Invalidate();
            }
            bool gauge=id is >=3 and <=5;
            plain.Visible=id==0||gauge;plain.Text=gauge?"배경 숨기기":"사진 대신 단색 사용";plain.Checked=item.Plain;
            fill.Visible=ink.Visible=fields[4].Enabled=fields[5].Enabled=id!=PanelLayout.Grid;
            accent.Visible=id!=PanelLayout.Grid&&id!=0;
            fill.Swatch=item.Background;ink.Swatch=item.Text;accent.Swatch=item.Highlight;
            fill.Invalidate();ink.Invalidate();accent.Invalidate();
            var r=item.Area;var min=PanelLayout.Min[id];
            void Field(int i,int value,int low,int high){
                var c=fields[i];c.Minimum=low;c.Maximum=high;c.Value=value;
            }
            Field(0,r.X,0,1024-r.Width);Field(1,r.Y,0,600-r.Height);
            Field(2,r.Width,min.Width,1024-r.X);Field(3,r.Height,min.Height,600-r.Y);
            Field(4,item.Radius,0,48);Field(5,item.FontPercent,75,115);
            undo.Enabled=past.Count>0;redo.Enabled=future.Count>0;
            var error=PanelLayout.Error(Parts);
            apply.Enabled=error==null;
            hint.ForeColor=error==null?Art.Soft:Color.LightSalmon;
            hint.Text=error??"끌어서 이동하고 오른쪽 아래 점으로 크기를 바꾸세요. 같은 크기끼리 끌어 놓으면 자리가 바뀝니다.";
            view.Draft=Parts;view.Window.Invalidate();canvas.Invalidate();syncing=false;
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
                if(host.snap.Checked){
                    using var dots=new SolidBrush(Color.FromArgb(80,Art.Soft));
                    for(int y=0;y<600;y+=PanelLayout.Step)
                        for(int x=0;x<1024;x+=PanelLayout.Step)g.FillRectangle(dots,x,y,1.4f,1.4f);
                }
                host.view.Render(g,host.Parts);
                using var edge=new Pen(Color.FromArgb(75,Art.Soft),1);
                foreach(var part in host.Parts)if(!part.Hidden)g.DrawRectangle(edge,part.Area);
                if(host.item.Hidden)return;
                var r=host.item.Area;
                using var border=new Pen(host.apply.Enabled?Color.FromArgb(144,174,255):Color.LightSalmon,3);
                g.DrawRectangle(border,Rectangle.Inflate(r,-2,-2));
                Art.Box(g,HandleBox(r),5,border.Color);
            }
            protected override void OnMouseDown(MouseEventArgs e){
                if(e.Button!=MouseButtons.Left)return;
                origin=PointOnPanel(e.Location);
                int hit=PanelLayout.Hit(host.Parts,origin);
                if(!host.item.Hidden&&host.item.Area.Contains(origin))hit=host.id;
                if(hit<0)return;
                host.ShowProperties();host.SelectPart(hit);
                start=host.Parts;scale=HandleBox(host.item.Area).Contains(origin);Capture=true;
            }
            protected override void OnMouseMove(MouseEventArgs e){
                var p=PointOnPanel(e.Location);
                Cursor=(!host.item.Hidden&&HandleBox(host.item.Area).Contains(p))?Cursors.SizeNWSE:Cursors.SizeAll;
                if(start==null)return;
                int i=host.id,dx=p.X-origin.X,dy=p.Y-origin.Y;
                var r=start[i].Area;
                Part[] next=[..start];
                int target=PanelLayout.Hit(start,p);
                if(host.snap.Checked){
                    if(dx!=0)dx=PanelLayout.Snap((scale?r.Right:r.X)+dx)-(scale?r.Right:r.X);
                    if(dy!=0)dy=PanelLayout.Snap((scale?r.Bottom:r.Y)+dy)-(scale?r.Bottom:r.Y);
                }
                if(scale){
                    r.Width=Math.Clamp(r.Width+dx,PanelLayout.Min[i].Width,1024-r.X);
                    r.Height=Math.Clamp(r.Height+dy,PanelLayout.Min[i].Height,600-r.Y);
                }else if(target>=0&&target!=i&&start[target].Area.Size==r.Size){
                    next[target]=start[target] with{Area=r};r=start[target].Area;
                }else{
                    r.X=Math.Clamp(r.X+dx,0,1024-r.Width);
                    r.Y=Math.Clamp(r.Y+dy,0,600-r.Height);
                }
                next[i]=start[i] with{Area=r};
                host.Parts=next;host.RefreshPreview();
            }
            protected override void OnMouseUp(MouseEventArgs e){
                if(start==null)return;
                var after=host.Parts;host.Parts=start;start=null;Capture=false;host.Set(after);
            }
            protected override void OnMouseCaptureChanged(EventArgs e){
                if(!Capture&&start!=null){host.Parts=start;start=null;host.RefreshPreview();}
            }
        }
    }
}
