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
            void Snap(string name,FrameworkElement? view=null)
            {
                var target=view??(FrameworkElement)w.Content;
                target.UpdateLayout();
                var bitmap=new RenderTargetBitmap((int)target.ActualWidth,(int)target.ActualHeight,96,96,PixelFormats.Pbgra32);
                bitmap.Render(target);
                var encoder=new PngBitmapEncoder();
                encoder.Frames.Add(BitmapFrame.Create(bitmap));
                using var file=File.Create(Path.Combine(dir,name+".png"));
                encoder.Save(file);
            }
            Report(root);
            if(w.Current!=null||w.work.Files.Count!=0)throw new Exception("unexpected initial import");
            Snap("empty");
            w.Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.ApplicationIdle,new Action(()=>{
                var dialog=w.OwnedWindows.OfType<Window>().Single();
                dialog.UpdateLayout();
                Snap("discover",(FrameworkElement)dialog.Content);
                var choices=Descendants(dialog).OfType<CheckBox>().ToArray();
                if(choices.Length!=8 || choices.Any(c=>c.IsChecked==true)){dialog.DialogResult=false;return;}
                foreach(var choice in choices)
                {
                    var name=System.Windows.Automation.AutomationProperties.GetName(choice);
                    if(name.Contains(' ')||name.EndsWith(".cfg"))choice.IsChecked=true;
                }
                var submit=Descendants(dialog).OfType<Button>().First(b=>b.Content as string=="加入工作区");
                submit.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            }));
            w.ImportConfigurations();
            if(w.Library.Items.Count!=4||w.Current==null||!w.Current.Group||
                w.Caption(w.Current)!="北岸练习生")throw new Exception("discovery failed");
            w.ShowLibrary();
            Snap("library",(FrameworkElement)w.LibraryPopup.Child);
            w.LibraryPopup.IsOpen=false;
            w.Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.ApplicationIdle,new Action(()=>{
                var dialog=w.OwnedWindows.OfType<Window>().Single();
                dialog.UpdateLayout();
                var inputs=Descendants(dialog).OfType<TextBox>().ToArray();
                if(inputs.Length!=2){dialog.DialogResult=false;return;}
                inputs[0].Text="练枪";
                inputs[1].Text="大号";
                Descendants(dialog).OfType<Button>().Single(b=>b.Content as string=="保存备注")
                    .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            }));
            w.Rename(w.Current);
            var saved=Preferences.Load(root);
            if(w.Caption(w.Current)!="练枪" || saved.Notes.GetValueOrDefault(w.Current.Key)!="练枪" ||
                saved.Names.GetValueOrDefault(w.Current.AccountId)!="大号" ||
                w.AccountName(w.Library.Items.Single(i=>i.Source==Origin.Platform))!="大号")
                throw new Exception("workspace notes");
            Report("Account and file notes PASS");
            w.Go("画面");
            var mode=Descendants(w.Page).OfType<ComboBox>().Single(x=>x.Tag as string=="setting.fullscreen");
            if(mode.SelectedIndex!=0||mode.Items.Count!=3||w.draft.Count!=0)throw new Exception("mode mapping");
            mode.SelectedIndex=1;
            if(w.draft.Count!=1||w.draft["setting.fullscreen"]!="0")throw new Exception("expected minimal mode diff");
            w.draft.Clear();
            w.Go("鼠标");
            w.UpdateLayout();
            var more=Descendants(w.Page).OfType<Expander>().First();
            more.IsExpanded=true;
            w.UpdateLayout();
            var frame=new System.Windows.Threading.DispatcherFrame();
            var timer=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromMilliseconds(400)};
            timer.Tick+=(_,_)=>{timer.Stop();frame.Continue=false;};
            timer.Start();System.Windows.Threading.Dispatcher.PushFrame(frame);
            Snap("advanced");
            if(!Descendants(more).OfType<TextBlock>().Any(t=>t.Text==Missing)||w.draft.Count!=0)
                throw new Exception("missing parameter display "+more.IsExpanded+" "+w.draft.Count+" "+string.Join("/",Descendants(more).OfType<TextBlock>().Select(t=>t.Text)));
            more.IsExpanded=false;
            Report("Empty, selective import, display, advanced PASS");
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
            w.SelectItem(w.Library.Items.First(x=>x.Source==Origin.Platform));
            if(w.Active.Count!=1||w.Active[0].Origin!=Origin.Platform)throw new Exception("source selection");
            foreach(var id in w.pages){w.Go(id);w.UpdateLayout();}
            var removed=w.Current!;
            w.Library.Remove(removed);w.prefs.Save(root);w.Scan();
            if(!File.Exists(removed.Paths[0])||w.work.Files.Any(file=>file.Origin==Origin.Platform))throw new Exception("remove");
            if(Preferences.Load(root).Library.Items.Count!=3)throw new Exception("persistence");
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
