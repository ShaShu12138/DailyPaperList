using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using static DailyPaper.Art;

namespace DailyPaper {
    partial class Sheet {
        [DllImport("user32.dll", EntryPoint="GetWindowLongW")] static extern int GetStyle(IntPtr hwnd,int field);
        [DllImport("user32.dll", EntryPoint="SetWindowLongW")] static extern int SetStyle(IntPtr hwnd,int field,int value);
        const int ExtStyle=-20, ToolWindow=0x80, AppWindow=0x40000, NoActivate=0x08000000;
        internal static bool IsUtility(Window w) =>
            (GetStyle(new WindowInteropHelper(w).Handle,ExtStyle)&(ToolWindow|AppWindow))==ToolWindow;
        static void UtilityWindow(Window w,bool passive=false) {
            void Set() {
                var h=new WindowInteropHelper(w).Handle;
                if(h==IntPtr.Zero)return;
                var bits=GetStyle(h,ExtStyle);
                var next=(bits & ~AppWindow)|ToolWindow|(passive?NoActivate:0);
                if(bits!=next)SetStyle(h,ExtStyle,next);
            }
            w.SourceInitialized+=(s,e)=>Set();
            w.IsVisibleChanged+=(s,e)=>{if(w.IsVisible)Set();};
        }

        internal class Plan {
            public bool Daily, Important, Alarm, DateChosen;
            public DateTime Date;
            public string Time;
            public Plan(DateTime date,bool daily,Todo item=null) {
                Date=date;Daily=daily;Important=item?.Important??false;
                Alarm=item?.Alarm!=null;
                Time=item?.Alarm??(date>DateTime.Today?"09:00":DateTime.Now.AddHours(1).ToString("HH:mm"));
            }
            public bool Valid() {
                if(Daily || !Alarm)return true;
                if(!DateTime.TryParseExact(Time.Trim().Replace('：',':'),new[]{"H:mm","HH:mm","HHmm"},
                      CultureInfo.InvariantCulture,DateTimeStyles.None,out var time))return false;
                Time=time.ToString("HH:mm",CultureInfo.InvariantCulture);
                return true;
            }
            public void Apply(Todo item) => item.SetOptions(Important,Alarm?Time:null);
        }
        internal Plan draftPlan;
        TextBlock modeLabel;
        bool peek;
        bool ShowUpcoming => peek || (!book.HideImportant && book.Upcoming(cycle).Any());
        bool ValidPlan(Plan plan) {
            if(plan.Valid())return true;
            MessageBox.Show(this,"请输入 24 小时制时间，例如 18:30。","提醒时间");
            return false;
        }
        FrameworkElement PlanControls(Plan plan,Action changed) {
            var panel=new StackPanel();
            void Rebuild() {
                panel.Children.Clear();
                Button Chip(string text,bool on,Action action,double w,string icon=null,bool warm=false) {
                    string fg=on?(warm?"9D6124":green):muted;
                    var label=T(text,12,fg,on);
                    var view=icon==null?H(label):H(new Art(icon,15,fg){Margin=M(0,0,4)},label);
                    return Btn(view,()=>{action();changed();Rebuild();},text,w,30,
                        on?(warm?"FFE6B7":"D1EBDF"):"FFFFFF",warm?"FFEBC6":"E1F3E9",8);
                }
                void Change(bool daily) {
                    if(daily==plan.Daily)return;
                    plan.Daily=daily;
                    if(!plan.DateChosen)plan.Date=plan==draftPlan?NewItemDate:day;
                }
                var once=Chip("单次",!plan.Daily,()=>Change(false),57);
                var repeatBtn=Chip("每天",plan.Daily,()=>Change(true),57);
                repeatBtn.Margin=M(5,0,10,0);
                Button cal=null;
                var caption=T(plan.Date.ToString("yyyy / M / d"),12);
                cal=Btn(H(new Art("calendar",15,green){Margin=M(0,0,6)},caption,new Art("drop",13){Margin=M(7,0,0,0)}),
                    ()=>CalendarFor(cal,plan.Date,date=>{plan.Date=date;plan.DateChosen=true;Rebuild();}),
                    plan.Daily?"从哪天开始重复":"选择日期",152,30,"FFFFFF");
                panel.Children.Add(H(once,repeatBtn,cal));
                if(plan.Daily)return;
                var star=Chip("重要",plan.Important,()=>plan.Important=!plan.Important,76,"star",true);
                var bell=Chip("提醒",plan.Alarm,()=>plan.Alarm=!plan.Alarm,76,"bell");
                bell.Margin=M(7,0,7,0);
                var time=Entry(plan.Time);
                time.FontSize=13;time.Width=64;time.Height=30;time.MaxLength=5;time.TextAlignment=TextAlignment.Center;
                time.ToolTip="24 小时制，如 14:30";time.TextChanged+=(s,e)=>plan.Time=time.Text;
                time.GotKeyboardFocus+=(s,e)=>Dispatcher.BeginInvoke(new Action(()=>time.SelectAll()));
                time.KeyDown+=(s,e)=>{if(e.Key==Key.Enter){e.Handled=true;if(ValidPlan(plan))time.Text=plan.Time;}};
                var clock=B("FFFFFF",8,time);
                var second=H(star,bell);
                if(plan.Alarm) {
                    second.Children.Add(clock);
                    var local=T("本地",11,muted);local.Margin=M(7);second.Children.Add(local);
                } else second.Children.Add(T("可选提醒时间",11,muted));
                second.Margin=M(0,7,0,0);panel.Children.Add(second);
            }
            Rebuild();return panel;
        }
        void ToggleUpcoming() {
            if(book.Upcoming(cycle).Any()) {book.HideImportant=ShowUpcoming;peek=false;Save();}
            else peek=!peek;
            RenderSheet();
        }
        internal static string Countdown(Todo t,DateTime day) {
            int n=(t.Date-day.Date).Days;
            return n==0?"今天":n==1?"明天":n+" 天后";
        }
        FrameworkElement UpcomingPanel() {
            var stack=new StackPanel();
            foreach(var t in book.Upcoming(cycle)) {
                string delta=Countdown(t,cycle);
                var when=T(delta,12,"9D6322",true);when.Width=59;
                var name=T(t.Name,13,ink,true);name.Width=145;
                var date=T(t.Date.ToString("M/d")+(t.Alarm!=null?"  "+t.Alarm:""),11,"906A40");
                date.Width=82;date.TextAlignment=TextAlignment.Right;
                stack.Children.Add(Btn(H(when,name,date),()=>Go(t.Date),t.Name+" · 查看当天安排",298,29,"00FFFFFF","FFEABB"));
            }
            if(stack.Children.Count==0) {
                var label=T("在「单次」中点亮星标，查看最近两件重要事项",12,"906A40");
                label.Margin=M(5,6,0,6);stack.Children.Add(label);
            }
            var block=B("FFF6E5",11,stack);block.Padding=M(8,4,8,4);block.Margin=M(18,0,18,6);return block;
        }

