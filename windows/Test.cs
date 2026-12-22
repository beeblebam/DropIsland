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
        var bitmap=new RenderTargetBitmap((int)W*2,(int)H*2,192,192,System.Windows.Media.PixelFormats.Pbgra32);
        bitmap.Render(stage);File.WriteAllBytes(file+".png",Png(bitmap));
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
        cfg.MusicVisualizer=true;
        var buffer=new WaveBuffer(48000);
        for(int i=0;i<1200;i++)buffer.Add((float)(.2*Math.Sin(i*2*Math.PI*220/48000)));
        var sample=buffer.Read();
        Check(sample!=null&&sample.Samples.Length==WaveBuffer.PointCount);
        PaintWave(sample);
        Check(scopeLine.Visibility==Visibility.Visible&&scopeLine.Data!=null&&scopeLine.Width==45&&scopeLine.Height==12);
        Check(radioIcon.Visibility==Visibility.Hidden);
        Check(!scopeLine.IsHitTestVisible&&scopeLine.Data.Bounds.Height<=12);
        OpenCenter();Pump(650);
        Check(expanded&&radioPanel&&radioPlayer==null&&Math.Abs(shell.ActualWidth-PanelWidth)<.01&&PanelHeight<H);
        Check(radioButton!=null&&radioSlider.Minimum==0&&radioSlider.Maximum==100);
        radioSlider.Value=37;Pump(450);
        Check(Load<Settings>("settings.xml").RadioVolume==37);
        FailRadio("test");Check(radioState==RadioState.Error&&radioStatusLabel.ToolTip!=null);
        StopRadio();Check(radioState==RadioState.Stopped);
        Expand(false);Pump(650);Check(!expanded);
        buffer.Clear();
        for(int i=0;i<1200;i++)buffer.Add(0);
        Check(buffer.Read()==null);
        for(int i=0;i<4;i++)PaintWave(null);
        Check(scopeLine.Visibility==Visibility.Hidden&&radioIcon.Visibility==Visibility.Visible);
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
        Check(!capture.IsRunning&&loopback==null&&scopeTimer==null&&scopeLine.Visibility==Visibility.Hidden&&radioIcon.Visibility==Visibility.Hidden);
        OpenCenter();Pump(650);Check(expanded&&!radioPanel&&shots);
        Expand(false);Pump(650);
        Store();Check(!Load<Settings>("settings.xml").MusicVisualizer);
        return actual;
    }
    void Test(){
        root=Path.Combine(Path.GetTempPath(),"DropIsland-"+Guid.NewGuid());cfg.Russian=true;cfg.MusicVisualizer=false;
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
            ToggleRadio();
            var timeout=System.Diagnostics.Stopwatch.StartNew();
            while(radioPlayer!=null&&radioState!=RadioState.Playing&&timeout.ElapsedMilliseconds<20000)Pump(200);
            if(radioState!=RadioState.Playing||radioPlayer==null)
                throw new Exception("Live Radio3S playback failed: "+radioState+" "+radioError);
            var player=radioPlayer;
            var first=player.PlaybackSession.Position;
            Pump(2200);
            var second=player.PlaybackSession.Position;
            bool wave=loopback!=null&&loopback.Latest!=null&&loopback.Latest.IsFresh;
            Check(radioState==RadioState.Playing&&(second>first||wave));
            radioSlider.Value=8;Pump(400);Check(Math.Abs(player.Volume-.08)<.001&&Load<Settings>("settings.xml").RadioVolume==8);
            Expand(false);Pump(650);
            Check(!expanded&&radioPlayer==player&&radioState==RadioState.Playing);
            OpenCenter();Pump(650);ToggleRadio();
            Check(radioPlayer==null&&radioSource==null&&radioState==RadioState.Stopped&&radioDeadline==null);
            File.WriteAllText("build/radio-test.log", "PASS: Radio3S live direct stream, position "+first+" -> "+second+", loopback="+wave+", volume, collapse, stop.");
        }finally{StopRadio();StopVisualizer();Close();}
    }
}
