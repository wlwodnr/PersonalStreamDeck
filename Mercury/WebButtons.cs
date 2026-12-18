using System.Threading;
using Microsoft.Win32;
using System.Diagnostics;
using System.Net.Http;
using System.Text;
using System.Text.RegularExpressions;

static class WebButtons {
    internal record Browser(string Name,string Path);
    public static List<Browser> Installed(){
        var list=new List<Browser>{new("Windows 기본","")};
        foreach(var hive in new[]{Registry.CurrentUser,Registry.LocalMachine})
        foreach(var root in new[]{@"SOFTWARE\Clients\StartMenuInternet",@"SOFTWARE\WOW6432Node\Clients\StartMenuInternet"}){
            try{
                using var clients=hive.OpenSubKey(root);
                if(clients==null)continue;
                foreach(var name in clients.GetSubKeyNames()){
                    using var app=clients.OpenSubKey(name);
                    using var command=app?.OpenSubKey(@"shell\open\command");
                    if(command?.GetValue(null) is not string raw)continue;
                    int end=raw.IndexOf(".exe",StringComparison.OrdinalIgnoreCase);
                    if(end<0)continue;
                    string exe=raw[..(end+4)].Trim().Trim('"');
                    if(!Usable(exe)||Path.GetFileName(exe).Equals("iexplore.exe",StringComparison.OrdinalIgnoreCase)
                        ||list.Any(b=>string.Equals(b.Path,exe,StringComparison.OrdinalIgnoreCase)))continue;
                    list.Add(new(app?.GetValue(null) as string??name,exe));
                }
            }catch(Exception ex)when(ex is UnauthorizedAccessException or System.Security.SecurityException or IOException){}
        }
        return list;
    }
    public static bool Usable(string exe)=>Path.IsPathFullyQualified(exe)&&exe.EndsWith(".exe",StringComparison.OrdinalIgnoreCase)&&File.Exists(exe);
    public static ProcessStartInfo Launch(Tile t){
        if(t.Browser=="")return new(t.Target){UseShellExecute=true};
        var start=new ProcessStartInfo(t.Browser){UseShellExecute=false};
        start.ArgumentList.Add(t.Target);return start;
    }

