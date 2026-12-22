using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;

// One immutable waveform for the UI. No audio is stored on disk.
sealed class WaveFrame {
    public readonly float[] Samples;
    public readonly long Timestamp=Stopwatch.GetTimestamp();
    public WaveFrame(float[] samples){Samples=samples;}
    public bool IsFresh{get{return (Stopwatch.GetTimestamp()-Timestamp)*1000.0/Stopwatch.Frequency<180;}}
}

sealed class WaveBuffer {
    public const int PointCount=44;
    readonly float[] samples;
    readonly int window;
    int head,count;
    public WaveBuffer(int sampleRate){
        window=Math.Max(4,sampleRate/95);
        samples=new float[Math.Max(window*3,PointCount)];
    }
    public void Add(float value){
        samples[head]=float.IsNaN(value)||float.IsInfinity(value)?0:Math.Max(-1,Math.Min(1,value));
        head=(head+1)%samples.Length;
        count=Math.Min(count+1,samples.Length);
    }
    public void Clear(){head=count=0;}
    float At(int index){return samples[(head-count+index+samples.Length)%samples.Length];}
    public WaveFrame Read(){
        int length=Math.Min(window,count);
        if(length<4)return null;
        int start=count-length;
        double energy=0;
        for(int i=start;i<count;i++){float value=At(i);energy+=value*value;}
        // Ignore numerical noise and genuinely silent packets.
        if(Math.Sqrt(energy/length)<.0008)return null;
        // A rising zero crossing stabilizes the trace between audio packets.
        for(int i=start;i>Math.Max(0,start-window);i--){
            if(At(i-1)<0&&At(i)>=0){start=i;break;}
        }
        var wave=new float[PointCount];
        for(int i=0;i<wave.Length;i++){
            double position=start+(length-1)*i/(double)(wave.Length-1);
            int k=(int)position;
            double fraction=position-k;
            wave[i]=(float)(At(k)*(1-fraction)+At(Math.Min(k+1,count-1))*fraction);
        }
        return new WaveFrame(wave);
    }
}

sealed class LoopbackFormat {
    readonly int channels,bits,blockAlign,bytesPerSample;
    readonly bool floating;
    readonly double[] energy;
    public readonly int Rate;
    public LoopbackFormat(IntPtr waveFormat){
        int tag=(ushort)Marshal.ReadInt16(waveFormat,0);
        channels=(ushort)Marshal.ReadInt16(waveFormat,2);
        Rate=Marshal.ReadInt32(waveFormat,4);
        blockAlign=(ushort)Marshal.ReadInt16(waveFormat,12);
        bits=(ushort)Marshal.ReadInt16(waveFormat,14);
        if(tag==0xfffe){
            var subtype=(Guid)Marshal.PtrToStructure(IntPtr.Add(waveFormat,24),typeof(Guid));
            if(subtype==new Guid("00000003-0000-0010-8000-00aa00389b71"))tag=3;
            else if(subtype==new Guid("00000001-0000-0010-8000-00aa00389b71"))tag=1;
        }
        floating=tag==3;bytesPerSample=(bits+7)/8;
        if(channels<1||Rate<=0||blockAlign<channels*bytesPerSample||
            !(floating?(bits==32||bits==64):tag==1&&(bits==8||bits==16||bits==24||bits==32)))
            throw new NotSupportedException("Unsupported WASAPI mix format.");
        energy=new double[channels];
    }
    public int PacketSize(int frames){return checked(frames*blockAlign);}
    float ReadSample(byte[] data,int offset){
        float sample;
        if(floating)sample=bits==32?BitConverter.ToSingle(data,offset):(float)BitConverter.ToDouble(data,offset);
        else if(bits==8)sample=(data[offset]-128)/128f;
        else if(bits==16)sample=BitConverter.ToInt16(data,offset)/32768f;
        else if(bits==24){
            int value=data[offset]|data[offset+1]<<8|data[offset+2]<<16;
            if((value&0x800000)!=0)value|=unchecked((int)0xff000000);
            sample=value/8388608f;
        }else sample=BitConverter.ToInt32(data,offset)/2147483648f;
        return float.IsNaN(sample)||float.IsInfinity(sample)?0:Math.Max(-1,Math.Min(1,sample));
    }
    public void Append(byte[] data,int frames,WaveBuffer wave){
        // Use the loudest output channel, avoiding cancellation of stereo signals.
        Array.Clear(energy,0,energy.Length);
        for(int frame=0;frame<frames;frame++){
            int offset=frame*blockAlign;
            for(int channel=0;channel<channels;channel++){
                float value=ReadSample(data,offset+channel*bytesPerSample);
                energy[channel]+=value*value;
            }
        }
        int strongest=0;
        for(int channel=1;channel<channels;channel++)
            if(energy[channel]>energy[strongest])strongest=channel;
        for(int frame=0;frame<frames;frame++)
            wave.Add(ReadSample(data,frame*blockAlign+strongest*bytesPerSample));
    }
}

