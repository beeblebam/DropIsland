using System;
using System.IO;
using System.Net;
using System.Collections.Concurrent;
using System.Threading;
using System.Threading.Tasks;
using Windows.Storage.Streams;
using Windows.Media.MediaProperties;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using NativePlayer=Windows.Media.Playback.MediaPlayer;
using Windows.Media.Playback;
using Windows.Media.Core;

partial class Island {
    const string RadioUrl="https://radio.solarsoundsystem.org/listen/radio3s/radio.mp3";
    enum RadioState { Stopped,Connecting,Buffering,Playing,Error }
    NativePlayer radioPlayer;
    MediaSource radioSource;
    RadioFeed feed;
    RadioState radioState;
    string radioError;
    DispatcherTimer radioVolumeSave,radioDelay;
    Border radioButton;
    TextBlock radioStatusLabel,radioVolumeLabel;
    Slider radioSlider;

    double RadioVolume{
        get{return double.IsNaN(cfg.RadioVolume)?50:Clamp(cfg.RadioVolume,0,100);}
    }
    void SetRadioVolume(double value){
        cfg.RadioVolume=Math.Round(Clamp(value,0,100));
        if(radioPlayer!=null)radioPlayer.Volume=cfg.RadioVolume/100;
        if(radioVolumeLabel!=null)radioVolumeLabel.Text=string.Format("{0:0}%",cfg.RadioVolume);
        if(radioVolumeSave==null){
            radioVolumeSave=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(300)};
            radioVolumeSave.Tick+=delegate{FlushRadioVolume();};
        }
        radioVolumeSave.Stop();radioVolumeSave.Start();
    }
    void FlushRadioVolume(){
        if(radioVolumeSave==null)return;
        radioVolumeSave.Stop();radioVolumeSave=null;Store();
    }
    void BuildRadioPanel(){
        var body=new DockPanel{Margin=new Thickness(16,5,16,8)};
        Put(full,body);
        var header=new DockPanel{Height=28};
        var collapse=Btn(T("Collapse","Свернуть"),()=>Expand(false),32,white,"\uE70E",15);
        Put(header,collapse,Dock.Right);
        var title=Label("Radio3S",15,white);
        title.FontWeight=FontWeights.SemiBold;Put(header,title);
        Put(body,header,Dock.Top);
        var controls=new DockPanel{Height=42,Margin=new Thickness(0,4,0,3)};
        radioButton=Btn("",ToggleRadio,36,white,"lucide:circle-play",28);
        radioButton.Height=36;radioButton.CornerRadius=new CornerRadius(18);
        radioButton.Margin=new Thickness(0,0,10,0);
        Put(controls,radioButton);
        radioVolumeLabel=Label("",12,gray);radioVolumeLabel.Width=39;radioVolumeLabel.TextAlignment=TextAlignment.Right;
        Put(controls,radioVolumeLabel,Dock.Right);
        radioSlider=new Slider{Style=volumeSliderStyle,Minimum=0,Maximum=100,Value=RadioVolume,
            SmallChange=1,LargeChange=10,TickFrequency=1,IsSnapToTickEnabled=true,
            IsMoveToPointEnabled=true,Foreground=white};
        radioSlider.ToolTip=T("Radio volume","Громкость радио");
        System.Windows.Automation.AutomationProperties.SetName(radioSlider,T("Radio volume","Громкость радио"));
        radioSlider.ValueChanged+=delegate{SetRadioVolume(radioSlider.Value);};
        Put(controls,radioSlider);Put(body,controls,Dock.Top);
        radioStatusLabel=Label("",11.5,gray);radioStatusLabel.Margin=new Thickness(1,0,0,0);
        Put(body,radioStatusLabel);UpdateRadioUi();
    }
    void UpdateRadioUi(){
        if(radioButton==null)return;
        bool active=radioPlayer!=null;
        radioButton.Child=Lucide(active?"circle-pause":"circle-play",28,white);
        string action=active?T("Pause radio","Приостановить радио"):T("Play radio","Включить радио");
        radioButton.ToolTip=action;
        System.Windows.Automation.AutomationProperties.SetName(radioButton,action);
        radioVolumeLabel.Text=string.Format("{0:0}%",RadioVolume);
        switch(radioState){
            case RadioState.Connecting:radioStatusLabel.Text=T("Connecting…","Подключение…");break;
            case RadioState.Buffering:radioStatusLabel.Text=T("Buffering…","Буферизация…");break;
            case RadioState.Playing:radioStatusLabel.Text=T("Live","Прямой эфир");break;
            case RadioState.Error:radioStatusLabel.Text=T("Couldn’t play the stream","Не удалось воспроизвести эфир");break;
            default:radioStatusLabel.Text=T("Radio is off","Радио выключено");break;
        }
        radioStatusLabel.Foreground=radioState==RadioState.Error?B("FF6B66"):gray;
        radioStatusLabel.ToolTip=radioState==RadioState.Error?radioError:null;
    }
    void ToggleRadio(){if(radioPlayer==null)StartRadio();else StopRadio();}
    void SetRadioEnabled(bool enabled){
        cfg.RadioEnabled=enabled;
        if(!enabled){
            StopRadio();
            if(radioPanel){radioPanel=false;Refresh();LayoutIsland();}
        }
    }
    void StartRadio(){
        if(!cfg.RadioEnabled||radioPlayer!=null)return;
        try{
            var player=new NativePlayer();
            radioPlayer=player;radioState=RadioState.Connecting;radioError=null;
            player.AutoPlay=false;player.Volume=RadioVolume/100;
            player.PlaybackSession.PlaybackStateChanged+=delegate{Dispatcher.BeginInvoke(new Action(()=>UpdatePlaybackState(player)));};
            player.MediaEnded+=delegate{Dispatcher.BeginInvoke(new Action(()=>{
                if(radioPlayer==player)FailRadio(T("The stream ended","Эфир завершён"));
            }));};
            player.MediaFailed+=(sender,e)=>{
                string error=e.ErrorMessage;
                Dispatcher.BeginInvoke(new Action(()=>{if(radioPlayer==player)FailRadio(error);}));
            };
            UpdateRadioUi();
            feed=new RadioFeed(error=>Dispatcher.BeginInvoke(new Action(()=>{
                if(radioPlayer==player)FailRadio(error);
            })));
            radioSource=MediaSource.CreateFromMediaStreamSource(feed.Source);
            player.Source=radioSource;
            player.Play();
        }catch(Exception e){FailRadio(e.Message);}
    }
    void UpdatePlaybackState(NativePlayer player){
        if(radioPlayer!=player)return;
        var state=player.PlaybackSession.PlaybackState;
        if(state==MediaPlaybackState.Playing){
            if(radioDelay!=null){radioDelay.Stop();radioDelay=null;}
            radioState=RadioState.Playing;UpdateRadioUi();
        }else if(state==MediaPlaybackState.Buffering&&radioState==RadioState.Playing&&radioDelay==null){
            radioDelay=new DispatcherTimer{Interval=TimeSpan.FromSeconds(2)};
            radioDelay.Tick+=delegate{
                radioDelay.Stop();radioDelay=null;
                if(radioPlayer==player&&player.PlaybackSession.PlaybackState==MediaPlaybackState.Buffering){
                    radioState=RadioState.Buffering;UpdateRadioUi();
                }
            };
            radioDelay.Start();
        }
    }
    void ReleaseRadio(){
        if(radioDelay!=null){radioDelay.Stop();radioDelay=null;}
        if(feed!=null){feed.Stop();feed=null;}
        var player=radioPlayer;radioPlayer=null;
        var source=radioSource;radioSource=null;
        if(player!=null){
            try{player.Pause();}catch(Exception){}
            try{player.Source=null;}catch(Exception){}
            try{player.Dispose();}catch(Exception){}
        }
        if(source!=null){try{source.Dispose();}catch(Exception){}}
    }
    void StopRadio(){
        ReleaseRadio();radioState=RadioState.Stopped;radioError=null;UpdateRadioUi();
    }
    void FailRadio(string error){
        ReleaseRadio();radioState=RadioState.Error;radioError=error;UpdateRadioUi();
    }

    // Radio3S sends MPEG-1 Layer III stereo, 44.1 kHz. Keep one HTTP reader
    // independent of the window, feeding the Windows decoder in frame order.
    sealed class RadioFeed {
        const int Rate=44100, Samples=1152, Reserve=Rate*10/Samples;
        static readonly int[] Rates={0,32,40,48,56,64,80,96,112,128,160,192,224,256,320,0};
        readonly BlockingCollection<byte[]> queue=new BlockingCollection<byte[]>(Reserve*2);
        readonly CancellationTokenSource cancel=new CancellationTokenSource();
        readonly Action<string> failed;
        readonly ManualResetEventSlim ready=new ManualResetEventSlim();
        public readonly MediaStreamSource Source;
        long samples;
        public int Connections;
        public int Queued{get{return queue.Count;}}
        public RadioFeed(Action<string> failure){
            failed=failure;
            var mp3=AudioEncodingProperties.CreateMp3(Rate,2,320000);
            Source=new MediaStreamSource(new AudioStreamDescriptor(mp3)){CanSeek=false,BufferTime=TimeSpan.Zero};
            Source.SampleRequested+=(sender,args)=>{
                var request=args.Request;
                var deferral=request.GetDeferral();
                Task.Run(()=>{
                    try{
                        ready.Wait(cancel.Token);
                        var data=queue.Take(cancel.Token);
                        long start=samples*TimeSpan.TicksPerSecond/Rate;
                        samples+=Samples;
                        MediaStreamSample sample;
                        using(var writer=new DataWriter()){
                            writer.WriteBytes(data);
                            sample=MediaStreamSample.CreateFromBuffer(writer.DetachBuffer(),TimeSpan.FromTicks(start));
                        }
                        sample.Duration=TimeSpan.FromTicks(samples*TimeSpan.TicksPerSecond/Rate-start);
                        request.Sample=sample;
                    }catch(Exception e){if(!cancel.IsCancellationRequested)failed(e.Message);}
                    finally{deferral.Complete();}
                });
            };
            new Thread(Read){IsBackground=true,Name="Radio3S"}.Start();
        }
        public void Stop(){cancel.Cancel();}
        void Read(){
            int failures=0;
            while(!cancel.IsCancellationRequested){
                try{
                    ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;
                    var request=WebRequest.CreateHttp(RadioUrl);
                    request.Timeout=15000;request.ReadWriteTimeout=15000;
                    request.AllowReadStreamBuffering=false;
                    Connections++;
                    using(cancel.Token.Register(request.Abort))
                    using(var response=request.GetResponse())
                    using(var stream=new BufferedStream(response.GetResponseStream(),16384)){
                        int frames=0;
                        while(!cancel.IsCancellationRequested){
                            var frame=NextFrame(stream);
                            queue.Add(frame,cancel.Token);
                            if(queue.Count>=Reserve)ready.Set();
                            if(++frames>Reserve*3)failures=0;
                        }
                    }
                }catch(Exception e){
                    if(cancel.IsCancellationRequested)return;
                    if(++failures>3){failed(e.ToString());return;}
                    if(cancel.Token.WaitHandle.WaitOne(2000<<(failures-1)))return;
                }
            }
        }
        static byte[] NextFrame(Stream stream){
            uint header=0;
            for(int i=0;i<65536;i++){
                int next=stream.ReadByte();
                if(next<0)throw new EndOfStreamException();
                header=(header<<8)|(uint)next;
                if((header&0xfffe0c00)!=0xfffa0000)continue;
                int kbps=Rates[(header>>12)&15];
                if(kbps==0)continue;
                int length=144000*kbps/Rate+(int)((header>>9)&1);
                var frame=new byte[length];
                for(int j=0;j<4;j++)frame[j]=(byte)(header>>(24-8*j));
                for(int offset=4;offset<length;){
                    int n=stream.Read(frame,offset,length-offset);
                    if(n==0)throw new EndOfStreamException();
                    offset+=n;
                }
                return frame;
            }
            throw new InvalidDataException("Invalid Radio3S MP3 stream");
        }
    }
}
