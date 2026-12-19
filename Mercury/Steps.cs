// One action inside a button that runs several. Kinds are the same numbers as Tile.Action. Wait is the pause before the next one, in milliseconds.
record Step(int Action,string Target="",string Browser="",string AppName="",Keys Shortcut=Keys.None,bool Win=false,int Wait=500){
    public const int Most=10;
    internal static readonly string[] Kinds=["프로그램 · 파일 · 폴더","웹사이트","단축키","텍스트 입력"];
    internal bool Valid=>Action is >=1 and <=4&&Target!=null&&Browser!=null&&AppName!=null&&Wait is >=0 and <=60000;
    internal static Step From(Tile t)=>new(t.Action,t.Target,t.Browser,t.AppName,t.Shortcut,t.Win);
    internal Tile Tile=>new(){Action=Action,Target=Target,Browser=Browser,AppName=AppName,Shortcut=Shortcut,Win=Win};
    internal string Glyph=>Action switch{1=>"\uE8A7",2=>"\uE774",3=>"\uE765",_=>"\uE8D2"};
    internal string Title {
        get{
            string text=Action switch{
                1=>AppName!=""?AppName:Directory.Exists(Target)?Path.GetFileName(Path.TrimEndingDirectorySeparator(Target)):Path.GetFileNameWithoutExtension(Target),
                2=>Uri.TryCreate(Target,UriKind.Absolute,out var uri)?uri.Host:Target,
                3=>Actions.ShortcutText(Tile),
                _=>Target.Trim().Split('\n')[0].Trim()
            };
            return text==""?Kinds[Action-1]:text;
        }
    }
}

// Runs the steps of one button in order. Waiting happens on a timer, so the panel stays usable.
sealed class StepRunner:IDisposable {
    readonly System.Windows.Forms.Timer timer=new(){Interval=15};
    readonly ShortcutQueue input;
    readonly TouchPanel panel;
    readonly Func<bool> allowed;
    readonly Action<string> report;
    Step[] steps=[];
    int index,profile;
    long due;
    IntPtr window;
    // An earlier step may bring another window to the front, so only the first inputs need the original one.
    bool anyWindow;
    internal Func<Tile,string?> Send=Actions.Try;
    internal int Source {get;private set;}=-1;
    internal bool Active=>Source>=0;
    public StepRunner(ShortcutQueue queue,TouchPanel touch,Func<bool> ready,Action<string> feedback){
        input=queue;panel=touch;allowed=ready;report=feedback;
        timer.Tick+=(_,_)=>Poll(Environment.TickCount64);
    }
    // Pinned buttons belong to every profile.
    internal bool Runs(int id,int? page)=>Source==id&&(page==null||page==profile);
    public void Start(Tile tile,int id,int page,IntPtr target){
        steps=tile.Steps??[];index=0;Source=id;profile=page;window=target;anyWindow=false;
        due=Environment.TickCount64+(steps.Length>0&&steps[0].Action>=3?steps[0].Win?150:65:0);
        timer.Start();
    }
    public void Stop(){timer.Stop();Source=-1;panel.Invalidate();}
    void Fail(string why){int n=index+1;Stop();report($"{n}번째 동작에서 멈췄어요 · {why}");}
    internal void Poll(long now){
        if(!Active)return;
        if(!allowed()||index>=steps.Length){Stop();return;}
        if(now<due)return;
        var step=steps[index];
        if(step.Action>=3){
            IntPtr front=input.Foreground();
            bool ready=front!=IntPtr.Zero&&front!=panel.Handle;
            if(ready&&!anyWindow&&front!=window){Fail("작업 창이 바뀌었어요");return;}
            if(!ready||panel.ContactActive||input.Held(step.Shortcut&Keys.KeyCode)){
                if(now-due>3000)Fail(ready?"마우스 버튼이나 키를 놓아 주세요":"입력할 창이 없어요");
                return;
            }
        }
        string? error;
        try{error=Send(step.Tile);}catch(Exception ex){error=ex.Message;}
        if(error!=null){Fail(error);return;}
        anyWindow|=step.Action!=4;
        due=now+step.Wait;
        if(++index==steps.Length)Stop();
    }
    public void Dispose()=>timer.Dispose();
}

partial class Editor {
    void EditSteps(){
        if(key is not {Action:5} tile)return;
        using var dialog=new StepEditor(tile.Steps??[],browsers);
        Pick(()=>dialog.ShowDialog(this)==DialogResult.OK,()=>EditTile(t=>t.Steps=[..dialog.Steps]));
    }

