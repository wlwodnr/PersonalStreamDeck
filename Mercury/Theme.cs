using System.ComponentModel;
using System.Drawing.Text;
using System.Runtime.InteropServices;

// Bundled typefaces. Hanken Grotesk draws Latin letters and digits, Pretendard draws Korean.
static class Fonts {
    [DllImport("gdi32.dll",CharSet=CharSet.Unicode)]static extern uint GetGlyphIndicesW(IntPtr dc,string text,int count,[Out] ushort[] glyphs,uint flags);
    [DllImport("gdi32.dll")]static extern IntPtr SelectObject(IntPtr dc,IntPtr item);
    [DllImport("gdi32.dll")]static extern bool DeleteObject(IntPtr item);
    static readonly PrivateFontCollection files=new();
    static readonly FontFamily? latin=Load("HankenGrotesk-Regular.ttf","Hanken Grotesk"),korean=Load("Pretendard-Regular.ttf","Pretendard");
    static readonly bool[]? latinGlyphs=Coverage(latin),koreanGlyphs=Coverage(korean);
    static FontFamily? Load(string file,string name){
        string path=Path.Combine(Path.GetDirectoryName(typeof(Fonts).Assembly.Location)!,"Fonts",file);
        try{
            files.AddFontFile(path);
            return files.Families.FirstOrDefault(f=>f.GetName(0)==name||f.Name==name);
        }catch(Exception ex) when(ex is IOException or ArgumentException or ExternalException){return null;}
    }
    static bool[]? Coverage(FontFamily? family){
        if(family==null)return null;
        var has=new bool[0x10000];
        using var bmp=new Bitmap(1,1);using var g=Graphics.FromImage(bmp);using var font=new Font(family,16,GraphicsUnit.Pixel);
        IntPtr dc=g.GetHdc(),handle=font.ToHfont(),old=SelectObject(dc,handle);
        try{
            string all=new(Enumerable.Range(0,0xD800).Select(n=>(char)n).Concat(Enumerable.Range(0xE000,0x2000).Select(n=>(char)n)).ToArray());
            var glyphs=new ushort[all.Length];
            GetGlyphIndicesW(dc,all,all.Length,glyphs,1);
            for(int i=0;i<all.Length;i++)has[all[i]]=glyphs[i]!=0xFFFF;
        }finally{SelectObject(dc,old);DeleteObject(handle);g.ReleaseHdc(dc);}
        return has;
    }
    static bool Covers(bool[]? glyphs,string text){
        if(glyphs==null)return false;
        foreach(char c in text)if(!glyphs[c])return false;
        return true;
    }
    internal static bool Ready=>latin!=null&&korean!=null;
    // Text that neither typeface can draw, such as Chinese song titles, falls back to a Windows font.
    internal static string For(string text)=>Covers(latinGlyphs,text)?"latin":Covers(koreanGlyphs,text)?"korean":"Malgun Gothic";
    internal static Font Create(string family,int pixels)=>
        (family=="latin"?latin:family=="korean"?korean:null) is FontFamily own?new(own,pixels,FontStyle.Regular,GraphicsUnit.Pixel):
        new(family is "latin" or "korean"?"Malgun Gothic":family,pixels,FontStyle.Regular,GraphicsUnit.Pixel);
}

static class Theme {
    [DllImport("dwmapi.dll")]static extern int DwmSetWindowAttribute(IntPtr window,int attribute,ref int value,int size);
    [DllImport("uxtheme.dll",CharSet=CharSet.Unicode)]static extern int SetWindowTheme(IntPtr window,string app,string? ids);
    // The title bar takes the window color. Older Windows versions ignore the request.
    public static void Frame(Form form)=>form.HandleCreated+=(_,_)=>{
        int dark=1,caption=ColorTranslator.ToWin32(Art.Night),text=ColorTranslator.ToWin32(Art.Ink);
        DwmSetWindowAttribute(form.Handle,20,ref dark,4);
        DwmSetWindowAttribute(form.Handle,35,ref caption,4);
        DwmSetWindowAttribute(form.Handle,36,ref text,4);
    };
    public static void DarkScroll(Control c)=>c.HandleCreated+=(_,_)=>SetWindowTheme(c.Handle,"DarkMode_Explorer",null);
    public static ContextMenuStrip Menu()=>new(){Renderer=new MenuLook(),BackColor=Art.Control,ForeColor=Art.Ink,Font=Art.Font(15),ShowImageMargin=false};
    // Opens a menu below the control.
    public static void Choose(Control at,IEnumerable<(string Text,Action Run)> items){
        var menu=Menu();
        foreach(var (text,run) in items)menu.Items.Add(text.Replace("&","&&"),null,(_,_)=>run());
        menu.Closed+=(_,_)=>at.BeginInvoke(menu.Dispose);
        menu.Show(at,0,at.Height);
    }
    sealed class MenuLook:ToolStripRenderer {
        protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e)=>e.Graphics.Clear(Art.Control);
        protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e){
            using var pen=new Pen(Art.Track);e.Graphics.DrawRectangle(pen,0,0,e.ToolStrip.Width-1,e.ToolStrip.Height-1);
        }
        protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e){
            if(!e.Item.Selected)return;
            Art.Quality(e.Graphics);Art.Box(e.Graphics,new(4,1,e.Item.Width-8,e.Item.Height-2),8,Art.Hover);
        }
        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e){e.TextColor=Art.Ink;base.OnRenderItemText(e);}
    }
}

