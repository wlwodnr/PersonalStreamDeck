using System.Text.Json;
using System.Diagnostics;
using System.Runtime.InteropServices;

record Tile {
    public string Name {get;set;}="";
    public int Icon {get;set;}
    public string Image {get;set;}="";
    public string Fill {get;set;}="#403954";
    public string Ink {get;set;}="#F4F1FF";
    public int Size {get;set;}=18;
    public int Radius {get;set;}=12;
    public int Style {get;set;}
    public int Span {get;set;}
    public int Action {get;set;}
    public string Target {get;set;}="";
    public string AppName {get;set;}="";
    public Keys Shortcut {get;set;}
    public bool Empty => Name=="" && Icon==0 && Image=="" && Action==0;
    public static readonly string[] Labels="없음 브라우저 탐색기 터미널 캡처 채팅 게임 마이크 잠금 메모 계산기 설정 녹화 복사 붙여넣기 실행취소 저장 메일 달력 사진 검색 밝기 음소거 타이머 전원 음악 재생 정지 즐겨찾기 홈 다운로드 추가 편집 삭제".Split();
    public static readonly int[] Glyphs={0,0xE774,0xE8B7,0xE756,0xE722,0xE8BD,0xE7FC,0xE720,0xE72E,0xE70B,0xE8EF,0xE713,0xE7C8,0xE8C8,0xE77F,0xE7A7,0xE74E,0xE715,0xE787,0xEB9F,0xE721,0xE706,0xE74F,0xE916,0xE7E8,0xE8D6,0xE768,0xE71A,0xE734,0xE80F,0xE896,0xE710,0xE70F,0xE74D};
}

record Slot(int Index,Rectangle Rect);
class Profile {
    public int Columns {get;set;}=4;
    public int Rows {get;set;}=4;
    public Tile[] Tiles {get;set;}=Enumerable.Range(1,24).Select(i=>new Tile{Icon=i,Name=Tile.Labels[i]}).ToArray();

    // Every cell has a stable slot. Covered keys follow the grid onto extra pages.
    public List<List<Slot>> Pages(){
        var result=new List<List<Slot>>();
        var remaining=Enumerable.Range(0,Tiles.Length).ToList();
        double dx=672.0/Columns,dy=380.0/Rows;
        while(remaining.Count>0){
            var slots=new List<Slot>();
            var occupied=new bool[Columns*Rows];
            var next=new List<int>();
            for(int k=0;k<remaining.Count;k++){
                int id=remaining[k];
                if(k>=occupied.Length || occupied[k]){next.Add(id);continue;}
                int c=k%Columns,r=k/Columns;
                int span=Tiles[id].Span;
                int w=(span&1)>0 && c+1<Columns && !occupied[k+1]?2:1;
                int h=(span&2)>0 && r+1<Rows?2:1;
                for(int y=0;y<h;y++)for(int x=0;x<w;x++) occupied[k+y*Columns+x]=true;
                slots.Add(new(id,Rectangle.FromLTRB((int)Math.Round(c*dx),(int)Math.Round(r*dy),
                    (int)Math.Round((c+w)*dx)-12,(int)Math.Round((r+h)*dy)-12)));
            }
            result.Add(slots);
            remaining=next;
        }
        return result;
    }
}

class Deck {
    public static readonly string[] Names={"기본","게임","작업"};
    public Profile[] Profiles {get;set;}={new(),new(),new(){Columns=5}};
    static readonly JsonSerializerOptions json=new(){WriteIndented=true,IgnoreReadOnlyProperties=true};
    public string Encode()=>JsonSerializer.Serialize(this,json);
    public static Deck Decode(string data){
        var d=JsonSerializer.Deserialize<Deck>(data,json)??throw new InvalidDataException();
        if(d.Profiles.Length!=3 || d.Profiles.Any(p=>p.Columns is <2 or >6 || p.Rows is <2 or >4 || p.Tiles.Length!=24 ||
            p.Tiles.Any(t=>t==null || t.Icon<0 || t.Icon>=Tile.Labels.Length || t.Action is <0 or >3 || t.Span is <0 or >3 || t.Style is <0 or >2 || t.Size is <12 or >28 || t.Radius is <0 or >36)))
            throw new InvalidDataException("잘못된 버튼 설정입니다.");
        return d;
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
    [DllImport("user32.dll")] static extern void keybd_event(byte key,byte scan,uint flags,UIntPtr extra);
    public static string? Validate(Tile t){
        switch(t.Action){
            case 1 when AppCatalog.IsApp(t.Target) && t.Target.Length>AppCatalog.Prefix.Length:return null;
            case 1 when t.Target=="":return "설치 앱 선택 또는 파일 탐색기에서 실행할 프로그램을 고르세요.";
            case 1 when !Path.IsPathFullyQualified(t.Target)|| !(File.Exists(t.Target)||Directory.Exists(t.Target)):return "파일 또는 폴더 경로를 확인해 주세요.";
            case 2 when !Uri.TryCreate(t.Target,UriKind.Absolute,out var u)|| u.Scheme is not ("http" or "https"): return "http:// 또는 https:// 주소를 입력하세요.";
            case 3 when (t.Shortcut & Keys.KeyCode)==Keys.None:return "단축키를 지정하세요.";
        }
        return null;
    }
    public static string Run(Tile t){
        var error=Validate(t);
        if(error!=null)return error;
        if(t.Action==0)return "동작 미지정";
        if(t.Action==1 && AppCatalog.IsApp(t.Target)){
            AppCatalog.Read(t.Target[AppCatalog.Prefix.Length..]);
        }else if(t.Action==3){
            var keys=new List<byte>();
            if(t.Shortcut.HasFlag(Keys.Control))keys.Add(17);
            if(t.Shortcut.HasFlag(Keys.Alt))keys.Add(18);
            if(t.Shortcut.HasFlag(Keys.Shift))keys.Add(16);
            keys.Add((byte)(t.Shortcut&Keys.KeyCode));
            foreach(byte k in keys)keybd_event(k,0,0,0);
            keys.Reverse();
            foreach(byte k in keys)keybd_event(k,0,2,0);
        }else Process.Start(new ProcessStartInfo(t.Target){UseShellExecute=true})?.Dispose();
        return t.Name;
    }
}