        DateTime alarmPoll;
        internal Window noticeWindow;
        internal void Remind() {
            var now=DateTime.Now;
            if(now<alarmPoll && (alarmPoll-now).TotalSeconds<3)return;
            alarmPoll=now.AddSeconds(1);
            var due=book.Items.Where(t=>t.Due(now)).OrderBy(t=>t.AlertAt).ToList();
            if(due.Count==0)return;
            var first=due[0];
            var box=new StackPanel();
            var toast=new Window { AllowsTransparency=true,WindowStyle=WindowStyle.None,ResizeMode=ResizeMode.NoResize,
                ShowInTaskbar=false,ShowActivated=false,Topmost=true,Background=Brushes.Transparent,FontFamily=FontFamily,
                Width=318,SizeToContent=SizeToContent.Height,WindowStartupLocation=WindowStartupLocation.Manual };
            UtilityWindow(toast,true);
            var header=T("日常清单  ·  到点提醒",13,green,true);header.Width=232;
            var close=Btn(new Art("close",16),()=>toast.Close(),"关闭提醒",26,26);
            box.Children.Add(H(new Art("bell",17,green){Margin=M(0,0,7)},header,close));
            foreach(var item in due.Take(3)) {
                var desc=T(item.Name,15,ink,true);desc.Width=202;
                var when=T(item.Alarm,12,green);
                box.Children.Add(Btn(H(desc,when),()=>{
                    toast.Close();if(editing==null&&!Busy())Go(item.Date);Open(true);
                },item.Name+" · 打开清单",276,35,"F1F8F3"));
            }
            if(due.Count>3)box.Children.Add(T("另有 "+(due.Count-3)+" 项提醒，请打开清单查看",12,muted));
            var frame=B("FFFFFF",16,box);frame.Padding=new Thickness(13);frame.BorderBrush=Color("CCE6DC");frame.BorderThickness=new Thickness(1);
            toast.Content=frame;
            var area=Work();toast.Left=area.Right-toast.Width-15;toast.Top=area.Bottom-60-35*Math.Min(3,due.Count)-(due.Count>3?22:0)-16;
            var ttl=new DispatcherTimer{Interval=TimeSpan.FromSeconds(18)};
            ttl.Tick+=(s,e)=>{if(!toast.IsMouseOver)toast.Close();};
            toast.Closed+=(s,e)=>{ttl.Stop();if(noticeWindow==toast)noticeWindow=null;};
            if(testing)toast.Opacity=0;
            noticeWindow?.Close();noticeWindow=toast;toast.Show();ttl.Start();
            foreach(var item in due)item.Notified=true;
            Save();
        }