sealed class Toggle:CheckBox {
    public Toggle(){DoubleBuffered=true;Cursor=Cursors.Hand;}
    protected override void OnPaint(PaintEventArgs e){
        var g=e.Graphics;Art.Quality(g);g.Clear(Parent!.BackColor);
        var r=new Rectangle(1,(Height-20)/2,36,20);
        Art.Box(g,r,10,!Enabled?Art.Control:Checked?Art.Focus:Art.Track,Focused&&ShowFocusCues?Art.Soft:null);
        Art.Box(g,new(Checked?r.Right-18:r.X+2,r.Y+2,16,16),8,!Enabled?Art.Slate:Checked?Art.Night:Art.Soft);
        Art.Label(g,Text,new(45,0,Width-45,Height),15,Enabled?Art.Ink:Art.Slate);
    }
}

// A rounded text field around a borderless text box.
sealed class TextField:Panel {
    public readonly TextBox Box=new(){BorderStyle=BorderStyle.None,BackColor=Art.Control,ForeColor=Art.Ink};
    public TextField(bool lines=false){
        if(lines)Box.Multiline=Box.AcceptsReturn=true;
        DoubleBuffered=true;ResizeRedraw=true;Cursor=Cursors.IBeam;Controls.Add(Box);
        Box.GotFocus+=(_,_)=>Invalidate();Box.LostFocus+=(_,_)=>Invalidate();
        Click+=(_,_)=>Box.Focus();
    }
    protected override void OnLayout(LayoutEventArgs e){
        base.OnLayout(e);
        if(Box.Multiline)Box.SetBounds(12,9,Math.Max(1,Width-20),Math.Max(1,Height-18));
        else Box.SetBounds(12,(Height-Box.Height)/2,Math.Max(1,Width-24),Box.Height);
    }
    protected override void OnPaint(PaintEventArgs e){
        Art.Quality(e.Graphics);e.Graphics.Clear(Parent!.BackColor);
        Art.Box(e.Graphics,Rectangle.Inflate(ClientRectangle,-1,-1),8,Art.Control,Box.Focused?Art.Focus:null);
    }
}

