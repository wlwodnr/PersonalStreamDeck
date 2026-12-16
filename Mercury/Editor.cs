using System.Drawing.Drawing2D;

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
        var c=Accent?Art.Blue:Art.C("#333347");
        if(ClientRectangle.Contains(PointToClient(Cursor.Position)))c=ControlPaint.Light(c,.14f);
        Art.Box(g,r,Math.Min(19,r.Height/2),c,Focused?Art.Soft:null);
        if(Swatch is Color color){
            Art.Box(g,new(10,9,20,20),10,color,Art.Soft);
            r.X+=25;r.Width-=25;
        }
        Art.Text(g,Text,r,15,Enabled?Color.White:Color.Gray);
    }
}

partial class Editor:Form {
    internal readonly DisplayView display=new();
    internal readonly Board board=new();
    readonly Pill[] tabs=new Pill[3];
    readonly Label status,number,page,details,info;
    readonly Pill fill,ink,prev,next,undoButton,redoButton,run,save,paste;
    readonly ComboBox cols,rows,icons,span,style,action;
    readonly NumericUpDown radius,size;
    readonly TextBox name,target;
    readonly Pill browse,folder,installed;
    readonly CheckBox winKey;
    readonly Pill clipboard;
    readonly Stack<Deck> undo=new(),redo=new();
    Deck data=>display.Data;
    Profile profile=>data.Profiles[display.Current];
    int pg {get=>display.Pages[display.Current];set=>display.Pages[display.Current]=value;}
    int selected;
    Tile key=>profile.Tiles[selected];
    Tile? copied;
    bool loading,dirty;
    string saved;
    bool connected;
    public Editor(Deck deck){
        display.Data=deck;saved=deck.Encode();
        Text="Mercury Deck  ·  버튼 편집기";BackColor=Art.Night;ForeColor=Art.Ink;
        Font=new Font("Malgun Gothic",15,GraphicsUnit.Pixel);
        AutoScaleMode=AutoScaleMode.None;ClientSize=new(1112,752);
        FormBorderStyle=FormBorderStyle.FixedSingle;MaximizeBox=false;
        StartPosition=FormStartPosition.Manual;
        var area=Screen.PrimaryScreen!.WorkingArea;
        Location=new(area.X+Math.Max(0,(area.Width-Width)/2),area.Y+Math.Max(0,(area.Height-Height)/2));
        SuspendLayout();
        Lab(this,"Mercury Deck",30,18,223,42,28);
        status=Lab(this,"",259,24,350,34,15,true);
        undoButton=Btn(this,"실행 취소",614,22,96,()=>Back(undo,redo));
        redoButton=Btn(this,"다시 실행",716,22,96,()=>Back(redo,undo));
        save=Btn(this,"저장",820,22,94,()=>SaveChanges());
        run=Btn(this,"사용 모드",922,22,162,ToggleMode);run.Accent=true;
        var line=new Panel{BackColor=Art.C("#363645"),Bounds=new(28,78,1056,1)};Controls.Add(line);
        for(int i=0;i<3;i++){
            int n=i;tabs[i]=Btn(this,Deck.Names[i],30+94*i,105,88,()=>Switch(n,display.Pages[n]));
        }
        Btn(this,"화면 배치",322,105,124,EditLayout);
        cols=List(this,462,108,106,Enumerable.Range(2,5).Select(n=>$"{n}열").ToArray(),i=>ResizeGrid(i+2,profile.Rows));
        rows=List(this,578,108,112,Enumerable.Range(2,3).Select(n=>$"{n}행").ToArray(),i=>ResizeGrid(profile.Columns,i+2));
        details=Lab(this,"",30,156,420,34,15,true);
        prev=Btn(this,"‹",486,154,48,()=>Switch(display.Current,pg-1));
        page=Lab(this,"",538,154,98,38,16);page.TextAlign=ContentAlignment.MiddleCenter;
        next=Btn(this,"›",642,154,48,()=>Switch(display.Current,pg+1));
        board.Location=new(30,210);Controls.Add(board);
        board.Pick=id=>{selected=id;Sync();};
        board.Swap=(a,b)=>Change(()=>{(profile.Tiles[a],profile.Tiles[b])=(profile.Tiles[b],profile.Tiles[a]);selected=b;});
        Lab(this,"버튼을 끌어 위치를 바꾸세요. 빈칸을 선택하면 새 버튼을 만들 수 있어요.",30,596,665,30,15,true);
        Btn(this,"버튼 복사",30,637,113,()=>{copied=key with{};Sync();});
        paste=Btn(this,"붙여넣기",152,637,113,()=>{if(copied!=null)Change(()=>profile.Tiles[selected]=copied with{});});
        Btn(this,"비우기",274,637,106,()=>Change(()=>profile.Tiles[selected]=new Tile()));
        Btn(this,"프로필 초기화",542,637,148,()=>{
            if(MessageBox.Show(this,"이 프로필의 버튼과 배치를 처음 상태로 되돌릴까요?","프로필 초기화",MessageBoxButtons.YesNo)==DialogResult.Yes)
                Change(()=>{data.Profiles[display.Current]=new Deck().Profiles[display.Current];selected=0;});
        });
        info=Lab(this,"",30,690,664,44,14,true);
        var side=new Panel{Bounds=new(717,101,367,627),BackColor=Art.Panel};Controls.Add(side);
        number=Lab(side,"",20,10,320,37,20);
        Lab(side,"버튼 이름",20,53,140,24,14,true);
        name=Input(side,20,81,327);name.MaxLength=32;
        name.TextChanged+=(_,_)=>{if(!loading)Change(()=>key.Name=name.Text,false);};
        Lab(side,"아이콘",20,122,190,24,14,true);
        icons=List(side,20,148,174,Tile.Labels,i=>Change(()=>{key.Icon=i;key.Image="";}));
        Btn(side,"이미지 선택",202,143,145,ImportIcon);
        Lab(side,"표시 방식",20,191,150,24,14,true);Lab(side,"버튼 크기",190,191,145,24,14,true);
        style=List(side,20,217,158,["아이콘 + 이름","아이콘만","이름만"],i=>Change(()=>key.Style=i));
        span=List(side,190,217,157,["1 × 1","2 × 1","1 × 2","2 × 2"],i=>Change(()=>key.Span=i));
        fill=Btn(side,"배경색",20,263,158,()=>PickColor(true));
        ink=Btn(side,"글자 · 아이콘",190,263,157,()=>PickColor(false));
        Lab(side,"글자 크기",20,313,150,24,14,true);Lab(side,"모서리 반경",190,313,150,24,14,true);
        size=Number(side,20,342,12,28,n=>Change(()=>key.Size=n));
        radius=Number(side,190,342,0,36,n=>Change(()=>key.Radius=n));
        Lab(side,"실행 동작",20,388,150,24,14,true);
        action=List(side,20,416,327,["동작 없음","프로그램 · 파일 · 폴더","웹사이트","단축키"],i=>Change(()=>{key.Action=i;key.Target="";key.AppName="";key.Shortcut=Keys.None;key.Win=false;}));
        winKey=Put(side,new CheckBox{Text="Win 키 포함"},20,502,130,38);
        winKey.CheckedChanged+=(_,_)=>{if(!loading)Change(()=>key.Win=winKey.Checked);};
        clipboard=Btn(side,"클립보드  Win + V",157,502,190,()=>Change(()=>{key.Win=true;key.Shortcut=Keys.V;}));
        target=Input(side,20,461,327);
        target.TextChanged+=(_,_)=>{
            if(!loading && key.Action!=3)Change(()=>{
                key.Target=target.Text.Trim().Trim('"');key.AppName="";
            },false);
        };
        target.KeyDown+=(_,e)=>{
            if(key.Action!=3)return;
            e.SuppressKeyPress=true;
            if(e.KeyCode is Keys.ControlKey or Keys.ShiftKey or Keys.Menu or Keys.LWin or Keys.RWin)return;
            bool win=winKey.Checked||Actions.WindowsKeyDown();
            Change(()=>{key.Shortcut=e.KeyData;key.Win=win;});
        };
        installed=Btn(side,"설치 앱 선택",20,502,123,PickApp);
        installed.Accent=true;
        browse=Btn(side,"파일 탐색기",149,502,112,()=>Browse(false));
        folder=Btn(side,"폴더",267,502,80,()=>Browse(true));
        Lab(side,"편집 중에는 터치해도 실행되지 않아요.\n저장 후 사용 모드에서 실행할 수 있어요.",20,552,330,58,14,true);
        display.Changed=(n,p)=>Switch(n,p,false);
        FormClosing+=(_,e)=>{
            if(!dirty)return;
            var answer=MessageBox.Show(this,"변경 내용을 저장하고 종료할까요?","Mercury Deck",MessageBoxButtons.YesNoCancel);
            e.Cancel=answer==DialogResult.Cancel || (answer==DialogResult.Yes&&!SaveChanges());
        };
        FormClosed+=(_,_)=>display.Dispose();
        Shown+=(_,_)=>Connect();
        Resize+=(_,_)=>{
            if(WindowState==FormWindowState.Normal && !display.Editing){
                display.Editing=true;display.CancelGesture();Sync();
            }
        };
        ResumeLayout();Sync();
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
            Font=new Font("Malgun Gothic",pixels,GraphicsUnit.Pixel)},x,y,w,h);
    static Pill Btn(Control p,string s,int x,int y,int w,Action click){
        var b=Put(p,new Pill{Text=s},x,y,w,38);b.Click+=(_,_)=>click();return b;
    }
    static TextBox Input(Control p,int x,int y,int w)=>Put(p,new TextBox{BackColor=Art.C("#303044"),ForeColor=Art.Ink,BorderStyle=BorderStyle.FixedSingle},x,y,w,30);
    ComboBox List(Control p,int x,int y,int w,string[] labels,Action<int> change){
        var c=Put(p,new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList,FlatStyle=FlatStyle.Flat,BackColor=Art.C("#333347"),ForeColor=Art.Ink,DrawMode=DrawMode.OwnerDrawFixed,ItemHeight=25},x,y,w,30);
        c.DrawItem+=(_,e)=>{
            int index=e.Index<0?c.SelectedIndex:e.Index;
            using var brush=new SolidBrush(e.State.HasFlag(DrawItemState.Selected)?Art.Blue:c.BackColor);
            e.Graphics.FillRectangle(brush,e.Bounds);
            if(index<0)return;
            var r=e.Bounds;
            if(ReferenceEquals(labels,Tile.Labels)&&index>0){
                Art.Text(e.Graphics,((char)Tile.Glyphs[index]).ToString(),new(r.X,r.Y,30,r.Height),16,Art.Ink,"Segoe MDL2 Assets");
                r.X+=30;r.Width-=30;
            }
            string label=ReferenceEquals(labels,Tile.Labels)&&index==0&&key.Image!=""&&
                e.State.HasFlag(DrawItemState.ComboBoxEdit)?"이미지 사용 중":labels[index];
            TextRenderer.DrawText(e.Graphics,label,c.Font,r,Art.Ink,TextFormatFlags.Left|TextFormatFlags.VerticalCenter);
        };
        c.Items.AddRange(labels);c.SelectionChangeCommitted+=(_,_)=>{if(!loading)change(c.SelectedIndex);};return c;
    }
    NumericUpDown Number(Control p,int x,int y,int min,int max,Action<int> change){
        var c=Put(p,new NumericUpDown{Minimum=min,Maximum=max,BackColor=Art.C("#333347"),ForeColor=Art.Ink},x,y,157,30);
        c.ValueChanged+=(_,_)=>{if(!loading)change((int)c.Value);};return c;
    }
    void PickColor(bool background){
        using var dlg=new ColorDialog{FullOpen=true,Color=Art.C(background?key.Fill:key.Ink)};
        if(dlg.ShowDialog(this)==DialogResult.OK)Change(()=>{
            string hex=$"#{dlg.Color.R:X2}{dlg.Color.G:X2}{dlg.Color.B:X2}";
            if(background)key.Fill=hex;else key.Ink=hex;
        });
    }
    void PickApp(){
        int originalProfile=display.Current,originalIndex=selected;
        using var picker=new AppPicker(key.Target);
        if(picker.ShowDialog(this)==DialogResult.OK && picker.Picked is InstalledApp app){
            display.Current=originalProfile;selected=originalIndex;
            ApplyProgram(app,picker.SelectedIcon);
        }
    }
    internal void ApplyProgram(InstalledApp app,Image? cached=null){
        using var loaded=cached==null?ShellIcons.Load(app):null;
        var icon=cached??loaded;
        string encoded="";
        if(icon!=null){
            using var ms=new MemoryStream();
            icon.Save(ms,System.Drawing.Imaging.ImageFormat.Png);
            encoded=Convert.ToBase64String(ms.ToArray());
        }
        Change(()=>{
            key.Action=1;
            key.Target=app.Id.Length==0?app.Path:AppCatalog.Prefix+app.Id;
            key.AppName=app.Id.Length==0?"":app.Name;
            key.Name=app.Name;
            key.Icon=0;key.Image=encoded;key.Style=0;
        });
        if(icon==null)info.Text="아이콘을 찾을 수 없어 이름만 적용했어요. 이미지 선택에서 직접 지정할 수 있어요.";
    }
    void Browse(bool dir){
        int originalProfile=display.Current,originalIndex=selected;
        string path;
        if(dir){
            using var f=new FolderBrowserDialog{Description="열 폴더 선택",UseDescriptionForTitle=true};
            if(f.ShowDialog(this)!=DialogResult.OK)return;
            path=f.SelectedPath;
        }else{
            using var f=new OpenFileDialog{Title="실행할 프로그램 또는 파일 선택",CheckFileExists=true,
                DereferenceLinks=false,RestoreDirectory=true,Filter="프로그램 및 바로 가기|*.exe;*.lnk;*.url|모든 파일|*.*"};
            if(f.ShowDialog(this)!=DialogResult.OK)return;
            path=f.FileName;
        }
        display.Current=originalProfile;selected=originalIndex;
        if(!dir && Path.GetExtension(path).ToLowerInvariant() is ".exe" or ".lnk"){
            ApplyProgram(new InstalledApp(Path.GetFileNameWithoutExtension(path),"",path));
            return;
        }
        Change(()=>{
            key.Target=path;key.AppName="";
            if(string.IsNullOrWhiteSpace(key.Name))key.Name=Path.GetFileNameWithoutExtension(path);
        });
    }
    void ImportIcon(){
        using var f=new OpenFileDialog{Filter="아이콘 이미지|*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.ico"};
        if(f.ShowDialog(this)!=DialogResult.OK)return;
        try{
            using var src=Image.FromFile(f.FileName);
            using var bmp=new Bitmap(160,160);
            using(var g=Graphics.FromImage(bmp)){
                Art.Quality(g);float scale=156f/Math.Max(src.Width,src.Height);
                float w=scale*src.Width,h=scale*src.Height;g.DrawImage(src,(160-w)/2,(160-h)/2,w,h);
            }
            using var ms=new MemoryStream();bmp.Save(ms,System.Drawing.Imaging.ImageFormat.Png);
            Change(()=>{key.Image=Convert.ToBase64String(ms.ToArray());key.Icon=0;key.Style=0;});
        }catch(Exception ex){MessageBox.Show(this,ex.Message,"이미지를 열 수 없어요");}
    }
    void ResizeGrid(int c,int r)=>Change(()=>{profile.Columns=c;profile.Rows=r;selected=0;});
    void Switch(int index,int pageIndex,bool cancel=true){
        if(cancel)display.CancelGesture();
        display.Current=index;var pages=profile.Pages();
        pg=Math.Clamp(pageIndex,0,pages.Count-1);selected=pages[pg][0].Index;Sync();
    }
    Deck Clone()=>new Deck{Layout=[..data.Layout],Profiles=data.Profiles.Select(p=>new Profile{Rows=p.Rows,Columns=p.Columns,Tiles=p.Tiles.Select(k=>k with{}).ToArray()}).ToArray()};
    void Change(Action edit,bool reload=true){
        if(loading)return;
        if(undo.Count>=80){var recent=undo.Take(60).Reverse().ToArray();undo.Clear();foreach(var item in recent)undo.Push(item);}
        undo.Push(Clone());redo.Clear();edit();dirty=true;display.Editing=true;display.CancelGesture();Sync(reload);
    }
    void Back(Stack<Deck> source,Stack<Deck> destination){
        if(!source.TryPop(out var snapshot))return;
        destination.Push(Clone());display.Data=snapshot;dirty=data.Encode()!=saved;display.Editing=true;display.CancelGesture();Sync();
    }
    void Sync(bool reload=true){
        loading=true;
        for(int i=0;i<3;i++){
            tabs[i].Accent=i==display.Current;tabs[i].Invalidate();
            display.Pages[i]=Math.Min(display.Pages[i],data.Profiles[i].Pages().Count-1);
        }
        var pages=profile.Pages();pg=pages.FindIndex(slots=>slots.Any(s=>s.Index==selected));
        board.Slots=pages[pg];board.Model=profile;board.Selected=selected;board.Invalidate();
        prev.Enabled=pg>0;next.Enabled=pg<pages.Count-1;page.Text=$"{pg+1}  /  {pages.Count}";
        var cell=board.Slots.First(s=>s.Index==selected).Rect;
        details.Text=$"{board.Slots.Count}칸    ·    선택한 버튼 {cell.Width} × {cell.Height} px";
        number.Text=$"버튼 {selected+1:00}"+(key.Image!=""?"   ·   사용자 이미지":"");
        if(reload){
            cols.SelectedIndex=profile.Columns-2;rows.SelectedIndex=profile.Rows-2;
            name.Text=key.Name;icons.SelectedIndex=key.Icon;span.SelectedIndex=key.Span;style.SelectedIndex=key.Style;
            size.Value=key.Size;radius.Value=key.Radius;action.SelectedIndex=key.Action;
            target.ReadOnly=key.Action==3;target.Visible=key.Action!=0;
            target.PlaceholderText=key.Action switch{3=>"여기를 누르고 단축키 입력",2=>"https://",_=>"아래에서 선택하거나 경로 붙여넣기"};
            winKey.Visible=clipboard.Visible=key.Action==3;
            winKey.Checked=key.Win;
            target.Text=key.Action==3?Actions.ShortcutText(key):
                key.AppName!=""?key.AppName:key.Target;
            installed.Visible=browse.Visible=folder.Visible=key.Action==1;
            fill.Swatch=Art.C(key.Fill);ink.Swatch=Art.C(key.Ink);fill.Invalidate();ink.Invalidate();
        }
        paste.Enabled=copied!=null;undoButton.Enabled=undo.Count>0;redoButton.Enabled=redo.Count>0;
        status.Text=(connected?"Eyoyo 연결됨":"화면 미연결")+"   ·   "+(dirty?"저장 전":display.Editing?"편집 미리보기":"사용 중");
        info.Text=Actions.Validate(key)??"여러 칸을 쓰면 밀려난 버튼은 다음 페이지에 남아요. 화면 가장자리에서는 크기가 줄어들어요.";
        run.Text=display.Editing?"사용 모드로 전환":"편집 모드로 전환";
        display.Window.Invalidate();loading=false;
    }
    bool SaveChanges(){
        try{data.Save();saved=data.Encode();dirty=false;Sync();status.Text="저장 완료   ·   "+(display.Editing?"편집 미리보기":"사용 중");return true;}
        catch(Exception ex){MessageBox.Show(this,ex.Message,"저장 실패");return false;}
    }
    internal void ToggleMode(){
        if(!connected){Connect();if(!connected){MessageBox.Show(this,"1024×600 보조 화면을 연결해 주세요.");return;}}
        if(display.Editing){
            for(int i=0;i<3;i++)for(int j=0;j<24;j++){
                if(Actions.Validate(data.Profiles[i].Tiles[j]) is string error){
                    display.Current=i;selected=j;Sync();MessageBox.Show(this,error,"동작 확인");return;
                }
            }
            if(dirty&&!SaveChanges())return;
        }
        display.CancelGesture();display.Editing=!display.Editing;Sync();
        if(!display.Editing)WindowState=FormWindowState.Minimized;
    }
}
