using System.Text.Json;
using System.Diagnostics;
using System.Runtime.InteropServices;

record Tile {
    public string Name {get;set;}="";
    public int Icon {get;set;}
    public string Image {get;set;}="";
    public string Fill {get;set;}="#35364A";
    public string Ink {get;set;}="#EDEDF3";
    public int Size {get;set;}=18;
    public int Radius {get;set;}=12;
    public int Style {get;set;}
    public int Action {get;set;}
    public string Browser {get;set;}="";
    public string Target {get;set;}="";
    public string AppName {get;set;}="";
    public Keys Shortcut {get;set;}
    public bool Win {get;set;}
    // Replaced as a whole when edited, so copies of a tile can share it.
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public Step[]? Steps {get;set;}
    // Kept from an older, smaller grid. Not on screen until the user brings it back.
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool Stored {get;set;}
    public bool Valid=>Icon>=0&&Icon<Labels.Length&&Action is >=0 and <=5&&(Steps==null||Steps.Length<=Step.Most&&Steps.All(s=>s is {Valid:true}))&&Style is >=0 and <=2&&Size is >=12 and <=28&&Radius is >=0 and <=36;
    public bool Empty => Name=="" && Icon==0 && Image=="" && Action==0;
    public static readonly string[] Labels="없음 브라우저 탐색기 터미널 캡처 채팅 게임 마이크 잠금 메모 계산기 설정 녹화 복사 붙여넣기 실행취소 저장 메일 달력 사진 검색 밝기 음소거 타이머 전원 음악 재생 정지 즐겨찾기 홈 다운로드 추가 편집 삭제".Split();
    public static readonly int[] Glyphs={0,0xE774,0xE8B7,0xE756,0xE722,0xE8BD,0xE7FC,0xE720,0xE72E,0xE70B,0xE8EF,0xE713,0xE7C8,0xE8C8,0xE77F,0xE7A7,0xE74E,0xE715,0xE787,0xEB9F,0xE721,0xE706,0xE74F,0xE916,0xE7E8,0xE8D6,0xE768,0xE71A,0xE734,0xE80F,0xE896,0xE710,0xE70F,0xE74D};
}

class Profile {
    public const int Capacity=24;
    static Tile Starter(int n)=>new(){Icon=n+1,Name=Tile.Labels[n+1]};
    public Profile():this(16){}
    public Profile(int count)=>Tiles=Enumerable.Range(0,Capacity).Select(n=>n<count?Starter(n):new Tile()).ToArray();
    public Tile[] Tiles {get;set;}
    public int[] Cells {get;set;}=Enumerable.Repeat(-1,Capacity).ToArray();
    // Items that are not pinned. An entry replaces the shared item with the same ID in this profile only.
    public Dictionary<int,Part> Own {get;set;}=new();
    internal bool Check()=>Tiles is {Length:Capacity}&&Tiles.All(t=>t is {Valid:true})&&
        Cells is {Length:Capacity}&&Cells.All(n=>n is >=-1 and <54)&&(Columns is null or (>=2 and <=6))&&(Rows is null or (>=2 and <=4));

