using System.Collections.Concurrent;
using System.Runtime.InteropServices;

static class ShellIcons {
    static Bitmap? PackageIcon(InstalledApp app){
        if(app.Package=="" || !Path.IsPathFullyQualified(app.Package))return null;
        try{
            var manifest=System.Xml.Linq.XDocument.Load(Path.Combine(app.Package,"AppxManifest.xml"));
            var node=manifest.Descendants().FirstOrDefault(x=>x.Name.LocalName=="Application"&&
                (string?)x.Attribute("Id")==app.Id.Split('!').Last());
            var relative=(string?)node?.Elements().FirstOrDefault(x=>x.Name.LocalName=="VisualElements")?.Attribute("Square44x44Logo");
            if(relative==null || Path.IsPathRooted(relative))return null;
            var logo=Path.GetFullPath(relative,app.Package);
            if(!logo.StartsWith(Path.TrimEndingDirectorySeparator(app.Package)+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))return null;
            foreach(string file in new[]{Path.ChangeExtension(logo,"targetsize-64_altform-unplated.png"),Path.ChangeExtension(logo,"targetsize-256_altform-unplated.png"),Path.ChangeExtension(logo,"targetsize-48_altform-unplated.png"),logo,Path.ChangeExtension(logo,"scale-100.png")}){
                if(!File.Exists(file))continue;
                using var image=Image.FromFile(file);
                return new Bitmap(image,64,64);
            }
        }catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or System.Xml.XmlException or ArgumentException or OutOfMemoryException){}
        return null;
    }
    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
    struct Info {
        public IntPtr Icon;
        public int Index;
        public uint Attributes;
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=260)] public string Name;
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=80)] public string Type;
    }
    [DllImport("shell32.dll",CharSet=CharSet.Unicode)]
    static extern int SHParseDisplayName(string name,IntPtr context,out IntPtr pidl,uint attr,IntPtr unused);
    [DllImport("shell32.dll",CharSet=CharSet.Unicode)]
    static extern IntPtr SHGetFileInfoW(IntPtr path,uint attributes,out Info info,uint size,uint flags);
    [DllImport("user32.dll")]static extern bool DestroyIcon(IntPtr icon);
    [DllImport("shell32.dll",CharSet=CharSet.Unicode)]
    static extern int SHDefExtractIconW(string file,int index,uint flags,out IntPtr large,IntPtr small,uint size);
    static Bitmap? LargeIcon(InstalledApp app){
        if(!app.Path.EndsWith(".exe",StringComparison.OrdinalIgnoreCase)||!Path.IsPathFullyQualified(app.Path)
            ||app.Path.StartsWith(@"\\")||app.Arguments.Length!=0)return null;
        IntPtr handle=IntPtr.Zero;
        try{
            if(SHDefExtractIconW(app.Path,0,0,out handle,IntPtr.Zero,64)!=0||handle==IntPtr.Zero)return null;
            using var icon=Icon.FromHandle(handle);
            return icon.ToBitmap();
        }finally{if(handle!=IntPtr.Zero)DestroyIcon(handle);}
    }
    public static Bitmap? Load(InstalledApp app){
        foreach(var name in new[]{app.Id.Length>0?AppCatalog.Prefix+app.Id:"",app.Path}){
            if(string.IsNullOrEmpty(name)||name.StartsWith(@"\\")||name.Contains("://"))continue;
            IntPtr pidl=IntPtr.Zero;
            Info info=default;
            try{
                if(app.Id.Contains('!') && name.StartsWith(AppCatalog.Prefix) && PackageIcon(app) is Bitmap iconImage)return iconImage;
                if((app.Id.Length==0||name.StartsWith(AppCatalog.Prefix))&&LargeIcon(app) is Bitmap large)return large;
                if(SHParseDisplayName(name,IntPtr.Zero,out pidl,0,IntPtr.Zero)!=0 || pidl==IntPtr.Zero)continue;
                const uint IconAndPidl=0x100|0x8;
                if(SHGetFileInfoW(pidl,0,out info,(uint)Marshal.SizeOf<Info>(),IconAndPidl)==IntPtr.Zero||info.Icon==IntPtr.Zero)continue;
                using var icon=Icon.FromHandle(info.Icon);
                return icon.ToBitmap();
            }catch(Exception ex) when(ex is ArgumentException or ExternalException){}
            finally{
                if(info.Icon!=IntPtr.Zero)DestroyIcon(info.Icon);
                if(pidl!=IntPtr.Zero)Marshal.FreeCoTaskMem(pidl);
            }
        }
        return null;
    }
}