sealed class Stepper:Control {
    const int Side=32;
    readonly TextBox box=new(){BorderStyle=BorderStyle.None,TextAlign=HorizontalAlignment.Center,BackColor=Art.Control,ForeColor=Art.Ink,MaxLength=3,Text="0"};
    readonly System.Windows.Forms.Timer repeat=new();
    int low,high=100,current,held;
    public event EventHandler? ValueChanged;
    // Values count tenths: 15 is shown as 1.5 and the buttons move by 0.5.
    bool tenths;
    [DefaultValue(false)]public bool Tenths {get=>tenths;set{tenths=value;box.MaxLength=value?4:3;box.Text=Shown;}}
    string Shown=>tenths?(current/10m).ToString("0.0",System.Globalization.CultureInfo.InvariantCulture):current.ToString();
    int Jump=>tenths?5:1;
    [DefaultValue(0)]public int Minimum {get=>low;set{low=value;Value=current;}}
    [DefaultValue(100)]public int Maximum {get=>high;set{high=value;Value=current;}}
    [DefaultValue(0)]public int Value {
        get=>current;
        set{
            value=Math.Clamp(value,low,Math.Max(low,high));
            bool changed=value!=current;current=value;
            if(box.Text!=Shown)box.Text=Shown;
            Invalidate();
            if(changed)ValueChanged?.Invoke(this,EventArgs.Empty);
        }
    }
    public Stepper(){
        DoubleBuffered=true;ResizeRedraw=true;Controls.Add(box);
        box.GotFocus+=(_,_)=>Invalidate();
        box.LostFocus+=(_,_)=>{Commit();Invalidate();};
        box.KeyPress+=(_,e)=>e.Handled=!char.IsDigit(e.KeyChar)&&!(tenths&&e.KeyChar=='.')&&!char.IsControl(e.KeyChar);
        box.KeyDown+=(_,e)=>{
            if(e.KeyCode==Keys.Enter)Commit();
            else if(e.KeyCode is Keys.Up or Keys.Down){Commit();Value+=e.KeyCode==Keys.Up?Jump:-Jump;}
            else return;
            e.SuppressKeyPress=true;
        };
        repeat.Tick+=(_,_)=>{repeat.Interval=90;Value+=held*Jump;};
    }
    void Commit()=>Value=decimal.TryParse(box.Text,System.Globalization.NumberStyles.Number,System.Globalization.CultureInfo.InvariantCulture,out var typed)?(int)Math.Round(typed*(tenths?10:1)):current;
    int Part(Point p)=>!ClientRectangle.Contains(p)?0:p.X<Side?-1:p.X>=Width-Side?1:0;
    protected override void OnLayout(LayoutEventArgs e){
        base.OnLayout(e);
        box.SetBounds(Side,(Height-box.Height)/2,Math.Max(1,Width-2*Side),box.Height);
    }
    protected override void OnMouseDown(MouseEventArgs e){
        box.Focus();held=e.Button==MouseButtons.Left?Part(e.Location):0;
        if(held==0)return;
        Commit();Value+=held*Jump;repeat.Interval=450;repeat.Start();
    }
    protected override void OnMouseUp(MouseEventArgs e)=>repeat.Stop();
    protected override void OnMouseCaptureChanged(EventArgs e){if(!Capture)repeat.Stop();}
    protected override void OnMouseMove(MouseEventArgs e)=>Cursor=Part(e.Location)==0?Cursors.Default:Cursors.Hand;
    protected override void OnMouseWheel(MouseEventArgs e){
        Value+=Math.Sign(e.Delta)*Jump;
        if(e is HandledMouseEventArgs wheel)wheel.Handled=true;
    }
    protected override void OnPaint(PaintEventArgs e){
        var g=e.Graphics;Art.Quality(g);g.Clear(Parent!.BackColor);
        Art.Box(g,Rectangle.Inflate(ClientRectangle,-1,-1),8,Art.Control,box.Focused?Art.Focus:null);
        Art.Text(g,"\uE738",new(2,0,Side-2,Height),11,current>low?Art.Ink:Art.Slate,"Segoe MDL2 Assets");
        Art.Text(g,"\uE710",new(Width-Side,0,Side-2,Height),11,current<high?Art.Ink:Art.Slate,"Segoe MDL2 Assets");
    }
    protected override void Dispose(bool disposing){if(disposing)repeat.Dispose();base.Dispose(disposing);}
}

