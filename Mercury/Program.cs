using System.Drawing.Drawing2D;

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
        static IEnumerable<Control> All(Control root)=>root.Controls.Cast<Control>().SelectMany(c=>All(c).Prepend(c));
        static void Raise(Control control,string name,EventArgs e)=>
            control.GetType().GetMethod(name,System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance)!.Invoke(control,[e]);
        static void Click(Control root,string text)=>Raise(All(root).OfType<Pill>().Where(b=>b.Text.Contains(text)).MaxBy(b=>b.Text==text)!,"OnClick",EventArgs.Empty);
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
                All(picker).OfType<TextBox>().Single().Text="Unity";
                Check(details.DisplayedPath==unity[0].Path);
                All(picker).OfType<TextBox>().Single().Clear();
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
                testEditor.SelectPart(PanelLayout.Buttons);
                testEditor.ApplyProgram(picker.Picked!,picker.SelectedIcon);
                Check(testEditor.display.Data.Profiles[0].Tiles[0].Name=="Unity");
                testEditor.display.Dispose();
            }
        }
        var deck=new Deck();var p=deck.Profiles[0];
        p.Tiles[0].Action=1;p.Tiles[0].AppName=apps[0].Name;p.Tiles[0].Target=AppCatalog.Prefix+apps[0].Id;
        Check(Actions.Validate(p.Tiles[0])==null);
        Check(Actions.Validate(new Tile{Action=1,Target=Environment.ProcessPath!})==null);
        Check(deck.Profiles[2].Tiles.Count(t=>!t.Empty)==20&&p.Tiles.Count(t=>!t.Empty)==16);
        // Files from the Columns x Rows version keep customized off-screen buttons and drop untouched ones.
        var oldFile=System.Text.Json.Nodes.JsonNode.Parse(new Deck{Profiles=[new(24),new(24),new(24)]}.Encode())!;
        foreach(var old in oldFile["Profiles"]!.AsArray()){old!["Columns"]=4;old["Rows"]=3;}
        oldFile["Profiles"]![0]!["Tiles"]![20]!["Name"]="보관";
        var migrated=Deck.Decode(oldFile.ToJsonString());
        Check(migrated.Profiles.All(x=>x.Columns==null&&x.Tiles.Take(12).All(t=>!t.Empty&&!t.Stored)));
        Check(migrated.Profiles[0].Tiles[20] is {Name:"보관",Stored:true}&&migrated.Profiles[0].Tiles[13].Empty);
        Check(PanelLayout.Compose(migrated.Layout,migrated.Profiles[0]).Skip(PanelLayout.Buttons).Count(b=>!b.Hidden)==12);
        Check(Deck.Decode(migrated.Encode()).Encode()==migrated.Encode());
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
            web.SelectPart(PanelLayout.Buttons);Snap(web,"web");web.display.Dispose();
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
            test.SelectPart(PanelLayout.Buttons);Click(test,"Win + V");
            Snap(test,"shortcut");
            Check(Actions.ShortcutText(Deck.Decode(shortcuts.Encode()).Profiles[0].Tiles[0])=="Win + V");
            test.display.Dispose();
        }
        var area=All(editor).Single(c=>c.AccessibleName=="화면 미리보기");
        var list=All(editor).Single(c=>c.AccessibleName=="위젯 목록");
        var caption=All(editor).OfType<TextBox>().First(t=>t.Parent is Panel);
        void Pointer(Control control,string operation,Point point)=>
            Raise(control,"OnMouse"+operation,new MouseEventArgs(MouseButtons.Left,1,point.X,point.Y,0));
        Point Center(int x,int y)=>new((17+110*x+55)*3/4,(12+96*y+48)*3/4);
        void Drag(Point from,Point to){Pointer(area,"Down",from);Pointer(area,"Move",to);Pointer(area,"Up",to);}
        void Restore(string json){view.Data=Deck.Decode(json);editor.Sync();}
        const int First=PanelLayout.Buttons;
        Drag(Center(3,1),Center(4,1));
        Check(editor.Parts[First].Area==PanelLayout.Cells(4,1,1,1)&&editor.Parts[First+1].Area==PanelLayout.Cells(3,1,1,1));
        Check(view.Compose().SequenceEqual(editor.Parts)&&view.Draft==null);
        Click(editor,"실행 취소");
        Check(editor.Parts[First].Area==PanelLayout.Cells(3,1,1,1));
        editor.SelectPart(First);
        caption.Text="테";caption.Text="테스트";
        Check(view.Data.Profiles[0].Tiles[0].Name=="테스트");
        Click(editor,"실행 취소");
        Check(view.Data.Profiles[0].Tiles[0].Name=="브라우저"&&caption.Text=="브라우저");
        Click(editor,"다시 실행");Check(view.Data.Profiles[0].Tiles[0].Name=="테스트");
        Click(editor,"실행 취소");
        // Delete, add, copy and paste buttons of one profile without touching the others.
        string plainDeck=view.Data.Encode();
        // The Delete key removes the selected item once. In a text field it belongs to the text.
        bool Delete(Control focus,long state=0){
            var key=Message.Create(focus.Handle,0x100,(IntPtr)(int)Keys.Delete,(IntPtr)state);
            object[] call=[key,Keys.Delete];
            return (bool)typeof(Editor).GetMethod("ProcessCmdKey",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance)!.Invoke(editor,call)!;
        }
        editor.SelectPart(First);
        Check(!Delete(caption)&&view.Data.Encode()==plainDeck);
        Check(Delete(area,1L<<30)&&view.Data.Encode()==plainDeck);
        Check(Delete(area)&&editor.Parts[First].Hidden);
        string once=view.Data.Encode();
        Delete(area);Check(view.Data.Encode()==once);
        Click(editor,"실행 취소");Check(view.Data.Encode()==plainDeck);
        editor.SelectPart(PanelLayout.Clock);Delete(area);Check(editor.Parts[PanelLayout.Clock].Hidden);
        Delete(area);Check(editor.Parts[PanelLayout.Clock].Hidden);
        Click(editor,"실행 취소");Check(view.Data.Encode()==plainDeck);
        editor.SelectPart(PanelLayout.Profiles);Delete(area);Check(view.Data.Encode()==plainDeck);
        editor.SelectPart(First);
        Pointer(area,"Down",Center(3,1));Delete(area);Check(view.Data.Encode()==plainDeck);Pointer(area,"Up",Center(3,1));
        Click(editor,"버튼 삭제");
        Check(view.Data.Profiles[0].Tiles[0].Empty&&editor.Parts[First].Hidden&&!view.Data.Profiles[1].Tiles[0].Empty);
        editor.AddProfileButton();
        Check(view.Data.Profiles[0].Tiles[0] is {Name:"새 버튼",Action:1}&&editor.Parts[First].Area==PanelLayout.Cells(3,1,1,1));
        editor.SelectPart(First+1);Click(editor,"버튼 복사");
        editor.SelectPart(First);Click(editor,"붙여넣기");
        Check(view.Data.Profiles[0].Tiles[0]==view.Data.Profiles[0].Tiles[1]);
        Restore(plainDeck);
        // The bundled typefaces load, and characters they lack fall back to a Windows font.
        Check(Fonts.Ready&&Fonts.For("13:48 CPU")=="latin"&&Fonts.For("계산기 1 × 1")=="korean"&&Fonts.For("漢")=="Malgun Gothic");
        Check(string.Concat("＋−›‹·•…—×°℃".Where(c=>Fonts.For(c.ToString())=="Malgun Gothic")) is var missing&&(missing==""?true:throw new Exception("missing "+missing)));
        // Files from before the Mercury palette get the new defaults. Colors the user picked stay.
        var unstyled=System.Text.Json.Nodes.JsonNode.Parse(plainDeck)!;
        unstyled.AsObject().Remove("Style");
        var oldPart=unstyled["Layout"]![4]!;oldPart["Fill"]="#222231";oldPart["Accent"]="#72D6C1";oldPart["Radius"]=16;
        unstyled["Layout"]![5]!["Accent"]="#123456";
        unstyled["Profiles"]![0]!["Tiles"]![0]!["Fill"]="#403954";unstyled["Profiles"]![0]!["Tiles"]![1]!["Fill"]="#112233";
        var restyled=Deck.Decode(unstyled.ToJsonString());
        Check(restyled.Layout[4] is {Fill:"#1E1E2A",Accent:"#9CB4E8",Radius:12}&&restyled.Layout[5].Accent=="#123456");
        Check(restyled.Profiles[0].Tiles[0].Fill=="#35364A"&&restyled.Profiles[0].Tiles[1].Fill=="#112233");
        Check(Deck.Decode(restyled.Encode()).Encode()==restyled.Encode());
        // Pinned buttons stay in every profile. Unpinned items belong to one profile.
        editor.SelectPart(First);editor.TogglePin(First);
        int pinnedSlot=Array.FindIndex(view.Data.Layout,x=>x.Interaction?.Name=="브라우저");
        Check(pinnedSlot>=PanelLayout.Extra&&view.Data.Profiles[0].Tiles[0].Empty&&view.Pinned(pinnedSlot));
        Part At(int profile,int n)=>PanelLayout.Compose(view.Data.Layout,view.Data.Profiles[profile])[n];
        Check(At(1,pinnedSlot)==At(0,pinnedSlot)&&!At(1,pinnedSlot).Hidden);
        editor.TogglePin(pinnedSlot);
        Check(!view.Pinned(pinnedSlot)&&!At(0,pinnedSlot).Hidden&&At(1,pinnedSlot).Hidden&&At(2,pinnedSlot).Hidden);
        Check(Deck.Decode(view.Data.Encode()).Encode()==view.Data.Encode());
        editor.TogglePin(PanelLayout.Clock);
        Check(!At(0,0).Hidden&&At(1,0).Hidden);
        Click(editor,"작업");editor.ToggleWidget(PanelLayout.Clock);
        editor.UpdatePart(editor.Parts[0] with{Design=2});
        Check(At(2,0) is {Hidden:false,Design:2}&&At(0,0).Design==0&&At(1,0).Hidden);
        // A new widget belongs to the profile on screen until it is pinned. A pinned button is shared at once.
        string filled=view.Data.Encode();
        Click(editor,"기본");editor.ToggleWidget(PanelLayout.Calendar);
        Check(!view.Pinned(PanelLayout.Calendar)&&!At(0,PanelLayout.Calendar).Hidden&&At(1,PanelLayout.Calendar).Hidden&&At(2,PanelLayout.Calendar).Hidden);
        Check(view.Data.Layout[PanelLayout.Calendar].Hidden&&Deck.Decode(view.Data.Encode()).Encode()==view.Data.Encode());
        editor.TogglePin(PanelLayout.Calendar);Check(view.Pinned(PanelLayout.Calendar)&&At(1,PanelLayout.Calendar)==At(0,PanelLayout.Calendar));
        Restore(filled);
        Check(PanelLayout.Create(PanelLayout.Extra,PanelLayout.Extra) is var shared);
        Part[] withButton=[..editor.Parts];int pinned=view.Allocate(withButton,PanelLayout.Extra);
        for(int k=PanelLayout.Buttons;k<withButton.Length;k++)if(!withButton[k].Hidden){
            withButton[pinned]=shared with{Area=withButton[k].Area,Hidden=false};break;
        }
        view.FitButtons(withButton);PanelLayout.Store(view.Data,0,withButton);editor.Sync();
        Check(view.Pinned(pinned)&&!At(1,pinned).Hidden);
        Restore(filled);
        // Widgets may fill the whole panel. The buttons stay stored and return once there is room.
        Part[] full=[..editor.Parts];int made=0;
        for(int k=0;k<PanelLayout.Cols*PanelLayout.Rows;k++){
            var spot=PanelLayout.Cell(k);
            if(full.Take(PanelLayout.Buttons).Any(x=>!x.Hidden&&x.Area.IntersectsWith(spot)))continue;
            int slot=view.Allocate(full,PanelLayout.Frame);full[slot]=PanelLayout.Defaults[slot] with{Area=spot,Hidden=false};made++;
        }
        view.FitButtons(full);
        Check(made>0&&PanelLayout.FreeCount(full)==0&&full.Skip(PanelLayout.Buttons).All(x=>x.Hidden)&&view.LayoutError(full)==null);
        var tilesBefore=view.Data.Profiles[0].Tiles.Select(t=>t with{}).ToArray();
        PanelLayout.Store(view.Data,0,full);editor.Sync();
        Check(view.Data.Profiles[0].Tiles.SequenceEqual(tilesBefore)&&Deck.Decode(view.Data.Encode()).Encode()==view.Data.Encode());
        Check(At(1,PanelLayout.Buttons).Hidden==false&&Enumerable.Range(0,PanelLayout.Buttons).All(i=>!PanelLayout.Repeatable(i)||At(1,i).Hidden));
        using(var bmp=new Bitmap(editor.Width,editor.Height)){editor.DrawToBitmap(bmp,new(0,0,bmp.Width,bmp.Height));bmp.Save(Path.Combine(dir,"full-panel.png"));}
        // With a copied button this would open a menu on the screen.
        typeof(Editor).GetField("copied",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance)!.SetValue(editor,null);
        editor.AddProfileButton();Check(view.Compose().Skip(PanelLayout.Buttons).All(x=>x.Hidden));
        Restore(filled);
        // A photo can be as large as the free area, by dragging its corner and by typing the size.
        Part[] single=[..PanelLayout.Defaults.Select((x,i)=>x with{Hidden=i!=PanelLayout.Profiles&&i!=PanelLayout.Frame})];
        single[PanelLayout.Frame]=single[PanelLayout.Frame] with{Area=PanelLayout.Cells(0,0,1,1)};
        view.Data=new Deck{Layout=single};editor.Sync();editor.SelectPart(PanelLayout.Frame);
        Drag(new((17+110-8)*3/4,(12+96-8)*3/4),Center(8,4));
        Check(editor.Parts[PanelLayout.Frame].Area==PanelLayout.Cells(0,0,9,5)&&Deck.Decode(view.Data.Encode()).Encode()==view.Data.Encode());
        var sizes=All(editor).OfType<Stepper>().Where(x=>x.Maximum is 9 or 6&&x.Value is 9 or 5).ToArray();
        Check(sizes.Length>=2);
        using(var bmp=new Bitmap(editor.Width,editor.Height)){editor.DrawToBitmap(bmp,new(0,0,bmp.Width,bmp.Height));bmp.Save(Path.Combine(dir,"large-photo.png"));}
        Restore(filled);Click(editor,"작업");
        // The media widget is pinned, so it cannot move over another profile's own clock.
        var mediaArea=editor.Parts[1].Area;
        editor.ToggleWidget(PanelLayout.Clock);
        editor.SelectPart(1);editor.UpdatePart(editor.Parts[1] with{Area=PanelLayout.Cells(0,0,3,2)});
        Check(editor.Parts[1].Area==mediaArea);
        Click(editor,"기본");Check(editor.Parts[0] is {Hidden:false,Design:0});
        editor.TogglePin(PanelLayout.Clock);
        Check(view.Data.Profiles.All(x=>!x.Own.ContainsKey(0))&&!At(1,0).Hidden&&At(1,0)==At(0,0));
        editor.ToggleWidget(pinnedSlot);
        Check(view.Data.Profiles.All(x=>x.Own.Count==0)&&view.Data.Layout[pinnedSlot].Hidden);
        for(int undoSteps=0;undoSteps<20;undoSteps++)if(view.Data.Encode()!=plainDeck)Click(editor,"실행 취소");
        Check(view.Data.Encode()==plainDeck);
        Restore(plainDeck);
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
        {
            string keep=view.Data.Encode();
            editor.Preset(0);
            Check(view.LayoutError(editor.Parts)==null);
            editor.UpdatePart(editor.Parts[8] with{Asset=animation});
            Check(Deck.Decode(view.Data.Encode()).Layout[8].Asset==animation);
            for(int w=1;w<=3;w++)for(int h=1;h<=3;h++){
                editor.UpdatePart(editor.Parts[8] with{Area=PanelLayout.Cells(0,0,w,h)});
                Check(editor.Parts[8].Area==PanelLayout.Cells(0,0,w,h));
            }
            editor.UpdatePart(editor.Parts[8] with{Asset=""});
            editor.Preset(0);Snap(editor,"frames");
            editor.Preset(1);Check(!editor.Parts[12].Hidden);Snap(form,"calendar");
            for(int i=0;i<60;i++)view.widgets.Record(sample with{Cpu=25+(int)(20*Math.Sin(i/4d)),Ram=60+(int)(10*Math.Cos(i/6d))});
            editor.Preset(2);Check(editor.Parts[0].Design==1);Snap(form,"styles");
            Restore(keep);
        }
        if(unity.Length>0){
            view.Data.Profiles[0].Tiles[0].Style=2;view.Data.Profiles[0].Tiles[0].Radius=17;
            editor.Sync();editor.SelectPart(First);
            var original=view.Data.Profiles[0].Tiles[0] with{};
            editor.ApplyProgram(unity[0]);
            var tile=view.Data.Profiles[0].Tiles[0];
            Check(tile.Name==unity[0].Name && tile.Image!="" && tile.Style==0 && tile.Icon==0 &&
                tile.Target==AppCatalog.Prefix+unity[0].Id && tile.Radius==17 && tile.Fill==original.Fill);
            view.Data.Save();
            Check(Deck.Decode(File.ReadAllText(Deck.FileName)).Profiles[0].Tiles[0]==tile);
            Snap(form,"app-button");Snap(editor,"button");
            Click(editor,"실행 취소");
            Check(view.Data.Profiles[0].Tiles[0]==original);
            editor.ApplyProgram(new InstalledApp("Unity","",unity[0].Path));
            Check(view.Data.Profiles[0].Tiles[0].Image!="" && view.Data.Profiles[0].Tiles[0].Target==unity[0].Path);
        }
        void Contact(int msg,int x,int y)=>form.HandleContact(msg,7,8192,form.PointToScreen(new Point(x,y)));
        Check(Deck.Decode("{}").Layout.SequenceEqual(PanelLayout.Defaults));
        {
            string keep=view.Data.Encode();
            void Drop(int widget,int x,int y){
                int row=widget==First?PanelLayout.Gallery.Length:Array.IndexOf(PanelLayout.Gallery,widget);
                Pointer(list,"Down",new Point(62,78+36*row));
                Point dest=list.PointToClient(area.PointToScreen(Center(x,y)));
                Pointer(list,"Move",dest);Pointer(list,"Up",dest);
            }
            Drop(8,7,3);
            Check(editor.Parts[8].Area==PanelLayout.Cells(7,3,1,1)&&!editor.Parts[8].Hidden);
            Drag(Center(7,3),Center(8,3));
            Check(editor.Parts[8].Area==PanelLayout.Cells(8,3,1,1));
            Drop(8,0,0);Check(editor.Parts[8].Area==PanelLayout.Cells(8,3,1,1));
            var coords=All(editor).OfType<Stepper>().Take(2).ToArray();
            Check(coords[0].Maximum==9&&coords[0].Value==9&&coords[1].Maximum==6);
            Snap(editor,"right-edge");
            // An occupied last row rejects the drop, but the numeric control must still allow row 6.
            Drop(8,8,5);
            Check(coords[0].Value==9&&coords[1].Value==4);
            editor.SelectPart(PanelLayout.Profiles);
            Check(coords[0].Value==4&&coords[1].Value==6);
            editor.SelectPart(8);
            // Column 9, row 6 belongs to the profile bar, so the value is refused and restored.
            Check(coords[1].Maximum==6);coords[1].Value=6;
            Check(coords[1].Value==4&&editor.Parts[8].Area==PanelLayout.Cells(8,3,1,1));
            Check(view.LayoutError(editor.Parts)==null);
            Drop(8,7,3);
            Drop(8,3,4);Drop(8,4,4);
            Drop(PanelLayout.Calendar,5,3);
            Check(view.LayoutError(editor.Parts)==null&&PanelLayout.FreeCount(editor.Parts)==19);
            Snap(editor,"filled");
            var saved=Deck.Decode(view.Data.Encode());
            PanelLayout.Store(saved,0,editor.Parts);
            saved=Deck.Decode(saved.Encode());
            foreach(var profile in saved.Profiles){
                var composed=PanelLayout.Compose(saved.Layout,profile);
                Check(PanelLayout.Error(composed)==null);
                Check(composed.Skip(PanelLayout.Buttons).Count(b=>!b.Hidden)==Math.Min(PanelLayout.FreeCount(composed),profile.Tiles.Count(t=>!t.Empty)));
                // The photos were dropped into the first profile only.
                Check(composed[8].Hidden==(profile!=saved.Profiles[0]));
            }
            Drop(8,3,1);
            Check(!editor.Parts[14].Hidden);
            editor.UpdatePart(editor.Parts[14] with{Asset=animation,Caption="GIF"});
            Drop(PanelLayout.Extra,4,1);
            Check(editor.Parts[15].Interaction!=null);
            editor.UpdatePart(editor.Parts[15] with{Interaction=link with{Name="웹사이트"}});
            PanelLayout.Store(saved,0,editor.Parts);
            saved=Deck.Decode(saved.Encode());
            Check(saved.Profiles[0].Own[14].Asset==animation&&saved.Profiles[0].Own[8].Asset==""&&saved.Layout[14].Hidden&&saved.Layout[15].Interaction?.Target==link.Target);
            Snap(editor,"interaction");
            Check(view.Data.Encode()==saved.Encode());
            Pointer(area,"Down",Center(3,1));Pointer(area,"Up",Center(3,1));
            Check(caption.Text=="GIF");
            caption.Text="두 번째 사진";
            Check(editor.Parts[14].Caption==caption.Text&&editor.Parts[8].Caption=="");
            editor.ToggleWidget(14);Check(editor.Parts[14].Hidden);
            Drop(8,3,1);
            Check(!editor.Parts[14].Hidden&&editor.Parts[14].Asset==""&&editor.Parts[15].Interaction?.Target==link.Target);
            // A new profile button dropped on an occupied cell pushes the old one to a free cell.
            editor.Preset(2);
            int shown=editor.Parts.Skip(First).Count(x=>!x.Hidden);
            Drop(First,3,1);
            Check(editor.Parts[First+16].Area==PanelLayout.Cells(3,1,1,1)&&!editor.Parts[First].Hidden&&editor.Parts.Skip(First).Count(x=>!x.Hidden)==shown+1);
            Drop(First,0,0);Check(editor.Parts.Skip(First).Count(x=>!x.Hidden)==shown+1);
            Restore(keep);
        }
        {
            string keep=view.Data.Encode();
            editor.SelectPart(4);
            editor.UpdatePart(editor.Parts[4] with{Accent="#6EDAC4",Plain=false});
            Snap(editor,"layout");
            editor.ToggleWidget(0);
            Check(editor.Parts[0].Hidden);Snap(editor,"library");
            editor.ToggleWidget(0);Check(editor.Parts[0]==PanelLayout.Defaults[0]);
            void DragPart(int x,int y,int endX,int endY)=>Drag(new(x,y),new(endX,endY));
            DragPart(508,57,343,57);
            Check(editor.Parts[4].Area.X==347&&editor.Parts[3].Area.X==567);
            DragPart(420,76,333,76);
            Check(editor.Parts[4].Area.Width<220&&PanelLayout.Error(editor.Parts)==null);
            DragPart(302,117,381,45);
            Check(editor.Parts[PanelLayout.Buttons].Area==PanelLayout.Cells(4,0,1,1));
            Check(PanelLayout.Error(editor.Parts)==null);
            var copy=Deck.Decode(new Deck{Layout=editor.Parts[..PanelLayout.Buttons]}.Encode());
            Check(copy.Layout.SequenceEqual(editor.Parts[..PanelLayout.Buttons]));
            Contact(582,400,70);Contact(583,400,70);Check(view.widgets.Details==1);
            view.CancelGesture();
            editor.SelectPart(2);
            var blocked=editor.Parts[2].Area;
            editor.UpdatePart(editor.Parts[2] with{Area=PanelLayout.Cells(0,3,3,1)});
            Check(editor.Parts[2].Area==blocked);
            editor.UpdatePart(editor.Parts[2] with{Hidden=true});
            Check(PanelLayout.Error(editor.Parts)==null&&PanelLayout.Hit(editor.Parts,new(110,455))==-1);
            Restore(keep);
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
        Click(editor,"저장");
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
        CheckWidgets(dir,sample);
        CheckGuides(dir);
        CheckPhotos(dir);
        CheckActions(dir);
        Check(MemoryCleanup.TestCurrentProcess());
        File.WriteAllText(Path.Combine(dir,"ok.txt"),"passed");
    }
    // The balance, dusk clock, app volume and focus timer widgets.
    static void CheckWidgets(string dir,Metrics sample){
        const int Balance=PanelLayout.Balance,Dusk=PanelLayout.Dusk,Mixer=PanelLayout.Mixer,Focus=PanelLayout.Focus;
        static void Check(bool ok,[System.Runtime.CompilerServices.CallerLineNumber]int line=0){if(!ok)throw new Exception("widget check failed at line "+line);}
        // Files written before these widgets existed keep every item.
        var old=new Deck();
        old.Layout[Balance-1]=old.Layout[Balance-1] with{Hidden=false,Caption="마지막 프레임"};
        var json=System.Text.Json.Nodes.JsonNode.Parse(old.Encode())!;
        Check(json["Layout"]!.AsArray().Count==Balance);
        foreach(var part in json["Layout"]!.AsArray()){part!.AsObject().Remove("Work");part.AsObject().Remove("Rest");}
        var read=Deck.Decode(json.ToJsonString());
        Check(read.Layout.SequenceEqual(old.Layout)&&read.Layout[Focus] is {Work:25,Rest:5,Hidden:true});

        var deck=new Deck();
        void Put(int id,Rectangle area)=>deck.Layout[id]=PanelLayout.Defaults[id] with{Area=area,Hidden=false};
        for(int i=0;i<=PanelLayout.Ram;i++)deck.Layout[i]=deck.Layout[i] with{Hidden=true};
        Put(Dusk,PanelLayout.Cells(0,0,3,2));Put(Balance,PanelLayout.Cells(3,0,3,2));
        Put(Mixer,PanelLayout.Cells(6,0,3,2));Put(Focus,PanelLayout.Cells(0,2,2,2));
        Check(PanelLayout.Error(deck.Layout)==null&&Deck.Decode(deck.Encode()).Encode()==deck.Encode());
        using var editor=new Editor(deck);
        var view=editor.display;var widgets=view.widgets;var form=view.Window;
        form.Bounds=new(1920,0,1024,600);_=form.Handle;
        void Save(string name){
            using var bmp=new Bitmap(1024,600);form.DrawToBitmap(bmp,new(0,0,1024,600));bmp.Save(Path.Combine(dir,name+".png"));
        }
        void Touch(int msg,int x,int y)=>form.HandleContact(msg,7,8192,form.PointToScreen(new Point(x,y)));
        void Tap(int x,int y,bool longPress=false){Touch(582,x,y);if(longPress)view.touchStart-=700;Touch(583,x,y);}
        for(int i=0;i<60;i++)widgets.Record(sample with{Cpu=45.2+20*Math.Sin(i/4d)+9*Math.Sin(i/1.7),Gpu=62,Ram=58.4+6*Math.Cos(i/6d)});
        // Apps that play come first, system sounds last, and several sessions of one app share a row.
        var merged=AppVolumes.Merge([new(AppVolumes.SystemSounds,100,false),new("Chrome",20,true,false),new("Discord",54,false),new("Chrome",30,false)]);
        widgets.ShowApps(merged);
        Check(widgets.Apps.Select(a=>a.Name).SequenceEqual(new[]{"Chrome","Discord",AppVolumes.SystemSounds})&&widgets.Apps[0] is {Percent:30,Muted:false});
        Check(AppVolumes.Short("Google Chrome","chrome")=="Chrome"&&AppVolumes.Short("","game")=="game"&&AppVolumes.Short("Steam Client","x")=="Steam Client");
        var calls=new List<(string,int?,bool)>();
        widgets.ApplyApp=(name,percent,mute)=>{lock(calls)calls.Add((name,percent,mute));};
        long now=1000;int chimes=0;
        widgets.Focus.Now=()=>now;view.Chime=()=>chimes++;
        (string,int?,bool)[] Sent(int count,(string,int?,bool)? last=null){
            var wait=System.Diagnostics.Stopwatch.StartNew();
            while(wait.ElapsedMilliseconds<2000){Application.DoEvents();lock(calls)if(calls.Count>=count&&(last==null||calls[^1]==last))break;System.Threading.Thread.Sleep(5);}
            lock(calls){var copy=calls.ToArray();calls.Clear();return copy;}
        }
        // Nothing runs in edit mode.
        Tap(120,300);Touch(582,850,47);Touch(583,850,47);Tap(700,47);
        Check(!widgets.Focus.Active&&widgets.Apps[0] is {Percent:30,Muted:false}&&calls.Count==0);
        view.CancelGesture();view.Editing=false;Save("widgets");
        // Drag the first slider to half. The swipe must not change the profile.
        int start=677+5+104,row=12+5+30;
        Touch(582,start+45,row);Touch(581,start+60,row);Touch(583,start+75,row);
        Check(widgets.Apps[0].Percent==50&&view.Current==0&&!widgets.Sliding);
        // Values on the way may be sent first. The last one is what counts.
        Check(Sent(1,("Chrome",50,false))[^1]==("Chrome",50,false));
        Tap(700,row+61);Check(widgets.Apps[1] is {Muted:true,Percent:54}&&Sent(1).SequenceEqual([("Discord",null,true)]));
        Save("widgets-muted");
        Tap(700,row+61);Check(!widgets.Apps[1].Muted);Sent(1);
        // A long press on the slider must not open the touch editor.
        Touch(582,start+45,row);view.StartHome();Touch(583,start+45,row);Sent(1);
        view.CancelGesture();
        Tap(500,100);Check(widgets.Metric==1);Tap(500,100);Tap(500,100);Check(widgets.Metric%3==0);
        // Start, pause, continue, rest and finish.
        var timer=widgets.Focus;
        Tap(120,300);Check(timer is {Running:true,Seconds:1500});
        now+=528000;timer.Poll();Check(timer.Seconds==972);Save("widgets-focus");
        Tap(120,300);now+=600000;timer.Poll();Check(!timer.Running&&timer.Active&&timer.Seconds==972);
        Tap(120,300);now+=972000;timer.Poll();Check(timer is {Resting:true,Running:true,Seconds:300}&&chimes==1);Save("widgets-rest");
        now+=300000;timer.Poll();Check(!timer.Active&&chimes==2);
        Tap(120,300);Tap(120,300,true);Check(!timer.Active);
        // Choose the length on the panel. It is stored three seconds after the last tap.
        Tap(120,300,true);Check(timer.Draft==25&&view.Home==null);
        Tap(180,300);Tap(180,300);Tap(60,300);Check(timer.Draft==30);Save("widgets-length");
        now+=3000;timer.Poll();
        Check(timer.Draft==null&&view.Data.Layout[Focus].Work==30&&Deck.Decode(File.ReadAllText(Deck.FileName)).Layout[Focus].Work==30);
        view.Editing=true;view.CancelGesture();
        // Sunrise and sunset in Seoul: 07:43 and 17:17 in December, 05:11 and 19:56 in June.
        bool Near(double hour,int h,int m)=>Math.Abs(hour-h-m/60d)<.2;
        var winter=Widgets.Daylight(new(2026,12,18));var summer=Widgets.Daylight(new(2026,6,21));
        Check(Near(winter.Rise,7,43)&&Near(winter.Set,17,17)&&Near(summer.Rise,5,11)&&Near(summer.Set,19,56));
        using(var sheet=new Bitmap(1000,400))using(var g=Graphics.FromImage(sheet)){
            Art.Quality(g);g.Clear(Art.Night);
            int n=0;
            foreach(var (hour,w,h) in new[]{(8.2,320,182),(12.5,320,182),(17.1,320,182),(17.6,320,182),(23.5,320,182),(15.5,320,86)}){
                var state=g.Save();g.TranslateTransform(10+n%3*330,10+n/3*192);
                widgets.Dusk(g,PanelLayout.Defaults[Dusk],w,h,new DateTime(2026,12,18).AddHours(hour));g.Restore(state);n++;
            }
            sheet.Save(Path.Combine(dir,"widgets-dusk.png"));
        }
        // Every size and design draws without an error.
        using(var sheet=new Bitmap(1024,600))using(var g=Graphics.FromImage(sheet)){
            Art.Quality(g);
            foreach(int id in new[]{Balance,Dusk,Mixer,Focus})for(int design=0;design<3;design++)for(int w=PanelLayout.Min[id].Width;w<=990;w+=110)for(int h=96;h<=576;h+=96)
                widgets.Paint(g,id,PanelLayout.Defaults[id] with{Area=new(0,0,w,h),Design=design,Hidden=false,Radius=design*24});
        }
        Part[] small=[..deck.Layout];
        void Small(int id,int x,int y,int w,int h,int design)=>small[id]=small[id] with{Area=PanelLayout.Cells(x,y,w,h),Design=design,Hidden=false};
        Small(Dusk,0,0,2,1,0);Small(Balance,2,0,2,1,2);Small(Mixer,4,0,3,1,0);Small(Focus,7,0,1,1,0);
        view.Draft=small;Save("widgets-small");
        Small(Dusk,0,0,2,2,2);Small(Balance,2,0,2,2,1);Small(Mixer,4,0,3,2,1);Small(Focus,7,0,2,2,1);
        view.Draft=small;Save("widgets-designs");view.Draft=null;
        editor.SelectPart(Focus);
        using(var bmp=new Bitmap(editor.Width,editor.Height)){
            static void Prepare(Control root){_=root.Handle;foreach(Control child in root.Controls)Prepare(child);}
            Prepare(editor);editor.DrawToBitmap(bmp,new(0,0,bmp.Width,bmp.Height));bmp.Save(Path.Combine(dir,"widgets-editor.png"));
        }
        view.Editing=false;Touch(582,600,400);view.StartHome();Touch(583,600,400);Tap(76,565);Save("widgets-gallery");
        Tap(900,30);Save("widgets-gallery2");
        view.CancelGesture();view.Dispose();
        CheckAudio(dir);
    }
    // Play silence so this process has its own session, and change only that one.
    static void CheckAudio(string dir){
        using var wave=new MemoryStream();
        using(var w=new BinaryWriter(wave,System.Text.Encoding.ASCII,true)){
            w.Write("RIFF"u8);w.Write(36+16000);w.Write("WAVEfmt "u8);w.Write(16);w.Write((short)1);w.Write((short)1);
            w.Write(8000);w.Write(16000);w.Write((short)2);w.Write((short)16);w.Write("data"u8);w.Write(16000);w.Write(new byte[16000]);
        }
        wave.Position=0;
        using var sound=new System.Media.SoundPlayer(wave);
        using var volumes=new AppVolumes();
        AppVolume[] Read()=>Task.Run(volumes.Read).GetAwaiter().GetResult();
        sound.PlayLooping();System.Threading.Thread.Sleep(400);
        var apps=Read();
        string result="no session";
        if(Array.Find(apps,a=>a.Name=="MercuryDeck") is AppVolume own){
            void Set(int percent,bool mute)=>Task.Run(()=>volumes.Set(own.Name,percent,mute)).GetAwaiter().GetResult();
            try{
                Set(37,true);
                var changed=Read();
                var now=Array.Find(changed,a=>a.Name==own.Name);
                if(now is not {Percent:37,Muted:true})throw new Exception("app volume was not applied: "+now);
                foreach(var other in apps)if(other.Name!=own.Name&&Array.Find(changed,a=>a.Name==other.Name) is AppVolume same&&same.Percent!=other.Percent)throw new Exception("another app changed");
                result="applied";
            }finally{Set(own.Percent,own.Muted);}
        }
        sound.Stop();
        File.WriteAllText(Path.Combine(dir,"audio.txt"),$"{result}: {apps.Length} apps");
    }
    static void CheckGuides(string dir){
        static void Check(bool ok,[System.Runtime.CompilerServices.CallerLineNumber]int line=0){if(!ok)throw new Exception("guide check failed at line "+line);}
        static void Prepare(Control root){_=root.Handle;foreach(Control child in root.Controls)Prepare(child);}
        string record=Path.Combine(Deck.Folder,"guide.txt");
        File.Delete(record);
        var deck=new Deck();
        deck.Layout[PanelLayout.Mixer]=PanelLayout.Defaults[PanelLayout.Mixer] with{Hidden=false,Area=PanelLayout.Cells(3,1,3,2)};
        deck.Layout[PanelLayout.Focus]=PanelLayout.Defaults[PanelLayout.Focus] with{Hidden=false,Area=PanelLayout.Cells(6,1,2,2)};
        using var editor=new Editor(deck);Prepare(editor);
        string before=deck.Encode();
        Check(!Guide.Seen("editor")&&!Guide.Seen("panel"));
        using var probe=new Bitmap(1,1);using var measure=Graphics.FromImage(probe);Art.Quality(measure);
        Editor.Tour Open(){editor.StartTour();var t=editor.Controls.OfType<Editor.Tour>().Single();_=t.Handle;return t;}
        var tour=Open();var guide=tour.Guide;
        Check(Guide.Seen("editor")); // Closing the window halfway does not bring it back.
        Check(guide.Fits(measure));
        for(int n=1;;n++){
            Check(tour.ClientRectangle.Contains(guide.Card));
            using(var bmp=new Bitmap(tour.Width,tour.Height)){tour.DrawToBitmap(bmp,tour.ClientRectangle);bmp.Save(Path.Combine(dir,$"tour-{n:00}.png"));}
            if(n==guide.Count)break;
            guide.Press(0);Check(guide.Index==n);
        }
        guide.Press(1);Check(guide.Index==guide.Count-2);guide.Press(0);
        guide.Press(0);
        Check(Guide.Seen("editor")&&!Guide.Seen("panel")&&!editor.Controls.OfType<Editor.Tour>().Any()&&editor.display.Data.Encode()==before);
        // Skipping also ends the tour, and it can be opened again.
        tour=Open();tour.Guide.Press(2);Check(!editor.Controls.OfType<Editor.Tour>().Any());
        var view=editor.display;var form=view.Window;form.Bounds=new(1920,0,1024,600);_=form.Handle;
        view.Editing=false;view.StartGuide();Check(Guide.Seen("panel"));
        var panel=view.Guide!;
        Check(panel.Fits(measure)&&panel.Count==10);
        void Touch(int x,int y){var p=form.PointToScreen(new Point(x,y));form.HandleContact(582,7,8192,p);form.HandleContact(583,7,8192,p);}
        for(int n=1;;n++){
            var card=panel.Card;
            Check(new Rectangle(0,0,1024,600).Contains(card));
            using(var bmp=new Bitmap(1024,600)){form.DrawToBitmap(bmp,new(0,0,1024,600));bmp.Save(Path.Combine(dir,$"touch-{n:00}.png"));}
            // The card itself does nothing. Only the buttons and the lit area move on.
            Touch(card.X+12,card.Y+12);Check(panel.Index==n-1);
            Touch(card.Right-60,card.Bottom-50);
            if(n==panel.Count)break;
            Check(panel.Index==n&&view.Guide==panel);
        }
        Check(view.Guide==null&&Guide.Seen("panel")&&!view.widgets.Focus.Active&&view.Current==0&&view.Data.Encode()==before);
        // Widgets that are not on screen are not explained.
        Check(Guide.PanelPages(new Deck().Layout).All(p=>p.Title!="앱별 음량"));
        view.StartGuide();view.CancelGesture();Check(view.Guide==null);
        view.Dispose();File.Delete(record);
    }
    // Cropping, rotation, the full-screen view and looping video.
    static void CheckPhotos(string dir){
        static void Check(bool ok,[System.Runtime.CompilerServices.CallerLineNumber]int line=0){if(!ok)throw new Exception("photo check failed at line "+line);}
        static void Pump(Func<bool> until,int limit=6000){
            var wait=System.Diagnostics.Stopwatch.StartNew();
            while(!until()&&wait.ElapsedMilliseconds<limit){Application.DoEvents();System.Threading.Thread.Sleep(4);}
        }
        const int Frame=PanelLayout.Frame;
        // However a filled picture is turned, zoomed or moved, it leaves no gap in its frame.
        foreach(var picture in new[]{new SizeF(400,300),new SizeF(300,900)})foreach(var area in new[]{new SizeF(100,86),new SizeF(320,86),new SizeF(1024,600)})
        foreach(int angle in new[]{0,17,45,90,200,315})foreach(int zoom in new[]{100,230})foreach(int x in new[]{-1000,0,640})foreach(int y in new[]{-300,1000}){
            var at=FrameArt.Place(picture,area,PanelLayout.Defaults[Frame] with{Angle=angle,Zoom=zoom,PanX=x,PanY=y},true);
            double r=angle*Math.PI/180;
            for(int k=0;k<4;k++){
                double cx=(k%2*2-1)*area.Width/2,cy=(k/2*2-1)*area.Height/2;
                Check(Math.Abs(cx*Math.Cos(r)+cy*Math.Sin(r)-at.X)<=picture.Width*at.Scale/2+.01&&Math.Abs(-cx*Math.Sin(r)+cy*Math.Cos(r)-at.Y)<=picture.Height*at.Scale/2+.01);
            }
        }
        // Settings from earlier versions have no crop. Values outside the limits are refused.
        var plain=System.Text.Json.Nodes.JsonNode.Parse(new Deck().Encode())!;
        foreach(var part in plain["Layout"]!.AsArray())foreach(string key in new[]{"Zoom","PanX","PanY","Angle"})part!.AsObject().Remove(key);
        Check(Deck.Decode(plain.ToJsonString()).Layout.SequenceEqual(new Deck().Layout));
        var wrong=new Deck();wrong.Layout[Frame]=wrong.Layout[Frame] with{Zoom=50};Check(PanelLayout.Error(wrong.Layout)!=null);

        // A large photo with a colored mark in each corner, stored sideways like a phone does.
        string photo=Path.Combine(dir,"photo.jpg"),sideways=Path.Combine(dir,"sideways.jpg");
        using(var bmp=new Bitmap(3200,2400)){
            using(var g=Graphics.FromImage(bmp)){
                Art.Quality(g);
                using var sky=new LinearGradientBrush(new Rectangle(0,0,3200,2400),Art.C("#2f3768"),Art.C("#d9b0c6"),60f);g.FillRectangle(sky,0,0,3200,2400);
                for(int k=0;k<4;k++)g.FillEllipse(Art.Brush(new[]{Color.Crimson,Color.Gold,Color.SeaGreen,Color.DodgerBlue}[k]),k%2*2400+100,k/2*1600+100,600,600);
                Art.Text(g,"사진",new(0,800,3200,800),600,Color.White);
            }
            bmp.Save(photo,System.Drawing.Imaging.ImageFormat.Jpeg);
            var note=(System.Drawing.Imaging.PropertyItem)System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(typeof(System.Drawing.Imaging.PropertyItem));
            note.Id=0x112;note.Type=3;note.Len=2;note.Value=[6,0];bmp.SetPropertyItem(note);
            bmp.Save(sideways,System.Drawing.Imaging.ImageFormat.Jpeg);
        }
        using(var turned=FrameArt.Open(FrameArt.Import(sideways)))Check(turned.Picture!.Size==new Size(2400,3200));
        // Red for a second, then blue, rendered by Windows without sound.
        string movie=Path.Combine(dir,"movie.mp4");
        File.WriteAllBytes(movie,[]);
        Task.Run(async()=>{
            var film=new Windows.Media.Editing.MediaComposition();
            foreach(var color in new[]{Windows.UI.Color.FromArgb(255,220,30,30),Windows.UI.Color.FromArgb(255,30,30,220)})
                film.Clips.Add(Windows.Media.Editing.MediaClip.CreateFromColor(color,TimeSpan.FromSeconds(1)));
            await film.RenderToFileAsync(await Windows.Storage.StorageFile.GetFileFromPathAsync(movie),Windows.Media.Editing.MediaTrimmingPreference.Fast,
                Windows.Media.MediaProperties.MediaEncodingProfile.CreateMp4(Windows.Media.MediaProperties.VideoEncodingQuality.Vga));
        }).GetAwaiter().GetResult();
        string broken=Path.Combine(dir,"broken.mp4");File.WriteAllText(broken,"not a video");
        bool refused=false;try{FrameArt.Import(broken);}catch(InvalidDataException){refused=true;}
        Check(refused);
        string still=FrameArt.Import(photo),video=FrameArt.Import(movie);
        string frames=Path.Combine(Deck.Folder,"Frames");
        Check(video==movie&&Directory.GetFiles(frames).All(f=>!VideoClip.IsVideo(f)));
        // Videos copied by earlier versions still open. A missing original is reported.
        string old=new string('A',64)+".mp4";File.Copy(movie,Path.Combine(frames,old),true);
        using(FrameArt.Open(old)){}
        File.Delete(Path.Combine(frames,old));
        bool gone=false;try{FrameArt.Open(Path.Combine(dir,"gone.mp4"));}catch(FileNotFoundException){gone=true;}
        Check(gone);
        // Larger than 1 GB, with a name that needs care in an address. The padding is a valid, empty MP4 box.
        string big=Path.Combine(dir,"큰 영상 #1 100% & a+b.mp4");File.Copy(movie,big,true);
        try{
            using(var file=File.Open(big,FileMode.Open)){
                long end=file.Length,size=1300L*1024*1024;file.Position=end;
                byte[] head=[0,0,0,1,(byte)'f',(byte)'r',(byte)'e',(byte)'e',..BitConverter.GetBytes(size).Reverse()];
                file.Write(head);file.SetLength(end+size);
            }
            var took=System.Diagnostics.Stopwatch.StartNew();
            Check(FrameArt.Import(big)==big&&new FileInfo(big).Length>1024L*1024*1024&&took.Elapsed.TotalSeconds<5);
            Check(Deck.Decode(new Deck{Layout=[..new Deck().Layout.Select((x,i)=>i==Frame?x with{Asset=big}:x)]}.Encode()).Layout[Frame].Asset==big);
        }finally{File.Delete(big);}

        var deck=new Deck();
        deck.Layout[Frame]=deck.Layout[Frame] with{Hidden=false,Area=PanelLayout.Cells(3,1,2,2),Asset=still};
        deck.Layout[Frame+1]=deck.Layout[Frame+1] with{Hidden=false,Area=PanelLayout.Cells(5,1,3,2),Asset=video};
        Check(PanelLayout.Error(deck.Layout)==null);
        using var editor=new Editor(deck);
        var view=editor.display;var form=view.Window;form.Bounds=new(1920,0,1024,600);_=form.Handle;
        view.Editing=false;
        Bitmap Shot(string? name=null){
            var bmp=new Bitmap(1024,600);form.DrawToBitmap(bmp,new(0,0,1024,600));
            if(name!=null)bmp.Save(Path.Combine(dir,name+".png"));
            return bmp;
        }
        void Tap(int x,int y){var p=form.PointToScreen(new Point(x,y));form.HandleContact(582,7,8192,p);form.HandleContact(583,7,8192,p);}
        Color At(int x,int y){using var bmp=Shot();return bmp.GetPixel(x,y);}
        bool Red(Color c)=>c.R>180&&c.B<80;bool Blue(Color c)=>c.B>180&&c.R<80;
        var film=new Point(17+5*110+165,12+96+96);
        Shot().Dispose();
        Pump(()=>Red(At(film.X,film.Y)));Check(Red(At(film.X,film.Y)));
        Pump(()=>Blue(At(film.X,film.Y)));Check(Blue(At(film.X,film.Y)));
        Pump(()=>Red(At(film.X,film.Y)));Check(Red(At(film.X,film.Y))); // It starts over.
        var clip=view.widgets.Photo(Frame+1)!;
        Check(!clip.Sound);
        // Open: smooth growth, sound on, whole panel covered.
        Tap(film.X,film.Y);Check(view.Viewing&&clip.Sound&&view.Current==0);
        Pump(()=>view.ViewProgress>=1);
        Pump(()=>clip.Picture!.Width>600);
        // A 4:3 video is 800 wide at the full height, with even margins.
        foreach(var corner in new Point[]{new(116,3),new(907,3),new(116,596),new(907,596)}){var c=At(corner.X,corner.Y);Check(Red(c)||Blue(c));}
        foreach(int x in new[]{50,107,916,980})Check(At(x,300).ToArgb()==Art.Night.ToArgb());
        Check(clip.Picture!.Width==640);
        // Two taps bring up the playback bar, and the video stays large.
        static bool Wait(int ms){var end=Environment.TickCount64+ms;while(Environment.TickCount64<end){Application.DoEvents();System.Threading.Thread.Sleep(5);}return true;}
        void Two(){Tap(500,250);Tap(505,255);}
        void Slide(double from,double to){
            Point X(double f)=>form.PointToScreen(new Point(DisplayView.BarTrack.X+(int)(f*DisplayView.BarTrack.Width),DisplayView.BarTrack.Y));
            form.HandleContact(582,7,8192,X(from));form.HandleContact(581,7,8192,X((from+to)/2));Wait(150);form.HandleContact(581,7,8192,X(to));form.HandleContact(583,7,8192,X(to));
        }
        var button=new Point(DisplayView.BarPlay.X+28,DisplayView.BarPlay.Y+28);
        Check(!view.BarShown);Two();Check(view.BarShown);Wait(500);Check(view.Viewing&&view.ViewProgress==1&&clip.Sound&&view.BarShown);
        Tap(button.X,button.Y);Check(!clip.Playing&&clip.Held);
        // While paused, moving the knob shows the picture at that moment: blue in the second half, red in the first.
        Slide(.4,.8);Pump(()=>Blue(At(500,300)));Check(Blue(At(500,300))&&!clip.Playing&&Math.Abs(clip.Clip!.Position/clip.Clip.Length-.8)<.05);
        Shot("view-bar").Dispose();
        Slide(.8,.2);Pump(()=>Red(At(500,300)));Check(Red(At(500,300))&&!clip.Playing&&view.Viewing);
        Wait(4600);Check(view.BarShown); // It stays while paused.
        Tap(button.X,button.Y);Check(clip.Playing&&!clip.Held);
        Slide(.2,.3);Check(clip.Playing);
        Wait(4600);Check(!view.BarShown&&view.Viewing); // It leaves by itself while playing.
        Two();Check(view.BarShown);Wait(400);Two();Check(!view.BarShown);Wait(400);Check(view.Viewing);
        // One tap still shrinks the video, also with the bar open and the video paused.
        Two();Wait(400);Tap(button.X,button.Y);Check(clip.Held);
        Tap(500,250);Check(view.Viewing&&view.ViewProgress==1);Pump(()=>view.ViewProgress<1);Check(!view.BarShown&&!clip.Sound&&!clip.Held);
        Pump(()=>!view.Viewing);Pump(()=>clip.Playing);Check(clip.Playing);
Check(!view.Viewing&&view.ViewProgress==0);
        // The photo, with pictures of the animation on the way and the time one step takes.
        Tap(400,200);Check(view.Viewing);
        double before=0;int steps=0;bool rising=true;
        var cost=new System.Diagnostics.Stopwatch();
        for(int n=0;view.ViewProgress<1;n++){
            double now=view.ViewProgress;rising&=now>=before;before=now;
            cost.Start();using(var bmp=Shot())cost.Stop();
            steps++;Application.DoEvents();
        }
        Check(rising&&steps>=8);
        File.WriteAllText(Path.Combine(dir,"viewer.txt"),$"{steps} steps, {cost.Elapsed.TotalMilliseconds/steps:0.0} ms each");
        Shot("view-full").Dispose();
        // A second tap during the animation turns back from the same size.
        Tap(500,300);Pump(()=>view.ViewProgress<.7);Shot("view-shrink").Dispose();
        double mid=view.ViewProgress;Tap(500,300);Check(Math.Abs(view.ViewProgress-mid)<.12&&view.Viewing);
        Pump(()=>view.ViewProgress>=1);
        // Swiping the large photo does not change the profile.
        var from=form.PointToScreen(new Point(800,300));
        form.HandleContact(582,7,8192,from);form.HandleContact(581,7,8192,form.PointToScreen(new Point(300,300)));form.HandleContact(583,7,8192,form.PointToScreen(new Point(300,300)));
        Check(view.Current==0);Pump(()=>!view.Viewing);Check(!view.Viewing);
        // A crop in the cell does not cut the enlarged photo: the marks in all four corners show.
        view.Data.Layout[Frame]=view.Data.Layout[Frame] with{Zoom=300,PanX=900,PanY=-900};
        Tap(400,200);Pump(()=>view.ViewProgress>=1);
        using(var bmp=Shot("view-whole")){
            Check(bmp.GetPixel(20,300).ToArgb()==Art.Night.ToArgb()&&bmp.GetPixel(1003,300).ToArgb()==Art.Night.ToArgb());
            for(int k=0;k<4;k++){
                var mark=new[]{Color.Crimson,Color.Gold,Color.SeaGreen,Color.DodgerBlue}[k];var c=bmp.GetPixel(112+(k%2*2400+400)/4,(k/2*1600+400)/4);
                Check(Math.Abs(c.R-mark.R)+Math.Abs(c.G-mark.G)+Math.Abs(c.B-mark.B)<40);
            }
        }
        view.CancelGesture();Check(!view.Viewing);
        // Crop and rotation in the frame, the touch view and the PC dialog.
        view.Data.Layout[Frame]=view.Data.Layout[Frame] with{Angle=100,Zoom=160,PanX=400,PanY=-700};
        Check(Deck.Decode(view.Data.Encode()).Layout[Frame]==view.Data.Layout[Frame]);
        Shot("view-cropped").Dispose();
        using(var art=FrameArt.Open(still))using(var dialog=new Editor.PhotoEditor(view.Data.Layout[Frame],art,view.widgets.DefaultPhoto)){
            static void Prepare(Control root){_=root.Handle;foreach(Control child in root.Controls)Prepare(child);}
            Prepare(dialog);
            Check(dialog.Result==view.Data.Layout[Frame]);
            var canvas=dialog.Controls.Cast<Control>().Single(c=>c.AccessibleName=="사진 위치");
            void Mouse(string name,int x,int y,int wheel=0)=>canvas.GetType().GetMethod(name,System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance)!.Invoke(canvas,[new HandledMouseEventArgs(wheel==0?MouseButtons.Left:MouseButtons.None,1,x,y,wheel)]);
            dialog.Change(dialog.Result with{Angle=90,Zoom=100,PanX=0,PanY=0});
            // Turned a quarter, the free side of the photo runs up and down the screen.
            Mouse("OnMouseDown",360,200);Mouse("OnMouseMove",360,230);
            Check(dialog.Result is {PanX:>0,PanY:0});
            Mouse("OnMouseMove",360,2000);Check(dialog.Result.PanX==1000);
            Mouse("OnMouseWheel",360,200,120);Check(dialog.Result.Zoom==110);
            for(int k=0;k<4;k++)dialog.Rotate(90);Check(dialog.Result.Angle==90);
            dialog.Change(dialog.Result with{Angle=345,Zoom=130,PanX=-200});
            using var bmp=new Bitmap(dialog.Width,dialog.Height);dialog.DrawToBitmap(bmp,new(0,0,bmp.Width,bmp.Height));bmp.Save(Path.Combine(dir,"view-dialog.png"));
        }
        // Photos and GIFs that were added before can be picked again. Videos and damaged files cannot.
        string damaged=Path.Combine(frames,new string('B',64)+".img");File.WriteAllText(damaged,"not a photo");
        File.SetLastWriteTimeUtc(Path.Combine(frames,still),DateTime.UtcNow.AddHours(1));
        var library=FrameArt.Library();
        Check(library[0].Name==still&&library.Any(f=>f.FullName==damaged)&&library.All(f=>!VideoClip.IsVideo(f.Name)));
        using(var dialog=new Editor.PhotoLibrary(still)){
            Check(dialog.Picked==still);
            dialog.StartPosition=FormStartPosition.Manual;dialog.Location=new(-4000,-4000);dialog.Show();
            Pump(()=>dialog.Loaded==library.Length);Check(dialog.Loaded==library.Length);
            dialog.Select(Array.FindIndex(library,f=>f.FullName==damaged));Check(dialog.Picked==null);
            dialog.Select(0);Check(dialog.Picked==still);
            using var bmp=new Bitmap(dialog.Width,dialog.Height);dialog.DrawToBitmap(bmp,new(0,0,bmp.Width,bmp.Height));bmp.Save(Path.Combine(dir,"photo-library.png"));
        }
        File.Delete(damaged);
        // A video on a profile that is not shown stops.
        view.Editing=true;editor.TogglePin(Frame+1);view.Current=1;editor.Sync();Shot().Dispose();
        Pump(()=>!clip.Playing,1500);Check(!clip.Playing);
        view.Current=0;editor.Sync();Pump(()=>clip.Playing,1500);Check(clip.Playing);
        editor.SelectPart(Frame);
        using(var bmp=new Bitmap(editor.Width,editor.Height)){
            static void Prepare(Control root){_=root.Handle;foreach(Control child in root.Controls)Prepare(child);}
            Prepare(editor);editor.DrawToBitmap(bmp,new(0,0,bmp.Width,bmp.Height));bmp.Save(Path.Combine(dir,"view-editor.png"));
        }
        view.Dispose();
    }
    // Typing text, running several actions, and following the app in front. Nothing is sent to Windows here.
    static void CheckActions(string dir){
        static void Check(bool ok,[System.Runtime.CompilerServices.CallerLineNumber]int line=0){if(!ok)throw new Exception("action check failed at line "+line);}
        static void Prepare(Control root){_=root.Handle;foreach(Control child in root.Controls)Prepare(child);}
        void Save(Control c,string name){using var bmp=new Bitmap(c.Width,c.Height);c.DrawToBitmap(bmp,new(0,0,c.Width,c.Height));bmp.Save(Path.Combine(dir,name+".png"));}
        // Every UTF-16 unit goes down and up as it is. Line breaks and tabs become keys.
        var keys=Actions.BuildText("가a\r\n\t😀").Select(k=>k.Data.Key).ToArray();
        Check(keys.Length==12&&keys.Select((k,n)=>(k.Flags&2)==(n%2==0?0u:2u)).All(x=>x));
        Check(keys[0] is {Code:0,Scan:'가',Flags:4}&&keys[2] is {Scan:'a',Flags:4}&&keys[4] is {Code:(ushort)Keys.Enter,Flags:0}&&keys[6].Code==(ushort)Keys.Tab);
        Check(keys[8].Scan==0xD83D&&keys[10].Scan==0xDE00);
        Check(Actions.Validate(new Tile{Action=4})!=null&&Actions.Validate(new Tile{Action=4,Target=new('a',2001)})!=null&&Actions.Validate(new Tile{Action=4,Target=" "})==null);
        Check(Actions.Validate(new Tile{Action=5})!=null&&Actions.Validate(new Tile{Action=5,Steps=[new(4,"a"),new(2,"nope")]})!.StartsWith("2번째"));

        var copy=new Step(3,Shortcut:Keys.Control|Keys.C,Wait:300);
        var say=new Step(4,"안녕하세요\n두 번째 줄",Wait:200);
        var page=new Step(2,"https://example.test/a",Wait:1500);
        Step[] steps=[copy,page,say];
        var deck=new Deck{Apps=[new("game.exe","게임",1),new("code.exe","편집기",2)]};
        var tiles=deck.Profiles[0].Tiles;
        tiles[0]=new Tile{Name="작업 시작",Icon=7,Action=5,Steps=steps};
        tiles[1]=new Tile{Name="인사",Icon=5,Action=4,Target="안녕하세요"};
        tiles[2]=new Tile{Name="다른 묶음",Icon=6,Action=5,Steps=[say]};
        var again=Deck.Decode(deck.Encode());
        Check(again.Profiles[0].Tiles[0].Steps!.SequenceEqual(steps)&&again.Apps.SequenceEqual(deck.Apps)&&again.Follow&&again.Encode()==deck.Encode());
        // Files from earlier versions have none of these settings. Broken ones are refused.
        var old=System.Text.Json.Nodes.JsonNode.Parse(new Deck().Encode())!;
        Check(!old.ToJsonString().Contains("Steps"));
        old.AsObject().Remove("Apps");old.AsObject().Remove("Follow");
        Check(Deck.Decode(old.ToJsonString()) is {Follow:true,Apps.Length:0});
        foreach(var broken in new[]{new Deck{Apps=[new("a.exe","",3)]},new Deck{Apps=[new(" ","",0)]}}){
            bool refused=false;try{Deck.Decode(broken.Encode());}catch(InvalidDataException){refused=true;}Check(refused);
        }

        using var editor=new Editor(deck);Prepare(editor);
        var view=editor.display;var form=view.Window;form.Bounds=new(1920,0,1024,600);_=form.Handle;
        view.Editing=false;
        var sent=new List<Tile>();IntPtr work=new(111),front=work;bool held=false;string? error=null;
        view.shortcuts.Foreground=()=>front;view.shortcuts.Held=_=>held;
        view.shortcuts.Send=t=>{sent.Add(t);return t.Name;};
        view.runner.Send=t=>{sent.Add(t);return error;};
        var parts=view.Compose();
        int Id(string name)=>Array.FindIndex(parts,p=>p.Interaction?.Name==name);
        void Tap(int id){
            var p=form.PointToScreen(new Point(parts[id].Area.X+50,parts[id].Area.Y+40));
            form.HandleContact(582,7,8192,p);form.HandleContact(583,7,8192,p);
        }
        // Text goes through the same queue as shortcuts.
        Tap(Id("인사"));view.shortcuts.Poll(Environment.TickCount64+200);
        Check(sent.Count==1&&sent[0] is {Action:4,Target:"안녕하세요"});sent.Clear();
        // Steps run in order with their waits. A page may bring another window forward.
        var run=view.runner;int start=Id("작업 시작");
        Tap(start);Check(run.Active&&run.Runs(start,0)&&!run.Runs(start,1));
        long now=Environment.TickCount64+300;
        held=true;run.Poll(now);Check(sent.Count==0);held=false;
        run.Poll(now);Check(sent.Count==1&&sent[0].Action==3);
        run.Poll(now+299);Check(sent.Count==1);
        run.Poll(now+300);Check(sent.Count==2&&sent[1] is {Action:2,Target:"https://example.test/a"});
        using(var bmp=new Bitmap(1024,600)){form.DrawToBitmap(bmp,new(0,0,1024,600));bmp.Save(Path.Combine(dir,"steps-running.png"));}
        front=new(222);run.Poll(now+1799);Check(sent.Count==2);
        // Wait for a window that can take the text, then finish.
        front=form.Handle;run.Poll(now+1800);Check(sent.Count==2&&run.Active);
        front=new(222);run.Poll(now+1900);Check(sent.Count==3&&sent[2].Action==4&&!run.Active);
        // The first keys never go to a window that came forward by itself.
        sent.Clear();front=work;Tap(start);front=new(333);run.Poll(Environment.TickCount64+300);Check(sent.Count==0&&!run.Active);
        // The same button stops it. Another one does not interrupt it.
        front=work;Tap(start);Tap(Id("다른 묶음"));Check(run.Runs(start,0));Tap(start);Check(!run.Active);
        // An error stops the rest. So does opening the editor.
        error="실패";Tap(start);run.Poll(Environment.TickCount64+300);Check(sent.Count==1&&!run.Active);error=null;
        Tap(start);view.Editing=true;run.Poll(Environment.TickCount64+300);Check(sent.Count==1&&!run.Active);
        Tap(start);Check(!run.Active);view.Editing=false;
        // Windows that never accept keys end the run.
        front=IntPtr.Zero;Tap(start);run.Poll(Environment.TickCount64+3500);Check(!run.Active&&sent.Count==1);front=work;

        // Following the app in front.
        string app="explorer.exe";long time=100000;
        view.follower.Front=()=>app;view.CancelGesture();
        void See(string name,int wait=1000){
            Settle();app=name;view.follower.Poll(time+=400);view.follower.Poll(time+=wait);Settle();
        }
        void Settle(){
            var limit=System.Diagnostics.Stopwatch.StartNew();
            while(!view.Idle&&limit.ElapsedMilliseconds<2000){Application.DoEvents();System.Threading.Thread.Sleep(4);}
            Check(view.Idle);
        }
        See("explorer.exe");Check(view.Current==0);
        See("GAME.EXE");Check(view.Current==1);
        See("",5000);Check(view.Current==1);
        See("explorer.exe",300);Check(view.Current==1);See("game.exe");Check(view.Current==1);
        See("explorer.exe");Check(view.Current==0);
        See("game.exe");See("code.exe");Check(view.Current==2);See("explorer.exe");Check(view.Current==0);
        // A profile chosen by hand stays when the app is left.
        See("game.exe");view.Current=2;See("game.exe");Check(view.Current==2);See("explorer.exe");Check(view.Current==2);
        view.Current=0;See("other.exe");
        // The old profile slides out even when it is not next to the new one.
        app="code.exe";view.follower.Poll(time+=400);Check(view.Current==2&&!view.Idle);
        using(var bmp=new Bitmap(1024,600)){form.DrawToBitmap(bmp,new(0,0,1024,600));bmp.Save(Path.Combine(dir,"follow-slide.png"));}
        See("other.exe");Check(view.Current==0);
        view.Data.Follow=false;See("game.exe");Check(view.Current==0);view.Data.Follow=true;
        view.Editing=true;app="code.exe";view.follower.Poll(time+=1000);Check(view.Current==0);
        // Reading the real windows must work, and the deck itself never counts.
        Check(FrontApp.Exe(form.Handle)==""&&FrontApp.Running().All(a=>a.Exe.EndsWith(".exe",StringComparison.OrdinalIgnoreCase)&&a.Name!=""));

        // The PC editor.
        editor.Sync();editor.SelectPart(Id("작업 시작"));Save(editor,"steps-editor");
        editor.SelectPart(Id("인사"));Save(editor,"text-editor");
        using(var dialog=new Editor.StepEditor(steps,WebButtons.Installed())){
            Prepare(dialog);Check(dialog.Steps.SequenceEqual(steps));Save(dialog,"steps-dialog");
            dialog.Select(2);Save(dialog,"steps-dialog-text");Check(dialog.Steps.SequenceEqual(steps));
            dialog.Shift(-1);Check(dialog.Steps[1]==say&&dialog.Steps[2]==page);
            dialog.Add(1);Check(dialog.Steps.Count==4&&dialog.Steps[2].Action==1);
            dialog.Accept();Check(dialog.DialogResult!=DialogResult.OK);Save(dialog,"steps-dialog-error");
            dialog.Change(dialog.Steps[2] with{Target=Environment.ProcessPath!});dialog.Accept();Check(dialog.DialogResult==DialogResult.OK);
            while(dialog.Steps.Count<Step.Most)dialog.Add(4);
            dialog.Add(4);Check(dialog.Steps.Count==Step.Most);Save(dialog,"steps-dialog-full");
        }
        using(var dialog=new Editor.StepEditor([],[])){Prepare(dialog);Save(dialog,"steps-dialog-empty");dialog.Add(4);Check(dialog.Steps.Count==1);}
        using(var dialog=new Editor.RuleEditor(deck.Apps,true,1)){
            Prepare(dialog);dialog.Add("GAME.exe","중복");Check(dialog.Rules.Count==2);
            dialog.Add("chat.exe","메신저");Check(dialog.Rules[2] is {Exe:"chat.exe",Profile:1}&&dialog.Follow);Prepare(dialog);Save(dialog,"follow-dialog");
        }
        using(var wide=new Stepper{Maximum=600,Tenths=true}){
            wide.Value=15;Check(wide.Controls[0].Text=="1.5");
            wide.Controls[0].Text="2.3";typeof(Stepper).GetMethod("Commit",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance)!.Invoke(wide,null);Check(wide.Value==23);
        }
        view.Dispose();
    }
}
