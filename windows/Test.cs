using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
partial class Island {
    static void Check(bool ok){if(!ok)throw new Exception("Test failed");}
    void Snapshot(string file){
        stage.InvalidateMeasure();stage.InvalidateArrange();stage.Measure(new Size(W,H));stage.Arrange(new Rect(0,0,W,H));stage.UpdateLayout();
        var bitmap=new RenderTargetBitmap((int)W*2,(int)H*2,192,192,System.Windows.Media.PixelFormats.Pbgra32);
        bitmap.Render(stage);File.WriteAllBytes(file+".png",Png(bitmap));
    }
    static void Pump(int ms){
        var frame=new DispatcherFrame();var timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(ms)};
        timer.Tick+=delegate{timer.Stop();frame.Continue=false;};timer.Start();Dispatcher.PushFrame(frame);
    }
    void Test(){
        root=Path.Combine(Path.GetTempPath(),"DropIsland-"+Guid.NewGuid());cfg.Russian=true;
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
        cfg.Size=1;cfg.X=cfg.Y=0;cfg.Russian=false;expanded=shots=false;Build();
        Opacity=0;Show();Pump(150);
        Check(new System.Windows.Interop.WindowInteropHelper(this).Handle!=IntPtr.Zero);
        CursorPos();Expand(true);Pump(700);Check(shell.ActualWidth==W&&full.IsHitTestVisible);
        Snapshot("english");
        Expand(false);Pump(700);Check(shell.ActualWidth==w&&small.IsHitTestVisible);
        Close();
        File.WriteAllText("test.log","PASS "+Environment.OSVersion);
    }
}