// A drop-down list. Glyphs turn the opened list into an icon grid.
sealed class Dropdown:Button {
    readonly string[] items;
    readonly int[]? glyphs;
    int selected;
    internal Func<string?> Override=()=>null;
    public event Action<int>? Picked;
    [DefaultValue(0)]public int SelectedIndex {get=>selected;set{if(selected!=value){selected=value;Invalidate();}}}
    public Dropdown(string[] labels,int[]? icons=null){
        items=labels;glyphs=icons;DoubleBuffered=true;Cursor=Cursors.Hand;
        FlatStyle=FlatStyle.Flat;FlatAppearance.BorderSize=0;
    }
    protected override void OnPaint(PaintEventArgs e){
        var g=e.Graphics;Art.Quality(g);g.Clear(Parent!.BackColor);
        Art.Box(g,Rectangle.Inflate(ClientRectangle,-1,-1),8,ClientRectangle.Contains(PointToClient(Cursor.Position))?Art.Hover:Art.Control,Focused?Art.Focus:null);
        int x=12;
        if(glyphs!=null&&selected>0){
            Art.Text(g,((char)glyphs[selected]).ToString(),new(6,0,28,Height),15,Art.Ink,"Segoe MDL2 Assets");x=36;
        }
        Art.Label(g,Override()??items[selected],new(x,0,Width-x-24,Height),15,Art.Ink);
        Art.Text(g,"\uE70D",new(Width-28,0,22,Height),10,Art.Soft,"Segoe MDL2 Assets");
    }
    internal Control Choices(Action close)=>new Grid(this,close);
    protected override void OnClick(EventArgs e){
        base.OnClick(e);
        var popup=new ToolStripDropDown{Padding=Padding.Empty,BackColor=Art.Control,DropShadowEnabled=false};
        var list=Choices(popup.Close);
        popup.Items.Add(new ToolStripControlHost(list){Margin=Padding.Empty,Padding=Padding.Empty,AutoSize=false,Size=list.Size});
        popup.Closed+=(_,_)=>BeginInvoke(popup.Dispose);
        popup.Show(this,new Point(0,Height+2));list.Focus();
    }
    sealed class Grid:Control {
        readonly Dropdown owner;
        readonly Action close;
        readonly int columns,w,h;
        int hover;
        public Grid(Dropdown dropdown,Action done){
            owner=dropdown;close=done;hover=owner.selected;
            columns=owner.glyphs==null?1:7;w=owner.glyphs==null?Math.Max(100,owner.Width-8):78;h=owner.glyphs==null?34:58;
            Size=new(columns*w+8,(owner.items.Length+columns-1)/columns*h+8);
            DoubleBuffered=true;BackColor=Art.Control;Font=owner.Font;Cursor=Cursors.Hand;
            SetStyle(ControlStyles.Selectable,true);
        }
        Rectangle Cell(int i)=>new(4+i%columns*w,4+i/columns*h,w,h);
        protected override void OnPaint(PaintEventArgs e){
            var g=e.Graphics;Art.Quality(g);
            for(int i=0;i<owner.items.Length;i++){
                var r=Cell(i);bool active=i==owner.selected;
                if(i==hover||active)Art.Box(g,Rectangle.Inflate(r,-1,-1),8,i==hover?Art.Hover:Art.Control,active?Art.Focus:null);
                if(owner.glyphs==null){
                    Art.Label(g,owner.items[i],new(r.X+10,r.Y,r.Width-14,r.Height),15,Art.Ink);
                    continue;
                }
                if(i>0)Art.Text(g,((char)owner.glyphs[i]).ToString(),new(r.X,r.Y+6,r.Width,26),20,Art.Ink,"Segoe MDL2 Assets");
                Art.Text(g,owner.items[i],i>0?new(r.X,r.Y+33,r.Width,20):r,13,Art.Soft);
            }
        }
        void Choose(){
            if(hover<0)return;
            owner.SelectedIndex=hover;close();owner.Picked?.Invoke(hover);
        }
        protected override void OnMouseMove(MouseEventArgs e){
            int i=Enumerable.Range(0,owner.items.Length).Where(n=>Cell(n).Contains(e.Location)).DefaultIfEmpty(-1).First();
            if(i!=hover){hover=i;Invalidate();}
        }
        protected override void OnMouseUp(MouseEventArgs e){if(e.Button==MouseButtons.Left)Choose();}
        protected override bool IsInputKey(Keys k)=>k is Keys.Up or Keys.Down or Keys.Left or Keys.Right or Keys.Enter||base.IsInputKey(k);
        protected override void OnKeyDown(KeyEventArgs e){
            if(e.KeyCode is Keys.Enter or Keys.Space){Choose();return;}
            int step=e.KeyCode switch{Keys.Up=>-columns,Keys.Down=>columns,Keys.Left=>-1,Keys.Right=>1,_=>0};
            if(step!=0&&hover+step>=0&&hover+step<owner.items.Length){hover+=step;Invalidate();}
        }
    }
}

sealed class Scroller:Control {
    int value,maximum,page=1;
    int? grab;
    public event EventHandler? ValueChanged;
    [DefaultValue(0)]public int Value {get=>value;set{if(value==this.value)return;this.value=value;Invalidate();ValueChanged?.Invoke(this,EventArgs.Empty);}}
    [DefaultValue(0)]public int Maximum {get=>maximum;set{maximum=value;Invalidate();}}
    [DefaultValue(1)]public int LargeChange {get=>page;set{page=value;Invalidate();}}
    public Scroller(){DoubleBuffered=true;SetStyle(ControlStyles.Selectable,false);}
    int Range=>Math.Max(0,maximum-page+1);
    Rectangle Thumb(){
        int size=Math.Clamp((int)((long)Height*page/Math.Max(1,maximum+1)),36,Math.Max(36,Height));
        return new(3,(int)((long)(Height-size)*value/Math.Max(1,Range)),Width-6,size);
    }
    protected override void OnPaint(PaintEventArgs e){
        Art.Quality(e.Graphics);e.Graphics.Clear(Parent!.BackColor);
        Art.Box(e.Graphics,Thumb(),4,grab==null?Art.Track:Art.Focus);
    }
    void MoveTo(int top)=>Value=Math.Clamp((int)((long)top*Range/Math.Max(1,Height-Thumb().Height)),0,Range);
    protected override void OnMouseDown(MouseEventArgs e){
        if(e.Button!=MouseButtons.Left)return;
        var thumb=Thumb();
        grab=thumb.Contains(thumb.X,e.Y)?e.Y-thumb.Y:thumb.Height/2;MoveTo(e.Y-grab.Value);Invalidate();
    }
    protected override void OnMouseMove(MouseEventArgs e){if(grab is int from)MoveTo(e.Y-from);}
    protected override void OnMouseUp(MouseEventArgs e){grab=null;Invalidate();}
}
