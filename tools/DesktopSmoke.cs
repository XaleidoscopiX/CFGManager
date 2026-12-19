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
            var mode=Descendants(w.Page).OfType<ChoiceButton>().Single(x=>x.Tag as string=="setting.fullscreen");
            if(mode.SelectedIndex!=0||mode.Items.Length!=3||w.draft.Count!=0)throw new Exception("mode mapping");
            w.UpdateLayout();
            var aa=Descendants(w.Page).OfType<ChoiceButton>().Single(x=>x.Tag as string=="setting.msaa_samples");
            int initial=aa.SelectedIndex;
            aa.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            if(!aa.Menu.IsOpen || !aa.Menu.StaysOpen)throw new Exception("popup press ownership");
            aa.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            if(aa.Menu.IsOpen || aa.SelectedIndex!=initial || w.draft.Count!=0)throw new Exception("trigger toggle");
            Report("Repeated dropdown click PASS");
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
            w.Go("键位");w.UpdateLayout();
            var picker=Descendants(w.Page).OfType<ChoiceButton>().Single(x=>x.Tag as string=="bind-picker");
            picker.Open();
            var frameBox=(FrameworkElement)picker.Menu.Child;
            frameBox.UpdateLayout();
            if(!picker.Menu.IsOpen||picker.Menu.Placement!=System.Windows.Controls.Primitives.PlacementMode.Top||
               picker.Menu.VerticalOffset>=0||frameBox.ActualHeight>260||w.draft.Count!=0)
                throw new Exception("popup placement or opening selection");
            Snap("picker",frameBox);
            var search=Descendants(frameBox).OfType<TextBox>().First();
            search.Text="buy flashbang";
            _=Descendants(frameBox).OfType<Button>().Single(x=>x.Content is TextBlock t&&t.Text.Contains("buy flashbang"));
            frameBox.RaiseEvent(new System.Windows.Input.KeyEventArgs(System.Windows.Input.Keyboard.PrimaryDevice,
                PresentationSource.FromVisual(frameBox)!,0,System.Windows.Input.Key.Escape){RoutedEvent=UIElement.PreviewKeyDownEvent});
            if(picker.Menu.IsOpen||picker.SelectedIndex!=-1||w.draft.Count!=0)throw new Exception("popup cancel");
            picker.Open();picker.Menu.Child.UpdateLayout();
            Descendants(picker.Menu.Child).OfType<Button>().Single(x=>x.Content is TextBlock t&&t.Text.Contains("buy flashbang"))
                .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            var edit=Descendants(w.Page).OfType<TextBox>().Single(x=>x.Tag as string=="bind-input");
            if(edit.Text!="buy flashbang"||w.draft.Count!=0)throw new Exception("preset search");
            edit.Text="say hi; slot7";
            Descendants(w.Page).OfType<Button>().Single(x=>x.Content as string=="加入草稿").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            if(w.draft["bind:SPACE"]!=edit.Text)throw new Exception("manual bind");
            var keyFile=w.Target("bind:SPACE")!;
            w.Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.ApplicationIdle,new Action(()=>{
                var dialog=w.OwnedWindows.OfType<Window>().Single();dialog.UpdateLayout();
                var checks=Descendants(dialog).OfType<CheckBox>().Where(c=>c.IsChecked==true).ToArray();
                dialog.DialogResult=checks.Length==1 && checks[0].Content.ToString()!.Contains("keys");
            }));
            w.Review();
            if(w.draft.Count>0||w.Value("bind:SPACE")!="say hi; slot7")throw new Exception("compound save");
            keyFile=w.Target("bind:SPACE")!;
            w.store.Commit([w.store.Restore(w.store.History(keyFile).Single())]);w.ReadProfile(true);
            if(w.Value("bind:SPACE")!="+jump")throw new Exception("binding restore");
            w.Go("预设");w.UpdateLayout();
            var paste=Descendants(w.Page).OfType<TextBox>().Single(x=>x.Tag as string=="paste-cfg");
            paste.Text="unbindall; volume 0.6; sensitivity 2.1; -novid +exec practice";
            bool imported=false;
            w.Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.ApplicationIdle,new Action(()=>{
                var dialog=w.OwnedWindows.OfType<Window>().Single();dialog.UpdateLayout();
                Snap("compare",(FrameworkElement)dialog.Content);
                var checks=Descendants(dialog).OfType<CheckBox>().Where(c=>c.Tag is string).ToArray();
                if(!checks.Any(c=>c.Tag as string=="bind:SPACE")||checks.Any(c=>c.IsChecked==true))
                {dialog.DialogResult=false;return;}
                checks.Single(c=>c.Tag as string=="volume").IsChecked=true;
                imported=true;dialog.DialogResult=true;
            }));
            Descendants(w.Page).OfType<Button>().Single(x=>x.Content as string=="解析并对比").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            if(!imported||w.draft.Count!=1||w.draft["volume"]!="0.6")throw new Exception("paste selection");
            w.draft.Clear();
            w.Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.ApplicationIdle,new Action(()=>{
                var dialog=w.OwnedWindows.OfType<Window>().Single();dialog.UpdateLayout();
                var select=Descendants(dialog).OfType<Button>().First(b=>b.Content as string=="全选");
                select.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                dialog.DialogResult=true;
            }));
            Descendants(w.Page).OfType<Button>().First(x=>x.Content as string=="对比设置").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            if(w.draft.Count==0||w.draft.Keys.Any(k=>Catalog.Fields[k].Category!="准星"))throw new Exception("pro category");
            w.draft.Clear();
            Report("Player category, compound save and restore PASS");
            Report("Popup placement, Escape, search, manual binding, selective paste PASS");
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
            w.Go("准星");w.UpdateLayout();
            var menus=Descendants(w.Pinned).OfType<ChoiceButton>().ToArray();
            menus[0].SelectedIndex=Array.IndexOf(modes,(1920,1080))+1;
            menus[1].SelectedIndex=3;
            Snap("stretch");
            var canvas=Descendants(w.Pinned).OfType<Canvas>().Single();
            var stretch=(ScaleTransform)canvas.RenderTransform;
            if(Math.Abs(stretch.ScaleX/stretch.ScaleY-4d/3)>0.0001)throw new Exception("stretch");
            var bars=canvas.Children.OfType<System.Windows.Shapes.Rectangle>().ToArray();
            if(bars.Length!=4||bars.Any(r=>RenderOptions.GetEdgeMode(r)!=EdgeMode.Aliased))throw new Exception("bar rendering");
            var dpi=VisualTreeHelper.GetDpi(w);
            foreach(var bar in bars)
            {
                var sizes=new[]{Canvas.GetLeft(bar)*stretch.ScaleX*dpi.DpiScaleX,Canvas.GetTop(bar)*stretch.ScaleY*dpi.DpiScaleY,
                    bar.Width*stretch.ScaleX*dpi.DpiScaleX,bar.Height*stretch.ScaleY*dpi.DpiScaleY};
                if(sizes.Any(v=>Math.Abs(v-Math.Round(v))>0.0001))throw new Exception("fractional bar");
            }
            menus[2].SelectedIndex=1;
            Snap("fit");
            var fit=(ScaleTransform)Descendants(w.Pinned).OfType<Canvas>().Single().RenderTransform;
            if(fit.ScaleX!=fit.ScaleY||w.draft.Count!=0)throw new Exception("fit");
            Report("Screen scaling and pixel alignment PASS");
            var red=Descendants(w.Page).OfType<Slider>().Single(x=>x.Tag as string=="cl_crosshaircolor_r");
            var green=Descendants(w.Page).OfType<TextBox>().Single(x=>x.Tag as string=="cl_crosshaircolor_g-input");
            var hexPanel=Descendants(w.Page).OfType<Expander>().First(x=>x.Header as string=="十六进制色码");
            var hex=Descendants((FrameworkElement)hexPanel.Content).OfType<TextBox>().Single();
            red.Value=42;
            if(hex.Text!="#2AFFCA" || w.draft.Count!=1)throw new Exception("RGB to hex");
            green.Text="128";
            green.RaiseEvent(new System.Windows.Input.KeyEventArgs(System.Windows.Input.Keyboard.PrimaryDevice,
                PresentationSource.FromVisual(green)!,0,System.Windows.Input.Key.Enter){RoutedEvent=UIElement.KeyDownEvent});
            if(hex.Text!="#2A80CA")throw new Exception("numeric RGB");
            hex.Text="#FA013C";
            Descendants((FrameworkElement)hexPanel.Content).OfType<Button>().Single(b=>b.Content as string=="应用色码")
                .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            if(red.Value!=250 || green.Text!="1" || w.draft.Count!=3 || w.draft.ContainsKey("cl_crosshaircolor"))throw new Exception("hex to RGB");
            var actual=Descendants(w.Pinned).OfType<System.Windows.Shapes.Rectangle>().Select(x=>((SolidColorBrush)x.Fill).Color).First();
            if(actual!=Color.FromRgb(250,1,60))throw new Exception("live preview");
            w.Scroll.ScrollToVerticalOffset(160);Snap("rgb");
            w.draft.Clear();
            Report("RGB slider, number input, hex and live preview PASS");
            w.SelectItem(w.Library.Items.Single(i=>i.Paths[0].EndsWith("practice_demo.cfg")));
            if(!w.ScriptMode || w.ScriptDirty || w.script==null)throw new Exception("script detection");
            Snap("script");
            var before=w.ScriptFile!.Original.ToBytes();
            void Click(string name)
            {
                Descendants(w.Page).OfType<Button>().First(x=>x.Content as string==name).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                w.UpdateLayout();
            }
            Click("启用");
            if(!w.ScriptDirty || !w.SaveButton.IsEnabled)throw new Exception("script toggle");
            Click("文本编辑");
            var editor=Descendants(w.Page).OfType<TextBox>().Single(x=>x.Tag as string=="script-text");
            editor.AppendText("echo smoke-test");
            Click("逐行编辑");
            w.Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.ApplicationIdle,new Action(()=>{
                var dialog=w.OwnedWindows.OfType<Window>().Single();dialog.UpdateLayout();
                Descendants(dialog).OfType<CheckBox>().First(c=>c.Content is TextBlock t&&t.Text.Contains("bot_kick")).IsChecked=true;
                dialog.DialogResult=true;
            }));
            Click("＋ 练习指令");
            if(!w.script.ToString().Contains("bot_kick"))throw new Exception("script panel");
            w.Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.ApplicationIdle,new Action(()=>{
                var dialog=w.OwnedWindows.OfType<Window>().Single();dialog.UpdateLayout();
                var box=Descendants(dialog).OfType<CheckBox>().Single();
                if(box.IsChecked==true){dialog.DialogResult=false;return;}
                box.IsChecked=true;dialog.DialogResult=true;
            }));
            w.Review();
            var changed=w.ScriptFile!;
            if(w.ScriptDirty||!changed.Original.Source.Contains("echo smoke-test")||changed.Original.Source.Contains("//sv_showimpacts"))
                throw new Exception("script save");
            w.store.Commit([w.store.Restore(w.store.History(changed).Single())]);w.ReadProfile();
            if(!before.SequenceEqual(w.ScriptFile!.Original.ToBytes()))throw new Exception("script restore");
            Report("Script toggle, manual, panel, protected save, restore PASS");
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
