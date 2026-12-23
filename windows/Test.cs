using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
partial class Island {
    static void Check(bool ok,[System.Runtime.CompilerServices.CallerLineNumber]int line=0){if(!ok)throw new Exception("Test failed at line "+line);}
    void Snapshot(string file){
        stage.InvalidateMeasure();stage.InvalidateArrange();stage.Measure(new Size(W,H));stage.Arrange(new Rect(0,0,W,H));stage.UpdateLayout();
        bool crop=file.StartsWith("build/shelf-");
        int height=crop?(int)Math.Ceiling(shell.ActualHeight): (int)H;
        var bitmap=new RenderTargetBitmap((int)W*2,height*2,192,192,System.Windows.Media.PixelFormats.Pbgra32);
        bitmap.Render(stage);
        BitmapSource output=bitmap;
        if(crop)output=new CroppedBitmap(bitmap,new Int32Rect((int)(System.Windows.Controls.Canvas.GetLeft(shell)*2),0,(int)(shell.ActualWidth*2),height*2));
        File.WriteAllBytes(file+".png",Png(output));
    }
    static void Pump(int ms){
        var frame=new DispatcherFrame();var timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(ms)};
        timer.Tick+=delegate{timer.Stop();frame.Continue=false;};timer.Start();Dispatcher.PushFrame(frame);
    }
    static System.Windows.Controls.Button FindButton(DependencyObject root,string title){
        var button=root as System.Windows.Controls.Button;
        if(button!=null&&Equals(button.Content,title))return button;
        foreach(var child in LogicalTreeHelper.GetChildren(root).OfType<DependencyObject>()){
            var found=FindButton(child,title);if(found!=null)return found;
        }
        return null;
    }
    static System.Windows.Controls.Slider FindSlider(DependencyObject root){
        var slider=root as System.Windows.Controls.Slider;
        if(slider!=null)return slider;
        foreach(var child in LogicalTreeHelper.GetChildren(root).OfType<DependencyObject>()){
            var found=FindSlider(child);if(found!=null)return found;
        }
        return null;
    }
    static FrameworkElement FindNamed(DependencyObject root,string name){
        var element=root as FrameworkElement;
        if(element!=null&&element.Name==name)return element;
        foreach(var child in LogicalTreeHelper.GetChildren(root).OfType<DependencyObject>()){
            var found=FindNamed(child,name);if(found!=null)return found;
        }
        return null;
    }
    static MemoryStream TestTone(){
        const int rate=22050,count=11025;
        var stream=new MemoryStream();
        var writer=new BinaryWriter(stream);
        writer.Write(System.Text.Encoding.ASCII.GetBytes("RIFF"));writer.Write(36+count*2);
        writer.Write(System.Text.Encoding.ASCII.GetBytes("WAVEfmt "));writer.Write(16);writer.Write((short)1);
        writer.Write((short)1);writer.Write(rate);writer.Write(rate*2);writer.Write((short)2);writer.Write((short)16);
        writer.Write(System.Text.Encoding.ASCII.GetBytes("data"));writer.Write(count*2);
        for(int i=0;i<count;i++)writer.Write((short)(Math.Sin(i*2*Math.PI*220/rate)*1200));
        writer.Flush();stream.Position=0;return stream;
    }
    string TestVisualizer(){
        cfg.MusicVisualizer=true;SetRadioEnabled(true);cfg.WidthFactor=1;LayoutIsland();
        var buffer=new WaveBuffer(48000);
        for(int i=0;i<1200;i++)buffer.Add((float)(.2*Math.Sin(i*2*Math.PI*220/48000)));
        var sample=buffer.Read();
        Check(sample!=null&&sample.Samples.Length==WaveBuffer.PointCount);
        PaintWave(sample);
        Check(scopeLine.Visibility==Visibility.Visible&&scopeLine.Data!=null&&scopeLine.Width==20&&scopeLine.Height==12);
        PaintWave(sample);PaintWave(sample);Snapshot("build/wave");
        cfg.WidthFactor=2;LayoutIsland();PaintWave(sample);Snapshot("build/wide");
        Check(scopeLine.Width==152&&scopeLine.Data.Bounds.Width>150);
        Check(!scopeLine.IsHitTestVisible&&scopeLine.Data.Bounds.Height<=12);
        OpenCenter();Pump(650);
        Check(expanded&&radioPanel&&radioPlayer==null&&Math.Abs(shell.ActualWidth-PanelWidth)<.01&&PanelHeight<H);
        Check(radioButton!=null&&radioSlider.Minimum==0&&radioSlider.Maximum==100);
        radioSlider.Value=37;Pump(450);Snapshot("build/volume");
        var volumeTrack=(System.Windows.Controls.Primitives.Track)radioSlider.Template.FindName("PART_Track",radioSlider);
        Check(volumeTrack.Thumb.Width==10&&volumeTrack.Value==37);
        foreach(double zoom in new[]{.75,1,1.8}){
            cfg.Scale=zoom;LayoutIsland();stage.UpdateLayout();
            Check(Math.Abs(radioVolumeLabel.LayoutTransform.Value.M11*S-systemTextScale)<.001);
        }
        cfg.Scale=1;cfg.WidthFactor=1;LayoutIsland();
        Check(Load<Settings>("settings.xml").RadioVolume==37);
        FailRadio("test");Check(radioState==RadioState.Error&&radioStatusLabel.ToolTip!=null);
        StopRadio();Check(radioState==RadioState.Stopped);
        Expand(false);Pump(650);Check(!expanded);
        buffer.Clear();
        for(int i=0;i<1200;i++)buffer.Add(0);
        Check(buffer.Read()==null);
        for(int i=0;i<4;i++)PaintWave(null);
        Check(scopeLine.Visibility==Visibility.Hidden&&scopeLine.Data==null);
        var outside=new Point(Bounds(W,H).Right+40,Bounds(W,H).Bottom+40);
        var compact=Bounds(w,h);
        Hover(outside);Hover(new Point(compact.Left+10,compact.Top+h/2));Pump(160);
        Hover(new Point(compact.Left+10,compact.Top+h/2));Pump(650);
        Check(expanded&&!radioPanel&&!shots);
        Expand(false);Pump(650);Hover(outside);
        Hover(new Point(compact.Right-10,compact.Top+h/2));Pump(160);
        Hover(new Point(compact.Right-10,compact.Top+h/2));Pump(650);
        Check(expanded&&!radioPanel&&shots);
        Expand(false);Pump(650);
        SetMusicVisualizer(true);Pump(850);
        Check(loopback!=null&&scopeTimer.IsEnabled);
        string actual;
        var capture=loopback;
        try{
            if(capture.IsCapturing){
                using(var tone=TestTone())
                using(var player=new System.Media.SoundPlayer(tone)){
                    player.Load();player.PlayLooping();
                    Pump(1000);
                    var wave=capture.Latest;
                    actual=wave!=null&&wave.IsFresh&&scopeLine.Data!=null?
                        "WASAPI live waveform received":"WASAPI initialized; no audio packet observed";
                    player.Stop();
                }
            }else actual="WASAPI endpoint unavailable: "+capture.LastError;
        }catch(Exception e){actual="WASAPI playback check unavailable: "+e.Message;}
        finally{SetMusicVisualizer(false);}
        Check(!capture.IsRunning&&loopback==null&&scopeTimer==null&&scopeLine.Visibility==Visibility.Hidden);
        OpenCenter();Pump(650);Check(expanded&&radioPanel);
        Expand(false);Pump(650);SetRadioEnabled(false);OpenCenter();Pump(650);Check(expanded&&!radioPanel&&shots);
        Expand(false);Pump(650);
        Store();Check(!Load<Settings>("settings.xml").MusicVisualizer);
        return actual;
    }
    void Test(){
        root=Path.Combine(Path.GetTempPath(),"DropIsland-"+Guid.NewGuid());cfg.Russian=true;cfg.MusicVisualizer=false;cfg.RadioEnabled=false;
        for(int i=0;i<45;i++)Remember(new Clip{Text=i.ToString()});
        Check(recent.Count==40);Remember(recent[2]);Check(recent.Count==40);
        recent.Clear();Remember(new Clip{Text="Идеи для следующего обновления"});
        Pin(recent[0]);Check(Load<System.Collections.Generic.List<Clip>>("pins.bin",true).Single().Text==pins[0].Text);
        Remember(pins[0]);Check(recent.Count==0);
        Remember(new Clip{Files=new[]{"DropIsland.zip"}});
        Remember(new Clip{Picture=Png(Decode(File.OpenRead("../docs/lake.jpg"),400))});
        Remember(new Clip{Text="github.com/beeblebam/DropIsland"});
        Save("settings.xml",cfg);Check(Load<Settings>("settings.xml").Russian);
        Build();Snapshot("compact");expanded=true;LayoutIsland();Snapshot("history");
        cfg.Folder=Path.GetFullPath("../docs");shots=true;Build();Check(photos.Length>0);
        var frame=new DispatcherFrame();var timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(800)};
        timer.Tick+=delegate{timer.Stop();frame.Continue=false;};timer.Start();Dispatcher.PushFrame(frame);Snapshot("gallery");
        cfg.Scale=.75;LayoutIsland();Snapshot("build/small-gallery");
        cfg.Scale=1;LayoutIsland();
        var original=photos[0];ClearGallery();cfg=Load<Settings>("settings.xml");Scan();
        Check(photos.Length==0&&File.Exists(original));Snapshot("empty");
        var picture=recent.First(c=>c.Picture!=null);
        recent.Remove(picture);
        var before=recent.ToArray();
        RouteCapture(picture,true);Scan();
        Check(photos.Length==1&&recent.SequenceEqual(before));
        RouteCapture(picture,false);
        Check(recent.First()==picture&&captures.Count==1);
        recent.Remove(picture);recent.Insert(1,picture);
        ClearGallery();Check(photos.Length==0);
        cfg.Folder=root;Scan();Check(photos.Length==0);
        File.Copy(original,Path.Combine(root,"first.jpg"));Scan();Check(photos.Length==1);
        ClearGallery();Pump(100);File.Copy(original,Path.Combine(root,"second.jpg"));Scan();
        Check(photos.Length==1&&photos[0].EndsWith("second.jpg"));
        foreach(int i in new[]{0,1,2}){cfg.Size=i;cfg.X=5000;cfg.Y=5000;Build();Check(area.Contains(Bounds(W,H)));Frame(.5);Frame(0);}
        foreach(double zoom in new[]{.75,.95,1.35,1.8}){
            cfg.Scale=zoom;Build();
            Check(area.Contains(Bounds(W,H))&&Math.Abs(W-BaseW*S)<.01);
        }
        cfg.Scale=1;cfg.Size=1;cfg.X=cfg.Y=0;cfg.Russian=false;expanded=shots=false;Build();
        foreach(string name in new[]{"clipboard-list","images","settings-2","ellipsis"})
            Check(Lucide(name,18,white).Source.Width==24);
        Check(System.Reflection.Assembly.GetExecutingAssembly().GetManifestResourceNames().Contains("DropIsland.Lucide.LICENSE.txt"));
        Opacity=0;Show();Pump(150);
        Check(new System.Windows.Interop.WindowInteropHelper(this).Handle!=IntPtr.Zero);
        var compact=Bounds(w,h);
        var left=new Point(compact.Left+12,compact.Top+h/2);
        var center=new Point(compact.Left+w/2,compact.Top+h/2);
        var right=new Point(compact.Right-12,compact.Top+h/2);
        var inside=new Point(Bounds(W,H).Left+W/2,Bounds(W,H).Top+100);
        var outside=new Point(Bounds(W,H).Right+30,Bounds(W,H).Bottom+30);

        Hover(center);Pump(320);Hover(center);
        Check(!expanded&&shell.ActualWidth==w&&hoverTarget==0);
        OpenCenter();Pump(650);Check(expanded&&!shots);
        Hover(outside);Pump(320);Hover(outside);Pump(650);Hover(outside);
        Check(!expanded);
        Hover(left);Pump(70);Hover(center);Pump(150);Hover(right);
        Check(!expanded);
        Hover(center);
        Hover(left);Pump(170);Hover(left);Pump(650);
        Check(expanded&&!shots&&shell.ActualWidth==W&&full.IsHitTestVisible);
        Hover(inside);Pump(400);Hover(inside);
        Check(expanded&&!shots);
        Hover(outside);Pump(320);Hover(outside);Pump(650);
        Check(!expanded&&shell.ActualWidth==w&&small.IsHitTestVisible);
        Hover(outside);Hover(right);Pump(170);Hover(right);Pump(650);
        Check(expanded&&shots&&shell.ActualWidth==W);
        Pump(650);stage.UpdateLayout();
        var rows=(System.Windows.Controls.StackPanel)list.Content;
        var tile=(System.Windows.Controls.Border)((System.Windows.Controls.Grid)rows.Children[0]).Children[0];
        Check(tile.Child is System.Windows.Controls.Image);
        OpenPreview(tile,photos[0],null);
        Pump(600);
        Check(previewLayer!=null&&tile.Opacity==0&&previewCard.ActualWidth>0);
        Hover(inside);Pump(320);Hover(inside);
        Check(expanded&&previewLayer!=null);
        ClosePreview();Pump(600);
        Check(previewLayer==null&&tile.Opacity==1);
        Hover(outside);Pump(320);Hover(outside);Pump(650);
        Check(!expanded&&shell.ActualWidth==w);
        OpenCenter();Pump(650);Check(expanded&&shots);
        // Exercise the real Preferences button action and resulting movement windows.
        var openMovement=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(200)};
        openMovement.Tick+=delegate{
            openMovement.Stop();
            var dialog=Application.Current.Windows.Cast<Window>().First(win=>win.Title=="DropIsland Settings");
            var button=FindButton(dialog,"Free movement");
            Check(button!=null&&FindButton(dialog,"Done")!=null);
            Check(dialog.AllowsTransparency&&dialog.WindowStyle==WindowStyle.None);
            var slider=FindSlider(dialog);
            Check(slider!=null&&slider.Maximum<=1.8&&slider.Maximum>=slider.Minimum);
            var oldW=W;
            slider.Value=Math.Min(1.35,slider.Maximum);
            dialog.UpdateLayout();
            var track=(System.Windows.Controls.Primitives.Track)slider.Template.FindName("PART_Track",slider);
            Check(track!=null&&track.ActualWidth>0&&Math.Abs(track.Value-slider.Value)<.001);
            Check(Math.Abs(cfg.Scale-slider.Value)<.001&&W>=oldW&&area.Contains(Bounds(W,H)));
            var widthSlider=(System.Windows.Controls.Slider)FindNamed(dialog,"IslandWidth");
            double oldHeight=h;
            widthSlider.Value=widthSlider.Minimum;Check(Math.Abs((small.Width-scopeLine.Width)/2-ShelfEdge)<.01);
            widthSlider.Value=widthSlider.Maximum;Check(w<PanelWidth&&h==oldHeight&&scopeLine.Width==152);
            Check(Math.Abs(Bounds(w,h).Left+w/2-area.Left-area.Width/2)<.01);
            var radio=(System.Windows.Controls.Button)FindNamed(dialog,"RadioToggle");
            radio.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
            Check(cfg.RadioEnabled&&cfg.MusicVisualizer);
            radio.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
            Check(!cfg.RadioEnabled&&cfg.MusicVisualizer);
            cfg.X=80;cfg.Y=60;LayoutIsland();
            FindButton(dialog,"Top center").RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
            Check(cfg.X==0&&cfg.Y==0);
            cfg.Accent="17284A";ApplyAccent();Check(settingsInk.Color==System.Windows.Media.Colors.White);
            cfg.Accent="F3F4F5";ApplyAccent();Check(settingsInk.Color==System.Windows.Media.Colors.Black);
            FindButton(dialog,"Reset accent").RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
            Check(cfg.Accent==""&&settingsAccent.Color==System.Windows.Media.Color.FromRgb(119,123,129));
            var music=(System.Windows.Controls.Button)FindNamed(dialog,"MusicVisualizerToggle");
            Check(music!=null&&cfg.MusicVisualizer);
            music.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
            Check(!cfg.MusicVisualizer&&loopback==null&&scopeTimer==null);
            button.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
        };
        cfg.MusicVisualizer=true;
        openMovement.Start();
        Preferences();
        Pump(650);
        Check(movingPosition&&!expanded&&guides!=null&&guides.IsVisible&&moveControls.IsVisible);
        Hover(right);Pump(320);Hover(right);OpenCenter();
        Check(!expanded);
        Rect originalPosition=Bounds(w,h);
        MoveIsland(originalPosition,new Vector(-150,120));
        Check(cfg.X==-150&&Math.Abs(cfg.Y-122)<=2);
        var movedPosition=Bounds(w,h);
        Check(Math.Abs(movedPosition.X-originalPosition.X+150)<1&&Math.Abs(movedPosition.Y-originalPosition.Y-120)<1);
        Point saved=new Point(cfg.X,cfg.Y);
        FindButton(moveControls,"Done").RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
        Check(!movingPosition&&guides==null&&moveControls==null&&!small.ForceCursor);
        var persisted=Load<Settings>("settings.xml");
        Check(!persisted.RadioEnabled&&persisted.WidthFactor==2);
        Check(persisted.X==saved.X&&persisted.Y==saved.Y&&persisted.Size==cfg.Size&&persisted.Scale==cfg.Scale&&persisted.Accent==cfg.Accent&&!persisted.MusicVisualizer);
        MoveIsland(Bounds(w,h),new Vector(90,90));
        Check(cfg.X==saved.X&&cfg.Y==saved.Y);
        BeginFreeMove();Pump(400);
        FindButton(moveControls,"Reset").RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
        Check(movingPosition&&cfg.X==0&&cfg.Y==0);
        FindButton(moveControls,"Done").RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
        persisted=Load<Settings>("settings.xml");
        Check(!movingPosition&&persisted.X==0&&persisted.Y==0&&Math.Abs(Bounds(w,h).Top-area.Top-2)<.01);
        OpenCenter();Pump(650);stage.UpdateLayout();
        Check(expanded&&shots&&Math.Abs(shell.ActualWidth-W)<.01);
        Pump(500);
        var scaledRows=(System.Windows.Controls.StackPanel)list.Content;
        var scaledTile=(System.Windows.Controls.Border)((System.Windows.Controls.Grid)scaledRows.Children[0]).Children[0];
        OpenPreview(scaledTile,photos[0],null);Pump(600);
        Check(previewCard!=null&&previewCard.ActualWidth>scaledTile.ActualWidth&&scaledTile.Opacity==0);
        ClosePreview();Pump(600);Check(previewLayer==null&&scaledTile.Opacity==1);
        Expand(false);Pump(650);
        var menu=Menu();
        bool invoked=false;
        Item(menu,"Example",()=>invoked=true);
        var item=(System.Windows.Controls.MenuItem)menu.Items[0];
        menu.PlacementTarget=shell;menu.IsOpen=true;Pump(160);
        Check(menu.IsOpen);
        item.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.MenuItem.ClickEvent));
        menu.IsOpen=false;
        Check(invoked&&menu.Template!=null&&item.Style==roundedMenuItem);
        string audioResult=TestVisualizer();
        Close();
        File.WriteAllText("test.log",audioResult+Environment.NewLine+"PASS: radio panel, volume, errors, center routing; visualizer visibility, disable and persistence; center click/hover, left, right, inside, leave, preview open/return, settings, movement, center reset, continuous scale, accents, Lucide resources and persistence; "+Environment.OSVersion);
    }
    void TestRadio(){
        root=Path.Combine(Path.GetTempPath(),"DropIsland-Radio-"+Guid.NewGuid());
        cfg.MusicVisualizer=true;cfg.RadioVolume=6;cfg.Scale=1;cfg.Russian=false;
        Build();Opacity=0;Show();Pump(200);
        SetMusicVisualizer(true);
        try{
            OpenCenter();Pump(650);
            Check(expanded&&radioPanel&&radioPlayer==null);
            Snapshot("build/radio-off");ToggleRadio();
            var timeout=System.Diagnostics.Stopwatch.StartNew();
            while(radioPlayer!=null&&radioState!=RadioState.Playing&&timeout.ElapsedMilliseconds<40000)Pump(200);
            if(radioState!=RadioState.Playing||radioPlayer==null)
                throw new Exception("Live Radio3S playback failed: "+radioState+" "+radioError);
            var player=radioPlayer;
            var first=player.PlaybackSession.Position;
            Snapshot("build/radio-on");Pump(3200);
            var second=player.PlaybackSession.Position;
            bool wave=loopback!=null&&loopback.Latest!=null&&loopback.Latest.IsFresh;
            Check(radioState==RadioState.Playing&&(second>first||wave));
            radioSlider.Value=8;Pump(400);Check(Math.Abs(player.Volume-.08)<.001&&Load<Settings>("settings.xml").RadioVolume==8);
            Expand(false);Pump(650);
            Check(!expanded&&radioPlayer==player&&radioState==RadioState.Playing);
            cfg.WidthFactor=2;LayoutIsland();Pump(500);Snapshot("build/radio-wave");
            SetMusicVisualizer(false);Pump(1200);Check(radioPlayer==player&&loopback==null);
            cfg.Scale=1.2;LayoutIsland();OpenCenter();Pump(650);
            Check(radioPanel&&shell.ActualWidth>=w);SetMusicVisualizer(true);Pump(11000);
            Check(player.PlaybackSession.Position>second&&radioState==RadioState.Playing&&feed.Connections==1);
            int queued=feed.Queued;
            SetRadioEnabled(false);Check(radioPlayer==null&&!radioPanel&&loopback!=null);
            SetRadioEnabled(true);Check(radioPlayer==null);
            Expand(false);Pump(600);OpenCenter();Pump(600);ToggleRadio();Pump(350);ToggleRadio();
            Check(radioPlayer==null&&radioSource==null&&radioState==RadioState.Stopped&&feed==null);
            File.WriteAllText("build/radio-test.log", "PASS: Radio3S live direct stream, position "+first+" -> "+second+", loopback="+wave+", volume, resize, collapse, independent toggles, stop, connections=1, queued frames="+queued+".");
        }finally{StopRadio();StopVisualizer();Close();}
    }

    DragDropEffects ShelfEvent(RoutedEvent type,params string[] files){
        var ctor=typeof(DragEventArgs).GetConstructors(System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).Single();
        var e=(DragEventArgs)ctor.Invoke(new object[]{new DataObject(DataFormats.FileDrop,files),
            DragDropKeyStates.LeftMouseButton,DragDropEffects.Copy|DragDropEffects.Move,shell,new Point(50,10)});
        e.RoutedEvent=type;shell.RaiseEvent(e);return e.Effects;
    }
    static void SamplePhoto(string path,int seed){
        using(var image=new System.Drawing.Bitmap(360,270))
        using(var g=System.Drawing.Graphics.FromImage(image)){
            var sky=seed%2==0?System.Drawing.Color.CornflowerBlue:System.Drawing.Color.Coral;
            using(var gradient=new System.Drawing.Drawing2D.LinearGradientBrush(new System.Drawing.Rectangle(0,0,360,270),
                sky,System.Drawing.Color.LemonChiffon,90f))g.FillRectangle(gradient,0,0,360,270);
            g.FillEllipse(System.Drawing.Brushes.Cornsilk,45+seed*37%210,40,52,52);
            g.FillPolygon(System.Drawing.Brushes.DarkSlateBlue,new[]{new System.Drawing.Point(0,205),new System.Drawing.Point(151,93),
                new System.Drawing.Point(360,205)});
            g.FillPolygon(System.Drawing.Brushes.DarkSlateGray,new[]{new System.Drawing.Point(80,205),new System.Drawing.Point(267,111),
                new System.Drawing.Point(360,205)});
            g.FillRectangle(System.Drawing.Brushes.Teal,0,205,360,65);
            image.Save(path,path.EndsWith(".png")?System.Drawing.Imaging.ImageFormat.Png:System.Drawing.Imaging.ImageFormat.Jpeg);
        }
    }
    static void Press(DependencyObject root,string name){
        var b=(System.Windows.Controls.Button)FindNamed(root,name);
        Check(b!=null&&b.IsEnabled);
        b.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
    }
    void AnswerReturn(bool confirm){
        var timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(120)};
        timer.Tick+=delegate{
            var win=Application.Current.Windows.Cast<Window>().FirstOrDefault(x=>x.Name=="ReturnAllDialog");
            if(win==null){timer.Stop();return;}
            if(transfer!=null)return;
            var button=FindNamed(win,"ConfirmReturn");
            if(confirm&&button.IsVisible){confirm=false;Press(win,"ConfirmReturn");return;}
            timer.Stop();Press(win,"CancelReturn");
        };
        timer.Start();
    }
    void ToggleShelfTest(bool confirm){
        var timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(150)};
        timer.Tick+=delegate{
            timer.Stop();
            var win=Application.Current.Windows.Cast<Window>().First(x=>FindNamed(x,"ShelfEnabledToggle")!=null);
            if(cfg.ShelfEnabled&&shelf.Count>0)AnswerReturn(confirm);
            Press(win,"ShelfEnabledToggle");
            Check(FindNamed(win,"ShelfIconToggle").IsEnabled==cfg.ShelfEnabled);
            win.Close();
        };
        timer.Start();Preferences();
    }
    void ChooseOpening(bool click){
        var timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(150)};
        timer.Tick+=delegate{
            timer.Stop();
            string title=click?"По клику":"При наведении";
            var dialog=Application.Current.Windows.Cast<Window>().First(win=>FindButton(win,title)!=null);
            FindButton(dialog,title).RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
            dialog.Close();
        };
        timer.Start();Preferences();
        Check(cfg.OpenOnClick==click&&Load<Settings>("settings.xml").OpenOnClick==click);
    }
    void TestCompact(WaveFrame sample){
        var log=new System.Text.StringBuilder();
        var mouse=System.Windows.Input.Mouse.PrimaryDevice;
        foreach(bool visible in new[]{true,false}){
            cfg.ShowShelfIcon=visible;
            foreach(double factor in new[]{1.0,2.0}){
                cfg.WidthFactor=factor;Build();
                string key=(visible?"files":"hidden")+(factor*100);
                Snapshot("build/shelf-"+key+"-silent");
                Check(scopeLine.Visibility==Visibility.Hidden);
                for(int j=0;j<4;j++)PaintWave(sample);
                Snapshot("build/shelf-"+key);
                var left=scopeLine.TranslatePoint(new Point(scopeLine.Data.Bounds.Left,0),shell).X;
                var right=shell.ActualWidth-scopeLine.TranslatePoint(new Point(scopeLine.Data.Bounds.Right,0),shell).X;
                Check(Math.Abs(left-right)<.01&&Math.Abs(left-(visible?56.5:37.5))<.01);
                if(visible)Check(shelfBadge.TranslatePoint(new Point(shelfBadge.ActualWidth,0),shell).X<=left-2);
                log.Append(key+" wave "+left+"/"+right);
                foreach(int i in visible?new[]{0,2,1}:new[]{0,1}){
                    var host=(System.Windows.Controls.Border)small.Children[i];
                    var plate=(System.Windows.Controls.Border)((System.Windows.Controls.Grid)host.Child).Children[0];
                    var icon=(System.Windows.Controls.Image)plate.Child;
                    double x=icon.TranslatePoint(new Point(icon.ActualWidth/2,0),shell).X;
                    double distance=i==1?shell.ActualWidth-x:x;
                    log.Append(" icon "+i+"="+distance);
                    Check(Math.Abs(distance-(i==2?43:21))<.01&&plate.ActualWidth==22&&plate.ActualHeight==22);
                    Check(Math.Abs(plate.TranslatePoint(new Point(11,0),shell).X-x)<.01);
                    host.RaiseEvent(new System.Windows.Input.MouseEventArgs(mouse,0){RoutedEvent=System.Windows.Input.Mouse.MouseEnterEvent});
                    Check(plate.Background==compactHighlight);
                    Snapshot("build/shelf-"+key+"-hover"+i);
                    host.RaiseEvent(new System.Windows.Input.MouseEventArgs(mouse,0){RoutedEvent=System.Windows.Input.Mouse.MouseLeaveEvent});
                    Check(plate.Background==System.Windows.Media.Brushes.Transparent);
                }
                log.AppendLine();
            }
        }
        File.WriteAllText("build/compact-layout.log",log.ToString());
        cfg.WidthFactor=1;cfg.ShowShelfIcon=true;Build();
        ChooseOpening(true);
        var r=Bounds(w,h);
        foreach(int i in new[]{0,2,1}){
            var pt=new Point(i==1?r.Right-21:r.Left+(i==2?43:21),r.Top+15);
            Hover(pt);Pump(180);Hover(pt);Check(!expanded);
            small.Children[i].RaiseEvent(new System.Windows.Input.MouseButtonEventArgs(mouse,0,System.Windows.Input.MouseButton.Left){
                RoutedEvent=UIElement.MouseLeftButtonUpEvent});
            Pump(480);Check(expanded&&(i==2?shelfOpen:!shelfOpen&&!radioPanel&&shots==(i==1)));
            if(shelfOpen)HideShelf();else Expand(false);Pump(420);
        }
        cfg.ShowShelfIcon=false;Build();
        var mid=new Point(r.Left+w/2,r.Top+15);
        Hover(mid);Pump(520);Hover(mid);Check(!expanded);
        OpenCenter();Pump(480);Check(expanded&&radioPanel);Expand(false);Pump(420);
        small.Children[2].RaiseEvent(new System.Windows.Input.MouseButtonEventArgs(mouse,0,System.Windows.Input.MouseButton.Right){
            RoutedEvent=UIElement.MouseRightButtonUpEvent});
        Pump(480);Check(shelfOpen);HideShelf();Pump(420);
        cfg.RadioEnabled=false;OpenCenter();Pump(480);Check(shelfOpen);HideShelf();Pump(420);cfg.RadioEnabled=true;
        cfg.ShowShelfIcon=true;ChooseOpening(false);
    }
    void TestShelf(){
        string id="DropIsland-Check-"+Guid.NewGuid().ToString("N");
        string work=Path.Combine(Path.GetTempPath(),id);
        Directory.CreateDirectory(work);
        root=Path.Combine(work,"State");cfg.Russian=true;cfg.MusicVisualizer=false;
        Build();Opacity=0;Show();Pump(150);
        string a=Path.Combine(work,"Презентация.pdf"),b=Path.Combine(work,"Эскиз.png"),c=Path.Combine(work,"План проекта.docx");
        File.WriteAllBytes(a,new byte[1350000]);SamplePhoto(b,0);File.WriteAllBytes(c,new byte[41740]);
        Check(ShelfEvent(DragDrop.PreviewDragEnterEvent,work)==DragDropEffects.None&&!shelfOpen);
        Check(ShelfEvent(DragDrop.PreviewDragEnterEvent,a)==DragDropEffects.Move);
        Pump(500);Check(shelfOpen&&expanded&&shelfDrag);Snapshot("build/shelf-in");
        ShelfEvent(DragDrop.PreviewDragLeaveEvent,a);Pump(650);Check(!expanded&&File.Exists(a));
        OpenCenter();Pump(500);ShelfEvent(DragDrop.PreviewDragOverEvent,b);Pump(500);
        ShelfEvent(DragDrop.PreviewDragLeaveEvent,b);Pump(650);Check(expanded&&radioPanel&&!shelfOpen);
        Expand(false);Pump(500);
        ShelfEvent(DragDrop.PreviewDragEnterEvent,a);ShelfEvent(DragDrop.PreviewDropEvent,a);Pump(850);
        Check(!File.Exists(a)&&shelf.Count==1&&shelf[0].Size==1350000);
        Snapshot("build/shelf-one");double single=shell.ActualWidth;
        ShelfEvent(DragDrop.PreviewDragEnterEvent,b,c);ShelfEvent(DragDrop.PreviewDropEvent,b,c);Pump(850);
        Check(shelf.Count==3&&!File.Exists(b)&&!File.Exists(c)&&shell.ActualWidth>single);
        Snapshot("build/shelf-three");
        Check(tiles.Count==3&&Columns==3);
        SelectShelf(0,System.Windows.Input.ModifierKeys.None);
        SelectShelf(2,System.Windows.Input.ModifierKeys.Control);Check(selection.Count==2);
        SelectShelf(0,System.Windows.Input.ModifierKeys.Shift);Check(selection.Count==3);
        SelectShelf(0,System.Windows.Input.ModifierKeys.None);SelectAllShelf();Check(selection.Count==3);
        Snapshot("build/shelf-selection");
        SwitchTab(0);Pump(550);Check(!shelfOpen&&!radioPanel&&!shots);Snapshot("build/shelf-tabs");
        SwitchTab(1);Check(shots);SwitchTab(2);Pump(550);Check(shelfOpen);
        selection.Clear();
        HideShelf();Pump(600);Snapshot("build/shelf-badge");
        Check(shelfBadge.IsVisible&&!expanded);
        var sampleBuffer=new WaveBuffer(48000);
        for(int i=0;i<1200;i++)sampleBuffer.Add((float)(.18*Math.Sin(i*2*Math.PI*160/48000)));
        cfg.MusicVisualizer=true;
        TestCompact(sampleBuffer.Read());
        foreach(double width in new[]{1.0,2.0}){
            cfg.WidthFactor=width;LayoutIsland();
            for(int j=0;j<4;j++)PaintWave(sampleBuffer.Read());
            Snapshot(width==1?"build/shelf-normal":"build/shelf-wide");
            var center=scopeLine.TranslatePoint(new Point(scopeLine.Width/2,0),small);
            Check(Math.Abs(center.X-small.Width/2)<.01);
        }
        cfg.WidthFactor=1;LayoutIsland();
        var areaSmall=Bounds(w,h);var middle=new Point(areaSmall.Left+w/2,areaSmall.Top+h/2);
        var iconPoint=new Point(areaSmall.Left+37,areaSmall.Top+h/2);
        Hover(middle);Pump(520);Hover(middle);Check(!expanded);
        Hover(iconPoint);Pump(155);Hover(iconPoint);Pump(500);Check(shelfOpen);
        HideShelf();Pump(550);
        cfg.ShowShelfIcon=false;Store();Build();Check(!Load<Settings>("settings.xml").ShowShelfIcon&&!shelfBadge.IsVisible);
        for(int j=0;j<4;j++)PaintWave(sampleBuffer.Read());
        Snapshot("build/shelf-hidden");Check(scopeLine.Width==58);
        Hover(new Point(-1,-1));Hover(middle);Pump(520);Hover(middle);Pump(500);Check(shelfOpen&&centerShelf);
        HideShelf();Pump(550);OpenCenter();Pump(500);Check(radioPanel&&expanded);Expand(false);Pump(500);
        cfg.ShowShelfIcon=true;Build();
        var restarted=new Island(true);restarted.ReadShelf();Check(restarted.shelf.Count==3);
        restarted.Close();
        string sub=Directory.CreateDirectory(Path.Combine(work,"second")).FullName;
        string same=Path.Combine(sub,Path.GetFileName(a));File.WriteAllText(same,"second");
        var cancel=System.Threading.CancellationToken.None;
        Action<int> noop=n=>{};
        var duplicate=ShelfFile.Take(ShelfRoot,same,noop,cancel);
        ReadShelf();Check(shelf.Count==4&&shelf.Count(x=>x.Name==duplicate.Name)==2);
        File.WriteAllText(same,"occupied");
        try{duplicate.Restore(same,noop,cancel);Check(false);}catch(IOException){}
        Check(File.ReadAllText(same)=="occupied"&&File.ReadAllText(duplicate.Stored)=="second");
        string alternate=Directory.CreateDirectory(Path.Combine(work,"alternate")).FullName;
        duplicate.Restore(Path.Combine(alternate,duplicate.Name),noop,cancel);
        string link=Path.Combine(work,"Shortcut.lnk");
        byte[] raw=new byte[]{76,0,0,0,1,20,2,0,42};File.WriteAllBytes(link,raw);
        var shortcut=ShelfFile.Take(ShelfRoot,link,noop,cancel);
        Check(!File.Exists(link)&&File.ReadAllBytes(shortcut.Stored).SequenceEqual(raw));
        shortcut.Restore(link,noop,cancel);Check(File.ReadAllBytes(link).SequenceEqual(raw));
        ReadShelf();
        for(int i=0;i<25;i++){
            string ext=new[]{".txt",".png",".jpg",".pdf",".zip",".jpg",".png"}[i%7];
            string sample=Path.Combine(work,"Файл "+i+ext);
            if(ext==".png"||ext==".jpg")SamplePhoto(sample,i);else File.WriteAllText(sample,"sample "+i);
            ShelfFile.Take(ShelfRoot,sample,noop,cancel);
        }
        ReadShelf();ShowShelf();Pump(1400);Check(Columns==5&&shelf.Count==28&&shelfScroll.ScrollableHeight>0&&shell.ActualHeight<=H);
        Snapshot("build/shelf-28");
        var scrollBar=(System.Windows.Controls.Primitives.ScrollBar)shelfScroll.Template.FindName("PART_VerticalScrollBar",shelfScroll);
        Check(scrollBar!=null&&scrollBar.IsVisible&&scrollBar.Style==shelfBarStyle);
        var track=(System.Windows.Controls.Primitives.Track)scrollBar.Template.FindName("PART_Track",scrollBar);
        Check(track!=null&&track.Thumb.ActualHeight>0);
        shelfScroll.RaiseEvent(new System.Windows.Input.MouseWheelEventArgs(System.Windows.Input.Mouse.PrimaryDevice,0,-120){
            RoutedEvent=System.Windows.Input.Mouse.MouseWheelEvent});
        Pump(180);Check(shelfScroll.VerticalOffset>0&&track.Value>0);
        double previousOffset=shelfScroll.VerticalOffset;
        track.Thumb.RaiseEvent(new System.Windows.Controls.Primitives.DragStartedEventArgs(0,0){
            RoutedEvent=System.Windows.Controls.Primitives.Thumb.DragStartedEvent});
        track.Thumb.RaiseEvent(new System.Windows.Controls.Primitives.DragDeltaEventArgs(0,30){
            RoutedEvent=System.Windows.Controls.Primitives.Thumb.DragDeltaEvent});
        track.Thumb.RaiseEvent(new System.Windows.Controls.Primitives.DragCompletedEventArgs(0,30,false){
            RoutedEvent=System.Windows.Controls.Primitives.Thumb.DragCompletedEvent});
        Pump(150);Check(shelfScroll.VerticalOffset>previousOffset);
        Snapshot("build/shelf-scrolled");
        var icons=tiles.Select(t=>(System.Windows.Controls.Image)((System.Windows.Controls.StackPanel)
            ((System.Windows.Controls.Grid)t.Child).Children[0]).Children[0]).ToArray();
        foreach(string ext in new[]{".jpg",".png"})
            Check(icons.Where((icon,i)=>shelf[i].Name.EndsWith(ext)).Any(icon=>Equals(icon.Tag,true)));
        var group=shelf.Where(f=>f.Name.StartsWith("Файл ")).ToArray();
        string ole=TestGroupDrop(group.Take(3).ToArray(),work);
        string[] paths=(string[])ShelfData(group).GetData(DataFormats.FileDrop);
        Check(paths.Length==25);
        AfterDrag(group,DragDropEffects.None);AfterDrag(group,DragDropEffects.Copy);Check(paths.All(File.Exists));
        for(int i=0;i<2;i++)File.Move(group[i].Stored,group[i].Original);
        AfterDrag(group,DragDropEffects.Move);Pump(550);
        Check(shelf.Count==26&&group.Skip(2).All(f=>File.Exists(f.Stored)));
        foreach(var f in group.Skip(2))f.Restore(f.Original,noop,cancel);
        ReadShelf();ShowShelf();Pump(500);
        var first=shelf.Single(x=>x.Original==a);
        string export=((string[])ShelfData(first).GetData(DataFormats.FileDrop))[0];
        AfterDrag(new[]{first},DragDropEffects.None);Check(File.Exists(export));
        File.Copy(export,Path.Combine(sub,"copy.pdf"));AfterDrag(new[]{first},DragDropEffects.Copy);Check(File.Exists(export));
        AfterDrag(new[]{first},DragDropEffects.Move);Check(File.Exists(export));
        File.Move(export,a);AfterDrag(new[]{first},DragDropEffects.Move);Pump(550);Check(shelf.Count==2&&File.Exists(a));
        ReturnFile(shelf.Single(x=>x.Original==b));Pump(800);Check(File.Exists(b)&&shelf.Count==1);
        shelf[0].Restore(c,noop,cancel);ReadShelf();Check(shelf.Count==0&&File.Exists(c));
        HideShelf();Pump(500);cfg.ShowShelfIcon=false;Build();
        Hover(new Point(-1,-1));Hover(middle);Pump(530);Hover(middle);Check(!expanded);
        for(int cycle=0;cycle<2;cycle++){
            cfg.OpenOnClick=cycle==1;
            ShelfEvent(DragDrop.PreviewDragEnterEvent,a);Pump(120);Check(shelfOpen);
            ShelfEvent(DragDrop.PreviewDragLeaveEvent,a);Pump(550);Check(!expanded&&File.Exists(a));
        }
        ShelfFile.Take(ShelfRoot,a,noop,cancel);ShelfFile.Take(ShelfRoot,b,noop,cancel);
        ReadShelf();cfg.ShowShelfIcon=true;Build();
        ToggleShelfTest(false);Check(cfg.ShelfEnabled&&shelf.Count==2&&!File.Exists(a)&&!File.Exists(b));
        File.WriteAllText(a,"occupied");
        ToggleShelfTest(true);Check(cfg.ShelfEnabled&&shelf.Count==1&&File.Exists(b)&&File.ReadAllText(a)=="occupied");
        Check(new FileInfo(shelf[0].Stored).Length==1350000);
        File.Move(a,Path.Combine(work,"occupied.txt"));
        ToggleShelfTest(true);
        Check(!cfg.ShelfEnabled&&shelf.Count==0&&File.Exists(a)&&!shell.AllowDrop&&!Load<Settings>("settings.xml").ShelfEnabled);
        Check(ShelfEvent(DragDrop.PreviewDragEnterEvent,a)==DragDropEffects.None&&!shelfOpen);
        SwitchTab(2);Check(!shelfOpen);
        OpenSection(false);Pump(500);Check(!FindNamed(full,"ShelfTab").IsEnabled);
        Snapshot("build/shelf-disabled");Expand(false);Pump(500);
        ToggleShelfTest(true);Check(cfg.ShelfEnabled&&shell.AllowDrop&&Load<Settings>("settings.xml").ShelfEnabled);
        ReadShelf();ShelfFile.Take(ShelfRoot,c,noop,cancel);ReadShelf();ShowShelf();Pump(500);
        AnswerReturn(true);Check(ReturnAll(this,false)&&File.Exists(c));Pump(500);HideShelf();Pump(500);
        string interrupted=Directory.CreateDirectory(Path.Combine(ShelfRoot,Guid.NewGuid().ToString("N"))).FullName;
        string partial=Path.Combine(Directory.CreateDirectory(Path.Combine(interrupted,"data")).FullName,"Example.part");
        File.WriteAllLines(Path.Combine(interrupted,"origin.txt"),new[]{a,"1350000","0"});
        File.WriteAllLines(Path.Combine(interrupted,"pending-test"),new[]{a,Path.Combine(interrupted,"data",Path.GetFileName(a)),partial});
        File.WriteAllText(partial,"incomplete");
        ReadShelf();Check(shelf.Count==0&&shelfWarning&&recoveryPaths.Contains(partial)&&File.Exists(a)&&File.Exists(partial));
        string result=ole+" PASS: shell thumbnails, scroll, 28 files, bulk restore, cancel, collision, disable/re-enable; routed WPF enter/leave/drop, cancellation, cards, reload, duplicate, collision, shortcut bytes, FileDrop copy/move/cancel, restore. ";
        File.WriteAllText("build/shelf-test.log",result);
        if(Directory.Exists(@"D:\")){
            string external=Path.Combine(@"D:\",id);
            Directory.CreateDirectory(external);
            string big=Path.Combine(external,"Test.bin");
            var bytes=new byte[8*1024*1024];new Random(27).NextBytes(bytes);
            using(var f=new FileStream(big,FileMode.CreateNew))f.Write(bytes,0,bytes.Length);
            var stop=new System.Threading.CancellationTokenSource();
            try{ShelfFile.Take(ShelfRoot,big,n=>{if(n>=30)stop.Cancel();},stop.Token);Check(false);}
            catch(OperationCanceledException){}
            Check(File.ReadAllBytes(big).SequenceEqual(bytes));
            var moved=ShelfFile.Take(ShelfRoot,big,noop,cancel);
            Check(!File.Exists(big)&&File.ReadAllBytes(moved.Stored).SequenceEqual(bytes));
            moved.Restore(big,noop,cancel);Check(File.ReadAllBytes(big).SequenceEqual(bytes));
            File.Delete(big);Directory.Delete(external,false);
            result+="PASS: 8 MiB D to C cancellation, transfer, verified restore.";
        }
        File.WriteAllText("build/shelf-test.log",result);
        Close();
        if(Path.GetDirectoryName(work)==Path.GetTempPath().TrimEnd('\\')&&Path.GetFileName(work)==id)
            Directory.Delete(work,true);
    }

    // Exercise WPF's OLE receiving path at a fixed screen point without global mouse input.
    string TestGroupDrop(ShelfFile[] files,string work){
        var target=new System.Windows.Controls.Border{AllowDrop=true,Background=System.Windows.Media.Brushes.Black};
        var receiver=new Window{WindowStyle=WindowStyle.None,ResizeMode=ResizeMode.NoResize,
            Content=target,Width=160,Height=100,Opacity=.01,ShowActivated=false,ShowInTaskbar=false,
            WindowStartupLocation=WindowStartupLocation.CenterScreen,AllowDrop=true};
        bool entered=false,accepted=false;
        target.DragEnter+=(s,e)=>{entered=true;e.Effects=DragDropEffects.Copy;e.Handled=true;};
        target.DragOver+=(s,e)=>{e.Effects=DragDropEffects.Copy;e.Handled=true;};
        target.Drop+=(s,e)=>{
            var paths=e.Data.GetData(DataFormats.FileDrop) as string[];
            if(paths==null||!paths.SequenceEqual(files.Select(f=>f.Stored)))return;
            for(int i=0;i<paths.Length;i++)File.Copy(paths[i],Path.Combine(work,"ole-copy-"+i+".bin"));
            accepted=true;e.Effects=DragDropEffects.Copy;e.Handled=true;
        };
        try{
            receiver.Show();Pump(100);
            var point=target.PointToScreen(new Point(40,40));
            long pos=((long)point.Y<<32)|(uint)point.X;
            var type=typeof(DragDrop).Assembly.GetType("System.Windows.OleDropTarget",true);
            var flags=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Public;
            var drop=type.GetConstructors(flags).Single().Invoke(new object[]{new System.Windows.Interop.WindowInteropHelper(receiver).Handle});
            var data=ShelfData(files);
            object[] args={data,9,pos,3};
            type.GetMethods(flags).Single(m=>m.Name.EndsWith(".OleDragEnter")).Invoke(drop,args);
            Check(entered);
            object[] over={9,pos,3};
            type.GetMethods(flags).Single(m=>m.Name.EndsWith(".OleDragOver")).Invoke(drop,over);
            args[1]=8;args[3]=3;
            type.GetMethods(flags).Single(m=>m.Name.EndsWith(".OleDrop")).Invoke(drop,args);
            Check(accepted&&(int)args[3]==1&&files.All(f=>File.Exists(f.Stored)));
            return "PASS: WPF OLE three-file copy to second window.";
        }finally{receiver.Close();}
    }
}
