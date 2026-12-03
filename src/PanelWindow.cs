using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace Dora
{
    /// <summary>The panel that opens from Dora's face in the tray: Dora's yard on top, pages in the middle, page buttons at the bottom.</summary>
    public class PanelWindow : Window
    {
        enum Page { List, Focus, More }
        public const double Wide = 214;
        const double Inner = 196, YardH = 64;
        static readonly string[] DayNames = { "su", "mo", "tu", "we", "th", "fr", "sa" };
        static readonly int[] DayOrder = { 1, 2, 3, 4, 5, 6, 0 };
        static readonly string[] Repeats = { "once", "daily", "weekdays", "days" };
        static readonly string[] RepeatLabels = { "just once", "every day", "weekdays", "pick days" };

        public event Action WalkNow;
        public event Action QuitApp;
        public DateTime HiddenAt = DateTime.MinValue;
        public static bool QuickKeyWorks;

        readonly Image walker = Sprites.Make(Sprites.Walk[0]);
        readonly DispatcherTimer timer = new DispatcherTimer();
        readonly TextBox input = new TextBox();
        readonly TextBox breakInput = new TextBox();
        readonly HashSet<int> days = new HashSet<int>();
        Page page = Page.List;
        int ahead;                  // which day the list shows, counted from today
        int when;                   // which quick-time chip is chosen
        string repeat = "once";
        double walkX = 8;
        TextBlock clock;

        public PanelWindow()
        {
            Title = "Dora";
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            Topmost = true;
            ShowInTaskbar = false;
            ResizeMode = ResizeMode.NoResize;
            SizeToContent = SizeToContent.Height;
            Width = Px.S(Wide);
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
            SizeChanged += delegate { Place(); };
            Store.Changed += delegate { if (IsVisible) Build(); };
            timer.Interval = TimeSpan.FromMilliseconds(160);
            int step = 0;
            bool wasFocusing = false;
            timer.Tick += delegate
            {
                if (Store.Data.OnDuty)
                {
                    Sprites.Set(walker, Sprites.Walk[step++ % 4]);
                    walkX = walkX > Inner ? -44 : walkX + 2;
                    Canvas.SetLeft(walker, Px.S(walkX));
                }
                if (page == Page.Focus)
                {
                    if (wasFocusing && !FocusTimer.On) Build();
                    else if (clock != null) clock.Text = ClockText();
                }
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
            Build();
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
            timer.Stop();
            HiddenAt = DateTime.Now;
            Hide();
        }

        void Place()
        {
            Rect work = Native.WorkArea;
            System.Windows.Forms.Screen s = System.Windows.Forms.Screen.PrimaryScreen;
            // With an auto-hiding taskbar the work area is the whole screen, so leave room for it.
            double lift = s.WorkingArea.Bottom == s.Bounds.Bottom ? 48 : 0;
            Left = work.Right - ActualWidth - Px.S(8);
            Top = work.Bottom - ActualHeight - Px.S(6) - lift;
        }

        void Build()
        {
            Theme t = Theme.Now;
            bool typing = input.IsKeyboardFocused, typingBreak = breakInput.IsKeyboardFocused;
            clock = null;
            StackPanel all = new StackPanel();
            all.Children.Add(Yard(t));
            if (page == Page.List) ListPage(all, t);
            else if (page == Page.Focus) FocusPage(all, t);
            else MorePage(all, t);
            all.Children.Add(Space(Tabs(t), 7));

            PixelBox shell = new PixelBox(t.Panel, t.Line, Px.T(7, 7, 7, 7));
            shell.Child = all;
            Content = shell;
            if (typing && page == Page.List) FocusLater(input);
            if (typingBreak && page == Page.More) FocusLater(breakInput);
        }

        /// <summary>A box can only take the keyboard once the redrawn panel is actually on screen.</summary>
        void FocusLater(TextBox box)
        {
            Dispatcher.BeginInvoke(DispatcherPriority.Input, new Action(delegate { if (IsVisible) Keyboard.Focus(box); }));
        }

        static FrameworkElement Space(FrameworkElement e, double top)
        {
            e.Margin = Px.T(0, top, 0, 0);
            return e;
        }

        static FrameworkElement Left1(FrameworkElement e) { e.HorizontalAlignment = HorizontalAlignment.Left; return e; }

        static FrameworkElement Card(Theme t, FrameworkElement child)
        {
            return new Border { Background = t.Row, Padding = Px.T(5, 5, 5, 5), Child = child };
        }

        static void Detach(FrameworkElement e)
        {
            Decorator d = e.Parent as Decorator;
            if (d != null) d.Child = null;
            Panel p = e.Parent as Panel;
            if (p != null) p.Children.Remove(e);
        }

        // ---- the yard ----

        FrameworkElement Yard(Theme t)
        {
            Detach(walker);
            Canvas c = new Canvas { Width = Px.S(Inner), Height = Px.S(YardH), ClipToBounds = true };
            Block(c, t.Sky, 0, 0, Inner, YardH);
            Block(c, t.Grass, 0, YardH - 12, Inner, 12);
            for (int x = 4; x < Inner; x += 13) Block(c, t.Grass, x, YardH - 14 + x % 2, 2, 3);
            TextBlock say = Px.Text(Mood(), t.Ink);
            c.Children.Add(say);
            Canvas.SetLeft(say, Px.S(5));
            Canvas.SetTop(say, Px.S(3));
            for (int i = 0; i < Math.Min(Store.WeekPaws, 40); i++) Flower(c, i);
            List<TaskItem> today = Store.On(DateTime.Today);
            if (today.Count > 0 && today.All(i => i.Finished(DateTime.Today))) Ball(c, 150, YardH - 18);
            if (!Store.Data.OnDuty) Kennel(c, t, 128, YardH - 49);
            else
            {
                c.Children.Add(walker);
                Canvas.SetLeft(walker, Px.S(walkX));
                Canvas.SetTop(walker, Px.S(YardH - 5 - 42));
            }
            PixelBox box = new PixelBox(t.Sky, t.Line, new Thickness(0));
            box.Child = c;
            return box;
        }

        static readonly Brush[] Petals = { Px.B("#FFFFFF"), Px.B("#F2B441"), Px.B("#9A7BD0"), Px.B("#E8604C") };
        static readonly Brush Stem = Px.B("#4F7F3A"), Middle = Px.B("#FFE38A"), Yellow = Px.B("#F2C94C"), Seam = Px.B("#C9962B");

        /// <summary>One flower for every paw earned this week; a new week starts with fresh grass.</summary>
        static void Flower(Canvas c, int i)
        {
            double x = 5 + i * 53 % (Inner - 16), y = YardH - 25 + i * 5 % 11;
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
                TextBlock z = Px.Text("z", t.Ink);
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

        static string Mood()
        {
            if (!Store.Data.OnDuty) return "dora is asleep. zzz";
            if (FocusTimer.On) return "shh, focusing";
            int left = Store.On(DateTime.Today).Count(i => !i.Finished(DateTime.Today)), paws = Store.Paws(DateTime.Today);
            if (left == 0 && paws > 0) return "all done! good human";
            if (left == 0) return "dora is ready";
            return left + " left today";
        }

        // ---- page: list ----

        void ListPage(StackPanel all, Theme t)
        {
            DateTime day = DateTime.Today.AddDays(ahead);
            string date = day.ToString("ddd d MMM", CultureInfo.InvariantCulture).ToLowerInvariant();
            string name = ahead == 0 ? "today, " + date : ahead == 1 ? "tomorrow, " + date : date;
            FrameworkElement back = Ui.Button("<", false, delegate { if (ahead > 0) { ahead--; when = 0; Build(); } });
            if (ahead == 0) back.Opacity = 0.35;
            FrameworkElement next = Ui.Button(">", false, delegate { if (ahead < 13) { ahead++; when = 0; Build(); } });
            TextBlock title = Px.Text(name, t.Ink);
            title.HorizontalAlignment = HorizontalAlignment.Center;
            DockPanel head = new DockPanel();
            DockPanel.SetDock(back, Dock.Left);
            DockPanel.SetDock(next, Dock.Right);
            head.Children.Add(back);
            head.Children.Add(next);
            head.Children.Add(title);
            all.Children.Add(Space(head, 6));

            List<TaskItem> list = Store.On(day);
            if (ahead == 0 && list.Count > 0 && list.All(i => i.Finished(day))) all.Children.Add(Space(Reward(t), 5));
            if (list.Count == 0)
            {
                TextBlock none = Px.Text(ahead == 0 ? "a free day! what's first?" : "nothing here yet", t.Soft);
                none.HorizontalAlignment = HorizontalAlignment.Center;
                all.Children.Add(Space(none, 8));
            }
            StackPanel rows = new StackPanel();
            foreach (TaskItem item in list) rows.Children.Add(Space(TaskRow(item, day, t), 3));
            all.Children.Add(Space(new ScrollViewer
            {
                Content = rows, MaxHeight = Px.S(120), VerticalScrollBarVisibility = ScrollBarVisibility.Hidden,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, Focusable = false
            }, 3));
            all.Children.Add(Space(Card(t, QuickAdd(t)), 5));

            int paws = Store.Paws(day);
            if (ahead == 0)
                all.Children.Add(Space(Px.Text(paws == 0 ? "no paws earned yet" : paws + (paws == 1 ? " paw" : " paws") + " earned today", t.Time), 5));
        }

        /// <summary>Everything ticked off: the real Dora, very proud.</summary>
        static FrameworkElement Reward(Theme t)
        {
            Image photo = new Image { Source = Sprites.Photo, Width = Px.S(56), Height = Px.S(56) };
            RenderOptions.SetBitmapScalingMode(photo, BitmapScalingMode.HighQuality);
            PixelBox frame = new PixelBox(t.Note, t.Line, Px.T(3, 3, 3, 3));
            frame.Child = photo;
            StackPanel words = new StackPanel { Margin = Px.T(8, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            words.Children.Add(Px.Text("all done!", t.Ink));
            words.Children.Add(Space(Px.Text("the real dora is", t.Soft), 3));
            words.Children.Add(Px.Text("very proud of you", t.Soft));
            StackPanel row = new StackPanel { Orientation = Orientation.Horizontal };
            row.Children.Add(frame);
            row.Children.Add(words);
            return row;
        }

        FrameworkElement TaskRow(TaskItem item, DateTime day, Theme t)
        {
            bool done = item.Finished(day);
            PixelBox tick = new PixelBox(done ? t.Accent : t.Button, t.Line, new Thickness(0));
            tick.Width = tick.Height = Px.S(11);
            if (done)
            {
                Canvas mark = new Canvas { Width = Px.S(9), Height = Px.S(9) };
                int[] down = { 4, 5, 6, 5, 4, 3, 2 };
                for (int i = 0; i < 7; i++) Block(mark, t.AccentInk, i + 1, down[i] - 1, 1, 2);
                tick.Child = mark;
            }
            if (ahead == 0)
                Ui.Clickable(tick, delegate
                {
                    if (done) item.Undo(day); else item.MarkDone(day);
                    Store.Save();
                });
            else tick.Opacity = 0.35;
            tick.VerticalAlignment = VerticalAlignment.Top;

            TextBlock text = Px.Text(item.Text, done ? t.Soft : t.Ink);
            text.TextWrapping = TextWrapping.Wrap;
            if (done) text.TextDecorations = TextDecorations.Strikethrough;
            string small = item.Hour.ToString("00") + ":" + item.Minute.ToString("00");
            if (!done && item.SnoozeUntil != null)
            {
                DateTime until = DateTime.Parse(item.SnoozeUntil, CultureInfo.InvariantCulture);
                small += "  back " + (until.Date == DateTime.Today ? "at " : "tomorrow ") + until.ToString("HH:mm");
            }
            else if (item.Repeat != "once") small += "  " + RepeatText(item);
            StackPanel words = new StackPanel { Margin = Px.T(6, 0, 4, 0) };
            words.Children.Add(text);
            words.Children.Add(Space(Px.Text(small, done ? t.Soft : t.Time), 1));

            TextBlock x = Px.Text("x", t.Soft);
            Border remove = new Border { Background = Brushes.Transparent, Padding = Px.T(4, 0, 2, 0), Child = x };
            Ui.Clickable(remove, delegate { Store.Data.Tasks.Remove(item); Store.Save(); });
            remove.VerticalAlignment = VerticalAlignment.Top;

            DockPanel dock = new DockPanel();
            DockPanel.SetDock(tick, Dock.Left);
            DockPanel.SetDock(remove, Dock.Right);
            dock.Children.Add(tick);
            dock.Children.Add(remove);
            dock.Children.Add(words);
            return new Border { Background = t.Row, Padding = Px.T(5, 4, 4, 4), Child = dock };
        }

        static string RepeatText(TaskItem t)
        {
            if (t.Repeat == "days") return string.Join(" ", DayOrder.Where(d => t.Days.Contains(d)).Select(d => DayNames[d]));
            return RepeatLabels[Array.IndexOf(Repeats, t.Repeat)];
        }

        // ---- quick add ----

        struct Slot { public string Label; public DateTime At; }

        /// <summary>The one-tap times that still make sense for the day on show.</summary>
        List<Slot> Slots()
        {
            List<Slot> s = new List<Slot>();
            DateTime day = DateTime.Today.AddDays(ahead), now = DateTime.Now;
            if (ahead == 0)
            {
                s.Add(new Slot { Label = "15 min", At = now.AddMinutes(15) });
                s.Add(new Slot { Label = "1 hour", At = now.AddHours(1) });
            }
            foreach (int h in new[] { 9, 13, 18, 21 })
                if (day.AddHours(h) > now && s.Count < 4)
                    s.Add(new Slot { Label = h < 12 ? h + " am" : h - 12 + " pm", At = day.AddHours(h) });
            return s;
        }

        FrameworkElement QuickAdd(Theme t)
        {
            StackPanel f = new StackPanel();
            DockPanel line = new DockPanel();
            FrameworkElement plus = Ui.Button("add", true, Add);
            plus.Margin = Px.T(4, 0, 0, 0);
            DockPanel.SetDock(plus, Dock.Right);
            line.Children.Add(plus);
            line.Children.Add(Boxed(input, "walk dora at 6pm", t));
            f.Children.Add(line);

            List<Slot> slots = Slots();
            if (when >= slots.Count) when = 0;
            FrameworkElement[] chips = slots.Select((s, i) => Ui.Button(s.Label, when == i, delegate { when = i; Build(); })).ToArray();
            f.Children.Add(Space(Ui.Row(3, chips), 4));

            int r = Array.IndexOf(Repeats, repeat);
            f.Children.Add(Space(Ui.Row(5, Px.Text("repeat", t.Soft),
                Ui.Button(RepeatLabels[r], repeat != "once", delegate { repeat = Repeats[(r + 1) % Repeats.Length]; Build(); })), 4));
            if (repeat == "days")
                f.Children.Add(Space(Ui.Row(2, DayOrder.Select(d => Ui.Button(DayNames[d], days.Contains(d), delegate
                {
                    if (!days.Remove(d)) days.Add(d);
                    Build();
                })).ToArray()), 3));
            return f;
        }

        FrameworkElement Boxed(TextBox box, string hint, Theme t)
        {
            Detach(box);
            box.Foreground = t.Ink;
            box.CaretBrush = t.Ink;
            TextBlock ghost = Px.Text(hint, t.Soft);
            ghost.IsHitTestVisible = false;
            ghost.Margin = new Thickness(Px.U + 3, 0, 0, 0);
            ghost.Visibility = box.Text == "" ? Visibility.Visible : Visibility.Hidden;
            TextChangedEventHandler update = delegate { ghost.Visibility = box.Text == "" ? Visibility.Visible : Visibility.Hidden; };
            box.TextChanged += update;
            Grid g = new Grid();
            g.Children.Add(ghost);
            g.Children.Add(box);
            g.Unloaded += delegate { box.TextChanged -= update; };
            PixelBox outline = new PixelBox(t.Button, t.Line, Px.T(2, 1, 2, 1));
            outline.Child = g;
            return outline;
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

        void Add()
        {
            string text = input.Text.Trim();
            DateTime day = DateTime.Today.AddDays(ahead);
            DateTime? typed = ReadTime(ref text, day);
            if (text == "" || (repeat == "days" && days.Count == 0)) { FocusLater(input); return; }
            List<Slot> slots = Slots();
            DateTime at = typed ?? (slots.Count > 0 ? slots[Math.Min(when, slots.Count - 1)].At : DateTime.Now.AddMinutes(15));
            // "at 6pm" typed in the evening means tomorrow.
            if (typed != null && repeat == "once" && at < DateTime.Now.AddMinutes(-5)) at = at.AddDays(1);
            if (repeat == "once") ahead = (at.Date - DateTime.Today).Days;
            Store.Data.Tasks.Add(new TaskItem
            {
                Text = text, Hour = at.Hour, Minute = at.Minute, Repeat = repeat, Days = days.ToList(),
                Date = TaskItem.Key(at), Created = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")
            });
            input.Text = "";
            repeat = "once";
            days.Clear();
            Store.Save();
            FocusLater(input);
        }

        // ---- page: focus ----

        static string ClockText()
        {
            TimeSpan left = FocusTimer.Left;
            return ((int)left.TotalMinutes).ToString("00") + ":" + left.Seconds.ToString("00");
        }

        void FocusPage(StackPanel all, Theme t)
        {
            StackPanel f = new StackPanel();
            clock = Px.Text(ClockText(), FocusTimer.On ? t.Time : t.Ink);
            clock.FontSize = Px.S(40);
            clock.LineHeight = Px.S(42);
            clock.HorizontalAlignment = HorizontalAlignment.Center;
            f.Children.Add(clock);
            StackPanel buttons = FocusTimer.On
                ? Ui.Row(4, Ui.Button("stop", false, delegate { FocusTimer.Stop(); Build(); }))
                : Ui.Row(4, Length(15), Length(25), Length(45), Ui.Button("start", true, delegate { FocusTimer.Start(); Build(); }));
            buttons.HorizontalAlignment = HorizontalAlignment.Center;
            f.Children.Add(Space(buttons, 4));
            TextBlock hint = Px.Text(FocusTimer.On ? "no break walks until you're done" : "finish it to earn a paw", t.Soft);
            hint.HorizontalAlignment = HorizontalAlignment.Center;
            f.Children.Add(Space(hint, 5));
            all.Children.Add(Space(Card(t, f), 6));
        }

        FrameworkElement Length(int minutes)
        {
            return Ui.Button(minutes + " min", FocusTimer.Minutes == minutes, delegate { FocusTimer.Minutes = minutes; Build(); });
        }

        // ---- page: more ----

        void MorePage(StackPanel all, Theme t)
        {
            Data d = Store.Data;
            StackPanel look = new StackPanel();
            look.Children.Add(Setting(t, "colours"));
            look.Children.Add(Space(Ui.Row(3, Theme.All.Select(x => Ui.Button(x.Name, t == x, delegate { d.Look = x.Name; Store.Save(); })).ToArray()), 3));
            all.Children.Add(Space(Card(t, look), 6));

            StackPanel dora = new StackPanel();
            dora.Children.Add(Pair(t, "dora is", "awake", "asleep", d.OnDuty, on => d.OnDuty = on));
            dora.Children.Add(Space(Pair(t, "dora sits", "left", "right", !d.NotesRight, on => d.NotesRight = !on), 4));
            dora.Children.Add(Space(Pair(t, "hide in full screen", "yes", "no", d.Quiet, on => d.Quiet = on), 4));
            all.Children.Add(Space(Card(t, dora), 3));

            StackPanel b = new StackPanel();
            b.Children.Add(Setting(t, "a break walk every"));
            b.Children.Add(Space(Ui.Row(3, Every(30, "30"), Every(45, "45"), Every(60, "60"), Every(90, "90 min"), Every(0, "never")), 3));
            if (!breakInput.IsKeyboardFocused) breakInput.Text = d.BreakText;
            DockPanel line = new DockPanel();
            FrameworkElement go = Ui.Button("walk now", false, delegate { SaveBreakText(); if (WalkNow != null) WalkNow(); });
            go.Margin = Px.T(4, 0, 0, 0);
            DockPanel.SetDock(go, Dock.Right);
            line.Children.Add(go);
            line.Children.Add(Boxed(breakInput, "what the paws write", t));
            b.Children.Add(Space(line, 4));
            all.Children.Add(Space(Card(t, b), 3));

            DockPanel end = new DockPanel();
            FrameworkElement quit = Ui.Button("quit dora", false, delegate { if (QuitApp != null) QuitApp(); });
            DockPanel.SetDock(quit, Dock.Right);
            end.Children.Add(quit);
            end.Children.Add(Px.Text(QuickKeyWorks ? "ctrl+alt+d adds a task" : "", t.Soft));
            all.Children.Add(Space(end, 6));
        }

        static FrameworkElement Setting(Theme t, string text) { return Left1(Px.Text(text, t.Ink)); }

        static FrameworkElement Pair(Theme t, string label, string a, string b, bool first, Action<bool> set)
        {
            StackPanel choice = Ui.Row(3, Ui.Button(a, first, delegate { set(true); Store.Save(); }), Ui.Button(b, !first, delegate { set(false); Store.Save(); }));
            DockPanel dock = new DockPanel();
            DockPanel.SetDock(choice, Dock.Right);
            dock.Children.Add(choice);
            dock.Children.Add(Px.Text(label, t.Ink));
            return dock;
        }

        FrameworkElement Every(int minutes, string label)
        {
            return Ui.Button(label, Store.Data.BreakMinutes == minutes, delegate { Store.Data.BreakMinutes = minutes; Store.Save(); });
        }

        void SaveBreakText()
        {
            string s = breakInput.Text.Trim();
            if (s == "" || s == Store.Data.BreakText) return;
            Store.Data.BreakText = s;
            Store.Save();
        }

        // ---- page buttons ----

        FrameworkElement Tabs(Theme t)
        {
            Grid g = new Grid();
            string[] names = { "list", "focus", "more" };
            for (int i = 0; i < 3; i++)
            {
                Page to = (Page)i;
                g.ColumnDefinitions.Add(new ColumnDefinition());
                PixelBox b = new PixelBox(page == to ? t.Accent : t.Button, t.Line, Px.T(3, 3, 3, 3));
                TextBlock label = Px.Text(names[i], page == to ? t.AccentInk : t.Ink);
                label.HorizontalAlignment = HorizontalAlignment.Center;
                b.Child = label;
                b.Margin = Px.T(i == 0 ? 0 : 3, 0, 0, 0);
                Ui.Clickable(b, delegate { page = to; Build(); });
                Grid.SetColumn(b, i);
                g.Children.Add(b);
            }
            return g;
        }
    }
}