// WASAPI shared-mode loopback of the default render endpoint.
sealed class WasapiLoopback:IDisposable {
    readonly ManualResetEvent stop=new ManualResetEvent(false);
    readonly Thread worker;
    volatile WaveFrame latest;
    volatile bool capturing;
    volatile string lastError;
    public WaveFrame Latest{get{return latest;}}
    public bool IsCapturing{get{return capturing;}}
    public bool IsRunning{get{return worker.IsAlive;}}
    public string LastError{get{return lastError;}}
    int disposed;
    public WasapiLoopback(){
        worker=new Thread(Run){IsBackground=true,Name="DropIsland WASAPI loopback"};
        worker.SetApartmentState(ApartmentState.MTA);
        worker.Start();
    }
    public void Dispose(){
        if(Interlocked.Exchange(ref disposed,1)!=0)return;
        stop.Set();
        // Wait for the loop to release the capture and render endpoint.
        if(worker.Join(1500))stop.Dispose();
        latest=null;
    }
    static void Check(int hr){if(hr<0)Marshal.ThrowExceptionForHR(hr);}
    static void Release(object value){if(value!=null&&Marshal.IsComObject(value))Marshal.ReleaseComObject(value);}
    static string DeviceId(IMMDevice device){
        IntPtr id=IntPtr.Zero;
        try{
            Check(device.GetId(out id));
            return Marshal.PtrToStringUni(id);
        }finally{if(id!=IntPtr.Zero)Marshal.FreeCoTaskMem(id);}
    }
    static bool IsCurrentDevice(IMMDeviceEnumerator enumerator,string id){
        IMMDevice current=null;
        try{
            Check(enumerator.GetDefaultAudioEndpoint(0,1,out current));
            return string.Equals(id,DeviceId(current),StringComparison.Ordinal);
        }finally{Release(current);}
    }
    void Run(){
        while(!stop.WaitOne(0)){
            try{Capture();}
            catch(Exception e){lastError=e.Message;}
            finally{latest=null;capturing=false;}
            if(stop.WaitOne(500))return;
        }
    }
    void Capture(){
        IMMDeviceEnumerator enumerator=null;
        IMMDevice device=null;
        IAudioClient audio=null;
        IAudioCaptureClient capture=null;
        IntPtr mix=IntPtr.Zero;
        bool started=false;
        try{
            var enumeratorType=Type.GetTypeFromCLSID(new Guid("BCDE0395-E52F-467C-8E3D-C4579291692E"));
            enumerator=(IMMDeviceEnumerator)Activator.CreateInstance(enumeratorType);
            Check(enumerator.GetDefaultAudioEndpoint(0,1,out device)); // eRender, eMultimedia
            string id=DeviceId(device);
            Guid audioId=typeof(IAudioClient).GUID;
            object activated;
            Check(device.Activate(ref audioId,23,IntPtr.Zero,out activated));
            audio=(IAudioClient)activated;
            Check(audio.GetMixFormat(out mix));
            var format=new LoopbackFormat(mix);
            var waveform=new WaveBuffer(format.Rate);
            // Shared session, AUDCLNT_STREAMFLAGS_LOOPBACK, 100 ms buffer.
            Check(audio.Initialize(0,0x00020000,1000000,0,mix,IntPtr.Zero));
            Guid captureId=typeof(IAudioCaptureClient).GUID;
            object service;
            Check(audio.GetService(ref captureId,out service));
            capture=(IAudioCaptureClient)service;
            if(stop.WaitOne(0))return;
            Check(audio.Start());started=true;capturing=true;lastError=null;
            var endpointTimer=Stopwatch.StartNew();
            byte[] data=new byte[0];
            while(!stop.WaitOne(15)){
                bool received=false;
                uint available;
                Check(capture.GetNextPacketSize(out available));
                while(available>0&&!stop.WaitOne(0)){
                    IntPtr address;
                    uint frames,flags;
                    ulong devicePosition,qpc;
                    Check(capture.GetBuffer(out address,out frames,out flags,out devicePosition,out qpc));
                    try{
                        if(stop.WaitOne(0))return;
                        if((flags&2)!=0)waveform.Clear(); // AUDCLNT_BUFFERFLAGS_SILENT
                        else if(frames>0&&address!=IntPtr.Zero){
                            int size=format.PacketSize((int)frames);
                            if(data.Length<size)data=new byte[size];
                            Marshal.Copy(address,data,0,size);
                            format.Append(data,(int)frames,waveform);
                        }
                        received=true;
                    }finally{Check(capture.ReleaseBuffer(frames));}
                    Check(capture.GetNextPacketSize(out available));
                }
                if(received)latest=waveform.Read();
                if(endpointTimer.ElapsedMilliseconds>=2000){
                    endpointTimer.Restart();
                    if(!IsCurrentDevice(enumerator,id))return;
                }
            }
        }finally{
            if(started&&audio!=null)audio.Stop();
            if(mix!=IntPtr.Zero)Marshal.FreeCoTaskMem(mix);
            Release(capture);Release(audio);Release(device);Release(enumerator);
        }
    }

