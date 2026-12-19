using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.IO;
using CFGManager.Core;

namespace CFGManager.Desktop;

public partial class MainWindow
{
    public static void Check(App app)
    {
        var dir=Directory.CreateDirectory(Path.GetFullPath("artifacts/ui")).FullName;
        var root=Path.Combine(dir,Guid.NewGuid().ToString("N"));
        void Report(string msg)=>File.AppendAllText(Path.Combine(dir,"check.log"),msg+"\n");
        try
        {
            app.ShutdownMode=ShutdownMode.OnExplicitShutdown;
            var w=new MainWindow(true,root){ShowInTaskbar=false,ShowActivated=false,Left=-5000,WindowStartupLocation=WindowStartupLocation.Manual};
            w.Show();
            w.UpdateLayout();
            void Snap(string name)
            {
                w.UpdateLayout();
                var bitmap=new RenderTargetBitmap((int)w.ActualWidth,(int)w.ActualHeight,96,96,PixelFormats.Pbgra32);
                bitmap.Render(w);
                var encoder=new PngBitmapEncoder();
                encoder.Frames.Add(BitmapFrame.Create(bitmap));
                using var file=File.Create(Path.Combine(dir,name+".png"));
                encoder.Save(file);
            }
            Report(root);
            foreach(var id in w.pages)
            {
                w.Go(id);Snap(id);
                Report(id+" "+w.Page.Children.Count);
            }
            if(w.work.Files.Count!=7||w.Differences().Count()!=2)throw new Exception("source detection failed");
            w.prefs.Theme="浅色";w.Theme();w.Width=930;w.Height=650;w.Go("概览");Snap("light");
            w.Go("键位");Snap("small");
            w.Go("鼠标");
            var slider=Descendants(w.Page).OfType<Slider>().First();
            slider.Value=2.17;
            if(w.draft.Count!=1||!w.SaveButton.IsEnabled)throw new Exception("editor did not stage values");
            var f=w.Target("sensitivity")!;
            var protectedFiles=w.work.Files.Where(x=>x!=f).ToDictionary(x=>x.Path,x=>x.Original.ToBytes());
            bool previewOk=false;
            w.Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.ApplicationIdle,new Action(()=>{
                var modal=w.OwnedWindows.OfType<Window>().Single();
                modal.UpdateLayout();
                var checks=Descendants(modal).OfType<CheckBox>().ToArray();
                previewOk=checks.Length==3 && checks.Count(c=>c.IsChecked==true)==1 &&
                    checks.Single(c=>c.IsChecked==true).Content.ToString()!.Contains("convars");
                if(!previewOk){modal.DialogResult=false;return;}
                var button=Descendants(modal).OfType<Button>().Single(b=>b.Content as string=="备份并写入");
                button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            }));
            w.Review();
            if(!previewOk||protectedFiles.Any(x=>!File.ReadAllBytes(x.Key).SequenceEqual(x.Value)))
                throw new Exception("manual selection protection failed");
            Report("Diff and selective save PASS");
            if(w.Value("sensitivity")!="2.17")throw new Exception("save failed");
            var fresh=w.Target("sensitivity")!;
            w.store.Commit([w.store.Restore(w.store.History(fresh).Single())]);
            w.ReadProfile(true);
            if(w.Value("sensitivity")!="1.35000000")throw new Exception("restore failed");
            w.Go("备份");Snap("restore");
            w.Sources.SelectedIndex=1;
            if(w.Active.Count!=1||w.Active[0].Origin!=Origin.Platform)throw new Exception("source selection");
            foreach(var id in w.pages){w.Go(id);w.UpdateLayout();}
            w.Close();Report("PASS");app.Shutdown(0);
        }
        catch(Exception ex){Report(ex.ToString());app.Shutdown(2);}
    }
    static IEnumerable<DependencyObject> Descendants(DependencyObject d)
    {
        for(int i=0;i<VisualTreeHelper.GetChildrenCount(d);i++)
        {
            var obj=VisualTreeHelper.GetChild(d,i);yield return obj;
            foreach(var child in Descendants(obj))yield return child;
        }
    }
}
