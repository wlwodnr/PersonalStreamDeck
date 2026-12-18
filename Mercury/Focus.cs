using System.Drawing.Drawing2D;

// One timer for the whole deck. It keeps running while another profile is on screen.
sealed class FocusTimer {
    internal Func<long> Now=()=>Environment.TickCount64;
    internal Action<string>? Finished;
    internal Action<int>? Saved;
    long end,left,length,draftEnd;
    int restMinutes;
    public bool Active {get;private set;}
    public bool Running {get;private set;}
    public bool Resting {get;private set;}
    // Minutes being chosen on the touch panel. Saved a few seconds after the last tap.
    public int? Draft {get;private set;}
    long Left=>Running?Math.Max(0,end-Now()):left;
    public int Seconds=>(int)((Left+999)/1000);
    public float Share=>length==0?1:(float)Left/length;
    public void Toggle(Part part){
        if(!Active){restMinutes=part.Rest;Start(part.Work,false);}
        else if(Running){left=Left;Running=false;}
        else{end=Now()+left;Running=true;}
    }
    void Start(int minutes,bool rest){
        length=minutes*60000L;end=Now()+length;
        Active=Running=true;Resting=rest;
    }
    public void Reset(){Active=Running=Resting=false;left=length=0;}
    public void Edit(int minutes){Draft=Math.Clamp(minutes,5,180);draftEnd=Now()+3000;}
    // Steps stop at multiples of five minutes.
    public void Step(int direction)=>Edit(direction>0?(Draft!.Value/5+1)*5:(Draft!.Value-1)/5*5);
    public void Commit(){
        if(Draft is not int minutes)return;
        Draft=null;Saved?.Invoke(minutes);
    }
    public void Discard()=>Draft=null;
    public void Poll(){
        if(Draft!=null&&Now()>=draftEnd)Commit();
        if(!Running||Left>0)return;
        if(Resting){Reset();Finished?.Invoke("쉬는 시간이 끝났어요");}
        else{Start(restMinutes,true);Finished?.Invoke($"집중 시간이 끝났어요  ·  {restMinutes}분 쉬어요");}
    }
}

sealed partial class Widgets {
    internal readonly FocusTimer Focus=new();
    void Timer(Graphics g,Part part,int w,int h){
        bool small=w<150||h<150;
        if(Focus.Draft is int minutes){
            int side=small?36:58,y=h-side-(small?8:18);
            if(!small)Art.Text(g,"집중 시간",new(0,16,w,24),part.Font(15),Art.Soft);
            Art.Text(g,$"{minutes}분",small?new(0,4,w,y-6):new(0,40,w,y-44),part.Font(small?20:34),part.Text);
            for(int k=0;k<2;k++){
                var button=new Rectangle(w*(2*k+1)/4-side/2,y,side,side);
                Art.Box(g,button,side/2,Art.Control);
                Art.Text(g,k==0?"\uE738":"\uE710",button,small?14:20,part.Text,"Segoe MDL2 Assets");
            }
            return;
        }
        int seconds=Focus.Active?Focus.Seconds:part.Work*60;
        string time=$"{seconds/60:00}:{seconds%60:00}";
        string label=!Focus.Active?"탭해서 시작":!Focus.Running?"멈춤":Focus.Resting?"휴식":"집중";
        float share=Focus.Active?Focus.Share:1;
        var accent=Focus.Active&&!Focus.Running?Art.Slate:part.Highlight;
        if(part.Design==0){
            float d=Math.Min(w,h)-(small?18:34),stroke=small?4:5;
            var ring=new RectangleF((w-d)/2,(h-d)/2,d,d);
            using var pen=new Pen(Art.Track,stroke){StartCap=LineCap.Round,EndCap=LineCap.Round};
            g.DrawEllipse(pen,ring);
            pen.Color=accent;
            if(share>0)g.DrawArc(pen,ring,-90,share*360);
            int inner=(int)d-(small?8:14),size=Math.Min(part.Font(38),inner*(time.Length>5?25:small?33:29)/100);
            Art.Text(g,time,new((w-inner)/2,h/2-size/2-(small?4:14),inner,size+10),size,part.Text);
            if(!small)Art.Text(g,label,new((w-inner)/2,h/2+16,inner,26),part.Font(15),Art.Soft);
            return;
        }
        int number=Math.Min(part.Font(part.Design==2?56:44),Math.Min(w/(time.Length>5?4:3),h/2));
        int total=number+(small?14:28)+(part.Design==1?14:0),top=(h-total)/2;
        Art.Text(g,time,new(0,top-4,w,number+10),number,part.Design==2?accent:part.Text);
        if(part.Design==1){
            var bar=new Rectangle(w/10,top+number+10,w*8/10,6);
            Art.Box(g,bar,3,Art.Track);
            if(bar.Width*share>=1)Art.Box(g,bar with{Width=(int)(bar.Width*share)},3,accent);
            top+=14;
        }
        Art.Text(g,label,new(4,top+number+6,w-8,small?20:26),part.Font(small?12:15),Art.Soft);
    }
}
