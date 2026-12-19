using System;
using System.Linq;
using System.IO;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

[assembly: System.Reflection.AssemblyTitle("日常清单")]
[assembly: System.Reflection.AssemblyProduct("DailyPaperList")]
[assembly: System.Reflection.AssemblyVersion("1.1.0.0")]
[assembly: System.Reflection.AssemblyFileVersion("1.1.0.0")]

namespace DailyPaper {
    class Program {
        static string local=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"DailyPaperList");
        static byte[] Render(FrameworkElement el, double scale=1.5) {
            double w=el.Width,h=el.Height;
            el.Measure(new Size(w,h));
            el.Arrange(new Rect(0,0,w,h));el.UpdateLayout();
            var image=new RenderTargetBitmap((int)Math.Ceiling(w*scale),(int)Math.Ceiling(h*scale),96*scale,96*scale,PixelFormats.Pbgra32);
            image.Render(el);
            var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(image));
            using (var stream=new MemoryStream()) {encoder.Save(stream);return stream.ToArray();}
        }
        static void Icon() {
            int[] sizes={16,20,24,32,48,64,128,256};
            var data=sizes.Select(i=>Render(new Art("logo",i),1)).ToList();
            using(var output=new BinaryWriter(File.Create("daily.ico"))) {
                output.Write((ushort)0);output.Write((ushort)1);output.Write((ushort)sizes.Length);
                int offset=6+sizes.Length*16;
                for(int i=0;i<sizes.Length;i++){
                    output.Write((byte)sizes[i]);output.Write((byte)sizes[i]);output.Write((ushort)0);
                    output.Write((ushort)1);output.Write((ushort)32);output.Write(data[i].Length);output.Write(offset);
                    offset+=data[i].Length;
                }
                foreach(var b in data)output.Write(b);
            }
        }
        static void Tests() {
            var folder=Path.Combine(Environment.CurrentDirectory,"checks");Directory.CreateDirectory(folder);
            var db=new Store(Path.Combine(folder,Guid.NewGuid().ToString("N")));
            var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
            var s=new Sheet(db,true);
            s.Opacity=0;s.ShowActivated=false;s.Show();s.UpdateLayout();
            var log=new System.Text.StringBuilder();
            void Check(bool good,string name) {
                if(!good)throw new Exception(name);
                log.AppendLine("PASS  "+name);
            }
            void Preview(string name) {
                var root=(FrameworkElement)s.Content;
                s.UpdateLayout();
                Check(Math.Abs(root.ActualWidth-s.Width)<1 && Math.Abs(root.ActualHeight-s.Height)<1,"window layout "+name+" "+s.Width+"x"+s.Height+" "+root.ActualWidth+"x"+root.ActualHeight);
                root.Width=s.Width;root.Height=s.Height;
                File.WriteAllBytes(Path.Combine(folder,name+".png"),Render(root));
            }
            var now=DateTime.Today;
            s.book.RefreshHour=0;s.RefreshClock(now.AddHours(12));
            var expected=new[]{"沐雪季每日足迹","星海旅行","星订单","浇水","种田",
                               "友邻打招呼+送礼","做菜熟练度","砍树","星空街市"};
            Check(s.book.Items.Select(t=>t.Name).SequenceEqual(expected),"first launch names and order");
            Check(s.book.Items.All(t=>t.Daily && t.Icon!=null && t.Checks.Count==0 &&
                t.Alarm==null && !t.Notified && !t.Important),"only unchecked daily items without reminders");
            var earlyStart=Book.FirstRun(now.AddHours(2));
            Check(earlyStart.Items.All(t=>t.Date==now.AddDays(-1)) &&
                  Book.FirstRun(now.AddHours(6)).Items.All(t=>t.Date==now),"first launch before and after refresh");
            Check(earlyStart.Items.Concat(s.book.Items).Select(t=>t.Id).Distinct().Count()==18,
                  "independent IDs for each installation");
            Check(db.Load().Items.Select(t=>t.Id).SequenceEqual(s.book.Items.Select(t=>t.Id)),
                  "no duplicate defaults on reload");
            var customized=new Store(Path.Combine(db.Dir,"customized"));
            var copy=customized.Load();
            copy.Items.RemoveAt(0);
            copy.Items[0].Edit("自定义日常",true,now,now);
            copy.Add("一次性示例",now,false);
            customized.Save(copy);
            var saved=customized.Load();
            Check(saved.Items.Count==9 && saved.Items[0].Name=="自定义日常" && !saved.Items.Last().Daily &&
                saved.Items.All(t=>t.Name!=expected[0]),"renames, deletions and one-offs persist");
            saved.Items.Clear();
            customized.Save(saved);
            Check(customized.Load().Items.Count==0,"deleting all defaults stays empty");
            var backupOnly=new Store(Path.Combine(db.Dir,"backup-only"));
            File.WriteAllText(backupOnly.FileName+".bak","{\"Items\":[],\"DayOrder\":[]}");
            Check(backupOnly.Load().Items.Count==0,"recover backup instead of seeding");
            s.Save();
            s.RenderSheet();
            var seasons=new Canvas{Width=716,Height=292,Background=Art.Color("F2F7F5")};
            int sceneIndex=0;
            void Garden(string name,int hour,int count) {
                s.RefreshClock(now.AddHours(hour));
                for(int i=0;i<s.book.Items.Count;i++) {
                    if(s.book.Items[i].Done(now)!=(i<count))s.book.Items[i].Toggle(now);
                }
                s.RenderSheet();s.UpdateLayout();
                var scene=(Art)((Canvas)s.header.Child).Children[0];
                Check(Math.Abs(scene.Growth-(double)count/9)<.001 && s.Remaining==9-count,name+" progress");
                var picture=Render(s.header.Child as Canvas,1.5);
                File.WriteAllBytes(Path.Combine(folder,name+".png"),picture);
                if(sceneIndex<4) {
                    var source=new BitmapImage();
                    using(var stream=new MemoryStream(picture)){
                        source.BeginInit();source.CacheOption=BitmapCacheOption.OnLoad;
                        source.StreamSource=stream;source.EndInit();source.Freeze();
                    }
                    var snap=new Image{Source=source,Width=352,Height=140};
                    Canvas.SetLeft(snap,(sceneIndex%2)*364);
                    Canvas.SetTop(snap,(sceneIndex/2)*152);
                    seasons.Children.Add(snap);sceneIndex++;
                }
            }
            Check(Art.AtHour(4)==DayPart.Night && Art.AtHour(5)==DayPart.Dawn && Art.AtHour(9)==DayPart.Day &&
                  Art.AtHour(17)==DayPart.Sunset && Art.AtHour(20)==DayPart.Night,"theme boundaries");
            Garden("dawn",6,0);Garden("day",13,3);Garden("evening",18,6);Garden("night",22,9);
            File.WriteAllBytes(Path.Combine(folder,"day-cycle.png"),Render(seasons));
            s.Toggle(s.book.Items.Last());s.Fold();Preview("one-left");
            s.Open(false);s.Toggle(s.book.Items.Last());
            s.Fold();Preview("zero");s.Open(false);
            s.Go(now.AddDays(1));s.Toggle(s.book.Items[0]);s.Fold();
            Check(s.Remaining==0,"folded badge always counts today");
            s.RefreshClock(now.AddDays(1));Check(s.Remaining==8,"folded midnight refresh");
            s.RefreshClock(now);s.Open(false);
            s.Go(now.AddDays(1));s.Toggle(s.book.Items[0]);s.Go(now);
            var last=s.book.Items.Last();
            s.Toggle(last);
            Check(((Grid)s.Content).Children.Count==1,"no confetti when undoing");
            s.Toggle(last);
            var layer=((Grid)s.Content).Children.OfType<Confetti>().Single();
            Check(!layer.IsHitTestVisible && layer.HasAnimatedProperties,"last item starts noninteractive confetti");
            var pump=new DispatcherFrame();
            var end=new DispatcherTimer{Interval=TimeSpan.FromSeconds(2.4)};
            end.Tick+=(sender,e)=>{end.Stop();pump.Continue=false;};
            end.Start();Dispatcher.PushFrame(pump);
            Check(((Grid)s.Content).Children.Count==1,"confetti cleaned up");
            s.input.Text="草稿";var preserved=s.input;
            s.RefreshClock(now.AddHours(11));
            Check(s.input==preserved && s.input.Text=="草稿","theme change retains draft");
            s.input.Clear();
            Garden("empty-day",12,0);
            Preview("today");
            Check(s.book.Items.Count==9 && s.book.Items.All(t=>t.Icon!=null),"default icons");
            Check(Sheet.IsUtility(s),"excluded from Alt+Tab");
            var legacy=new Store(Path.Combine(db.Dir,"migration"));
            var oldBook=new Book();
            var sample=oldBook.Add("浇花",now,true);
            sample.Id=null;
            sample.Icon=null;
            legacy.Save(oldBook);
            var before=File.ReadAllBytes(legacy.FileName);
            var migrated=legacy.Load();
            var after=legacy.Load();
            Check(migrated.Items.Single().Id==after.Items.Single().Id &&
                !string.IsNullOrEmpty(after.Items.Single().Id) && after.Items.Single().Icon=="water",
                "existing list icon migration");
            Check(File.ReadAllBytes(legacy.FileName+".bak").SequenceEqual(before),"legacy backup intact");
            var firstDaily=s.book.Items[0];
            s.Toggle(firstDaily);
            Check(firstDaily.Done(now)&&!firstDaily.Done(now.AddDays(1)),"independent daily checks");
            s.Go(now.AddDays(1));s.input.Text="买鸡蛋";s.Submit();
            var egg=s.book.Items.Last();
            Check(!egg.Visible(now,now)&&egg.Visible(now.AddDays(1),now),"tomorrow");
            Check(egg.Visible(now.AddDays(2),now.AddDays(2)),"unfinished carry");
            egg.Toggle(now.AddDays(2));Check(!egg.Visible(now.AddDays(3),now.AddDays(3)),"finished one-time");
            egg.Toggle(now.AddDays(2));
            s.Go(now);s.input.Text="完成这周的作业";s.Submit();
            s.Toggle(s.book.Items[1]);
            Preview("personal");
            s.editing=firstDaily;s.RenderSheet();Preview("edit");
            s.Remove(firstDaily);Check(!s.book.Items.Contains(firstDaily),"delete");
            s.Undo();Check(s.book.Items[0]==firstDaily&&firstDaily.Done(now),"undo and order");
            egg.Edit("牛奶和鸡蛋",false,now.AddDays(3),now.AddDays(1));s.Save();
            var again=db.Load();
            Check(again.Items[0].Done(now)&&again.Items[9].Name=="牛奶和鸡蛋"&&again.Items[9].Date==now.AddDays(3),"restart and reschedule");
            egg.SetOptions(true,"09:30");
            s.draftPlan=new Sheet.Plan(now.AddDays(2),false){Important=true,Alarm=true,Time="18:45"};
            s.input.Text="提交课程作业";
            s.RenderSheet();Preview("plan");
            s.Submit();var paper=s.book.Items.Last();
            Check(paper.Alarm=="18:45"&&paper.Important&&paper.Date==now.AddDays(2),"composer date and reminder");
            s.Go(now);Preview("upcoming");
            s.editing=paper;s.Go(paper.Date);s.editing=paper;s.RenderSheet();Preview("single-edit");
            s.Go(now);
            var later=s.book.Add("考试",now.AddDays(8),false);
            later.SetOptions(true,null);
            Check(s.book.Upcoming(now).SequenceEqual(new[]{paper,egg}) && Sheet.Countdown(egg,now)=="3 天后","nearest two stars");
            paper.Toggle(paper.Date);
            Check(s.book.Upcoming(now).SequenceEqual(new[]{egg,later}) && !paper.Due(now.AddDays(8)),"completed skipped");
            Check(!egg.Due(now.AddDays(3).AddHours(9)) && egg.Due(now.AddDays(3).AddHours(9.5)),"minute boundary");
            var past=s.book.Add("提醒测试",now.AddDays(-1),false);
            past.SetOptions(true,"15:30");s.Remind();
            Check(past.Notified && Sheet.IsUtility(s.noticeWindow) && !db.Load().Items.Last().Due(now),"one alert, no Alt+Tab, persisted");
            s.noticeWindow.Close();
            firstDaily.SetOptions(true,"12:00");
            Check(!firstDaily.Important && !firstDaily.Due(now.AddDays(1)),"no daily alert or star");
            Check(!new Sheet.Plan(now,false){Alarm=true,Time="24:63"}.Valid(),"time validation");
            s.book.Reorder(firstDaily,4,now,now);
            Check(db.Load().Items.First().Name==expected[0],"isolated changes");
            s.Save();
            Check(db.Load().ForDay(now.AddDays(1),now).Where(t=>t.Daily).ElementAt(4).Name==expected[0],"daily order survives date and restart");
            var x=s.book.Add("A",now.AddDays(-1),false);
            var y=s.book.Add("B",now.AddDays(-1),false);
            s.book.Reorder(y,0,now,now);s.Save();
            Check(db.Load().ForDay(now,now).First().Name=="B" &&
                 s.book.ForDay(now.AddDays(-1),now).IndexOf(x)<s.book.ForDay(now.AddDays(-1),now).IndexOf(y),"only today's order");
            s.RenderSheet();s.UpdateLayout();
            s.DragPreview(y,5000);
            Check(s.Insertion==s.book.ForDay(now,now).Count(t=>!t.Daily)-1,"drag list boundary");
            s.DragPreview(y,-10);Check(s.Insertion==0,"drag to first");
            s.repeat=true;s.input.Text="整理书桌";s.Submit();
            Check(s.book.Items.Last().Daily,"repeat mode");
            for(int i=0;i<30;i++) s.book.Add("测试事项 "+i,now,false);
            s.RenderSheet();Preview("scroll");
            Check(s.scroll.ScrollableHeight>0,"overflow");
            s.Fold();Preview("tab");Check(s.Width<=20,"narrow edge tab");
            s.Open(false);s.UpdateLayout();Check(s.Width==376 && !s.folded,"reopen");
            s.book.TopEdge=true;s.Fold();Preview("top-tab");
            Check(s.Width==64&&s.Height==19&&Sheet.IsUtility(s),"top edge folded");
            s.Open(false);s.Hide();s.Show();Check(Sheet.IsUtility(s),"restore utility window");
            s.book.Pin=true;s.Save();Check(db.Load().Pin,"pinned setting");
            File.WriteAllText(db.FileName,"broken");Check(db.Load().Items.Count>0,"backup recovery");
            s.Hide();
            var lateDb=new Store(Path.Combine(db.Dir,"night"));
            var eve=new DateTime(2026,12,31);var jan=eve.AddDays(1);
            File.WriteAllText(lateDb.FileName,"{\"Items\":[],\"DayOrder\":[]}");
            s=new Sheet(lateDb,true){Opacity=0};
            Check(s.book.Cutoff==6,"legacy missing hour defaults to six");
            s.Show();s.RefreshClock(eve.AddMinutes(1439));
            var daily=s.book.Add("浇花",eve,true);daily.Toggle(eve);
            var finished=s.book.Add("买鸡蛋",eve,false);finished.Toggle(eve);
            var carried=s.book.Add("交作业",eve.AddDays(-1),false);
            var late=s.book.Add("整理书包",eve,false);
            var early=s.book.Add("凌晨的提醒",jan,false);early.SetOptions(true,"01:00");
            s.book.Reorder(late,0,eve,eve);
            s.draftPlan=new Sheet.Plan(eve,false);
            s.RenderSheet();s.input.Text="未保存的草稿";
            s.RefreshClock(jan);
            Check(s.today==jan && s.BannerDate==jan && s.day==eve && s.cycle==eve && s.input.Text=="未保存的草稿",
                "midnight changes calendar and retains draft and active list");
            Check(s.draftPlan.Date==jan,"unassigned draft follows midnight for new entries");
            s.draftPlan=null;s.input.Clear();
            var nightList=s.book.ForDay(s.day,s.cycle);
            Check(nightList.First()==late && nightList.Contains(finished) && !nightList.Contains(early) &&
                daily.Done(s.day) && s.Remaining==2,"single checks, sort and daily progress retained");
            s.Toggle(late);
            Check(late.Checks.Single()==Todo.Key(eve) && s.Remaining==1,"late check stored on active date");
            Preview("after-midnight");
            Check(!early.Due(jan.AddMinutes(59)) && early.Due(jan.AddHours(1)) &&
                Sheet.Countdown(early,s.cycle)=="明天","real reminder time and checklist countdown");
            s.RefreshClock(jan.AddHours(2));
            s.input.Text="睡醒后买鸡蛋";s.Submit();
            var eggs=s.book.Items.Last();
            Check(!eggs.Daily && s.day==jan && eggs.Date==jan && lateDb.Load().Items.Last().Date==jan &&
                !eggs.Visible(eve,eve) && daily.Done(eve),"02:00 quick add lands on wake-up date, saved");
            Preview("night-tomorrow");
            Check(s.book.ForDay(s.day,s.cycle).Contains(early) && !daily.Done(s.day) && s.Remaining==1,
                "calendar access before refresh independent of active count");
            s.Go(eve);s.Fold();s.RefreshClock(jan.AddHours(6).AddTicks(-1));
            Check(s.Remaining==1 && s.day==eve,"last moment before six");
            s.RefreshClock(jan.AddHours(6));
            var morning=s.book.ForDay(s.day,s.cycle);
            Check(s.day==jan && s.Remaining==4 && !morning.Contains(late) && !morning.Contains(finished) &&
                morning.Contains(carried) && morning.Contains(early) && !daily.Done(s.day),"folded six o'clock rollover");
            s.Open(false);
            Check(morning.Count(t=>t==eggs)==1 && eggs.Date==s.day && !eggs.Done(s.day),"06:00 eggs appear once, due today");
            Preview("wake-up");
            var picker=s.HourPicker(h=>s.SetHour(h,jan.AddHours(6)),()=>{});
            picker.Measure(new Size(330,double.PositiveInfinity));picker.Height=Math.Ceiling(picker.DesiredSize.Height);
            File.WriteAllBytes(Path.Combine(folder,"refresh.png"),Render(picker));
            var buttons=((System.Windows.Controls.Primitives.UniformGrid)((StackPanel)picker.Child).Children[2]).Children;
            Check(buttons.Count==24,"24 hour picker choices");
            void Pick(int h)=>((Button)buttons[h]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Pick(7);
            Check(lateDb.Load().Cutoff==7 && s.day==eve && daily.Done(s.day) && s.Remaining==1,"seven restored previous progress");
            Pick(0);
            Check(lateDb.Load().Cutoff==0 && s.day==jan && daily.Done(eve) && finished.Done(eve),"explicit midnight persisted, no history deletion");
            s.SetHour(7,jan.AddHours(2));
            s.editing=finished;s.RenderSheet();s.editorName.Text="改名中";
            s.RefreshClock(jan.AddHours(7));
            Check(s.day==jan && s.editorName.Text=="改名中" && s.Remaining==4 &&
                ((Art)((Canvas)s.header.Child).Children[0]).Growth==0,"retain editor at seven without counting archived task");
            s.editing=null;s.RenderSheet();
            s.RefreshClock(jan.AddDays(3).AddHours(9));
            Check(s.day==jan.AddDays(3) && s.Remaining==4,"multi-day resume");
            s.Go(s.cycle);s.draftPlan=new Sheet.Plan(s.day.AddDays(4),false){DateChosen=true};
            s.RefreshClock(s.day.AddDays(1).AddHours(2));
            s.input.Text="指定日期";s.Submit();
            Check(s.book.Items.Last().Date==jan.AddDays(7),"explicit date preserved across midnight");
            s.Hide();
            File.WriteAllText(Path.Combine(folder,"results.txt"),log.ToString());
        }
        [STAThread] static int Main(string[] args) {
            try {
                if(args.Contains("--icon")) { Icon();return 0; }
                if(args.Contains("--test")) { Tests();return 0; }
                bool first;
                using(var signal=new EventWaitHandle(false,EventResetMode.AutoReset,@"Local\DailyPaperList.Open.1",out first)) {
                    if(!first){signal.Set();return 0;}
                    var app=new Application { ShutdownMode=ShutdownMode.OnExplicitShutdown };
                    var sheet=new Sheet(new Store(local));
                    var listener=ThreadPool.RegisterWaitForSingleObject(signal,(state,timeout)=>{
                        app.Dispatcher.BeginInvoke(new Action(()=>sheet.Open(true)));
                    },null,Timeout.Infinite,false);
                    app.SessionEnding+=(s,e)=>sheet.exiting=true;
                    app.Exit+=(s,e)=>sheet.DisposeTray();
                    sheet.Show();
                    try {return app.Run();}
                    finally {listener.Unregister(null);sheet.DisposeTray();}
                }
            } catch(Exception e) {
                if(args.Length>0)File.WriteAllText("failure.txt",e.ToString());
                else MessageBox.Show("清单无法启动。\n"+e.Message,"日常清单");
                return 1;
            }
        }
    }
}
