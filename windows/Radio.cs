using System;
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
    RadioState radioState;
    string radioError;
    DispatcherTimer radioDeadline,radioVolumeSave;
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
        radioButton=Btn("▶",ToggleRadio,36,white,null,15);
        radioButton.Height=36;radioButton.CornerRadius=new CornerRadius(18);
        radioButton.Background=B("1FFFFFFF");radioButton.Margin=new Thickness(0,0,10,0);
        Put(controls,radioButton);
        radioVolumeLabel=Label("",12,gray);radioVolumeLabel.Width=39;radioVolumeLabel.TextAlignment=TextAlignment.Right;
        Put(controls,radioVolumeLabel,Dock.Right);
        radioSlider=new Slider{Style=scaleSliderStyle,Minimum=0,Maximum=100,Value=RadioVolume,
            SmallChange=1,LargeChange=10,TickFrequency=1,IsSnapToTickEnabled=true,
            IsMoveToPointEnabled=true,Foreground=settingsAccent};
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
        ((TextBlock)radioButton.Child).Text=active?"■":"▶";
        string action=active?T("Stop radio","Выключить радио"):T("Play radio","Включить радио");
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
    void StartRadio(){
        if(!cfg.MusicVisualizer||radioPlayer!=null)return;
        try{
            var player=new NativePlayer();
            radioPlayer=player;radioState=RadioState.Connecting;radioError=null;
            player.AutoPlay=false;player.Volume=RadioVolume/100;
            radioDeadline=new DispatcherTimer{Interval=TimeSpan.FromSeconds(18)};
            radioDeadline.Tick+=delegate{
                if(radioPlayer==player)FailRadio(T("Connection timed out","Истекло время подключения"));
            };
            player.MediaOpened+=delegate{Dispatcher.BeginInvoke(new Action(()=>UpdatePlaybackState(player)));};
            player.PlaybackSession.PlaybackStateChanged+=delegate{Dispatcher.BeginInvoke(new Action(()=>UpdatePlaybackState(player)));};
            player.MediaEnded+=delegate{
                Dispatcher.BeginInvoke(new Action(()=>{
                    if(radioPlayer==player)FailRadio(T("The stream ended","Эфир завершён"));
                }));
            };
            player.MediaFailed+=(sender,e)=>{
                string error=e.ErrorMessage;
                Dispatcher.BeginInvoke(new Action(()=>{if(radioPlayer==player)FailRadio(error);}));
            };
            UpdateRadioUi();radioDeadline.Start();
            radioSource=MediaSource.CreateFromUri(new Uri(RadioUrl));
            player.Source=radioSource;
            player.Play();
        }catch(Exception e){FailRadio(e.Message);}
    }
    void UpdatePlaybackState(NativePlayer player){
        if(radioPlayer!=player)return;
        try{
            switch(player.PlaybackSession.PlaybackState){
                case MediaPlaybackState.Playing:
                    radioState=RadioState.Playing;radioDeadline.Stop();break;
                case MediaPlaybackState.Buffering:
                    if(radioState!=RadioState.Buffering){radioDeadline.Stop();radioDeadline.Start();}
                    radioState=RadioState.Buffering;break;
                case MediaPlaybackState.Opening:
                case MediaPlaybackState.Paused:
                case MediaPlaybackState.None:
                    radioState=RadioState.Connecting;
                    if(!radioDeadline.IsEnabled)radioDeadline.Start();
                    break;
            }
            UpdateRadioUi();
        }catch(Exception e){FailRadio(e.Message);}
    }
    void ReleaseRadio(){
        if(radioDeadline!=null){radioDeadline.Stop();radioDeadline=null;}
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
}