    static readonly HttpClient client=new(new HttpClientHandler{AllowAutoRedirect=false,UseCookies=false}){
        DefaultRequestHeaders={{"User-Agent","MercuryDeck/1.0"}}
    };
    static async Task<byte[]> Read(HttpClient http,Uri uri,int limit,CancellationToken token){
        using var response=await http.GetAsync(uri,HttpCompletionOption.ResponseHeadersRead,token);
        response.EnsureSuccessStatusCode();
        using var stream=await response.Content.ReadAsStreamAsync(token);
        using var data=new MemoryStream();
        var chunk=new byte[16384];
        while(data.Length<limit){
            int n=await stream.ReadAsync(chunk.AsMemory(0,Math.Min(chunk.Length,limit-(int)data.Length)),token);
            if(n==0)break;
            data.Write(chunk,0,n);
        }
        return data.ToArray();
    }
    static IEnumerable<Uri> Links(Uri page,string html){
        foreach(Match tag in Regex.Matches(html,@"<link\b[^>]{1,4096}>",RegexOptions.IgnoreCase,TimeSpan.FromMilliseconds(300))){
            string Attr(string name)=>Regex.Match(tag.Value,@"\s"+name+"""\s*=\s*['"]?([^\s'">]+)""",RegexOptions.IgnoreCase).Groups[1].Value;
            if(!Attr("rel").Contains("icon",StringComparison.OrdinalIgnoreCase)&&
                !tag.Value.Contains("shortcut icon",StringComparison.OrdinalIgnoreCase))continue;
            if(Uri.TryCreate(page,System.Net.WebUtility.HtmlDecode(Attr("href")),out var icon)&&
                icon.Scheme==page.Scheme&&icon.Authority==page.Authority&&icon.UserInfo==""&&icon!=page&&
                !icon.AbsolutePath.EndsWith(".svg",StringComparison.OrdinalIgnoreCase))yield return icon;
        }
    }
    static Image Decode(MemoryStream input){
        if(PictureLoader.IsAvif(input.GetBuffer()))return PictureLoader.Decode(input.GetBuffer());
        if(input.Length>6&&BitConverter.ToUInt32(input.GetBuffer(),0)==65536){
            using var ico=new Icon(input,64,64);
            return ico.ToBitmap();
        }
        return Image.FromStream(input);
    }
    internal static string Png(byte[] bytes){
        using var input=new MemoryStream(bytes,0,bytes.Length,false,true);
        using var picture=Decode(input);
        if((long)picture.Width*picture.Height>16000000)throw new InvalidDataException();
        return Art.Thumbnail(picture,128,128,margin:2);
    }
    public static async Task<string> Fetch(string url,HttpClient? http=null){
        var page=new UriBuilder(url){Query="",Fragment="",UserName="",Password=""}.Uri;
        if(page.Scheme is not ("http" or "https"))throw new ArgumentException();
        http??=client;
        using var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(10));
        var icons=new List<Uri>{new(page,"/favicon.ico")};
        try{
            var html=Encoding.UTF8.GetString(await Read(http,page,384*1024,timeout.Token));
            icons.InsertRange(0,Links(page,html).Distinct().Take(4));
        }catch(Exception ex)when(ex is HttpRequestException or IOException or RegexMatchTimeoutException){}
        foreach(var icon in icons.Distinct()){
            try{
                byte[] bytes=await Read(http,icon,2*1024*1024,timeout.Token);
                return await Task.Run(()=>Png(bytes));
            }catch(Exception ex)when(ex is IOException or HttpRequestException or ArgumentException or OutOfMemoryException or InvalidDataException){}
        }
        throw new InvalidDataException();
    }
}

partial class Editor {
    readonly List<WebButtons.Browser> browsers=WebButtons.Installed();
    void ChooseBrowser(){
        if(key is not Tile tile)return;
        var menu=Theme.Menu();
        void Select(string path)=>EditTile(t=>t.Browser=path);
        foreach(var b in browsers){
            var choice=new ToolStripMenuItem(b.Name){Checked=b.Path==tile.Browser};
            choice.Click+=(_,_)=>Select(b.Path);menu.Items.Add(choice);
        }
        menu.Items.Add("다른 브라우저 선택…",null,(_,_)=>{
            using var file=new OpenFileDialog{Filter="브라우저 실행 파일|*.exe"};
            if(file.ShowDialog(this)==DialogResult.OK)Select(file.FileName);
        });
        menu.Closed+=(_,_)=>BeginInvoke(menu.Dispose);
        menu.Show(browserButton,0,browserButton.Height);
    }
    internal async void FetchIcon(){
        if(key is not Tile tile)return;
        var place=(display.Current,id);var url=tile.Target;var original=tile.Image;
        if(!Uri.TryCreate(url,UriKind.Absolute,out var uri)||uri.Scheme is not ("http" or "https")){
            Note("http:// 또는 https:// 주소를 입력하세요.",true);return;
        }
        fetchIcon.Enabled=false;fetchIcon.Text="불러오는 중…";
        bool Same()=>!IsDisposed&&place==(display.Current,id)&&key is {Action:2} now&&now.Target==url&&now.Image==original;
        try{
            var image=await WebButtons.Fetch(url);
            if(!Same())return;
            EditTile(t=>{
                t.Image=image;t.Icon=0;
                if(t.Style==2)t.Style=0;
                if(t.Name=="")t.Name=uri.Host;
            });
            Note("사이트 아이콘을 적용했어요.");
        }catch(Exception){
            if(Same())Note("사이트 아이콘을 가져오지 못했어요. 이미지 선택으로 직접 지정할 수 있어요.",true);
        }finally{if(!IsDisposed){fetchIcon.Text="아이콘 가져오기";fetchIcon.Enabled=true;}}
    }
}
