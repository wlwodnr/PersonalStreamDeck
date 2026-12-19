partial class Editor {
    void ChoosePhoto(Control owner,int x,int y){
        if(!PanelLayout.Repeatable(id)){ImportPhoto();return;}
        OpenMenu(owner,x,y,ToolStripDropDownDirection.BelowRight,[("파일에서 고르기",ImportPhoto),("넣었던 사진 다시 쓰기",ReusePhoto)]);
    }
    void ReusePhoto(){
        using var dialog=new PhotoLibrary(item.Asset);
        Pick(()=>dialog.ShowDialog(this)==DialogResult.OK&&dialog.Picked!=null,
            ()=>UpdatePart(item with{Caption="",Asset=dialog.Picked!,Zoom=100,PanX=0,PanY=0,Angle=0}));
    }

    // Photos and GIFs copied into the data folder, newest first.
    internal sealed class PhotoLibrary:Form {
        readonly Grid grid;
        readonly Pill apply;
        readonly Label status;
        internal string? Picked=>grid.Selected is >=0 and var n&&!grid.Photos[n].Broken?grid.Photos[n].Name:null;
        internal int Loaded=>grid.Photos.Count(p=>p.Broken||p.Image!=null);
        public PhotoLibrary(string current){
            Text="넣었던 사진";BackColor=Art.Night;ForeColor=Art.Ink;Font=Art.Font(15);Theme.Frame(this);
            AutoScaleMode=AutoScaleMode.None;FormBorderStyle=FormBorderStyle.FixedDialog;MaximizeBox=MinimizeBox=false;
            ShowInTaskbar=false;StartPosition=FormStartPosition.CenterParent;ClientSize=new(768,600);
            var photos=FrameArt.Library().Select(f=>new Photo(f.Name,$"{f.LastWriteTime:M월 d일}{(f.Extension==".gif"?"  ·  GIF":"")}")).ToList();
            status=Lab(this,photos.Count==0?"아직 넣은 사진이 없어요. 파일에서 고르면 여기에 모여요.":$"사진과 GIF {photos.Count}개. 최근에 넣은 것부터 보여요.",24,16,720,32,15,true);
            grid=Put(this,new Grid(photos),24,56,720,472);
            var cancel=Btn(this,"취소",540,544,96,()=>DialogResult=DialogResult.Cancel);
            apply=Btn(this,"적용",644,544,100,()=>{if(Picked!=null)DialogResult=DialogResult.OK;});apply.Accent=true;
            CancelButton=cancel;AcceptButton=apply;
            grid.Changed+=()=>apply.Enabled=Picked!=null;
            grid.Chosen+=()=>apply.PerformClick();
            grid.Selected=photos.FindIndex(p=>p.Name==current);apply.Enabled=Picked!=null;
            Shown+=(_,_)=>{grid.Focus();grid.Load();};
        }
        internal void Select(int n)=>grid.Selected=n;

        internal sealed class Photo(string name,string label){
            public readonly string Name=name,Label=label;
            public Bitmap? Image;
            public bool Broken;
        }
        internal sealed class Grid:Control {
            const int Columns=4,High=156;
            internal readonly List<Photo> Photos;
            readonly Scroller scroll=new();
            volatile bool closed;
            int selected=-1,hover=-1;
            public event Action? Changed,Chosen;
            [System.ComponentModel.DefaultValue(-1)]internal int Selected {
                get=>selected;
                set{
                    if(value==selected||value<-1||value>=Photos.Count)return;
                    selected=value;
                    if(value>=0){
                        var r=Cell(value);
                        if(r.Top<0)ScrollTo(scroll.Value+r.Top);else if(r.Bottom>Height)ScrollTo(scroll.Value+r.Bottom-Height);
                    }
                    Invalidate();Changed?.Invoke();
                }
            }
            public Grid(List<Photo> photos){
                Photos=photos;DoubleBuffered=true;TabStop=true;SetStyle(ControlStyles.Selectable,true);BackColor=Art.Panel;
                AccessibleName="넣었던 사진 목록 · 방향키로 이동, Enter로 적용";
                Controls.Add(scroll);scroll.ValueChanged+=(_,_)=>{hover=-1;Invalidate();};
            }
            int Wide=>(Width-16)/Columns;
            Rectangle Cell(int n)=>new(n%Columns*Wide,n/Columns*High-scroll.Value,Wide,High);
            protected override void OnSizeChanged(EventArgs e){
                base.OnSizeChanged(e);
                if(Photos==null)return;
                int total=(Photos.Count+Columns-1)/Columns*High;
                scroll.Bounds=new(Width-14,0,14,Height);
                scroll.Maximum=Math.Max(0,total-1);scroll.LargeChange=Math.Max(1,Height);scroll.Visible=total>Height;
            }
            void ScrollTo(int top)=>scroll.Value=Math.Clamp(top,0,Math.Max(0,scroll.Maximum-scroll.LargeChange+1));
            // Large photos take a moment to open, so the small pictures appear one by one.
            internal void Load()=>Task.Run(()=>{
                foreach(var photo in Photos){
                    if(closed)return;
                    Bitmap? small=null;
                    try{using var art=FrameArt.Open(photo.Name);small=FrameArt.Shrink(art.Picture!,320);}catch(Exception){}
                    try{
                        BeginInvoke(()=>{
                            if(closed){small?.Dispose();return;}
                            photo.Image=small;photo.Broken=small==null;Invalidate();Changed?.Invoke();
                        });
                    }catch(InvalidOperationException){small?.Dispose();return;}
                }
            });
            protected override void OnPaint(PaintEventArgs e){
                var g=e.Graphics;Art.Quality(g);
                for(int n=0;n<Photos.Count;n++){
                    var cell=Cell(n);
                    if(!cell.IntersectsWith(e.ClipRectangle))continue;
                    var photo=Photos[n];
                    if(n==selected||n==hover)Art.Box(g,Rectangle.Inflate(cell,-4,-4),10,Art.Control,n==selected?Art.Focus:null);
                    var box=new Rectangle(cell.X+12,cell.Y+12,cell.Width-24,104);
                    if(photo.Image is Bitmap image){
                        double k=Math.Min((double)box.Width/image.Width,(double)box.Height/image.Height);
                        int w=Math.Max(1,(int)(image.Width*k)),h=Math.Max(1,(int)(image.Height*k));
                        g.DrawImage(image,new Rectangle(box.X+(box.Width-w)/2,box.Y+(box.Height-h)/2,w,h));
                    }else Art.Text(g,photo.Broken?"\uE783":"\uE91B",box,26,Art.Soft,"Segoe MDL2 Assets");
                    Art.Text(g,photo.Broken?"열 수 없음":photo.Label,new(cell.X+4,cell.Bottom-36,cell.Width-8,24),13,Art.Soft);
                }
            }
            int At(Point p){for(int n=0;n<Photos.Count;n++)if(Cell(n).Contains(p))return n;return -1;}
            protected override void OnMouseDown(MouseEventArgs e){
                if(e.Button!=MouseButtons.Left)return;
                Focus();if(At(e.Location) is >=0 and var n)Selected=n;
            }
            protected override void OnMouseDoubleClick(MouseEventArgs e){if(e.Button==MouseButtons.Left&&At(e.Location)==selected&&selected>=0)Chosen?.Invoke();}
            protected override void OnMouseMove(MouseEventArgs e){int n=At(e.Location);if(n!=hover){hover=n;Cursor=n<0?Cursors.Default:Cursors.Hand;Invalidate();}}
            protected override void OnMouseLeave(EventArgs e){hover=-1;Invalidate();}
            protected override void OnMouseWheel(MouseEventArgs e){ScrollTo(scroll.Value-e.Delta*High/240);if(e is HandledMouseEventArgs wheel)wheel.Handled=true;}
            protected override bool IsInputKey(Keys k)=>k is Keys.Left or Keys.Right or Keys.Up or Keys.Down or Keys.Home or Keys.End||base.IsInputKey(k);
            protected override void OnKeyDown(KeyEventArgs e){
                int to=e.KeyCode switch{Keys.Left=>selected-1,Keys.Right=>selected+1,Keys.Up=>selected-Columns,Keys.Down=>selected+Columns,Keys.Home=>0,Keys.End=>Photos.Count-1,_=>selected};
                if(to!=selected&&Photos.Count>0){Selected=Math.Clamp(to,0,Photos.Count-1);e.SuppressKeyPress=true;}
                base.OnKeyDown(e);
            }
            protected override void Dispose(bool disposing){
                if(disposing&&!closed){closed=true;foreach(var p in Photos)p.Image?.Dispose();}
                base.Dispose(disposing);
            }
        }
    }
}
