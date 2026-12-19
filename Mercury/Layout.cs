using System.Drawing.Drawing2D;

record Part(Rectangle Area,string Fill="#1E1E2A",string Ink="#EDEDF3",string Accent="#9CB4E8",int Radius=12,bool Hidden=false,bool Plain=false,int FontPercent=100,string Picture="",int Design=0,string Asset="",Tile? Interaction=null,string Caption="",int Work=25,int Rest=5,int Zoom=100,int PanX=0,int PanY=0,int Angle=0){
    public int Font(int size)=>(int)Math.Round(size*FontPercent/100d);
    public Color Text=>Art.C(Ink);
    public Color Highlight=>Art.C(Accent);
    public Color Background=>Art.C(Fill);
}

static class PanelLayout {
    public const int Clock=0,Media=1,Volume=2,Cpu=3,Ram=5,Reserved=6,Profiles=7,Frame=8,Calendar=12,Dial=13,Extra=14,Balance=Extra+Cols*Rows,Dusk=Balance+1,Mixer=Dusk+1,Focus=Mixer+1,Buttons=Focus+1;
    public static readonly string[] Names=["시계 · 날짜","미디어","음량","CPU","GPU","RAM","","프로필 표시줄","프레임 1","프레임 2","프레임 3","프레임 4","달력","아날로그 시계",..Enumerable.Range(5,Balance-Extra).Select(i=>$"프레임 {i}"),"시스템 잔고","해 지는 시계","앱별 음량","집중 타이머"];
    public static bool Repeatable(int id)=>id is >=Frame and <Calendar or >=Extra and <Balance;
    public static int Allocate(Part[] parts,int template){
        if(template==Buttons)return Array.FindIndex(parts,Buttons,p=>p.Interaction!.Empty);
        if(!Repeatable(template))return template;
        for(int i=template;i<Buttons;i++)if(Repeatable(i)&&parts[i].Hidden)return i;
        return -1;
    }
    public static Part Create(int template,int id)=>template is Extra or Buttons
        ?Defaults[Extra] with{Interaction=new Tile{Name="새 버튼",Icon=31,Action=1}}
        :Defaults[id];
    public static bool Optional(int id)=>id is >=0 and <=Ram or >=Frame and <Buttons;
    public static readonly int[] Gallery=[Clock,Dusk,Dial,Calendar,Focus,Media,Volume,Mixer,Cpu,Cpu+1,Ram,Balance,Frame,Extra];
    public static readonly Part[] Templates=[
        new(new(16,16,320,262),"#34264E","#FFFFFF"),
        new(new(16,278,320,150),Accent:"#4B4876"),
        new(new(16,428,320,58)),
        new(new(348,16,220,120)),new(new(568,16,220,120)),new(new(788,16,220,120)),
        new(new(16,500,320,84),Accent:"#C3C3CC",Hidden:true),
        new(new(348,528,660,56),Ink:"#FFFFFF",Accent:"#5266EB",Radius:40),
        new(new(0,0,W,H),Hidden:true),new(new(0,0,W,H),Hidden:true),
        new(new(0,0,W,H),Hidden:true),new(new(0,0,W,H),Hidden:true),
        new(new(0,0,2*W,2*H),Hidden:true),
        new(new(0,0,2*W,2*H),Hidden:true),
        ..Enumerable.Repeat(new Part(new(0,0,W,H),Hidden:true),Balance-Extra),
        new(new(0,0,3*W,2*H),Hidden:true),new(new(0,0,3*W,2*H),"#2A2848",Accent:"#AEA8E0",Hidden:true),
        new(new(0,0,3*W,2*H),Hidden:true),new(new(0,0,2*W,2*H),Hidden:true)
    ];
    public const int Cols=9,Rows=6,W=110,H=96,Left=17,Top=12;
    public static Rectangle Cells(int x,int y,int w,int h)=>new(Left+x*W,Top+y*H,w*W,h*H);
    public static string Span(Rectangle r)=>$"{r.Width/W} × {r.Height/H}";
    static readonly Rectangle[] Initial=[
        Cells(0,0,3,2),Cells(0,2,3,2),Cells(0,4,3,1),
        Cells(3,0,2,1),Cells(5,0,2,1),Cells(7,0,2,1),
        Cells(0,5,3,1),Cells(3,5,6,1),Cells(3,4,1,1),Cells(4,4,1,1),Cells(5,4,1,1),Cells(6,4,1,1),Cells(7,3,2,2),Cells(7,3,2,2),..Enumerable.Repeat(Cells(3,4,1,1),Balance-Extra),
        Cells(3,1,3,2),Cells(0,0,3,2),Cells(3,1,3,2),Cells(6,1,2,2)];
    public static readonly Part[] Defaults=Templates.Select((p,i)=>p with{Area=Initial[i]}).ToArray();
    public static readonly Size[] Min=[new(W,H),new(2*W,H),new(2*W,H),new(W,H),new(W,H),new(W,H),new(2*W,H),new(3*W,H),new(W,H),new(W,H),new(W,H),new(W,H),new(W,H),new(W,H),..Enumerable.Repeat(new Size(W,H),Balance-Extra),new(2*W,H),new(2*W,H),new(3*W,H),new(W,H)];
    public static void Guides(Graphics g){
        using var line=new Pen(Color.FromArgb(65,Art.Soft),1);
        for(int y=0;y<Rows;y++)for(int x=0;x<Cols;x++)
            g.DrawRectangle(line,Rectangle.Inflate(Cells(x,y,1,1),-4,-4));
    }
    // Convert older pixel layouts without modifying the stored file.
    public static Part[] Align(Part[] parts){
        if(parts.Length==9)parts=[..parts.Take(6),..parts.Skip(7)];
        if(parts.Length<Buttons)parts=[..parts,..Defaults[parts.Length..]];
        parts[Reserved]=Defaults[Reserved];
        if(Error(parts)==null)return parts;
        var next=parts.Select((p,i)=>{
            var r=p.Area;
            if(r==Templates[i].Area)return p with{Area=Initial[i]};
            int w=Math.Clamp(Round(r.Width,W),Min[i].Width/W,Cols);
            int h=Math.Clamp(Round(r.Height,H),Min[i].Height/H,Rows);
            return p with{Area=Cells(Math.Clamp(Round(r.X-Left,W),0,Cols-w),Math.Clamp(Round(r.Y-Top,H),0,Rows-h),w,h)};
        }).ToArray();
        if(Error(next)==null)return next;
        return parts.Select((p,i)=>p with{Area=Initial[i]}).ToArray();
    }
    public static string? Error(Part[] parts){
        string Name(int i)=>parts[i].Interaction?.Name is {Length:>0} name?name:Label(i);
        if(parts.Length!=Buttons&&parts.Length!=Buttons+24)return "구성 요소 수가 맞지 않아요.";
        for(int i=0;i<parts.Length;i++){
            var p=parts[i];
            if(i>=Extra&&p is {Hidden:true})continue;
            if(p==null||p.Design is <0 or >2||p.Asset==null||p.FontPercent is <75 or >115||p.Picture==null||p.Radius is <0 or >48||p.Work is <1 or >180||p.Rest is <1 or >60||p.Zoom is <100 or >400||p.PanX is <-1000 or >1000||p.PanY is <-1000 or >1000||p.Angle is <0 or >359||i==Reserved&&!p.Hidden||i==Profiles&&p.Hidden||
                new[]{p.Fill,p.Ink,p.Accent}.Any(s=>s==null||s.Length!=7||s[0]!='#'||!s.Skip(1).All(Uri.IsHexDigit)))return "위젯 설정을 확인하세요.";
            var r=p.Area;
            if(i<Buttons&&p.Interaction!=null&&(!Repeatable(i)||!p.Interaction.Valid))return "버튼 설정을 확인하세요.";
            if(Repeatable(i)&&(r.Width>3*W||r.Height>3*H))return "프레임은 3 × 3까지 지원해요.";
            if(i>=Buttons&&r.IsEmpty)return "버튼을 놓을 빈칸이 부족해요.";
            if((i>=Buttons||p.Interaction!=null)&&r.Size!=new Size(W,H))return "버튼은 한 칸만 사용해요.";
            if((r.X-Left)%W!=0||(r.Y-Top)%H!=0||r.Width%W!=0||r.Height%H!=0||r.X is <0 or >1024||r.Y is <0 or >600||i<Buttons&&(r.Width<Min[i].Width||r.Height<Min[i].Height)||
                r.Width>1024-r.X||r.Height>600-r.Y)return Label(i)+" 영역이 화면을 벗어났어요.";
            if(p.Hidden)continue;
            for(int j=0;j<i;j++)if(!parts[j].Hidden&&r.IntersectsWith(parts[j].Area))
                return $"{Name(j)} · {Name(i)} 영역이 겹쳐요.";
        }
        if(FreeCount(parts)==0)return "버튼을 놓을 공간이 없어요.";
        return null;
    }
    public static string Label(int i)=>i<Buttons?Names[i]:$"버튼 {i-Buttons+1}";
    static readonly Rectangle[] Slots=Enumerable.Range(0,Cols*Rows).Select(n=>Cells(n%Cols,n/Cols,1,1)).ToArray();
    public static int FreeCount(Part[] parts){
        int count=Cols*Rows;
        for(int i=0;i<Buttons;i++)if(!parts[i].Hidden)count-=parts[i].Area.Width/W*(parts[i].Area.Height/H);
        return count;
    }
    public static Rectangle Cell(int n)=>Slots[n];
    public static int FreeCell(Part[] parts)=>Array.FindIndex(Slots,s=>!parts.Any(p=>!p.Hidden&&p.Area.IntersectsWith(s)));
    public static int FreeCells(Part[] parts)=>Math.Max(0,FreeCount(parts)-parts.Skip(Buttons).Count(p=>!p.Hidden));
    public static Part[] Compose(Part[] widgets,Profile profile){
        Part[] result=new Part[Buttons+profile.Tiles.Length];
        Array.Copy(widgets,result,Buttons);
        foreach(var own in profile.Own)result[own.Key]=own.Value;
        for(int n=0;n<profile.Tiles.Length;n++){
            int cell=profile.Cells[n];
            result[Buttons+n]=new(cell<0?Rectangle.Empty:Slots[cell],Interaction:profile.Tiles[n]);
        }
        FitButtons(result,profile);
        return result;
    }
    public static void FitButtons(Part[] parts,Profile profile){
        int available=FreeCount(parts);
        for(int n=0;n<profile.Tiles.Length;n++){
            int index=Buttons+n;
            var part=parts[index];
            bool hidden=part.Interaction!.Empty||part.Interaction.Stored||available<=0;
            if(!hidden)available--;
            if(part.Hidden!=hidden)parts[index]=part with{Hidden=hidden};
        }
        Reflow(parts);
    }
    public static void Reflow(Part[] parts){
        if(parts.Length==Buttons)return;
        Span<bool> taken=stackalloc bool[Cols*Rows];
        taken.Clear();
        for(int n=0;n<Slots.Length;n++)
            for(int j=0;j<Buttons;j++)
                if(!parts[j].Hidden&&parts[j].Area.IntersectsWith(Slots[n])){taken[n]=true;break;}
        for(int i=Buttons;i<parts.Length;i++){
            if(parts[i].Hidden)continue;
            int index=Array.IndexOf(Slots,parts[i].Area);
            if(index>=0&&!taken[index])taken[index]=true;
            else parts[i]=parts[i] with{Area=Rectangle.Empty};
        }
        for(int i=Buttons;i<parts.Length;i++){
            if(parts[i].Hidden||!parts[i].Area.IsEmpty)continue;
            int index=taken.IndexOf(false);
            if(index<0)return;
            parts[i]=parts[i] with{Area=Slots[index]};taken[index]=true;
        }
    }
    // A widget that no profile showed before belongs to the edited profile until the user pins it.
    // Pinned buttons have their own entry in the widget list and are shared from the start.
    static bool Fresh(Deck data,int profile,Part[] parts,int i)=>Optional(i)&&data.Layout[i].Hidden&&
        !data.Profiles[profile].Own.ContainsKey(i)&&parts[i] is {Hidden:false,Interaction:null};
    // Pinned items go to the shared layout, the others stay with the edited profile.
    public static void Store(Deck data,int profile,Part[] parts,bool pin=false){
        var me=data.Profiles[profile];
        if(!pin)for(int i=0;i<Buttons;i++)
            if(Fresh(data,profile,parts,i))foreach(var p in data.Profiles)p.Own[i]=Removed(i,parts[i]);
        var others=data.Profiles.Where(p=>p!=me).Select(p=>(Profile:p,Parts:Compose(data.Layout,p))).ToArray();
        Part[] shared=[..data.Layout];
        for(int i=0;i<Buttons;i++)
            if(me.Own.ContainsKey(i))me.Own[i]=parts[i];else shared[i]=parts[i];
        // Once every profile has removed an item, its ID can be used again.
        foreach(int i in me.Own.Keys.ToArray())
            if(data.Profiles.All(p=>!p.Own.TryGetValue(i,out var own)||own.Hidden))
                foreach(var p in data.Profiles)p.Own.Remove(i);
        data.Layout=shared;
        foreach(var (p,prior) in others){
            for(int i=0;i<Buttons;i++)prior[i]=p.Own.GetValueOrDefault(i)??shared[i];
            FitButtons(prior,p);
            SaveCells(p,prior);
        }
        for(int i=Buttons;i<parts.Length;i++)if(parts[i].Interaction is Tile tile)me.Tiles[i-Buttons]=tile;
        SaveCells(me,parts);
    }
    static void SaveCells(Profile p,Part[] parts){
        for(int i=Buttons;i<parts.Length;i++)
            if(!parts[i].Hidden)p.Cells[i-Buttons]=Array.IndexOf(Slots,parts[i].Area);
    }
    // A pinned item must also fit next to the items other profiles keep for themselves.
    public static string? Conflict(Deck data,int profile,Part[] parts,bool pin=false){
        for(int k=0;k<data.Profiles.Length;k++){
            var p=data.Profiles[k];
            if(k==profile||p.Own.Count==0)continue;
            var widgets=parts[..Buttons];
            foreach(int i in data.Profiles[profile].Own.Keys)widgets[i]=data.Layout[i];
            if(!pin)for(int i=0;i<Buttons;i++)if(Fresh(data,profile,parts,i))widgets[i]=data.Layout[i];
            foreach(var own in p.Own)widgets[own.Key]=own.Value;
            if(Error(widgets) is string error)return $"{Deck.Names[k]} 프로필 · {error}";
        }
        return null;
    }
    static Part Removed(int id,Part part)=>Repeatable(id)?Defaults[id]:part with{Hidden=true};
    public static void Unpin(Deck data,int profile,int id){
        var part=data.Layout[id];
        foreach(var p in data.Profiles)p.Own[id]=p==data.Profiles[profile]?part:Removed(id,part);
        data.Layout[id]=Removed(id,part);
    }
    public static string? Pin(Deck data,int profile,int id){
        var part=data.Profiles[profile].Own[id];
        for(int k=0;k<data.Profiles.Length;k++){
            var widgets=Compose(data.Layout,data.Profiles[k])[..Buttons];
            widgets[id]=part;
            if(Error(widgets) is string error)return $"{Deck.Names[k]} 프로필 · {error}";
        }
        foreach(var p in data.Profiles)p.Own.Remove(id);
        data.Layout[id]=part;
        return null;
    }
    static int Round(int n,int unit)=>(int)Math.Round((double)n/unit,MidpointRounding.AwayFromZero);
    public static Part[] Drag(Part[] start,int i,Point origin,Point p,bool scale){
        int dx=Round(p.X-origin.X,W)*W,dy=Round(p.Y-origin.Y,H)*H;
        var r=start[i].Area;
        Part[] next=[..start];
        int target=Hit(start,p);
        if(scale&&i<Buttons&&start[i].Interaction==null){
            r.Width=Math.Clamp(r.Width+dx,PanelLayout.Min[i].Width,Math.Min(Repeatable(i)?3*W:1024,1024-Left-r.X));
            r.Height=Math.Clamp(r.Height+dy,PanelLayout.Min[i].Height,Math.Min(Repeatable(i)?3*H:600,600-Top-r.Y));
        }else if(target>=0&&target!=i&&start[target].Area.Size==r.Size){
            next[target]=start[target] with{Area=r};r=start[target].Area;
        }else{
            r.X=Math.Clamp(r.X+dx,Left,1024-Left-r.Width);
            r.Y=Math.Clamp(r.Y+dy,Top,600-Top-r.Height);
        }
        next[i]=start[i] with{Area=r};
        if(i<Buttons)Reflow(next);
        return next;
    }
    public static Rectangle? FreeArea(Part[] parts,int id){
        bool Free(Rectangle r){
            for(int i=0;i<Buttons;i++)
                if(i!=id&&!parts[i].Hidden&&parts[i].Area.IntersectsWith(r))return false;
            return true;
        }
        var original=parts[id].Area;
        bool Vacant(Rectangle r)=>!parts.Skip(Buttons).Any(b=>!b.Hidden&&b.Area.IntersectsWith(r));
        if(Free(original)&&Vacant(original))return original;
        foreach(bool avoidButtons in new[]{true,false})
        foreach(var size in new[]{original.Size,Min[id]}){
            for(int y=Top;y<=600-size.Height;y+=H)
                for(int x=Left;x<=1024-size.Width;x+=W){
                    var r=new Rectangle(x,y,size.Width,size.Height);
                    if(Free(r)&&(!avoidButtons||Vacant(r)))return r;
                }
        }
        return null;
    }
    public static int Hit(Part[] parts,Point p)=>Array.FindLastIndex(parts,b=>!b.Hidden&&b.Area.Contains(p));
    // Drawing and touch both use the original 1024 x 600 coordinate space.
    public static Point Map(Part[] parts,int id,Point p){
        var r=Rectangle.Inflate(parts[id].Area,-5,-5);var d=Templates[id].Area;
        return new(d.X+Math.Clamp((p.X-r.X)*d.Width/r.Width,0,d.Width-1),d.Y+Math.Clamp((p.Y-r.Y)*d.Height/r.Height,0,d.Height-1));
    }
    public static void Draw(Graphics g,int id,Part part,Action paint){
        if(part.Hidden)return;
        var state=g.Save();
        var r=Rectangle.Inflate(part.Area,-5,-5);
        g.IntersectClip(r);
        g.TranslateTransform(r.X,r.Y);
        paint();
        g.Restore(state);
    }
}
