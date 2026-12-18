using System.Runtime.InteropServices;

readonly record struct Metrics(int? Cpu,int? Gpu,int? Ram,uint? Temp,ulong Used,ulong Total,ulong VideoUsed,ulong VideoTotal) {
    public int? At(int i)=>i switch{0=>Cpu,1=>Gpu,_=>Ram};
    public string Detail(int i)=>i switch {
        0=>$"{Environment.ProcessorCount}개 논리 프로세서",
        1=>string.Join("   ·   ",new[]{Temp is uint t?$"{t} °C":null,VideoTotal>0?$"VRAM {VideoUsed/1073741824d:0.0} / {VideoTotal/1073741824d:0.#} GB":null}.Where(s=>s!=null)),
        _=>Total>0?$"{Used/1073741824d:0.0} / {Total/1073741824d:0.#} GB":""
    };
}

sealed class Telemetry:IDisposable {
    [StructLayout(LayoutKind.Sequential)]
    internal struct Memory {public uint Length,Load;public ulong Total,Free,Page,PageFree,Virtual,VirtualFree,Extended;}
    internal static Memory ReadMemory(){
        Memory memory=new(){Length=(uint)Marshal.SizeOf<Memory>()};
        return GlobalMemoryStatusEx(ref memory)?memory:default;
    }
    [StructLayout(LayoutKind.Sequential)]
    struct VideoMemory {public ulong Total,Free,Used;}
    [StructLayout(LayoutKind.Sequential)]
    struct Utilization {public uint Gpu,Memory;}
    [DllImport("kernel32.dll")]static extern bool GetSystemTimes(out long idle,out long kernel,out long user);
    [DllImport("kernel32.dll")]static extern bool GlobalMemoryStatusEx(ref Memory status);
    [DllImport("nvml.dll"),DefaultDllImportSearchPaths(DllImportSearchPath.System32)]static extern int nvmlInit_v2();
    [DllImport("nvml.dll"),DefaultDllImportSearchPaths(DllImportSearchPath.System32)]static extern int nvmlDeviceGetHandleByIndex_v2(uint index,out IntPtr device);
    [DllImport("nvml.dll"),DefaultDllImportSearchPaths(DllImportSearchPath.System32)]static extern int nvmlDeviceGetUtilizationRates(IntPtr device,out Utilization utilization);
    [DllImport("nvml.dll"),DefaultDllImportSearchPaths(DllImportSearchPath.System32)]static extern int nvmlDeviceGetTemperature(IntPtr device,uint sensor,out uint temperature);
    [DllImport("nvml.dll"),DefaultDllImportSearchPaths(DllImportSearchPath.System32)]static extern int nvmlDeviceGetMemoryInfo(IntPtr device,out VideoMemory memory);
    [DllImport("nvml.dll"),DefaultDllImportSearchPaths(DllImportSearchPath.System32)]static extern int nvmlShutdown();
    long lastIdle,lastTime;
    IntPtr gpu;
    bool initialized,disabled;
    public Metrics Read(){
        int? cpu=null,load=null,ram=null;
        uint? temp=null;
        if(GetSystemTimes(out long idle,out long kernel,out long user)){
            long elapsed=kernel+user-lastTime;
            if(lastTime!=0 && elapsed>0)cpu=(int)Math.Clamp(Math.Round(100d*(elapsed-idle+lastIdle)/elapsed),0,100);
            lastTime=kernel+user;lastIdle=idle;
        }
        var memory=ReadMemory();
        if(memory.Total>0)ram=(int)memory.Load;
        VideoMemory video=default;
        if(!disabled)try{
            if(!initialized)initialized=nvmlInit_v2()==0;
            if(initialized && gpu==IntPtr.Zero && nvmlDeviceGetHandleByIndex_v2(0,out gpu)!=0)gpu=IntPtr.Zero;
            if(gpu!=IntPtr.Zero){
                if(nvmlDeviceGetUtilizationRates(gpu,out var usage)==0)load=(int)usage.Gpu;
                if(nvmlDeviceGetTemperature(gpu,0,out var degrees)==0)temp=degrees;
                if(nvmlDeviceGetMemoryInfo(gpu,out video)!=0)video=default;
                if(load==null&&temp==null)gpu=IntPtr.Zero;
            }
        }catch(Exception ex) when(ex is DllNotFoundException or EntryPointNotFoundException or BadImageFormatException){disabled=true;}
        return new(cpu,load,ram,temp,memory.Total-memory.Free,memory.Total,video.Used,video.Total);
    }
    public void Dispose(){if(initialized){nvmlShutdown();initialized=false;}}
}
