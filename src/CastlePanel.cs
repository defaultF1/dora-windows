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
    /// Inside the wall: Dora's yard through an arched window, the day, the tasks on stone plaques, a wooden sign
    /// to write a new one, and three brick blocks at the bottom left to change page.
    /// Everything is in art pixels; all words are arcade capitals.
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
        static readonly Brush White = Px.B("#FFFFFF"), Edge = Px.B("#2E1C10"), Gold = Px.B("#FCE760"),
            Faded = Px.B("#CFC4BE"), FadedGold = Px.B("#CDBE7E"),       // a done task: the same letters, gone quiet
            Cream = Px.B("#F7E3C0"), Stone = Px.B("#8F8A83"), StoneEdge = Px.B("#4A4540");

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

        /// <summary>Words left to right from x, with the glyphs starting at x (the dark edge sits one pixel outside).</summary>
        static Words Say(Canvas c, string text, double x, double y, Brush ink)
        {
            Words w = new Words(text, 8, ink, Edge, 1);
            Put(c, w, x - 1, y - 1);
            return w;
        }

        /// <summary>The width of a line of arcade letters, from the first glyph pixel to the last.</summary>
        static int Span(string s) { return s.Length == 0 ? 0 : s.Length * 8 - 1; }

        static string Up(string s) { return (s ?? "").ToUpperInvariant(); }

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

        /// <summary>PAWS x4 on the stone plaque on the battlements: the paws earned this week (8 letters fit).</summary>
        void PawsWords()
        {
            int n = Math.Min(p.WeekPaws, 99);
            string s = "PAWS x" + n;
            int x = PawsFace.X + (PawsFace.Width - Span(s) + 1) / 2, y = PawsFace.Y + 2;
            Words w = new Words(s, 8, White, Edge, 1);
            Add(w, x - 1, y - 1);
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

        const int MoreH = 12;   // a "▲ 3 MORE" line: 9 tall with its edge, then 3 of air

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
                if (below > 0) Put(area, MoreLine(false, below), 0, room - 9);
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

        /// <summary>"▲ 3 MORE" or "▼ 3 MORE", white with the dark edge, in the middle of the room.</summary>
        static Canvas MoreLine(bool up, int count)
        {
            string s = count + " MORE";
            Canvas line = Box(Room, 9);
            line.IsHitTestVisible = false;
            int x = (Room - (9 + 4 + Span(s))) / 2;
            Put(line, Art.Picture(up ? UpArrow : DownArrow, new Dictionary<char, Brush> { { 'O', Edge }, { 'X', White } }), x, 2);
            Say(line, s, x + 13, 1, White);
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
        /// The value gets room for the longest one, so the arrows stay put.
        /// </summary>
        static Canvas Cycler(Choice c, Brush ink, bool live)
        {
            // The left arrow fills x0-6, the value's letters start at x11 (4 clear columns), then 4 clear columns and the right arrow.
            int chars = c.Values.Max(s => s.Length);
            int val = chars * 8 - 1;
            int right = 11 + val + 4;
            int wide = right + 7;
            Canvas row = new Canvas { Width = Px.S(wide), Height = Px.S(9) };
            Canvas back = Box(11, 11), on = Box(11, 11), word = Box(val + 4, 11);
            Put(back, Looks.Image("icon_left.png"), 2, 1);
            Put(on, Looks.Image("icon_right.png"), 2, 1);
            string v = Up(c.Text);
            Say(word, v, 2 + (val - Span(v) + 1) / 2, 2, ink);
            Put(row, back, -2, -1);
            Put(row, word, 9, -1);
            Put(row, on, right - 2, -1);
            if (live)
            {
                Click(back, delegate { c.Step(-1); });
                Click(on, delegate { c.Step(1); });
                Click(word, delegate { c.Step(1); });
            }
            else row.Opacity = 0.45;
            return row;
        }

        /// <summary>"label ... ◀ value ▶" across w art pixels: the label on the left, the cycler on the right.</summary>
        static Canvas CyclerRow(Choice c, double w, Brush label, Brush value, bool live)
        {
            Canvas row = new Canvas { Width = Px.S(w), Height = Px.S(9) };
            Say(row, Up(c.Label), 1, 1, label);
            Canvas cyc = Cycler(c, value, live);
            Put(row, cyc, w - cyc.Width / Px.U, 0);
            return row;
        }

        /// <summary>A text box on a sign: the box itself holds the words and the caret, see-through, and an Echo draws them in arcade capitals.</summary>
        Canvas Writing(TextBox box, string hint, double w)
        {
            Canvas c = new Canvas { Width = Px.S(w), Height = Px.S(10) };
            box.FontFamily = Px.Arcade;
            box.FontSize = Px.S(8);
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
            Echo echo = new Echo(box, Up(hint), White, Cream, Edge);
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

        int ListPage(int y)
        {
            bool today = p.IsToday;

            // ◀ TODAY, THU 3 DEC ▶, the arrows at the ends of the line.
            Canvas nav = Box(Room, 11);
            string day = Up(p.DayText);
            Say(nav, day, (Room - Span(day) + 1) / 2, 2, White);
            Canvas back = Box(13, 13), next = Box(13, 13);
            Put(back, Looks.Image("icon_left.png"), 3, 2);
            Put(next, Looks.Image("icon_right.png"), 3, 2);
            Put(nav, back, 3 - 3, 1 - 2);
            Put(nav, next, Room - 7 - 3, 1 - 2);
            if (p.CanShift(-1)) Click(back, delegate { p.ShiftDay(-1); }); else back.Opacity = 0.5;
            if (p.CanShift(1)) Click(next, delegate { p.ShiftDay(1); }); else next.Opacity = 0.5;
            Add(nav, X0, y + 2);
            y += 2 + 11;

            // The mood ("2 left today") on its own line, in gold.
            string mood = Up(p.Mood);
            Canvas moodLine = Box(Room, 9);
            Say(moodLine, mood, (Room - Span(mood) + 1) / 2, 1, Gold);
            Add(moodLine, X0, y + 2);
            y += 2 + 9 + 3;

            // Everything ticked off: the real Dora, very proud.
            FrameworkElement photo = today ? p.Reward() : null;
            if (photo != null)
            {
                Canvas reward = Box(Room, 66);
                Put(reward, Looks.Nine("castle_plaque.png", new Thickness(6, 5, 6, 5), 0, 0, photo), 0, 0);
                Say(reward, "YOU DID IT!", 76, 14, Gold);
                Say(reward, "THE REAL DORA IS", 76, 30, White);
                Say(reward, "VERY PROUD OF YOU", 76, 40, White);
                Add(reward, X0, y);
                y += 66 + 4;
            }

            IList<TaskItem> tasks = p.Tasks;
            int hang;
            if (tasks.Count == 0)
            {
                string none = today ? "A FREE DAY! WHAT'S FIRST?" : "NOTHING HERE YET";
                Canvas line = Box(Room, 9);
                Say(line, none, (Room - Span(none)) / 2, 1, White);
                Add(line, X0, y + 2);
                y += 2 + 9 + 2;
                hang = y;
            }
            else
            {
                // Below the plaques the page has a fixed height (the sign, the cyclers, the paws line); the plaques get
                // what is left of the screen, and past that they show a few at a time and scroll with the wheel.
                if (firstsDay != p.Day) { firsts.Remove(PanelWindow.Page.List); firstsDay = p.Day; }
                int after = 10 + 22 + 4 + 21 + (today ? 13 : 0);
                int room = Math.Max(22 + 2 * MoreH, Limit() - after - y);
                List<FrameworkElement> plaques = tasks.Select(t => (FrameworkElement)TaskPlaque(t)).ToList();
                y += Stack(plaques, 2, room, PanelWindow.Page.List, y);
                hang = y;
            }

            // The new-task sign, hanging on two chains.
            const int signW = 196;
            int signX = X0 + (Room - signW) / 2, signY = hang + 10;
            Add(Chains(signW - 33, signY + 2 - hang), signX + 14, hang);
            Canvas sign = Sign(signW, 22);
            Put(sign, Writing(p.NewTask, "new task", signW - 16), 8, 7);
            Add(sign, signX, signY);
            y = signY + 22 + 4;

            // WHEN ◀ IN 15 MIN ▶ and REPEAT ◀ JUST ONCE ▶
            Add(CyclerRow(p.When, Room - 8, White, Gold, true), X0 + 4, y);
            Add(CyclerRow(p.Repeat, Room - 8, White, Gold, true), X0 + 4, y + 12);
            y += 21;

            if (today)
            {
                string paws = Up(p.PawsLine);
                Canvas line = Box(Room, 9);
                Say(line, paws, (Room - Span(paws)) / 2, 1, Gold);
                Add(line, X0, y + 4);
                y += 4 + 9;
            }
            return y;
        }

        /// <summary>
        /// One task on a stone plaque: the coin slot (click to tick it off), the words (two lines at most, faded when done),
        /// the time on a dark plate, the repeat underneath, and an × at the corner while the mouse is over it.
        /// </summary>
        Canvas TaskPlaque(TaskItem item)
        {
            bool done = p.IsDone(item);
            List<string> lines = Wrap(Up(item.Text.Trim()), 17, 2);
            string repeat = Up(p.RepeatText(item));
            if (repeat.Length > 17 && repeat.StartsWith("BACK ")) repeat = repeat.Substring(5);
            if (repeat.Length > 17) repeat = Wrap(repeat, 17, 1)[0];
            int rows = lines.Count + (repeat != "" ? 1 : 0);
            int h = 12 + 10 * rows;
            Canvas c = Plaque(Room, h);

            // The slot: an empty hole, or a gold coin once done (they share an outline, so they swap in place).
            Canvas slot = Box(16, 16);
            Put(slot, Looks.Image(done ? "castle_coin.png" : "castle_hole.png"), 2, 2);
            Put(c, slot, 7 - 2, 5 - 2);
            if (p.IsToday) Click(slot, delegate { p.Toggle(item); });
            else slot.Opacity = 0.4;

            // The words, 17 letters a line so they never reach the plate. Done: the coin, and the words faded (never struck,
            // a line through arcade capitals reads as hyphens).
            for (int i = 0; i < lines.Count; i++) Say(c, lines[i], 24, 8 + 10 * i, done ? Faded : White);
            if (repeat != "") Say(c, repeat, 24, 8 + 10 * lines.Count, done ? FadedGold : Gold);

            // The time on its dark slate plate, level with the first line.
            string time = p.TimeText(item);
            int plateW = time.Length * 8 + 6;
            Canvas plate = Box(plateW, 12);
            Put(plate, Looks.Nine("castle_plate.png", new Thickness(3, 3, 3, 3), plateW, 12, null), 0, 0);
            Put(plate, new Words(time, 8, done ? Faded : White, null, 0), 4, 3);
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

        static string ellipsis;

        /// <summary>"…" when the arcade font has it, otherwise three dots.</summary>
        static string Ellipsis
        {
            get
            {
                if (ellipsis != null) return ellipsis;
                ellipsis = "...";
                try
                {
                    GlyphTypeface g;
                    if (new Typeface(Px.Arcade, FontStyles.Normal, FontWeights.Normal, FontStretches.Normal).TryGetGlyphTypeface(out g)
                        && g.CharacterToGlyphMap.ContainsKey(0x2026)) ellipsis = "…";
                }
                catch (Exception) { }
                return ellipsis;
            }
        }

        /// <summary>Breaks words into lines of at most "per" letters, at most "most" lines; a cut-off end gets "…".</summary>
        static List<string> Wrap(string text, int per, int most)
        {
            List<string> lines = new List<string>();
            string line = "";
            foreach (string part in text.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string word = part;
                while (word.Length > per)
                {
                    // A word longer than a line is cut where the line ends.
                    int room = line == "" ? per : per - line.Length - 1;
                    if (room < 3) { lines.Add(line); line = ""; room = per; }
                    lines.Add((line == "" ? "" : line + " ") + word.Substring(0, room));
                    line = "";
                    word = word.Substring(room);
                }
                if (line == "") line = word;
                else if (line.Length + 1 + word.Length <= per) line += " " + word;
                else { lines.Add(line); line = word; }
            }
            if (line != "" || lines.Count == 0) lines.Add(line);
            if (lines.Count <= most) return lines;
            List<string> cut = lines.Take(most).ToList();
            string last = cut[most - 1], end = Ellipsis;
            if (last.Length + end.Length > per) last = last.Substring(0, per - end.Length).TrimEnd();
            cut[most - 1] = last + end;
            return cut;
        }

        // =====================================================================
        // The focus page
        // =====================================================================

        int FocusPage(int y)
        {
            bool on = p.Focusing;
            // The big countdown, 24 art pixels tall, kept up to date while it runs.
            string clock = p.FocusClock;
            Words big = new Words(clock, 24, on ? Gold : White, Edge, 2);
            int wide = clock.Length * 24 - 3;
            Add(big, X0 + (Room - wide) / 2 - 2, y + 4);
            p.EveryTick(delegate { big.Text = p.FocusClock; });
            y += 4 + 25 + 5;

            Canvas length = Plaque(Room, 22);
            Put(length, CyclerRow(p.FocusLength, Room - 16, White, Gold, !on), 8, 7);
            Add(length, X0, y);
            y += 22 + 5;

            // START with the play block, or STOP with a square.
            string word = on ? "STOP" : "START";
            int groupW = 22 + 5 + Span(word);
            Canvas go = Box(groupW, 22);
            Put(go, Looks.Image("castle_block.png"), 0, 0);
            if (on) Put(go, new PatternView(StopIcon, new Dictionary<char, Brush> { { 'O', Edge }, { 'X', White } }), 6, 6);
            else Put(go, Looks.Image("icon_play.png"), 4, 4);
            Say(go, word, 27, 8, White);
            Click(go, delegate { if (p.Focusing) p.StopFocus(); else p.StartFocus(); });
            Add(go, X0 + (Room - groupW) / 2, y);
            y += 22 + 5;

            List<string> hint = Wrap(Up(p.FocusHint), 26, 2);
            for (int i = 0; i < hint.Count; i++)
            {
                Canvas line = Box(Room, 9);
                Say(line, hint[i], (Room - Span(hint[i])) / 2, 1, White);
                Add(line, X0, y + i * 10);
            }
            return y + hint.Count * 10;
        }

        static readonly string[] StopIcon =
        {
            "OOOOOOOOOO", "OXXXXXXXXO", "OXXXXXXXXO", "OXXXXXXXXO", "OXXXXXXXXO",
            "OXXXXXXXXO", "OXXXXXXXXO", "OXXXXXXXXO", "OXXXXXXXXO", "OOOOOOOOOO"
        };

        // =====================================================================
        // The settings page
        // =====================================================================

        int SettingsPage(int y)
        {
            y += 3;
            // LOOK: the two looks to pick from, side by side.
            List<FrameworkElement> picks = new List<FrameworkElement>();
            foreach (Theme look in Theme.All)
            {
                Theme pick = look;
                FrameworkElement f = Ui.LookPick(pick, Store.Data.Look == pick.Name, delegate { p.SetLook(pick.Name); }, White, Edge);
                f.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                picks.Add(f);
            }
            int[] pw = picks.Select(f => (int)Math.Ceiling(f.DesiredSize.Width / Px.U - 0.01)).ToArray();
            int ph = picks.Max(f => (int)Math.Ceiling(f.DesiredSize.Height / Px.U - 0.01));
            int lookH = 18 + ph + 6;
            Canvas looks = Plaque(Room, lookH);
            Say(looks, "LOOK", 8, 7, White);
            int gap = 4, from = (Room - (pw.Sum() + gap * (pw.Length - 1))) / 2;
            for (int i = 0; i < picks.Count; i++)
            {
                Put(looks, picks[i], from, 17);
                from += pw[i] + gap;
            }
            // Every row goes in one stack, 2 apart, so on a short screen they show a few at a time and scroll.
            List<FrameworkElement> rows = new List<FrameworkElement> { looks };

            // DORA IS ◀ AWAKE ▶ and the rest, one plaque each.
            foreach (Choice c in p.Settings)
            {
                Canvas row = Plaque(Room, 22);
                Put(row, CyclerRow(c, Room - 16, White, Gold, true), 8, 7);
                rows.Add(row);
            }

            // What the paws write on a break walk, on a wooden sign hanging from the plaque above (chains 10 long).
            Canvas walk = Box(Room, 8 + 22 + 2);
            Put(walk, Chains(Room - 33, 12), 14, -2);
            Canvas sign = Sign(Room, 22);
            Put(sign, Writing(p.WalkText, "what the paws write", Room - 16), 8, 7);
            Put(walk, sign, 0, 8);
            rows.Add(walk);

            // WALK NOW and QUIT DORA: two plaques to click.
            const int half = (Room - 4) / 2;
            Canvas buttons = Box(Room, 22);
            Put(buttons, Button("WALK NOW", half, p.WalkNow), 0, 0);
            Put(buttons, Button("QUIT DORA", half, p.Quit), Room - half, 0);
            rows.Add(buttons);

            string key = Up(p.KeyHint);
            if (key != "")
            {
                Canvas line = Box(Room, 11);
                Say(line, key, (Room - Span(key)) / 2, 3, Cream);
                rows.Add(line);
            }
            int room = Math.Max(lookH + 2 * MoreH, Limit() - y);
            return y + Stack(rows, 2, room, PanelWindow.Page.Settings, y);
        }

        /// <summary>A stone plaque with words in the middle that does something when clicked.</summary>
        static FrameworkElement Button(string text, int w, Action click)
        {
            Canvas c = Plaque(w, 22);
            Words words = Say(c, text, (w - Span(text)) / 2, 8, White);
            c.MouseEnter += delegate { words.Ink = Gold; };
            c.MouseLeave += delegate { words.Ink = White; };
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
        /// Arcade capitals in one colour with a dark edge, on whole art pixels. Every letter is "size" wide (8, 16 or 24)
        /// and the capitals stand 7/8 of that; lines are size + 2 apart.
        /// </summary>
        public class Words : FrameworkElement
        {
            string[] lines;
            readonly double size;
            readonly int thick;
            readonly Brush edge;
            Brush ink;

            public Words(string text, double size, Brush ink, Brush edge, int thick)
            {
                lines = new[] { text ?? "" };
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
                int n = lines.Max(l => l.Length);
                Width = Px.S(n * size + 2 * thick);
                Height = Px.S((lines.Length - 1) * (size + 2) + size * 7 / 8 + 2 * thick);
            }

            public string Text
            {
                set
                {
                    if (lines.Length == 1 && lines[0] == value) return;
                    lines = new[] { value ?? "" };
                    Resize();
                    InvalidateVisual();
                }
            }

            public Brush Ink { set { ink = value; InvalidateVisual(); } }

            protected override void OnRender(DrawingContext d)
            {
                for (int i = 0; i < lines.Length; i++)
                {
                    double y = thick + i * (size + 2);
                    if (edge != null) Art.Halo(d, lines[i], size, thick, y, thick, edge, Px.Arcade);
                    Art.Plain(d, lines[i], size, thick, y, ink, Px.Arcade);
                }
            }
        }

        /// <summary>
        /// Draws what is typed in a text box in arcade capitals with a dark edge (or the hint while it is empty).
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
                string show = empty ? hint : text.ToUpperInvariant();
                Brush b = empty ? soft : ink;
                Art.Halo(d, show, 8, x + 1, y + 1, 1, edge, Px.Arcade);
                Art.Plain(d, show, 8, x + 1, y + 1, b, Px.Arcade);
            }
        }
    }
}