sealed class AppList:Control {
    const int RowHeight=118;
    readonly VScrollBar scroll=new(){Dock=DockStyle.Right,SmallChange=RowHeight,TabStop=false};
    readonly BlockingCollection<InstalledApp> queue=new();
    readonly Dictionary<string,Bitmap?> icons=new();
    readonly Font caption=new("Malgun Gothic",14,GraphicsUnit.Pixel);
    System.Threading.Thread? worker;
    public event Action? IconReady;
    public event Action<object?,EventArgs>? SelectedIndexChanged;
    public Image? CurrentIcon=>SelectedItem is InstalledApp a?icons.GetValueOrDefault(a.Id):null;
    public List<InstalledApp> Items {get;}=[];
    public InstalledApp? SelectedItem=>selected>=0 && selected<Items.Count?Items[selected]:null;
    int selected=-1,hover=-1;
    int GridWidth=>Math.Max(1,ClientSize.Width-SystemInformation.VerticalScrollBarWidth);
    int Columns=>Math.Max(1,GridWidth/112);
    [System.ComponentModel.DefaultValue(-1)]
    internal int SelectedIndex {
        get=>selected;
        set{
            if(value==selected || value< -1 || value>=Items.Count)return;
            selected=value;
            Reveal();
            Invalidate();
            SelectedIndexChanged?.Invoke(this,EventArgs.Empty);
        }
    }
    public AppList(){
        DoubleBuffered=true;ResizeRedraw=true;TabStop=true;
        Controls.Add(scroll);
        scroll.ValueChanged+=(_,_)=>{hover=-1;Invalidate();};
        SetStyle(ControlStyles.Selectable,true);
        BackColor=Art.Panel;ForeColor=Art.Ink;
        AccessibleName="설치 앱 목록 · 방향키로 이동, Enter로 적용";
    }
    public void ReplaceItems(List<InstalledApp> entries,InstalledApp? preferred){
        Items.Clear();Items.AddRange(entries);
        hover=-1;selected=preferred==null?-1:Items.IndexOf(preferred);
        if(selected<0&&Items.Count>0)selected=0;
        scroll.Value=0;
        Reflow();
        SelectedIndexChanged?.Invoke(this,EventArgs.Empty);
    }
    void Reflow(){
        int height=((Items.Count+Columns-1)/Columns)*RowHeight;
        scroll.Maximum=Math.Max(0,height-1);
        scroll.LargeChange=Math.Max(1,ClientSize.Height);
        scroll.Visible=height>ClientSize.Height;
        ScrollTo(scroll.Value);
        Reveal();Invalidate();
    }
    protected override void OnSizeChanged(EventArgs e){
        base.OnSizeChanged(e);
        if(Items!=null)Reflow();
    }
    void Reveal(){
        if(selected<0)return;
        var r=GetItemRectangle(selected);
        if(r.Top<0)ScrollTo(scroll.Value+r.Top);
        else if(r.Bottom>ClientSize.Height)ScrollTo(scroll.Value+r.Bottom-ClientSize.Height);
    }
    internal Rectangle GetItemRectangle(int index){
        int col=index%Columns,w=GridWidth;
        return new Rectangle(col*w/Columns,index/Columns*RowHeight-scroll.Value,
            (col+1)*w/Columns-col*w/Columns,RowHeight);
    }
    internal int IndexFromPoint(Point p){
        if(!ClientRectangle.Contains(p)||p.X>=GridWidth)return -1;
        int index=(p.Y+scroll.Value)/RowHeight*Columns+((p.X+1)*Columns-1)/GridWidth;
        return index<Items.Count?index:-1;
    }
    protected override void OnMouseDown(MouseEventArgs e){
        base.OnMouseDown(e);
        if(e.Button!=MouseButtons.Left)return;
        Focus();
        int index=IndexFromPoint(e.Location);
        if(index>=0)SelectedIndex=index;
    }
    protected override void OnMouseMove(MouseEventArgs e){
        base.OnMouseMove(e);
        int index=IndexFromPoint(e.Location);
        if(hover!=index){hover=index;Invalidate();}
    }
    protected override void OnMouseLeave(EventArgs e){base.OnMouseLeave(e);hover=-1;Invalidate();}
    void ScrollTo(int top)=>scroll.Value=Math.Clamp(top,0,scroll.Maximum-scroll.LargeChange+1);
    protected override void OnMouseWheel(MouseEventArgs e){
        ScrollTo(scroll.Value-e.Delta*RowHeight/120);
        if(e is HandledMouseEventArgs wheel)wheel.Handled=true;
    }
    protected override bool IsInputKey(Keys k)=>k is Keys.Left or Keys.Right or Keys.Up or Keys.Down or Keys.Home or Keys.End or Keys.PageUp or Keys.PageDown ||base.IsInputKey(k);
    protected override void OnKeyDown(KeyEventArgs e){
        int jump=Columns*Math.Max(1,ClientSize.Height/RowHeight);
        int dest=e.KeyCode switch{
            Keys.Left=>selected-1,Keys.Right=>selected+1,Keys.Up=>selected-Columns,Keys.Down=>selected+Columns,
            Keys.Home=>0,Keys.End=>Items.Count-1,Keys.PageUp=>selected-jump,Keys.PageDown=>selected+jump,_=>selected};
        if(dest!=selected&&Items.Count>0){SelectedIndex=Math.Clamp(dest,0,Items.Count-1);e.SuppressKeyPress=true;}
        base.OnKeyDown(e);
    }
    // Fetch only visible rows. Shell extensions can block, so keep them off the UI thread.
    Bitmap? GetIcon(InstalledApp app){
        if(icons.TryGetValue(app.Id,out var value))return value;
        icons[app.Id]=null;
        if(worker==null){
            worker=new System.Threading.Thread(()=>{
                try{
                    foreach(var item in queue.GetConsumingEnumerable()){
                        if(queue.IsAddingCompleted)break;
                        var bitmap=ShellIcons.Load(item);
                        if(bitmap==null)continue;
                        try{
                            Invoke((Action)(()=>{
                                if(IsDisposed||Disposing){bitmap.Dispose();return;}
                                icons[item.Id]=bitmap;
                                if(ReferenceEquals(SelectedItem,item))IconReady?.Invoke();
                                int i=Items.IndexOf(item);
                                if(i>=0)Invalidate(GetItemRectangle(i));
                            }));
                        }catch(InvalidOperationException){bitmap.Dispose();break;}
                    }
                }finally{queue.Dispose();}
            }){IsBackground=true};
            worker.SetApartmentState(System.Threading.ApartmentState.STA);
            worker.Start();
        }
        queue.Add(app);
        return null;
    }
    protected override void OnPaint(PaintEventArgs e){
        base.OnPaint(e);
        var g=e.Graphics;Art.Quality(g);
        int first=scroll.Value/RowHeight*Columns;
        for(int i=first;i<Items.Count;i++){
            var r=GetItemRectangle(i);
            if(r.Top>=ClientSize.Height)break;
            if(!e.ClipRectangle.IntersectsWith(r))continue;
            var a=Items[i];
            bool active=i==selected;
            if(active||hover==i)Art.Box(g,Rectangle.Inflate(r,-4,-3),10,
                active?Art.C("#393956"):Art.C("#2b2b40"),active?Art.C("#95a2ff"):null);
            var rect=new Rectangle(r.X+(r.Width-64)/2,r.Y+8,64,64);
            if(GetIcon(a) is Bitmap image)g.DrawImage(image,rect);
            else Art.Text(g,"\uECAA",rect,42,Art.Soft,"Segoe MDL2 Assets");
            TextRenderer.DrawText(g,a.Title,caption,new Rectangle(r.X+5,r.Y+74,r.Width-10,39),Art.Ink,
                TextFormatFlags.WordBreak|TextFormatFlags.HorizontalCenter|TextFormatFlags.NoPrefix|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPadding);
        }
    }
    protected override void Dispose(bool disposing){
        if(disposing&&!IsDisposed){
            if(worker==null)queue.Dispose();else queue.CompleteAdding();
            caption.Dispose();foreach(var icon in icons.Values)icon?.Dispose();
        }
        base.Dispose(disposing);
    }
}
