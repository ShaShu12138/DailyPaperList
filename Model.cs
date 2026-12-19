using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.Serialization.Json;

namespace DailyPaper {
    public class Todo {
        public string Name, Icon, Start;
        public string Id=Guid.NewGuid().ToString("N"), Alarm;
        public bool Important, Notified;
        public bool Daily;
        public static string MatchIcon(string name) {
            if(name.Contains("足迹"))return "prints";
            if(name.Contains("送礼")||name.Contains("打招呼"))return "gift";
            if(name.Contains("旅行"))return "planet";
            if(name.Contains("做菜"))return "pot";
            if(name.Contains("街市"))return "shop";
            if(name.Contains("订单"))return "mail";
            if(name.Contains("砍树"))return "tree";
            if(name.Contains("浇水")||name.Contains("浇花"))return "water";
            if(name.Contains("种田"))return "sprout";
            if(name.Contains("钓鱼"))return "fish";
            return null;
        }
        public DateTime? AlertAt {
            get {
                if(Daily || Alarm==null || !DateTime.TryParseExact(Alarm,"HH:mm",CultureInfo.InvariantCulture,
                          DateTimeStyles.None,out DateTime parsed))return null;
                return Date+parsed.TimeOfDay;
            }
        }
        public bool Due(DateTime now) => !Notified && Checks.Count==0 && AlertAt<=now;
        public void SetOptions(bool important,string alarm) {
            Important=!Daily && important;
            if(Alarm!=alarm) Notified=false;
            Alarm=Daily?null:alarm;
        }
        public List<string> Checks = new List<string>();
        public static string Key(DateTime date) => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        public DateTime Date => DateTime.ParseExact(Start, "yyyy-MM-dd", CultureInfo.InvariantCulture);
        public bool Done(DateTime day) => Daily ? Checks.Contains(Key(day)) : Checks.Count > 0;
        public void Toggle(DateTime day) {
            if (Daily) { if (!Checks.Remove(Key(day))) Checks.Add(Key(day)); }
            else if (Done(day)) Checks.Clear();
            else Checks.Add(Key(day));
        }
        public bool Visible(DateTime day, DateTime today) {
            if (Daily) return Date <= day.Date;
            if (Date == day.Date) return true;
            return Date < day.Date && (Checks.Contains(Key(day)) || (day.Date == today.Date && Checks.Count == 0));
        }
        public void Edit(string name, bool daily, DateTime date, DateTime viewing) {
            bool done = Done(viewing);
            if (Daily != daily || (!Daily && date.Date != Date)) {
                Notified=false;
                Checks.Clear();
                if (done && date.Date == viewing.Date) Checks.Add(Key(date));
            }
            Name = name.Trim();
            Icon = MatchIcon(Name);
            Daily = daily;
            if(daily)SetOptions(false,null);
            Start = Key(date);
        }
    }

