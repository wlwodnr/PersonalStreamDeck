using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

// Show this profile while the app is in front. Apps are matched by file name, because updates often move them to another folder.
record AppRule(string Exe,string Name,int Profile){
    public const int Most=40;
    internal bool Valid=>!string.IsNullOrWhiteSpace(Exe)&&Name!=null&&Profile is >=0 and <=2;
}

static class FrontApp {
    delegate bool Visit(IntPtr window,IntPtr data);
    [DllImport("user32.dll")]static extern uint GetWindowThreadProcessId(IntPtr window,out uint id);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern int GetClassNameW(IntPtr window,StringBuilder name,int size);
    [DllImport("user32.dll")]static extern bool EnumChildWindows(IntPtr window,Visit visit,IntPtr data);
    [DllImport("user32.dll")]static extern bool EnumWindows(Visit visit,IntPtr data);
    [DllImport("user32.dll")]static extern bool IsWindowVisible(IntPtr window);
    [DllImport("user32.dll")]static extern int GetWindowTextLengthW(IntPtr window);
    [DllImport("user32.dll")]static extern IntPtr GetWindow(IntPtr window,uint relation);
    [DllImport("dwmapi.dll")]static extern int DwmGetWindowAttribute(IntPtr window,int attribute,out int value,int size);
    // The taskbar, the Start menu and the Alt+Tab list come to the front for a moment between apps.
    static readonly HashSet<string> Passing=["Shell_TrayWnd","Shell_SecondaryTrayWnd","XamlExplorerHostIslandWindow","MultitaskingViewFrame",
        "ForegroundStaging","TaskSwitcherWnd","Windows.UI.Core.CoreWindow","#32768"];
    static string Class(IntPtr window){var name=new StringBuilder(128);GetClassNameW(window,name,128);return name.ToString();}
    // Full path of the program, or only its file name when Windows does not allow reading the path.
    internal static string Exe(IntPtr window){
        GetWindowThreadProcessId(window,out uint id);
        if(id==0||id==Environment.ProcessId)return "";
        string path=MemoryCleanup.PathOf(id);
        if(Path.GetFileName(path).Equals("ApplicationFrameHost.exe",StringComparison.OrdinalIgnoreCase)){
            // Store apps live inside a frame that belongs to Windows.
            uint inner=0;
            EnumChildWindows(window,(child,_)=>{GetWindowThreadProcessId(child,out uint owner);if(owner==id)return true;inner=owner;return false;},IntPtr.Zero);
            path=inner==0?"":MemoryCleanup.PathOf(inner);id=inner;
        }
        if(path!=""||id==0)return path;
        try{using var process=Process.GetProcessById((int)id);return process.ProcessName+".exe";}
        catch(Exception ex) when(ex is ArgumentException or InvalidOperationException){return "";}
    }
    // File name of the app in front. Empty when nothing should change.
    internal static string Current(){
        IntPtr window=ShortcutQueue.GetForegroundWindow();
        return window==IntPtr.Zero||Passing.Contains(Class(window))?"":Path.GetFileName(Exe(window));
    }
    internal static string Title(string path){
        try{
            if(File.Exists(path)&&FileVersionInfo.GetVersionInfo(path).FileDescription?.Trim() is {Length:>0} text)return text.Length>40?text[..40]:text;
        }catch(Exception ex) when(ex is IOException or UnauthorizedAccessException){}
        return Path.GetFileNameWithoutExtension(path);
    }
    // Apps that have a window right now.
    internal static List<(string Exe,string Name)> Running(){
        var found=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
        EnumWindows((window,_)=>{
            if(!IsWindowVisible(window)||GetWindowTextLengthW(window)==0||GetWindow(window,4)!=IntPtr.Zero||
                DwmGetWindowAttribute(window,14,out int cloaked,4)==0&&cloaked!=0||Class(window) is "Progman" or "WorkerW")return true;
            string path=Exe(window);
            if(path!="")found.TryAdd(Path.GetFileName(path),Title(path));
            return true;
        },IntPtr.Zero);
        return found.Select(f=>(f.Key,f.Value)).OrderBy(f=>f.Value,StringComparer.CurrentCultureIgnoreCase).ToList();
    }
}

// Changes the profile when the app in front changes, and goes back when the user leaves it.
sealed class AppFollower:IDisposable {
    readonly DisplayView view;
    readonly System.Windows.Forms.Timer timer=new(){Interval=400};
    internal Func<string> Front=FrontApp.Current;
    string? last;
    string seen="";
    long since;
    // The profile chosen here, and the one to go back to.
    int chosen=-1,back=-1;
    public AppFollower(DisplayView display){view=display;timer.Tick+=(_,_)=>Poll(Environment.TickCount64);}
    public void Start()=>timer.Start();
    internal void Poll(long now){
        if(view.Editing||!view.Data.Follow||view.Data.Apps.Length==0){last=null;seen="";chosen=back=-1;return;}
        if(!view.Idle)return;
        string app=Front();
        if(app=="")return;
        if(!app.Equals(seen,StringComparison.OrdinalIgnoreCase)){seen=app;since=now;}
        if(app.Equals(last,StringComparison.OrdinalIgnoreCase))return;
        var rule=Array.Find(view.Data.Apps,r=>r.Exe.Equals(app,StringComparison.OrdinalIgnoreCase));
        // Passing through another window for a moment does not count as leaving.
        if(rule==null&&now-since<800)return;
        last=app;
        if(rule!=null){
            // Swiping by hand makes that profile the one to go back to.
            if(back<0||view.Current!=chosen)back=view.Current;
            chosen=rule.Profile;view.SlideTo(chosen);
        }else{
            // If the user swiped away in the meantime, stay there.
            if(back>=0&&view.Current==chosen)view.SlideTo(back);
            chosen=back=-1;
        }
    }
    public void Dispose()=>timer.Dispose();
}

