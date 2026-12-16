using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

static class MemoryCleanup {
    const uint QueryInformation=0x400,SetQuota=0x100;
    delegate bool WindowCallback(IntPtr window,IntPtr data);
    [DllImport("user32.dll")]static extern bool EnumWindows(WindowCallback callback,IntPtr data);
    [DllImport("user32.dll")]static extern bool IsWindowVisible(IntPtr window);
    [DllImport("user32.dll")]static extern bool IsIconic(IntPtr window);
    [DllImport("user32.dll")]static extern IntPtr GetShellWindow();
    [DllImport("user32.dll")]static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")]static extern uint GetWindowThreadProcessId(IntPtr window,out uint id);
    [DllImport("kernel32.dll")]static extern SafeProcessHandle OpenProcess(uint access,bool inherit,uint id);
    [DllImport("kernel32.dll")]static extern bool K32EmptyWorkingSet(SafeProcessHandle process);
    static uint Owner(IntPtr window){
        GetWindowThreadProcessId(window,out uint id);return id;
    }
    internal static IEnumerable<uint> Candidates(IEnumerable<(uint Id,bool Minimized)> windows,uint shell,uint foreground){
        return windows.GroupBy(w=>w.Id).Where(group=>group.Key!=0&&group.Key!=Environment.ProcessId&&
            group.Key!=shell&&group.Key!=foreground&&group.All(w=>w.Minimized)).Select(group=>group.Key);
    }
    internal static bool TestCurrentProcess(){
        using var process=OpenProcess(QueryInformation|SetQuota,false,(uint)Environment.ProcessId);
        return !process.IsInvalid&&K32EmptyWorkingSet(process);
    }
    public static string Run(){
        var windows=new List<(uint Id,bool Minimized)>();
        if(!EnumWindows((window,_)=>{
            if(IsWindowVisible(window))windows.Add((Owner(window),IsIconic(window)));
            return true;
        },IntPtr.Zero))return "창 목록을 읽지 못했어요";
        var targets=Candidates(windows,Owner(GetShellWindow()),Owner(GetForegroundWindow())).ToList();
        int count=0;
        foreach(uint id in targets){
            using var process=OpenProcess(QueryInformation|SetQuota,false,id);
            if(process.IsInvalid||Owner(GetForegroundWindow())==id)continue;
            bool minimized=false,active=false;
            if(!EnumWindows((window,_)=>{
                if(IsWindowVisible(window)&&Owner(window)==id){
                    if(IsIconic(window))minimized=true;else active=true;
                }
                return true;
            },IntPtr.Zero))continue;
            if(minimized&&!active&&K32EmptyWorkingSet(process))count++;
        }
        return targets.Count==0?"최소화된 앱 없음":$"{targets.Count}개 중 {count}개 정리 성공";
    }
}
