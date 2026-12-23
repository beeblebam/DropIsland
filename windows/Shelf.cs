using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Controls;
using System.Windows.Threading;
using System.Windows.Media.Imaging;

partial class Island {
    string ShelfRoot{get{return Path.Combine(root,"Shelf");}}
    List<ShelfFile> shelf=new List<ShelfFile>();
    bool shelfOpen,shelfDrag,shelfWarning,wasOpen,wasShelf;
    string recoveryPaths;
    DockPanel shelfView;
    Border shelfBadge;
    TextBlock shelfStatus;
    CancellationTokenSource transfer;
    readonly DispatcherTimer leaveShelf=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(90)};
    const double HighlightSize=22,IconAnchor=EdgeWidth/2;
    const double FileAnchor=IconAnchor+HighlightSize, ShelfEdge=FileAnchor+HighlightSize/2+2;
    bool ShelfIconVisible{get{return cfg.ShelfEnabled&&cfg.ShowShelfIcon;}}
    bool HiddenShelf{get{return cfg.ShelfEnabled&&!cfg.ShowShelfIcon&&shelf.Count>0;}}
    double ClipboardWidth{get{return ShelfIconVisible?IconAnchor+HighlightSize/2:EdgeWidth;}}
    double ShelfWidth{get{return Math.Min(BaseW,Math.Max(324,Math.Max(w/S+12,244+54*shelf.Count)));}}
    int Columns{get{return Math.Min(Math.Max(1,shelf.Count),Math.Max(2,(int)((ShelfWidth-44)/78)));}}
    double ShelfHeight{get{return 118+Math.Min(3,Math.Max(1,(shelf.Count+Columns-1)/Columns))*76;}}
    bool centerShelf;
    double frameProgress;
    Border SectionTabs(int active){
        var tabs=new System.Windows.Controls.Primitives.UniformGrid{Rows=1,Columns=3};
        string[] labels={T("Clipboard","Буфер"),T("Screenshots","Снимки"),T("Shelf","Полка")};
        foreach(int i in new[]{0,2,1}){
            int index=i;
            var tab=Btn(labels[i],()=>SwitchTab(index),0,white,null,13);
            tab.Padding=new Thickness(1,0,1,0);tab.CornerRadius=new CornerRadius(7);
            if(i==active)tab.Background=B("555555");
            if(i==2){tab.Name="ShelfTab";if(!cfg.ShelfEnabled){tab.IsEnabled=false;tab.Opacity=.4;}}
            tabs.Children.Add(tab);
        }
        return new Border{Child=tabs,Padding=new Thickness(2),Background=B("232323"),CornerRadius=new CornerRadius(9),
            Height=32,Margin=new Thickness(0,0,0,12)};
    }
    void SwitchTab(int index){
        if(busy||shelfDrag||transfer!=null)return;
        if(index==2){if(!shelfOpen)ShowShelf();return;}
        shots=index==1;radioPanel=false;Refresh();
        if(shelfOpen)HideShelf(true);
    }
    void ReadShelf(){
        try{shelf=ShelfFile.Read(ShelfRoot,out shelfWarning,out recoveryPaths);}
        catch(Exception){shelfWarning=true;}
        UpdateBadge();
    }
    void UpdateBadge(){
        if(shelfBadge==null)return;
        shelfBadge.Visibility=ShelfIconVisible&&(shelf.Count>0||shelfWarning)?Visibility.Visible:Visibility.Collapsed;
        ((TextBlock)shelfBadge.Child).Text=shelfWarning?"!":shelf.Count>99?"99+":shelf.Count.ToString();
        var center=(Border)small.Children[small.Children.Count-1];
        center.ToolTip=cfg.OpenOnClick&&HiddenShelf?(cfg.RadioEnabled?
            T("Left click: radio · Right click: shelf","ЛКМ — радио · ПКМ — полка"):T("File shelf","Файловая полка")):null;
        scopeLine.Width=small.Width-2*(ShelfIconVisible?ShelfEdge:EdgeWidth-WaveInset);
    }
    void MountBadge(Border center){
        center.Child=scopeLine;
        shelfBadge=new Border{Child=Label("",9,white),Background=B("383838"),Height=12,MinWidth=12,
            HorizontalAlignment=HorizontalAlignment.Right,VerticalAlignment=VerticalAlignment.Top,CornerRadius=new CornerRadius(6),
            Padding=new Thickness(2,0,2,0),IsHitTestVisible=false};
        ((TextBlock)shelfBadge.Child).TextAlignment=TextAlignment.Center;
        if(!ShelfIconVisible)return;
        var files=CompactButton("files",T("File shelf","Файловая полка"),HighlightSize,HighlightSize/2,
            ()=>{if(!expanded&&!movingPosition)ShowShelf();});
        ((Grid)files.Child).Children.Add(shelfBadge);
        Put(small,files);
        // Only the wave reserves matching space opposite Files. The camera never moves.
        scopeLine.Margin=new Thickness(ShelfEdge-ClipboardWidth-HighlightSize,0,ShelfEdge-EdgeWidth,0);
    }
    void ConnectShelf(){
        shell.AllowDrop=cfg.ShelfEnabled;
        PreviewMouseLeftButtonDown+=(sender,e)=>{
            if(!centerShelf||!shelfOpen||busy||shelfDrag||!cfg.RadioEnabled)return;
            var pt=e.GetPosition(this);pt.Offset(Left,Top);
            var center=Bounds(w,h);center.Inflate(-EdgeWidth*S,0);
            if(!center.Contains(pt))return;
            radioPanel=true;Refresh();HideShelf(true);e.Handled=true;
        };
        PreviewKeyDown+=(sender,e)=>{
            if(shelfOpen&&!busy&&!shelfDrag&&shelfView.IsKeyboardFocusWithin&&e.Key==Key.A&&(Keyboard.Modifiers&ModifierKeys.Control)!=0){
                SelectAllShelf();e.Handled=true;
            }
        };
        leaveShelf.Tick+=delegate{leaveShelf.Stop();CancelShelfDrag();};
        shell.PreviewDragEnter+=ShelfOver;shell.PreviewDragOver+=ShelfOver;
        shell.PreviewDragLeave+=(s,e)=>{if(shelfDrag){leaveShelf.Stop();leaveShelf.Start();}};
        shell.PreviewDrop+=(s,e)=>{
            // We own the transfer. Never ask an OLE source to delete paths after an async drop.
            e.Handled=true;e.Effects=DragDropEffects.None;
            var files=DropPaths(e.Data,e.AllowedEffects);
            if(files==null){CancelShelfDrag();return;}
            AcceptFiles(files);
        };
        Closing+=delegate{if(transfer!=null)transfer.Cancel();};
    }
    string[] DropPaths(IDataObject data,DragDropEffects effects){
        if(!cfg.ShelfEnabled||busy||movingPosition||transfer!=null||(effects&DragDropEffects.Move)==0)return null;
        try{
            var files=data.GetData(DataFormats.FileDrop,false) as string[];
            if(files==null||files.Length==0||files.Any(p=>!ShelfFile.Local(p)||ShelfFile.Under(p,root)))return null;
            return files.Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        }catch(Exception){return null;}
    }
    void ShelfOver(object sender,DragEventArgs e){
        if(!cfg.ShelfEnabled){e.Effects=DragDropEffects.None;e.Handled=true;return;}
        leaveShelf.Stop();e.Handled=true;e.Effects=DragDropEffects.None;
        if(!shelfDrag){
            if(DropPaths(e.Data,e.AllowedEffects)==null)return;
            BeginShelfDrag();
        }
        e.Effects=DragDropEffects.Move;
    }
    void BeginShelfDrag(){
        wasOpen=expanded;wasShelf=shelfOpen;shelfDrag=true;ShowShelf();
    }
    void CancelShelfDrag(){
        if(!shelfDrag)return;
        shelfDrag=false;leaveShelf.Stop();
        if(wasShelf)ShowShelf();else HideShelf(wasOpen);
    }
    void ShowShelf(){
        if(!cfg.ShelfEnabled)return;
        if(!shelfOpen)centerShelf=false;
        shelfOpen=true;
        if(previewLayer!=null)previewLayer.Visibility=Visibility.Hidden;
        full.Visibility=Visibility.Hidden;
        BuildShelf();
        if(!shelfMotion||!expanded||shelfTarget!=new Size(PanelWidth,PanelHeight))ShelfTransition(true);
        else shelfView.Opacity=Clamp((frameProgress-.24)/.76,0,1);
        if(!shelfDrag&&!busy&&IsActive)shelfView.Focus();
    }
    void HideShelf(bool restore=false){
        if(transfer!=null||shelfDrag)return;
        shelfOpen=false;
        if(restore||!SystemParameters.ClientAreaAnimation)UnmountShelf();
        if(previewLayer!=null){
            if(restore)previewLayer.Visibility=Visibility.Visible;else DismissPreview();
        }
        ShelfTransition(restore);
    }
    void UnmountShelf(){
        if(shelfView!=null)layers.Children.Remove(shelfView);
        CancelThumbnails();tiles.Clear();shelfScroll=null;
        shelfView=null;full.Visibility=Visibility.Visible;
    }
    Rect shelfFrom;
    Size shelfTarget;
    double shelfStart;
    bool shelfMotion;
    void ShelfTransition(bool open){
        ResetHover();expanded=open;blocked=!open;
        shelfFrom=new Rect(Canvas.GetLeft(shell),Canvas.GetTop(shell),shell.Width,shell.Height);
        shelfStart=frameProgress;
        shelfTarget=new Size(PanelWidth,PanelHeight);
        if(shelfView!=null)shelfView.Opacity=Clamp((shelfStart-.24)/.76,0,1);
        CompositionTarget.Rendering-=Animate;motion.Reset();
        if(!SystemParameters.ClientAreaAnimation){shelfMotion=false;Frame(open?1:0);if(shelfView!=null)shelfView.Opacity=1;return;}
        shelfMotion=true;motion.Restart();CompositionTarget.Rendering+=Animate;
    }
    void ShelfFrame(double p){
        double t=shelfStart+((expanded?1:0)-shelfStart)*p;
        var canvas=Bounds(W,H);
        var r=expanded?Bounds(PanelWidth,PanelHeight):Bounds(w,h);
        Frame(t,new Rect(shelfFrom.Left+(r.Left-canvas.Left-shelfFrom.Left)*p,
            shelfFrom.Top+(r.Top-canvas.Top-shelfFrom.Top)*p,
            shelfFrom.Width+(r.Width-shelfFrom.Width)*p,shelfFrom.Height+(r.Height-shelfFrom.Height)*p));
        if(shelfView!=null)shelfView.Opacity=Clamp((t-.24)/.76,0,1);
        if(p>=1){shelfMotion=false;if(!shelfOpen)UnmountShelf();}
    }
    void AcceptFiles(string[] files){
        leaveShelf.Stop();shelfDrag=false;
        if(previewLayer!=null)DismissPreview();
        RunTransfer((report,cancel)=>{
            foreach(string path in files){
                cancel.ThrowIfCancellationRequested();
                ShelfFile.Take(ShelfRoot,path,report,cancel);
            }
        });
    }
    void RunTransfer(Action<Action<int>,CancellationToken> action){
        if(transfer!=null)return;
        busy=true;transfer=new CancellationTokenSource();
        var current=transfer;
        if(!shelfOpen)ShowShelf();
        else{
            shelfStatus.Text=T("Moving…","Перемещение…");
            var delay=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(240)};
            delay.Tick+=delegate{
                delay.Stop();
                if(transfer==current){string status=shelfStatus.Text;BuildShelf();shelfStatus.Text=status;}
            };
            delay.Start();
        }
        Action<int> report=n=>Dispatcher.BeginInvoke(new Action(()=>{
            if(transfer==current)shelfStatus.Text=T("Moving  ","Перемещение  ")+n+"%";
        }));
        Task.Run(()=>action(report,current.Token),current.Token).ContinueWith(task=>{
            var problem=task.Exception==null?null:task.Exception.GetBaseException();
            Dispatcher.BeginInvoke(new Action(()=>{
                transfer=null;current.Dispose();busy=false;
                ReadShelf();ShowShelf();
                if(problem!=null&&!(problem is OperationCanceledException)){
                    if(testing)throw problem;
                    Error(problem);
                }
            }));
        });
    }
    bool ReturnAll(Window owner,bool disabling){
        if(transfer!=null||shelfDrag)return false;
        bool priorBusy=busy;busy=true;
        var items=shelf.ToArray();
        var panel=new StackPanel{Margin=new Thickness(22)};
        var dialog=SettingsSurface(T("Return files","Возврат файлов"),panel,420);
        dialog.Owner=owner;dialog.Name="ReturnAllDialog";
        string title=disabling?T("Return files and turn off the shelf?","Вернуть файлы и отключить полку?"):
            T("Return all files?","Вернуть все файлы?");
        var heading=Label(title,17,white);heading.FontWeight=FontWeights.SemiBold;heading.TextWrapping=TextWrapping.Wrap;
        var status=Label(string.Format(T("Files: {0}. Existing files will not be overwritten. Files that cannot be returned will stay on the shelf.",
            "Файлов: {0}. Существующие файлы не будут заменены. Если вернуть файл не удастся, он останется на полке."),items.Length),13,gray);
        status.TextWrapping=TextWrapping.Wrap;status.Margin=new Thickness(0,12,0,18);
        panel.Children.Add(heading);panel.Children.Add(status);
        var progress=new ProgressBar{Minimum=0,Maximum=Math.Max(1,items.Length*100),Height=4,
            Visibility=Visibility.Collapsed,Margin=new Thickness(0,0,0,16),Foreground=white};
        panel.Children.Add(progress);
        bool complete=false;
        var cancel=SettingButton(T("Cancel","Отмена"),()=>{if(transfer!=null)transfer.Cancel();else dialog.Close();});
        cancel.Name="CancelReturn";
        Button confirm=null;
        confirm=SettingButton(disabling?T("Return and turn off","Вернуть и отключить"):T("Return all","Вернуть всё"),()=>{
            if(transfer!=null)return;
            confirm.IsEnabled=false;progress.Visibility=Visibility.Visible;
            var current=transfer=new CancellationTokenSource();
            var failed=new List<string>();
            int restored=0;
            Task.Run(()=>{
                for(int i=0;i<items.Length&&!current.IsCancellationRequested;i++){
                    var file=items[i];int index=i;
                    Action<int> report=n=>Dispatcher.BeginInvoke(new Action(()=>{
                        if(transfer!=current)return;
                        progress.Value=index*100+n;
                        status.Text=string.Format("{0} / {1}   ·   {2}",index+1,items.Length,file.Name);
                    }));
                    report(0);
                    try{
                        file.Restore(file.Original,report,current.Token);restored++;
                    }catch(OperationCanceledException){break;}
                    catch(Exception){failed.Add(file.Name);}
                }
            }).ContinueWith(task=>Dispatcher.BeginInvoke(new Action(()=>{
                transfer=null;current.Dispose();ReadShelf();
                complete=task.Exception==null&&restored==items.Length&&shelf.Count==0&&!shelfWarning;
                if(complete){dialog.Close();return;}
                progress.Visibility=Visibility.Collapsed;
                heading.Text=disabling?T("Shelf remains on","Полка осталась включена"):T("Return incomplete","Возвращены не все файлы");
                status.Text=string.Format(T("Returned: {0} of {1}. On shelf: {2}.","Возвращено: {0} из {1}. На полке: {2}."),
                    restored,items.Length,shelf.Count);
                if(failed.Count>0)status.Text+=Environment.NewLine+T("Check names and folders: ","Проверьте имена и папки: ")+
                    string.Join(", ",failed.Take(4))+(failed.Count>4?"…":"");
                if(shelfWarning)status.Text+=Environment.NewLine+T("Check interrupted transfers.","Проверьте незавершённые переносы.");
                cancel.Content=T("Done","Готово");confirm.Visibility=Visibility.Collapsed;
            })));
        },true);
        confirm.Name="ConfirmReturn";confirm.Margin=new Thickness(8,0,0,0);
        panel.Children.Add(Pair(cancel,confirm));
        dialog.Closing+=(s,e)=>{if(transfer!=null){transfer.Cancel();e.Cancel=true;}};
        dialog.PreviewKeyDown+=(s,e)=>{if(e.Key==Key.Escape){dialog.Close();e.Handled=true;}};
        try{dialog.ShowDialog();}
        finally{busy=priorBusy;if(shelfOpen)ShowShelf();}
        return complete;
    }
    void ReturnFile(ShelfFile file){
        if(busy||shelfDrag||!shelfOpen)return;
        string target=file.Original;
        if(!ShelfFile.Local(Path.GetDirectoryName(target),true)||File.Exists(target)||Directory.Exists(target)){
            busy=true;
            try{
                using(var dialog=new System.Windows.Forms.FolderBrowserDialog()){
                    dialog.Description=T("Original location unavailable or name taken. Choose another folder.",
                        "Исходная папка недоступна или имя занято. Выберите другую папку.");
                    if(dialog.ShowDialog()!=System.Windows.Forms.DialogResult.OK)return;
                    target=Path.Combine(dialog.SelectedPath,file.Name);
                }
            }finally{busy=false;}
        }
        RunTransfer((report,cancel)=>file.Restore(target,report,cancel));
    }
    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
    struct ShellInfo {
        public IntPtr Icon; public int Index; public uint Attributes;
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=260)]public string Display;
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=80)]public string Type;
    }
    [DllImport("shell32.dll",CharSet=CharSet.Unicode)]
    static extern IntPtr SHGetFileInfo(string path,uint attrs,out ShellInfo info,uint size,uint flags);
    [DllImport("user32.dll")]static extern bool DestroyIcon(IntPtr icon);
    [ComImport,Guid("BCC18B79-BA16-442F-80C4-8A59C30C463B"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IShellItemImageFactory {
        [PreserveSig]int GetImage(System.Drawing.Size size,uint flags,out IntPtr bitmap);
    }
    [DllImport("shell32.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
    static extern int SHCreateItemFromParsingName(string path,IntPtr context,ref Guid iid,
        [MarshalAs(UnmanagedType.Interface)]out IShellItemImageFactory item);
    [DllImport("gdi32.dll")]static extern bool DeleteObject(IntPtr handle);
    static BitmapSource ShellPreview(string path){
        var id=typeof(IShellItemImageFactory).GUID;
        IShellItemImageFactory factory;
        if(!ShelfFile.Local(path)||SHCreateItemFromParsingName(path,IntPtr.Zero,ref id,out factory)<0)return null;
        IntPtr handle=IntPtr.Zero;
        try{
            if(factory.GetImage(new System.Drawing.Size(96,96),8,out handle)<0||handle==IntPtr.Zero)return null;
            var bitmap=System.Windows.Interop.Imaging.CreateBitmapSourceFromHBitmap(handle,IntPtr.Zero,
                Int32Rect.Empty,BitmapSizeOptions.FromEmptyOptions());
            bitmap.Freeze();return bitmap;
        }finally{
            if(handle!=IntPtr.Zero)DeleteObject(handle);
            Marshal.ReleaseComObject(factory);
        }
    }
    static BitmapSource TypeIcon(string ext){
        ShellInfo info;
        SHGetFileInfo("file"+ext,128,out info,(uint)Marshal.SizeOf(typeof(ShellInfo)),0x110);
        if(info.Icon==IntPtr.Zero)return null;
        try{
            var bitmap=System.Windows.Interop.Imaging.CreateBitmapSourceFromHIcon(info.Icon,Int32Rect.Empty,BitmapSizeOptions.FromEmptyOptions());
            bitmap.Freeze();return bitmap;
        }finally{DestroyIcon(info.Icon);}
    }
    static readonly SemaphoreSlim thumbnailSlots=new SemaphoreSlim(2);
    CancellationTokenSource thumbnailBatch;
    void CancelThumbnails(){
        if(thumbnailBatch!=null){thumbnailBatch.Cancel();thumbnailBatch.Dispose();thumbnailBatch=null;}
    }
    Image FileIcon(ShelfFile file){
        var image=new Image{Width=32,Height=32,Margin=new Thickness(0,2,0,4)};
        string ext=Path.GetExtension(file.Name).ToLowerInvariant();
        bool photo=new[]{".bmp",".png",".jpg",".jpeg",".jpe",".gif",".tiff",".tif",".heic",".webp",".avif"}.Contains(ext);
        var token=thumbnailBatch.Token;
        Task.Run(async ()=>{
            try{
                await thumbnailSlots.WaitAsync(token).ConfigureAwait(false);
                try{
                    if(token.IsCancellationRequested)return;
                    BitmapSource bitmap=null;
                    if(photo){try{bitmap=ShellPreview(file.Stored);}catch(Exception){}}
                    bool preview=bitmap!=null;
                    if(!preview)bitmap=TypeIcon(ext);
                    if(!token.IsCancellationRequested)await Dispatcher.InvokeAsync(()=>{
                        if(!token.IsCancellationRequested){image.Source=bitmap;image.Tag=preview;}
                    },DispatcherPriority.Background);
                }finally{thumbnailSlots.Release();}
            }catch(OperationCanceledException){}catch(COMException){}
        });
        return image;
    }
    static string FileSize(long size){
        double value=size;int i=0;
        while(value>=1024&&i<4){i++;value/=1024;}
        return value.ToString("0.#")+" "+new[]{"B","KB","MB","GB","TB"}[i];
    }
    readonly HashSet<string> selection=new HashSet<string>();
    readonly List<Border> tiles=new List<Border>();
    string anchorFile;
    ScrollViewer shelfScroll;
    static DataObject ShelfData(params ShelfFile[] files){
        return new DataObject(DataFormats.FileDrop,files.Select(x=>x.Stored).ToArray());
    }
    void AfterDrag(ShelfFile[] files,DragDropEffects result){
        if((result&DragDropEffects.Move)==0)return;
        bool changed=false;
        foreach(var file in files){
            // File.Exists can also mean "access denied". Require an accessible, empty directory.
            try{
                string parent=Path.GetDirectoryName(file.Stored);
                if(!ShelfFile.Local(parent,true)||Directory.GetFileSystemEntries(parent).Length!=0)continue;
                file.ForgetIfMoved();changed=true;
            }catch(IOException){}catch(UnauthorizedAccessException){}
        }
        if(changed){ReadShelf();ShowShelf();}
    }
    void SelectAllShelf(){
        selection.UnionWith(shelf.Select(x=>x.Stored));PaintSelection();
    }
    void SelectShelf(int index,ModifierKeys mods){
        bool ctrl=(mods&ModifierKeys.Control)!=0;
        int anchor=shelf.FindIndex(x=>x.Stored==anchorFile);
        var key=shelf[index].Stored;
        if(!ctrl)selection.Clear();
        if(anchor>=0&&(mods&ModifierKeys.Shift)!=0){
            for(int i=Math.Min(index,anchor);i<=Math.Max(index,anchor);i++)selection.Add(shelf[i].Stored);
        }else{
            anchorFile=key;
            if(!selection.Add(key))selection.Remove(key);
        }
        PaintSelection();
    }
    void PaintSelection(){
        for(int i=0;i<tiles.Count;i++){
            var tile=tiles[i];
            bool selected=selection.Contains((string)tile.Tag);
            tile.Background=selected?B("344456"):tile.IsMouseOver?B("292929"):Brushes.Transparent;
            tile.BorderBrush=selected?B("739AC5"):Brushes.Transparent;
        }
        if(shelfStatus!=null&&!busy&&!shelfDrag&&!shelfWarning)
            shelfStatus.Text=selection.Count>0?T("Selected: ","Выбрано: ")+selection.Count:
                T("Files: ","Файлов: ")+shelf.Count;
    }
    Border ShelfCard(int index){
        var file=shelf[index];
        var stack=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
        stack.Children.Add(FileIcon(file));
        var name=Label(file.Name,11.5,white);name.TextAlignment=TextAlignment.Center;
        // Preserve the differentiating suffix (including the extension) on narrow tiles.
        name.Measure(new Size(double.PositiveInfinity,double.PositiveInfinity));
        double room=66*S/systemTextScale;
        if(name.DesiredSize.Width>room){
            var parts=System.Globalization.StringInfo.ParseCombiningCharacters(file.Name);
            int suffix=Math.Min(parts.Length/2,Path.GetExtension(file.Name).Length+2);
            int prefix=Math.Min(parts.Length-Math.Max(1,suffix),18);
            while(prefix>0||suffix>0){
                name.Text=file.Name.Substring(0,parts[prefix])+"…"+(suffix==0?"":file.Name.Substring(parts[parts.Length-suffix]));
                name.Measure(new Size(double.PositiveInfinity,double.PositiveInfinity));
                if(name.DesiredSize.Width<=room)break;
                if(prefix>2||suffix==0)prefix--;else suffix--;
            }
        }
        name.Margin=new Thickness(3,0,3,2);stack.Children.Add(name);
        var content=new Grid();content.Children.Add(stack);
        var back=Btn(T("Return to original location","Вернуть на исходное место"),()=>ReturnFile(file),23,white,"\uE7A7",12);
        back.Height=23;back.Background=B("343434");back.CornerRadius=new CornerRadius(12);
        back.HorizontalAlignment=HorizontalAlignment.Right;back.VerticalAlignment=VerticalAlignment.Top;
        back.Visibility=Visibility.Hidden;content.Children.Add(back);
        var card=new Border{Child=content,Width=74,Height=70,Background=Brushes.Transparent,Tag=file.Stored,
            BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(12),Margin=new Thickness(2,3,2,3),
            ToolTip=file.Name+"  ·  "+FileSize(file.Size)+Environment.NewLine+file.Original};
        var menu=Menu();Item(menu,T("Return to original location","Вернуть на исходное место"),()=>ReturnFile(file));
        card.ContextMenu=menu;
        card.MouseEnter+=delegate{back.Visibility=Visibility.Visible;PaintSelection();};
        card.MouseLeave+=delegate{back.Visibility=Visibility.Hidden;PaintSelection();};
        Point start=new Point();bool defer=false;
        card.MouseLeftButtonDown+=(s,e)=>{
            if(busy||shelfDrag||back.IsMouseOver)return;
            shelfView.Focus();e.Handled=true;
            var mods=Keyboard.Modifiers;
            defer=selection.Contains(file.Stored)&&mods==ModifierKeys.None;
            if(!defer)SelectShelf(index,mods);
            if(selection.Contains(file.Stored)){start=e.GetPosition(card);card.CaptureMouse();}
        };
        card.MouseLeftButtonUp+=(s,e)=>{
            if(!card.IsMouseCaptured)return;
            card.ReleaseMouseCapture();if(defer)SelectShelf(index,ModifierKeys.None);e.Handled=true;
        };
        card.MouseMove+=(s,e)=>{
            if(!card.IsMouseCaptured||e.LeftButton!=MouseButtonState.Pressed||(e.GetPosition(card)-start).Length<5)return;
            card.ReleaseMouseCapture();busy=true;
            var group=shelf.Where(x=>selection.Contains(x.Stored)).ToArray();
            try{
                var result=DragDrop.DoDragDrop(card,ShelfData(group),DragDropEffects.Copy|DragDropEffects.Move);
                AfterDrag(group,result);
            }catch(Exception ex){Error(ex);}finally{busy=false;PaintSelection();}
        };
        return card;
    }
    Grid ShelfGrid(){
        var surface=new Grid{Background=Brushes.Transparent};
        var grid=new System.Windows.Controls.Primitives.UniformGrid{Columns=Columns,HorizontalAlignment=HorizontalAlignment.Center};
        surface.Children.Add(grid);
        for(int i=0;i<shelf.Count;i++){var tile=ShelfCard(i);tiles.Add(tile);grid.Children.Add(tile);}
        var overlay=new Canvas{IsHitTestVisible=false};surface.Children.Add(overlay);
        var box=new Border{Background=B("304FAAFF"),BorderBrush=B("92B9E0"),BorderThickness=new Thickness(1),Visibility=Visibility.Hidden};
        overlay.Children.Add(box);
        Point origin=new Point();string[] initial=new string[0];
        surface.MouseLeftButtonDown+=(s,e)=>{
            if(busy||shelfDrag||tiles.Any(t=>t.IsMouseOver))return;
            shelfView.Focus();origin=e.GetPosition(surface);
            if((Keyboard.Modifiers&ModifierKeys.Control)==0)selection.Clear();
            initial=selection.ToArray();PaintSelection();surface.CaptureMouse();e.Handled=true;
        };
        surface.MouseMove+=(s,e)=>{
            if(!surface.IsMouseCaptured)return;
            var rect=new Rect(origin,e.GetPosition(surface));
            box.Visibility=Visibility.Visible;Canvas.SetLeft(box,rect.Left);Canvas.SetTop(box,rect.Top);
            box.Width=rect.Width;box.Height=rect.Height;
            selection.Clear();selection.UnionWith(initial);
            foreach(var tile in tiles)
                if(rect.IntersectsWith(new Rect(tile.TranslatePoint(new Point(),surface),tile.RenderSize)))selection.Add((string)tile.Tag);
            PaintSelection();
        };
        surface.MouseLeftButtonUp+=delegate{if(surface.IsMouseCaptured)surface.ReleaseMouseCapture();};
        surface.LostMouseCapture+=delegate{box.Visibility=Visibility.Hidden;};
        PaintSelection();return surface;
    }
    void InspectRecovery(){
        busy=true;
        try{
            string message=T("A transfer was interrupted. Check the original, destination and temporary file before retrying. Open the shelf folder?",
                "Перенос прервался. Перед повтором проверьте исходный, конечный и временный файлы. Открыть папку полки?");
            if(MessageBox.Show(this,message+Environment.NewLine+Environment.NewLine+(recoveryPaths??ShelfRoot),
                "DropIsland",MessageBoxButton.YesNo,MessageBoxImage.Warning)==MessageBoxResult.Yes)
                System.Diagnostics.Process.Start("explorer.exe","\""+ShelfRoot+"\"");
        }catch(Exception e){Error(e);}finally{busy=false;}
    }
    static readonly Style shelfBarStyle=(Style)System.Windows.Markup.XamlReader.Parse(@"
      <Style xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='ScrollBar'>
        <Setter Property='Width' Value='12'/>
        <Setter Property='Template'><Setter.Value>
          <ControlTemplate TargetType='ScrollBar'>
            <Grid Background='Transparent' Margin='0,3'>
              <Border Width='2' Background='#414141' CornerRadius='1'/>
              <Track x:Name='PART_Track' Orientation='Vertical' IsDirectionReversed='True'>
                <Track.DecreaseRepeatButton><RepeatButton Command='ScrollBar.PageUpCommand' Opacity='0'/></Track.DecreaseRepeatButton>
                <Track.Thumb><Thumb Cursor='Hand'>
                  <Thumb.Template><ControlTemplate TargetType='Thumb'>
                    <Grid Background='Transparent'><Border Width='4' Background='#DCDCDC' CornerRadius='2'/></Grid>
                  </ControlTemplate></Thumb.Template>
                </Thumb></Track.Thumb>
                <Track.IncreaseRepeatButton><RepeatButton Command='ScrollBar.PageDownCommand' Opacity='0'/></Track.IncreaseRepeatButton>
              </Track>
            </Grid>
          </ControlTemplate>
        </Setter.Value></Setter>
      </Style>");
    void BuildShelf(){
        if(shelfView!=null)layers.Children.Remove(shelfView);
        CancelThumbnails();thumbnailBatch=new CancellationTokenSource();
        tiles.Clear();
        selection.IntersectWith(shelf.Select(x=>x.Stored));
        shelfView=new DockPanel{Width=ShelfWidth-2,Height=ShelfHeight-2,VerticalAlignment=VerticalAlignment.Top,
            HorizontalAlignment=HorizontalAlignment.Center,Focusable=true,FocusVisualStyle=null,
            LayoutTransform=new ScaleTransform(S,S),Margin=new Thickness(0)};
        shelfView.Resources["IslandTextTransform"]=new ScaleTransform(systemTextScale/S,systemTextScale/S);
        layers.Children.Add(shelfView);
        var body=new DockPanel{Margin=new Thickness(15,0,15,8)};Put(shelfView,body);
        var bar=new DockPanel{Height=34,LastChildFill=false};
        Put(bar,Btn(T("Collapse","Свернуть"),()=>HideShelf(),32,white,"\uE70E",15));
        Put(body,bar,Dock.Top);
        Put(body,SectionTabs(2),Dock.Top);
        var foot=new DockPanel{Height=26,Margin=new Thickness(4,2,0,0)};
        if(transfer!=null)Put(foot,Btn(T("Cancel","Отмена"),()=>{if(transfer!=null)transfer.Cancel();},0,white),Dock.Right);
        else if(shelfWarning||shelf.Any(f=>f.Interrupted))
            Put(foot,Btn(T("Check files","Проверить файлы"),InspectRecovery,0,white),Dock.Right);
        else if(shelf.Count>0&&!shelfDrag)
            Put(foot,Btn(T("Return all to original locations","Вернуть всё на место"),()=>{if(!busy)ReturnAll(this,false);},0,white),Dock.Right);
        shelfStatus=Label(transfer!=null?T("Moving…","Перемещение…"):shelfWarning?T("Check interrupted transfer","Проверьте перенос"):shelfDrag?T("Files will move from their current folder","Файлы переместятся из исходной папки"):
            T("Drag out or return with the arrow","Перетащите файл или верните стрелкой"),12,gray);
        Put(foot,shelfStatus);Put(body,foot,Dock.Bottom);
        if(shelf.Count==0){
            var prompt=Label(shelfWarning&&transfer==null&&!shelfDrag?T("Check files before retrying","Проверьте файлы перед повтором"):transfer!=null?T("Moving files…","Перенос файлов…"):T("Drop files here to move","Переместить файлы сюда"),15,white);
            prompt.HorizontalAlignment=HorizontalAlignment.Center;
            Put(body,new Border{Background=B("202020"),CornerRadius=new CornerRadius(15),Child=prompt,
                BorderBrush=B("454545"),BorderThickness=new Thickness(1),Margin=new Thickness(0,3,0,3)});
        }else{
            double scroll=shelfScroll==null?0:shelfScroll.VerticalOffset;
            shelfScroll=new ScrollViewer{Content=ShelfGrid(),VerticalScrollBarVisibility=ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,VerticalContentAlignment=VerticalAlignment.Stretch};
            shelfScroll.Resources[typeof(System.Windows.Controls.Primitives.ScrollBar)]=shelfBarStyle;
            Put(body,shelfScroll);shelfScroll.ScrollToVerticalOffset(scroll);
        }
    }
}
