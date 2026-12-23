using System;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Microsoft.Win32;
using F=System.Windows.Forms;

partial class Island {
    Canvas stage=new Canvas();
    Border shell=new Border{BorderBrush=B("1CFFFFFF"),BorderThickness=new Thickness(.6),ClipToBounds=false};
    Grid layers=new Grid();
    DockPanel full,small;
    ScrollViewer list;
    // Work in the original medium-size layout and scale it in device-independent units.
    const double BaseW=436,BaseH=408,BaseCompactW=132,BaseCompactH=30;
    const double EdgeWidth=BaseCompactH+10,WaveInset=4;
    const double BaseRadioW=280,BaseRadioH=116;
    bool radioPanel;
    double PanelWidth{get{return shelfOpen?ShelfWidth*S:radioPanel?BaseRadioW*S:W;}}
    double PanelHeight{get{return shelfOpen?ShelfHeight*S:radioPanel?BaseRadioH*S:H;}}
    double MaxScale{get{return Math.Max(.1,Math.Min(1.8,Math.Min((area.Width-12)/BaseW,(area.Height-12)/BaseH)));}}
    double MinScale{get{return Math.Min(.75,MaxScale);}}
    double S{
        get{
            double value=cfg.Scale>0&&!double.IsInfinity(cfg.Scale)?cfg.Scale:new[]{.8,1,1.25}[(int)Clamp(cfg.Size,0,2)];
            return Clamp(value,MinScale,MaxScale);
        }
    }
    double W{get{return BaseW*S;}}
    double H{get{return BaseH*S;}}
    const double MinWidthFactor=.95,MaxWidthFactor=2;
    double WidthFactor{get{return double.IsNaN(cfg.WidthFactor)?1:Clamp(cfg.WidthFactor,MinWidthFactor,MaxWidthFactor);}}
    double w{get{return BaseCompactW*WidthFactor*S;}}
    double h{get{return BaseCompactH*S;}}
    Rect area{get{return SystemParameters.WorkArea;}}
    static double Clamp(double x,double a,double b){return Math.Max(a,Math.Min(b,x));}
    Rect Bounds(double width,double height){
        return new Rect(Clamp(area.Left+(area.Width-width)/2+cfg.X,area.Left+5,area.Right-width-5),
            Clamp(area.Top+cfg.Y,area.Top+2,area.Bottom-height-5),width,height);
    }
    void LayoutIsland(){
        DismissPreview();
        var r=Bounds(W,H);
        Left=r.Left;Top=r.Top;Width=W;Height=H;
        SizeFullPanel();small.Width=BaseCompactW*WidthFactor-2;UpdateBadge();small.Height=BaseCompactH-2;
        // Cancel only the panel zoom for text. WPF still applies the monitor DPI.
        double textZoom=systemTextScale/S;
        full.Resources["IslandTextTransform"]=new ScaleTransform(textZoom,textZoom);
        full.LayoutTransform=new ScaleTransform(S,S);small.LayoutTransform=new ScaleTransform(S,S);
        Frame(expanded?1:0);
    }
    void SizeFullPanel(){
        full.Width=(radioPanel?BaseRadioW:BaseW)-2;full.Height=(radioPanel?BaseRadioH:BaseH)-2;
    }
    void Frame(double t,Rect? overrideRect=null){
        frameProgress=t;
        var canvas=Bounds(W,H);var a=Bounds(w,h);var b=Bounds(PanelWidth,PanelHeight);
        var bounds=overrideRect??new Rect(a.Left+(b.Left-a.Left)*t-canvas.Left,a.Top+(b.Top-a.Top)*t-canvas.Top,
            w+(PanelWidth-w)*t,h+(PanelHeight-h)*t);
        Canvas.SetLeft(shell,bounds.Left);Canvas.SetTop(shell,bounds.Top);
        shell.Width=bounds.Width;shell.Height=bounds.Height;
        double radius=h/2+(26*S-h/2)*t;
        shell.CornerRadius=new CornerRadius(radius);
        
        full.Opacity=Clamp((t-.38)/.62,0,1);small.Opacity=Math.Max(0,1-t*3);
        full.IsHitTestVisible=t==1;small.IsHitTestVisible=t==0;
        byte v=(byte)(19*t);
        shell.Background=new LinearGradientBrush(Colors.Black,Color.FromRgb(v,v,v),90);stage.InvalidateArrange();shell.Clip=new RectangleGeometry(new Rect(0,0,shell.Width,shell.Height),radius,radius);
    }
    Stopwatch motion=new Stopwatch(),hover=new Stopwatch();
    int hoverTarget;
    void ResetHover(){hover.Reset();hoverTarget=0;}
    void Expand(bool open){
        if((movingPosition&&open)||motion.IsRunning||expanded==open)return;
        expanded=open;blocked=!open;ResetHover();
        if(open)Refresh();
        if(!SystemParameters.ClientAreaAnimation){Frame(open?1:0);return;}
        motion.Restart();CompositionTarget.Rendering+=Animate;
    }
    void Animate(object sender,EventArgs args){
        double duration=expanded?.42:.34;
        double p=Clamp(motion.Elapsed.TotalSeconds/duration,0,1);
        // Critically damped spring with a smooth final approach to the exact size.
        double response=1-(1+8*p)*Math.Exp(-8*p);
        double tail=Clamp((p-.75)/.25,0,1);
        response+=(1-response)*tail*tail*(3-2*tail);
        if(p>=1){
            response=1;motion.Stop();CompositionTarget.Rendering-=Animate;
        }
        if(shelfMotion)ShelfFrame(response);else Frame(expanded?response:1-response);
    }
    Point CursorPos(){var p=F.Cursor.Position;return PointFromScreen(new Point(p.X,p.Y));}
    void Hover(){
        var p=CursorPos();p.Offset(Left,Top);
        Hover(p);
    }
    void Hover(Point p){
        if(shelfDrag||transfer!=null){ResetHover();return;}
        var r=Bounds(w,h);var big=Bounds(PanelWidth,PanelHeight);big.Inflate(5,5);
        int target=0;
        if(!expanded&&!cfg.OpenOnClick&&r.Contains(p)){
            double x=(p.X-r.Left)/S-1;
            if(x<ClipboardWidth)target=1;
            else if(ShelfIconVisible&&x<ClipboardWidth+HighlightSize)target=4;
            else if(x>small.Width-EdgeWidth)target=2;
            else if(HiddenShelf)target=5;
        }else if(expanded&&!big.Contains(p))target=3;
        if(!r.Contains(p)||(!expanded&&target==0))blocked=false;
        if(movingPosition||motion.IsRunning||busy||blocked||Mouse.Captured!=null||target==0){
            ResetHover();return;
        }
        if(hoverTarget!=target){hoverTarget=target;hover.Restart();return;}
        if(hover.ElapsedMilliseconds<(expanded?260:target==5?480:120))return;
        if(target>=4){ShowShelf();centerShelf=target==5;return;}
        if(target==3&&shelfOpen){HideShelf();return;}
        if(target==3&&previewLayer!=null){ClosePreview();ResetHover();return;}
        if(!expanded)OpenSection(target==2);
        else Expand(false);
    }
    static readonly Brush compactHighlight=B("33FFFFFF");
    static Border CompactButton(string icon,string title,double width,double anchor,Action click){
        var plate=new Border{Width=HighlightSize,Height=HighlightSize,CornerRadius=new CornerRadius(8),
            HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Center,
            Margin=new Thickness(anchor-HighlightSize/2,0,0,0),Padding=new Thickness(2),
            Child=Lucide(icon,18,white),Background=Brushes.Transparent};
        var stack=new Grid();stack.Children.Add(plate);
        var hit=new Border{Width=width,Child=stack,Background=Brushes.Transparent,ToolTip=title,Cursor=Cursors.Hand};
        hit.MouseEnter+=delegate{plate.Background=compactHighlight;};
        hit.MouseLeave+=delegate{plate.Background=Brushes.Transparent;};
        hit.MouseLeftButtonUp+=(sender,e)=>{e.Handled=true;click();};
        return hit;
    }
    void Build(){
        DismissPreview();layers.Children.Clear();
        small=new DockPanel{VerticalAlignment=VerticalAlignment.Top,HorizontalAlignment=HorizontalAlignment.Center};
        full=new DockPanel{VerticalAlignment=VerticalAlignment.Top,HorizontalAlignment=HorizontalAlignment.Center};
        layers.Children.Add(full);layers.Children.Add(small);
        Put(small,CompactButton("clipboard-list",T("Clipboard","Буфер обмена"),ClipboardWidth,IconAnchor,()=>OpenSection(false)));
        Put(small,CompactButton("images",T("Screenshots","Снимки экрана"),EdgeWidth,EdgeWidth-IconAnchor,()=>OpenSection(true)),Dock.Right);
        var center=new Border{Background=Brushes.Transparent,Cursor=Cursors.Arrow};
        center.MouseRightButtonUp+=(sender,e)=>{
            if(cfg.OpenOnClick&&HiddenShelf&&!movingPosition&&!expanded&&!motion.IsRunning){
                e.Handled=true;ShowShelf();
            }
        };
        scopeLine=new System.Windows.Shapes.Path{Height=12,Stroke=Brushes.White,StrokeThickness=1,
            StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round,StrokeLineJoin=PenLineJoin.Round,
            HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center,
            Stretch=Stretch.None,IsHitTestVisible=false,Visibility=Visibility.Hidden,Opacity=0};
        // Extend the drawing into the empty padding of each edge button without changing hit areas.
        scopeLine.Margin=new Thickness(-WaveInset,0,-WaveInset,0);
        MountBadge(center);
        Put(small,center);
        Point pressedAt=new Point();
        bool moved=false;
        center.MouseLeftButtonDown+=(sender,e)=>{
            if(movingPosition)return;
            pressedAt=e.GetPosition(center);moved=false;
            center.CaptureMouse();e.Handled=true;
        };
        center.MouseMove+=(sender,e)=>{
            if(center.IsMouseCaptured&&(e.GetPosition(center)-pressedAt).Length>4)moved=true;
        };
        center.MouseLeftButtonUp+=(sender,e)=>{
            if(!center.IsMouseCaptured)return;
            center.ReleaseMouseCapture();
            e.Handled=true;
            ResetHover();
            if(!moved&&new Rect(center.RenderSize).Contains(e.GetPosition(center)))OpenCenter();
        };
        LayoutIsland();Refresh();
    }
    System.Windows.Shapes.Path scopeLine;
    WasapiLoopback loopback;
    DispatcherTimer scopeTimer;
    readonly double[] trace=new double[WaveBuffer.PointCount];
    void SetMusicVisualizer(bool enabled){
        cfg.MusicVisualizer=enabled;
        if(!enabled){StopVisualizer();return;}
        if(loopback!=null)return;
        loopback=new WasapiLoopback();
        scopeTimer=new DispatcherTimer(DispatcherPriority.Background){Interval=TimeSpan.FromMilliseconds(33)};
        scopeTimer.Tick+=delegate{PaintWave(loopback==null?null:loopback.Latest);};
        scopeTimer.Start();
    }
    void StopVisualizer(){
        if(scopeTimer!=null){scopeTimer.Stop();scopeTimer=null;}
        var capture=loopback;loopback=null;
        if(capture!=null)capture.Dispose();
        Array.Clear(trace,0,trace.Length);
        if(scopeLine!=null){
            scopeLine.Opacity=0;scopeLine.Visibility=Visibility.Hidden;scopeLine.Data=null;
        }
    }
    void PaintWave(WaveFrame frame){
        if(scopeLine==null)return;
        if(!cfg.MusicVisualizer||expanded||movingPosition||frame==null||!frame.IsFresh){
            scopeLine.Opacity=Math.Max(0,scopeLine.Opacity-.35);
            if(scopeLine.Opacity==0){
                scopeLine.Visibility=Visibility.Hidden;scopeLine.Data=null;Array.Clear(trace,0,trace.Length);
            }
            return;
        }
        for(int i=0;i<trace.Length;i++){
            double amplitude=Math.Tanh(frame.Samples[i]*4.5)*5.35;
            trace[i]=trace[i]*.25+amplitude*.75;
        }
        var geometry=new StreamGeometry();
        double step=(scopeLine.Width-1)/(trace.Length-1);
        using(var path=geometry.Open()){
            path.BeginFigure(new Point(.5,6-trace[0]),false,false);
            for(int i=0;i<trace.Length-1;i++){
                double a=6-trace[i],b=6-trace[i+1];
                double previous=6-trace[Math.Max(0,i-1)],next=6-trace[Math.Min(trace.Length-1,i+2)];
                double x=.5+i*step;
                path.BezierTo(new Point(x+step/3,Clamp(a+(b-previous)/6,.55,11.45)),
                    new Point(x+2*step/3,Clamp(b-(next-a)/6,.55,11.45)),new Point(x+step,b),true,false);
            }
        }
        geometry.Freeze();
        scopeLine.Data=geometry;
        scopeLine.Visibility=Visibility.Visible;scopeLine.Opacity=Math.Min(1,scopeLine.Opacity+.35);
    }
    void OpenSection(bool showShots){
        if(movingPosition||expanded||motion.IsRunning)return;
        radioPanel=false;shots=showShots;Expand(true);
    }
    void OpenCenter(){
        if(movingPosition||expanded||motion.IsRunning)return;
        if(cfg.OpenOnClick&&HiddenShelf&&!cfg.RadioEnabled){ShowShelf();return;}
        radioPanel=cfg.RadioEnabled;Expand(true);
    }
    void Pause(){paused=!paused;sequence=GetClipboardSequenceNumber();Refresh();}
    void More(Border anchor){
        var m=Menu();
        Item(m,paused?T("Resume","Продолжить"):T("Pause","Пауза"),Pause);
        Item(m,T("Clear history except pins","Очистить историю, кроме закреплённых"),()=>{recent.Clear();Refresh();});
        Item(m,T("Screenshot folder…","Папка снимков…"),Choose);
        Item(m,T("Quit DropIsland","Завершить DropIsland"),Close);
        m.PlacementTarget=anchor;
        m.Placement=System.Windows.Controls.Primitives.PlacementMode.Bottom;
        m.HorizontalOffset=-170;m.VerticalOffset=6;m.IsOpen=true;
    }
    void Refresh(){
        if(previewLayer!=null){previewRefreshPending=true;return;}
        double galleryOffset=shots&&list!=null?list.VerticalOffset:0;
        full.Children.Clear();
        list=null;SizeFullPanel();
        radioButton=null;radioStatusLabel=null;radioVolumeLabel=null;radioSlider=null;
        if(radioPanel){BuildRadioPanel();return;}
        var bar=new DockPanel{Height=BaseH-374,LastChildFill=false};Put(full,bar,Dock.Top);
        Put(bar,Btn(T("Collapse","Свернуть"),()=>Expand(false),56,white,"\uE70E",15));
        Border more=null;
        more=Btn(T("More","Ещё"),()=>More(more),36,white,"lucide:ellipsis",18);
        more.Height=26;more.Margin=new Thickness(4,0,5,0);
        more.CornerRadius=new CornerRadius(10);more.Background=B("14FFFFFF");
        Put(bar,more,Dock.Right);
        Put(bar,Btn(T("Settings","Настройки"),Preferences,32,white,"lucide:settings-2",18),Dock.Right);
        var body=new DockPanel{Margin=new Thickness(16,0,16,17)};Put(full,body);
        Put(body,SectionTabs(shots?1:0),Dock.Top);
        var foot=new DockPanel{Height=29,Margin=new Thickness(0,12,0,0)};Put(body,foot,Dock.Bottom);
        if(shots){
            var clear=Btn(T("Clear","Очистить"),ClearGallery,0,B("FF6B66"));
            clear.Background=B("21FF0000");
            clear.ToolTip=T("Hide screenshots without deleting files","Скрыть снимки, сохранив файлы на диске");
            Put(foot,clear,Dock.Right);
            Put(foot,Btn(T("Folder","Папка"),Choose,0,blue),Dock.Right);
            var hint=Label(T("Drag to another window","Перетащите снимок в окно"),11,gray);
            hint.TextWrapping=TextWrapping.Wrap;Put(foot,hint);
            Gallery(body);
            if(list!=null&&galleryOffset>0)list.ScrollToVerticalOffset(galleryOffset);
        }else{
            Put(foot,Btn(paused?T("▶  Resume","▶  Продолжить"):T("Ⅱ  Pause","Ⅱ  Пауза"),Pause,0,mint));
            var clear=Btn(T("Clear clipboard","Очистить буфер"),Clear,0,B("FF6B66"));clear.Background=B("21FF0000");Put(foot,clear,Dock.Right);
            var count=Label(recent.Count+T(" of 40"," из 40"),12,gray);count.TextAlignment=TextAlignment.Center;Put(foot,count);
            if(pins.Count+recent.Count==0)Empty(body,T("Your history is empty","История пуста"),T("Copy text or an image with Ctrl+C","Скопируйте текст или изображение с помощью Ctrl+C"));
            else{
                var rows=new StackPanel();foreach(var c in pins.Concat(recent))rows.Children.Add(Row(c));
                Put(body,new ScrollViewer{Content=rows,VerticalScrollBarVisibility=ScrollBarVisibility.Hidden});
            }
        }
    }
    void Empty(DockPanel body,string title,string hint){
        var stack=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
        var icon=Lucide(shots?"images":"clipboard-list",32,white);
        icon.Margin=new Thickness(0,5,0,5);stack.Children.Add(icon);
        foreach(var l in new[]{Label(title,15,white),Label(hint,12,gray)}){
            l.TextWrapping=TextWrapping.Wrap;l.TextAlignment=TextAlignment.Center;l.HorizontalAlignment=HorizontalAlignment.Center;l.Margin=new Thickness(0,5,0,5);stack.Children.Add(l);
        }
        Put(body,stack);
    }
    void Choose(){
        busy=true;
        using(var dialog=new F.FolderBrowserDialog{SelectedPath=cfg.Folder}){
            if(dialog.ShowDialog()==F.DialogResult.OK){cfg.Folder=dialog.SelectedPath;Store();shots=true;Refresh();}
        }
        busy=false;
    }
    string[] photos=new string[0];bool failed;
    class Shot {
        public string Name=Guid.NewGuid().ToString("N")+".png";
        public byte[] Bytes;
        public DateTime Time=DateTime.UtcNow;
        public string Export(){
            string path=Path.Combine(Path.GetTempPath(),"DropIsland-"+Name);
            if(!File.Exists(path))File.WriteAllBytes(path,Bytes);
            return path;
        }
    }
    readonly System.Collections.Generic.List<Shot> captures=new System.Collections.Generic.List<Shot>();
    void AddScreenshot(byte[] bytes){
        captures.Insert(0,new Shot{Bytes=bytes});
        if(captures.Count>6)captures.RemoveAt(6);
    }
    bool SameFolder(GalleryFilter filter){return string.Equals(cfg.Folder,filter.Folder,StringComparison.OrdinalIgnoreCase);}
    void ClearGallery(){
        if(photos.Length==0)return;
        cfg.Filters.RemoveAll(SameFolder);
        cfg.Filters.Add(new GalleryFilter{Folder=cfg.Folder,Before=DateTime.UtcNow.Ticks});
        captures.Clear();printScreen.Reset();Store();Refresh();
    }
    void Scan(){
        var filter=cfg.Filters.Find(SameFolder);
        long cutoff=filter==null?0:filter.Before;
        try{
            photos=new DirectoryInfo(cfg.Folder).EnumerateFiles().Where(f=>Math.Max(f.CreationTimeUtc.Ticks,f.LastWriteTimeUtc.Ticks)>cutoff&&new[]{".jpg",".jpeg",".png",".bmp",".tiff",".webp",".heic"}.Contains(f.Extension.ToLowerInvariant())).OrderByDescending(f=>f.LastWriteTimeUtc).Take(60).Select(f=>f.FullName).ToArray();failed=false;
        }catch(Exception){photos=new string[0];failed=Directory.Exists(cfg.Folder)||!cfg.Folder.EndsWith("Screenshots");}
        photos=captures.Select(c=>c.Name).Concat(photos).Take(60).ToArray();
    }
    void Gallery(DockPanel body){
        Scan();
        if(photos.Length==0){Empty(body,failed?T("Cannot access folder","Нет доступа к папке"):T("No screenshots yet","Снимков пока нет"),T("Take a screenshot with PrtSc","Сделайте снимок с помощью PrtSc"));return;}
        var rows=new StackPanel();
        for(int i=0;i<photos.Length;i+=2)rows.Children.Add(Pair(Tile(photos[i]),i+1<photos.Length?Tile(photos[i+1]):new Border()));
        list=new ScrollViewer{Content=rows,VerticalScrollBarVisibility=ScrollBarVisibility.Hidden};
        Put(body,list);
    }
    Border Tile(string path){
        var shot=captures.Find(c=>c.Name==path);
        Func<string> file=()=>shot==null?path:shot.Export();
        var tile=new Border{Height=105,Margin=new Thickness(4),Background=B("222222"),Cursor=Cursors.Hand,ToolTip=Path.GetFileName(path)};
        tile.SizeChanged+=delegate{tile.Clip=new RectangleGeometry(new Rect(tile.RenderSize),13,13);};
        System.Threading.Tasks.Task.Run(()=>{
            try{
                var bmp=Decode(shot==null?(Stream)File.OpenRead(path):new MemoryStream(shot.Bytes),420);
                Dispatcher.BeginInvoke(new Action(()=>tile.Child=new Image{Source=bmp,Stretch=Stretch.UniformToFill}));
            }catch(Exception){Dispatcher.BeginInvoke(new Action(()=>tile.Child=Label(Path.GetFileName(path),12,gray)));}
        });
        var menu=Menu();
        Action open=()=>{try{Process.Start(file());}catch(Exception e){Error(e);}};
        Item(menu,T("Open","Открыть"),open);
        if(shot==null)Item(menu,T("Show in Explorer","Показать в Проводнике"),()=>Process.Start("explorer.exe","/select,\""+path+"\""));
        tile.ContextMenu=menu;Point down=new Point();
        tile.MouseLeftButtonDown+=(s,e)=>{down=e.GetPosition(tile);tile.CaptureMouse();};
        tile.MouseLeftButtonUp+=(s,e)=>{
            if(!tile.IsMouseCaptured)return;
            tile.ReleaseMouseCapture();
            if(new Rect(tile.RenderSize).Contains(e.GetPosition(tile)))OpenPreview(tile,path,shot);
        };
        tile.MouseMove+=(s,e)=>{
            if(!tile.IsMouseCaptured||(e.GetPosition(tile)-down).Length<5)return;
            tile.ReleaseMouseCapture();busy=true;
            try{DragDrop.DoDragDrop(tile,new DataObject(DataFormats.FileDrop,new[]{file()}),DragDropEffects.Copy);}catch(Exception ex){Error(ex);}
            finally{busy=false;}
        };
        return tile;
    }