        readonly List<KeyValuePair<Todo,Border>> rows=new List<KeyValuePair<Todo,Border>>();
        Border grab;
        Todo moving;
        Point startDrag;
        bool moved;
        int insertion;
        void BindDrag(Border row,Todo t) {
            rows.Add(new KeyValuePair<Todo,Border>(t,row));
            row.Cursor=Cursors.SizeNS;
            row.MouseLeftButtonDown+=(s,e)=>{
                if(editing!=null || grab!=null || e.Handled)return;
                if(!row.CaptureMouse())return;
                startDrag=e.GetPosition(scroll);grab=row;moving=t;moved=false;e.Handled=true;
            };
            row.MouseMove+=(s,e)=>{
                if(grab!=row)return;
                if(e.LeftButton!=MouseButtonState.Pressed){EndDrag(false);return;}
                var p=e.GetPosition(scroll);
                if(!moved && Math.Abs(p.Y-startDrag.Y)<SystemParameters.MinimumVerticalDragDistance)return;
                moved=true;grab.Opacity=.5;MarkPosition(p.Y);
            };
            row.LostMouseCapture+=(s,e)=>{if(grab==row)EndDrag(false);};
            row.MouseLeftButtonUp+=(s,e)=>{if(grab==row){EndDrag(true);e.Handled=true;}};
        }
        void ScrollDrag() {
            if(!moved)return;
            var p=Mouse.GetPosition(scroll);
            if(p.Y<24) scroll.ScrollToVerticalOffset(scroll.VerticalOffset-22);
            else if(p.Y>scroll.ActualHeight-24)scroll.ScrollToVerticalOffset(scroll.VerticalOffset+22);
            else return;
            scroll.UpdateLayout();MarkPosition(p.Y);
        }
        internal void DragPreview(Todo t,double y) {
            moving=t;MarkPosition(y);
        }
        internal int Insertion => insertion;
        void MarkPosition(double y) {
            var group=rows.Where(x=>x.Key.Daily==moving.Daily && x.Key!=moving).Select(x=>x.Value).ToList();
            insertion=0;
            foreach(var b in group) {
                b.BorderBrush=null;
                if(y>b.TranslatePoint(new Point(0,b.ActualHeight/2),scroll).Y)insertion++;
            }
            if(group.Count==0)return;
            var mark=group[Math.Min(insertion,group.Count-1)];
            mark.BorderBrush=Color(green);
            mark.BorderThickness=insertion<group.Count?M(0,2):M(0,0,0,2);
        }
        void EndDrag(bool drop) {
            var row=grab;grab=null;
            if(row==null)return;
            row.ReleaseMouseCapture();row.Opacity=1;
            if(moved) {
                if(drop){book.Reorder(moving,insertion,day,cycle);Save();}
                RenderSheet();
            }
            moved=false;moving=null;
        }
    }
}
