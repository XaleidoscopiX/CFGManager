using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

namespace CFGManager.Desktop;
public partial class MainWindow
{
    // Auto-dismiss on mouse-down races Button.Click on release. Keep ownership of the
    // gesture until a full click toggles the same trigger, and dismiss elsewhere on press.
    static void TrackPopup(Button trigger,Popup popup)
    {
        popup.StaysOpen=true;
        trigger.Unloaded+=(_,_)=>popup.IsOpen=false;
        popup.Opened+=(_,_)=>{
            if(Window.GetWindow(trigger) is not {} owner)return;
            var root=popup.Child;
            void Close(object? sender,EventArgs args)=>popup.IsOpen=false;
            void Outside(object sender,MouseButtonEventArgs e)
            {
                if(e.OriginalSource is DependencyObject source &&
                   (root.IsAncestorOf(source)||source==root))return;
                if(e.ChangedButton==MouseButton.Left && trigger.IsMouseOver)return;
                popup.IsOpen=false;
            }
            void Cancel(object sender,KeyEventArgs e)
            {
                if(e.Key!=Key.Escape)return;
                e.Handled=true;popup.IsOpen=false;trigger.Focus();
            }
            void Closed(object? sender,EventArgs args)
            {
                owner.PreviewMouseDown-=Outside;owner.PreviewKeyDown-=Cancel;root.PreviewKeyDown-=Cancel;
                owner.Deactivated-=Close;owner.LocationChanged-=Close;owner.SizeChanged-=Close;
                popup.Closed-=Closed;
            }
            owner.PreviewMouseDown+=Outside;owner.PreviewKeyDown+=Cancel;root.PreviewKeyDown+=Cancel;
            owner.Deactivated+=Close;owner.LocationChanged+=Close;owner.SizeChanged+=Close;
            popup.Closed+=Closed;
        };
    }

    // Each option needs its own full press and release. Moving focus never commits a value.
    sealed class ChoiceButton:Button
    {
        public readonly string[] Items;
        readonly Action<int> change;
        readonly string? prompt;
        int index;
        public int SelectedIndex
        {
            get=>index;
            set
            {
                if(value==index)return;
                index=value;ShowLabel();
                if(index>=0)change(index);
            }
        }
        public readonly Popup Menu=new(){AllowsTransparency=true};
        public ChoiceButton(string[] items,int selected,Action<int> onChange,double width,string? search=null)
        {
            Style=(Style)Application.Current.FindResource(typeof(Button));
            Items=items;index=selected;change=onChange;Width=width;prompt=search;
            HorizontalContentAlignment=HorizontalAlignment.Stretch;Padding=new(10,5,10,5);
            ShowLabel();
            TrackPopup(this,Menu);
            Click+=(_,_)=>{if(Menu.IsOpen)Menu.IsOpen=false;else Open();};
            PreviewKeyDown+=(_,e)=>{if(e.Key is Key.Down or Key.F4){e.Handled=true;Open();}};
        }
        void ShowLabel()
        {
            var label=Txt(prompt??(index<0?"":Items[index]),13);
            label.TextWrapping=TextWrapping.NoWrap;label.TextTrimming=TextTrimming.CharacterEllipsis;
            Content=Pair(label,Txt("⌄",14,"Mint"));
        }
        public void Open()
        {
            if(Menu.IsOpen || Window.GetWindow(this) is not {} win || !IsEnabled)return;
            var point=TranslatePoint(new(),win);
            double edge=win is MainWindow w?w.SaveButton.TranslatePoint(new(),win).Y-18:win.ActualHeight-70;
            double above=point.Y-14,below=edge-point.Y-ActualHeight-8;
            double wanted=Math.Min(258,Items.Length*38+18+(prompt==null?0:48));
            bool up=below<wanted && above>below;
            double room=Math.Min(wanted,up?above:below);
            if(room<48)return;
            double width=Math.Min(win.ActualWidth-24,Math.Max(ActualWidth,prompt==null?210:388));
            Menu.PlacementTarget=this;
            Menu.Placement=up?PlacementMode.Top:PlacementMode.Bottom;
            Menu.VerticalOffset=up?-6:6;
            Menu.HorizontalOffset=Math.Min(0,win.ActualWidth-point.X-width-12);
            var panel=new DockPanel();
            var list=Stack();
            var scroll=new ScrollViewer{Content=list,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Focusable=false};
            var search=new Wpf.Ui.Controls.TextBox{PlaceholderText="搜索中文动作或英文指令",Margin=new(0,0,0,6)};
            if(prompt!=null){DockPanel.SetDock(search,Dock.Top);panel.Children.Add(search);}
            panel.Children.Add(scroll);
            void Populate()
            {
                list.Children.Clear();
                for(int i=0;i<Items.Length;i++)
                {
                    if(!Items[i].Contains(search.Text.Trim(),StringComparison.OrdinalIgnoreCase))continue;
                    int pos=i;
                    var btn=new Button{Content=Txt(Items[i],13,i==index?"Mint":"Ink"),Padding=new(9,6,9,6),
                        HorizontalContentAlignment=HorizontalAlignment.Left,Background=i==index?B("Tint"):Brushes.Transparent};
                    btn.Click+=(_,_)=>{Menu.IsOpen=false;Focus();if(prompt!=null)change(pos);else SelectedIndex=pos;};
                    list.Children.Add(btn);
                }
                if(list.Children.Count==0)list.Children.Add(Txt("没有匹配项，可在指令框手动输入。",12,"Muted"));
                scroll.ScrollToHome();
            }
            search.TextChanged+=(_,_)=>Populate();
            Populate();
            var frame=Card(panel,"Input",7,0);
            frame.BorderBrush=B("Line");frame.Width=width;frame.MaxHeight=room;
            frame.PreviewKeyDown+=(_,e)=>{
                if(e.Key==Key.Tab){e.Handled=true;Menu.IsOpen=false;Focus();return;}
                if(e.Key is Key.Up or Key.Down)
                {
                    e.Handled=true;
                    int pos=list.Children.IndexOf(Keyboard.FocusedElement as UIElement)+(e.Key==Key.Up?-1:1);
                    if(pos>=0 && pos<list.Children.Count && list.Children[pos] is Button next)next.Focus();
                    else if(pos<0 && prompt!=null)search.Focus();
                }
            };
            Menu.Child=frame;Menu.IsOpen=true;
            if(prompt!=null)search.Focus();
            else if(list.Children.Count>0 && list.Children[Math.Max(index,0)] is Button current)
            {current.Focus();current.BringIntoView();}
        }
    }
}
