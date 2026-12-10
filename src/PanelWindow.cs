using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace Dora
{
    /// <summary>A pick-one setting shown as a cycler, "label  ◀ value ▶": the arrows step through the values and wrap round.</summary>
    public class Choice
    {
        public string Label; public string[] Values; public int Index; public Action<int> Set;
        public string Text { get { return Values[Index]; } }
        public void Step(int by) { Set(((Index + by) % Values.Length + Values.Length) % Values.Length); }
    }

    /// <summary>Draws the panel in one look: the hills castle or the village quest board. The panel window keeps the state and the logic.</summary>
    public interface ILookPanel
    {
        /// <summary>The whole panel for p.Current, at its natural size, see-through outside its shape.</summary>
        FrameworkElement Build(PanelWindow p);
        /// <summary>The opening animation as a pure function of t (0..1); 1 is finished, the normal state.</summary>
        void Intro(FrameworkElement built, double t);
        double IntroSeconds { get; }
        /// <summary>
        /// The part (in app\looks\) that fills the gap under the built panel when it stands clear of an auto-hiding taskbar,
        /// tiled down from its top; null leaves the gap see-through (a game window floats, it does not stand on the ground).
        /// </summary>
        string Footing(FrameworkElement built);
    }

    /// <summary>
    /// The panel that opens from Dora's face in the tray. It stands on the taskbar at the right of the screen.
    /// This class holds the pages, the tasks and the settings; a look builder (CastlePanel, BoardPanel) draws them.
    /// </summary>
    public class PanelWindow : Window
    {
        public enum Page { List, Focus, Settings }
        /// <summary>The room Dora's pop-ups leave for the panel at the right of the screen.</summary>
        public const double Wide = 226;
        // The yard picture.
        const double Inner = 196, YardH = 64;
        static readonly string[] DayNames = { "Sun", "Mon", "Tue", "Wed", "Thu", "Fri", "Sat" };
        static readonly int[] DayOrder = { 1, 2, 3, 4, 5, 6, 0 };
        // The repeat cycler: the first three are kinds of repeat, the rest fixed days of the week.
        static readonly string[] RepeatLabels = { "Just once", "Every day", "Weekdays", "Weekends", "Every Mon", "Every Tue", "Every Wed", "Every Thu", "Every Fri", "Every Sat", "Every Sun" };
        static readonly string[] Lengths = { "15 min", "25 min", "45 min" };
        static readonly int[] LengthMinutes = { 15, 25, 45 };
        static readonly string[] Breaks = { "30 min", "45 min", "60 min", "90 min", "Never" };
        static readonly int[] BreakMinutes = { 30, 45, 60, 90, 0 };

        /// <summary>"walk now" was clicked.</summary>
        public event Action WalkAsked;
        public event Action QuitApp;
        public DateTime HiddenAt = DateTime.MinValue;
        public static bool QuickKeyWorks;

        readonly Image walker = Sprites.Make(Sprites.Walk[0]);
        readonly DispatcherTimer timer = new DispatcherTimer();
        readonly TextBox input = new TextBox();
        readonly TextBox breakInput = new TextBox();
        readonly List<FrameworkElement> bones = new List<FrameworkElement>();     // the gold bones bobbing in the hills sky
        readonly List<Action> ticks = new List<Action>();
        readonly CastlePanel castle = new CastlePanel();
        readonly BoardPanel board = new BoardPanel();
        readonly System.Diagnostics.Stopwatch introClock = new System.Diagnostics.Stopwatch();
        ILookPanel look;
        FrameworkElement built;
        bool introOn;
        Page page = Page.List;
        int ahead;                  // which day the list shows, counted from today
        int when;                   // which quick time is chosen
        int repeat;                 // which repeat is chosen (RepeatLabels)
        double walkX = 8;
        string shownClock;

        public PanelWindow()
        {
            Title = "Dora";
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            Topmost = true;
            ShowInTaskbar = false;
            ResizeMode = ResizeMode.NoResize;
            SizeToContent = SizeToContent.WidthAndHeight;
            Px.Crisp(this);
            UseLayoutRounding = true;
            StyleBox(input, 120);
            StyleBox(breakInput, 24);
            input.KeyDown += delegate(object s, KeyEventArgs e) { if (e.Key == Key.Enter) Add(); };
            breakInput.KeyDown += delegate(object s, KeyEventArgs e) { if (e.Key == Key.Enter) SaveBreakText(); };
            breakInput.LostFocus += delegate { SaveBreakText(); };
            KeyDown += delegate(object s, KeyEventArgs e) { if (e.Key == Key.Escape) Tuck(); };
            DispatcherTimer closing = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(180) };
            // Wait until the click that took focus away has finished; hiding in the middle of it would swallow it.
            closing.Tick += delegate { closing.Stop(); if (!IsActive) Tuck(); };
            Deactivated += delegate { closing.Start(); };
            SizeChanged += delegate { if (IsVisible) Place(); };
            Store.Changed += delegate { if (IsVisible) Rebuild(); };
            timer.Interval = TimeSpan.FromMilliseconds(160);
            int step = 0;
            bool wasFocusing = false;
            timer.Tick += delegate
            {
                if (Store.Data.OnDuty)
                {
                    Sprites.Set(walker, Sprites.Walk[step % 4]);
                    walkX = walkX > Inner ? -44 : walkX + 2;
                    Canvas.SetLeft(walker, Px.S(walkX));
                }
                step++;
                // Each bone bobs a pixel up and down, a little out of step with its neighbours.
                for (int i = 0; i < bones.Count; i++) Canvas.SetTop(bones[i], Px.S(BoneY(i) + (step / 4 + i) % 2));
                if (page == Page.Focus && wasFocusing && !FocusTimer.On) Rebuild();
                else if (ticks.Count > 0) foreach (Action a in ticks.ToArray()) a();
                // A look that left nothing to tick still gets its countdown kept up to date.
                else if (page == Page.Focus && FocusTimer.On && FocusClock != shownClock) Rebuild();
                wasFocusing = FocusTimer.On;
            };
        }

        void StyleBox(TextBox b, int max)
        {
            b.BorderThickness = new Thickness(0);
            b.Background = Brushes.Transparent;
            b.FontFamily = Px.Font;
            b.FontSize = Px.S(10);
            b.MaxLength = max;
            b.Padding = new Thickness(0);
            b.VerticalAlignment = VerticalAlignment.Center;
            b.FocusVisualStyle = null;
            b.ContextMenu = null;
        }

        public void Open()
        {
            page = Page.List;
            ahead = 0;
            when = 0;
            Rebuild();
            // The opening animation starts at once, so the full panel never flashes up first.
            StartIntro();
            Show();
            Place();
            Activate();
            timer.Start();
        }

        /// <summary>Opened from the keyboard: ready to type straight away.</summary>
        public void OpenToType()
        {
            Open();
            FocusLater(input);
        }

        public void Tuck()
        {
            if (!IsVisible) return;
            SaveBreakText();
            StopIntro(true);
            timer.Stop();
            HiddenAt = DateTime.Now;
            Hide();
        }

        /// <summary>
        /// Stands the panel on the taskbar at the right of the screen, 12 art pixels in from the edge.
        /// With an auto-hiding taskbar the window also holds the footing under the look's panel, so it reaches the screen bottom.
        /// </summary>
        void Place()
        {
            Rect work = Native.WorkArea;
            Left = work.Right - ActualWidth - Px.S(12);
            Top = work.Bottom - ActualHeight;
        }

        /// <summary>
        /// With an auto-hiding taskbar the work area is the whole screen, and the taskbar pops up over its bottom 48 WPF units.
        /// The look's panel then stands a little up from the screen bottom on its footing: one 8-pixel course of the footing
        /// picture (a row of foundation stones, a band of earth). The user found a footing tall enough to clear the whole
        /// taskbar far too big, so the taskbar covers the panel's bottom edge while it is popped up. 0 when the taskbar always shows.
        /// </summary>
        public static int LiftArt
        {
            get
            {
                System.Windows.Forms.Screen s = System.Windows.Forms.Screen.PrimaryScreen;
                bool hides = ForceLift.HasValue ? ForceLift.Value : s.WorkingArea.Bottom == s.Bounds.Bottom;
                return hides ? 8 : 0;
            }
        }

        /// <summary>The same lift in WPF units.</summary>
        static double Lift { get { return Px.S(LiftArt); } }

        /// <summary>Snapshots only: true stands the panel up on its footing as if the taskbar auto-hid, false as if it always showed (null: the real screen).</summary>
        internal static bool? ForceLift;

        /// <summary>
        /// The tallest the whole panel may be, in art pixels: the screen above the taskbar (above the lift, if the taskbar auto-hides), less 10 art pixels of air.
        /// A look's panel must never be taller than this; lists that would make it taller scroll instead.
        /// </summary>
        public double MaxContentHeight
        {
            get
            {
                if (ShortScreen > 0) return ShortScreen;
                return Math.Max(120, Math.Floor((Native.WorkArea.Height - Lift) / Px.U) - 10);
            }
        }

        /// <summary>Snapshots only: pretend the screen allows just this many art pixels (0: use the real screen).</summary>
        internal static double ShortScreen;

        // ---- pages and drawing ----

        public Page Current { get { return page; } }

        /// <summary>Switches page and redraws (no opening animation). It does not put the window on screen; Open() does.</summary>
        public void Show(Page p)
        {
            page = p;
            Rebuild();
        }

        /// <summary>Redraws the whole panel in the current look.</summary>
        public void Rebuild()
        {
            bool typing = input.IsKeyboardFocused, typingBreak = breakInput.IsKeyboardFocused;
            StopIntro(false);
            ticks.Clear();
            // The text boxes and Dora live on between redraws; take them out of the old drawing first.
            Detach(input);
            Detach(breakInput);
            Detach(walker);
            if (!typingBreak) breakInput.Text = Store.Data.BreakText;
            shownClock = FocusClock;
            look = Theme.Now.Village ? (ILookPanel)board : castle;
            FrameworkElement b;
            try { b = look.Build(this); }
            catch (Exception e)
            {
                // A look that fails to draw shows what went wrong instead of taking Dora down.
                TextBlock oops = Px.Text("the panel could not be drawn:\n" + e.Message, Brushes.White);
                oops.TextWrapping = TextWrapping.Wrap;
                oops.Width = Px.S(220);
                b = new Border { Background = Brushes.Black, Padding = Px.T(6, 6, 6, 6), Child = oops };
            }
            built = b;
            Content = Stand(b);
            if (typing && page == Page.List) FocusLater(input);
            if (typingBreak && page == Page.Settings) FocusLater(breakInput);
        }

        /// <summary>
        /// The look's panel as the window shows it. When the panel is lifted clear of an auto-hiding taskbar, it stands on the look's
        /// footing (the castle's foundation, the garden's earth bank): the part tiled down from its top, as wide as the panel,
        /// cropped to the lift, in whole art pixels and never in the way of a click. The panel itself is unchanged, so the opening animation still works on it.
        /// </summary>
        FrameworkElement Stand(FrameworkElement b)
        {
            int lift = LiftArt;
            if (lift <= 0) return b;
            string part = null;
            try { part = look.Footing(b); }
            catch (Exception) { }
            double wide = b.Width;
            if (double.IsNaN(wide))
            {
                b.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                wide = b.DesiredSize.Width;
            }
            int w = Math.Max(1, (int)Math.Round(wide / Px.U));
            FrameworkElement foot = part != null ? Looks.Tile(part, w, lift) : new Border { Width = Px.S(w), Height = Px.S(lift) };
            foot.IsHitTestVisible = false;
            foot.SnapsToDevicePixels = true;
            foot.HorizontalAlignment = HorizontalAlignment.Left;
            Px.Crisp(foot);
            StackPanel stack = new StackPanel { SnapsToDevicePixels = true };
            Px.Crisp(stack);
            stack.Children.Add(b);
            stack.Children.Add(foot);
            return stack;
        }

        /// <summary>A builder hands over something to run every 160 ms while the panel is open (a countdown, a blink). Cleared on each redraw.</summary>
        public void EveryTick(Action a) { if (a != null) ticks.Add(a); }

        /// <summary>A box can only take the keyboard once the redrawn panel is actually on screen.</summary>
        public void FocusLater(TextBox box)
        {
            Dispatcher.BeginInvoke(DispatcherPriority.Input, new Action(delegate { if (IsVisible) Keyboard.Focus(box); }));
        }

        static void Detach(FrameworkElement e)
        {
            DependencyObject parent = e.Parent ?? VisualTreeHelper.GetParent(e);
            Decorator d = parent as Decorator;
            if (d != null && d.Child == e) d.Child = null;
            Panel p = parent as Panel;
            if (p != null) p.Children.Remove(e);
            ContentControl c = parent as ContentControl;
            if (c != null && c.Content == e) c.Content = null;
            ContentPresenter cp = parent as ContentPresenter;
            if (cp != null && cp.Content == e) cp.Content = null;
        }

        // ---- the opening animation ----

        void StartIntro()
        {
            if (look == null || built == null) return;
            introOn = true;
            introClock.Restart();
            SafeIntro(0);
            CompositionTarget.Rendering += IntroFrame;
        }

        void IntroFrame(object s, EventArgs e)
        {
            if (!introOn) return;
            double t = introClock.Elapsed.TotalSeconds / Math.Max(0.05, look.IntroSeconds);
            if (t >= 1) { StopIntro(true); return; }
            SafeIntro(t);
        }

        /// <summary>Ends the animation; "finish" leaves the panel in its normal state.</summary>
        void StopIntro(bool finish)
        {
            if (!introOn) return;
            introOn = false;
            CompositionTarget.Rendering -= IntroFrame;
            if (finish) SafeIntro(1);
        }

        void SafeIntro(double t)
        {
            try { look.Intro(built, t); }
            catch (Exception) { }
        }

        /// <summary>For snapshots: the opening animation frozen at t (0..1).</summary>
        public void IntroAt(double t)
        {
            StopIntro(false);
            if (look == null || built == null) Rebuild();
            SafeIntro(Math.Max(0, Math.Min(1, t)));
        }

        // ---- the day and its tasks ----

        public DateTime Day { get { return DateTime.Today.AddDays(ahead); } }

        /// <summary>Is the list showing today? Only today's tasks can be ticked off.</summary>
        public bool IsToday { get { return ahead == 0; } }

        /// <summary>"Today, Thu 3 Dec", "Tomorrow, Fri 4 Dec" or "Sat 5 Dec".</summary>
        public string DayText
        {
            get
            {
                string date = Day.ToString("ddd d MMM", CultureInfo.InvariantCulture);
                return ahead == 0 ? "Today, " + date : ahead == 1 ? "Tomorrow, " + date : date;
            }
        }

        /// <summary>The day as a heading: "Today", "Tomorrow" or the weekday ("Saturday").</summary>
        public string DayTitle
        {
            get { return ahead == 0 ? "Today" : ahead == 1 ? "Tomorrow" : Day.ToString("dddd", CultureInfo.InvariantCulture); }
        }

        /// <summary>The date under the heading: "Thu 3 Dec" for today and tomorrow, "5 December" further on (the weekday is the heading).</summary>
        public string DayDate
        {
            get { return Day.ToString(ahead <= 1 ? "ddd d MMM" : "d MMMM", CultureInfo.InvariantCulture); }
        }

        /// <summary>Can the list go a day further back / forward? (today to two weeks ahead)</summary>
        public bool CanShift(int by) { return ahead + by >= 0 && ahead + by <= 13; }

        public void ShiftDay(int by)
        {
            if (!CanShift(by)) return;
            ahead += by;
            when = 0;
            Rebuild();
        }

        /// <summary>The tasks on Day, earliest first.</summary>
        public IList<TaskItem> Tasks { get { return Store.On(Day); } }

        public bool IsDone(TaskItem t) { return t.Finished(Day); }

        public string TimeText(TaskItem t) { return t.Hour.ToString("00") + ":" + t.Minute.ToString("00"); }

        /// <summary>The small line under a task: when a put-off task comes back, or how it repeats ("" for a one-off).</summary>
        public string RepeatText(TaskItem t)
        {
            if (!t.Finished(Day) && !string.IsNullOrEmpty(t.SnoozeUntil))
            {
                DateTime until;
                if (DateTime.TryParse(t.SnoozeUntil, CultureInfo.InvariantCulture, DateTimeStyles.None, out until))
                    return "Back " + (until.Date == DateTime.Today ? "at " : "tomorrow ") + until.ToString("HH:mm");
            }
            return RepeatName(t);
        }

        static string RepeatName(TaskItem t)
        {
            if (t.Repeat == "daily") return "Every day";
            if (t.Repeat == "weekdays") return "Weekdays";
            if (t.Repeat != "days") return "";
            List<int> days = DayOrder.Where(d => t.Days.Contains(d)).ToList();
            if (days.Count == 7) return "Every day";
            if (days.Count == 2 && days.Contains(0) && days.Contains(6)) return "Weekends";
            if (days.Count == 1) return "Every " + DayNames[days[0]];
            return string.Join(" ", days.Select(d => DayNames[d]));
        }

        /// <summary>Ticks a task off or back on (today only). Saving redraws the panel, with the reward once all are done.</summary>
        public void Toggle(TaskItem t)
        {
            if (ahead != 0) return;
            DateTime day = Day;
            if (t.Finished(day)) t.Undo(day); else t.MarkDone(day);
            Store.Save();
        }

        public void Remove(TaskItem t)
        {
            Store.Data.Tasks.Remove(t);
            Store.Save();
        }

        // ---- adding a task ----

        /// <summary>The add box. It keeps its text between redraws; the look styles it and puts it in place.</summary>
        public TextBox NewTask { get { return input; } }

        struct Slot { public string Label; public DateTime At; }

        /// <summary>The quick times that still make sense for the day on show.</summary>
        List<Slot> Slots()
        {
            List<Slot> s = new List<Slot>();
            DateTime day = Day, now = DateTime.Now;
            if (ahead == 0)
            {
                s.Add(new Slot { Label = "In 15 min", At = now.AddMinutes(15) });
                s.Add(new Slot { Label = "In 1 hour", At = now.AddHours(1) });
            }
            foreach (int h in new[] { 9, 13, 18, 21 })
                if (day.AddHours(h) > now)
                    s.Add(new Slot { Label = "At " + (h < 12 ? h + " am" : h - 12 + " pm"), At = day.AddHours(h) });
            return s;
        }

        /// <summary>When a new task is due, unless a time is typed in its words.</summary>
        public Choice When
        {
            get
            {
                List<Slot> slots = Slots();
                if (when >= slots.Count) when = 0;
                return new Choice
                {
                    Label = "When", Values = slots.Select(s => s.Label).ToArray(), Index = when,
                    Set = delegate(int i) { when = i; Rebuild(); }
                };
            }
        }

        /// <summary>How a new task repeats.</summary>
        public Choice Repeat
        {
            get
            {
                return new Choice
                {
                    Label = "Repeat", Values = RepeatLabels, Index = repeat,
                    Set = delegate(int i) { repeat = i; Rebuild(); }
                };
            }
        }

        /// <summary>Finds a time inside the text ("at 6pm", "18:30", "in 20 min") and takes it out of the wording.</summary>
        static DateTime? ReadTime(ref string text, DateTime day)
        {
            Match m = Regex.Match(text, @"\bin\s+(\d{1,3})\s*(m|min|mins|minutes?|h|hr|hrs|hours?)\b", RegexOptions.IgnoreCase);
            if (m.Success)
            {
                int n = int.Parse(m.Groups[1].Value);
                text = Cut(text, m);
                return m.Groups[2].Value.ToLowerInvariant()[0] == 'h' ? DateTime.Now.AddHours(n) : DateTime.Now.AddMinutes(n);
            }
            m = Regex.Match(text, @"(?:\bat\s+)?\b(\d{1,2})(?:[:.](\d{2}))?\s*(am|pm)\b", RegexOptions.IgnoreCase);
            if (!m.Success) m = Regex.Match(text, @"(?:\bat\s+)?\b(\d{1,2})[:.](\d{2})\b()", RegexOptions.IgnoreCase);
            if (!m.Success) m = Regex.Match(text, @"\bat\s+(\d{1,2})()()$", RegexOptions.IgnoreCase);
            if (!m.Success) return null;
            int h = int.Parse(m.Groups[1].Value), min = m.Groups[2].Value == "" ? 0 : int.Parse(m.Groups[2].Value);
            string half = m.Groups[3].Value.ToLowerInvariant();
            if (half == "pm" && h < 12) h += 12;
            if (half == "am" && h == 12) h = 0;
            if (h > 23 || min > 59) return null;
            // A bare "at 6" means the next six o'clock.
            bool bare = half == "" && m.Groups[2].Value == "";
            if (bare && h < 12 && day.AddHours(h) < DateTime.Now) h += 12;
            text = Cut(text, m);
            return day.AddHours(h).AddMinutes(min);
        }

        static string Cut(string text, Match m)
        {
            string rest = text.Remove(m.Index, m.Length);
            return Regex.Replace(rest, @"\s+", " ").Trim(' ', '-', ',');
        }

        /// <summary>Adds what is typed in NewTask, at the typed time or the chosen quick time, with the chosen repeat.</summary>
        public void Add()
        {
            string text = input.Text.Trim();
            DateTime day = Day;
            DateTime? typed = ReadTime(ref text, day);
            if (text == "") { FocusLater(input); return; }
            List<Slot> slots = Slots();
            DateTime at = typed ?? (slots.Count > 0 ? slots[Math.Min(when, slots.Count - 1)].At : DateTime.Now.AddMinutes(15));
            string kind = repeat == 0 ? "once" : repeat == 1 ? "daily" : repeat == 2 ? "weekdays" : "days";
            List<int> days = new List<int>();
            if (repeat == 3) { days.Add(6); days.Add(0); }
            else if (repeat >= 4) days.Add(DayOrder[repeat - 4]);
            // "at 6pm" typed in the evening means tomorrow.
            if (typed != null && kind == "once" && at < DateTime.Now.AddMinutes(-5)) at = at.AddDays(1);
            if (kind == "once") ahead = Math.Max(0, Math.Min(13, (at.Date - DateTime.Today).Days));
            Store.Data.Tasks.Add(new TaskItem
            {
                Text = text, Hour = at.Hour, Minute = at.Minute, Repeat = kind, Days = days,
                Date = TaskItem.Key(at), Created = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")
            });
            input.Text = "";
            repeat = 0;
            Store.Save();
            if (!IsVisible) Rebuild();
            FocusLater(input);
        }

        // ---- paws and mood ----

        public int PawsToday { get { return Store.Paws(DateTime.Today); } }
        public int WeekPaws { get { return Store.WeekPaws; } }
        public int DoneToday { get { return Store.On(DateTime.Today).Count(i => i.Finished(DateTime.Today)); } }
        public int TotalToday { get { return Store.On(DateTime.Today).Count; } }

        /// <summary>"2 left today", "All done! Good human"...</summary>
        public string Mood
        {
            get
            {
                if (!Store.Data.OnDuty) return "Dora is asleep. Zzz";
                if (FocusTimer.On) return "Shh, focusing";
                int left = TotalToday - DoneToday, paws = PawsToday;
                if (left == 0 && paws > 0) return "All done! Good human";
                if (left == 0) return "Dora is ready";
                return left + " left today";
            }
        }

        /// <summary>The mood in a word or two, for under a heading: "2 left", "All done", "Dora's asleep"... For a day
        /// other than today it counts that day's tasks instead.</summary>
        public string Status
        {
            get
            {
                if (ahead != 0)
                {
                    int n = Tasks.Count;
                    return n == 0 ? "Nothing yet" : n + (n == 1 ? " task" : " tasks");
                }
                if (!Store.Data.OnDuty) return "Dora's asleep";
                if (FocusTimer.On) return "Focusing";
                int left = TotalToday - DoneToday;
                if (left == 0) return TotalToday > 0 ? "All done" : "All clear";
                return left + " left";
            }
        }

        /// <summary>The paws line under today's list: "3 paws earned today".</summary>
        public string PawsLine
        {
            get
            {
                int paws = PawsToday;
                return paws == 0 ? "No paws earned yet" : paws + (paws == 1 ? " paw" : " paws") + " earned today";
            }
        }

        /// <summary>Everything ticked off today: the real Dora's photo, 56x56 art pixels, unframed. Null otherwise.</summary>
        public FrameworkElement Reward()
        {
            List<TaskItem> list = Store.On(Day);
            if (ahead != 0 || list.Count == 0 || !list.All(i => i.Finished(Day))) return null;
            Image photo = new Image { Source = Sprites.Photo, Width = Px.S(56), Height = Px.S(56), Stretch = Stretch.UniformToFill };
            RenderOptions.SetBitmapScalingMode(photo, BitmapScalingMode.HighQuality);
            return photo;
        }

        // ---- the yard ----

        /// <summary>Dora's yard, 196x64 art pixels: the look's scenery, Dora walking (or her kennel), the bones or flowers, and the mood and paws.</summary>
        public FrameworkElement Yard() { return Yard(true); }

        /// <summary>The yard; without "hud" it leaves out the mood and paws words, for a look that writes them elsewhere.</summary>
        public FrameworkElement Yard(bool hud)
        {
            Theme t = Theme.Now;
            Detach(walker);
            bones.Clear();
            Canvas c = new Canvas { Width = Px.S(Inner), Height = Px.S(YardH), ClipToBounds = true };
            Px.Crisp(c);
            BitmapSource scene = Scenery.Yard(t.Name);
            if (scene != null) c.Children.Add(Sprites.Make(scene));
            else
            {
                // The picture is missing: plain sky and grass.
                Block(c, t.Sky, 0, 0, Inner, YardH);
                Block(c, t.Grass, 0, YardH - 12, Inner, 12);
                for (int x = 4; x < Inner; x += 13) Block(c, t.Grass, x, YardH - 14 + x % 2, 2, 3);
            }
            int paws = Store.WeekPaws;
            if (t.Village)
            {
                // The mood in a little game window, and a flower on the grass for every paw this week.
                if (hud)
                {
                    RpgBox say = new RpgBox(t, Px.T(3, 0, 3, 1));
                    say.Child = t.Text(Mood, t.Ink);
                    Place(c, say, 2, 2);
                }
                for (int i = 0; i < Math.Min(paws, 40); i++) Flower(c, i);
            }
            else
            {
                // A game screen: the mood top-left, the week's paws top-right, and a gold bone in the sky for each.
                if (hud)
                {
                    Place(c, new HudText(Mood, t), 2, 2);
                    HudText score = new HudText("PAWS x" + paws, t);
                    c.Children.Add(score);
                    Canvas.SetRight(score, Px.S(2));
                    Canvas.SetTop(score, Px.S(2));
                }
                int n = Math.Min(paws, 12);
                double from = Math.Floor((Inner - (n * 14 - 4)) / 2);
                for (int i = 0; i < n; i++)
                {
                    FrameworkElement bone = Art.Picture(Art.GoldBone, Art.GoldBoneInk);
                    Place(c, bone, from + i * 14, BoneY(i));
                    bones.Add(bone);
                }
            }
            List<TaskItem> today = Store.On(DateTime.Today);
            if (today.Count > 0 && today.All(i => i.Finished(DateTime.Today))) Ball(c, 150, YardH - 18);
            if (!Store.Data.OnDuty) Kennel(c, t, 128, YardH - 49);
            else
            {
                c.Children.Add(walker);
                Canvas.SetLeft(walker, Px.S(walkX));
                Canvas.SetTop(walker, Px.S(YardH - 5 - 42));
            }
            return c;
        }

        /// <summary>How high the i-th gold bone floats: a gentle wave along the row.</summary>
        static double BoneY(int i)
        {
            int[] wave = { 0, 1, 2, 2, 1, 0 };
            return 17 + wave[i % wave.Length];
        }

        static void Place(Canvas c, FrameworkElement e, double x, double y)
        {
            c.Children.Add(e);
            Canvas.SetLeft(e, Px.S(x));
            Canvas.SetTop(e, Px.S(y));
        }

        static readonly Brush[] Petals = { Px.B("#FFFFFF"), Px.B("#F2B441"), Px.B("#9A7BD0"), Px.B("#E8604C") };
        static readonly Brush Stem = Px.B("#4F7F3A"), Middle = Px.B("#FFE38A"), Yellow = Px.B("#F2C94C"), Seam = Px.B("#C9962B");

        /// <summary>One flower for every paw earned this week, on the grass above the village path; a new week starts with fresh grass.</summary>
        static void Flower(Canvas c, int i)
        {
            double x = 5 + i * 53 % (Inner - 16), y = 22 + i * 5 % 11;
            Block(c, Stem, x + 3, y + 5, 2, 9);
            Block(c, Stem, x + 5, y + 9, 2, 2);
            Block(c, Petals[i % 4], x + 2, y, 4, 8);
            Block(c, Petals[i % 4], x, y + 2, 8, 4);
            Block(c, Petals[i % 4], x + 1, y + 1, 6, 6);
            Block(c, i % 4 == 1 ? Petals[0] : Middle, x + 3, y + 3, 2, 2);
        }

        /// <summary>The same flower, for a look that grows one per week paw somewhere else (the village board's grass).</summary>
        public static void DrawFlower(Canvas c, int i, double x, double y)
        {
            Block(c, Stem, x + 3, y + 5, 2, 9);
            Block(c, Stem, x + 5, y + 9, 2, 2);
            Block(c, Petals[i % 4], x + 2, y, 4, 8);
            Block(c, Petals[i % 4], x, y + 2, 8, 4);
            Block(c, Petals[i % 4], x + 1, y + 1, 6, 6);
            Block(c, i % 4 == 1 ? Petals[0] : Middle, x + 3, y + 3, 2, 2);
        }

        static readonly Brush Wall = Px.B("#C98A55"), Plank = Px.B("#B27542"), Roof = Px.B("#A8452F"), Rim = Px.B("#5E2A1C"), Dark = Px.B("#3A2116");

        /// <summary>Where Dora is while asleep.</summary>
        static void Kennel(Canvas c, Theme t, double x, double y)
        {
            Block(c, Rim, x + 3, y + 16, 38, 28);
            Block(c, Wall, x + 4, y + 17, 36, 26);
            for (int i = 0; i < 3; i++) Block(c, Plank, x + 4, y + 24 + i * 7, 36, 1);
            for (int i = 0; i < 18; i++)
            {
                Block(c, Rim, x + 20 - i - 1, y + i, 6 + i * 2, 2);
                if (i > 0) Block(c, Roof, x + 20 - i + 1, y + i + 1, 2 + i * 2, 1);
            }
            Block(c, Rim, x + 2, y + 18, 40, 1);
            Block(c, Dark, x + 15, y + 26, 14, 17);
            Block(c, Dark, x + 17, y + 24, 10, 2);
            for (int i = 0; i < 3; i++)
            {
                TextBlock z = t.Text("z", t.Village ? t.Ink : t.Shine);
                c.Children.Add(z);
                Canvas.SetLeft(z, Px.S(x - 6 - i * 8));
                Canvas.SetTop(z, Px.S(y + 14 - i * 6));
            }
        }

        /// <summary>Everything for today is done: playtime.</summary>
        static void Ball(Canvas c, double x, double y)
        {
            Block(c, Seam, x + 4, y, 7, 15);
            Block(c, Seam, x, y + 4, 15, 7);
            Block(c, Seam, x + 2, y + 1, 11, 13);
            Block(c, Seam, x + 1, y + 2, 13, 11);
            Block(c, Yellow, x + 4, y + 1, 7, 13);
            Block(c, Yellow, x + 1, y + 4, 13, 7);
            Block(c, Yellow, x + 2, y + 2, 11, 11);
            for (int i = 0; i < 11; i++)
            {
                int bend = i < 2 || i > 8 ? 0 : i < 4 || i > 6 ? 1 : 2;
                Block(c, Petals[0], x + 3 + bend, y + 2 + i, 1, 1);
                Block(c, Petals[0], x + 11 - bend, y + 2 + i, 1, 1);
            }
        }

        static void Block(Canvas c, Brush b, double x, double y, double w, double h)
        {
            Rectangle r = new Rectangle { Width = Px.S(w), Height = Px.S(h), Fill = b };
            c.Children.Add(r);
            Canvas.SetLeft(r, Px.S(x));
            Canvas.SetTop(r, Px.S(y));
        }

        // ---- focus ----

        public Choice FocusLength
        {
            get
            {
                int i = Array.IndexOf(LengthMinutes, FocusTimer.Minutes);
                return new Choice
                {
                    Label = "Length", Values = Lengths, Index = i < 0 ? 1 : i,
                    Set = delegate(int k) { if (!FocusTimer.On) FocusTimer.Minutes = LengthMinutes[k]; Rebuild(); }
                };
            }
        }

        public bool Focusing { get { return FocusTimer.On; } }

        /// <summary>The countdown, "25:00".</summary>
        public string FocusClock
        {
            get
            {
                TimeSpan left = FocusTimer.Left;
                if (left < TimeSpan.Zero) left = TimeSpan.Zero;
                return ((int)left.TotalMinutes).ToString("00") + ":" + left.Seconds.ToString("00");
            }
        }

        /// <summary>The line under the countdown.</summary>
        public string FocusHint { get { return FocusTimer.On ? "No break walks until you're done" : "Finish it to earn a paw"; } }

        public void StartFocus() { FocusTimer.Start(); Rebuild(); }
        public void StopFocus() { FocusTimer.Stop(); Rebuild(); }

        // ---- settings ----

        /// <summary>Dora is (Awake / Asleep), Dora sits (Left / Right), Hide in full screen (Yes / No), Break walk (30 min ... Never), Bark sound (On / Off).</summary>
        public IList<Choice> Settings
        {
            get
            {
                Data d = Store.Data;
                int b = Array.IndexOf(BreakMinutes, d.BreakMinutes);
                return new List<Choice>
                {
                    new Choice { Label = "Dora is", Values = new[] { "Awake", "Asleep" }, Index = d.OnDuty ? 0 : 1,
                        Set = delegate(int i) { d.OnDuty = i == 0; Saved(); } },
                    new Choice { Label = "Dora sits", Values = new[] { "Left", "Right" }, Index = d.NotesRight ? 1 : 0,
                        Set = delegate(int i) { d.NotesRight = i == 1; Saved(); } },
                    new Choice { Label = "Hide in full screen", Values = new[] { "Yes", "No" }, Index = d.Quiet ? 0 : 1,
                        Set = delegate(int i) { d.Quiet = i == 0; Saved(); } },
                    new Choice { Label = "Break walk", Values = Breaks, Index = b < 0 ? 1 : b,
                        Set = delegate(int i) { d.BreakMinutes = BreakMinutes[i]; Saved(); } },
                    new Choice { Label = "Bark sound", Values = new[] { "On", "Off" }, Index = d.Hush ? 1 : 0,
                        Set = delegate(int i) { d.Hush = i == 1; Saved(); } }
                };
            }
        }

        /// <summary>Saves; the panel redraws itself through Store.Changed while it is open.</summary>
        void Saved()
        {
            Store.Save();
            if (!IsVisible) Rebuild();
        }

        /// <summary>What the paws write on a break walk. It keeps its text between redraws.</summary>
        public TextBox WalkText { get { return breakInput; } }

        void SaveBreakText()
        {
            string s = breakInput.Text.Trim();
            if (s == "" || s == Store.Data.BreakText) return;
            Store.Data.BreakText = s;
            Store.Save();
        }

        public void WalkNow()
        {
            SaveBreakText();
            if (WalkAsked != null) WalkAsked();
        }

        public void Quit() { if (QuitApp != null) QuitApp(); }

        /// <summary>The keyboard hint for the settings page, or "" when another app owns the key.</summary>
        public string KeyHint { get { return QuickKeyWorks ? "Ctrl+Alt+D adds a task" : ""; } }

        /// <summary>Wear another look: saved, and the panel redraws in it.</summary>
        public void SetLook(string name)
        {
            Store.Data.Look = name;
            Saved();
        }
    }
}
