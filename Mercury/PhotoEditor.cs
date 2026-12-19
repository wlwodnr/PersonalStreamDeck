using System.Drawing.Drawing2D;

// A themed slider. The left half and the right half can have different meanings, so the fill starts at Origin.
sealed class SlideBar:Control {
    int current;
    public int Low,High=100,Origin;
    public event Action? Changed;
    public SlideBar(){DoubleBuffered=true;TabStop=true;Cursor=Cursors.Hand;SetStyle(ControlStyles.Selectable,true);}
    [System.ComponentModel.DefaultValue(0)]public int Value {
        get=>current;
        set{value=Math.Clamp(value,Low,High);if(value==current)return;current=value;Invalidate();Changed?.Invoke();}
    }
    // Moves the knob without reporting a change.
    public void Sync(int value){current=Math.Clamp(value,Low,High);Invalidate();}
    int X(int value)=>12+(Width-24)*(value-Low)/(High-Low);
    protected override void OnPaint(PaintEventArgs e){
        var g=e.Graphics;Art.Quality(g);g.Clear(Parent!.BackColor);
        int y=Height/2,x=X(current),zero=X(Origin);
        Art.Box(g,new(12,y-3,Width-24,6),3,Art.Track);
        if(x!=zero)Art.Box(g,new(Math.Min(x,zero),y-3,Math.Abs(x-zero),6),3,Art.Focus);
        if(Focused)Art.Box(g,new(x-12,y-12,24,24),12,Art.Hover);
        Art.Box(g,new(x-9,y-9,18,18),9,Art.Ink);
    }
    void Set(int x)=>Value=Low+(int)Math.Round((x-12)*(double)(High-Low)/(Width-24));
    protected override void OnMouseDown(MouseEventArgs e){if(e.Button==MouseButtons.Left){Focus();Set(e.X);}}
    protected override void OnMouseMove(MouseEventArgs e){if(e.Button==MouseButtons.Left)Set(e.X);}
    protected override bool IsInputKey(Keys key)=>key is Keys.Left or Keys.Right or Keys.Up or Keys.Down||base.IsInputKey(key);
    protected override void OnKeyDown(KeyEventArgs e){
        int step=e.KeyCode is Keys.Right or Keys.Up?1:e.KeyCode is Keys.Left or Keys.Down?-1:0;
        if(step!=0){Value+=step;e.Handled=true;}
    }
    protected override void OnGotFocus(EventArgs e)=>Invalidate();
    protected override void OnLostFocus(EventArgs e)=>Invalidate();
}

partial class Editor {
    bool ClockPhoto=>id==PanelLayout.Clock&&item is {Plain:false,Design:0};
    void AdjustPhoto(){
        bool frame=PanelLayout.Repeatable(id);
        FrameArt? art=null;
        Image still=display.widgets.DefaultPhoto;
        try{
            if(frame&&item.Asset!="")art=FrameArt.Open(item.Asset);
            else if(!frame&&item.Picture!="")still=Art.DecodeImage(item.Picture);
        }catch(Exception ex) when(ex is IOException or InvalidDataException or ArgumentException or FormatException or UnauthorizedAccessException){
            Note("사진 파일을 열 수 없어요. 파일을 다시 선택해 주세요.",true);return;
        }
        using(art)using(var dialog=new PhotoEditor(frame?item:item with{Design=0},art,still))
            Pick(()=>dialog.ShowDialog(this)==DialogResult.OK,()=>{
                var r=dialog.Result;UpdatePart(item with{Zoom=r.Zoom,PanX=r.PanX,PanY=r.PanY,Angle=r.Angle});
            });
    }

