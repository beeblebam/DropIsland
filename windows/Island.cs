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
    public int Size=1; // Legacy size, used to migrate existing settings.
    public double Scale;
    public double WidthFactor=1;
    public bool OpenOnClick;
    public bool ShelfEnabled=true;
    public bool ShowShelfIcon=true;
    public bool RadioEnabled=true;
    public string Accent="";
    public bool MusicVisualizer=true;
    public double RadioVolume=50;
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
        if(expanded&&!shelfOpen&&!radioPanel&&shots==screenshot)Refresh();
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
    static double SystemTextScale(){
        double scale=SystemFonts.MessageFontSize/12.0;
        try{
            object percent=Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Accessibility","TextScaleFactor",100);
            if(percent is int)scale=Math.Max(scale,(int)percent/100.0);
        }catch(System.Security.SecurityException){}catch(UnauthorizedAccessException){}
        return scale;
    }
    readonly double systemTextScale=SystemTextScale();
    static TextBlock Label(string text,double size,Brush color,bool glyph=false){
        var label=new TextBlock{Text=text,FontSize=size,Foreground=color,VerticalAlignment=VerticalAlignment.Center,
            FontFamily=new FontFamily(glyph?"Segoe MDL2 Assets":"Segoe UI"),TextTrimming=TextTrimming.CharacterEllipsis};
        if(!glyph)label.SetResourceReference(LayoutTransformProperty,"IslandTextTransform");
        return label;
    }
    static readonly Dictionary<string,DrawingImage> lucideDrawings=new Dictionary<string,DrawingImage>();
    static double SvgNumber(System.Xml.XmlElement element,string name,double fallback=0){
        string value=element.GetAttribute(name);
        return value.Length==0?fallback:double.Parse(value,System.Globalization.CultureInfo.InvariantCulture);
    }
    static Image Lucide(string name,double size,Brush color){
        string key=name+"|"+color.ToString();
        DrawingImage resource;
        if(!lucideDrawings.TryGetValue(key,out resource)){
            var svg=new System.Xml.XmlDocument();
            using(var stream=System.Reflection.Assembly.GetExecutingAssembly().GetManifestResourceStream("DropIsland.Lucide."+name+".svg"))
                svg.Load(stream);
            var drawings=new DrawingGroup();
            var pen=new Pen(color,2){StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round,LineJoin=PenLineJoin.Round};
            drawings.Children.Add(new GeometryDrawing(Brushes.Transparent,null,new RectangleGeometry(new Rect(0,0,24,24))));
            foreach(System.Xml.XmlElement element in svg.DocumentElement.ChildNodes.OfType<System.Xml.XmlElement>()){
                Geometry shape;
                switch(element.LocalName){
                    case "path":shape=Geometry.Parse(element.GetAttribute("d"));break;
                    case "rect":
                        double rx=SvgNumber(element,"rx");
                        shape=new RectangleGeometry(new Rect(SvgNumber(element,"x"),SvgNumber(element,"y"),
                            SvgNumber(element,"width"),SvgNumber(element,"height")),rx,SvgNumber(element,"ry",rx));break;
                    case "line":
                        shape=new LineGeometry(new Point(SvgNumber(element,"x1"),SvgNumber(element,"y1")),
                            new Point(SvgNumber(element,"x2"),SvgNumber(element,"y2")));break;
                    case "circle":
                        double radius=SvgNumber(element,"r");
                        shape=new EllipseGeometry(new Point(SvgNumber(element,"cx"),SvgNumber(element,"cy")),radius,radius);break;
                    default:continue;
                }
                drawings.Children.Add(new GeometryDrawing(element.GetAttribute("fill")=="currentColor"?color:null,pen,shape));
            }
            resource=new DrawingImage(drawings);resource.Freeze();lucideDrawings.Add(key,resource);
        }
        return new Image{Source=resource,Width=size,Height=size,Stretch=Stretch.Uniform,
            HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
    }
    static Border Btn(string title,Action click,double width=0,Brush color=null,string symbol=null,double size=12){
        var normal=Brushes.Transparent;
        UIElement visual;
        if(symbol!=null&&symbol.StartsWith("lucide:"))visual=Lucide(symbol.Substring(7),size,color??white);
        else{
            var text=Label(symbol??title,size,color??white,symbol!=null);
            text.TextAlignment=TextAlignment.Center;visual=text;
        }
        var b=new Border{Child=visual,Background=normal,
            CornerRadius=new CornerRadius(14),Cursor=Cursors.Hand,ToolTip=title};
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
    static Style roundedMenuItem=(Style)System.Windows.Markup.XamlReader.Parse(@"
        <Style xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='MenuItem'>
            <Setter Property='Foreground' Value='#F5F5F5'/>
            <Setter Property='FontFamily' Value='Segoe UI'/>
            <Setter Property='FontSize' Value='13'/>
            <Setter Property='Padding' Value='12,8'/>
            <Setter Property='Template'>
                <Setter.Value><ControlTemplate TargetType='MenuItem'>
                    <Border x:Name='surface' Background='Transparent' CornerRadius='8' Padding='{TemplateBinding Padding}'>
                        <ContentPresenter ContentSource='Header' RecognizesAccessKey='True'/>
                    </Border>
                    <ControlTemplate.Triggers>
                        <Trigger Property='IsHighlighted' Value='True'>
                            <Setter TargetName='surface' Property='Background' Value='#303030'/>
                            <Setter Property='Foreground' Value='#5CF0C2'/>
                        </Trigger>
                    </ControlTemplate.Triggers>
                </ControlTemplate></Setter.Value>
            </Setter>
        </Style>");
    static ControlTemplate roundedMenuTemplate=(ControlTemplate)System.Windows.Markup.XamlReader.Parse(@"
        <ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' TargetType='ContextMenu'>
            <Border Background='#191919' BorderBrush='#393939' BorderThickness='1' CornerRadius='12' Padding='5'>
                <ItemsPresenter/>
            </Border>
        </ControlTemplate>");
    ContextMenu Menu(){
        var m=new ContextMenu{Background=B("191919"),Foreground=white,BorderBrush=B("393939"),
            MinWidth=218,ItemContainerStyle=roundedMenuItem,HasDropShadow=true,Template=roundedMenuTemplate};
        m.Opened+=delegate{busy=true;};m.Closed+=delegate{busy=false;};return m;
    }
    static void Item(ContextMenu m,string name,Action a){
        var i=new MenuItem{Header=name,Style=roundedMenuItem};i.Click+=delegate{a();};m.Items.Add(i);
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
    static Style settingButtonStyle=(Style)System.Windows.Markup.XamlReader.Parse(@"
        <Style xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='Button'>
            <Setter Property='Cursor' Value='Hand'/>
            <Setter Property='FontFamily' Value='Segoe UI'/>
            <Setter Property='FontSize' Value='13'/>
            <Setter Property='FontWeight' Value='SemiBold'/>
            <Setter Property='Template'>
                <Setter.Value><ControlTemplate TargetType='Button'>
                    <Border x:Name='surface' Background='{TemplateBinding Background}' CornerRadius='10'
                        BorderBrush='Transparent' BorderThickness='1' Padding='{TemplateBinding Padding}'>
                        <ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center' RecognizesAccessKey='True'/>
                    </Border>
                    <ControlTemplate.Triggers>
                        <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='surface' Property='Opacity' Value='.82'/></Trigger>
                        <Trigger Property='IsPressed' Value='True'><Setter TargetName='surface' Property='Opacity' Value='.65'/></Trigger>
                        <Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='surface' Property='BorderBrush' Value='#AAAAAA'/></Trigger>
                    </ControlTemplate.Triggers>
                </ControlTemplate></Setter.Value>
            </Setter>
        </Style>");
    readonly SolidColorBrush settingsAccent=new SolidColorBrush();
    readonly SolidColorBrush settingsInk=new SolidColorBrush();
    static double LinearChannel(byte channel){
        double value=channel/255.0;
        return value<=.04045?value/12.92:Math.Pow((value+.055)/1.055,2.4);
    }
    void ApplyAccent(){
        uint rgb;
        if(string.IsNullOrEmpty(cfg.Accent)||cfg.Accent.Length!=6||
            !uint.TryParse(cfg.Accent,System.Globalization.NumberStyles.HexNumber,System.Globalization.CultureInfo.InvariantCulture,out rgb))
            rgb=0x777B81;
        var color=Color.FromRgb((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb);
        settingsAccent.Color=color;
        double luminance=.2126*LinearChannel(color.R)+.7152*LinearChannel(color.G)+.0722*LinearChannel(color.B);
        settingsInk.Color=luminance>.179?Colors.Black:Colors.White;
    }
    sealed class DialogOwner:F.IWin32Window{
        public IntPtr Handle{get;private set;}
        public DialogOwner(IntPtr handle){Handle=handle;}
    }
    void ChooseAccent(Window owner){
        Color current=settingsAccent.Color;
        using(var dialog=new F.ColorDialog{FullOpen=true,Color=System.Drawing.Color.FromArgb(current.R,current.G,current.B)}){
            if(dialog.ShowDialog(new DialogOwner(new System.Windows.Interop.WindowInteropHelper(owner).Handle))!=F.DialogResult.OK)return;
            cfg.Accent=string.Format("{0:X2}{1:X2}{2:X2}",dialog.Color.R,dialog.Color.G,dialog.Color.B);
            ApplyAccent();
        }
    }
    void ResetAccent(){cfg.Accent="";ApplyAccent();}
    static readonly Style scaleSliderStyle=SliderStyle(false),volumeSliderStyle=SliderStyle(true);
    static Style SliderStyle(bool volume){
        string template=@"
        <Style xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='Slider'>
            <Setter Property='Height' Value='34'/>
            <Setter Property='Template'>
                <Setter.Value><ControlTemplate TargetType='Slider'>
                    <Grid>
                        <Track x:Name='PART_Track'>
                            <Track.DecreaseRepeatButton>
                                <RepeatButton Command='Slider.DecreaseLarge' Background='{TemplateBinding Foreground}' Focusable='False'>
                                    <RepeatButton.Template><ControlTemplate TargetType='RepeatButton'>
                                        <Border Background='{TemplateBinding Background}' Height='TRACK' CornerRadius='RADIUS' VerticalAlignment='Center'/>
                                    </ControlTemplate></RepeatButton.Template>
                                </RepeatButton>
                            </Track.DecreaseRepeatButton>
                            <Track.IncreaseRepeatButton>
                                <RepeatButton Command='Slider.IncreaseLarge' Background='#414141' Focusable='False'>
                                    <RepeatButton.Template><ControlTemplate TargetType='RepeatButton'>
                                        <Border Background='{TemplateBinding Background}' Height='TRACK' CornerRadius='RADIUS' VerticalAlignment='Center'/>
                                    </ControlTemplate></RepeatButton.Template>
                                </RepeatButton>
                            </Track.IncreaseRepeatButton>
                            <Track.Thumb>
                                <Thumb Width='THUMB' Height='THUMB' Background='{TemplateBinding Foreground}' Cursor='Hand'>
                                    <Thumb.Template><ControlTemplate TargetType='Thumb'>
                                        <Border Background='{TemplateBinding Background}' BorderBrush='#D0D0D0' BorderThickness='OUTLINE' CornerRadius='10'/>
                                    </ControlTemplate></Thumb.Template>
                                </Thumb>
                            </Track.Thumb>
                        </Track>
                    </Grid>
                </ControlTemplate></Setter.Value>
            </Setter>
        </Style>";
        return (Style)System.Windows.Markup.XamlReader.Parse(template
            .Replace("TRACK",volume?"2.5":"5").Replace("RADIUS",volume?"1.25":"2.5")
            .Replace("THUMB",volume?"10":"19").Replace("OUTLINE",volume?"0":".8"));
    }
    Button SettingButton(string title,Action action,bool accent=false){
        var button=new Button{Content=title,Style=settingButtonStyle,Height=38,Padding=new Thickness(10,0,10,0),
            Background=accent?settingsAccent:B("303030"),Foreground=accent?settingsInk:white};
        button.Click+=delegate{action();};return button;
    }
    Grid Choices(string[] names,int selected,Action<int> change){
        var grid=new Grid();
        var buttons=new Button[names.Length];
        Action<int> select=index=>{
            for(int j=0;j<buttons.Length;j++){
                buttons[j].Background=j==index?settingsAccent:B("303030");
                buttons[j].Foreground=j==index?settingsInk:white;
            }
        };
        for(int i=0;i<names.Length;i++){
            int index=i;
            grid.ColumnDefinitions.Add(new ColumnDefinition());
            var button=SettingButton(names[i],()=>{select(index);change(index);});
            button.Margin=new Thickness(i==0?0:4,0,i==names.Length-1?0:4,0);
            buttons[i]=button;Grid.SetColumn(button,i);grid.Children.Add(button);
        }
        select(selected);return grid;
    }
    Window SettingsSurface(string title,StackPanel content,double width){
        return new Window{Title=title,WindowStyle=WindowStyle.None,AllowsTransparency=true,Background=Brushes.Transparent,
            Width=width,MaxHeight=Math.Max(200,area.Height-20),SizeToContent=SizeToContent.Height,ResizeMode=ResizeMode.NoResize,
            WindowStartupLocation=WindowStartupLocation.CenterScreen,Topmost=true,ShowInTaskbar=false,
            Content=new Border{Child=new ScrollViewer{Content=content,VerticalScrollBarVisibility=ScrollBarVisibility.Auto},CornerRadius=new CornerRadius(18),Background=B("191919"),
                BorderThickness=new Thickness(1),BorderBrush=B("393939")}};
    }
    void Preferences(){
        busy=true;ApplyAccent();
        var panel=new StackPanel{Margin=new Thickness(24)};
        var win=SettingsSurface(T("DropIsland Settings","Настройки DropIsland"),panel,420);
        win.PreviewKeyDown+=(sender,e)=>{if(e.Key==Key.Escape){win.Close();e.Handled=true;}};
        bool moveRequested=false;
        var title=new DockPanel{Margin=new Thickness(0,0,0,14)};
        var x=SettingButton("×",win.Close);x.Width=32;x.Height=30;x.Foreground=gray;
        Put(title,x,Dock.Right);
        var heading=Label(T("DropIsland Settings","Настройки DropIsland"),20,white);
        heading.FontWeight=FontWeights.SemiBold;
        heading.MouseLeftButtonDown+=(sender,e)=>{try{win.DragMove();}catch(InvalidOperationException){}};
        Put(title,heading);panel.Children.Add(title);
        Action<string> section=text=>{
            var label=Label(text,13,gray);label.Margin=new Thickness(0,15,0,8);panel.Children.Add(label);
        };
        var sizeRow=new DockPanel{Margin=new Thickness(0,15,0,4)};
        var percent=Label(string.Format("{0:0}%",S*100),13,white);
        Put(sizeRow,percent,Dock.Right);Put(sizeRow,Label(T("Island scale","Масштаб островка"),13,gray));
        panel.Children.Add(sizeRow);
        var sizeSlider=new Slider{Style=scaleSliderStyle,Minimum=MinScale,Maximum=MaxScale,Value=S,
            SmallChange=.01,LargeChange=.1,IsMoveToPointEnabled=true,Foreground=settingsAccent};
        sizeSlider.ValueChanged+=delegate{
            cfg.Scale=sizeSlider.Value;percent.Text=string.Format("{0:0}%",S*100);LayoutIsland();
        };
        panel.Children.Add(sizeSlider);
        var widthRow=new DockPanel{Margin=new Thickness(0,12,0,4)};
        var widthPercent=Label(string.Format("{0:0}%",WidthFactor*100),13,white);
        Put(widthRow,widthPercent,Dock.Right);Put(widthRow,Label(T("Island width","Ширина островка"),13,gray));
        panel.Children.Add(widthRow);
        var widthSlider=new Slider{Name="IslandWidth",Style=scaleSliderStyle,Minimum=MinWidthFactor,Maximum=MaxWidthFactor,
            Value=WidthFactor,SmallChange=.01,LargeChange=.1,IsMoveToPointEnabled=true,Foreground=settingsAccent};
        widthSlider.ValueChanged+=delegate{
            cfg.WidthFactor=widthSlider.Value;widthPercent.Text=string.Format("{0:0}%",WidthFactor*100);LayoutIsland();
        };
        panel.Children.Add(widthSlider);
        section(T("Open island","Раскрытие островка"));
        panel.Children.Add(Choices(new[]{T("On hover","При наведении"),T("On click","По клику")},
            cfg.OpenOnClick?1:0,index=>cfg.OpenOnClick=index==1));
        section(T("Position","Положение"));
        panel.Children.Add(SettingButton(T("Free movement","Свободное перемещение"),()=>{moveRequested=true;win.Close();}));
        var topCenter=SettingButton(T("Top center","По центру сверху"),CenterPosition);
        topCenter.Margin=new Thickness(0,8,0,0);panel.Children.Add(topCenter);
        section(T("Accent color","Акцентный цвет"));
        var chooseAccent=SettingButton(T("Choose color…","Выбрать цвет…"),()=>ChooseAccent(win),true);
        var resetAccent=SettingButton(T("Reset accent","Сбросить цвет"),ResetAccent);
        chooseAccent.Margin=new Thickness(0,0,4,0);resetAccent.Margin=new Thickness(4,0,0,0);
        panel.Children.Add(Pair(chooseAccent,resetAccent));
        section(T("Language","Язык"));
        int language=cfg.Russian?1:0;
        panel.Children.Add(Choices(new[]{"English","Русский"},language,index=>language=index));
        bool startup;
        using(var key=Registry.CurrentUser.OpenSubKey(run))startup=key!=null&&key.GetValue("DropIsland")!=null;
        bool initialStartup=startup;
        var autostart=new DockPanel{Margin=new Thickness(0,20,0,22)};
        Button toggle=null;
        Action updateToggle=()=>{
            toggle.Content=startup?T("On","Вкл."):T("Off","Выкл.");
            toggle.Background=startup?settingsAccent:B("303030");
            toggle.Foreground=startup?settingsInk:white;
        };
        toggle=SettingButton("",()=>{startup=!startup;updateToggle();});toggle.Width=85;toggle.Height=32;
        updateToggle();Put(autostart,toggle,Dock.Right);
        Put(autostart,Label(T("Start with Windows","Запускать вместе с Windows"),13,white));
        autostart.Margin=new Thickness(0,20,0,10);
        panel.Children.Add(autostart);
        var musicRow=new DockPanel{Margin=new Thickness(0,0,0,22)};
        Button musicToggle=null;
        Action updateMusicToggle=()=>{
            musicToggle.Content=cfg.MusicVisualizer?T("On","Вкл."):T("Off","Выкл.");
            musicToggle.Background=cfg.MusicVisualizer?settingsAccent:B("303030");
            musicToggle.Foreground=cfg.MusicVisualizer?settingsInk:white;
        };
        musicToggle=SettingButton("",()=>{SetMusicVisualizer(!cfg.MusicVisualizer);updateMusicToggle();});
        musicToggle.Name="MusicVisualizerToggle";musicToggle.Width=85;musicToggle.Height=32;
        System.Windows.Automation.AutomationProperties.SetName(musicToggle,T("Music visualizer","Музыкальный визуализатор"));
        updateMusicToggle();Put(musicRow,musicToggle,Dock.Right);
        Put(musicRow,Label(T("Music visualizer","Музыкальный визуализатор"),13,white));
        musicRow.Margin=new Thickness(0,0,0,10);
        panel.Children.Add(musicRow);
        var radioRow=new DockPanel{Margin=new Thickness(0,0,0,10)};
        Button radioToggle=null;
        Action updateRadioToggle=()=>{
            radioToggle.Content=cfg.RadioEnabled?T("On","Вкл."):T("Off","Выкл.");
            radioToggle.Background=cfg.RadioEnabled?settingsAccent:B("303030");
            radioToggle.Foreground=cfg.RadioEnabled?settingsInk:white;
        };
        radioToggle=SettingButton("",()=>{SetRadioEnabled(!cfg.RadioEnabled);updateRadioToggle();});
        radioToggle.Name="RadioToggle";radioToggle.Width=85;radioToggle.Height=32;
        System.Windows.Automation.AutomationProperties.SetName(radioToggle,T("Radio","Радио"));
        updateRadioToggle();Put(radioRow,radioToggle,Dock.Right);
        Put(radioRow,Label(T("Radio","Радио"),13,white));panel.Children.Add(radioRow);
        var featureRow=new DockPanel{Margin=new Thickness(0,0,0,10)};
        var shelfRow=new DockPanel{Margin=new Thickness(0,0,0,22)};
        Button shelfToggle=null,featureToggle=null;
        Action updateFeature=null;
        Action updateShelfIconToggle=()=>{
            shelfToggle.Content=cfg.ShowShelfIcon?T("On","Вкл."):T("Off","Выкл.");
            shelfToggle.Background=cfg.ShowShelfIcon?settingsAccent:B("303030");
            shelfToggle.Foreground=cfg.ShowShelfIcon?settingsInk:white;
        };
        shelfToggle=SettingButton("",()=>{cfg.ShowShelfIcon=!cfg.ShowShelfIcon;updateShelfIconToggle();});
        shelfToggle.Name="ShelfIconToggle";shelfToggle.Width=85;shelfToggle.Height=32;
        System.Windows.Automation.AutomationProperties.SetName(shelfToggle,T("Show shelf icon","Показывать иконку полки"));
        updateFeature=()=>{
            featureToggle.Content=cfg.ShelfEnabled?T("On","Вкл."):T("Off","Выкл.");
            featureToggle.Background=cfg.ShelfEnabled?settingsAccent:B("303030");
            featureToggle.Foreground=cfg.ShelfEnabled?settingsInk:white;
            shelfRow.IsEnabled=cfg.ShelfEnabled;shelfRow.Opacity=cfg.ShelfEnabled?1:.42;
            updateShelfIconToggle();
        };
        featureToggle=SettingButton("",()=>{
            if(cfg.ShelfEnabled){
                ReadShelf();
                if((shelf.Count>0||shelfWarning)&&!ReturnAll(win,true))return;
            }
            cfg.ShelfEnabled=!cfg.ShelfEnabled;
            shell.AllowDrop=cfg.ShelfEnabled;updateFeature();Store();
        });
        featureToggle.Name="ShelfEnabledToggle";featureToggle.Width=85;featureToggle.Height=32;
        System.Windows.Automation.AutomationProperties.SetName(featureToggle,T("File shelf","Файловая полка"));
        Put(featureRow,featureToggle,Dock.Right);Put(featureRow,Label(T("File shelf","Файловая полка"),13,white));
        panel.Children.Add(featureRow);
        updateFeature();Put(shelfRow,shelfToggle,Dock.Right);
        Put(shelfRow,Label(T("Show shelf icon","Показывать иконку полки"),13,white));panel.Children.Add(shelfRow);
        panel.Children.Add(SettingButton(T("Done","Готово"),win.Close,true));
        win.ShowDialog();
        cfg.Russian=language==1;
        try{
            if(startup!=initialStartup){
                using(var key=Registry.CurrentUser.CreateSubKey(run)){
                    if(startup)key.SetValue("DropIsland","\""+executable+"\"");
                    else key.DeleteValue("DropIsland",false);
                }
            }
        }catch(Exception e){Error(e);}
        Store();Build();busy=false;
        if(moveRequested)BeginFreeMove();
    }

    bool movingPosition;
    Window guides,moveControls;
    Point dragStartScreen;
    Rect dragOrigin;
    [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr hwnd,int index);
    [DllImport("user32.dll")] static extern int SetWindowLong(IntPtr hwnd,int index,int value);
    void BeginFreeMove(){
        if(movingPosition)return;
        movingPosition=true;
        if(expanded)Expand(false);
        ResetHover();
        small.Cursor=Cursors.SizeAll;small.ForceCursor=true;
        var lines=new Grid{IsHitTestVisible=false};
        Color accent=settingsAccent.Color;
        var guideColor=new SolidColorBrush(Color.FromArgb(128,accent.R,accent.G,accent.B));
        lines.Children.Add(new Border{Width=1,Background=guideColor,HorizontalAlignment=HorizontalAlignment.Center});
        lines.Children.Add(new Border{Height=1,Background=guideColor,VerticalAlignment=VerticalAlignment.Center});
        guides=new Window{WindowStyle=WindowStyle.None,AllowsTransparency=true,Background=Brushes.Transparent,
            ShowActivated=false,ShowInTaskbar=false,Topmost=true,ResizeMode=ResizeMode.NoResize,
            Left=0,Top=0,Width=SystemParameters.PrimaryScreenWidth,Height=SystemParameters.PrimaryScreenHeight,
            Content=lines,IsHitTestVisible=false,Focusable=false};
        guides.SourceInitialized+=delegate{
            var hwnd=new System.Windows.Interop.WindowInteropHelper(guides).Handle;
            const int exStyle=-20,transparent=0x20,noActivate=0x08000000;
            SetWindowLong(hwnd,exStyle,GetWindowLong(hwnd,exStyle)|transparent|noActivate);
        };
        guides.Show();
        var panel=new StackPanel{Margin=new Thickness(18)};
        var title=Label(T("Free movement","Свободное перемещение"),16,white);title.FontWeight=FontWeights.SemiBold;
        panel.Children.Add(title);
        var hint=Label(T("Drag the island to the desired position","Перетащите островок в нужное место"),12,gray);
        hint.Margin=new Thickness(0,6,0,14);panel.Children.Add(hint);
        var reset=SettingButton(T("Reset","Сбросить"),ResetPosition);
        var done=SettingButton(T("Done","Готово"),FinishMove,true);
        reset.Margin=new Thickness(0,0,5,0);done.Margin=new Thickness(5,0,0,0);
        panel.Children.Add(Pair(reset,done));
        moveControls=SettingsSurface(T("Free movement","Свободное перемещение"),panel,340);
        moveControls.WindowStartupLocation=WindowStartupLocation.Manual;
        moveControls.Left=area.Left+(area.Width-340)/2;
        moveControls.Top=area.Bottom-150;
        moveControls.Closed+=delegate{if(movingPosition){moveControls=null;FinishMove();}};
        moveControls.PreviewKeyDown+=(sender,e)=>{if(e.Key==Key.Escape){FinishMove();e.Handled=true;}};
        moveControls.Show();
        // Keep the island above the transparent alignment overlay.
        Topmost=false;Topmost=true;
    }
    void CenterPosition(){
        cfg.X=cfg.Y=0;LayoutIsland();
    }
    void ResetPosition(){if(movingPosition)CenterPosition();}
    void MoveIsland(Rect origin,Vector delta){
        if(!movingPosition)return;
        double limit=(area.Width-w)/2-5;
        cfg.X=Math.Round(Clamp(origin.Left-area.Left-limit-5+delta.X,-limit,limit));
        cfg.Y=Math.Round(Clamp(origin.Top-area.Top+delta.Y,0,area.Height-h-5));
        LayoutIsland();
    }
    void FinishMove(){
        if(!movingPosition)return;
        movingPosition=false;
        if(shell.IsMouseCaptured)shell.ReleaseMouseCapture();
        small.ForceCursor=false;small.Cursor=null;
        var options=moveControls;moveControls=null;
        var overlay=guides;guides=null;
        if(options!=null)options.Close();
        if(overlay!=null)overlay.Close();
        blocked=true;ResetHover();Store();
    }
    void ConnectMoveInput(){
        shell.PreviewMouseLeftButtonDown+=(sender,e)=>{
            if(!movingPosition)return;
            e.Handled=true;
            if(motion.IsRunning)return;
            dragStartScreen=PointToScreen(e.GetPosition(this));
            dragOrigin=Bounds(w,h);shell.CaptureMouse();
        };
        shell.PreviewMouseMove+=(sender,e)=>{
            if(!movingPosition||!shell.IsMouseCaptured)return;
            var delta=PresentationSource.FromVisual(this).CompositionTarget.TransformFromDevice.Transform(PointToScreen(e.GetPosition(this))-dragStartScreen);
            MoveIsland(dragOrigin,delta);e.Handled=true;
        };
        shell.PreviewMouseLeftButtonUp+=(sender,e)=>{
            if(!movingPosition)return;
            if(shell.IsMouseCaptured)shell.ReleaseMouseCapture();
            e.Handled=true;
        };
        Closed+=delegate{if(movingPosition)FinishMove();};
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
        ApplyAccent();
        if(!test){
            ReadShelf();
            if(shelf.Count>0||shelfWarning)cfg.ShelfEnabled=true;
        }
        Build();
        ConnectMoveInput();ConnectShelf();
        Closed+=delegate{StopVisualizer();StopRadio();FlushRadioVolume();};
        PreviewKeyDown+=(sender,e)=>{if(e.Key==Key.Escape&&shelfOpen){if(transfer!=null)transfer.Cancel();else HideShelf();e.Handled=true;}else if(e.Key==Key.Escape&&movingPosition){FinishMove();e.Handled=true;}else if(e.Key==Key.Escape&&previewLayer!=null){ClosePreview();e.Handled=true;}else if(e.Key==Key.Escape&&expanded&&radioPanel){Expand(false);e.Handled=true;}};
        if(test)return;
        sequence=GetClipboardSequenceNumber();
        var timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(40)};
        int ticks=0;
        timer.Tick+=delegate{
            Hover();
            if(!paused&&GetAsyncKeyState(0x2C)!=0)printScreen.Restart();
            if(++ticks%5==0)Capture();
            if(ticks%50==0&&expanded&&!shelfOpen&&!radioPanel&&shots&&!busy&&previewLayer==null&&Mouse.Captured==null){
                var old=photos;Scan();if(!old.SequenceEqual(photos))Refresh();
            }
        };
        Loaded+=delegate{timer.Start();SetMusicVisualizer(cfg.MusicVisualizer);};
        SystemParameters.StaticPropertyChanged+=delegate{Dispatcher.BeginInvoke(new Action(LayoutIsland));};
    }
    [STAThread] static void Main(string[] args){
        var app=new Application();
        if(args.Contains("--shelf-test")){
            try{new Island(true).TestShelf();}catch(Exception e){File.WriteAllText("build/shelf-test.log",e.ToString());Environment.ExitCode=1;}
            return;
        }
        if(args.Contains("--radio-test")){
            try{new Island(true).TestRadio();}catch(Exception e){File.WriteAllText("build/radio-test.log",e.ToString());Environment.ExitCode=1;}
            return;
        }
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
