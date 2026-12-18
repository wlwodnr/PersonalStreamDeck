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
    sealed class IconSite:System.Net.Http.HttpMessageHandler {
        protected override Task<System.Net.Http.HttpResponseMessage> SendAsync(System.Net.Http.HttpRequestMessage req,System.Threading.CancellationToken token){
            var uri=req.RequestUri!;
            if(uri.Host!="example.test"||uri.Query!="")throw new Exception("unexpected request");
            System.Net.Http.HttpContent content;
            if(uri.AbsolutePath=="/"){
                content=new System.Net.Http.StringContent("<link href='/logo.ico' rel='icon'>");
            }else{
                if(uri.AbsolutePath!="/logo.ico")throw new Exception("wrong icon");
                using var buffer=new MemoryStream();SystemIcons.Application.Save(buffer);
                content=new System.Net.Http.ByteArrayContent(buffer.ToArray());
            }
            return Task.FromResult(new System.Net.Http.HttpResponseMessage{Content=content});
        }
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
            var slots=p.Slots();
            Check(slots.Count==c*r);
            foreach(var s in slots){
                Check(new Rectangle(0,0,660,368).Contains(s.Rect));
                Check(!slots.Any(other=>other!=s&&s.Rect.IntersectsWith(other.Rect)));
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
        var website=new Deck();
        var link=website.Profiles[0].Tiles[0];
        link.Action=2;link.Target="https://example.test/?a=1&b=2";
        using(var http=new System.Net.Http.HttpClient(new IconSite()))
            link.Image=Task.Run(()=>WebButtons.Fetch(link.Target,http)).GetAwaiter().GetResult();
        Check(Art.DecodeImage(link.Image).Width==128&&WebButtons.Launch(link).UseShellExecute);
        link.Browser=WebButtons.Installed().Skip(1).FirstOrDefault()?.Path??exe;
        var launch=WebButtons.Launch(Deck.Decode(website.Encode()).Profiles[0].Tiles[0]);
        Check(launch.FileName==link.Browser&&launch.ArgumentList.Single()==link.Target);
        using(var web=new Editor(website)){
            Snap(web,"web");web.display.Dispose();
        }
        // 16 x 12 red AVIF fixture, encoded with libaom.
        var avif=Path.Combine(dir,"sample.AVIF");
        var avifBytes=Convert.FromBase64String("AAAAIGZ0eXBhdmlmAAAAAGF2aWZtaWYxbWlhZk1BMUIAAAD5bWV0YQAAAAAAAAAvaGRscgAAAAAAAAAAcGljdAAAAAAAAAAAAAAAAFBpY3R1cmVIYW5kbGVyAAAAAA5waXRtAAAAAAABAAAAHmlsb2MAAAAARAAAAQABAAAAAQAAASEAAAAdAAAAKGlpbmYAAAAAAAEAAAAaaW5mZQIAAAAAAQAAYXYwMUNvbG9yAAAAAGppcHJwAAAAS2lwY28AAAAUaXNwZQAAAAAAAAAQAAAADAAAABBwaXhpAAAAAAMICAgAAAAMYXYxQ4EADAAAAAATY29scm5jbHgAAgACAAIAAAAAF2lwbWEAAAAAAAAAAQABBAECgwQAAAAlbWRhdAoGGAz+2wCAMhMYAAAAUAAAAACpjmy2qrHGtoVA");
        File.WriteAllBytes(avif,avifBytes);
        using(var photo=(Bitmap)PictureLoader.Load(avif)){
            var pixel=photo.GetPixel(8,6);
            Check(photo.Size==new Size(16,12)&&pixel.R>200&&pixel.B<50&&pixel.A==255);
        }
        Check(Art.DecodeImage(WebButtons.Png(avifBytes)).Width==128);
        var photoAsset=FrameArt.Import(avif);
        var photoDeck=new Deck();
        photoDeck.Layout[PanelLayout.Frame]=photoDeck.Layout[PanelLayout.Frame] with{Asset=photoAsset,Hidden=false};
        var restored=Deck.Decode(photoDeck.Encode()).Layout[PanelLayout.Frame];
        using(var photoFrame=FrameArt.Open(restored.Asset)){
            Check(!photoFrame.Animated);
            using var preview=new Bitmap(100,86);
            using var surface=Graphics.FromImage(preview);
            photoFrame.Draw(surface,new Rectangle(0,0,100,86),restored);
            Check(preview.GetPixel(50,43).R>200);
        }
        var gif=Path.Combine(dir,"animation.gif");
        File.WriteAllBytes(gif,Convert.FromHexString("4749463839610100010080000026395CECAC84"+
            "21F904000A0000002C0000000001000100000202440100"+
            "21F904000A0000002C00000000010001000002024C01003B"));
        string animation=FrameArt.Import(gif);
        using(var player=FrameArt.Open(animation)){
            Check(player.Animated&&player.Advance(110)&&player.Index==1&&player.Advance(210)&&player.Index==0);
        }
        Check(PanelLayout.Align(PanelLayout.Defaults[..8]).SequenceEqual(PanelLayout.Defaults));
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
        using(var samples=new Editor.LayoutEditor(editor)){
            samples.Preset(0);
            Check(view.LayoutError(samples.Parts)==null);
            samples.UpdatePart(samples.Parts[8] with{Asset=animation});
            Check(Deck.Decode(new Deck{Layout=samples.Parts[..PanelLayout.Buttons]}.Encode()).Layout[8].Asset==animation);
            for(int w=1;w<=3;w++)for(int h=1;h<=3;h++){
                samples.UpdatePart(samples.Parts[8] with{Area=PanelLayout.Cells(0,0,w,h)});
                Check(view.LayoutError(samples.Parts)==null);
            }
            samples.UpdatePart(samples.Parts[8] with{Asset=""});
            samples.Preset(0);Snap(samples,"frames");
            samples.Preset(1);Check(view.LayoutError(samples.Parts)==null);Snap(form,"calendar");
            for(int i=0;i<60;i++)view.widgets.Record(sample with{Cpu=25+(int)(20*Math.Sin(i/4d)),Ram=60+(int)(10*Math.Cos(i/6d))});
            samples.Preset(2);Check(view.LayoutError(samples.Parts)==null);Snap(form,"styles");
            view.Draft=null;
        }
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
        using(var drag=new Editor.LayoutEditor(editor)){
            Snap(drag,"before-drop");
            var list=drag.Controls.Cast<Control>().Single(c=>c.AccessibleName=="위젯 목록");
            var area=drag.Controls.Cast<Control>().Single(c=>c.Width==768&&c.Height==450);
            void Pointer(Control control,string operation,Point point){
                var method=control.GetType().GetMethod("OnMouse"+operation,System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance)!;
                method.Invoke(control,[new MouseEventArgs(MouseButtons.Left,1,point.X,point.Y,0)]);
            }
            Point Center(int x,int y)=>new((17+110*x+55)*3/4,(12+96*y+48)*3/4);
            void Drop(int widget,int x,int y){
                int row=Array.IndexOf(PanelLayout.Gallery,widget);
                Pointer(list,"Down",new Point(62,80+40*row));
                Point dest=list.PointToClient(area.PointToScreen(Center(x,y)));
                Pointer(list,"Move",dest);Pointer(list,"Up",dest);
            }
            Drop(8,7,3);
            Check(drag.Parts[8].Area==PanelLayout.Cells(7,3,1,1)&&!drag.Parts[8].Hidden);
            Pointer(area,"Down",Center(7,3));Pointer(area,"Move",Center(8,3));Pointer(area,"Up",Center(8,3));
            Check(drag.Parts[8].Area==PanelLayout.Cells(8,3,1,1));
            Drop(8,0,0);Check(drag.Parts[8].Area==PanelLayout.Cells(8,3,1,1));
            var coords=drag.Controls.OfType<Panel>().SelectMany(p=>p.Controls.OfType<NumericUpDown>())
                .OrderBy(c=>c.Top).ThenBy(c=>c.Left).ToArray();
            Check(coords[0].Maximum==9&&coords[0].Value==9&&coords[1].Maximum==6);
            Snap(drag,"right-edge");
            // An occupied last row rejects the drop, but the numeric control must still allow row 6.
            Drop(8,8,5);
            Check(coords[0].Value==9&&coords[1].Value==4);
            drag.SelectPart(PanelLayout.Profiles);
            Check(coords[0].Value==4&&coords[1].Value==6);
            drag.SelectPart(8);
            coords[1].Value=6;
            Check(coords[1].Value==6&&drag.Parts[8].Area==PanelLayout.Cells(8,5,1,1));
            coords[1].Value=4;
            Check(view.LayoutError(drag.Parts)==null);
            Drop(8,7,3);
            Drop(8,3,4);Drop(8,4,4);
            Drop(PanelLayout.Calendar,5,3);
            Check(view.LayoutError(drag.Parts)==null&&PanelLayout.FreeCount(drag.Parts)==19);
            Snap(drag,"filled");
            var saved=Deck.Decode(view.Data.Encode());
            PanelLayout.Store(saved,0,drag.Parts);
            saved=Deck.Decode(saved.Encode());
            foreach(var profile in saved.Profiles){
                var composed=PanelLayout.Compose(saved.Layout,profile);
                Check(PanelLayout.Error(composed)==null);
                Check(composed.Skip(PanelLayout.Buttons).Count(b=>!b.Hidden)==Math.Min(19,profile.Columns*profile.Rows));
            }
            Drop(8,3,1);
            Check(!drag.Parts[14].Hidden);
            drag.UpdatePart(drag.Parts[14] with{Asset=animation,Caption="GIF"});
            Drop(PanelLayout.Extra,4,1);
            Check(drag.Parts[15].Interaction!=null);
            drag.UpdatePart(drag.Parts[15] with{Interaction=link with{Name="웹사이트"}});
            PanelLayout.Store(saved,0,drag.Parts);
            saved=Deck.Decode(saved.Encode());
            Check(saved.Layout[14].Asset==animation&&saved.Layout[8].Asset==""&&saved.Layout[15].Interaction?.Target==link.Target);
            Snap(drag,"interaction");
            using(var single=new Editor(saved,true))Snap(single,"single");
            Pointer(area,"Down",Center(3,1));Pointer(area,"Up",Center(3,1));
            var caption=drag.Controls.OfType<Panel>().SelectMany(p=>p.Controls.OfType<TextBox>()).Single();
            Check(caption.Text=="GIF");
            caption.Text="두 번째 사진";
            Check(drag.Parts[14].Caption==caption.Text&&drag.Parts[8].Caption=="");
            drag.ToggleWidget(14);
            Drop(8,3,1);
            Check(!drag.Parts[14].Hidden&&drag.Parts[14].Asset==""&&drag.Parts[15].Interaction?.Target==link.Target);
            view.Draft=null;
        }
        using(var layout=new Editor.LayoutEditor(editor)){
            layout.SelectPart(4);
            layout.UpdatePart(layout.Parts[4] with{Accent="#6EDAC4",Plain=false});
            Snap(layout,"layout");
            layout.ToggleWidget(0);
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
            Check(layout.Parts[4].Area.X==347&&layout.Parts[3].Area.X==567);
            DragPart(420,76,333,76);
            Check(layout.Parts[4].Area.Width<220&&PanelLayout.Error(layout.Parts)==null);
            DragPart(302,117,381,45);
            Check(layout.Parts[PanelLayout.Buttons].Area==PanelLayout.Cells(4,0,1,1));
            Check(PanelLayout.Error(layout.Parts)==null);
            var copy=Deck.Decode(new Deck{Layout=layout.Parts[..PanelLayout.Buttons]}.Encode());
            Check(copy.Layout.SequenceEqual(layout.Parts[..PanelLayout.Buttons]));
            Contact(582,400,70);Contact(583,400,70);Check(view.widgets.Details==1);
            view.CancelGesture();
            layout.SelectPart(2);
            layout.UpdatePart(layout.Parts[2] with{Area=PanelLayout.Cells(0,3,3,1)});
            Check(PanelLayout.Error(layout.Parts)!=null);
            layout.UpdatePart(layout.Parts[2] with{Hidden=true});
            Check(PanelLayout.Error(layout.Parts)==null&&PanelLayout.Hit(layout.Parts,new(110,455))==-1);
            view.Draft=null;
        }
        bool Eligible(int id,string path="background.exe")=>MemoryCleanup.Eligible(id,5,7,path,"active.exe");
        Check(Eligible(1)&&!Eligible(5)&&!Eligible(7)&&!Eligible(Environment.ProcessId));
        Check(!Eligible(1,"ACTIVE.exe")&&!Eligible(1,Path.Combine(Environment.SystemDirectory,"taskhostw.exe")));
        var before=new Telemetry.Memory{Total=8UL<<30,Free=2UL<<30,Load=75};
        var after=new Telemetry.Memory{Total=8UL<<30,Free=4UL<<30,Load=50};
        Check(MemoryCleanup.Result(before,after,2)==$"RAM 75% → 50%  ·  {2d:0.00} GB 확보");
        Check(MemoryCleanup.Result(after,before,1).Contains("0 MB 확보"));
        Check(MemoryCleanup.Result(before,after,0).Contains("정리된 앱 없음"));
        Check(Telemetry.ReadMemory().Total>0);
        Check(PanelLayout.Align(PanelLayout.Templates).SequenceEqual(PanelLayout.Defaults));
        Check(PanelLayout.Defaults.All(p=>p.Area.Width%110==0&&p.Area.Height%96==0));
        void TapAt(int x,int y){Contact(582,x,y);Contact(583,x,y);}
        void Arrange(){
            Contact(582,135,87);view.StartHome();Contact(583,135,87);
            Check(view.Home!=null);
        }
        editor.Controls.OfType<Pill>().Single(b=>b.Text=="저장").GetType().GetMethod("OnClick",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance)!.Invoke(editor.Controls.OfType<Pill>().Single(b=>b.Text=="저장"),[EventArgs.Empty]);
        view.Editing=false;Arrange();
        Snap(form,"home");
        TapAt(933,569);Check(view.Home!.Parts[0].Hidden);
        TapAt(76,565);Snap(form,"gallery");
        TapAt(155,160);Check(!view.Home.Parts[0].Hidden);
        Contact(582,542,135);Contact(581,449,135);Contact(583,449,135);
        Check(view.Home.Parts[3].Area.Width==110);
        TapAt(50,37);Check(view.Home==null&&view.Data.Layout[3].Area.Width==220);
        Arrange();TapAt(559,568);TapAt(942,32);
        Check(view.Home==null&&Deck.Decode(File.ReadAllText(Deck.FileName)).Layout[0].Plain);
        view.Editing=true;view.CancelGesture();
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
        var beforeTap=view.Compose();
        TapAt(295,542);TapAt(45,542);
        Check(view.Current==0&&beforeTap.SequenceEqual(view.Compose())&&PanelLayout.Hit(beforeTap,new(45,542))<0);
        var legacy=new Deck();
        legacy.Layout[PanelLayout.Reserved]=legacy.Layout[PanelLayout.Reserved] with{Hidden=false};
        legacy.Profiles[0].Tiles[16].Name="보존";
        legacy=Deck.Decode(legacy.Encode());
        Check(legacy.Layout[PanelLayout.Reserved].Hidden&&legacy.Profiles[0].Tiles[16].Name=="보존");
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
        tiles[0]=new Tile{Name="복사",Icon=13,Action=3,Shortcut=Keys.Control|Keys.C};
        tiles[1]=new Tile{Name="붙여넣기",Icon=14,Action=3,Shortcut=Keys.Control|Keys.V};
        tiles[2]=shortcutTile with{Name="클립보드",Icon=9};
        long now=Environment.TickCount64;
        Contact(582,395,159);Contact(581,415,162);Contact(583,417,158);
        view.shortcuts.Poll(now+220);Check(received.Count==0);
        held=false;view.shortcuts.Poll(now+240);view.shortcuts.Poll(now+310);
        Check(received.SequenceEqual(new[]{tiles[0]}));
        Contact(582,510,159);Contact(583,511,160);
        view.shortcuts.Poll(now+350);Check(received.Count==2&&received[1]==tiles[1]);
        Contact(582,620,159);Contact(583,620,159);
        view.shortcuts.Poll(now+460);Check(received.Count==3&&received[2].Win);
        Contact(582,510,159);Contact(583,510,159);current=new(54321);
        view.shortcuts.Poll(now+550);Check(received.Count==3);
        Contact(582,510,159);Contact(581,410,159);Contact(583,390,159);
        view.shortcuts.Poll(now+700);Check(received.Count==3&&view.Current==1);
        view.CancelGesture();view.Current=0;
        Contact(582,401,158);view.StartHome();Contact(583,401,158);
        Check(view.Home!=null);
        void MoveIcon(int x,int y,int tx,int ty){
            Contact(582,x,y);Contact(581,tx,ty);Contact(583,tx,ty);
        }
        MoveIcon(542,135,449,135);
        MoveIcon(427,187,512,113);
        Check(view.Home!.Parts[PanelLayout.Buttons].Area==PanelLayout.Cells(4,0,1,1));
        MoveIcon(512,113,598,187);
        Check(view.Home.Parts[PanelLayout.Buttons+2].Area==PanelLayout.Cells(4,0,1,1));
        TapAt(179,30);
        TapAt(512,113);
        Snap(form,"icons");
        TapAt(946,30);
        Check(view.Home==null);
        view.Data=Deck.Decode(File.ReadAllText(Deck.FileName));
        Check(view.Compose()[PanelLayout.Buttons].Area==PanelLayout.Cells(4,0,1,1));
        Check(PanelLayout.Compose(view.Data.Layout,view.Data.Profiles[1])[PanelLayout.Buttons].Area==PanelLayout.Cells(3,1,1,1));
        Check(view.Compose()[PanelLayout.Buttons+16].Hidden);
        TapAt(402,155);view.shortcuts.Poll(now+1400);Check(received.Count==3);
        TapAt(513,60);view.shortcuts.Poll(now+1700);Check(received.Count==4&&received[^1]==tiles[0]);
        var extra=PanelLayout.Extra;
        view.Data.Layout[extra]=PanelLayout.Defaults[extra] with{Hidden=false,Area=PanelLayout.Cells(8,4,1,1),Interaction=tiles[2] with{Name="공통 단축키"}};
        view.Data=Deck.Decode(view.Data.Encode());
        view.Current=1;
        Contact(582,950,446);Contact(581,966,446);Contact(583,968,446);
        view.shortcuts.Poll(now+2100);
        Check(received.Count==5&&received[^1].Name=="공통 단축키"&&received[^1].Win);
        view.Editing=true;
        TapAt(950,446);view.shortcuts.Poll(now+2400);Check(received.Count==5);
        view.Dispose();
        Check(MemoryCleanup.TestCurrentProcess());
        File.WriteAllText(Path.Combine(dir,"ok.txt"),"passed");
    }
}