    // Shows the whole picture with the part outside the frame dimmed.
    internal sealed class PhotoEditor:Form {
        readonly FrameArt? art;
        readonly Image still;
        readonly Bitmap? small;
        readonly Canvas view;
        readonly SlideBar zoom,tilt;
        readonly Label zoomText,tiltText;
        readonly System.Windows.Forms.Timer tick=new(){Interval=32};
        internal Part Result {get;private set;}
        public PhotoEditor(Part part,FrameArt? picture,Image fallback){
            Result=part;art=picture;still=fallback;
            // Dragging redraws often, so large photos are shown from a smaller copy.
            if(art is not {Animated:true})small=FrameArt.Shrink(art?.Picture??still,1400);
            Text="사진 위치와 회전";BackColor=Art.Night;ForeColor=Art.Ink;Font=Art.Font(15);Theme.Frame(this);
            AutoScaleMode=AutoScaleMode.None;FormBorderStyle=FormBorderStyle.FixedDialog;MaximizeBox=MinimizeBox=false;
            ShowInTaskbar=false;StartPosition=FormStartPosition.CenterParent;ClientSize=new(768,648);
            view=Put(this,new Canvas(this),24,20,720,430);
            Lab(this,"사진을 끌어 보일 부분을 맞추고, 마우스 휠로 확대하세요. 어두운 부분은 칸에서만 잘리고 크게 보면 다 보여요.",24,456,720,28,15,true);
            Lab(this,"확대",24,492,60,36,15);
            zoom=Put(this,new SlideBar{Low=100,High=400,Origin=100,AccessibleName="확대"},84,492,580,36);
            zoomText=Lab(this,"",676,492,68,36,15,true);
            Lab(this,"기울기",24,532,60,36,15);
            tilt=Put(this,new SlideBar{Low=-45,High=45,AccessibleName="기울기"},84,532,580,36);
            tiltText=Lab(this,"",676,532,68,36,15,true);
            Btn(this,"왼쪽으로 90°",24,588,124,()=>Rotate(-90));
            Btn(this,"오른쪽으로 90°",156,588,132,()=>Rotate(90));
            Btn(this,"처음으로",296,588,100,()=>Change(Result with{Zoom=100,PanX=0,PanY=0,Angle=0}));
            var cancel=Btn(this,"취소",540,588,96,()=>DialogResult=DialogResult.Cancel);
            var ok=Btn(this,"적용",644,588,100,()=>DialogResult=DialogResult.OK);ok.Accent=true;
            CancelButton=cancel;
            zoom.Changed+=()=>Change(Result with{Zoom=zoom.Value});
            tilt.Changed+=()=>Change(Result with{Angle=Wrap(Turn(Result.Angle)+tilt.Value)});
            tick.Tick+=(_,_)=>{if(art?.Tick()==true)view.Invalidate();};
            if(art?.Animated==true){art.Play(true);tick.Start();}
            Change(Result);
        }
        static int Wrap(int angle)=>(angle%360+360)%360;
        // The nearest quarter turn. The rest, up to 45 degrees either way, is the tilt.
        static int Turn(int angle)=>(angle+44)/90*90;
        internal void Rotate(int by)=>Change(Result with{Angle=Wrap(Result.Angle+by)});
        internal void Change(Part part){
            Result=part;
            zoom.Sync(part.Zoom);tilt.Sync(part.Angle-Turn(part.Angle));
            zoomText.Text=$"{part.Zoom}%";tiltText.Text=$"{part.Angle-Turn(part.Angle)}°";
            view.Invalidate();
        }
        protected override void Dispose(bool disposing){if(disposing){tick.Dispose();small?.Dispose();}base.Dispose(disposing);}

        sealed class Canvas:Control {
            readonly PhotoEditor host;
            Point last;
            double x,y;
            public Canvas(PhotoEditor editor){host=editor;DoubleBuffered=true;Cursor=Cursors.SizeAll;AccessibleName="사진 위치";}
            Image? Source=>host.small??host.art?.Picture;
            Rectangle Window {
                get{
                    var area=host.Result.Area;
                    float w=Math.Max(1,area.Width-10),h=Math.Max(1,area.Height-10),k=Math.Min(500/w,310/h);
                    return new((int)(Width-w*k)/2,(int)(Height-h*k)/2,(int)(w*k),(int)(h*k));
                }
            }
            FrameArt.Placement Place(Image image)=>FrameArt.Place(image.Size,Window.Size,host.Result,host.Result.Design!=1);
            protected override void OnPaint(PaintEventArgs e){
                var g=e.Graphics;g.Clear(Art.Panel);Art.Quality(g);g.InterpolationMode=InterpolationMode.Bilinear;
                var window=Window;
                if(Source is not Image image){Art.Text(g,"영상을 여는 중이에요",ClientRectangle,16,Art.Soft);return;}
                g.FillRectangle(Art.Brush(host.Result.Background),window);
                FrameArt.DrawPlaced(g,window,Place(image),image);
                int radius=host.Result.Radius*window.Width/Math.Max(1,host.Result.Area.Width-10);
                using var hole=Art.Shape(window,radius);
                using var shade=new GraphicsPath(FillMode.Alternate);
                shade.AddRectangle(ClientRectangle);shade.AddPath(hole,false);
                g.FillPath(Art.Brush(Color.FromArgb(185,Art.Night)),shade);
                using var pen=new Pen(Art.Focus,2);g.DrawPath(pen,hole);
            }
            protected override void OnMouseDown(MouseEventArgs e){
                if(e.Button!=MouseButtons.Left)return;
                Focus();last=e.Location;x=host.Result.PanX;y=host.Result.PanY;
            }
            protected override void OnMouseMove(MouseEventArgs e){
                if(e.Button!=MouseButtons.Left||Source is not Image image)return;
                Drag(image,e.X-last.X,e.Y-last.Y);last=e.Location;
            }
            void Drag(Image image,int dx,int dy){
                // Turn the movement on screen into movement along the sides of the rotated picture.
                var place=Place(image);
                double a=host.Result.Angle*Math.PI/180;
                double along=dx*Math.Cos(a)+dy*Math.Sin(a),across=-dx*Math.Sin(a)+dy*Math.Cos(a);
                if(place.RoomX>.5)x=Math.Clamp(x+along*1000/place.RoomX,-1000,1000);
                if(place.RoomY>.5)y=Math.Clamp(y+across*1000/place.RoomY,-1000,1000);
                host.Change(host.Result with{PanX=(int)Math.Round(x),PanY=(int)Math.Round(y)});
            }
            protected override void OnMouseWheel(MouseEventArgs e){
                host.Change(host.Result with{Zoom=Math.Clamp(host.Result.Zoom+Math.Sign(e.Delta)*10,100,400)});
                if(e is HandledMouseEventArgs wheel)wheel.Handled=true;
            }
            protected override void OnMouseEnter(EventArgs e){if(host.ContainsFocus)Focus();}
        }
    }
}