partial class Editor {
    Pill follow=null!;
    void EditRules(){
        using var dialog=new RuleEditor(data.Apps,data.Follow,display.Current);
        if(dialog.ShowDialog(this)!=DialogResult.OK)return;
        if(data.Follow==dialog.Follow&&data.Apps.SequenceEqual(dialog.Rules))return;
        Change(()=>{data.Apps=[..dialog.Rules];data.Follow=dialog.Follow;});
        Note("저장하고 사용 모드로 바꾸면 쓰는 앱에 맞춰 프로필이 바뀌어요.");
    }

    internal sealed class RuleEditor:Form {
        internal readonly List<AppRule> Rules;
        internal bool Follow=>enabled.Checked;
        readonly Toggle enabled;
        readonly Panel list;
        readonly Pill add;
        readonly int page;
        internal RuleEditor(AppRule[] rules,bool on,int current){
            Rules=[..rules];page=current;
            Text="앱별 자동 전환";BackColor=Art.Night;ForeColor=Art.Ink;Font=Art.Font(15);Theme.Frame(this);
            AutoScaleMode=AutoScaleMode.None;FormBorderStyle=FormBorderStyle.FixedDialog;MaximizeBox=MinimizeBox=false;
            ShowInTaskbar=false;StartPosition=FormStartPosition.CenterParent;ClientSize=new(620,548);
            enabled=Put(this,new Toggle{Text="쓰는 앱에 맞춰 프로필 바꾸기",Checked=on},24,16,400,34);
            Lab(this,"앱이 맨 앞에 오면 정한 프로필로 넘어가고, 벗어나면 보던 프로필로 돌아와요.",24,50,572,30,15,true);
            list=Put(this,new Panel{BackColor=Art.Panel,AutoScroll=true},24,90,572,384);Theme.DarkScroll(list);
            add=Btn(this,"앱 추가  ▾",24,490,124,ChooseApp);
            var cancel=Btn(this,"취소",392,490,96,()=>DialogResult=DialogResult.Cancel);CancelButton=cancel;
            Btn(this,"적용",496,490,100,()=>DialogResult=DialogResult.OK).Accent=true;
            Fill();
        }
        void ChooseApp(){
            var items=FrontApp.Running().Where(a=>!Rules.Any(r=>r.Exe.Equals(a.Exe,StringComparison.OrdinalIgnoreCase)))
                .Select(a=>(a.Name,(Action)(()=>Add(a.Exe,a.Name)))).ToList();
            items.Add(("실행 파일에서 찾기…",()=>{
                using var file=new OpenFileDialog{Title="프로필을 정할 앱 선택",Filter="프로그램|*.exe",RestoreDirectory=true};
                if(file.ShowDialog(this)==DialogResult.OK)Add(Path.GetFileName(file.FileName),FrontApp.Title(file.FileName));
            }));
            Theme.Choose(add,items);
        }
        internal void Add(string exe,string name){
            if(Rules.Count>=AppRule.Most||Rules.Any(r=>r.Exe.Equals(exe,StringComparison.OrdinalIgnoreCase)))return;
            Rules.Add(new(exe,name,page));Fill();
            list.ScrollControlIntoView(list.Controls[^1]);
        }
        void Fill(){
            list.SuspendLayout();
            foreach(var old in list.Controls.Cast<Control>().ToArray())old.Dispose();
            list.AutoScrollPosition=Point.Empty;
            if(Rules.Count==0)Lab(list,"앱 추가를 눌러 지금 켜져 있는 앱을 고르세요.",16,160,540,40,15,true).TextAlign=ContentAlignment.MiddleCenter;
            for(int i=0;i<Rules.Count;i++){
                var rule=Rules[i];int y=10+i*54;
                var name=Lab(list,rule.Name,16,y,300,24,15);name.AutoEllipsis=true;name.UseMnemonic=false;
                var exe=Lab(list,rule.Exe,16,y+22,300,20,13,true);exe.AutoEllipsis=true;exe.UseMnemonic=false;
                var choice=Put(list,new Dropdown(Deck.Names){SelectedIndex=rule.Profile,AccessibleName=rule.Name+" 프로필"},328,y+5,124,34);
                choice.Picked+=n=>Rules[Rules.FindIndex(r=>r.Exe==rule.Exe)]=rule with{Profile=n};
                Btn(list,"삭제",462,y+3,72,()=>{Rules.RemoveAll(r=>r.Exe==rule.Exe);BeginInvoke(Fill);});
            }
            list.ResumeLayout();
            add.Enabled=Rules.Count<AppRule.Most;
        }
    }
}
