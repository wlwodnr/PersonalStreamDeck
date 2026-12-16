static class Program {
    [STAThread]
    public static int Main(string[] args){
        ApplicationConfiguration.Initialize();
        if(args.Length==1 && args[0]=="--check"){
            var dir=Directory.CreateDirectory(Path.Combine(AppContext.BaseDirectory,"Checks")).FullName;
            try{Verify(dir);return 0;}
            catch(Exception ex){File.WriteAllText(Path.Combine(dir,"failure.txt"),ex.ToString());return 1;}
        }
        using var mutex=new System.Threading.Mutex(true,"Local\\MercuryDeckPSD",out var first);
        if(!first){MessageBox.Show("이미 실행 중입니다. 작업 표시줄에서 Mercury Deck을 열어 주세요.");return 0;}
        try{
            var deck=File.Exists(Deck.FileName)?Deck.Decode(File.ReadAllText(Deck.FileName)):new Deck();
            using var editor=new Editor(deck);
            if(args is ["--use"])editor.Shown+=(_,_)=>editor.ToggleMode();
            Application.Run(editor);
            return 0;
        }catch(Exception ex){MessageBox.Show(ex.Message,"Mercury Deck");return 1;}
    }
    static void Verify(string dir){
        Deck.Folder=dir;
        static void Check(bool ok){if(!ok)throw new Exception("check failed");}
        var apps=AppCatalog.Read();
        var unity=apps.Where(a=>a.Name=="Unity").ToArray();
        File.WriteAllText(Path.Combine(dir,"apps-count.txt"),$"{apps.Count} total, {apps.Count(a=>a.Removal)} uninstallers, {apps.Sum(a=>a.Aliases.Count)} merged, {unity.Length} Unity");
        var exe=Environment.ProcessPath!;
        var clean=AppCatalog.Clean([new("Test","a",exe),new("Test","b",exe),new("Test","c",exe,"-other"),new("Test","d",Path.Combine(dir,"missing.exe"))]);
        Check(clean.Count==2 && clean[0].Matches(AppCatalog.Prefix+"b"));
        foreach(var a in unity){
            using var icon=ShellIcons.Load(a);
            Check(icon!=null);
            icon!.Save(Path.Combine(dir,"unity.png"));
        }
        apps=apps.Where(a=>!a.Removal).ToList();
        Check(apps.Count>1);
        using(var picker=new AppPicker("")){
            var items=picker.Controls.OfType<AppList>().Single();
            _=items.Handle;
            picker.Populate(apps,AppCatalog.Prefix+apps[0].Id);
            items.SelectedIndex=apps.Count-1;
            var last=items.GetItemRectangle(items.SelectedIndex);
            if(last.Bottom>items.ClientSize.Height || items.IndexFromPoint(new(last.X+20,last.Y+20))!=apps.Count-1)
                throw new Exception($"Scroll failed {last} {items.ClientSize}");
            items.SelectedIndex=0;
            Check(items.GetItemRectangle(0).Y==0);
            Check(picker.Picked==apps[0]);
            var details=picker.Controls.OfType<AppDetails>().Single();
            var apply=picker.Controls.OfType<Pill>().Single(b=>b.Text=="선택 적용");
            var second=items.GetItemRectangle(1);
            typeof(AppList).GetMethod("OnMouseDown",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance)!
                .Invoke(items,[new MouseEventArgs(MouseButtons.Left,1,second.X+30,second.Y+30,0)]);
            Check(picker.Picked==apps[1] && details.DisplayedPath.Length>0 && apply.Enabled);
            picker.Filter(apps[1].Name);
            Check(items.Items.Contains(picker.Picked!) && items.Items.Count>0);
            picker.Filter("");
            Check(picker.Picked==items.Items[1]);
            picker.Filter("___no-such-application-___");
            Check(details.DisplayedPath=="" && picker.Picked==null && !apply.Enabled);
            if(unity.Length>0){
                picker.Populate(apps,AppCatalog.Prefix+unity[0].Id);
                picker.Controls.OfType<TextBox>().Single().Text="Unity";
                Check(details.DisplayedPath==unity[0].Path);
                picker.Controls.OfType<TextBox>().Single().Clear();
                picker.ClientSize=new(1000,735);
                Check(items.GetItemRectangle(items.SelectedIndex).Bottom<=items.Height);
                picker.ClientSize=new(1200,800);
                Snap(picker,"picker");
                var wait=System.Diagnostics.Stopwatch.StartNew();
                while(wait.ElapsedMilliseconds<900){Application.DoEvents();System.Threading.Thread.Sleep(15);}
                Snap(picker,"picker");
                Check(picker.Picked==unity[0] && picker.SelectedIcon!=null);
                typeof(Pill).GetMethod("OnClick",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance)!
                    .Invoke(apply,[EventArgs.Empty]);
                Check(picker.DialogResult==DialogResult.OK);
                using var testEditor=new Editor(new Deck());
                testEditor.ApplyProgram(picker.Picked!,picker.SelectedIcon);
                Check(testEditor.display.Data.Profiles[0].Tiles[0].Name=="Unity");
                testEditor.display.Dispose();
            }
        }
        var deck=new Deck();var p=deck.Profiles[0];
        p.Tiles[0].Action=1;p.Tiles[0].AppName=apps[0].Name;p.Tiles[0].Target=AppCatalog.Prefix+apps[0].Id;
        Check(Actions.Validate(p.Tiles[0])==null);
        Check(Actions.Validate(new Tile{Action=1,Target=Environment.ProcessPath!})==null);
        for(int c=2;c<=6;c++)for(int r=2;r<=4;r++){
            p.Columns=c;p.Rows=r;
            for(int i=0;i<24;i++)p.Tiles[i].Span=i%4;
            var pages=p.Pages();
            Check(pages.SelectMany(a=>a).Select(s=>s.Index).Distinct().Count()==24);
            foreach(var page in pages)foreach(var s in page){
                Check(new Rectangle(0,0,660,368).Contains(s.Rect));
                Check(!page.Any(other=>other!=s&&s.Rect.IntersectsWith(other.Rect)));
            }
        }
        deck.Save();deck.Save();
        Check(Deck.Decode(File.ReadAllText(Deck.FileName)).Encode()==deck.Encode());
        using var editor=new Editor(new Deck());
        void Snap(Form f,string file){
            static void Prepare(Control root){
                _=root.Handle;
                foreach(Control child in root.Controls)Prepare(child);
            }
            Prepare(f);
            using var bmp=new Bitmap(f.Width,f.Height);
            f.DrawToBitmap(bmp,new(0,0,bmp.Width,bmp.Height));
            if(f is AppPicker appPicker){
                var grid=appPicker.Controls.OfType<AppList>().Single();
                int border=(f.Width-f.ClientSize.Width)/2;
                var pos=new Point(grid.Left+border,grid.Top+f.Height-f.ClientSize.Height-border);
                grid.DrawToBitmap(bmp,new(pos,grid.Size));
            }
            bmp.Save(Path.Combine(dir,file+".png"));
        }
        Snap(editor,"editor");
        var view=editor.display;
        var shortcutTile=new Tile{Action=3,Shortcut=Keys.V,Win=true};
        Check(Actions.ShortcutText(shortcutTile)=="Win + V");
        Check(System.Runtime.InteropServices.Marshal.SizeOf<Actions.Input>()==(IntPtr.Size==8?40:28));
        var events=Actions.BuildShortcut(shortcutTile).Select(i=>((Keys)i.Data.Key.Code,i.Data.Key.Flags)).ToArray();
        Check(events.SequenceEqual(new[]{(Keys.LWin,1u),(Keys.V,0u),(Keys.V,2u),(Keys.LWin,3u)}));
        Check(Actions.BuildShortcut(new Tile{Shortcut=Keys.Control|Keys.V}).Select(i=>(Keys)i.Data.Key.Code)
            .SequenceEqual(new[]{Keys.ControlKey,Keys.V,Keys.V,Keys.ControlKey}));
        var shortcuts=new Deck();
        shortcuts.Profiles[0].Tiles[0].Action=3;
        using(var test=new Editor(shortcuts)){
            var button=test.Controls.OfType<Panel>().SelectMany(panel=>panel.Controls.OfType<Pill>())
                .Single(b=>b.Text.Contains("Win + V"));
            typeof(Pill).GetMethod("OnClick",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance)!
                .Invoke(button,[EventArgs.Empty]);
            Check(Actions.ShortcutText(Deck.Decode(shortcuts.Encode()).Profiles[0].Tiles[0])=="Win + V");
            test.display.Dispose();
        }
        var board=editor.board;
        void Mouse(string operation,int x,int y){
            var m=typeof(Board).GetMethod("OnMouse"+operation,System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance)!;
            m.Invoke(board,[new MouseEventArgs(MouseButtons.Left,1,x,y,0)]);
        }
        Mouse("Down",70,40);Mouse("Move",246,40);Mouse("Up",246,40);
        Check(view.Data.Profiles[0].Tiles[1].Name=="브라우저");
        var controls=editor.Controls.OfType<Panel>().SelectMany(panel=>panel.Controls.OfType<TextBox>()).ToArray();
        controls[0].Text="테스트";
        Check(view.Data.Profiles[0].Tiles[1].Name=="테스트");
        editor.Controls.OfType<Pill>().Single(b=>b.Text=="실행 취소").GetType().GetMethod("OnClick",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance)!
            .Invoke(editor.Controls.OfType<Pill>().Single(b=>b.Text=="실행 취소"),[EventArgs.Empty]);
        Check(view.Data.Profiles[0].Tiles[1].Name=="브라우저");
        board.Swap!(0,1);
        view.Data.Save();
        Check(Deck.Decode(File.ReadAllText(Deck.FileName)).Profiles[0].Tiles[0].Name=="브라우저");
        var form=view.Window;form.Bounds=new(1920,0,1024,600);
        using var sensors=new Telemetry();
        sensors.Read();System.Threading.Thread.Sleep(240);
        var sample=sensors.Read();
        Check(sample.Cpu is >=0 and <=100 && sample.Ram is >=0 and <=100);
        view.widgets.Record(sample);
        var volume=view.widgets.ReadVolume();
        File.WriteAllText(Path.Combine(dir,"metrics.txt"),$"{sample} volume={volume}");
        Snap(form,"panel");
        if(unity.Length>0){
            board.Pick!(0);
            var tile=view.Data.Profiles[0].Tiles[0];
            tile.Style=2;tile.Radius=17;
            var original=tile with{};
            editor.ApplyProgram(unity[0]);
            Check(tile.Name==unity[0].Name && tile.Image!="" && tile.Style==0 && tile.Icon==0 &&
                tile.Target==AppCatalog.Prefix+unity[0].Id && tile.Radius==17 && tile.Fill==original.Fill);
            view.Data.Save();
            Check(Deck.Decode(File.ReadAllText(Deck.FileName)).Profiles[0].Tiles[0]==tile);
            Snap(form,"app-button");
            var back=editor.Controls.OfType<Pill>().Single(b=>b.Text=="실행 취소");
            typeof(Pill).GetMethod("OnClick",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance)!.Invoke(back,[EventArgs.Empty]);
            Check(view.Data.Profiles[0].Tiles[0]==original);
            editor.ApplyProgram(new InstalledApp("Unity","",unity[0].Path));
            Check(view.Data.Profiles[0].Tiles[0].Image!="" && view.Data.Profiles[0].Tiles[0].Target==unity[0].Path);
        }
        void Contact(int msg,int x,int y)=>form.HandleContact(msg,7,8192,form.PointToScreen(new Point(x,y)));
        Check(Deck.Decode("{}").Layout.SequenceEqual(PanelLayout.Defaults));
        using(var layout=new Editor.LayoutEditor(editor)){
            layout.SelectPart(4);
            layout.UpdatePart(layout.Parts[4] with{Accent="#6EDAC4",Plain=false});
            Snap(layout,"layout");
            layout.ShowLibrary();layout.ToggleWidget(0);
            Check(layout.Parts[0].Hidden);Snap(layout,"library");
            layout.ToggleWidget(0);Check(layout.Parts[0]==PanelLayout.Defaults[0]);
            var surface=layout.Controls.Cast<Control>().Single(c=>c.Width==768&&c.Height==450);
            void DragPart(int x,int y,int endX,int endY){
                foreach(var op in new[]{"Down","Move","Up"}){
                    var method=surface.GetType().GetMethod("OnMouse"+op,System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance)!;
                    method.Invoke(surface,[new MouseEventArgs(MouseButtons.Left,1,op=="Down"?x:endX,op=="Down"?y:endY,0)]);
                }
            }
            DragPart(508,57,343,57);
            Check(layout.Parts[4].Area.X==348&&layout.Parts[3].Area.X==568);
            DragPart(420,96,392,88);
            Check(layout.Parts[4].Area.Width<220&&PanelLayout.Error(layout.Parts)==null);
            var copy=Deck.Decode(new Deck{Layout=layout.Parts}.Encode());
            Check(copy.Layout.SequenceEqual(layout.Parts));
            Contact(582,458,70);Contact(583,458,70);Check(view.widgets.Details==1);
            view.CancelGesture();
            layout.SelectPart(2);
            layout.UpdatePart(layout.Parts[2] with{Area=new(16,390,320,58)});
            Check(PanelLayout.Error(layout.Parts)!=null);
            layout.UpdatePart(layout.Parts[2] with{Hidden=true});
            Check(PanelLayout.Error(layout.Parts)==null&&PanelLayout.Hit(layout.Parts,new(110,455))==-1);
            view.Draft=null;
        }
        Check(MemoryCleanup.Candidates([(1,true),(2,false),(3,true),(3,false),(4,true),(5,true),((uint)Environment.ProcessId,true)],4,5).SequenceEqual(new uint[]{1}));
        Check(PanelLayout.Snap(18)==16&&PanelLayout.Snap(23)==24);
        int cleanCalls=0;
        view.Cleanup=()=>{cleanCalls++;return Task.FromResult("테스트");};
        Contact(582,890,70);Contact(583,890,70);
        Check(view.widgets.Details==2&&cleanCalls==0);
        view.CancelGesture();view.Editing=false;
        Contact(582,890,70);Contact(583,890,110);Check(cleanCalls==0);
        Contact(582,890,70);view.touchStart-=700;Contact(583,890,70);
        Check(view.widgets.Details==2&&cleanCalls==0);
        Contact(582,890,70);Contact(583,890,70);
        Check(view.widgets.Details==-1&&cleanCalls==1);
        Contact(582,890,70);Contact(583,890,70);Check(cleanCalls==1);
        view.Editing=true;view.CancelGesture();
        Check(Widgets.VolumeAt(72)==0&&Widgets.VolumeAt(167)==50&&Widgets.VolumeAt(256)==100);
        Check(view.Editing);
        Contact(582,220,455);Contact(581,112,455);Contact(583,82,455);
        Check(view.Current==0&&!view.widgets.Sliding);
        for(int i=0;i<65;i++)view.widgets.Record(sample with{Gpu=40+(int)(20*Math.Sin(i/5d))});
        Contact(582,678,80);Contact(583,678,80);Check(view.widgets.Details==1);
        Snap(form,"graph-test");
        Contact(582,460,80);Contact(583,460,80);Check(view.widgets.Details==0);
        Contact(582,964,180);Contact(583,964,180);Check(view.widgets.Details==-1);
        Contact(582,708,190);Contact(581,490,190);Contact(583,390,190);
        Check(view.Current==1);
        Contact(582,490,210);Contact(583,490,210);Check(view.Current==1);
        Contact(582,390,550);Contact(583,630,550);Check(view.Current==0);
        Contact(582,295,542);Contact(583,295,542);Check(view.Pages[0]==1);
        Contact(582,45,542);Contact(583,45,542);Check(view.Pages[0]==0);
        view.CancelGesture();
        Check(TouchPanel.FromTouch(0xff515781L)&&!TouchPanel.FromTouch(0)&&!TouchPanel.FromTouch(0xff515702L));
        view.Editing=false;
        var received=new List<Tile>();
        IntPtr current=new(12345);
        bool held=true;
        view.shortcuts.Foreground=()=>current;
        view.shortcuts.Held=_=>held;
        view.shortcuts.Send=t=>{received.Add(t);return t.Name;};
        var tiles=view.Data.Profiles[0].Tiles;
        tiles[0]=new Tile{Name="복사",Action=3,Shortcut=Keys.Control|Keys.C};
        tiles[1]=new Tile{Name="붙여넣기",Action=3,Shortcut=Keys.Control|Keys.V};
        tiles[2]=shortcutTile;
        long now=Environment.TickCount64;
        Contact(582,420,185);Contact(581,440,188);Contact(583,442,184);
        view.shortcuts.Poll(now+220);Check(received.Count==0);
        held=false;view.shortcuts.Poll(now+240);view.shortcuts.Poll(now+310);
        Check(received.SequenceEqual(new[]{tiles[0]}));
        Contact(582,580,181);Contact(583,581,182);
        view.shortcuts.Poll(now+350);Check(received.Count==2&&received[1]==tiles[1]);
        Contact(582,750,180);Contact(583,750,180);
        view.shortcuts.Poll(now+460);Check(received.Count==3&&received[2].Win);
        Contact(582,580,181);Contact(583,580,181);current=new(54321);
        view.shortcuts.Poll(now+550);Check(received.Count==3);
        Contact(582,580,181);Contact(581,470,180);Contact(583,460,181);
        view.shortcuts.Poll(now+700);Check(received.Count==3&&view.Current==1);
        view.Dispose();
        Check(MemoryCleanup.TestCurrentProcess());
        File.WriteAllText(Path.Combine(dir,"ok.txt"),"passed");
    }
}
