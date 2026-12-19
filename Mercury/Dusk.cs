using System.Drawing.Drawing2D;

sealed partial class Widgets {
    // Sunrise and sunset in Korean local time, within a few minutes for Seoul. No location or network is used.
    internal static (double Rise,double Set) Daylight(DateTime day){
        double tilt=-23.44*Math.Cos(2*Math.PI*(day.DayOfYear+10)/365.25)*Math.PI/180;
        double half=Math.Acos(-Math.Tan(37.5*Math.PI/180)*Math.Tan(tilt))*12/Math.PI+.07;
        return (12.5-half,12.5+half);
    }
    internal static Color Mix(Color a,Color b,double t){
        int At(int x,int y)=>(int)Math.Round(x+(y-x)*Math.Clamp(t,0,1));
        return Color.FromArgb(At(a.R,b.R),At(a.G,b.G),At(a.B,b.B));
    }
    static readonly PointF[] Stars=[new(.55f,.14f),new(.63f,.34f),new(.7f,.1f),new(.79f,.26f),new(.86f,.42f),new(.9f,.12f),new(.96f,.3f)];
    // The scene changes once a minute, so it is rendered once and reused while the panel slides.
    ((int,int,int,int,string,string,long) Key,Bitmap Scene)? dusk;
    Bitmap Scene(Part part,int w,int h,DateTime now){
        var key=(w,h,part.Radius,part.Design,part.Fill,part.Accent,now.Ticks/(part.Design==2?long.MaxValue:TimeSpan.TicksPerMinute));
        if(dusk is {} d&&d.Key==key)return d.Scene;
        dusk?.Scene.Dispose();
        using var raw=new Bitmap(w,h);
        using(var g=Graphics.FromImage(raw)){Art.Quality(g);Landscape(g,part,w,h,now);}
        var bmp=new Bitmap(w,h);
        using(var g=Graphics.FromImage(bmp))using(var brush=new TextureBrush(raw))using(var shape=Art.Shape(new(0,0,w,h),part.Radius)){
            Art.Quality(g);g.FillPath(brush,shape);
        }
        dusk=(key,bmp);
        return bmp;
    }
    static void Landscape(Graphics g,Part part,int w,int h,DateTime now){
        var (rise,set)=Daylight(now);
        double hour=part.Design switch{1=>set-.25,2=>23,_=>now.TimeOfDay.TotalHours};
        bool day=hour>=rise&&hour<set;
        double passed=day?(hour-rise)/(set-rise):(hour-set+24)%24/(24-set+rise);
        double lift=Math.Sin(Math.PI*passed);
        // 0 at sunrise and sunset, 1 once the sky has its full day or night color.
        double near=day?lift*1.6:lift*4;
        Color low=Art.Panel,glow=Art.C("#5d527f");
        var top=Mix(low,Art.C(day?"#2f3768":"#12121b"),near);
        var bottom=Mix(glow,Art.C(day?"#6c79b8":"#2c2a4c"),near);
        using(var sky=new LinearGradientBrush(new Rectangle(0,-1,w,h+2),top,bottom,90f))g.FillRectangle(sky,0,0,w,h);
        if(!day)foreach(var star in Stars)
            g.FillEllipse(Art.Brush(Color.FromArgb((int)(150*Math.Clamp(near,0,1)),Art.Ink)),star.X*w,star.Y*h,2,2);
        // Keep the sun and moon right of the digits so the time stays readable.
        float x=(float)(w*(.62+.31*passed)),y=(float)(h*(.66-.4*lift)),r=h*(day?.34f:.16f);
        using(var halo=new GraphicsPath()){
            halo.AddEllipse(x-r,y-r,2*r,2*r);
            var tint=day?Mix(Art.C("#d9b0c6"),Art.C("#e9e2f0"),near):Art.Soft;
            var core=day?Mix(Art.C("#f0cfdc"),Color.White,near):Color.FromArgb(90,tint);
            using var light=new PathGradientBrush(halo){InterpolationColors=new ColorBlend{
                Colors=[Color.FromArgb(0,tint),Color.FromArgb(day?190:70,tint),core],Positions=[0,.78f,1]}};
            g.FillPath(light,halo);
        }
        if(!day){float m=h*.055f;g.FillEllipse(Art.Brush(Art.C("#d8d8e4")),x-m,y-m,2*m,2*m);}
        void Hill(Color color,params float[] p){
            using var path=new GraphicsPath();
            var points=new PointF[7];
            for(int i=0;i<7;i++)points[i]=new(p[2*i]*w,p[2*i+1]*h);
            path.AddBeziers(points);path.AddLine(w,h+1,0,h+1);path.CloseFigure();
            g.FillPath(Art.Brush(color),path);
        }
        double dim=day?0:.3*Math.Clamp(near,0,1);
        Hill(Mix(Mix(part.Background,part.Highlight,.25),Art.Night,dim),0,.66f,.15f,.5f,.25f,.76f,.42f,.7f,.59f,.64f,.72f,.5f,1,.72f);
        Hill(Mix(part.Background,Art.Night,dim),0,.8f,.2f,.66f,.35f,.9f,.55f,.82f,.75f,.74f,.85f,.72f,1,.86f);
    }
    internal void Dusk(Graphics g,Part part,int w,int h,DateTime now){
        g.DrawImage(Scene(part,w,h,now),0,0,w,h);
        bool low=h<120;
        int size=Math.Min(part.Font(56),Math.Min(w/5,h*42/100));
        Art.Label(g,now.ToString(w<260?"M월 d일 ddd":"M월 d일 dddd",Korean),new(16,low?6:14,w-20,26),part.Font(15),part.Text);
        Art.Run(g,now.ToString("HH:mm"),18,low?30:38,size,part.Text);
    }
}