    internal sealed class StepEditor:Form {
        internal readonly List<Step> Steps;
        readonly List<WebButtons.Browser> browsers;
        readonly Rows rows;
        readonly Panel side;
        readonly Dropdown kind;
        readonly TextBox target,text;
        readonly Pill add,up,down,remove,apps,browse,folder,browser;
        readonly Toggle win;
        readonly Stepper wait;
        readonly Label hint,empty;
        bool loading;
        int selected;
        internal StepEditor(Step[] steps,List<WebButtons.Browser> installed){
            Steps=[..steps];browsers=installed;
            Text="여러 동작";BackColor=Art.Night;ForeColor=Art.Ink;Font=Art.Font(15);Theme.Frame(this);
            AutoScaleMode=AutoScaleMode.None;FormBorderStyle=FormBorderStyle.FixedDialog;MaximizeBox=MinimizeBox=false;
            ShowInTaskbar=false;StartPosition=FormStartPosition.CenterParent;ClientSize=new(780,584);
            Lab(this,"버튼을 누르면 위에서부터 차례로 실행해요.",24,14,732,30,15,true);
            rows=Put(this,new Rows(this),24,52,352,408);
            add=Btn(this,"동작 추가  ▾",24,472,124,()=>Theme.Choose(add!,Step.Kinds.Select((name,i)=>(name,(Action)(()=>Add(i+1))))));
            up=Btn(this,"위로",156,472,68,()=>Shift(-1));
            down=Btn(this,"아래로",232,472,72,()=>Shift(1));
            remove=Btn(this,"삭제",312,472,64,()=>{Steps.RemoveAt(selected);Select(Math.Min(selected,Steps.Count-1));});
            side=Put(this,new Panel{BackColor=Art.Panel},392,52,364,458);
            Lab(side,"동작",16,10,332,24,14,true);
            kind=Put(side,new Dropdown(Step.Kinds),16,36,332,32);
            kind.Picked+=i=>{if(Steps[selected].Action!=i+1)Change(new Step(i+1,Wait:Steps[selected].Wait));};
            target=Input(side,16,80,332);
            target.TextChanged+=(_,_)=>{
                if(!loading&&Steps[selected].Action<3)Change(Steps[selected] with{Target=target.Text.Trim().Trim('"'),AppName=""},target);
            };
            target.KeyDown+=(_,e)=>{
                if(Steps[selected].Action!=3)return;
                e.SuppressKeyPress=true;
                if(e.KeyCode is Keys.ControlKey or Keys.ShiftKey or Keys.Menu or Keys.LWin or Keys.RWin)return;
                Change(Steps[selected] with{Shortcut=e.KeyData,Win=win!.Checked||Actions.WindowsKeyDown()});
            };
            text=Put(side,new TextField(true),16,80,332,180).Box;text.MaxLength=Actions.TextLimit;
            text.TextChanged+=(_,_)=>{if(!loading)Change(Steps[selected] with{Target=text.Text},text);};
            apps=Btn(side,"설치 앱 선택",16,122,332,()=>{
                using var picker=new AppPicker(Steps[selected].Target);
                if(picker.ShowDialog(this)!=DialogResult.OK||picker.Picked is not InstalledApp app)return;
                bool listed=app.Id.Length>0;
                Change(Steps[selected] with{Target=listed?AppCatalog.Prefix+app.Id:app.Path,AppName=listed?app.Name:""});
            });
            browse=Btn(side,"파일 탐색기",16,168,200,()=>{
                using var file=new OpenFileDialog{Title="실행할 프로그램 또는 파일 선택",CheckFileExists=true,DereferenceLinks=false,RestoreDirectory=true,Filter="프로그램 및 바로 가기|*.exe;*.lnk;*.url|모든 파일|*.*"};
                if(file.ShowDialog(this)==DialogResult.OK)Change(Steps[selected] with{Target=file.FileName,AppName=""});
            });
            folder=Btn(side,"폴더",224,168,124,()=>{
                using var dir=new FolderBrowserDialog{Description="열 폴더 선택",UseDescriptionForTitle=true};
                if(dir.ShowDialog(this)==DialogResult.OK)Change(Steps[selected] with{Target=dir.SelectedPath,AppName=""});
            });
            browser=Btn(side,"",16,122,332,()=>Theme.Choose(browser!,browsers.Select(b=>(b.Name,(Action)(()=>Change(Steps[selected] with{Browser=b.Path}))))));
            win=Put(side,new Toggle{Text="Win 키 포함"},16,122,332,38);
            win.CheckedChanged+=(_,_)=>{if(!loading)Change(Steps[selected] with{Win=win.Checked});};
            Lab(side,"다음 동작까지 기다리기 (초)",16,280,200,32,15,true);
            wait=Put(side,new Stepper{Maximum=600,Tenths=true},236,280,112,32);
            wait.ValueChanged+=(_,_)=>{if(!loading)Change(Steps[selected] with{Wait=wait.Value*100},wait);};
            hint=Lab(side,"",16,324,332,118,15,true);hint.TextAlign=ContentAlignment.TopLeft;
            empty=Lab(this,"동작 추가를 눌러 첫 동작을 넣으세요.",392,52,364,458,15,true);empty.TextAlign=ContentAlignment.MiddleCenter;
            var cancel=Btn(this,"취소",552,526,96,()=>DialogResult=DialogResult.Cancel);CancelButton=cancel;
            Btn(this,"적용",656,526,100,Accept).Accent=true;
            Select(0);
        }
        internal void Add(int action){
            if(Steps.Count>=Step.Most)return;
            int at=Math.Min(selected+1,Steps.Count);
            // Programs and pages need a moment before they can take keys.
            Steps.Insert(at,new Step(action,Wait:action<3?1500:300));Select(at);
        }
        internal void Shift(int by){
            (Steps[selected],Steps[selected+by])=(Steps[selected+by],Steps[selected]);Select(selected+by);
        }
        internal void Select(int n){selected=Math.Max(0,n);Sync();}
        internal void Change(Step step,Control? editing=null){Steps[selected]=step;Sync(editing);}
        internal void Accept(){
            int bad=Steps.FindIndex(s=>Actions.Validate(s.Tile)!=null);
            if(bad<0){DialogResult=DialogResult.OK;return;}
            Select(bad);hint.ForeColor=Art.Warn;hint.Text=Actions.Validate(Steps[bad].Tile);
        }
        void Sync(Control? editing=null){
            loading=true;
            bool any=Steps.Count>0;
            side.Visible=any;empty.Visible=!any;
            add.Enabled=Steps.Count<Step.Most;remove.Enabled=any;up.Enabled=selected>0;down.Enabled=selected<Steps.Count-1;
            if(any){
                var s=Steps[selected];
                void Show(TextBox box,string value){if(!ReferenceEquals(box,editing)&&box.Text!=value)box.Text=value;}
                kind.SelectedIndex=s.Action-1;
                target.Parent!.Visible=s.Action<4;text.Parent!.Visible=s.Action==4;
                target.ReadOnly=s.Action==3;
                target.PlaceholderText=s.Action switch{3=>"여기를 누르고 단축키 입력",2=>"https://",_=>"선택하거나 경로 붙여넣기"};
                Show(target,s.Action==3?Actions.ShortcutText(s.Tile):s.AppName!=""?s.AppName:s.Target);
                Show(text,s.Action==4?s.Target:"");
                apps.Visible=browse.Visible=folder.Visible=s.Action==1;
                browser.Visible=s.Action==2;
                browser.Text=(browsers.Find(b=>b.Path==s.Browser)?.Name??Path.GetFileNameWithoutExtension(s.Browser))+"  ▾";
                win.Visible=s.Action==3;win.Checked=s.Win;
                if(!ReferenceEquals(wait,editing))wait.Value=s.Wait/100;
                wait.Enabled=selected<Steps.Count-1;
                hint.ForeColor=Art.Soft;
                hint.Text=s.Action switch{
                    1=>"뒤에 단축키나 텍스트가 이어지면 프로그램이 열릴 때까지 넉넉히 기다리게 하세요.",
                    2=>"뒤에 단축키나 텍스트가 이어지면 페이지가 열릴 때까지 넉넉히 기다리게 하세요.",
                    3=>"이 순서가 됐을 때 맨 앞에 있는 창에 전달돼요.",
                    _=>"이 순서가 됐을 때 맨 앞에 있는 창에 입력돼요. 줄을 바꾸면 Enter 키가 눌려요."
                };
            }
            rows.Invalidate();loading=false;
        }