    // Older files limited the visible buttons to Columns x Rows. Read them once and never write them again.
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public int? Columns {get;set;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public int? Rows {get;set;}
    internal void Migrate(){
        if(Columns is int c&&Rows is int r)
            for(int n=c*r;n<Capacity;n++){
                if(Tiles[n]==Starter(n))Tiles[n]=new Tile();
                else if(!Tiles[n].Empty)Tiles[n].Stored=true;
            }
        Columns=Rows=null;
    }
}

class Deck {
    [System.Text.Json.Serialization.JsonPropertyName("Layout")]
    public Part[] StoredLayout {
        get=>Layout.Take(Math.Max(PanelLayout.Extra,Array.FindLastIndex(Layout,p=>p!=null&&!p.Hidden)+1)).ToArray();
        set=>Layout=value;
    }
    [System.Text.Json.Serialization.JsonIgnore]
    public Part[] Layout {get;set;}=[..PanelLayout.Defaults];
    public static readonly string[] Names={"기본","게임","작업"};
    // Apps that bring up a profile while they are in front.
    public AppRule[] Apps {get;set;}=[];
    public bool Follow {get;set;}=true;
    public Profile[] Profiles {get;set;}={new(),new(),new(20)};
    static readonly JsonSerializerOptions json=new(){WriteIndented=true,IgnoreReadOnlyProperties=true};
    public string Encode()=>JsonSerializer.Serialize(this,json);
    public static Deck Decode(string data){
        var d=JsonSerializer.Deserialize<Deck>(data,json)??throw new InvalidDataException();
        if(d.Profiles is not {Length:3}||d.Profiles.Any(p=>p?.Check()!=true))
            throw new InvalidDataException("잘못된 버튼 설정입니다.");
        if(d.Apps==null||d.Apps.Length>AppRule.Most||d.Apps.Any(r=>r is not {Valid:true}))throw new InvalidDataException("잘못된 앱별 프로필 설정입니다.");
        foreach(var p in d.Profiles){
            if(d.style<1)foreach(var t in p.Tiles)Restyle(t);
            p.Migrate();
            if(p.Own==null||p.Own.Any(e=>!PanelLayout.Optional(e.Key)||e.Value==null))throw new InvalidDataException("화면 배치를 확인하세요.");
        }
        // Keep the retired navigation slot reserved so existing widget IDs stay stable.
        if(d.Layout is {Length:>=PanelLayout.Extra})d.Layout[PanelLayout.Reserved]=PanelLayout.Defaults[PanelLayout.Reserved];
        if(d.Layout is {Length:8 or 9}&&d.Layout.All(p=>p!=null))d.Layout=PanelLayout.Align(d.Layout);
        if(d.Layout is {Length:>=PanelLayout.Extra and <PanelLayout.Buttons})d.Layout=[..d.Layout,..PanelLayout.Defaults[d.Layout.Length..]];
        if(d.Layout==null||PanelLayout.Error(d.Layout)!=null)throw new InvalidDataException("화면 배치를 확인하세요.");
        if(d.Profiles.Any(p=>p.Own.Count>0&&PanelLayout.Error(PanelLayout.Compose(d.Layout,p))!=null))throw new InvalidDataException("화면 배치를 확인하세요.");
        if(d.style<1){
            d.Layout=d.Layout.Select(Restyle).ToArray();
            foreach(var p in d.Profiles)foreach(var (n,part) in p.Own.ToArray())p.Own[n]=Restyle(part,n);
        }
        return d;
    }
    // Style 1 moved the defaults to the Mercury palette. Colors and corners the user picked stay as they are.
    int style;
    public int Style {get=>1;set=>style=value;}
    static void Restyle(Tile t){
        if(t.Fill=="#403954")t.Fill="#35364A";
        if(t.Ink=="#F4F1FF")t.Ink="#EDEDF3";
    }
    static Part Restyle(Part p,int id){
        if(p.Interaction is Tile tile){tile=tile with{};Restyle(tile);p=p with{Interaction=tile};}
        var now=PanelLayout.Defaults[id];
        string fill=id switch{0=>"#34264E",1 or 2=>"#2C283F",12=>"#302438",13=>"#1D3035",_=>"#222231"};
        string accent=id switch{1=>"#685997",4=>"#72D6C1",5=>"#8EAEFF",12=>"#FF9DAD",13=>"#83E3C8",_=>"#BDA3FC"};
        int radius=id switch{0 or 1 or 2=>18,7=>28,_=>16};
        return p with{Fill=p.Fill==fill?now.Fill:p.Fill,Accent=p.Accent==accent?now.Accent:p.Accent,Radius=p.Radius==radius?now.Radius:p.Radius};
    }
    public static string Folder=Path.Combine(AppContext.BaseDirectory,"Data");
    public static string FileName=>Path.Combine(Folder,"buttons.json");
    public void Save(){
        Directory.CreateDirectory(Folder);
        var tmp=FileName+".tmp";
        File.WriteAllText(tmp,Encode());
        if(File.Exists(FileName))File.Replace(tmp,FileName,FileName+".bak");
        else File.Move(tmp,FileName);
    }
}

static class Actions {
    [DllImport("user32.dll")] static extern short GetKeyState(int key);
    internal static bool WindowsKeyDown()=>GetKeyState((int)Keys.LWin)<0||GetKeyState((int)Keys.RWin)<0;
    internal static string ShortcutText(Tile t){
        var text=t.Shortcut==Keys.None?"":new KeysConverter().ConvertToString(t.Shortcut);
        return (t.Win?"Win + ":"")+text;
    }
    // INPUT contains a union sized for MOUSEINPUT even when sending keyboard events.
    [StructLayout(LayoutKind.Sequential)]
    struct MouseData {public int X,Y;public uint Data,Flags,Time;public UIntPtr Extra;}
    [StructLayout(LayoutKind.Sequential)]
    internal struct KeyData {public ushort Code,Scan;public uint Flags,Time;public UIntPtr Extra;}
    [StructLayout(LayoutKind.Explicit)]
    internal struct Payload {
        [FieldOffset(0)] MouseData mouse;
        [FieldOffset(0)] public KeyData Key;
    }
    [StructLayout(LayoutKind.Sequential)]
    internal struct Input {public uint Type;public Payload Data;}
    [DllImport("user32.dll",SetLastError=true)]
    static extern uint SendInput(uint count,Input[] inputs,int size);
    internal static Input[] BuildShortcut(Tile t){
        var keys=new List<Keys>();
        if(t.Win)keys.Add(Keys.LWin);
        if(t.Shortcut.HasFlag(Keys.Control))keys.Add(Keys.ControlKey);
        if(t.Shortcut.HasFlag(Keys.Alt))keys.Add(Keys.Menu);
        if(t.Shortcut.HasFlag(Keys.Shift))keys.Add(Keys.ShiftKey);
        keys.Add(t.Shortcut&Keys.KeyCode);
        static Input Event(Keys k,bool up){
            bool extended=k is Keys.LWin or Keys.RWin or Keys.Insert or Keys.Delete or Keys.Home or Keys.End
                or Keys.PageUp or Keys.PageDown or Keys.Left or Keys.Right or Keys.Up or Keys.Down
                or Keys.MediaPreviousTrack or Keys.MediaPlayPause or Keys.MediaNextTrack;
            return new Input{Type=1,Data=new Payload{Key=new KeyData{Code=(ushort)k,Flags=(extended?1u:0u)|(up?2u:0u)}}};
        }
        return keys.Select(k=>Event(k,false)).Concat(keys.AsEnumerable().Reverse().Select(k=>Event(k,true))).ToArray();
    }
    internal const int TextLimit=2000;
    // Characters are sent as they are, so the keyboard layout and the Korean input mode do not matter.
    internal static Input[] BuildText(string text){
        var list=new List<Input>();
        void Press(ushort code,ushort scan,uint flags){
            foreach(uint up in new[]{0u,2u})list.Add(new Input{Type=1,Data=new Payload{Key=new KeyData{Code=code,Scan=scan,Flags=flags|up}}});
        }
        foreach(char c in text)switch(c){
            case '\r':break;
            case '\n':Press((ushort)Keys.Enter,0,0);break;
            case '\t':Press((ushort)Keys.Tab,0,0);break;
            default:Press(0,c,4);break;
        }
        return list.ToArray();
    }
    public static string? Validate(Tile t){
        switch(t.Action){
            case 1 when AppCatalog.IsApp(t.Target) && t.Target.Length>AppCatalog.Prefix.Length:return null;
            case 1 when t.Target=="":return "설치 앱 선택 또는 파일 탐색기에서 실행할 프로그램을 고르세요.";
            case 1 when !Path.IsPathFullyQualified(t.Target)|| !(File.Exists(t.Target)||Directory.Exists(t.Target)):return "파일 또는 폴더 경로를 확인해 주세요.";
            case 2 when !Uri.TryCreate(t.Target,UriKind.Absolute,out var u)|| u.Scheme is not ("http" or "https"): return "http:// 또는 https:// 주소를 입력하세요.";
            case 2 when t.Browser!=""&&!WebButtons.Usable(t.Browser):return "브라우저 경로를 다시 선택하세요.";
            case 3 when (t.Shortcut & Keys.KeyCode)==Keys.None:return "단축키를 지정하세요.";
            case 4 when t.Target.Length==0:return "입력할 텍스트를 적어 주세요.";
            case 4 when t.Target.Length>TextLimit:return $"텍스트는 {TextLimit:N0}자까지 넣을 수 있어요.";
            case 5 when t.Steps is not {Length:>0}:return "동작 편집을 눌러 실행할 동작을 추가하세요.";
            case 5:
                for(int i=0;i<t.Steps.Length;i++)if(Validate(t.Steps[i].Tile) is string error)return $"{i+1}번째 동작 · {error}";
                break;
        }
        return null;
    }
    public static string Run(Tile t)=>Try(t)??t.Name;
    // Returns what went wrong, or null. Buttons with several steps go through StepRunner instead.
    internal static string? Try(Tile t){
        var error=Validate(t);
        if(error!=null)return error;
        if(t.Action is 0 or 5)return "동작 미지정";
        if(t.Action==1 && AppCatalog.IsApp(t.Target)){
            AppCatalog.Read(t.Target[AppCatalog.Prefix.Length..]);
        }else if(t.Action==2){
            Process.Start(WebButtons.Launch(t))?.Dispose();
        }else if(t.Action is 3 or 4){
            var inputs=t.Action==3?BuildShortcut(t):BuildText(t.Target);
            if(SendInput((uint)inputs.Length,inputs,Marshal.SizeOf<Input>())!=inputs.Length)
                return "입력을 전달하지 못했어요. 대상 창의 권한을 확인하세요.";
        }else Process.Start(new ProcessStartInfo(t.Target){UseShellExecute=true})?.Dispose();
        return null;
    }
}
