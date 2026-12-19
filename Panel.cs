using System;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Media;
using System.Windows.Input;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Threading;
using System.Windows.Media.Effects;
using System.Windows.Markup;
using System.Globalization;
using System.Diagnostics;
using Microsoft.Win32;
using Forms=System.Windows.Forms;
using static DailyPaper.Art;

namespace DailyPaper {
    partial class Sheet : Window {
        internal readonly Book book;
        readonly Store store;
        // Local calendar date, active checklist date, and selected checklist date.
        internal DateTime today, cycle, day;
        internal DateTime BannerDate => day==cycle ? today : day;
        // After midnight the open list still belongs to the previous day.
        // Default new entries to the calendar date displayed in the banner.
        DateTime NewItemDate => BannerDate;
        internal TextBox input;
        internal ScrollViewer scroll;
        internal bool repeat, folded;
        internal DayPart sky=Art.AtHour(DateTime.Now.Hour);
        internal Border header;
        internal int Remaining => book.Items.Count(t=>t.Visible(cycle,cycle) && !t.Done(cycle));
        internal Todo editing, removed;
        int removedAt;
        DateTime undoUntil, leaveAfter;
        readonly DispatcherTimer timer=new DispatcherTimer { Interval=TimeSpan.FromMilliseconds(160) };
        const string scrollbarStyle=@"<Style xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' TargetType='ScrollBar'>
          <Setter Property='Width' Value='9'/>
          <Setter Property='Template'>
            <Setter.Value><ControlTemplate TargetType='ScrollBar'>
              <Grid Background='Transparent'>
                <Track Name='PART_Track' IsDirectionReversed='True' Orientation='Vertical'>
                  <Track.Thumb><Thumb MinHeight='26' Cursor='Hand'>
                    <Thumb.Template><ControlTemplate TargetType='Thumb'>
                      <Border Margin='1,1,3,1' CornerRadius='3' Background='#B7D2C7'/>
                    </ControlTemplate></Thumb.Template>
                  </Thumb></Track.Thumb>
                </Track>
              </Grid>
            </ControlTemplate></Setter.Value>
          </Setter>
        </Style>";
        internal bool testing, exiting;
        Forms.NotifyIcon tray;
        Popup popup;
        ContextMenu menu;
        bool dragging, building, dirty;
        double dpi=1;
        const string ink="203E38", green="21856D", muted="607A73", pale="E4F4ED";
        static readonly CultureInfo zh=CultureInfo.GetCultureInfo("zh-CN");
        static Thickness M(double l=0,double t=0,double r=0,double b=0) => new Thickness(l,t,r,b);
        static TextBlock T(string s,double size=14,string c=ink,bool bold=false) =>
            new TextBlock { Text=s,FontSize=size,Foreground=Color(c),FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal,
                VerticalAlignment=VerticalAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis };
        static Border B(string c,double radius,UIElement child=null) =>
            new Border{Background=Color(c),CornerRadius=new CornerRadius(radius),Child=child};
        static StackPanel H(params UIElement[] elements) {
            var h=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};
            foreach(var e in elements) h.Children.Add(e);
            return h;
        }
        static void At(Canvas p,UIElement e,double x,double y) {
            Canvas.SetLeft(e,x);Canvas.SetTop(e,y);p.Children.Add(e);
        }
        static Button Btn(UIElement content,Action click,string hint,double w,double h,
                          string normal="00FFFFFF",string hover="EBF5F0",double r=9) {
            var b=new Button{Width=w, Height=h,Content=content,ToolTip=hint,Cursor=Cursors.Hand,
                Background=Color(normal),VerticalAlignment=VerticalAlignment.Center,Padding=new Thickness(0)};
            AutomationProperties.SetName(b,hint);
            var frame=new FrameworkElementFactory(typeof(Border));
            frame.SetValue(Border.CornerRadiusProperty,new CornerRadius(r));
            frame.SetValue(Border.BackgroundProperty,new TemplateBindingExtension(BackgroundProperty));
            var c=new FrameworkElementFactory(typeof(ContentPresenter));
            c.SetValue(HorizontalAlignmentProperty,HorizontalAlignment.Center);
            c.SetValue(VerticalAlignmentProperty,VerticalAlignment.Center);
            frame.AppendChild(c);
            b.Template=new ControlTemplate(typeof(Button)){VisualTree=frame};
            b.MouseEnter+=(s,e)=>b.Background=Color(hover);
            b.MouseLeave+=(s,e)=>b.Background=Color(normal);
            b.Click+=(s,e)=>{ e.Handled=true; click(); };
            ToolTipService.SetInitialShowDelay(b,450);
            return b;
        }
        static TextBox Entry(string value) {
            var t=new TextBox{Text=value,FontSize=14,Padding=M(2,2,2,2),MaxLength=180,
                VerticalContentAlignment=VerticalAlignment.Center,Foreground=Color(ink),
                BorderThickness=new Thickness(0),Background=Brushes.Transparent,CaretBrush=Color(green)};
            t.GotKeyboardFocus+=(s,e)=>t.CaretIndex=t.Text.Length;
            return t;
        }
        public Sheet(Store db,bool test=false) {
            testing=test; store=db; book=db.Load();
            var now=DateTime.Now;
            today=now.Date; day=cycle=book.CycleDate(now); sky=Art.AtHour(now.Hour);
            Title="日常清单"; WindowStyle=WindowStyle.None; ResizeMode=ResizeMode.NoResize;
            AllowsTransparency=true; Topmost=true; ShowInTaskbar=false; ShowActivated=false;
            UtilityWindow(this);
            Background=Brushes.Transparent; WindowStartupLocation=WindowStartupLocation.Manual;
            FontFamily=new FontFamily("Microsoft YaHei UI, Microsoft YaHei, Segoe UI");
            Language=XmlLanguage.GetLanguage("zh-CN"); UseLayoutRounding=true;
            Resources.Add(typeof(ScrollBar),XamlReader.Parse(scrollbarStyle));
            TextOptions.SetTextFormattingMode(this,TextFormattingMode.Display);
            using (var g=System.Drawing.Graphics.FromHwnd(IntPtr.Zero)) dpi=g.DpiX/96;
            MouseEnter+=(s,e)=>{if(folded) Open(false);};
            PreviewKeyDown+=(s,e)=>{
                if (e.Key==Key.Escape) {
                    if (grab!=null) EndDrag(false);
                    else if (popup!=null && popup.IsOpen) popup.IsOpen=false;
                    else if (editing!=null) { editing=null; RenderSheet(); }
                    else if (draftPlan!=null) {draftPlan=null;RenderSheet();}
                    else if(book.Pin) HideToTray();
                    else Fold();
                    e.Handled=true;
                }
                if (e.Key==Key.N && Keyboard.Modifiers==ModifierKeys.Control) {
                    Activate(); input?.Focus();e.Handled=true;
                }
            };
            Closing+=(s,e)=>{if(!exiting){e.Cancel=true;HideToTray();}};
            if(!test) {
                SetupTray();
                timer.Tick+=(s,e)=>Tick();
                timer.Start();
                SystemEvents.DisplaySettingsChanged+=OnDisplay;
            }
            RenderSheet();
            leaveAfter=DateTime.Now.AddSeconds(6);
        }
        void OnDisplay(object s,EventArgs e) => Dispatcher.BeginInvoke(new Action(()=>Place()));
        Rect Work() {
            var screen=Forms.Screen.AllScreens.FirstOrDefault(x=>x.DeviceName==book.Display)??Forms.Screen.PrimaryScreen;
            var r=screen.WorkingArea;return new Rect(r.Left/dpi,r.Top/dpi,r.Width/dpi,r.Height/dpi);
        }
        static double Clamp(double x,double min,double max)=>Math.Max(min,Math.Min(max,x));
        void Place() {
            var r=Work();
            if(book.TopEdge && !book.Pin) {
                double middle=book.X<0?r.Left+r.Width/2:r.Left+book.X+188;
                Left=Clamp(middle-Width/2,r.Left,r.Right-Width);
                Top=folded?r.Top:r.Top-3;
                return;
            }
            double y=book.Y<0 ? 70 : book.Y;
            if(folded) {
                Left=book.LeftSide?r.Left:r.Right-Width;
                Top=Clamp(r.Top+y+42,r.Top,r.Bottom-Height);
                return;
            }
            Left=book.Pin && book.X>=0 ? Clamp(r.Left+book.X,r.Left-4,r.Right-Width+4)
                :book.LeftSide?r.Left-3:r.Right-Width+3;
            Top=Clamp(r.Top+y,r.Top-4,r.Bottom-Height+4);
        }
        void Drag(object s,MouseButtonEventArgs e) {
            if(e.LeftButton!=MouseButtonState.Pressed || folded) return;
            double oldLeft=Left, oldTop=Top;
            dragging=true;
            try { DragMove(); }
            finally { dragging=false; }
            // Clicking the banner must not override a manually selected edge.
            if(Math.Abs(Left-oldLeft)<SystemParameters.MinimumHorizontalDragDistance &&
               Math.Abs(Top-oldTop)<SystemParameters.MinimumVerticalDragDistance) return;
            var screen=Forms.Screen.FromPoint(Forms.Cursor.Position);
            book.Display=screen.DeviceName;
            DockAfterDrag(Work(),Left,Top);
            Place(); Save();
        }
        void DockAfterDrag(Rect work,double left,double top) {
            // Use the window edge in WPF units, independent of where the
            // header was grabbed. Allow a little slack when sliding along it.
            double distance=top-work.Top;
            book.TopEdge=distance<=(book.TopEdge?48:32);
            book.LeftSide=left+Width/2<work.Left+work.Width/2;
            book.Y=Math.Max(0,distance);
            book.X=Clamp(left-work.Left,0,work.Width-Width);
        }
        void Tick() {
            if (building || dragging) return;
            Remind();
            if(grab!=null){ScrollDrag();return;}
            RefreshClock(DateTime.Now);
            if(removed!=null && DateTime.Now>undoUntil && editing==null && !Busy()) {
                removed=null;
                if(!folded) RenderSheet();
            }
            if (!IsVisible || folded || book.Pin) return;
            var mouse=Forms.Cursor.Position;
            bool inside=mouse.X/dpi>=Left && mouse.X/dpi<Left+Width && mouse.Y/dpi>=Top && mouse.Y/dpi<Top+Height;
            if(inside || IsMouseOver || Busy() || editing!=null) leaveAfter=DateTime.Now.AddMilliseconds(600);
            else if(DateTime.Now>leaveAfter) Fold();
        }
        internal void RefreshClock(DateTime now,bool force=false) {
            var old=sky;sky=Art.AtHour(now.Hour);
            var next=book.CycleDate(now);
            if (force || now.Date!=today || cycle!=next) {
                bool follow=day==cycle;
                today=now.Date;
                cycle=next;
                if(follow) day=cycle;
                if(draftPlan!=null && !draftPlan.DateChosen)draftPlan.Date=NewItemDate;
                if(folded)DrawTab();
                else {
                    bool focus=input.IsKeyboardFocused;
                    int start=input.SelectionStart, length=input.SelectionLength;
                    RenderSheet();
                    if(focus){input.Focus();input.Select(start,length);}
                }
            } else if(old!=sky) {
                if(folded)DrawTab();
                else {
                    // Only replace the landscape. Don't interrupt typing or editing.
                    var visible=book.Items.Where(t=>t.Visible(day,cycle)).ToList();
                    header.Child=Banner(visible.Count(t=>t.Done(day)),visible.Count);
                }
            }
        }
        bool Busy() => (popup?.IsOpen??false)||(menu?.IsOpen??false)||!string.IsNullOrEmpty(input?.Text)||draftPlan!=null;
        internal void Save() {
            try { store.Save(book);dirty=false; }
            catch(Exception e) {
                if(!dirty) MessageBox.Show(this,"未能写入清单，请保留窗口并检查目录权限。\n"+e.Message,Title);
                dirty=true;
            }
        }
        void SetupTray() {
            tray=new Forms.NotifyIcon{Text="日常清单 · 点击展开",Icon=System.Drawing.Icon.ExtractAssociatedIcon(
                System.Reflection.Assembly.GetExecutingAssembly().Location)};
            var m=new Forms.ContextMenuStrip();
            void Add(string name,Action action)=>m.Items.Add(name,null,(s,e)=>Dispatcher.BeginInvoke(action));
            Add("展开清单",()=>Open(true));
            Add("固定显示",()=>Mode(true,book.LeftSide));
            Add("靠上悬停",()=>DockTo(0));
            Add("靠右悬停",()=>DockTo(1));
            Add("靠左悬停",()=>DockTo(-1));
            Add("隐藏清单",HideToTray);
            m.Items.Add(new Forms.ToolStripSeparator());
            Add("退出",Quit);
            tray.ContextMenuStrip=m;
            tray.MouseClick+=(s,e)=>{if(e.Button==Forms.MouseButtons.Left)Dispatcher.BeginInvoke(new Action(()=>Open(true)));};
            tray.Visible=true;
        }
        public void DisposeTray() {
            timer.Stop();
            if(tray!=null) {tray.Visible=false;tray.Dispose();tray=null;SystemEvents.DisplaySettingsChanged-=OnDisplay;}
        }
        public void Quit() {
            if(dirty) {Save(); if(dirty)return;}
            exiting=true;DisposeTray();Close();Application.Current.Shutdown();
        }
        void HideToTray() {
            if(popup!=null)popup.IsOpen=false;
            Hide();
        }
        public void Open(bool activate) {
            if (folded) {folded=false; RenderSheet();}
            if(!IsVisible)Show();
            if(activate)Activate();
            leaveAfter=DateTime.Now.AddSeconds(activate?5:1.2);
        }
        internal void Fold() {
            if (folded) return;
            Keyboard.ClearFocus();folded=true;
            DrawTab();
        }
        void DrawTab() {
            int left=Remaining;
            var tab=B(sky==DayPart.Night?"35496D":sky==DayPart.Sunset?"AB5647":
                sky==DayPart.Dawn?"41867F":"227D6B",10);
            string hint=left>0?$"今天还剩 {left} 项":book.Items.Any(t=>t.Visible(cycle,cycle))?"今天全部完成":"今天没有安排";
            AutomationProperties.SetName(tab,hint);
            if(tray!=null)tray.Text="日常清单 · "+hint;
            tab.CornerRadius=book.LeftSide?new CornerRadius(0,11,11,0):new CornerRadius(11,0,0,11);
            if(book.TopEdge)tab.CornerRadius=new CornerRadius(0,0,11,11);
            var stack=new StackPanel{VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Center};
            if(book.TopEdge)stack.Orientation=Orientation.Horizontal;
            stack.Children.Add(new Art(left==0?"check":"leaf",15,"FFFFFF"));
            var number=T(left.ToString(),13,"FFFFFF",true);
            number.TextTrimming=TextTrimming.None;
            var badge=new Viewbox { Child=number,Width=book.TopEdge?25:17,Height=17,
                Stretch=Stretch.Uniform,StretchDirection=StretchDirection.DownOnly,
                Margin=book.TopEdge?M(4):M(0,5)};
            stack.Children.Add(badge);
            tab.Child=stack;tab.Cursor=Cursors.Hand;tab.MouseLeftButtonUp+=(s,e)=>Open(true);
            Content=tab;Width=book.TopEdge?64:19;Height=book.TopEdge?19:64; Place();
        }
        void DockTo(int edge) {
            if(edge==0 && !book.TopEdge)book.X=-1;
            book.TopEdge=edge==0;Mode(false,edge<0);
        }
        internal void Mode(bool pin,bool left) {
            if(pin && !book.Pin)book.X=IsVisible && !folded?Math.Max(0,Left-Work().Left):-1;
            book.Pin=pin;book.LeftSide=left;Save();
            folded=false;RenderSheet();
            Open(true);
        }
        void Options(Button anchor) {
            menu=new ContextMenu{FontFamily=FontFamily,FontSize=13,PlacementTarget=anchor,Placement=PlacementMode.Bottom};
            void Choice(string label,Action action,bool on=false) {
                var it=new MenuItem{Header=label,IsChecked=on,Padding=M(7,5,14,5)};
                it.Click+=(s,e)=>action();menu.Items.Add(it);
            }
            Choice("顶部悬停展开",()=>DockTo(0),!book.Pin&&book.TopEdge);
            Choice("右侧悬停展开",()=>DockTo(1),!book.Pin&&!book.TopEdge&&!book.LeftSide);
            Choice("左侧悬停展开",()=>DockTo(-1),!book.Pin&&!book.TopEdge&&book.LeftSide);
            Choice("固定显示",()=>Mode(true,book.LeftSide),book.Pin);
            menu.Items.Add(new Separator());
            Choice($"每日刷新时间　{book.Cutoff:00}:00",()=>Dispatcher.BeginInvoke(new Action(ShowHours)));
            menu.Items.Add(new Separator());
            Choice("恢复默认位置",()=>{book.Display=null;book.X=book.Y=-1;DockTo(1);});
            Choice("登录 Windows 时启动",ChangeStartup,StartsAtLogin());
            Choice("打开数据文件夹",()=>Process.Start("explorer.exe","\""+store.Dir+"\""));
            Choice("隐藏到托盘",HideToTray);
            Choice("退出清单",Quit);
            menu.IsOpen=true;
        }
        internal Border HourPicker(Action<int> choose,Action close) {
            var stack=new StackPanel();
            var title=T("每日刷新时间",15,ink,true);title.Width=245;
            stack.Children.Add(H(new Art("clock",17,green){Margin=M(2,0,7)},title,
                Btn(new Art("close",16),close,"取消",26,26)));
            var hint=T("零点后到刷新前，新增事项默认记在「明天」。",12,muted);
            hint.Margin=M(3,3,0,10);stack.Children.Add(hint);
            var grid=new UniformGrid{Columns=6,Rows=4};
            for(int i=0;i<24;i++) {
                int hour=i;
                bool on=hour==book.Cutoff;
                string text=$"{hour:00}:00";
                grid.Children.Add(Btn(T(text,12,on?"FFFFFF":ink,on),()=>choose(hour),
                    $"每天 {text} 刷新",46,31,on?green:"F2F7F5",on?"166651":"D4EDDF",8));
            }
            grid.Height=144;stack.Children.Add(grid);
            var tip=T("选择后立即生效，历史记录会保留。",11,muted);
            tip.Margin=M(3,9,0,1);stack.Children.Add(tip);
            var frame=B("FFFFFF",15,stack);frame.Width=330;frame.Padding=new Thickness(13);
            frame.BorderThickness=new Thickness(1);frame.BorderBrush=Color("B7DCCD");
            frame.SetValue(Control.FontFamilyProperty,FontFamily);
            return frame;
        }
        internal void SetHour(int hour,DateTime now) {
            book.RefreshHour=hour;
            Save();
            RefreshClock(now,true);
        }
        void ShowHours() {
            var picker=new Popup{PlacementTarget=header,Placement=PlacementMode.Bottom,HorizontalOffset=11,
                StaysOpen=false,AllowsTransparency=true};
            picker.Child=HourPicker(h=>{picker.IsOpen=false;SetHour(h,DateTime.Now);},()=>picker.IsOpen=false);
            picker.Closed+=(s,e)=>leaveAfter=DateTime.Now.AddSeconds(1);
            popup=picker;picker.IsOpen=true;
        }
        const string runKey=@"Software\Microsoft\Windows\CurrentVersion\Run";
        const string runName="DailyPaperList";
        bool StartsAtLogin() {
            try {using(var key=Registry.CurrentUser.OpenSubKey(runKey))return key?.GetValue(runName)!=null;}
            catch {return false;}
        }
        void ChangeStartup() {
            try {
                using(var key=Registry.CurrentUser.CreateSubKey(runKey)) {
                    if(key.GetValue(runName)!=null)key.DeleteValue(runName);
                    else key.SetValue(runName,"\""+System.Reflection.Assembly.GetExecutingAssembly().Location+"\"");
                }
            } catch(Exception ex) {MessageBox.Show(this,"无法改变启动设置。\n"+ex.Message,Title);}
        }
        void CalendarFor(FrameworkElement anchor,DateTime initial,Action<DateTime> pick) {
            var cal=new System.Windows.Controls.Calendar {DisplayDate=initial,SelectedDate=initial,Language=XmlLanguage.GetLanguage("zh-CN"),
                FirstDayOfWeek=DayOfWeek.Monday,FontFamily=FontFamily,Background=Brushes.White};
            popup=new Popup{PlacementTarget=anchor,Placement=PlacementMode.Bottom,StaysOpen=false,Child=cal,AllowsTransparency=true};
            cal.SelectedDatesChanged+=(s,e)=>{if(cal.SelectedDate!=null) {
                var selected=cal.SelectedDate.Value.Date;popup.IsOpen=false;
                Dispatcher.BeginInvoke(new Action(()=>pick(selected)));
            }};
            popup.Closed+=(s,e)=>leaveAfter=DateTime.Now.AddSeconds(1);
            popup.IsOpen=true;
        }
        internal void Go(DateTime selected) {
            day=selected.Date;editing=null;
            if(draftPlan!=null){draftPlan.Date=NewItemDate;draftPlan.DateChosen=false;}
            RenderSheet(true);
        }
        internal void Remove(Todo t) {
            removed=t;removedAt=book.Items.IndexOf(t);
            book.Items.Remove(t);undoUntil=DateTime.Now.AddSeconds(8);
            editing=null; Save();RenderSheet();
        }
        internal void Undo() {
            if(removed==null)return;
            book.Items.Insert(Math.Min(removedAt,book.Items.Count),removed);removed=null;Save();RenderSheet();
        }
        internal void Submit() {
            if(string.IsNullOrWhiteSpace(input.Text)){input.Focus();return;}
            if(draftPlan!=null && !ValidPlan(draftPlan))return;
            day=draftPlan?.Date??NewItemDate;
            if(draftPlan!=null)repeat=draftPlan.Daily;
            var t=book.Add(input.Text,day,repeat);
            if(t==null) {input.Focus();return;}
            if(draftPlan!=null) {
                draftPlan.Apply(t);if(t.Important)book.HideImportant=false;
                draftPlan=null;
            }
            input.Clear(); removed=null; Save();RenderSheet();
            UpdateLayout();
            if(repeat) scroll.ScrollToEnd();
            else {
                var target=book.Items.Count(x=>!x.Daily && x.Visible(day,cycle))*44+32;
                scroll.ScrollToVerticalOffset(Math.Max(0,target-scroll.ViewportHeight));
            }
            if(!testing){Activate();input.Focus();}
        }
        internal void Toggle(Todo t) {
            t.Toggle(day);Save();RenderSheet();
            if(day==cycle && t.Done(day) && Remaining==0 && (SystemParameters.ClientAreaAnimation || testing)) {
                var root=(Grid)Content;
                var celebration=new Confetti {Margin=new Thickness(12),IsHitTestVisible=false};
                root.Children.Add(celebration);
                celebration.Play(()=>root.Children.Remove(celebration));
            }
        }
        Canvas Banner(int count,int total) {
            var c=new Canvas{Width=352,Height=140,Background=Brushes.Transparent,Clip=new RectangleGeometry(new Rect(0,0,352,180),19,19)};
            c.MouseLeftButtonDown+=Drag;
            bool dark=sky==DayPart.Night,dusk=sky==DayPart.Sunset;
            string progress=dark?"A0ECCB":dusk?"81452A":green;
            At(c,new Art("scene",352){Sky=sky,Growth=total==0?0:(double)count/total},0,0);
            var title=T(day==cycle?"今日清单":day==cycle.AddDays(1)?"明日清单":"日程清单",24,dark?"FFF9E5":dusk?"552F41":ink,true);
            title.ToolTip="拖动标题移动清单";title.Cursor=Cursors.SizeAll;
            At(c,title,21,19);
            At(c,T(BannerDate.ToString(BannerDate.Year==today.Year?"M 月 d 日    dddd":"yyyy / M / d   dddd",zh),13,
                dark?"D6E4FC":dusk?"734850":"416460"),23,58);
            At(c,T(total>0&&count==total?"全部完成  ✓":$"已完成  {count} / {total}",12,progress,true),23,92);
            var track=B(dark?"5D709B":dusk?"F6A579":"CEE3D7",3);track.Width=118;track.Height=6;At(c,track,23,115);
            if(count>0) {var fill=B(progress,3);fill.Width=118.0*count/total;fill.Height=6;At(c,fill,23,115);}
            At(c,Btn(new Art("pin",17,book.Pin?"FFFFFF":ink),()=>Mode(!book.Pin,book.LeftSide),
                book.Pin?"取消固定，恢复贴边":"固定显示",29,29,book.Pin?green:"90FFFFFF",book.Pin?"176C5A":"FFFFFF",14),241,13);
            Button more=null;
            more=Btn(new Art("dots",17,ink),()=>Options(more),"显示方式与设置",29,29,"90FFFFFF","FFFFFF",14);
            At(c,more,276,13);
            At(c,Btn(new Art("close",16,ink),HideToTray,"隐藏到托盘",29,29,"90FFFFFF","FFFFFF",14),311,13);
            return c;
        }
        Grid Tabs() {
            var g=new Grid{Margin=M(19,15,19,10)};
            var tabs=H();tabs.HorizontalAlignment=HorizontalAlignment.Left;
            for(int i=0;i<2;i++) {
                DateTime when=cycle.AddDays(i);bool on=day==when;
                string text=i==0?"今天":"明天";
                tabs.Children.Add(Btn(T(text,13,on?green:muted,true),()=>Go(when),text,56,31,on?pale:"FFFFFF",pale,10));
            }
            g.Children.Add(tabs);
            var star=Btn(H(new Art("star",16,"EDAA3C"),T("重要",12,"995F22")),ToggleUpcoming,"查看最近两件重要事项",65,31,
                         ShowUpcoming?"FFF3DC":"FFFFFF","FFF0CE",10);
            star.HorizontalAlignment=HorizontalAlignment.Right;star.Margin=M(0,0,84,0);g.Children.Add(star);
            Button date=null;
            var label=T(day==cycle||day==cycle.AddDays(1)?"选日期":day.ToString("M/d"),12,muted);
            label.Margin=M(5);
            date=Btn(H(new Art("calendar",15,muted),label),()=>CalendarFor(date,day,Go),"查看或安排其他日期",81,31);
            date.HorizontalAlignment=HorizontalAlignment.Right;g.Children.Add(date);
            return g;
        }
        FrameworkElement Row(Todo t) {
            bool done=t.Done(day);
            var g=new Grid{MinHeight=43,Margin=M(10,0,10,1)};
            var wrap=B("00FFFFFF",10,g);wrap.Margin=M(9,0,9,0);
            var mark=B(done?green:"FFFFFF",11,done?new Art("check",14,"FFFFFF"):null);
            mark.Width=mark.Height=20;mark.BorderBrush=Color(done?green:"B7CBC4");mark.BorderThickness=new Thickness(1.5);
            var check=Btn(mark,()=>Toggle(t),done?"取消完成":"标记完成",20,20,"00FFFFFF","00FFFFFF");
            check.Clip=new EllipseGeometry(new Point(10,10),10,10);check.Margin=M(3,0);
            check.HorizontalAlignment=HorizontalAlignment.Left;g.Children.Add(check);
            var content=new DockPanel{Margin=M(37,6,6,6),LastChildFill=true,Background=Brushes.Transparent,Cursor=Cursors.SizeNS};
            if(t.Important && !t.Daily) {
                var star=new Art("star",16,"EFAA38"){Margin=M(0,0,5,0)};
                DockPanel.SetDock(star,Dock.Left);content.Children.Add(star);
            }
            if(t.Icon!=null) {
                var icon=new Art(t.Icon,22){Margin=M(0,0,10),VerticalAlignment=VerticalAlignment.Center,Opacity=done?.47:1};
                DockPanel.SetDock(icon,Dock.Left);content.Children.Add(icon);
            }
            if(!t.Daily && !done && (t.Date<day || t.Alarm!=null)) {
                var due=T(t.Date<day?t.Date.ToString("M/d")+" 到期":t.Alarm,11,t.Date<day?"BF6537":muted);due.Margin=M(6,0,0,0);
                DockPanel.SetDock(due,Dock.Right);content.Children.Add(due);
            }
            var name=T(t.Name,15,done?"879E96":ink);
            if(done) name.TextDecorations=TextDecorations.Strikethrough;
            name.ToolTip=t.Name+"  ·  拖动排序";content.Children.Add(name);
            BindDrag(wrap,t);
            g.Children.Add(content);
            var edit=Btn(new Art("edit",16),()=>{editing=t;RenderSheet();},"编辑日期、名称和重复",28,30,"00FFFFFF","DAEEE5");
            var del=Btn(new Art("trash",16,"AE6152"),()=>Remove(t),t.Daily?"删除这条每日事项":"删除",28,30,"00FFFFFF","FFE8E3");
            var tools=H(new Art("grip",15,"87A89D"),edit,del);tools.HorizontalAlignment=HorizontalAlignment.Right;tools.Visibility=Visibility.Hidden;g.Children.Add(tools);
            wrap.MouseEnter+=(s,e)=>{tools.Visibility=Visibility.Visible;wrap.Background=Color("F4F9F6");content.Margin=M(37,6,73,6);};
            wrap.MouseLeave+=(s,e)=>{tools.Visibility=Visibility.Hidden;wrap.Background=Brushes.Transparent;content.Margin=M(37,6,6,6);};
            return wrap;
        }
        Todo editorItem;
        internal TextBox editorName;
        Plan editorPlan;
        DateTime editorDay;
        FrameworkElement Editor(Todo t) {
            var stack=new StackPanel();
            var box=Entry(editorItem==t?editorName.Text:t.Name);box.Height=32;
            stack.Children.Add(box);
            var plan=editorItem==t?editorPlan:new Plan(t.Date,t.Daily,t);
            if(editorItem!=t)editorDay=day;
            editorItem=t;editorName=box;editorPlan=plan;
            void Commit() {
                if(string.IsNullOrWhiteSpace(box.Text)||!ValidPlan(plan))return;
                bool rescheduled=t.Daily!=plan.Daily || t.Date!=plan.Date;
                t.Edit(box.Text,plan.Daily,plan.Date,editorDay);plan.Apply(t);
                if(t.Important)book.HideImportant=false;
                editing=null;Save();
                if(rescheduled && !t.Visible(day,cycle))day=plan.Date;
                RenderSheet();
            }
            box.KeyDown+=(s,e)=>{if(e.Key==Key.Enter){e.Handled=true;Commit();}};
            stack.Children.Add(PlanControls(plan,()=>{}));
            var cancel=Btn(T("取消",12,muted),()=>{editing=null;RenderSheet();},"取消",52,30);
            var save=Btn(T("保存",12,"FFFFFF",true),Commit,"保存",56,30,green,"146D59");
            var commands=H(cancel,save);commands.Margin=M(0,5,0,0);
            commands.HorizontalAlignment=HorizontalAlignment.Right;
            foreach(FrameworkElement f in commands.Children)f.Margin=M(0,0,6,0);
            stack.Children.Add(commands);
            var pad=B("F0F7F3",12,stack);pad.Padding=M(10,6,5,10);pad.Margin=M(15,4,15,4);
            pad.Loaded+=(s,e)=>{pad.BringIntoView();if(!testing){Activate();box.Focus();box.SelectAll();}};
            return pad;
        }
        Grid Composer(string draft) {
            var g=new Grid{Height=44};
            var placeholder=T("添加待办，回车保存",13,"80948D");placeholder.Margin=M(13,0,112,0);
            g.Children.Add(placeholder);
            input=Entry(draft);input.Margin=M(11,0,111,0);
            AutomationProperties.SetName(input,"新增待办");
            placeholder.Visibility=draft.Length==0?Visibility.Visible:Visibility.Hidden;
            input.TextChanged+=(s,e)=>placeholder.Visibility=input.Text.Length==0?Visibility.Visible:Visibility.Hidden;
            input.KeyDown+=(s,e)=>{if(e.Key==Key.Enter){e.Handled=true;Submit();}};
            g.Children.Add(input);
            modeLabel=T((draftPlan?.Daily??repeat)?"每天":"单次",12,green,true);
            var toggle=Btn(H(modeLabel,new Art("drop",14,green){Margin=M(4,0)}),()=>{
                draftPlan=draftPlan==null?new Plan(NewItemDate,repeat):null;
                RenderSheet();Activate();input.Focus();
            },"设置日期、提醒、重要事项和重复方式",59,30,pale,"D6EDE3",9);
            var add=Btn(new Art("add",19,"FFFFFF"),Submit,"添加事项",32,32,green,"136C56",10);
            add.Margin=M(5,0,6,0);
            var buttons=H(toggle,add);buttons.HorizontalAlignment=HorizontalAlignment.Right;
            g.Children.Add(buttons);return g;
        }
        internal void RenderSheet(bool resetScroll=false) {
            building=true;
            if(tray!=null)tray.Text="日常清单 · 点击展开";
            var draft=input?.Text??"";
            var offset=resetScroll?0:scroll?.VerticalOffset??0;
            rows.Clear();
            if(editing==null){editorItem=null;editorName=null;editorPlan=null;}
            var shown=book.ForDay(day,cycle);
            var card=new StackPanel();
            header=new Border{Child=Banner(shown.Count(t=>t.Done(day)),shown.Count)};
            // Let an edit finish across a refresh without counting it in the new list.
            if(editing!=null && !shown.Contains(editing))shown.Add(editing);
            card.Children.Add(header);
            card.Children.Add(Tabs());
            var upcoming=ShowUpcoming?UpcomingPanel():null;
            if(upcoming!=null)card.Children.Add(upcoming);
            var list=new StackPanel();
            foreach(bool each in new[]{false,true}) {
                var tasks=shown.Where(t=>t.Daily==each).ToList();
                if(tasks.Count==0)continue;
                var cap=T(each?"每日重复":"单次待办",12,muted,true);cap.Margin=M(6,0,8,0);
                var head=H(new Art(each?"loop":"clock",15,muted),cap);
                head.Margin=M(22,8,20,5);list.Children.Add(head);
                foreach(var t in tasks)list.Children.Add(t==editing?Editor(t):Row(t));
            }
            if(shown.Count==0){
                var empty=T("这天还没有安排",14,muted);empty.HorizontalAlignment=HorizontalAlignment.Center;
                empty.Margin=M(0,42,0,42);list.Children.Add(empty);
            }
            scroll=new ScrollViewer{Content=list,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,CanContentScroll=false,
                MaxHeight=Math.Max(92,Math.Min(435,Work().Height-337-(upcoming==null?0:80)-(draftPlan==null?0:96))),Margin=M(0,0,0,11)};
            card.Children.Add(scroll);
            if(removed!=null) {
                var text=T("已删除  "+removed.Name,12);text.Width=214;
                var undo=H(text,Btn(T("撤销",13,green,true),Undo,"恢复删除的事项",66,28));
                var notice=B(pale,10,undo);notice.Padding=M(13,2,2,2);notice.Margin=M(18,0,18,8);card.Children.Add(notice);
            }
            var bar=B("F6F9F7",13,Composer(draft));bar.Margin=M(18,0,18,18);
            if(draftPlan!=null){
                var options=B("F0F7F3",12,PlanControls(draftPlan,()=>modeLabel.Text=draftPlan.Daily?"每天":"单次"));
                options.Margin=M(18,0,18,6);options.Padding=new Thickness(9);
                card.Children.Add(options);
            }
            bar.BorderBrush=Color("DFEAE5");bar.BorderThickness=new Thickness(1);card.Children.Add(bar);
            var outer=B("FFFFFF",19,card);
            outer.Effect=new DropShadowEffect{BlurRadius=19,ShadowDepth=3,Direction=270,Opacity=.20,Color=Color("193631").Color};
            outer.Margin=new Thickness(12);
            var root=new Grid();
            root.Children.Add(outer);
            Content=root;
            Width=376;root.Measure(new Size(Width,double.PositiveInfinity));
            Height=Math.Ceiling(root.DesiredSize.Height);Place();
            scroll.ScrollToVerticalOffset(offset);
            leaveAfter=DateTime.Now.AddSeconds(1);building=false;
        }
    }
}
