using System.Runtime.InteropServices;

// Defer delivery until WM_POINTERUP and its compatibility mouse messages have drained.
sealed class ShortcutQueue:IDisposable {
    [DllImport("user32.dll")]internal static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")]static extern short GetAsyncKeyState(int key);
    static bool Down(Keys key)=>GetAsyncKeyState((int)key)<0;
    static bool Busy(Keys key)=>Down(Keys.LButton)||Down(Keys.RButton)||Down(Keys.MButton)||
        Down(Keys.ControlKey)||Down(Keys.Menu)||Down(Keys.ShiftKey)||Down(Keys.LWin)||Down(Keys.RWin)||Down(key);
    readonly record struct Pending(Tile Tile,IntPtr Target,long Due);
    readonly Queue<Pending> pending=new();
    readonly System.Windows.Forms.Timer timer=new(){Interval=15};
    readonly TouchPanel panel;
    readonly Action<string> feedback;
    internal Func<IntPtr> Foreground=GetForegroundWindow;
    internal Func<Keys,bool> Held=Busy;
    internal Func<Tile,string> Send=Actions.Run;
    long lastSent;
    public ShortcutQueue(TouchPanel panel,Action<string> feedback){
        this.panel=panel;this.feedback=feedback;
        timer.Tick+=(_,_)=>Poll(Environment.TickCount64);
    }
    public void Enqueue(Tile tile,IntPtr target){
        pending.Enqueue(new(tile with{},target,Environment.TickCount64+(tile.Win?150:65)));
        timer.Start();
    }
    internal void Poll(long now){
        if(!pending.TryPeek(out var item)||now<item.Due||now-lastSent<55)return;
        if(item.Target==IntPtr.Zero||item.Target==panel.Handle||Foreground()!=item.Target){
            Clear();feedback("작업 창이 바뀌어 단축키를 취소했어요");return;
        }
        if(panel.ContactActive||Held(item.Tile.Shortcut&Keys.KeyCode)){
            if(now-item.Due>650){Clear();feedback("마우스 버튼이나 키를 놓고 다시 눌러 주세요");}
            return;
        }
        pending.Dequeue();
        if(pending.Count==0)timer.Stop();
        lastSent=now;
        try{feedback(Send(item.Tile));}catch(Exception ex){feedback(ex.Message);}
    }
    public void Clear(){timer.Stop();pending.Clear();}
    public void Dispose(){timer.Dispose();pending.Clear();}
}
