// The right-hand panel: settings of the selected widget or button.
partial class Editor {
    Pill adjust=null!,picker=null!,visible=null!,picture=null!,design=null!,fill=null!,ink=null!,accent=null!;
    Pill tileFill=null!,tileInk=null!,paste=null!,installed=null!,browse=null!,folder=null!,browserButton=null!,fetchIcon=null!,clipboard=null!;
    Panel widgetBox=null!,buttonBox=null!,timerBox=null!;
    TextBox caption=null!,target=null!,message=null!;
    Pill editSteps=null!;
    Label stepList=null!;
    Toggle plain=null!,winKey=null!,pin=null!;
    Dropdown icons=null!,style=null!,action=null!;
    Stepper tileSize=null!,tileRadius=null!;
    readonly Stepper[] fields=new Stepper[8];

    void BuildInspector(Panel side){
        pin=Put(side,new Toggle{Text="모든 프로필에 고정"},16,8,238,32);
        pin.CheckedChanged+=(_,_)=>{if(!loading)TogglePin(id);};
        picker=Btn(side,"",16,44,238,OpenChoices);
        visible=Btn(side,"",16,85,238,()=>ToggleWidget(id));
        Lab(side,"시작 열",16,126,116,24,14,true);Lab(side,"시작 행",138,126,116,24,14,true);
        fields[0]=Number(side,16,150,1,9,n=>Place(item.Area with{X=PanelLayout.Left+(n-1)*PanelLayout.W}));
        fields[1]=Number(side,138,150,1,6,n=>Place(item.Area with{Y=PanelLayout.Top+(n-1)*PanelLayout.H}));
        Lab(side,"이름",16,192,42,29,14,true);
        caption=Input(side,60,193,190);caption.MaxLength=32;
        caption.TextChanged+=(_,_)=>{
            if(loading)return;
            if(key!=null)EditTile(t=>t.Name=caption.Text,caption);
            else UpdatePart(item with{Caption=caption.Text},caption);
        };

        widgetBox=Put(side,new Panel{BackColor=Art.Panel},0,230,270,432);
        Lab(widgetBox,"너비 (칸)",16,2,116,24,14,true);Lab(widgetBox,"높이 (칸)",138,2,116,24,14,true);
        fields[2]=Number(widgetBox,16,26,1,9,n=>Place(item.Area with{Width=n*PanelLayout.W}));
        fields[3]=Number(widgetBox,138,26,1,6,n=>Place(item.Area with{Height=n*PanelLayout.H}));
        fill=Btn(widgetBox,"배경",16,72,112,()=>PickColor(item.Background,hex=>UpdatePart(item with{Fill=hex,Plain=id==0})));
        ink=Btn(widgetBox,"글자",138,72,112,()=>PickColor(item.Text,hex=>UpdatePart(item with{Ink=hex})));
        accent=Btn(widgetBox,"강조색",16,118,112,()=>PickColor(item.Highlight,hex=>UpdatePart(item with{Accent=hex})));
        picture=Btn(widgetBox,"",16,118,112,()=>ChoosePhoto(picture,0,picture.Height));
        design=Btn(widgetBox,"",138,118,112,()=>UpdatePart(item with{Design=(item.Design+1)%3}));
        plain=Put(widgetBox,new Toggle(),16,162,238,32);
        plain.CheckedChanged+=(_,_)=>{if(!loading)UpdatePart(item with{Plain=plain.Checked});};
        Lab(widgetBox,"모서리 반경",16,200,116,24,14,true);Lab(widgetBox,"글자 크기 (%)",138,200,116,24,14,true);
        fields[4]=Number(widgetBox,16,224,0,48,n=>UpdatePart(item with{Radius=n}));
        fields[5]=Number(widgetBox,138,224,75,115,n=>UpdatePart(item with{FontPercent=n}));
        Btn(widgetBox,"선택 항목 초기화",16,274,234,()=>{
            var d=PanelLayout.Defaults[id];
            UpdatePart(PanelLayout.Repeatable(id)?d with{Hidden=false,Area=item.Area}:d);
        });

        adjust=Btn(widgetBox,"위치 · 회전 조절",16,322,234,AdjustPhoto);
        timerBox=Put(widgetBox,new Panel{BackColor=Art.Panel},0,322,270,64);
        Lab(timerBox,"집중 (분)",16,0,116,24,14,true);Lab(timerBox,"휴식 (분)",138,0,116,24,14,true);
        fields[6]=Number(timerBox,16,24,1,180,n=>UpdatePart(item with{Work=n}));
        fields[7]=Number(timerBox,138,24,1,60,n=>UpdatePart(item with{Rest=n}));

        buttonBox=Put(side,new Panel{BackColor=Art.Panel},0,230,270,432);
        icons=List(buttonBox,16,4,112,Tile.Labels,i=>EditTile(t=>{t.Icon=i;t.Image="";}),Tile.Glyphs);
        icons.Override=()=>key is {Image:not ""}?"이미지":null;
        Btn(buttonBox,"이미지 선택",138,0,112,ImportIcon);
        style=List(buttonBox,16,46,234,["아이콘 + 이름","아이콘만","이름만"],i=>EditTile(t=>t.Style=i));
        tileFill=Btn(buttonBox,"배경",16,84,112,()=>PickColor(Art.C(key!.Fill),hex=>EditTile(t=>t.Fill=hex)));
        tileInk=Btn(buttonBox,"글자",138,84,112,()=>PickColor(Art.C(key!.Ink),hex=>EditTile(t=>t.Ink=hex)));
        Lab(buttonBox,"모서리 반경",16,124,116,24,14,true);Lab(buttonBox,"글자 크기",138,124,116,24,14,true);
        tileRadius=Number(buttonBox,16,148,0,36,n=>EditTile(t=>t.Radius=n));
        tileSize=Number(buttonBox,138,148,12,28,n=>EditTile(t=>t.Size=n));
        Lab(buttonBox,"실행 동작",16,186,238,24,14,true);
        action=List(buttonBox,16,210,234,["동작 없음","프로그램 · 파일 · 폴더","웹사이트","단축키","텍스트 입력","여러 동작"],i=>EditTile(t=>{
            if(i==t.Action)return;
            // The old action becomes the first step.
            t.Steps=i!=5?null:t.Action is >=1 and <=4&&Actions.Validate(t)==null?[Step.From(t)]:[];
            t.Action=i;t.Browser=t.Target=t.AppName="";t.Shortcut=Keys.None;t.Win=false;
        }));
        target=Input(buttonBox,16,250,234);
        target.TextChanged+=(_,_)=>{
            if(!loading&&key is {Action:not 3})EditTile(t=>{t.Target=target.Text.Trim().Trim('"');t.AppName="";},target);
        };
        target.KeyDown+=(_,e)=>{
            if(key is not {Action:3})return;
            e.SuppressKeyPress=true;
            if(e.KeyCode is Keys.ControlKey or Keys.ShiftKey or Keys.Menu or Keys.LWin or Keys.RWin)return;
            bool win=winKey.Checked||Actions.WindowsKeyDown();
            EditTile(t=>{t.Shortcut=e.KeyData;t.Win=win;});
        };
        installed=Btn(buttonBox,"설치 앱 선택",16,288,234,PickApp);
        browse=Btn(buttonBox,"파일 탐색기",16,332,134,()=>Browse(false));
        folder=Btn(buttonBox,"폴더",160,332,90,()=>Browse(true));
        browserButton=Btn(buttonBox,"",16,288,234,ChooseBrowser);
        fetchIcon=Btn(buttonBox,"아이콘 가져오기",16,332,234,FetchIcon);
        winKey=Put(buttonBox,new Toggle{Text="Win 키 포함"},16,288,234,38);
        winKey.CheckedChanged+=(_,_)=>{if(!loading)EditTile(t=>t.Win=winKey.Checked);};
        clipboard=Btn(buttonBox,"클립보드  Win + V",16,332,234,()=>EditTile(t=>{t.Win=true;t.Shortcut=Keys.V;}));
        message=Put(buttonBox,new TextField(true),16,250,234,122).Box;message.MaxLength=Actions.TextLimit;
        message.TextChanged+=(_,_)=>{if(!loading&&key is {Action:4})EditTile(t=>t.Target=message.Text,message);};
        editSteps=Btn(buttonBox,"",16,250,234,EditSteps);
        stepList=Lab(buttonBox,"",16,294,234,84,14,true);stepList.TextAlign=ContentAlignment.TopLeft;stepList.UseMnemonic=false;
        Btn(buttonBox,"버튼 복사",16,384,112,()=>{
            copied=key! with{};RefreshPreview();Note("복사했어요. 다른 버튼에 붙여넣거나 위젯 목록의 프로필 버튼 ＋로 추가하세요.");
        });
        paste=Btn(buttonBox,"붙여넣기",138,384,112,()=>{if(copied!=null)UpdatePart(item with{Interaction=copied with{}});});
    }
    void RefreshPreview(Control? editing=null){
        loading=true;
        try{SyncSelection(editing);}finally{loading=false;}
    }
    void SyncSelection(Control? editing){
        if(item.Hidden&&(id>=PanelLayout.Buttons||PanelLayout.Repeatable(id)))id=Array.FindIndex(Parts,p=>!p.Hidden);
        var tile=key;
        bool button=tile!=null,frame=PanelLayout.Repeatable(id)&&!button;
        pin.Checked=display.Pinned(id);pin.Enabled=!item.Hidden&&(id>=PanelLayout.Buttons||PanelLayout.Optional(id));
        widgetBox.Visible=!button;buttonBox.Visible=button;
        void Show(TextBox box,string text){if(!ReferenceEquals(box,editing)&&box.Text!=text)box.Text=text;}
        caption.PlaceholderText=button?"버튼 이름":"편집용 이름";
        Show(caption,tile?.Name??item.Caption);
        string label=display.PartName(id,Parts);
        picker.Text=(label.Length>11?label[..10]+"…":label)+"   "+PanelLayout.Span(item.Area)+"   ▾";
        visible.Visible=button||PanelLayout.Optional(id);
        visible.Text=button?"버튼 삭제":item.Hidden?"위젯 추가":"위젯 삭제";
        var r=item.Area;
        void Field(int i,int value,int low,int high){
            var c=fields[i];
            high=Math.Max(low,high);
            c.Minimum=low;c.Maximum=high;
            c.Value=Math.Clamp(value,low,high);
        }
        int x=(r.X-PanelLayout.Left)/PanelLayout.W,y=(r.Y-PanelLayout.Top)/PanelLayout.H;
        // Start positions are one-based. A one-cell widget may start in column 9 or row 6.
        Field(0,x+1,1,PanelLayout.Cols-r.Width/PanelLayout.W+1);
        Field(1,y+1,1,PanelLayout.Rows-r.Height/PanelLayout.H+1);
        if(tile!=null){
            icons.SelectedIndex=tile.Icon;icons.Invalidate();style.SelectedIndex=tile.Style;action.SelectedIndex=tile.Action;
            tileSize.Value=tile.Size;tileRadius.Value=tile.Radius;
            tileFill.Swatch=Art.C(tile.Fill);tileInk.Swatch=Art.C(tile.Ink);tileFill.Invalidate();tileInk.Invalidate();
            target.Parent!.Visible=tile.Action is >=1 and <=3;
            message.Parent!.Visible=tile.Action==4;Show(message,tile.Action==4?tile.Target:"");
            editSteps.Visible=stepList.Visible=tile.Action==5;
            var steps=tile.Steps??[];
            editSteps.Text=steps.Length==0?"동작 편집":$"동작 편집  ·  {steps.Length}개";
            stepList.Text=string.Join("\n",steps.Take(steps.Length>4?3:4).Select((s,i)=>$"{i+1}. {(s.Title.Length>18?s.Title[..17]+"…":s.Title)}"))+(steps.Length>4?$"\n외 {steps.Length-3}개":"");
            target.ReadOnly=tile.Action==3;
            target.PlaceholderText=tile.Action switch{3=>"여기를 누르고 단축키 입력",2=>"https://",_=>"선택하거나 경로 붙여넣기"};
            Show(target,tile.Action==3?Actions.ShortcutText(tile):tile.AppName!=""?tile.AppName:tile.Target);
            installed.Visible=browse.Visible=folder.Visible=tile.Action==1;
            browserButton.Visible=fetchIcon.Visible=tile.Action==2;
            browserButton.Text=(browsers.Find(b=>b.Path==tile.Browser)?.Name??Path.GetFileNameWithoutExtension(tile.Browser))+"  ▾";
            winKey.Visible=clipboard.Visible=tile.Action==3;winKey.Checked=tile.Win;
            paste.Enabled=copied!=null;
        }else{
            var min=PanelLayout.Min[id];
            Field(2,r.Width/PanelLayout.W,min.Width/PanelLayout.W,PanelLayout.Cols-x);
            Field(3,r.Height/PanelLayout.H,min.Height/PanelLayout.H,PanelLayout.Rows-y);
            Field(4,item.Radius,0,48);Field(5,item.FontPercent,75,115);
            timerBox.Visible=id==PanelLayout.Focus;Field(6,item.Work,1,180);Field(7,item.Rest,1,60);
            picture.Visible=id==0||frame;picture.Text=frame?"사진 · 영상 ▾":"사진 선택";
            adjust.Visible=frame||ClockPhoto;
            accent.Visible=!picture.Visible;
            design.Visible=PanelLayout.Optional(id);design.Text=Widgets.Styles(id)[item.Design];
            bool gauge=id is >=PanelLayout.Cpu and <=PanelLayout.Ram;
            plain.Visible=id==0||gauge;plain.Text=gauge?"배경 숨기기":"사진 대신 단색 사용";plain.Checked=item.Plain;
            fill.Swatch=item.Background;ink.Swatch=item.Text;accent.Swatch=item.Highlight;
            fill.Invalidate();ink.Invalidate();accent.Invalidate();
        }
        var error=display.LayoutError(Parts)??(tile==null?null:Actions.Validate(tile));
        bool spill=data.Profiles.Any(p=>p.Tiles.Count(t=>!t.Empty&&!t.Stored)>PanelLayout.FreeCount(ReferenceEquals(p,data.Profiles[display.Current])?Parts:PanelLayout.Compose(data.Layout,p)));
        Note(error??(spill?"공간이 부족한 프로필에서는 뒤쪽 버튼이 숨겨져요. 위젯을 줄이면 다시 나타나요.":
            tile?.Action==2?"아이콘 가져오기를 누르면 사이트 아이콘을 버튼에 넣어요.":
            tile?.Action==3?"입력란을 누르고 원하는 키를 함께 누르세요. 단축키는 작업 중이던 창에 전달돼요.":
            tile?.Action==4?"작업 중이던 창에 그대로 입력돼요. 줄을 바꾸면 Enter 키가 눌려요. 설정 파일에 그대로 저장되니 비밀번호는 넣지 마세요.":
            tile?.Action==5?"버튼을 누르면 순서대로 실행돼요. 실행 중에 같은 버튼을 다시 누르면 멈춰요.":
            button?"핀 표시가 있는 칸은 옆으로 넘겨도 그대로 있어요. 오른쪽 위 스위치나 마우스 오른쪽 버튼으로 바꿀 수 있어요.":
            frame&&FrameArt.Original(item.Asset)?display.widgets.Missing(id)?"원본 영상을 열 수 없어요. 파일을 옮겼다면 사진 · 영상에서 다시 선택하세요.":
                "영상은 원본 파일에서 바로 재생해요. 파일을 옮기거나 이름을 바꾸거나 지우면 나오지 않아요.":
            frame?"사진 · 영상에서 파일이나 넣었던 사진을 고르고, 위치 · 회전 조절에서 칸에 보일 부분을 맞추세요. 터치 화면에서 누르면 전체가 크게 보이고 영상은 소리도 나와요.":
            id==PanelLayout.Focus?"사용 모드에서 누르면 시작하고 다시 누르면 멈춰요. 길게 누르면 시작 전에는 시간을 바꾸고, 시작한 뒤에는 처음으로 되돌려요.":
            id==PanelLayout.Mixer?"사용 모드에서 막대를 밀어 앱 음량을 바꾸고, 앱 이름을 누르면 그 앱만 음소거해요.":
            id==PanelLayout.Balance?"패널에서 누를 때마다 CPU, GPU, RAM 순서로 바뀌어요. 디자인 버튼으로 처음 보일 항목을 골라요.":
            id==PanelLayout.Dusk?"해와 하늘빛이 시간에 따라 달라져요. 배경은 앞쪽 능선의 색이고 강조색은 뒤쪽 능선에 섞여요.":
            "버튼과 위젯을 끌어서 옮기세요. 위젯 크기는 오른쪽 아래 점으로 바꾸고, Delete 키로 지울 수 있어요."),error!=null);
        library.Invalidate();canvas.Invalidate();display.Window.Invalidate();
    }

