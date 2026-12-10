using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Web.Script.Serialization;

namespace Dora
{
    public class TaskItem
    {
        public string Id { get; set; }
        public string Text { get; set; }
        public int Hour { get; set; }
        public int Minute { get; set; }
        public string Repeat { get; set; }          // once, daily, weekdays, days
        public string Date { get; set; }            // the day, for "once"
        public List<int> Days { get; set; }         // 0 = Sunday, for "days"
        public string Created { get; set; }
        public List<string> Done { get; set; }      // days already ticked off
        public string SnoozeUntil { get; set; }     // set by "later"
        public string SnoozeDay { get; set; }       // which day the snoozed reminder belongs to

        public TaskItem()
        {
            Id = Guid.NewGuid().ToString("N");
            Repeat = "once";
            Days = new List<int>();
            Done = new List<string>();
        }

        public static string Key(DateTime d) { return d.ToString("yyyy-MM-dd"); }

        static DateTime Parse(string s, DateTime fallback)
        {
            DateTime d;
            return DateTime.TryParse(s, System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out d) ? d : fallback;
        }

        public DateTime TimeOn(DateTime day) { return day.Date.AddHours(Hour).AddMinutes(Minute); }
        public bool IsDone(DateTime day) { return Done.Contains(Key(day)); }

        public bool OccursOn(DateTime day)
        {
            if (Repeat == "once") return Date == Key(day);
            if (Parse(Created, DateTime.MinValue).Date > day.Date) return false;
            if (Repeat == "daily") return true;
            if (Repeat == "weekdays") return day.DayOfWeek != DayOfWeek.Saturday && day.DayOfWeek != DayOfWeek.Sunday;
            return Days.Contains((int)day.DayOfWeek);
        }

        /// <summary>Is this task waiting to be delivered right now? Returns the day it belongs to and the time to print.</summary>
        public bool IsDue(DateTime now, out DateTime day, out DateTime shown)
        {
            day = now.Date;
            shown = TimeOn(day);
            if (!string.IsNullOrEmpty(SnoozeUntil))
            {
                DateTime until = Parse(SnoozeUntil, now);
                day = Parse(SnoozeDay, now.Date);
                shown = until;
                return now >= until && !IsDone(day);
            }
            if (Repeat == "once")
            {
                day = Parse(Date, now.Date);
                shown = TimeOn(day);
                return now >= shown && !IsDone(day);
            }
            // A repeating task only counts from the moment it was created.
            return OccursOn(day) && now >= shown && shown >= Parse(Created, DateTime.MinValue) && !IsDone(day);
        }

        public void MarkDone(DateTime day)
        {
            if (!IsDone(day)) Done.Add(Key(day));
            SnoozeUntil = null;
            SnoozeDay = null;
        }

        /// <summary>Ticked off for that day (a one-off task counts whichever day it was done).</summary>
        public bool Finished(DateTime day) { return IsDone(day) || (Repeat == "once" && Done.Count > 0); }

        public void Undo(DateTime day) { if (Repeat == "once") Done.Clear(); else Done.Remove(Key(day)); }

        public void Snooze(DateTime day, DateTime until)
        {
            SnoozeDay = Key(day);
            SnoozeUntil = until.ToString("yyyy-MM-dd HH:mm:ss");
        }
    }

    public class Data
    {
        public List<TaskItem> Tasks { get; set; }
        public bool NotesRight { get; set; }
        public string Look { get; set; }            // hills or village; anything else means not picked yet
        public bool Quiet { get; set; }             // stay away during full-screen apps
        public string LastHello { get; set; }       // the last day Dora said good morning
        public Dictionary<string, int> Focus { get; set; }  // finished focus sessions per day
        public bool OnDuty { get; set; }
        public int BreakMinutes { get; set; }       // 0 = off
        public string BreakText { get; set; }
        public bool Hush { get; set; }              // no bark out loud when Dora arrives

        /// <summary>The break-walk sign's words until changed in options (at most 24 letters, the width of the castle's field).</summary>
        public const string WalkWords = "Walkies! Time to stretch";
        /// <summary>The words before they were written in sentence case: changed to WalkWords when read.</summary>
        public const string OldWalkWords = "walkies! time to stretch";

        public Data()
        {
            Tasks = new List<TaskItem>();
            OnDuty = true;
            BreakMinutes = 45;
            BreakText = WalkWords;
            Look = "";
            Quiet = true;
            Focus = new Dictionary<string, int>();
        }
    }

    public static class Store
    {
        public static readonly string Folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Dora");
        static readonly string FilePath = Path.Combine(Folder, "dora.json");
        public static Data Data = new Data();
        public static event Action Changed;

        /// <summary>Snapshot mode: dora.json is never read or written, and Save() only tells everyone that Data changed.</summary>
        public static bool Sandbox;

        public static void Load()
        {
            if (Sandbox || !File.Exists(FilePath)) return;
            try
            {
                Data = new JavaScriptSerializer().Deserialize<Data>(File.ReadAllText(FilePath)) ?? new Data();
            }
            catch (Exception)
            {
                // Keep the unreadable file so nothing is lost, and start clean.
                File.Copy(FilePath, FilePath + ".broken", true);
                Data = new Data();
            }
            // The break-walk words from before sentence case.
            if (Data.BreakText == Data.OldWalkWords) Data.BreakText = Data.WalkWords;
            // One-off tasks finished over a week ago are dropped.
            string cutoff = TaskItem.Key(DateTime.Today.AddDays(-7));
            Data.Tasks.RemoveAll(delegate(TaskItem t)
            {
                return t.Repeat == "once" && t.Done.Count > 0 && string.CompareOrdinal(t.Done.Max(), cutoff) < 0;
            });
        }

        public static void Save()
        {
            if (Sandbox)
            {
                if (Changed != null) Changed();
                return;
            }
            Directory.CreateDirectory(Folder);
            string tmp = FilePath + ".tmp";
            File.WriteAllText(tmp, new JavaScriptSerializer().Serialize(Data));
            if (File.Exists(FilePath)) File.Replace(tmp, FilePath, null);
            else File.Move(tmp, FilePath);
            if (Changed != null) Changed();
        }

        /// <summary>One paw for every task finished and every focus session completed that day.</summary>
        public static int Paws(DateTime day)
        {
            string key = TaskItem.Key(day);
            int focus;
            Data.Focus.TryGetValue(key, out focus);
            return Data.Tasks.Count(t => t.Done.Contains(key)) + focus;
        }

        /// <summary>Paws earned since Monday: each one is a gold bone (hills) or a flower (village) in the yard.</summary>
        public static int WeekPaws
        {
            get
            {
                int n = 0;
                for (DateTime d = DateTime.Today; ; d = d.AddDays(-1))
                {
                    n += Paws(d);
                    if (d.DayOfWeek == DayOfWeek.Monday) return n;
                }
            }
        }

        public static void AddFocus()
        {
            string key = TaskItem.Key(DateTime.Today);
            int n;
            Data.Focus.TryGetValue(key, out n);
            Data.Focus[key] = n + 1;
            Save();
        }

        public static List<TaskItem> On(DateTime day)
        {
            string today = TaskItem.Key(DateTime.Today);
            return Data.Tasks.Where(delegate(TaskItem t)
            {
                if (t.OccursOn(day)) return true;
                // Unfinished one-off tasks from earlier days stay on today's list.
                return day.Date == DateTime.Today && t.Repeat == "once" && t.Done.Count == 0 && string.CompareOrdinal(t.Date, today) < 0;
            }).OrderBy(t => t.Hour * 60 + t.Minute).ToList();
        }
    }
}