    Canvas previewLayer;
    Border previewSource,previewCard;
    Rect previewOrigin;
    bool previewClosing,previewRefreshPending;
    void OpenPreview(Border tile,string path,Shot shot){
        if(previewLayer!=null||!expanded)return;
        var thumbnail=tile.Child as Image;
        if(thumbnail==null)return;
        var bitmap=thumbnail.Source as BitmapSource;
        if(bitmap==null)return;
        var anchor=tile.TransformToAncestor(layers).TransformBounds(new Rect(tile.RenderSize));
        var viewport=list.TransformToAncestor(layers).TransformBounds(new Rect(list.RenderSize));
        anchor.Intersect(viewport);
        if(anchor.IsEmpty||anchor.Width<1||anchor.Height<1)return;
        previewOrigin=anchor;
        previewSource=tile;
        previewLayer=new Canvas{Background=new SolidColorBrush(Color.FromArgb(245,17,17,17)),ClipToBounds=true};
        previewCard=new Border{CornerRadius=new CornerRadius(13*S),Background=B("222222"),
            Child=new Image{Source=bitmap,Stretch=Stretch.UniformToFill},Cursor=Cursors.Hand};
        var card=previewCard;
        card.SizeChanged+=delegate{card.Clip=new RectangleGeometry(new Rect(card.RenderSize),13*S,13*S);};
        previewLayer.Children.Add(card);
        var close=Btn(T("Close preview","Закрыть превью"),ClosePreview,34,white,"\uE711",13);
        close.Height=30;close.LayoutTransform=new ScaleTransform(S,S);Canvas.SetLeft(close,W-50*S);Canvas.SetTop(close,6*S);
        previewLayer.Children.Add(close);
        previewLayer.MouseLeftButtonUp+=(sender,e)=>{
            if(e.Handled)return;
            ClosePreview();e.Handled=true;
        };
        card.ContextMenu=tile.ContextMenu;
        previewLayer.MouseLeftButtonDown+=(sender,e)=>{
            if(e.ClickCount!=2)return;
            try{Process.Start(shot==null?path:shot.Export());}catch(Exception ex){Error(ex);}
            ClosePreview();e.Handled=true;
        };
        layers.Children.Add(previewLayer);
        tile.Opacity=0;
        double scale=Math.Min((W-34*S)/bitmap.PixelWidth,(H-72*S)/bitmap.PixelHeight);
        double width=bitmap.PixelWidth*scale,height=bitmap.PixelHeight*scale;
        Rect destination=new Rect((W-width)/2,(H-height)/2,width,height);
        SetPreviewRect(anchor);
        AnimatePreview(destination,false);
        System.Threading.Tasks.Task.Run(()=>{
            try{
                var image=Decode(shot==null?(Stream)File.OpenRead(path):new MemoryStream(shot.Bytes),1280);
                Dispatcher.BeginInvoke(new Action(()=>{
                    if(previewCard==card&&!previewClosing)((Image)card.Child).Source=image;
                }));
            }catch(Exception){}
        });
    }
    void SetPreviewRect(Rect r){
        Canvas.SetLeft(previewCard,r.X);Canvas.SetTop(previewCard,r.Y);
        previewCard.Width=r.Width;previewCard.Height=r.Height;
    }
    void AnimatePreview(Rect destination,bool closing){
        if(!SystemParameters.ClientAreaAnimation){
            SetPreviewRect(destination);if(closing)DismissPreview();return;
        }
        var card=previewCard;
        var ease=new CubicEase{EasingMode=EasingMode.EaseInOut};
        var duration=TimeSpan.FromMilliseconds(closing?260:340);
        var backdrop=(SolidColorBrush)previewLayer.Background;
        var opacity=new DoubleAnimation(closing?backdrop.Opacity:0,closing?0:1,duration){EasingFunction=ease};
        backdrop.BeginAnimation(Brush.OpacityProperty,opacity);
        Action<DependencyProperty,double,double,bool> animate=(property,from,to,finish)=>{
            var animation=new DoubleAnimation(from,to,duration){EasingFunction=ease};
            if(finish)animation.Completed+=delegate{if(previewCard==card)DismissPreview();};
            card.BeginAnimation(property,animation);
        };
        animate(Canvas.LeftProperty,Canvas.GetLeft(card),destination.X,false);
        animate(Canvas.TopProperty,Canvas.GetTop(card),destination.Y,false);
        animate(FrameworkElement.WidthProperty,card.Width,destination.Width,false);
        animate(FrameworkElement.HeightProperty,card.Height,destination.Height,closing);
    }
    void ClosePreview(){
        if(previewLayer==null||previewClosing)return;
        previewClosing=true;
        AnimatePreview(previewOrigin,true);
    }
    void DismissPreview(){
        if(previewLayer==null)return;
        layers.Children.Remove(previewLayer);
        previewSource.Opacity=1;
        previewLayer=null;previewCard=null;previewSource=null;previewClosing=false;
        if(previewRefreshPending){previewRefreshPending=false;Refresh();}
    }
}