    // The touch panel can change the profile while a dialog is open. Return to the item it was opened for.
    void Pick(Func<bool> show,Action apply){
        int page=display.Current,selected=id;
        if(!show())return;
        if(display.Current!=page)Switch(page);
        SelectPart(selected);apply();
    }
    void PickColor(Color current,Action<string> apply){
        using var dlg=new ColorDialog{FullOpen=true,Color=current};
        Pick(()=>dlg.ShowDialog(this)==DialogResult.OK,()=>apply(Art.Hex(dlg.Color)));
    }
    void PickApp(){
        using var picker=new AppPicker(key!.Target);
        Pick(()=>picker.ShowDialog(this)==DialogResult.OK&&picker.Picked!=null,()=>ApplyProgram(picker.Picked!,picker.SelectedIcon));
    }
    internal void ApplyProgram(InstalledApp app,Image? cached=null){
        using var loaded=cached==null?ShellIcons.Load(app):null;
        var icon=cached??loaded;
        string encoded=icon==null?"":Art.Png(icon);
        EditTile(t=>{
            t.Action=1;
            t.Target=app.Id.Length==0?app.Path:AppCatalog.Prefix+app.Id;
            t.AppName=app.Id.Length==0?"":app.Name;
            t.Name=app.Name;
            t.Icon=0;t.Image=encoded;t.Style=0;
        });
        if(icon==null)Note("아이콘을 찾을 수 없어 이름만 적용했어요. 이미지 선택에서 직접 지정할 수 있어요.",true);
    }
    void Browse(bool dir){
        void SetPath(string path)=>EditTile(t=>{
            t.Target=path;t.AppName="";
            if(string.IsNullOrWhiteSpace(t.Name))t.Name=Path.GetFileNameWithoutExtension(path);
        });
        if(dir){
            using var f=new FolderBrowserDialog{Description="열 폴더 선택",UseDescriptionForTitle=true};
            Pick(()=>f.ShowDialog(this)==DialogResult.OK,()=>SetPath(f.SelectedPath));
            return;
        }
        using var file=new OpenFileDialog{Title="실행할 프로그램 또는 파일 선택",CheckFileExists=true,
            DereferenceLinks=false,RestoreDirectory=true,Filter="프로그램 및 바로 가기|*.exe;*.lnk;*.url|모든 파일|*.*"};
        Pick(()=>file.ShowDialog(this)==DialogResult.OK,()=>{
            if(Path.GetExtension(file.FileName).ToLowerInvariant() is ".exe" or ".lnk")
                ApplyProgram(new InstalledApp(Path.GetFileNameWithoutExtension(file.FileName),"",file.FileName));
            else SetPath(file.FileName);
        });
    }
    void ImportIcon()=>OpenImage("아이콘 이미지|*.avif;*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.ico",file=>{
        using var src=PictureLoader.Load(file);
        string image=Art.Thumbnail(src,160,160,margin:2);
        EditTile(t=>{t.Image=image;t.Icon=0;t.Style=0;});
    });
    void ImportPhoto(){
        bool frame=PanelLayout.Repeatable(id);
        OpenImage(frame?"사진, GIF, 영상|*.gif;*.avif;*.png;*.jpg;*.jpeg;*.bmp;*.mp4;*.m4v;*.mov;*.wmv;*.avi;*.mkv;*.webm":"시계 배경|*.avif;*.png;*.jpg;*.jpeg;*.bmp",file=>{
            if(frame){UpdatePart(item with{Caption=Path.GetFileName(file),Asset=FrameArt.Import(file),Zoom=100,PanX=0,PanY=0,Angle=0});return;}
            using var image=PictureLoader.Load(file);
            // Keep the whole photo, so the visible part can still be chosen later.
            using var copy=FrameArt.Shrink(image,1000);
            UpdatePart(item with{Picture=Art.Jpeg(copy),Plain=false,Zoom=100,PanX=0,PanY=0,Angle=0});
        });
    }
    void OpenImage(string filter,Action<string> apply){
        using var f=new OpenFileDialog{Filter=filter};
        Pick(()=>f.ShowDialog(this)==DialogResult.OK,()=>{
            UseWaitCursor=true;Cursor.Current=Cursors.WaitCursor;
            try{apply(f.FileName);}
            catch(Exception ex){MessageBox.Show(this,ex.Message,"파일을 열 수 없어요");}
            finally{UseWaitCursor=false;}
        });
    }
}