    [ComImport,Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDeviceEnumerator {
        [PreserveSig] int EnumAudioEndpoints(int flow,uint mask,out IntPtr collection);
        [PreserveSig] int GetDefaultAudioEndpoint(int flow,int role,out IMMDevice endpoint);
    }
    [ComImport,Guid("D666063F-1587-4E43-81F1-B948E807363F"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDevice {
        [PreserveSig] int Activate(ref Guid iid,uint clsctx,IntPtr parameters,[MarshalAs(UnmanagedType.IUnknown)]out object instance);
        [PreserveSig] int OpenPropertyStore(uint access,out IntPtr properties);
        [PreserveSig] int GetId(out IntPtr id);
    }
    [ComImport,Guid("1CB9AD4C-DBFA-4C32-B178-C2F568A703B2"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioClient {
        [PreserveSig] int Initialize(int mode,uint flags,long duration,long periodicity,IntPtr format,IntPtr session);
        [PreserveSig] int GetBufferSize(out uint frames);
        [PreserveSig] int GetStreamLatency(out long latency);
        [PreserveSig] int GetCurrentPadding(out uint frames);
        [PreserveSig] int IsFormatSupported(int mode,IntPtr format,out IntPtr closest);
        [PreserveSig] int GetMixFormat(out IntPtr format);
        [PreserveSig] int GetDevicePeriod(out long defaultPeriod,out long minimumPeriod);
        [PreserveSig] int Start();
        [PreserveSig] int Stop();
        [PreserveSig] int Reset();
        [PreserveSig] int SetEventHandle(IntPtr handle);
        [PreserveSig] int GetService(ref Guid iid,[MarshalAs(UnmanagedType.IUnknown)]out object service);
    }
    [ComImport,Guid("C8ADBD64-E71E-48A0-A4DE-185C395CD317"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioCaptureClient {
        [PreserveSig] int GetBuffer(out IntPtr data,out uint frames,out uint flags,out ulong devicePosition,out ulong qpcPosition);
        [PreserveSig] int ReleaseBuffer(uint frames);
        [PreserveSig] int GetNextPacketSize(out uint frames);
    }
}
