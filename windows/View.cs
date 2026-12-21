using System;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Win32;
using F=System.Windows.Forms;

partial class Island {
    Canvas stage=new Canvas();
    Border shell=new Border{BorderBrush=B("1CFFFFFF"),BorderThickness=new Thickness(.6),ClipToBounds=false};
    Grid layers=new Grid();
    DockPanel full,small;
    ScrollViewer list=new ScrollViewer{VerticalScrollBarVisibility=ScrollBarVisibility.Hidden};
    double W{get{return new[]{392,436,490}[cfg.Size];}}
    double H{get{return Math.Max(34,h)+374;}}
    double w{get{return new[]{104,132,164}[cfg.Size];}}
    double h{get{return new[]{26,30,36}[cfg.Size];}}
    Rect area{get{return SystemParameters.WorkArea;}}
    static double Clamp(double x,double a,double b){return Math.Max(a,Math.Min(b,x));}
    Rect Bounds(double width,double height){
        return new Rect(Clamp(area.Left+(area.Width-width)/2+cfg.X,area.Left+5,area.Right-width-5),
            Clamp(area.Top+cfg.Y,area.Top+2,area.Bottom-height-5),width,height);
    }
    void LayoutIsland(){
        var r=Bounds(W,H);
        Left=r.Left;Top=r.Top;Width=W;Height=H;
        full.Width=W-2;full.Height=H-2;small.Width=w-2;small.Height=h-2;
        Frame(expanded?1:0);
    }
    void Frame(double t){
        var a=Bounds(w,h);var b=Bounds(W,H);
        Canvas.SetLeft(shell,(a.Left-b.Left)*(1-t));Canvas.SetTop(shell,(a.Top-b.Top)*(1-t));
        shell.Width=w+(W-w)*t;shell.Height=h+(H-h)*t;
        double radius=h/2+(26-h/2)*t;
        shell.CornerRadius=new CornerRadius(radius);
        
        full.Opacity=Clamp((t-.45)/.55,0,1);small.Opacity=Math.Max(0,1-t*3);
        full.RenderTransform=new TranslateTransform(0,-14*(1-t));
        full.IsHitTestVisible=t==1;small.IsHitTestVisible=t==0;
        byte v=(byte)(19*t);
        shell.Background=new LinearGradientBrush(Colors.Black,Color.FromRgb(v,v,v),90);stage.InvalidateArrange();shell.Clip=new RectangleGeometry(new Rect(0,0,shell.Width,shell.Height),radius,radius);
    }
    Stopwatch motion=new Stopwatch(),hover=new Stopwatch();
    void Expand(bool open){
        if(motion.IsRunning||expanded==open)return;
        expanded=open;blocked=!open;hover.Reset();
        if(open)Refresh();
        if(!SystemParameters.ClientAreaAnimation){Frame(open?1:0);return;}
        motion.Restart();CompositionTarget.Rendering+=Animate;
    }
    void Animate(object sender,EventArgs args){
        double t=motion.Elapsed.TotalSeconds;
        double k=expanded?1-Math.Exp(-17.43*t)*(Math.Cos(10.34*t)+1.686*Math.Sin(10.34*t)):(1+Math.Cos(Math.PI*t/.28))/2;
        if(t>=(expanded?.31:.28)){
            motion.Stop();CompositionTarget.Rendering-=Animate;k=expanded?1:0;
        }
        Frame(Clamp(k,0,1));
    }
    Point CursorPos(){var p=F.Cursor.Position;return PointFromScreen(new Point(p.X,p.Y));}
    void Hover(){
        var p=CursorPos();p.Offset(Left,Top);
        var r=Bounds(w,h);var big=Bounds(W,H);big.Inflate(5,5);
        if(!r.Contains(p))blocked=false;
        if(motion.IsRunning||busy||blocked||Mouse.Captured!=null||(expanded?big.Contains(p):!r.Contains(p))){hover.Reset();return;}
        hover.Start();
        if(hover.ElapsedMilliseconds<(expanded?260:180))return;
        if(!expanded){
            if(p.X<r.Left+h+10)shots=false;
            if(p.X>r.Right-h-10)shots=true;
        }
        Expand(!expanded);
    }
    void Build(){
        layers.Children.Clear();small=new DockPanel();full=new DockPanel();
        layers.Children.Add(full);layers.Children.Add(small);
        Put(small,Btn(T("Clipboard","Буфер обмена"),()=>{shots=false;Expand(true);},h+10,mint,"\uE77F",h*.51));
        Put(small,Btn(T("Screenshots","Снимки экрана"),()=>{shots=true;Expand(true);},h+10,blue,"\uE722",h*.48),Dock.Right);
        var grip=new Border{Background=Brushes.Transparent,Cursor=Cursors.SizeAll,Child=new Border{Width=18,Height=3,Background=B("525252"),CornerRadius=new CornerRadius(2)}};
        Put(small,grip);
        Point start=new Point();Rect origin=new Rect();bool moved=false;
        grip.MouseLeftButtonDown+=delegate{start=PointToScreen(CursorPos());origin=Bounds(w,h);moved=false;grip.CaptureMouse();};
        grip.MouseMove+=delegate{
            if(!grip.IsMouseCaptured)return;
            var delta=PresentationSource.FromVisual(this).CompositionTarget.TransformFromDevice.Transform(PointToScreen(CursorPos())-start);
            if(delta.Length<2&&!moved)return;
            moved=true;double limit=(area.Width-w)/2-5;
            cfg.X=Clamp(origin.X-area.Left-limit-5+delta.X,-limit,limit);
            cfg.Y=Clamp(origin.Y-area.Top+delta.Y,0,area.Height-h-5);LayoutIsland();
        };
        grip.MouseLeftButtonUp+=delegate{if(grip.IsMouseCaptured){grip.ReleaseMouseCapture();if(moved)Store();else Expand(true);}};
        LayoutIsland();Refresh();
    }
    void Pause(){paused=!paused;sequence=GetClipboardSequenceNumber();Refresh();}
    void More(){
        var m=Menu();
        Item(m,paused?T("Resume","Продолжить"):T("Pause","Пауза"),Pause);
        Item(m,T("Clear history except pins","Очистить историю, кроме закреплённых"),()=>{recent.Clear();Refresh();});
        Item(m,T("Screenshot folder…","Папка снимков…"),Choose);
        Item(m,T("Quit DropIsland","Завершить DropIsland"),Close);m.IsOpen=true;
    }
    void Refresh(){
        full.Children.Clear();
        var bar=new DockPanel{Height=H-374,LastChildFill=false};Put(full,bar,Dock.Top);
        Put(bar,Btn(T("Collapse","Свернуть"),()=>Expand(false),56,white,"\uE70E",15));
        Put(bar,Btn(T("More","Ещё"),More,44,white,"\uE712",16),Dock.Right);
        Put(bar,Btn(T("Settings","Настройки"),Preferences,32,white,"\uE713",16),Dock.Right);
        var body=new DockPanel{Margin=new Thickness(16,0,16,17)};Put(full,body);
        var a=Btn(T("Clipboard","Буфер обмена"),()=>{shots=false;Refresh();},0,white,null,14);
        var b=Btn(T("Screenshots","Снимки экрана"),()=>{shots=true;Refresh();},0,white,null,14);
        a.CornerRadius=b.CornerRadius=new CornerRadius(7);
        (shots?b:a).Background=B("555555");
        Put(body,new Border{Child=Pair(a,b),Padding=new Thickness(2),Background=B("232323"),CornerRadius=new CornerRadius(9),Height=32,Margin=new Thickness(0,0,0,12)},Dock.Top);
        var foot=new DockPanel{Height=29,Margin=new Thickness(0,12,0,0)};Put(body,foot,Dock.Bottom);
        if(shots){
            var clear=Btn(T("Clear","Очистить"),ClearGallery,0,B("FF6B66"));
            clear.Background=B("21FF0000");
            clear.ToolTip=T("Hide screenshots without deleting files","Скрыть снимки, сохранив файлы на диске");
            Put(foot,clear,Dock.Right);
            Put(foot,Btn(T("Folder…","Папка…"),Choose,0,blue),Dock.Right);
            Put(foot,Label(T("Drag to another window","Перетащите снимок в окно"),11,gray));
            Gallery(body);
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
        foreach(var l in new[]{Label(shots?"\uE722":"\uE77F",32,shots?blue:mint,true),Label(title,15,white),Label(hint,12,gray)}){
            l.HorizontalAlignment=HorizontalAlignment.Center;l.Margin=new Thickness(0,5,0,5);stack.Children.Add(l);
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
        Put(body,new ScrollViewer{Content=rows,VerticalScrollBarVisibility=ScrollBarVisibility.Hidden});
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
        tile.MouseLeftButtonDown+=(s,e)=>{if(e.ClickCount==2){open();return;}down=e.GetPosition(tile);tile.CaptureMouse();};
        tile.MouseLeftButtonUp+=delegate{tile.ReleaseMouseCapture();};
        tile.MouseMove+=(s,e)=>{
            if(!tile.IsMouseCaptured||(e.GetPosition(tile)-down).Length<5)return;
            tile.ReleaseMouseCapture();busy=true;
            try{DragDrop.DoDragDrop(tile,new DataObject(DataFormats.FileDrop,new[]{file()}),DragDropEffects.Copy);}catch(Exception ex){Error(ex);}
            finally{busy=false;}
        };
        return tile;
    }
}