    public class Book {
        public int? RefreshHour;
        // Missing in older files. Zero is an explicit midnight refresh.
        internal int Cutoff => RefreshHour>=0 && RefreshHour<24 ? RefreshHour.Value : 6;
        internal DateTime CycleDate(DateTime now) => now.Hour<Cutoff ? now.Date.AddDays(-1) : now.Date;
        public List<Todo> Items = new List<Todo>();
        public bool Pin, LeftSide;
        public bool TopEdge, HideImportant;
        public Dictionary<string,List<string>> DayOrder = new Dictionary<string,List<string>>();
        public bool Upgrade() {
            bool changed=false;
            if(DayOrder==null){DayOrder=new Dictionary<string,List<string>>();changed=true;}
            foreach(var t in Items) {
                if(string.IsNullOrEmpty(t.Id)){t.Id=Guid.NewGuid().ToString("N");changed=true;}
                var art=Todo.MatchIcon(t.Name);
                if(t.Icon==null && art!=null){t.Icon=art;changed=true;}
            }
            return changed;
        }
        public List<Todo> Upcoming(DateTime now) => Items.Where(t=>!t.Daily && t.Important &&
            t.Checks.Count==0 && t.Date>=now.Date).OrderBy(t=>t.Date).ThenBy(t=>t.Alarm??"99:99").Take(2).ToList();
        public List<Todo> ForDay(DateTime day,DateTime today) {
            var group=Items.Where(t=>t.Visible(day,today)).ToList();
            if(!DayOrder.TryGetValue(Todo.Key(day),out var order))return group;
            return group.OrderBy(t=>{
                int n=t.Daily?-1:order.IndexOf(t.Id);
                return n>=0?n:int.MaxValue;
            }).ToList();
        }
        public void Reorder(Todo item,int to,DateTime day,DateTime today) {
            var group=ForDay(day,today).Where(t=>t.Daily==item.Daily).ToList();
            if(!group.Remove(item))return;
            group.Insert(Math.Min(Math.Max(0,to),group.Count),item);
            if(!item.Daily) {
                DayOrder[Todo.Key(day)]=group.Select(t=>t.Id).ToList();
            } else {
                var indices=Items.Select((t,i)=>new {t,i}).Where(x=>group.Contains(x.t)).Select(x=>x.i).ToList();
                for(int i=0;i<group.Count;i++)Items[indices[i]]=group[i];
            }
        }
        // Create fresh IDs and empty check histories, only for a new store.
        public static Book FirstRun(DateTime now) {
            var book = new Book();
            var start = book.CycleDate(now);
            foreach (var name in new[] {
                "沐雪季每日足迹", "星海旅行", "星订单", "浇水", "种田",
                "友邻打招呼+送礼", "做菜熟练度", "砍树", "星空街市"
            }) book.Add(name, start, true);
            return book;
        }

        public double Y = -1, X = -1;
        public string Display;
        public Todo Add(string name, DateTime day, bool daily, string icon = null) {
            if (string.IsNullOrWhiteSpace(name)) return null;
            var item = new Todo {Name=name.Trim(), Start=Todo.Key(day), Daily=daily, Icon=icon??Todo.MatchIcon(name)};
            Items.Add(item);
            return item;
        }
    }

    public class Store {
        public readonly string Dir, FileName;
        readonly DataContractJsonSerializer json = new DataContractJsonSerializer(typeof(Book));
        public Store(string dir) {
            Dir = dir;
            Directory.CreateDirectory(dir);
            FileName = Path.Combine(dir, "checklist.json");
        }
        Book Read(string path) {
            using (var f = File.OpenRead(path)) {
                var b = (Book)json.ReadObject(f);
                if (b?.Items == null || b.Items.Any(i => i == null || string.IsNullOrWhiteSpace(i.Name) ||
                    i.Checks == null || string.IsNullOrEmpty(i.Start) || i.Date.Year < 1))
                    throw new InvalidDataException("清单内容不完整");
                return b;
            }
        }
        public Book Load() {
            if (!File.Exists(FileName) && !File.Exists(FileName+".bak")) {
                var b = Book.FirstRun(DateTime.Now);
                Save(b);
                return b;
            }
            Book current;
            try { current=Read(FileName); }
            catch {
                var good = Read(FileName+".bak");
                if (File.Exists(FileName)) File.Move(FileName,FileName+"."+DateTime.Now.Ticks+".damaged");
                good.Upgrade();Save(good);
                return good;
            }
            if(current.Upgrade()) Save(current);
            return current;
        }
        public void Save(Book book) {
            string temp = FileName+".new";
            using (var stream = new FileStream(temp,FileMode.Create,FileAccess.Write,FileShare.None)) {
                json.WriteObject(stream, book);
                stream.Flush(true);
            }
            if (File.Exists(FileName)) File.Replace(temp,FileName,FileName+".bak");
            else File.Move(temp,FileName);
        }
    }
}
