using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;

record AppVolume(string Name,int Percent,bool Muted,bool Active=true);

// Volume of each app on the default output. Sessions are read and changed on worker threads, one call at a time.
sealed class AppVolumes:IDisposable {
    [ComImport,Guid("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IManager {
        void GetControl(IntPtr session,uint flags,out IntPtr control);
        void GetVolume(IntPtr session,uint flags,out IntPtr volume);
        void GetSessions(out ISessions sessions);
    }
    [ComImport,Guid("E2F5BB11-0570-40CA-ACDD-3AA01277DEE8"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface ISessions {
        void GetCount(out int count);
        void GetSession(int index,[MarshalAs(UnmanagedType.IUnknown)]out object session);
    }
    [ComImport,Guid("BFB7FF88-7239-4FC9-8FA2-07C950BE9C6D"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface ISession {
        void GetState(out int state);
        void GetDisplayName(out IntPtr name);
        void SetDisplayName(IntPtr name,IntPtr context);
        void GetIconPath(out IntPtr path);
        void SetIconPath(IntPtr path,IntPtr context);
        void GetGroup(out Guid group);
        void SetGroup(IntPtr group,IntPtr context);
        void Register(IntPtr events);
        void Unregister(IntPtr events);
        void GetId(out IntPtr id);
        void GetInstanceId(out IntPtr id);
        [PreserveSig]int GetProcessId(out uint id);
        [PreserveSig]int IsSystemSounds();
    }
    [ComImport,Guid("87CE5498-68D6-44E5-9215-6DA47EF883D8"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface ISessionVolume {
        void SetLevel(float level,IntPtr context);
        void GetLevel(out float level);
        void SetMute([MarshalAs(UnmanagedType.Bool)]bool value,IntPtr context);
        void GetMute([MarshalAs(UnmanagedType.Bool)]out bool value);
    }
    internal const string SystemSounds="시스템 소리";
    readonly object gate=new();
    readonly List<(string Name,object Session)> sessions=new();
    readonly Dictionary<uint,string> names=new();
    bool closed;
    public AppVolume[] Read(){
        lock(gate){
            Release();
            if(closed)return [];
            object? devices=null,manager=null;
            MasterVolume.IDevice? endpoint=null;ISessions? list=null;
            var found=new List<AppVolume>();
            var alive=new HashSet<uint>();
            try{
                devices=MasterVolume.Devices();
                ((MasterVolume.IDevices)devices).GetDefaultAudioEndpoint(0,1,out endpoint);
                Guid id=typeof(IManager).GUID;
                endpoint.Activate(ref id,23,IntPtr.Zero,out manager);
                ((IManager)manager).GetSessions(out list);
                list.GetCount(out int count);
                for(int i=0;i<count;i++){
                    object? raw=null;bool keep=false;
                    try{
                        list.GetSession(i,out raw);
                        var session=(ISession)raw;
                        session.GetState(out int state);
                        if(state==2)continue; // The app has closed this session.
                        bool system=session.IsSystemSounds()==0;
                        session.GetProcessId(out uint process);
                        string? name=system?SystemSounds:process==0?null:NameOf(process);
                        if(name==null)continue;
                        alive.Add(process);
                        var volume=(ISessionVolume)raw;
                        volume.GetLevel(out float level);volume.GetMute(out bool mute);
                        sessions.Add((name,raw));keep=true;
                        found.Add(new(name,(int)Math.Round(level*100),mute,state==1));
                    }catch(Exception ex) when(ex is COMException or InvalidCastException){}
                    finally{if(!keep&&raw!=null)Marshal.ReleaseComObject(raw);}
                }
            }catch(Exception ex) when(ex is COMException or InvalidCastException){}
            finally{
                foreach(var item in new object?[]{list,manager,endpoint,devices})if(item!=null)Marshal.ReleaseComObject(item);
            }
            foreach(uint old in names.Keys.Where(k=>!alive.Contains(k)).ToArray())names.Remove(old);
            return Merge(found);
        }
    }
    // Browsers open several sessions. They are shown and changed as one app, led by the sessions that play now.
    internal static AppVolume[] Merge(IEnumerable<AppVolume> found)=>found.GroupBy(a=>a.Name).Select(g=>{
        var group=g.Any(a=>a.Active)?g.Where(a=>a.Active).ToArray():g.ToArray();
        return new AppVolume(g.Key,group.Max(a=>a.Percent),group.All(a=>a.Muted),group[0].Active);
    }).ToArray();
    public void Set(string name,int? percent,bool muted){
        lock(gate)foreach(var item in sessions)if(item.Name==name)try{
            var volume=(ISessionVolume)item.Session;
            if(percent is int value)volume.SetLevel(value/100f,IntPtr.Zero);
            volume.SetMute(muted,IntPtr.Zero);
        }catch(Exception ex) when(ex is COMException or InvalidCastException){}
    }
    string? NameOf(uint id){
        if(names.TryGetValue(id,out var name))return name;
        try{
            using var process=Process.GetProcessById((int)id);
            name=process.ProcessName;
            // Apps that run as administrator do not reveal their file.
            try{name=Short(process.MainModule?.FileVersionInfo.FileDescription??"",name);}
            catch(Exception ex) when(ex is Win32Exception or FileNotFoundException){}
        }catch(Exception ex) when(ex is ArgumentException or InvalidOperationException or Win32Exception){return null;}
        return names[id]=name;
    }
    // "Google Chrome" and "Brave Browser" become "Chrome" and "Brave", which fit next to the slider.
    internal static string Short(string description,string process){
        description=description.Trim();
        int at=description.IndexOf(process,StringComparison.OrdinalIgnoreCase);
        return description==""?process:at<0?description:description.Substring(at,process.Length);
    }
    void Release(){
        foreach(var item in sessions)Marshal.ReleaseComObject(item.Session);
        sessions.Clear();
    }
    public void Dispose(){lock(gate){closed=true;Release();}}
}

sealed partial class Widgets {
    readonly AppVolumes volumes=new();
    readonly List<string> order=new();
    readonly Dictionary<string,(int? Percent,bool Muted)> pending=new();
    internal AppVolume[] Apps=[];
    internal Action<string,int?,bool> ApplyApp;
    bool readingApps,sending;
    int changes;
    async Task UpdateApps(){
        if(readingApps||Sliding||sending)return;
        readingApps=true;int seen=changes;
        try{
            var next=await Task.Run(volumes.Read);
            // A change made while reading is newer than the result.
            if(closed||Sliding||seen!=changes)return;
            ShowApps(next);window.Invalidate();
        }finally{readingApps=false;}
    }
    // Apps that play come first. Otherwise rows keep the order in which the apps appeared.
    internal void ShowApps(AppVolume[] next){
        order.RemoveAll(n=>!next.Any(a=>a.Name==n));
        foreach(var app in next)if(!order.Contains(app.Name))order.Add(app.Name);
        Apps=next.OrderBy(a=>a.Name==AppVolumes.SystemSounds).ThenBy(a=>!a.Active).ThenBy(a=>order.IndexOf(a.Name)).ToArray();
    }
    // Sets the volume and unmutes, or switches mute when no percentage is given.
    internal bool SetApp(string name,int? percent){
        int i=Array.FindIndex(Apps,a=>a.Name==name);
        if(i<0)return false;
        var app=Apps[i]=percent is int value?Apps[i] with{Percent=value,Muted=false}:Apps[i] with{Muted=!Apps[i].Muted};
        pending.TryGetValue(name,out var waiting);
        pending[name]=(percent??waiting.Percent,app.Muted);
        changes++;window.Invalidate();_=SendApps();
        return true;
    }
    // While the finger moves, only the latest value of each app is sent.
    async Task SendApps(){
        if(sending)return;
        sending=true;
        try{
            while(pending.Count>0&&!closed){
                var batch=pending.ToArray();pending.Clear();
                await Task.Run(()=>{foreach(var (name,value) in batch)ApplyApp(name,value.Percent,value.Muted);});
            }
        }finally{sending=false;changes++;}
    }
    static (int X,int Width) AppBar(int w)=>(w*104/320,w*150/320);
    static int AppRows(int h)=>Math.Max(1,h/56);
    // Points are relative to the corner of the drawn card.
    internal (AppVolume App,bool Bar)? AppAt(Part part,Point p){
        int w=part.Area.Width-10,h=part.Area.Height-10,rows=AppRows(h);
        int row=Math.Clamp(p.Y*rows/h,0,rows-1);
        var bar=AppBar(w);
        return row>=Apps.Length||p.X>bar.X+bar.Width+14?null:(Apps[row],p.X>=bar.X-14);
    }
    internal static int AppPercent(Part part,Point p){
        var bar=AppBar(part.Area.Width-10);
        return Math.Clamp((int)Math.Round((p.X-bar.X)*100d/bar.Width),0,100);
    }
    void Mixer(Graphics g,Part part,int w,int h){
        if(Apps.Length==0){
            Art.Text(g,"\uE767",new(0,h/2-34,w,34),24,part.Highlight,"Segoe MDL2 Assets");
            Art.Text(g,"소리를 내는 앱이 없어요",new(8,h/2+4,w-16,28),part.Font(15),Art.Soft);return;
        }
        int rows=AppRows(h);var bar=AppBar(w);int end=bar.X+bar.Width;
        for(int i=0;i<Math.Min(rows,Apps.Length);i++){
            var app=Apps[i];
            int y=h*(2*i+1)/(2*rows);
            Art.Label(g,app.Name,new(14,y-16,bar.X-26,32),part.Font(15),app.Muted?Art.Soft:part.Text);
            Slider(g,part.Design,bar.X,y,bar.Width,app.Percent,app.Muted?Art.Slate:part.Highlight,app.Muted?Art.Soft:part.Text);
            var value=new Rectangle(end+10,y-16,w-end-14,32);
            if(app.Muted)Art.Text(g,"\uE74F",value,18,Art.Soft,"Segoe MDL2 Assets");
            else Art.Text(g,app.Percent.ToString(),value,part.Font(15),Art.Soft);
        }
    }
}
