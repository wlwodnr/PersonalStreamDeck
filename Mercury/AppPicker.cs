using System.Runtime.InteropServices;
using System.Text.RegularExpressions;

record InstalledApp(string Name,string Id,string Path="",string Arguments="",string Package=""){
    public List<string> Aliases {get;}=[];
    public bool Matches(string current)=>StringComparer.OrdinalIgnoreCase.Equals(AppCatalog.Prefix+Id,current)
        || Aliases.Any(id=>StringComparer.OrdinalIgnoreCase.Equals(AppCatalog.Prefix+id,current));
    public bool Removal=>Regex.IsMatch(Name,@"(?i)\buninstall\b|제거$|설치 해제$") ||
        Regex.IsMatch(System.IO.Path.GetFileName(Path),@"(?i)^unins(tall|\d*)\.exe$") ||
        Regex.IsMatch(Arguments,@"(?i)(^|\s)[/-]uninstall(\s|$)");
    public string Detail=>Path.Length!=0?Path:Id.Contains('!')?"Windows 패키지 앱  ·  "+Id.Split('!')[0].Split('_')[0]:Id;
    public string Title {
        get {
            var match=Regex.Match(Path,@"(?i)\\Hub\\Editor\\([^\\]+)\\");
            return match.Success?Name+"   "+match.Groups[1].Value:Name;
        }
    }
}

static class AppCatalog {
    public const string Prefix=@"shell:AppsFolder\";
    public static bool IsApp(string path)=>path.StartsWith(Prefix,StringComparison.OrdinalIgnoreCase);
    static void Release(object? item){
        if(item!=null && Marshal.IsComObject(item))Marshal.ReleaseComObject(item);
    }
    // Keep Windows shell identifiers intact, including shortcut arguments and Store identities.
    internal static List<InstalledApp> Clean(IEnumerable<InstalledApp> entries){
        var result=new List<InstalledApp>();
        var seen=new Dictionary<(string,string,string),InstalledApp>();
        foreach(var app in entries){
            if(System.IO.Path.IsPathFullyQualified(app.Path) && !app.Path.StartsWith(@"\\") &&
                System.IO.Path.GetExtension(app.Path).ToLowerInvariant() is ".exe" or ".lnk" or ".url"){
                try{File.GetAttributes(app.Path);}
                catch(FileNotFoundException){continue;}
                catch(DirectoryNotFoundException){continue;}
                catch(IOException){}
                catch(UnauthorizedAccessException){}
                var key=(app.Name.ToUpperInvariant(),app.Path.ToUpperInvariant(),app.Arguments);
                if(seen.TryGetValue(key,out var first)){first.Aliases.Add(app.Id);continue;}
                seen.Add(key,app);
            }
            result.Add(app);
        }
        return result.OrderBy(x=>x.Title,StringComparer.CurrentCultureIgnoreCase).ToList();
    }
    public static List<InstalledApp> Read(string? launchId=null){
        object? shell=null,folder=null,items=null;
        var found=new Dictionary<string,InstalledApp>(StringComparer.OrdinalIgnoreCase);
        try{
            shell=Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application",true)!)!;
            folder=((dynamic)shell).NameSpace("shell:AppsFolder");
            items=((dynamic)folder!).Items();
            int total=((dynamic)items!).Count;
            for(int i=0;i<total;i++){
                object? entry=null;
                try{
                    entry=((dynamic)items).Item(i);
                    if(entry==null)continue;
                    string id=((dynamic)entry).Path;
                    if(string.IsNullOrWhiteSpace(id))continue;
                    if(launchId!=null){
                        if(!StringComparer.OrdinalIgnoreCase.Equals(launchId,id))continue;
                        ((dynamic)entry).InvokeVerb();
                        return [];
                    }
                    string name=((dynamic)entry).Name;
                    if(string.IsNullOrWhiteSpace(name))continue;
                    string path="",args="";
                    try{
                        path=((dynamic)entry).ExtendedProperty("System.Link.TargetParsingPath") as string??"";
                        args=((dynamic)entry).ExtendedProperty("System.Link.Arguments") as string??"";
                    }catch(COMException){path="";}
                    string package="";
                    if(id.Contains('!')){
                        try{package=((dynamic)entry).ExtendedProperty("System.AppUserModel.PackageInstallPath") as string??"";}
                        catch(COMException){}
                    }
                    found.TryAdd(id,new(name.Trim(),id,path,args,package));
                }catch(COMException) when(launchId==null){ }
                finally{Release(entry);}
            }
        }finally{Release(items);Release(folder);Release(shell);}
        if(launchId!=null)throw new FileNotFoundException("앱을 찾지 못했어요. 목록에서 다시 선택하세요.");
        return Clean(found.Values);
    }
}

