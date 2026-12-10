using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Dora
{
    /// <summary>
    /// The hills panel: a brick castle standing on the taskbar. Its towers and roofs are castle_top.png, the wall
    /// castle_wall.png repeated as far down as the contents need, and the plinth with the gate castle_base.png.
    /// Inside the wall: Dora's yard through an arched window, then beige stone cards: the day as a heading, the tasks,
    /// a wooden sign to write a new one with its when / repeat card, and three brick blocks at the bottom left to change page.
    /// Everything is in art pixels. Words are Dora Pixel Bold in sentence case, dark on the beige stone (light with a dark
    /// edge only on wood): a big heading, dark words for what matters, a muted brown for what explains it, red for repeats.
    /// </summary>
    public class CastlePanel : ILookPanel
    {
        // ---- the castle, in art pixels ----
        const int W = 264, TopH = 56, BaseH = 44, Course = 12;        // the wall repeats in courses of two brick rows
        const int X0 = 22, Room = 220;                                 // the inside of the wall, between the two towers
        const int TowerW = 22, RoofBottom = 28, WallTop = 44;          // castle_top: tower columns, roofs above 28, wall body from 44
        static readonly Int32Rect PawsFace = new Int32Rect(152, 33, 66, 12);     // the blank face of the stone plaque on the battlements
        const int ArchY = 58;                                          // the arched window, just under the battlements

        // ---- colours ----
        static readonly Brush White = Px.B("#FFFFFF"), Edge = Px.B("#2E1C10"), Cream = Px.B("#F7E3C0"), Stone = Px.B("#AA8E6B"),
            Ink = Px.B("#3A2414"),          // words that matter, on the beige stone
            Muted = Px.B("#7A5838"),        // words that explain: labels, the date under the heading
            Red = Px.B("#A63A26"),          // repeats and the countdown while it runs
            Faded = Px.B("#9C7D5A");        // a done task: the same words, struck through and sunk into the beige

        // ---- words ----
        const double Body = 10, Big = 20, Huge = 30;    // Dora Pixel Bold: capitals 7, 14 or 21 art pixels tall
        const int Gap = 3;                              // between two cards

        // Arrows in dark ink, for the beige stone: 4x7 by a line of words, 6x11 by the heading.
        static readonly string[] Back = { "...X", "..XX", ".XXX", "XXXX", ".XXX", "..XX", "...X" };
        static readonly string[] On = { "X...", "XX..", "XXX.", "XXXX", "XXX.", "XX..", "X..." };
        static readonly string[] BigBack = { ".....X", "....XX", "...XXX", "..XXXX", ".XXXXX", "XXXXXX", ".XXXXX", "..XXXX", "...XXX", "....XX", ".....X" };
        static readonly string[] BigOn = { "X.....", "XX....", "XXX...", "XXXX..", "XXXXX.", "XXXXXX", "XXXXX.", "XXXX..", "XXX...", "XX....", "X....." };

        static PatternView Pic(string[] rows, Brush ink) { return Art.Picture(rows, new Dictionary<char, Brush> { { 'X', ink } }); }

        static readonly string[] UpArrow = { "....O....", "...OXO...", "..OXXXO..", ".OXXXXXO.", "OXXXXXXXO", "OOOOOOOOO" };
        static readonly string[] DownArrow = { "OOOOOOOOO", "OXXXXXXXO", ".OXXXXXO.", "..OXXXO..", "...OXO...", "....O...." };

        /// <summary>Which row each page's list starts at when it is too long to show whole (kept across redraws).</summary>
        readonly Dictionary<PanelWindow.Page, int> firsts = new Dictionary<PanelWindow.Page, int>();
        DateTime firstsDay;

        readonly Dictionary<TextBox, Echo> echoes = new Dictionary<TextBox, Echo>();
        readonly HashSet<TextBox> hooked = new HashSet<TextBox>();
        PanelWindow p;
        Canvas content;
        List<FrameworkElement> pops;

        public double IntroSeconds { get { return 1.2; } }

        /// <summary>The castle stands on a stone foundation (two courses, darker than the plinth), right under castle_base.png.</summary>
        public string Footing(FrameworkElement built) { return built != null && built.Tag is Shell ? "castle_footing.png" : null; }

        // =====================================================================
        // Building
        // =====================================================================

        public FrameworkElement Build(PanelWindow panel)
        {
            p = panel;
            content = new Canvas();
            pops = new List<FrameworkElement>();
            echoes.Clear();

            int y = Window();
            if (p.Current == PanelWindow.Page.Focus) y = FocusPage(y);
            else if (p.Current == PanelWindow.Page.Settings) y = SettingsPage(y);
            else y = ListPage(y);

            // The wall goes down in whole courses, so the bricks of the plinth line up with it.
            int wall = Math.Max(Course * 2, (y + 4 - TopH + Course - 1) / Course * Course);
            int high = TopH + wall + BaseH;
            Blocks(TopH + wall);
            PawsWords();

            Shell shell = Compose(wall);
            Image picture = new Image { Source = shell.Full, Width = Px.S(W), Height = Px.S(high), Stretch = Stretch.Fill };
            Px.Crisp(picture);

            Canvas root = new Canvas { Width = Px.S(W), Height = Px.S(high), SnapsToDevicePixels = true };
            Px.Crisp(root);
            content.Width = root.Width;
            content.Height = root.Height;
            root.Children.Add(picture);
            root.Children.Add(content);
            shell.Picture = picture;
            shell.Pops = pops;
            root.Tag = shell;
            return root;
        }

        /// <summary>Puts something on the content layer; it pops in at the end of the opening animation, top to bottom.</summary>
        FrameworkElement Add(FrameworkElement e, double x, double y)
        {
            Put(content, e, x, y);
            pops.Add(e);
            return e;
        }

        static void Put(Canvas c, UIElement e, double x, double y)
        {
            c.Children.Add(e);
            Canvas.SetLeft(e, Px.S(x));
            Canvas.SetTop(e, Px.S(y));
        }

        static FrameworkElement Click(FrameworkElement e, Action a)
        {
            e.Cursor = Cursors.Hand;
            e.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs ev) { ev.Handled = true; a(); };
            return e;
        }

        /// <summary>A see-through box w by h art pixels, to hold things at exact places and to catch clicks.</summary>
        static Canvas Box(double w, double h)
        {
            return new Canvas { Width = Px.S(w), Height = Px.S(h), Background = Brushes.Transparent };
        }

        /// <summary>Words left to right from x, with the top of their capitals at y. With an edge (on wood) it sits one pixel outside.</summary>
        static Words Say(Canvas c, string text, double x, double y, Brush ink, Brush edge = null, double size = Body)
        {
            int thick = edge == null ? 0 : 1;
            Words w = new Words(text, size, ink, edge, thick);
            Put(c, w, x - thick, y - thick);
            return w;
        }

        /// <summary>The same, in the middle of a run "w" wide that starts at x.</summary>
        static Words Centre(Canvas c, string text, double x, double w, double y, Brush ink, Brush edge = null, double size = Body)
        {
            return Say(c, text, x + Math.Floor((w - Span(text, size)) / 2), y, ink, edge, size);
        }

        /// <summary>The width of a line of words, from the first glyph pixel to the last, in art pixels.</summary>
        static int Span(string s, double size = Body) { return Words.Wide(s, size); }

        // ---- the yard window ----

        /// <summary>Dora's yard behind the stone arch, shaped by the arch's mask. The words that a game screen would show
        /// (mood, paws) are written outside it, where the arch cannot cut them off.</summary>
        int Window()
        {
            Canvas win = Box(208, 80);
            win.Background = null;
            Canvas yard = new Canvas { Width = Px.S(196), Height = Px.S(64), ClipToBounds = true };
            yard.Children.Add(p.Yard(false));
            int[] mask = MaskPixels();
            BitmapSource shape = MaskBitmap(mask);
            if (shape != null)
            {
                ImageBrush b = new ImageBrush(shape) { Stretch = Stretch.Fill };
                RenderOptions.SetBitmapScalingMode(b, BitmapScalingMode.NearestNeighbor);
                yard.OpacityMask = b;
            }
            Put(win, yard, 6, 12);
            if (Looks.Part("castle_arch.png") != null) Put(win, Looks.Image("castle_arch.png"), 0, 0);
            else
            {
                // No arch drawn yet: a plain stone frame round the opening.
                Border frame = new Border
                {
                    Width = Px.S(208), Height = Px.S(80), BorderBrush = Stone, BorderThickness = Px.T(6, 12, 6, 4)
                };
                Put(win, frame, 0, 0);
            }
            Add(win, 28, ArchY);
            return ArchY + 80;
        }

        static int[] maskPixels;
        static bool maskRead;

        /// <summary>castle_arch_mask.png as one alpha value per pixel (white = seen; black or see-through = hidden), or null.</summary>
        static int[] MaskPixels()
        {
            if (maskRead) return maskPixels;
            int w, h;
            int[] src = Looks.PixelsOf("castle_arch_mask.png", out w, out h);
            if (src == null || w != 196 || h != 64) return null;
            maskRead = true;
            maskPixels = new int[w * h];
            for (int i = 0; i < src.Length; i++)
            {
                int c = src[i], a = (c >> 24) & 255, r = (c >> 16) & 255, g = (c >> 8) & 255, b = c & 255;
                maskPixels[i] = Math.Min(a, (r * 3 + g * 6 + b) / 10);
            }
            return maskPixels;
        }

        static BitmapSource maskBitmap;

        static BitmapSource MaskBitmap(int[] alpha)
        {
            if (alpha == null) return null;
            if (maskBitmap != null) return maskBitmap;
            int[] px = new int[alpha.Length];
            for (int i = 0; i < px.Length; i++) px[i] = (alpha[i] << 24) | 0xFFFFFF;
            maskBitmap = BitmapSource.Create(196, 64, 96, 96, PixelFormats.Bgra32, null, px, 196 * 4);
            maskBitmap.Freeze();
            return maskBitmap;
        }

        // ---- the parts every page shares ----

        /// <summary>"Paws ×4" on the stone plaque on the battlements: the paws earned this week.</summary>
        void PawsWords()
        {
            int n = Math.Min(p.WeekPaws, 99);
            string s = "Paws ×" + n;
            int x = PawsFace.X + (PawsFace.Width - Span(s) + 1) / 2, y = PawsFace.Y + 3;
            Add(new Words(s, Body, Ink, null, 0), x, y);
        }

        /// <summary>The three brick blocks on the plinth: gear (settings), scroll (the list), hourglass (focus). The page on show is lit.</summary>
        void Blocks(int baseTop)
        {
            string[] icons = { "icon_gear.png", "icon_scroll.png", "icon_hourglass.png" };
            PanelWindow.Page[] pages = { PanelWindow.Page.Settings, PanelWindow.Page.List, PanelWindow.Page.Focus };
            for (int i = 0; i < 3; i++)
            {
                PanelWindow.Page to = pages[i];
                Canvas block = Box(22, 22);
                Put(block, Looks.Image(p.Current == to ? "castle_block_on.png" : "castle_block.png"), 0, 0);
                Put(block, Looks.Image(icons[i]), 4, 4);
                block.ToolTip = null;
                Add(Click(block, delegate { p.Show(to); }), 26 + i * 26, baseTop + 14);
            }
        }

        /// <summary>A stone plaque w by h, with room to put things on it.</summary>
        static Canvas Plaque(double w, double h)
        {
            Canvas c = Box(w, h);
            Put(c, Looks.Nine("castle_plaque.png", new Thickness(6, 5, 6, 5), w, h, null), 0, 0);
            return c;
        }

        /// <summary>A wooden sign w by h.</summary>
        static Canvas Sign(double w, double h)
        {
            Canvas c = Box(w, h);
            Put(c, Looks.Nine("castle_sign.png", new Thickness(6, 5, 6, 5), w, h, null), 0, 0);
            return c;
        }

        /// <summary>Two chains "apart" art pixels apart (left edge to left edge), "h" long, for a sign to hang on.</summary>
        static Canvas Chains(int apart, int h)
        {
            Canvas c = new Canvas { Width = Px.S(apart + 5), Height = Px.S(Math.Max(1, h)), IsHitTestVisible = false };
            if (h <= 0) return c;
            Put(c, Looks.Tile("castle_chain.png", 5, h), 0, 0);
            Put(c, Looks.Tile("castle_chain.png", 5, h), apart, 0);
            return c;
        }

        // ---- lists too long for the screen ----

        const int MoreH = 15;   // a "▲ 3 more" tag: a little stone plaque 13 tall, then 2 of air

        /// <summary>
        /// Puts rows one under another from y, "gap" apart. If they need more than "room", only the rows that fit show,
        /// with "▲ 3 MORE" / "▼ 3 MORE" at the edges, and the mouse wheel moves them a row at a time.
        /// Returns the height used, in art pixels.
        /// </summary>
        int Stack(List<FrameworkElement> rows, int gap, int room, PanelWindow.Page page, int y)
        {
            int n = rows.Count;
            int[] hs = rows.Select(r => (int)Math.Round(r.Height / Px.U)).ToArray();
            int tall = hs.Sum() + gap * Math.Max(0, n - 1);
            if (tall <= room)
            {
                int at = y;
                for (int i = 0; i < n; i++) { Add(rows[i], X0, at); at += hs[i] + gap; }
                return tall;
            }

            Canvas area = Box(Room, room);
            area.ClipToBounds = true;
            area.Name = "Rows";
            // The furthest down it goes: the first row from which all the rest fit.
            int last = 0;
            while (last < n - 1 && Fit(hs, gap, room, last) < n - last) last++;
            int first;
            if (!firsts.TryGetValue(page, out first)) first = 0;
            first = Math.Max(0, Math.Min(first, last));

            Action<int> show = delegate(int from)
            {
                area.Children.Clear();
                int k = Fit(hs, gap, room, from), at = from > 0 ? MoreH : 0;
                for (int i = from; i < from + k; i++) { Put(area, rows[i], 0, at); at += hs[i] + gap; }
                if (from > 0) Put(area, MoreLine(true, from), 0, 0);
                int below = n - from - k;
                if (below > 0) Put(area, MoreLine(false, below), 0, room - 13);
            };
            int spun = 0;
            area.MouseWheel += delegate(object s, MouseWheelEventArgs e)
            {
                e.Handled = true;
                // A wheel notch is 120; a touchpad sends smaller steps, so they add up to a row.
                spun += e.Delta;
                int to = first;
                while (spun <= -120) { to++; spun += 120; }
                while (spun >= 120) { to--; spun -= 120; }
                to = Math.Max(0, Math.Min(to, last));
                if (to == first) return;
                first = to;
                firsts[page] = to;
                show(to);
            };
            show(first);
            Add(area, X0, y);
            return room;
        }

        /// <summary>The height of the tallest of these rows, in art pixels.</summary>
        static int Tallest(List<FrameworkElement> rows) { return rows.Max(r => (int)Math.Round(r.Height / Px.U)); }

        /// <summary>How many rows show from row "from": all the rest if they fit, otherwise as many as fit above the "▼ MORE" line.</summary>
        static int Fit(int[] hs, int gap, int room, int from)
        {
            int n = hs.Length, avail = room - (from > 0 ? MoreH : 0), all = 0;
            for (int i = from; i < n; i++) all += hs[i] + (i > from ? gap : 0);
            if (all <= avail) return n - from;
            int used = 0, k = 0;
            for (int i = from; i < n; i++)
            {
                int add = hs[i] + (k > 0 ? gap : 0);
                if (used + add > avail - MoreH) break;
                used += add;
                k++;
            }
            return Math.Max(1, k);
        }

        /// <summary>"▲ 3 more" or "▼ 3 more" on a little stone plaque in the middle of the room.</summary>
        static Canvas MoreLine(bool up, int count)
        {
            string s = count + " more";
            int w = 7 + 9 + 4 + Span(s) + 7;
            Canvas line = Box(Room, 13);
            line.IsHitTestVisible = false;
            Canvas tag = Plaque(w, 13);
            Put(tag, Art.Picture(up ? UpArrow : DownArrow, new Dictionary<char, Brush> { { 'O', Ink }, { 'X', Ink } }), 7, 4);
            Say(tag, s, 7 + 9 + 4, 3, Ink);
            Put(line, tag, (Room - w) / 2, 0);
            return line;
        }

        /// <summary>
        /// The lowest the contents may reach, in art pixels from the top, so that the whole castle (the wall rounded up
        /// to whole courses, then the plinth) is never taller than the host allows.
        /// </summary>
        int Limit()
        {
            int most = (int)p.MaxContentHeight;
            return Math.Max(0, most - TopH - BaseH) / Course * Course + TopH - 4;
        }

        /// <summary>
        /// "◀ value ▶" in whole art pixels: the arrows step back and on (wrapping round), and the value steps on too.
        /// The value gets "val" pixels, room for the longest one (of its row, or of every row on the card, so the arrows
        /// line up in columns), and stays in the middle of them.
        /// </summary>
        static Canvas Cycler(Choice c, Brush ink, bool live, int val)
        {
            // The left arrow fills x2-5, the value x11 on (5 clear columns each side), then the right arrow, 4 wide, ends the row.
            int right = 11 + val + 5, wide = right + 4;
            Canvas row = new Canvas { Width = Px.S(wide), Height = Px.S(9) };
            Canvas back = Box(11, 11), on = Box(11, 11), word = Box(val + 4, 11);
            Put(back, Pic(Back, ink), 4, 2);
            Put(on, Pic(On, ink), 3, 2);
            string v = c.Text;
            Say(word, v, 2 + (val - Span(v) + 1) / 2, 2, ink);
            Put(row, back, -2, -1);
            Put(row, word, 9, -1);
            Put(row, on, right - 3, -1);
            if (live)
            {
                Click(back, delegate { c.Step(-1); });
                Click(on, delegate { c.Step(1); });
                Click(word, delegate { c.Step(1); });
            }
            else row.Opacity = 0.45;
            return row;
        }

        /// <summary>The room the longest value of any of these needs.</summary>
        static int ValueRoom(IEnumerable<Choice> cs) { return cs.Max(c => c.Values.Max(v => Span(v))); }

        /// <summary>"label ... ◀ value ▶" across w art pixels: the label on the left, the cycler on the right.</summary>
        static Canvas CyclerRow(Choice c, double w, Brush label, Brush value, bool live, int val = -1)
        {
            Canvas row = new Canvas { Width = Px.S(w), Height = Px.S(9) };
            Say(row, c.Label, 0, 1, label);
            Canvas cyc = Cycler(c, value, live, val < 0 ? ValueRoom(new[] { c }) : val);
            Put(row, cyc, w - cyc.Width / Px.U, 0);
            return row;
        }

        /// <summary>A text box on a sign: the box itself holds the words and the caret, see-through, and an Echo draws them light with a dark edge.</summary>
        Canvas Writing(TextBox box, string hint, double w)
        {
            Canvas c = new Canvas { Width = Px.S(w), Height = Px.S(10) };
            box.FontFamily = Words.Face;
            box.FontSize = Px.S(Body);
            box.Foreground = Brushes.Transparent;
            box.CaretBrush = White;
            box.SelectionBrush = White;
            box.SelectionOpacity = 0.35;
            box.Background = Brushes.Transparent;
            box.BorderThickness = new Thickness(0);
            box.Padding = new Thickness(0);
            box.Margin = new Thickness(0);
            box.CharacterCasing = CharacterCasing.Normal;
            box.TextAlignment = TextAlignment.Left;
            box.HorizontalAlignment = HorizontalAlignment.Left;
            box.VerticalAlignment = VerticalAlignment.Top;
            box.VerticalContentAlignment = VerticalAlignment.Top;
            box.Opacity = 1;
            box.RenderTransform = null;
            box.Width = Px.S(w);
            box.Height = Px.S(10);
            box.Cursor = Cursors.IBeam;
            Px.Crisp(box);
            Echo echo = new Echo(box, hint, White, Cream, Edge);
            echo.Width = Px.S(w + 2);
            echo.Height = Px.S(12);
            // The box goes in first, so it is laid out before the echo draws and asks it where the letters go
            // (otherwise every redraw after the first put the letters one art pixel left of the caret). It still draws on top.
            Put(c, box, 0, 0);
            Put(c, echo, -1, -1);
            Panel.SetZIndex(box, 1);
            echoes[box] = echo;
            if (hooked.Add(box))
            {
                box.TextChanged += delegate { Redraw(box); };
                box.SelectionChanged += delegate { Redraw(box); };
                box.AddHandler(ScrollViewer.ScrollChangedEvent, new ScrollChangedEventHandler(delegate { Redraw(box); }));
            }
            return c;
        }

        void Redraw(TextBox box)
        {
            Echo e;
            if (echoes.TryGetValue(box, out e)) e.InvalidateVisual();
        }

        // =====================================================================
        // The list page
        // =====================================================================

        const int HeadH = 42;   // the heading card: the day (capitals 14 tall), then the date and how it is going

        int ListPage(int y)
        {
            bool today = p.IsToday;
            y += 2;

            // The heading: ◀ Today ▶ big, and "Mon 7 Dec · 2 left · 3 paws" under it in muted brown.
            Canvas head = Plaque(Room, HeadH);
            Centre(head, p.DayTitle, 0, Room, 7, Ink, null, Big);
            string sub = p.DayDate + " · " + p.Status;
            int paws = today ? p.PawsToday : 0;
            if (paws > 0)
            {
                string more = sub + " · " + paws + (paws == 1 ? " paw" : " paws");
                if (Span(more) <= Room - 40) sub = more;
            }
            Centre(head, sub, 0, Room, 27, Muted);
            // The arrows level with the middle of the heading's capitals (rows 7 to 20), 9 in from each side.
            Canvas back = Box(12, 15), next = Box(12, 15);
            Put(back, Pic(BigBack, Ink), 3, 2);
            Put(next, Pic(BigOn, Ink), 3, 2);
            Put(head, back, 9 - 3, 8 - 2);
            Put(head, next, Room - 9 - 6 - 3, 8 - 2);
            if (p.CanShift(-1)) Click(back, delegate { p.ShiftDay(-1); }); else back.Opacity = 0.35;
            if (p.CanShift(1)) Click(next, delegate { p.ShiftDay(1); }); else next.Opacity = 0.35;
            Add(head, X0, y);
            y += HeadH + Gap;

            // Everything ticked off: the real Dora, very proud.
            FrameworkElement photo = today ? p.Reward() : null;
            if (photo != null)
            {
                FrameworkElement frame = Looks.Nine("castle_plaque.png", new Thickness(6, 5, 6, 5), 0, 0, photo);
                frame.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                int fw = (int)Math.Ceiling(frame.DesiredSize.Width / Px.U - 0.01), fh = (int)Math.Ceiling(frame.DesiredSize.Height / Px.U - 0.01);
                Canvas reward = Box(Room, fh);
                Put(reward, frame, 0, 0);
                int textX = fw + Gap;
                Canvas words = Plaque(Room - textX, fh);
                List<string> lines = Wrap("The real Dora is very proud of you", Room - textX - 18, 3);
                int top = (fh - (14 + 6 + 11 * lines.Count - 4)) / 2;
                Say(words, "You did it!", 9, top, Red, null, Big);
                for (int i = 0; i < lines.Count; i++) Say(words, lines[i], 9, top + 20 + 11 * i, Ink);
                Put(reward, words, textX, 0);
                Add(reward, X0, y);
                y += fh + Gap;
            }

            IList<TaskItem> tasks = p.Tasks;
            int hang;
            if (tasks.Count == 0)
            {
                Canvas line = Plaque(Room, 22);
                Centre(line, today ? "A free day! What's first?" : "Nothing here yet", 0, Room, 7, Muted);
                Add(line, X0, y);
                y += 22;
                hang = y;
            }
            else
            {
                // Below the cards the page has a fixed height (the sign and the when / repeat card); the tasks get
                // what is left of the screen, and past that they show a few at a time and scroll with the wheel.
                if (firstsDay != p.Day) { firsts.Remove(PanelWindow.Page.List); firstsDay = p.Day; }
                int after = 10 + 22 + Gap + FormH;
                List<FrameworkElement> plaques = tasks.Select(t => (FrameworkElement)TaskPlaque(t)).ToList();
                // However short the screen, the room holds the tallest plaque between the two "more" tags.
                int room = Math.Max(Tallest(plaques) + 2 * MoreH, Limit() - after - y);
                y += Stack(plaques, 2, room, PanelWindow.Page.List, y);
                hang = y;
            }

            // The new-task sign, hanging on two chains.
            const int signW = 196;
            int signX = X0 + (Room - signW) / 2, signY = hang + 10;
            Add(Chains(signW - 33, signY + 2 - hang), signX + 14, hang);
            Canvas sign = Sign(signW, 22);
            Put(sign, Writing(p.NewTask, "New task…", signW - 16), 8, 7);
            Add(sign, signX, signY);
            y = signY + 22 + Gap;

            // When ◀ In 15 min ▶ and Repeat ◀ Just once ▶, on one card: labels muted on the left, values dark on the right.
            Canvas form = Plaque(Room, FormH);
            Choice when = p.When, again = p.Repeat;
            int vw = ValueRoom(new[] { when, again });
            Put(form, CyclerRow(when, Room - 18, Muted, Ink, true, vw), 9, 7);
            Put(form, CyclerRow(again, Room - 18, Muted, Ink, true, vw), 9, 20);
            Add(form, X0, y);
            return y + FormH;
        }

        const int FormH = 36;   // two cycler rows, 13 apart, 3 clear above and below their capitals

        /// <summary>
        /// One task on a stone plaque, 11 tall a line: the coin slot (click to tick it off), the words (two lines at most; struck through
        /// and faded when done), the time on a dark plate, the repeat in red underneath, and an × at the corner while the
        /// mouse is over it.
        /// </summary>
        Canvas TaskPlaque(TaskItem item)
        {
            bool done = p.IsDone(item);
            string time = p.TimeText(item);
            int plateW = Span(time) + 10;
            int textW = Room - 24 - 8 - plateW - 6;
            List<string> lines = Wrap(Theme.Sentence(item.Text), textW, 2);
            string repeat = p.RepeatText(item);
            if (repeat.Length > 0 && Span(repeat) > textW && repeat.StartsWith("Back ")) repeat = Theme.Sentence(repeat.Substring(5));
            if (repeat.Length > 0 && Span(repeat) > textW) repeat = Wrap(repeat, textW, 1)[0];
            int rows = lines.Count + (repeat != "" ? 1 : 0);
            int h = 11 + 11 * rows;
            Canvas c = Plaque(Room, h);

            // The slot: an empty hole, or a gold coin once done (they share an outline, so they swap in place).
            Canvas slot = Box(16, 16);
            Put(slot, Looks.Image(done ? "castle_coin.png" : "castle_hole.png"), 2, 2);
            Put(c, slot, 7 - 2, 5 - 2);
            if (p.IsToday) Click(slot, delegate { p.Toggle(item); });
            else slot.Opacity = 0.4;

            for (int i = 0; i < lines.Count; i++)
            {
                Words w = Say(c, lines[i], 24, 7 + 11 * i, done ? Faded : Ink);
                w.Strike = done;
            }
            if (repeat != "") Say(c, repeat, 24, 7 + 11 * lines.Count, done ? Faded : Red);

            // The time on its dark slate plate, level with the first line.
            Canvas plate = Box(plateW, 13);
            Put(plate, Looks.Nine("castle_plate.png", new Thickness(3, 3, 3, 3), plateW, 13, null), 0, 0);
            Say(plate, time, 5, 3, done ? Faded : Cream);
            Put(c, plate, Room - 8 - plateW, 5);

            // The × to throw it away, only under the mouse.
            Canvas x = Box(11, 11);
            Put(x, Looks.Image("icon_x.png"), 2, 2);
            x.Visibility = Visibility.Hidden;
            Put(c, x, Room - 9, -4);
            Click(x, delegate { p.Remove(item); });
            c.MouseEnter += delegate { x.Visibility = Visibility.Visible; };
            c.MouseLeave += delegate { x.Visibility = Visibility.Hidden; };
            return c;
        }

        /// <summary>Breaks words into lines at most "width" art pixels wide, at most "most" lines; a cut-off end gets "…".</summary>
        static List<string> Wrap(string text, int width, int most)
        {
            List<string> lines = new List<string>();
            string line = "";
            foreach (string part in text.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string word = part;
                string longer = line == "" ? word : line + " " + word;
                if (Span(longer) <= width) { line = longer; continue; }
                if (line != "") { lines.Add(line); line = ""; }
                // A word wider than a line is cut where the line ends.
                while (Span(word) > width)
                {
                    int cut = word.Length - 1;
                    while (cut > 1 && Span(word.Substring(0, cut)) > width) cut--;
                    lines.Add(word.Substring(0, cut));
                    word = word.Substring(cut);
                }
                line = word;
            }
            if (line != "" || lines.Count == 0) lines.Add(line);
            if (lines.Count <= most) return lines;
            List<string> keep = lines.Take(most).ToList();
            string last = keep[most - 1];
            while (last.Length > 0 && Span(last + "…") > width) last = last.Substring(0, last.Length - 1).TrimEnd();
            keep[most - 1] = last + "…";
            return keep;
        }

        // =====================================================================
        // The focus page
        // =====================================================================

        int FocusPage(int y)
        {
            bool on = p.Focusing;
            y += 2;
            // One card: the countdown big (red while it runs), what it is for under it, then how long.
            List<string> hint = Wrap(p.FocusHint, Room - 18, 2);
            int hintY = 7 + 21 + 6, lengthY = hintY + 11 * hint.Count + 5;
            int cardH = lengthY + 1 + 7 + 2 + 6;
            Canvas card = Plaque(Room, cardH);
            Words big = Centre(card, p.FocusClock, 0, Room, 7, on ? Red : Ink, null, Huge);
            p.EveryTick(delegate { big.Text = p.FocusClock; });
            for (int i = 0; i < hint.Count; i++) Centre(card, hint[i], 0, Room, hintY + 11 * i, Muted);
            Put(card, CyclerRow(p.FocusLength, Room - 18, Muted, Ink, !on), 9, lengthY);
            Add(card, X0, y);
            y += cardH + Gap;

            // Start (a play arrow) or Stop (a square), a stone button the width of the card.
            FrameworkElement go = Button(on ? "Stop" : "Start", Room, on ? StopIcon : PlayIcon,
                delegate { if (p.Focusing) p.StopFocus(); else p.StartFocus(); });
            Add(go, X0, y);
            return y + 22;
        }

        static readonly string[] StopIcon = { "XXXXXXX", "XXXXXXX", "XXXXXXX", "XXXXXXX", "XXXXXXX", "XXXXXXX", "XXXXXXX" };
        static readonly string[] PlayIcon = { "XX.....", "XXXX...", "XXXXXX.", "XXXXXXX", "XXXXXX.", "XXXX...", "XX....." };

        // =====================================================================
        // The settings page
        // =====================================================================

        int SettingsPage(int y)
        {
            y += 2;
            // Look: the two looks to pick from, side by side.
            List<FrameworkElement> picks = new List<FrameworkElement>();
            foreach (Theme look in Theme.All)
            {
                Theme pick = look;
                FrameworkElement f = Ui.LookPick(pick, Store.Data.Look == pick.Name, delegate { p.SetLook(pick.Name); }, Ink, null);
                f.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                picks.Add(f);
            }
            int[] pw = picks.Select(f => (int)Math.Ceiling(f.DesiredSize.Width / Px.U - 0.01)).ToArray();
            int ph = picks.Max(f => (int)Math.Ceiling(f.DesiredSize.Height / Px.U - 0.01));
            int lookH = 20 + ph + 6;
            Canvas looks = Plaque(Room, lookH);
            Say(looks, "Look", 9, 7, Red);
            int gap = 6, from = (Room - (pw.Sum() + gap * (pw.Length - 1))) / 2;
            for (int i = 0; i < picks.Count; i++)
            {
                Put(looks, picks[i], from, 19);
                from += pw[i] + gap;
            }
            // Every card goes in one stack, so on a short screen they show a few at a time and scroll.
            List<FrameworkElement> rows = new List<FrameworkElement> { looks };

            // Dora is ◀ Awake ▶ and the rest, on one card, 13 apart; the quick key under them, if it works.
            IList<Choice> choices = p.Settings;
            string key = p.KeyHint;
            int lines = choices.Count + (key != "" ? 1 : 0);
            Canvas set = Plaque(Room, 23 + 13 * lines);
            Say(set, "Dora", 9, 7, Red);
            int vw = ValueRoom(choices);
            for (int i = 0; i < choices.Count; i++) Put(set, CyclerRow(choices[i], Room - 18, Muted, Ink, true, vw), 9, 20 + 13 * i);
            if (key != "") Say(set, key, 9, 21 + 13 * choices.Count, Muted);
            rows.Add(set);

            // What the paws write on a break walk, on a wooden sign hanging from the card above (chains 10 long).
            Canvas walk = Box(Room, 8 + 22 + 2);
            Put(walk, Chains(Room - 33, 12), 14, -2);
            Canvas sign = Sign(Room, 22);
            Put(sign, Writing(p.WalkText, "What the paws write", Room - 16), 8, 7);
            Put(walk, sign, 0, 8);
            rows.Add(walk);

            // Walk now and Quit Dora: two stone buttons.
            const int half = (Room - Gap) / 2;
            Canvas buttons = Box(Room, 22);
            Put(buttons, Button("Walk now", half, null, p.WalkNow), 0, 0);
            Put(buttons, Button("Quit Dora", half, null, p.Quit), Room - half, 0);
            rows.Add(buttons);

            int room = Math.Max(Tallest(rows) + 2 * MoreH, Limit() - y);
            return y + Stack(rows, Gap, room, PanelWindow.Page.Settings, y);
        }

        /// <summary>A stone plaque with dark words in the middle (after a little picture, if any) that does something when clicked; red under the mouse.</summary>
        static FrameworkElement Button(string text, int w, string[] icon, Action click)
        {
            Canvas c = Plaque(w, 22);
            int iw = icon == null ? 0 : icon[0].Length + 5, x = (w - iw - Span(text)) / 2;
            PatternView pic = null;
            if (icon != null)
            {
                pic = Art.Picture(icon, new Dictionary<char, Brush> { { 'X', Ink } });
                Put(c, pic, x, 7);
            }
            Words words = Say(c, text, x + iw, 7, Ink);
            c.MouseEnter += delegate { words.Ink = Red; if (pic != null) pic.Map = new Dictionary<char, Brush> { { 'X', Red } }; };
            c.MouseLeave += delegate { words.Ink = Ink; if (pic != null) pic.Map = new Dictionary<char, Brush> { { 'X', Ink } }; };
            return Click(c, click);
        }

        // =====================================================================
        // The castle picture, and the opening animation
        // =====================================================================

        /// <summary>The picture of the castle shell and everything the opening animation needs.</summary>
        class Shell
        {
            public int H;
            public int[] Pixels;                // the finished castle, W x H, straight BGRA
            public BitmapSource Full;
            public Image Picture;
            public List<FrameworkElement> Pops;
            public List<Cell> Cells;
            public WriteableBitmap Frame;
            public int[] Work;
        }

        class Cell { public int X, Y, Wd, Ht; public double At; public bool Ground; }

        static readonly Dictionary<int, Shell> shells = new Dictionary<int, Shell>();

        /// <summary>The castle with "wall" art pixels of wall between the top and the plinth, as one picture.</summary>
        static Shell Compose(int wall)
        {
            Shell s;
            if (shells.TryGetValue(wall, out s))
                return new Shell { H = s.H, Pixels = s.Pixels, Full = s.Full, Cells = s.Cells };
            int h = TopH + wall + BaseH;
            int[] px = new int[W * h];
            if (!Draw(px, h, "castle_top.png", 0)) FallbackTop(px, h);
            for (int y = TopH; y < TopH + wall; y += Course)
                if (!Draw(px, Math.Min(h, TopH + wall), "castle_wall.png", y)) Bricks(px, h, TopH, wall);
            if (!Draw(px, h, "castle_base.png", TopH + wall)) Bricks(px, h, TopH + wall, BaseH);
            BitmapSource full = BitmapSource.Create(W, h, 96, 96, PixelFormats.Bgra32, null, px, W * 4);
            full.Freeze();
            s = new Shell { H = h, Pixels = px, Full = full, Cells = Cells(px, h) };
            if (shells.Count > 40) shells.Clear();
            shells[wall] = s;
            return new Shell { H = s.H, Pixels = s.Pixels, Full = s.Full, Cells = s.Cells };
        }

        /// <summary>Copies a part onto the picture at y, keeping above "limit". False if the part is missing.</summary>
        static bool Draw(int[] px, int limit, string file, int top)
        {
            int w, h;
            int[] src = Looks.PixelsOf(file, out w, out h);
            if (src == null) return false;
            for (int y = 0; y < h && top + y < limit; y++)
                for (int x = 0; x < w && x < W; x++)
                    Over(px, (top + y) * W + x, src[y * w + x]);
            return true;
        }

        /// <summary>Lays a straight-alpha pixel over another.</summary>
        static void Over(int[] dst, int i, int c)
        {
            int a = (c >> 24) & 255;
            if (a == 0) return;
            if (a == 255) { dst[i] = c; return; }
            int d = dst[i], da = (d >> 24) & 255;
            int oa = a + da * (255 - a) / 255;
            if (oa == 0) return;
            int r = (((c >> 16) & 255) * a + ((d >> 16) & 255) * da * (255 - a) / 255) / oa;
            int g = (((c >> 8) & 255) * a + ((d >> 8) & 255) * da * (255 - a) / 255) / oa;
            int b = ((c & 255) * a + (d & 255) * da * (255 - a) / 255) / oa;
            dst[i] = (oa << 24) | (r << 16) | (g << 8) | b;
        }

        // While a part is missing, plain bricks stand in for it.
        const int BrickFill = unchecked((int)0xFFD9803C), BrickMortar = unchecked((int)0xFF6B3A1E), Roofing = unchecked((int)0xFFC23B2E);

        static void Bricks(int[] px, int limit, int top, int tall)
        {
            for (int y = top; y < top + tall && y < limit; y++)
                for (int x = 0; x < W; x++)
                {
                    int row = (y - TopH + 600) / 6, ox = row % 2 == 0 ? 0 : 6;
                    bool mortar = (y - TopH + 600) % 6 == 5 || (x + ox) % 12 == 11 || x == 0 || x == W - 1;
                    px[y * W + x] = mortar ? BrickMortar : BrickFill;
                }
        }

        static void FallbackTop(int[] px, int h)
        {
            Bricks(px, h, WallTop, TopH - WallTop);
            for (int y = RoofBottom; y < WallTop; y++)
                for (int x = 0; x < W; x++)
                {
                    bool tower = x < TowerW || x >= W - TowerW, merlon = y >= 37 && (x - X0) % 12 < 7;
                    if (tower || merlon) px[y * W + x] = (x % 11 == 10 || y % 6 == 5) ? BrickMortar : BrickFill;
                }
            for (int y = 4; y < RoofBottom; y++)
            {
                int half = (y - 4) / 2 + 1;
                for (int x = 11 - half; x < 11 + half; x++)
                {
                    px[y * W + x] = Roofing;
                    px[y * W + W - 1 - x] = Roofing;
                }
            }
        }

        /// <summary>
        /// The bricks the opening animation builds, bottom row first: whole brick courses across the wall and the plinth,
        /// and everything in the middle of the top part (the battlements and the plaque). The towers and roofs above the wall move on their own.
        /// </summary>
        static List<Cell> Cells(int[] px, int h)
        {
            List<Cell> cells = new List<Cell>();
            List<int> tops = new List<int>();
            for (int k = -10; TopH + 6 * k < h; k++) if (TopH + 6 * k + 6 > 0) tops.Add(TopH + 6 * k);
            int rows = tops.Count;
            const double end = 0.62, each = 0.08, sweep = 0.05;
            double step = (end - each - sweep) / Math.Max(1, rows - 1);
            for (int r = 0; r < rows; r++)
            {
                int y0 = Math.Max(0, tops[r]), y1 = Math.Min(h, tops[r] + 6);
                int k = (tops[r] - TopH) / 6;
                bool a = ((k % 2) + 2) % 2 == 0;
                int fromBottom = rows - 1 - r;
                List<int> edges = new List<int>();
                // The towers in two halves each, the wall in bricks 12 wide, every other row shifted by 6.
                edges.Add(0); edges.Add(11); edges.Add(TowerW);
                for (int x = a ? X0 + 12 : X0 + 6; x < W - TowerW; x += 12) edges.Add(x);
                edges.Add(W - TowerW); edges.Add(W - 11); edges.Add(W);
                for (int i = 0; i + 1 < edges.Count; i++)
                {
                    int x0 = edges[i], x1 = edges[i + 1];
                    bool tower = x0 < TowerW || x0 >= W - TowerW;
                    int cy0 = tower ? Math.Max(y0, WallTop) : y0;
                    if (cy0 >= y1 || x1 <= x0) continue;
                    if (!Solid(px, x0, cy0, x1 - x0, y1 - cy0)) continue;
                    cells.Add(new Cell
                    {
                        X = x0, Y = cy0, Wd = x1 - x0, Ht = y1 - cy0, Ground = fromBottom == 0,
                        At = fromBottom * step + sweep * x0 / W
                    });
                }
            }
            return cells;
        }

        static bool Solid(int[] px, int x, int y, int w, int h)
        {
            for (int j = y; j < y + h; j++)
                for (int i = x; i < x + w; i++)
                    if (((px[j * W + i] >> 24) & 255) > 0) return true;
            return false;
        }

        // The timing of the opening, in seconds.
        const double CellTime = 0.08, TowerFrom = 0.56, TowerTime = 0.22, RoofFrom = 0.74, RoofTime = 0.24, PopFrom = 0.96, PopTime = 0.08;

        /// <summary>
        /// The castle builds itself up out of the taskbar brick by brick, bottom row first (with a puff of dust at the bottom),
        /// the towers rise, the roofs drop in with a little bounce, and then the window, plaques, sign and blocks pop in.
        /// A pure function of t: 1 is the finished panel.
        /// </summary>
        public void Intro(FrameworkElement built, double t)
        {
            Shell s = built == null ? null : built.Tag as Shell;
            if (s == null) return;
            if (t >= 1)
            {
                s.Picture.Source = s.Full;
                foreach (FrameworkElement e in s.Pops) { e.Opacity = 1; e.RenderTransform = null; }
                return;
            }
            double sec = Math.Max(0, t) * IntroSeconds;
            if (s.Frame == null)
            {
                s.Frame = new WriteableBitmap(W, s.H, 96, 96, PixelFormats.Bgra32, null);
                s.Work = new int[W * s.H];
            }
            Frame(s, sec);
            s.Frame.WritePixels(new Int32Rect(0, 0, W, s.H), s.Work, W * 4, 0);
            s.Picture.Source = s.Frame;

            int n = s.Pops.Count;
            double gap = n > 1 ? Math.Min(0.03, 0.16 / (n - 1)) : 0;
            for (int i = 0; i < n; i++)
            {
                FrameworkElement e = s.Pops[i];
                double q = (sec - PopFrom - i * gap) / PopTime;
                e.Opacity = q < 0 ? 0 : 1;
                int drop = q < 0 || q >= 1 ? 0 : (int)Math.Round(3 * (1 - q));
                e.RenderTransform = drop == 0 ? null : new TranslateTransform(0, Px.S(drop));
            }
        }

        static readonly int Dust = unchecked((int)0xFFFFFFFF);

        /// <summary>The castle shell sec seconds into the opening.</summary>
        static void Frame(Shell s, double sec)
        {
            int[] f = s.Work, full = s.Pixels;
            int h = s.H;
            Array.Clear(f, 0, f.Length);
            // The bricks, each popping up 4 pixels into place.
            foreach (Cell c in s.Cells)
            {
                double q = (sec - c.At) / CellTime;
                if (q < 0) continue;
                int lift = q >= 1 ? 0 : (int)Math.Round(4 * (1 - q) * (1 - q));
                Blit(full, f, h, c.X, c.Y, c.Wd, c.Ht, lift, h);
            }
            // A little dust where the bottom row lands.
            foreach (Cell c in s.Cells)
            {
                if (!c.Ground) continue;
                double since = sec - c.At - CellTime;
                if (since < 0 || since > 0.12) continue;
                int up = since < 0.06 ? 0 : 1;
                Dot(f, h, c.X - 1, h - 2 - up);
                Dot(f, h, c.X + c.Wd, h - 3 - up);
                if (c.X % 24 == 0) Dot(f, h, c.X + c.Wd / 2, h - 4 - up);
            }
            // The towers rise out of the wall...
            double tq = Ease((sec - TowerFrom) / TowerTime);
            if (sec > TowerFrom)
            {
                int down = (int)Math.Round((1 - tq) * (WallTop - RoofBottom));
                Blit(full, f, h, 0, RoofBottom, TowerW, WallTop - RoofBottom, down, WallTop);
                Blit(full, f, h, W - TowerW, RoofBottom, TowerW, WallTop - RoofBottom, down, WallTop);
            }
            // ...and the roofs and pennants drop onto them with a 2-pixel bounce.
            if (sec > RoofFrom)
            {
                double rq = Math.Min(1, (sec - RoofFrom) / RoofTime);
                int shift;
                if (rq < 0.55) shift = -(int)Math.Round(28 * (1 - rq / 0.55) * (1 - rq / 0.55));
                else if (rq < 0.65) shift = 1;
                else if (rq < 0.8) shift = 2;
                else if (rq < 0.9) shift = 1;
                else shift = 0;
                Blit(full, f, h, 0, 0, TowerW, RoofBottom, shift, WallTop);
                Blit(full, f, h, W - TowerW, 0, TowerW, RoofBottom, shift, WallTop);
            }
        }

        static double Ease(double q)
        {
            q = Math.Max(0, Math.Min(1, q));
            return 1 - (1 - q) * (1 - q);
        }

        /// <summary>Copies a rectangle of the finished castle into the frame, "down" pixels lower, nothing at or below "floor".</summary>
        static void Blit(int[] src, int[] dst, int h, int x, int y, int w, int ht, int down, int floor)
        {
            for (int j = 0; j < ht; j++)
            {
                int ty = y + j + down;
                if (ty < 0 || ty >= h || ty >= floor) continue;
                int si = (y + j) * W + x, di = ty * W + x;
                for (int i = 0; i < w; i++) Over(dst, di + i, src[si + i]);
            }
        }

        static void Dot(int[] f, int h, int x, int y)
        {
            if (x >= 0 && x < W && y >= 0 && y < h) f[y * W + x] = Dust;
        }

        // =====================================================================
        // Words
        // =====================================================================

        /// <summary>
        /// One line of Dora Pixel Bold on whole art pixels, in one colour, with a dark edge and drop shadow (the 16-bit
        /// style, for words on wood) when it has one. At "size" 10 one font pixel is one art pixel: capitals 7 tall,
        /// descenders 2 more; 20 and 30 draw each font pixel 2 or 3 art pixels square. The element's top-left corner is
        /// the top of the capitals and the first glyph pixel, less the edge.
        /// </summary>
        public class Words : FrameworkElement
        {
            string text;
            readonly double size;
            readonly int thick;
            readonly Brush edge;
            Brush ink;
            bool strike;

            /// <summary>The letters: Dora Pixel Bold, or Dora Pixel if the bold one is missing.</summary>
            public static FontFamily Face { get { return Px.Bold ?? Px.Font; } }

            static readonly Dictionary<string, int> widths = new Dictionary<string, int>();

            /// <summary>The width of a line, from its first glyph pixel to its last, in art pixels.</summary>
            public static int Wide(string s, double size)
            {
                if (string.IsNullOrEmpty(s)) return 0;
                string key = size + "|" + s;
                int w;
                if (widths.TryGetValue(key, out w)) return w;
                // Every glyph's advance is its width plus one clear column, so the last one is taken off.
                double ink = Art.Letters(s, size, Brushes.Black, Face).Width / Px.U;
                w = Math.Max(0, (int)Math.Round(ink - size / 10));
                if (widths.Count > 4000) widths.Clear();
                widths[key] = w;
                return w;
            }

            public Words(string text, double size, Brush ink, Brush edge, int thick)
            {
                this.text = text ?? "";
                this.size = size;
                this.ink = ink;
                this.edge = edge;
                this.thick = thick;
                IsHitTestVisible = false;
                SnapsToDevicePixels = true;
                Px.Crisp(this);
                Resize();
            }

            void Resize()
            {
                Width = Px.S(Wide(text, size) + 2 * thick);
                Height = Px.S(Math.Round(size * 0.9) + 2 * thick);
            }

            public string Text
            {
                set
                {
                    if (text == value) return;
                    text = value ?? "";
                    Resize();
                    InvalidateVisual();
                }
            }

            public Brush Ink { set { ink = value; InvalidateVisual(); } }

            /// <summary>A line through the middle of the small letters (a done task).</summary>
            public bool Strike { set { strike = value; InvalidateVisual(); } }

            protected override void OnRender(DrawingContext d)
            {
                // The font's ascent is 8/10 of its size and capitals 7/10, so the line box starts a tenth above the capitals.
                Art.EdgedText(d, text, size, thick, thick - size / 10, Math.Max(1, thick), ink, edge, Face);
                if (strike && text.Length > 0)
                {
                    double px = size / 10;
                    Art.Dot(d, ink, thick - px, thick + 4 * px, Wide(text, size) + 2 * px, px);
                }
            }
        }

        /// <summary>
        /// Draws what is typed in a text box in Dora Pixel Bold with a dark edge (or the hint while it is empty).
        /// The box itself stays on top, see-through, so its caret and selection line up with these letters.
        /// </summary>
        class Echo : FrameworkElement
        {
            readonly TextBox box;
            readonly string hint;
            readonly Brush ink, soft, edge;

            public Echo(TextBox box, string hint, Brush ink, Brush soft, Brush edge)
            {
                this.box = box;
                this.hint = hint;
                this.ink = ink;
                this.soft = soft;
                this.edge = edge;
                IsHitTestVisible = false;
                ClipToBounds = true;
                SnapsToDevicePixels = true;
                Px.Crisp(this);
            }

            protected override void OnRender(DrawingContext d)
            {
                double x = 0, y = 0;
                try
                {
                    Rect r = box.GetRectFromCharacterIndex(0);
                    if (!r.IsEmpty && !double.IsNaN(r.Left) && !double.IsInfinity(r.Left))
                    {
                        x = Math.Round(r.Left / Px.U);
                        y = Math.Round(r.Top / Px.U);
                    }
                }
                catch (Exception) { }
                string text = box.Text;
                bool empty = text == "";
                Art.EdgedText(d, empty ? hint : text, Body, x + 1, y + 1, 1, empty ? soft : ink, edge, Words.Face);
            }
        }
    }
}
