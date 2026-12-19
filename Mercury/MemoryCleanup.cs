using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text;
using Microsoft.Win32.SafeHandles;

static class MemoryCleanup {
    const uint QueryInformation=0x400,SetQuota=0x100;
    [DllImport("user32.dll")]static extern IntPtr GetShellWindow();
    [DllImport("user32.dll")]static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")]static extern uint GetWindowThreadProcessId(IntPtr window,out uint id);
    [DllImport("kernel32.dll")]static extern SafeProcessHandle OpenProcess(uint access,bool inherit,uint id);
    [DllImport("kernel32.dll")]static extern bool K32EmptyWorkingSet(SafeProcessHandle process);
    [DllImport("kernel32.dll")]static extern bool IsProcessCritical(SafeProcessHandle process,out bool critical);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode)]static extern bool QueryFullProcessImageName(SafeProcessHandle process,uint flags,StringBuilder path,ref int size);
    [DllImport("advapi32.dll")]static extern bool OpenProcessToken(SafeProcessHandle process,uint access,out SafeAccessTokenHandle token);
    static int Owner(IntPtr window){
        GetWindowThreadProcessId(window,out uint id);return (int)id;
    }
    static readonly string WindowsRoot=Environment.GetFolderPath(Environment.SpecialFolder.Windows)+Path.DirectorySeparatorChar;
    internal static bool Eligible(int id,int shell,int active,string path,string activePath)=>
        id>0&&id!=Environment.ProcessId&&id!=shell&&id!=active&&active>0&&active!=Environment.ProcessId&&
        path.Length>0&&activePath.Length>0&&!path.StartsWith(WindowsRoot,StringComparison.OrdinalIgnoreCase)&&
        !path.Equals(activePath,StringComparison.OrdinalIgnoreCase);

    static string ImagePath(SafeProcessHandle process){
        if(process.IsInvalid)return "";
        int size=1024;
        var path=new StringBuilder(size);
        return QueryFullProcessImageName(process,0,path,ref size)?path.ToString():"";
    }
    internal static string PathOf(uint id){using var process=OpenProcess(0x1000,false,id);return ImagePath(process);}
    static bool OwnedApp(SafeProcessHandle process,SecurityIdentifier user){
        if(process.IsInvalid||!IsProcessCritical(process,out bool critical)||critical||
           !OpenProcessToken(process,8,out var token))return false;
        using(token)
        using(var identity=new WindowsIdentity(token.DangerousGetHandle()))
            return identity.User is {} owner&&user.Equals(owner);
    }
    internal static bool TestCurrentProcess(){
        using var process=OpenProcess(QueryInformation|SetQuota,false,(uint)Environment.ProcessId);
        using var me=WindowsIdentity.GetCurrent();
        return ImagePath(process).Length>0&&OwnedApp(process,me.User!)&&K32EmptyWorkingSet(process);
    }
    internal static string Result(Telemetry.Memory before,Telemetry.Memory after,int count){
        if(after.Total==0)return $"정리 성공 {count}개  ·  정리 후 RAM 측정 실패";
        string usage=$"RAM {before.Load}% → {after.Load}%";
        if(count==0)return $"{usage}  ·  0 MB 확보 (정리된 앱 없음)";
        ulong gain=after.Free>before.Free?after.Free-before.Free:0;
        string amount=gain switch {
            >=1073741824=>$"{gain/1073741824d:0.00} GB",
            >=1048576=>$"{gain/1048576d:0.#} MB",
            >0=>"1 MB 미만",
            _=>"0 MB"
        };
        return $"{usage}  ·  {amount} 확보";
    }
    public static string Run(){
        using var current=Process.GetCurrentProcess();
        using var me=WindowsIdentity.GetCurrent();
        int session=current.SessionId,shell=Owner(GetShellWindow()),active=Owner(GetForegroundWindow());
        using var foreground=OpenProcess(0x1000,false,(uint)active);
        string activePath=ImagePath(foreground);
        if(activePath.Length==0||active==Environment.ProcessId||me.User is not {} user)
            return "작업할 앱을 선택한 뒤 다시 시도하세요";
        var before=Telemetry.ReadMemory();
        if(before.Total==0)return "RAM 사용량을 읽지 못했어요";
        int count=0;
        var apps=Process.GetProcesses();
        try{
            foreach(var app in apps){
                try{
                    if(app.SessionId!=session)continue;
                    using var process=OpenProcess(QueryInformation|SetQuota,false,(uint)app.Id);
                    if(!Eligible(app.Id,shell,active,ImagePath(process),activePath)||!OwnedApp(process,user))continue;
                    // Stop trimming if the user switches tasks during the scan.
                    if(Owner(GetForegroundWindow())!=active)break;
                    if(K32EmptyWorkingSet(process))count++;
                }catch(Exception ex) when(ex is InvalidOperationException or System.ComponentModel.Win32Exception or UnauthorizedAccessException or System.Security.SecurityException){
                    // A process can exit or deny access between enumeration and inspection.
                }
            }
        }finally{
            foreach(var app in apps)app.Dispose();
        }
        return Result(before,Telemetry.ReadMemory(),count);
    }
}
