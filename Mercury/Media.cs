using System.Runtime.InteropServices;
using Windows.Media.Control;
using Session=Windows.Media.Control.GlobalSystemMediaTransportControlsSession;

sealed class MasterVolume:IDisposable {
    [ComImport,Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IDevices {
        void EnumAudioEndpoints(int flow,uint mask,out IntPtr items);
        void GetDefaultAudioEndpoint(int flow,int role,out IDevice device);
    }
    [ComImport,Guid("D666063F-1587-4E43-81F1-B948E807363F"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IDevice {
        void Activate(ref Guid iid,uint context,IntPtr options,[MarshalAs(UnmanagedType.IUnknown)]out object value);
    }
    [ComImport,Guid("5CDF2C82-841E-4546-9722-0CF74078229A"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IVolume {
        void Register(IntPtr callback);
        void Unregister(IntPtr callback);
        void ChannelCount(out uint count);
        void SetDb(float level,IntPtr context);
        void SetScalar(float level,IntPtr context);
        void GetDb(out float level);
        void GetScalar(out float level);
        void SetChannelDb(uint channel,float level,IntPtr context);
        void SetChannelScalar(uint channel,float level,IntPtr context);
        void GetChannelDb(uint channel,out float level);
        void GetChannelScalar(uint channel,out float level);
        void SetMute([MarshalAs(UnmanagedType.Bool)]bool value,IntPtr context);
        void GetMute([MarshalAs(UnmanagedType.Bool)]out bool value);
    }
    internal static IDevices Devices()=>(IDevices)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("BCDE0395-E52F-467C-8E3D-C4579291692E"),true)!)!;
    IDevices? devices;
    IVolume? volume;
    public int? Percent {get;private set;}
    public bool Muted {get;private set;}
    public bool Refresh(){
        IDevice? endpoint=null;
        try{
            devices??=Devices();
            devices.GetDefaultAudioEndpoint(0,1,out endpoint);
            Guid id=typeof(IVolume).GUID;
            endpoint.Activate(ref id,23,IntPtr.Zero,out var result);
            if(volume!=null)Marshal.ReleaseComObject(volume);
            volume=(IVolume)result;
            volume.GetScalar(out float level);volume.GetMute(out bool mute);
            Percent=(int)Math.Round(level*100);Muted=mute;return true;
        }catch(COMException){Dispose();return false;}
        finally{if(endpoint!=null)Marshal.ReleaseComObject(endpoint);}
    }
    public bool Adjust(int? percent){
        try{
            if(volume==null&&!Refresh())return false;
            if(percent.HasValue){
                volume!.SetScalar(Math.Clamp(percent.Value,0,100)/100f,IntPtr.Zero);Percent=percent.Value;
            }else{
                volume!.GetMute(out bool muted);volume.SetMute(!muted,IntPtr.Zero);Muted=!muted;
            }
            return true;
        }catch(COMException){Dispose();return false;}
    }
    public void Dispose(){
        if(volume!=null)Marshal.ReleaseComObject(volume);
        if(devices!=null)Marshal.ReleaseComObject(devices);
        volume=null;devices=null;Percent=null;
    }
}

sealed class Player:IDisposable {
    GlobalSystemMediaTransportControlsSessionManager? manager;
    Session? source;
    bool reading,closed;
    public bool Playing {get;private set;}
    public string Title {get;private set;}="재생 중인 미디어 없음";
    public string Artist {get;private set;}="";
    public Bitmap? Cover {get;private set;}
    void SetCover(Bitmap? image){Cover?.Dispose();Cover=image;}
    public async Task Refresh(){
        if(reading||closed)return;
        reading=true;
        try{
            manager??=await GlobalSystemMediaTransportControlsSessionManager.RequestAsync();
            var current=manager.GetCurrentSession();
            if(current==null){
                source=null;Title="재생 중인 미디어 없음";Artist="";Playing=false;SetCover(null);return;
            }
            Playing=current.GetPlaybackInfo()?.PlaybackStatus==GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
            var media=await current.TryGetMediaPropertiesAsync();
            if(closed)return;
            string title=string.IsNullOrWhiteSpace(media?.Title)?"미디어":media.Title;
            string artist=media?.Artist??"";
            if(source==current&&Title==title&&Artist==artist)return;
            source=current;Title=title;Artist=artist;SetCover(null);
            if(media?.Thumbnail!=null)try{
                using var stream=await media.Thumbnail.OpenReadAsync();
                if(stream.Size>0 && stream.Size<8*1024*1024){
                    using var buffer=new MemoryStream();
                    using var input=stream.AsStreamForRead();
                    await input.CopyToAsync(buffer);buffer.Position=0;
                    if(closed)return;
                    using var picture=Image.FromStream(buffer);
                    SetCover(new Bitmap(picture,96,96));
                }
            }catch(Exception){SetCover(null);}
        }catch(Exception){source=null;manager=null;Playing=false;Title="미디어 정보 없음";Artist="";SetCover(null);}
        finally{reading=false;}
    }
    public async Task<bool> Control(int index){
        try{
            var session=manager?.GetCurrentSession();
            if(session==null){
                var key=index switch{0=>Keys.MediaPreviousTrack,1=>Keys.MediaPlayPause,_=>Keys.MediaNextTrack};
                return Actions.Run(new Tile{Action=3,Shortcut=key})=="";
            }
            return index switch{0=>await session.TrySkipPreviousAsync(),1=>await session.TryTogglePlayPauseAsync(),_=>await session.TrySkipNextAsync()};
        }catch(Exception){return false;}
    }
    public void Dispose(){closed=true;SetCover(null);}
}
