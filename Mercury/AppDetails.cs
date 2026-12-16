using System.Diagnostics;

sealed class AppDetails:Panel {
    readonly PictureBox icon=new(){SizeMode=PictureBoxSizeMode.Zoom};
    readonly Label title,kind,locationTitle,info;
    readonly RichTextBox location,metadata;
    readonly Pill copy,open;
    readonly AppList list;
    InstalledApp? shown;
    string directory="";
    public string DisplayedPath=>location.Text;
    public AppDetails(AppList source){
        list=source;
        BackColor=Art.Panel;
        Size=new(540,560);
        void Add(Control c,int x,int y,int w,int h,bool stretch=true){
            c.SetBounds(x,y,w,h);
            if(stretch)c.Anchor=AnchorStyles.Top|AnchorStyles.Left|AnchorStyles.Right;
            Controls.Add(c);
        }
        Label Caption(string s,int x,int y,int w,int h,int size=15){
            var label=new Label{Text=s,UseMnemonic=false,AutoEllipsis=true,ForeColor=Art.Soft,Font=new Font("Malgun Gothic",size,GraphicsUnit.Pixel),TextAlign=ContentAlignment.MiddleLeft};
            Add(label,x,y,w,h);return label;
        }
        RichTextBox Value(int y,int height){
            var t=new RichTextBox{ReadOnly=true,Multiline=true,WordWrap=true,DetectUrls=false,ScrollBars=RichTextBoxScrollBars.Vertical,
                BackColor=Art.Panel,ForeColor=Art.Ink,BorderStyle=BorderStyle.None,Font=new Font("Segoe UI",17,GraphicsUnit.Pixel)};
            Add(t,24,y,492,height);return t;
        }
        Add(icon,24,28,48,48,false);
        title=Caption("",88,14,428,48,21);title.ForeColor=Art.Ink;
        kind=Caption("",88,60,428,24);
        locationTitle=Caption("",24,110,492,26);
        location=Value(143,90);
        copy=new Pill{Text="경로 복사"};open=new Pill{Text="폴더 열기"};
        Add(copy,24,242,124,40,false);Add(open,158,242,124,40,false);
        info=Caption("프로그램 정보",24,309,492,26);
        metadata=Value(342,194);metadata.Anchor|=AnchorStyles.Bottom;
        copy.Click+=(_,_)=>{
            try{Clipboard.SetText(location.Text);copy.Text="복사 완료";}
            catch(System.Runtime.InteropServices.ExternalException){MessageBox.Show(this,"클립보드를 사용 중이에요. 잠시 후 다시 시도하세요.");}
        };
        open.Click+=(_,_)=>{
            try{
                if(!Directory.Exists(directory))throw new DirectoryNotFoundException("폴더에 접근할 수 없어요.");
                Process.Start(new ProcessStartInfo(directory){UseShellExecute=true})?.Dispose();
            }catch(Exception ex){MessageBox.Show(this,ex.Message,"폴더 열기");}
        };
        list.IconReady+=()=>icon.Image=list.CurrentIcon;
        list.SelectedIndexChanged+=(_,_)=>ShowApp();
        ShowApp();
    }
    public void ShowApp(){
        shown=list.SelectedItem as InstalledApp;
        icon.Image=list.CurrentIcon;
        title.Text=shown?.Title??"프로그램을 선택하세요";
        kind.Text=locationTitle.Text=location.Text=metadata.Text=directory="";
        copy.Enabled=open.Enabled=info.Visible=false;
        copy.Text="경로 복사";
        if(shown is not InstalledApp app)return;
        bool package=app.Package.Length!=0;
        string path=app.Path.Length!=0?app.Path:app.Package;
        bool local=Path.IsPathFullyQualified(path)&&!path.StartsWith(@"\\");
        kind.Text=app.Removal?"제거 도구":package?"Windows 패키지 앱":local?"데스크톱 프로그램":path.Contains("://")?"웹 바로 가기":"Windows 등록 항목";
        locationTitle.Text=path==""?"앱 식별자 · 파일 경로 미제공":app.Path==""?"패키지 설치 폴더":local?"실행 대상 경로":"실행 대상";
        if(path=="")copy.Text="식별자 복사";
        location.Text=path==""?app.Id:path;
        copy.Enabled=true;
        if(local){
            directory=Directory.Exists(path)?path:Path.GetDirectoryName(path)??"";
            open.Enabled=Directory.Exists(directory);
        }
        var lines=new List<string>();
        if(local && !package){
            lines.Add("파일명   "+Path.GetFileName(path));
            if(Path.GetExtension(path).Equals(".exe",StringComparison.OrdinalIgnoreCase)){
                try{
                    var v=FileVersionInfo.GetVersionInfo(path);
                    if(!string.IsNullOrWhiteSpace(v.FileDescription))lines.Add("설명   "+v.FileDescription);
                    if(!string.IsNullOrWhiteSpace(v.CompanyName))lines.Add("회사   "+v.CompanyName);
                    if(!string.IsNullOrWhiteSpace(v.FileVersion))lines.Add("파일 버전   "+v.FileVersion);
                }catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or System.ComponentModel.Win32Exception){}
            }
        }
        if(package)lines.Add("앱 식별자   "+app.Id);
        if(lines.Count==0)lines.Add("이름   "+app.Name);
        info.Visible=true;
        metadata.Text=string.Join(Environment.NewLine,lines);
    }
}