        sealed class Rows:Control {
            const int High=40;
            readonly StepEditor host;
            public Rows(StepEditor editor){host=editor;DoubleBuffered=true;TabStop=true;Cursor=Cursors.Hand;AccessibleName="동작 순서";SetStyle(ControlStyles.Selectable,true);}
            protected override void OnPaint(PaintEventArgs e){
                var g=e.Graphics;Art.Quality(g);g.Clear(Art.Night);
                Art.Box(g,ClientRectangle,12,Art.Panel);
                for(int i=0;i<host.Steps.Count;i++){
                    var s=host.Steps[i];int y=4+i*High;bool on=i==host.selected;
                    if(on)Art.Box(g,new(4,y+1,Width-8,High-2),8,Art.Control,Focused?Art.Focus:null);
                    bool bad=Actions.Validate(s.Tile)!=null;
                    Art.Text(g,$"{i+1}",new(8,y,28,High),15,Art.Soft);
                    Art.Text(g,s.Glyph,new(36,y,28,High),16,Art.Focus,"Segoe MDL2 Assets");
                    bool last=i==host.Steps.Count-1;
                    Art.Label(g,s.Title,new(72,y,last?Width-84:Width-148,High),15,bad?Art.Warn:Art.Ink);
                    if(!last)Art.Text(g,$"{s.Wait/1000d:0.0}초",new(Width-70,y,60,High),14,Art.Soft);
                }
            }
            protected override void OnMouseDown(MouseEventArgs e){
                Focus();int i=(e.Y-4)/High;
                if(i>=0&&i<host.Steps.Count)host.Select(i);
            }
            protected override bool IsInputKey(Keys k)=>k is Keys.Up or Keys.Down||base.IsInputKey(k);
            protected override void OnKeyDown(KeyEventArgs e){
                int to=host.selected+(e.KeyCode==Keys.Up?-1:e.KeyCode==Keys.Down?1:0);
                if(to!=host.selected&&to>=0&&to<host.Steps.Count)host.Select(to);
            }
            protected override void OnGotFocus(EventArgs e)=>Invalidate();
            protected override void OnLostFocus(EventArgs e)=>Invalidate();
        }
    }
}