class AppPicker:Form {
    readonly AppList list=new();
    readonly CheckBox removal=new(){Text="제거 도구 표시",AutoSize=true};
    readonly TextBox search=new(){PlaceholderText="프로그램 이름, 버전 또는 경로 검색",BackColor=Art.Panel,ForeColor=Art.Ink,BorderStyle=BorderStyle.FixedSingle};
    readonly Label status=new(){ForeColor=Art.Soft,Text="Windows 앱 목록을 읽는 중…"};
    readonly Label choice=new(){AutoEllipsis=true,UseMnemonic=false};
    readonly Pill apply=new(){Text="선택 적용",Accent=true,Enabled=false};
    List<InstalledApp> apps=[];
    public InstalledApp? Picked=>list.SelectedItem;
    public Image? SelectedIcon=>list.CurrentIcon;
    public AppPicker(string current){
        Text="설치된 프로그램 선택";BackColor=Art.Night;ForeColor=Art.Ink;
        Font=new Font("Malgun Gothic",16,GraphicsUnit.Pixel);
        AutoScaleMode=AutoScaleMode.None;
        var area=Screen.PrimaryScreen!.WorkingArea;
        ClientSize=new(Math.Min(1200,area.Width-48),Math.Min(800,area.Height-80));
        MinimumSize=new(890,736);
        FormBorderStyle=FormBorderStyle.Sizable;MinimizeBox=false;
        StartPosition=FormStartPosition.CenterParent;ShowInTaskbar=false;
        var header=new Label{Text="프로그램 선택",Font=new Font("Malgun Gothic",23,GraphicsUnit.Pixel)};
        var guide=new Label{Text="아이콘을 고른 뒤 ‘선택 적용’을 누르거나 Enter 키를 누르세요.",ForeColor=Art.Soft};
        var details=new AppDetails(list);
        var cancel=new Pill{Text="취소",DialogResult=DialogResult.Cancel};
        Controls.AddRange([header,guide,search,status,removal,list,details,choice,cancel,apply]);
        void Arrange(){
            int w=ClientSize.Width,h=ClientSize.Height,split=Math.Min(w-410,Math.Max(w-540,(int)(w*.62)));
            header.SetBounds(24,16,190,40);guide.SetBounds(217,24,w-240,32);
            search.SetBounds(24,69,split-34,32);status.SetBounds(split+12,70,w-split-210,28);
            removal.SetBounds(w-173,69,150,28);
            list.SetBounds(24,117,split-34,h-202);
            details.SetBounds(split+12,117,w-split-36,h-202);
            choice.SetBounds(24,h-54,w-338,34);
            cancel.SetBounds(w-271,h-62,105,42);apply.SetBounds(w-155,h-62,131,42);
        }
        Resize+=(_,_)=>Arrange();Arrange();
        search.KeyDown+=(_,e)=>{
            if(e.KeyCode==Keys.Down&&list.Items.Count>0){list.Focus();e.SuppressKeyPress=true;}
        };
        CancelButton=cancel;AcceptButton=apply;
        apply.Click+=(_,_)=>{if(Picked!=null)DialogResult=DialogResult.OK;};
        list.SelectedIndexChanged+=(_,_)=>ShowChoice();
        removal.CheckedChanged+=(_,_)=>Filter(search.Text);
        search.TextChanged+=(_,_)=>Filter(search.Text);
        Shown+=async (_,_)=>{
            search.Focus();
            var task=new TaskCompletionSource<List<InstalledApp>>(TaskCreationOptions.RunContinuationsAsynchronously);
            var thread=new System.Threading.Thread(()=>{
                try{task.SetResult(AppCatalog.Read());}catch(Exception ex){task.SetException(ex);}
            }){IsBackground=true};
            thread.SetApartmentState(System.Threading.ApartmentState.STA);thread.Start();
            try{
                var entries=await task.Task;
                if(!IsDisposed)Populate(entries,current);
            }catch(Exception){if(!IsDisposed)status.Text="목록을 불러오지 못했어요. 파일 탐색기에서 선택해 주세요.";}
        };
    }
    void ShowChoice(){
        apply.Enabled=Picked!=null;
        choice.Text=Picked==null?"선택한 프로그램 없음":$"선택한 앱     {Picked.Title}";
    }
    internal void Populate(List<InstalledApp> entries,string current){
        apps=entries;
        var initial=apps.FirstOrDefault(a=>a.Matches(current));
        if(initial?.Removal==true)removal.Checked=true;
        Filter(search.Text,initial);
    }
    internal void Filter(string query,InstalledApp? initial=null){
        query=query.Trim();
        var match=new Regex(@"(?:^|\W)"+Regex.Escape(query),RegexOptions.IgnoreCase);
        var matches=new List<InstalledApp>();
        foreach(var app in apps.OrderByDescending(a=>a.Title.StartsWith(query,StringComparison.CurrentCultureIgnoreCase))){
            if(!removal.Checked&&app.Removal)continue;
            if(!match.IsMatch(app.Title)
                && !(query.Any(ch=>ch>127)&&app.Title.Contains(query,StringComparison.CurrentCultureIgnoreCase))
                && !match.IsMatch(app.Path) && !match.IsMatch(app.Package))continue;
            matches.Add(app);
        }
        list.ReplaceItems(matches,initial??Picked);
        status.Text=list.Items.Count==0?"검색 결과가 없어요. 파일 탐색기로도 선택할 수 있어요.":$"프로그램 {list.Items.Count}개";
    }
}
