using System.Drawing.Drawing2D;

record Part(Rectangle Area,string Fill="#222231",string Ink="#EDEDF3",string Accent="#BDA3FC",int Radius=16,bool Hidden=false,bool Plain=false,int FontPercent=100,string Picture=""){
    public int Font(int size)=>(int)Math.Round(size*FontPercent/100d);
    public Color Text=>Art.C(Ink);
    public Color Highlight=>Art.C(Accent);
    public Color Background=>Art.C(Fill);
}

static class PanelLayout {
    public const int Clock=0,Media=1,Volume=2,Cpu=3,Ram=5,Grid=6,Page=7,Profiles=8;
    public static readonly string[] Names=["시계 · 날짜","미디어","음량","CPU","GPU","RAM","버튼 영역","페이지 이동","프로필 표시줄"];
    public static readonly Part[] Defaults=[
        new(new(16,16,320,262),"#34264E","#FFFFFF",Radius:18),
        new(new(16,278,320,150),"#2C283F",Accent:"#685997",Radius:18),
        new(new(16,428,320,58),"#2C283F",Radius:18),
        new(new(348,16,220,120)),new(new(568,16,220,120),Accent:"#72D6C1"),new(new(788,16,220,120),Accent:"#8EAEFF"),
        new(new(348,148,660,368)),new(new(16,500,320,84),Accent:"#C3C3CC"),
        new(new(348,528,660,56),Ink:"#FFFFFF",Accent:"#5266EB",Radius:28)
    ];
    public static readonly Size[] Min=[new(160,106),new(200,108),new(208,48),new(96,90),new(96,90),new(96,90),new(462,258),new(188,52),new(258,44)];
    public static string? Error(Part[] parts){
        if(parts.Length!=Defaults.Length)return "구성 요소 수가 맞지 않아요.";
        for(int i=0;i<parts.Length;i++){
            var p=parts[i];
            if(p==null||p.FontPercent is <75 or >115||p.Picture==null||p.Radius is <0 or >48||i>=Grid&&p.Hidden||
                new[]{p.Fill,p.Ink,p.Accent}.Any(s=>s==null||s.Length!=7||s[0]!='#'||!s.Skip(1).All(Uri.IsHexDigit)))return "위젯 설정을 확인하세요.";
            var r=p.Area;
            if(r.X is <0 or >1024||r.Y is <0 or >600||r.Width<Min[i].Width||r.Height<Min[i].Height||
                r.Width>1024-r.X||r.Height>600-r.Y)return Names[i]+" 영역이 화면을 벗어났어요.";
            if(p.Hidden)continue;
            for(int j=0;j<i;j++)if(!parts[j].Hidden&&r.IntersectsWith(parts[j].Area))
                return $"{Names[j]} · {Names[i]} 영역이 겹쳐요.";
        }
        return null;
    }
    public const int Step=8;
    public static int Snap(int n)=>Step*(int)Math.Round(n/(double)Step,MidpointRounding.AwayFromZero);
    public static Rectangle? FreeArea(Part[] parts,int id){
        bool Free(Rectangle r){
            for(int i=0;i<parts.Length;i++)
                if(i!=id&&!parts[i].Hidden&&parts[i].Area.IntersectsWith(r))return false;
            return true;
        }
        var original=parts[id].Area;
        if(Free(original))return original;
        foreach(var size in new[]{original.Size,Min[id]}){
            for(int y=0;y<=600-size.Height;y+=Step)
                for(int x=0;x<=1024-size.Width;x+=Step){
                    var r=new Rectangle(x,y,size.Width,size.Height);
                    if(Free(r))return r;
                }
        }
        return null;
    }
    public static int Hit(Part[] parts,Point p)=>Array.FindLastIndex(parts,b=>!b.Hidden&&b.Area.Contains(p));
    // Drawing and touch both use the original 1024 x 600 coordinate space.
    public static Point Map(Part[] parts,int id,Point p){
        var r=parts[id].Area;var d=Defaults[id].Area;
        return new(d.X+(p.X-r.X)*d.Width/r.Width,d.Y+(p.Y-r.Y)*d.Height/r.Height);
    }
    public static void Draw(Graphics g,int id,Part part,Action paint){
        if(part.Hidden)return;
        var state=g.Save();
        var r=part.Area;var d=Defaults[id].Area;
        g.IntersectClip(r);
        g.TranslateTransform(r.X,r.Y);
        g.ScaleTransform((float)r.Width/d.Width,(float)r.Height/d.Height);
        g.TranslateTransform(-d.X,-d.Y);
        paint();
        g.Restore(state);
    }
}
