using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Xml.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Microsoft.Win32;
using F=System.Windows.Forms;

public class Clip {
    public string Text;
    public string[] Files;
    public byte[] Picture;
}
public class GalleryFilter {
    public string Folder;
    public long Before;
}
public class Settings {
    public List<GalleryFilter> Filters=new List<GalleryFilter>();
    public bool Russian=System.Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName=="ru";
    public int Size=1;
    public double X,Y;
    public string Folder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures),"Screenshots");
}
partial class Island:Window {
    static string root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"DropIsland");
    Settings cfg=new Settings();
    List<Clip> pins=new List<Clip>(), recent=new List<Clip>();
    bool paused,shots,expanded,blocked,busy,broken,testing;
    uint sequence;
    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int key);
    [DllImport("user32.dll")] static extern IntPtr GetClipboardOwner();
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr handle,out int pid);
    Stopwatch printScreen=new Stopwatch();
    bool FromSnippingTool(){
        try{
            int pid;GetWindowThreadProcessId(GetClipboardOwner(),out pid);
            using(var owner=Process.GetProcessById(pid))
                return new[]{"SnippingTool","ScreenClippingHost","ScreenSketch"}.Contains(owner.ProcessName,StringComparer.OrdinalIgnoreCase);
        }catch(Exception){return false;}
    }
    [DllImport("user32.dll")] static extern uint GetClipboardSequenceNumber();
    string T(string en,string ru){return cfg.Russian?ru:en;}
    void Error(Exception e){busy=true; MessageBox.Show(e.Message,"DropIsland",MessageBoxButton.OK,MessageBoxImage.Warning);busy=false;}
    static void Save<TValue>(string file,TValue value,bool encrypt=false){
        Directory.CreateDirectory(root);
        var path=Path.Combine(root,file);
        using(var m=new MemoryStream()){
            new XmlSerializer(typeof(TValue)).Serialize(m,value);
            var b=m.ToArray();
            File.WriteAllBytes(path+".tmp",encrypt?ProtectedData.Protect(b,null,DataProtectionScope.CurrentUser):b);
            if(File.Exists(path))File.Replace(path+".tmp",path,null);
            else File.Move(path+".tmp",path);
        }
    }
    static TValue Load<TValue>(string file,bool encrypt=false) where TValue:new(){
        var path=Path.Combine(root,file);
        if(!File.Exists(path))return new TValue();
        var b=File.ReadAllBytes(path);
        using(var m=new MemoryStream(encrypt?ProtectedData.Unprotect(b,null,DataProtectionScope.CurrentUser):b))
            return (TValue)new XmlSerializer(typeof(TValue)).Deserialize(m);
    }
    void Store(){try{Save("settings.xml",cfg);}catch(Exception e){Error(e);}}
    void Pin(Clip c,bool remove=false){
        var next=new List<Clip>(pins);
        bool was=next.Remove(c);
        if(!remove&&!was)next.Insert(0,c);
        if(was||!remove){
            if(broken){Error(new IOException(T("Cannot read pins","Не удалось прочитать закреплённые записи")));return;}
            try{Save("pins.bin",next,true);}catch(Exception e){Error(e);return;}
        }
        pins=next; recent.Remove(c);
        if(was&&!remove)Remember(c);
        Refresh();
    }
    void Remember(Clip c){
        Predicate<Clip> same=x=>c.Text!=null?c.Text==x.Text:c.Files!=null?x.Files!=null&&c.Files.SequenceEqual(x.Files):x.Picture!=null&&c.Picture.SequenceEqual(x.Picture);
        if(pins.Exists(same))return;
        recent.RemoveAll(same);recent.Insert(0,c);
        int images=0;
        recent=recent.Take(40).Where(x=>x.Picture==null||++images<=6).ToList();
    }
    static byte[] Png(BitmapSource source){
        var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(source));
        using(var m=new MemoryStream()){encoder.Save(m);return m.ToArray();}
    }
    static BitmapSource Decode(Stream stream,int width=0){
        using(stream){
            var b=new BitmapImage();b.BeginInit();b.CacheOption=BitmapCacheOption.OnLoad;
            b.DecodePixelWidth=width;b.StreamSource=stream;b.EndInit();b.Freeze();return b;
        }
    }
    static bool HistoryDisabled(IDataObject data){
        const string key="CanIncludeInClipboardHistory";
        if(!data.GetDataPresent(key))return false;
        var stream=data.GetData(key) as MemoryStream;
        if(stream==null)return true;
        var bytes=stream.ToArray();
        return bytes.Length<4||BitConverter.ToUInt32(bytes,0)==0;
    }
    void Capture(){
        uint now=GetClipboardSequenceNumber();
        if(sequence==now)return;
        if(paused){sequence=now;return;}
        try{
            var d=Clipboard.GetDataObject();
            if(d==null)return;
            if(d.GetDataPresent("ExcludeClipboardContentFromMonitorProcessing")||HistoryDisabled(d)||d.GetDataPresent("Clipboard Viewer Ignore")){sequence=now;return;}
            Clip c=new Clip();
            if(Clipboard.ContainsFileDropList())c.Files=Clipboard.GetFileDropList().Cast<string>().ToArray();
            else if(Clipboard.ContainsImage())c.Picture=Png(Clipboard.GetImage());
            else if(Clipboard.ContainsText())c.Text=Clipboard.GetText();
            if(now!=GetClipboardSequenceNumber())return;
            sequence=now;
            if(c.Picture==null&&string.IsNullOrEmpty(c.Text)&&(c.Files==null||c.Files.Length==0))return;
            bool screenshot=c.Picture!=null&&((printScreen.IsRunning&&printScreen.ElapsedMilliseconds<1800)||FromSnippingTool());
            printScreen.Reset();
            RouteCapture(c,screenshot);

        }catch(ExternalException){}catch(Exception){sequence=now;}
    }
    void RouteCapture(Clip c,bool screenshot){
        if(screenshot)AddScreenshot(c.Picture);
        else Remember(c);
        if(expanded&&shots==screenshot)Refresh();
    }
    void Copy(Clip c,TextBlock icon){
        try{
            if(c.Files!=null){var files=new System.Collections.Specialized.StringCollection();files.AddRange(c.Files);Clipboard.SetFileDropList(files);}
            else if(c.Picture!=null)Clipboard.SetImage(Decode(new MemoryStream(c.Picture)));
            else Clipboard.SetText(c.Text);
            sequence=GetClipboardSequenceNumber();
            icon.Text="\uE73E";icon.Foreground=mint;
            var timer=new DispatcherTimer{Interval=TimeSpan.FromSeconds(1.3)};
            timer.Tick+=delegate{timer.Stop();icon.Text="\uE8C8";icon.Foreground=blue;};timer.Start();
        }catch(Exception e){Error(e);}
    }
    void Clear(){
        try{Clipboard.Clear();sequence=GetClipboardSequenceNumber();recent.Clear();Refresh();}catch(Exception e){Error(e);}
    }
    static Brush B(string hex){return (Brush)new BrushConverter().ConvertFromString("#"+hex);}
    static Brush mint=B("5CF0C2"),blue=B("66B8FF"),gray=B("ADADAD"),white=Brushes.White;
    static TextBlock Label(string text,double size,Brush color,bool glyph=false){
        return new TextBlock{Text=text,FontSize=size,Foreground=color,VerticalAlignment=VerticalAlignment.Center,
            FontFamily=new FontFamily(glyph?"Segoe MDL2 Assets":"Segoe UI"),TextTrimming=TextTrimming.CharacterEllipsis};
    }
    static Border Btn(string title,Action click,double width=0,Brush color=null,string symbol=null,double size=12){
        var normal=Brushes.Transparent;
        var b=new Border{Child=Label(symbol??title,size,color??white,symbol!=null),Background=normal,
            CornerRadius=new CornerRadius(14),Cursor=Cursors.Hand,ToolTip=title};
        ((TextBlock)b.Child).TextAlignment=TextAlignment.Center;
        if(width>0)b.Width=width;
        else b.Padding=new Thickness(7,0,7,0);
        Brush prev=null;
        b.MouseEnter+=delegate{prev=b.Background;b.Background=B("33FFFFFF");};
        b.MouseLeave+=delegate{b.Background=prev??normal;};
        b.MouseLeftButtonUp+=(s,e)=>{e.Handled=true;click();};
        return b;
    }
    static void Put(DockPanel p,UIElement child,Dock side=Dock.Left){DockPanel.SetDock(child,side);p.Children.Add(child);}
    static Grid Pair(UIElement a,UIElement b){
        var g=new Grid();g.ColumnDefinitions.Add(new ColumnDefinition());g.ColumnDefinitions.Add(new ColumnDefinition());
        Grid.SetColumn(b,1);g.Children.Add(a);g.Children.Add(b);return g;
    }
    ContextMenu Menu(){
        var m=new ContextMenu{Background=B("222222"),Foreground=white,BorderBrush=B("444444")};
        m.Opened+=delegate{busy=true;};m.Closed+=delegate{busy=false;};return m;
    }
    static void Item(ContextMenu m,string name,Action a){
        var i=new MenuItem{Header=name};i.Click+=delegate{a();};m.Items.Add(i);
    }
    Border Row(Clip c){
        var p=new DockPanel();bool saved=pins.Contains(c);
        if(c.Picture!=null)Put(p,new Image{Source=Decode(new MemoryStream(c.Picture),116),Width=58,Height=40});
        else Put(p,Label(c.Files!=null?"\uE8A5":"\uE8E4",16,mint,true));
        Border copy=null;
        copy=Btn(T("Copy","Скопировать"),()=>Copy(c,(TextBlock)copy.Child),34,blue,"\uE8C8",15);
        copy.Height=34;copy.Background=B("14FFFFFF");copy.CornerRadius=new CornerRadius(17);
        Put(p,copy,Dock.Right);
        Put(p,Btn(saved?T("Unpin","Открепить"):T("Pin","Закрепить"),()=>Pin(c),32,saved?mint:gray,saved?"\uE77A":"\uE718",14),Dock.Right);
        var text=Label(c.Text??(c.Files!=null?Path.GetFileName(c.Files[0])+(c.Files.Length>1?" +"+(c.Files.Length-1):""):T("Image","Изображение")),14,white);
        text.Margin=new Thickness(10,0,6,0);text.TextWrapping=TextWrapping.Wrap;text.MaxHeight=39;Put(p,text);
        var menu=Menu();Item(menu,T("Remove from history","Удалить из истории"),()=>Pin(c,true));
        return new Border{Child=p,ContextMenu=menu,Background=B("13FFFFFF"),Padding=new Thickness(10),CornerRadius=new CornerRadius(16),Margin=new Thickness(0,0,0,7)};
    }
    const string run=@"Software\Microsoft\Windows\CurrentVersion\Run";
    static string executable{get{return System.Reflection.Assembly.GetExecutingAssembly().Location;}}
    void Preferences(){
        busy=true;
        var panel=new StackPanel{Margin=new Thickness(22)};
        var win=new Window{Title=T("DropIsland Settings","Настройки DropIsland"),Background=B("191919"),Width=420,SizeToContent=SizeToContent.Height,ResizeMode=ResizeMode.NoResize,WindowStartupLocation=WindowStartupLocation.CenterScreen,Content=panel,Topmost=true};
        Action<string> heading=s=>{var l=Label(s,14,white);l.Margin=new Thickness(0,10,0,7);panel.Children.Add(l);};
        heading(T("Island size","Размер островка"));
        var sizes=new ComboBox{ItemsSource=cfg.Russian?new[]{"Маленький","Средний","Большой"}:new[]{"Small","Medium","Large"},SelectedIndex=cfg.Size,Height=28};
        panel.Children.Add(sizes);
        heading(T("Horizontal","По горизонтали"));
        var x=new Slider{Minimum=-area.Width/2,Maximum=area.Width/2,Value=cfg.X};panel.Children.Add(x);
        heading(T("Top offset","Отступ сверху"));
        var y=new Slider{Maximum=area.Height,Value=cfg.Y};panel.Children.Add(y);
        Action adjust=()=>{cfg.Size=sizes.SelectedIndex;cfg.X=Math.Round(x.Value);cfg.Y=Math.Round(y.Value);Build();};
        sizes.SelectionChanged+=delegate{adjust();};x.ValueChanged+=delegate{adjust();};y.ValueChanged+=delegate{adjust();};
        heading("Language / Язык");
        var lang=new ComboBox{ItemsSource=new[]{"English","Русский"},SelectedIndex=cfg.Russian?1:0,Height=28};panel.Children.Add(lang);
        var startup=new CheckBox{Content=T("Start with Windows","Запускать вместе с Windows"),Foreground=white,Margin=new Thickness(0,18,0,18)};
        using(var key=Registry.CurrentUser.OpenSubKey(run))startup.IsChecked=key!=null&&key.GetValue("DropIsland")!=null;
        bool? initialStartup=startup.IsChecked;panel.Children.Add(startup);
        var buttons=Pair(Btn(T("Top center","По центру сверху"),()=>{x.Value=y.Value=0;},0,blue),Btn(T("Done","Готово"),win.Close,0,mint));buttons.Height=32;panel.Children.Add(buttons);
        win.ShowDialog();
        cfg.Russian=lang.SelectedIndex==1;
        try{
            if(startup.IsChecked!=initialStartup){
                using(var key=Registry.CurrentUser.CreateSubKey(run)){
                    if(startup.IsChecked==true)key.SetValue("DropIsland","\""+executable+"\"");
                    else key.DeleteValue("DropIsland",false);
                }
            }
        }catch(Exception e){Error(e);}
        Store();Build();busy=false;
    }
    Island(bool test){
        testing=test;
        WindowStyle=WindowStyle.None;AllowsTransparency=true;Background=Brushes.Transparent;
        ResizeMode=ResizeMode.NoResize;ShowInTaskbar=false;ShowActivated=false;Topmost=true;Title="DropIsland";
        shell.Child=layers;stage.Children.Add(shell);Content=stage;
        if(!test){
            try{cfg=Load<Settings>("settings.xml");cfg.Size=(int)Clamp(cfg.Size,0,2);}catch(Exception e){Error(e);}
            try{pins=Load<List<Clip>>("pins.bin",true);}catch(Exception e){broken=true;Error(e);}
        }
        Build();
        if(test)return;
        sequence=GetClipboardSequenceNumber();
        var timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(40)};
        int ticks=0;
        timer.Tick+=delegate{
            Hover();
            if(!paused&&GetAsyncKeyState(0x2C)!=0)printScreen.Restart();
            if(++ticks%5==0)Capture();
            if(ticks%50==0&&expanded&&shots&&!busy&&Mouse.Captured==null){
                var old=photos;Scan();if(!old.SequenceEqual(photos))Refresh();
            }
        };
        Loaded+=delegate{timer.Start();};
        SystemParameters.StaticPropertyChanged+=delegate{Dispatcher.BeginInvoke(new Action(LayoutIsland));};
    }
    [STAThread] static void Main(string[] args){
        var app=new Application();
        if(args.Contains("--test")){
            try{new Island(true).Test();}catch(Exception e){File.WriteAllText("test.log",e.ToString());Environment.ExitCode=1;}
            return;
        }
        bool first;
        using(var mutex=new System.Threading.Mutex(true,@"Local\DropIsland.WPF",out first)){
            if(first)app.Run(new Island(false));
        }
    }
}
