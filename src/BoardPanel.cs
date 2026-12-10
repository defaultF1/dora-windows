using System;
using System.Collections.Generic;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Dora
{
    /// <summary>
    /// The village panel. The list page is a wooden quest board standing on the taskbar, with the day's tasks pinned to it
    /// as parchment notes and a little game menu in the grass. Focus and options are one tall RPG pause menu.
    /// The panel host keeps the state and the logic; this only draws it.
    /// </summary>
    public class BoardPanel : ILookPanel
    {
        // ---- sizes, in art pixels ----
        const int Wide = 264;                        // the board, and the menu window
        const int TopH = 64, PlankH = 12, BottomH = 56;
        const int AreaX = 28, Area = 208;            // the planks between the two posts, where the notes go
        // Three notes and two side gaps fill the planks: 3 x 66 + 2 x 5 = 208. The words may come 4 px from a note's sides
        // (2 px nearer than its 9-slice edge), so the bold village letters still fit two short words to a line.
        const int NoteW = 101, NoteSide = 6, NoteGap = 8, NoteIn = 6, TextIn = 6, PerRow = 2;
        const int QuestH = 30;                       // the full-width NEW QUEST... note
        const int ContentTop = 49;                   // the day line, in the free strip of planks under the sign
        const int ContentEnd = 6;                    // planks left under the last thing on the board
        // The planks have a dark seam every 6 rows (y 46, 52, 58, ...). A line of words written on them starts at y = 1 (mod 6),
        // so its small letters sit in the clean plank between two seams.
        const int SeamEvery = 6, LineOnPlank = 1;
        static readonly Int32Rect SignFace = new Int32Rect(64, 26, 136, 20);    // the blank face of the hanging sign, if board_top.png does not show it
        const int SignColour = 0xE4A46A;             // the flat colour of that face
        const int MenuX = 4, MenuDrop = 1;           // the game menu in the calm grass (x 0..90, y 14..55 of board_bottom): left edge, gap above the taskbar
        static readonly Int32Rect FlowerStrip = new Int32Rect(94, 24, 124, 16);  // where on board_bottom.png the week's flowers grow
        const int DoneRoom = 16;                     // room kept at the foot of a done note for the wax seal, so it covers no words

        // ---- colours of the board (from the parts notes); the game windows use the village theme ----
        // Done notes are written a little darker than the parts notes' #94714f, so greyed words still read clearly on every parchment.
        static readonly Brush Ink = Px.B("#3B2114"), Faded = Px.B("#7A5838"), Rust = Px.B("#A4421E"), Brown = Px.B("#70492C"),
            PlankInk = Px.B("#2C150E"), PlankLit = Px.B("#FFF3DC"),
            Cream = Px.B("#F6E7C1"), SignInk = Px.B("#3A1A10"), SignLight = Px.B("#F7CF97"), PhotoEdge = Px.B("#5A3A22"),
            Ivory = Px.B("#F5EFE6"), Trough = Px.B("#12152A"), Green = Px.B("#8CC47A"), GreenHi = Px.B("#B3DA8C");

        // ---- little pixel pictures ----
        static readonly string[] LeftArrow = { "...X", "..XX", ".XXX", "XXXX", ".XXX", "..XX", "...X" };
        static readonly string[] RightArrow = { "X...", "XX..", "XXX.", "XXXX", "XXX.", "XX..", "X..." };
        static readonly string[] StopBox = { "XXXXX", "XXXXX", "XXXXX", "XXXXX", "XXXXX" };

        public double IntroSeconds { get { return 0.9; } }

        /// <summary>
        /// The quest board's garden goes on down as an earth bank, right under board_bottom.png's grass.
        /// The game menu window (focus, options) floats like any game window, so it gets no ground under it.
        /// </summary>
        public string Footing(FrameworkElement built)
        {
            Parts k = built == null ? null : built.Tag as Parts;
            return k != null && k.Board ? "board_footing.png" : null;
        }

        public FrameworkElement Build(PanelWindow p)
        {
            Theme t = Theme.Get("village");
            try
            {
                return p.Current == PanelWindow.Page.List ? Board(p, t) : Menu(p, t);
            }
            catch (Exception)
            {
                // Never take the panel down: an empty game window still lets the pages be switched.
                return Fallback(p, t);
            }
        }

        // =====================================================================
        // The quest board (list page)
        // =====================================================================

        FrameworkElement Board(PanelWindow p, Theme t)
        {
            Parts parts = new Parts { Board = true };
            bool today = p.IsToday;

            // What is pinned to the planks, top to bottom, 208 wide. The day line, the cyclers and any other words
            // are written straight on the planks; the tasks are parchment notes.
            StackPanel content = new StackPanel { Width = Px.S(Area) };
            List<FrameworkElement> written = new List<FrameworkElement>();
            content.Children.Add(Pin(parts, DayLine(p, t, today)));
            FrameworkElement reward = today ? p.Reward() : null;
            if (reward != null) content.Children.Add(Space(Pin(parts, RewardNote(p, t, reward)), 4));
            IList<TaskItem> tasks = p.Tasks;
            StackPanel rows = null;
            NoteRows layout = new NoteRows();
            if (tasks.Count == 0)
            {
                FrameworkElement none = Centred(t, today ? "A free day! What's first?" : "Nothing here yet", PlankInk, Area);
                content.Children.Add(Space(Pin(parts, none), 5));
                written.Add(none);
            }
            else
            {
                rows = Notes(p, t, tasks, today, parts, layout);
                content.Children.Add(Space(rows, reward != null ? NoteGap : 4));
            }
            content.Children.Add(Space(Pin(parts, NewQuest(p, t)), NoteGap));
            FrameworkElement cyclers = Cyclers(t, new[] { p.When, p.Repeat }, PlankInk, PlankInk, PlankInk, PlankLit, true);
            content.Children.Add(Space(Pin(parts, cyclers), 5));
            written.Add(cyclers);

            content.Measure(new Size(Px.S(Area), double.PositiveInfinity));
            // (Words on the planks may still move down a few rows to sit between two seams.)
            int tall = Whole(content.DesiredSize.Height) + 2 * (SeamEvery - 1);
            ScrollViewer view = null;
            if (rows != null)
            {
                // Past three rows of notes, or when the board would be taller than the screen allows, the notes scroll:
                // the board shows whole rows only, the mouse wheel moves a row at a time, and a line under them says how many are hidden.
                int all = layout.Bottom(layout.Count - 1) + 4;    // (+4: room for the seals hanging under the last row)
                int keep = all;
                if (layout.Count > 3) keep = layout.Bottom(2) + 4;
                int over = ContentTop + tall + ContentEnd + PlankH - 1 + BottomH - Room(p);
                if (over > 0) keep = Math.Min(keep, all - over - MoreH);
                if (keep < all)
                {
                    int whole = 0;
                    for (int r = 0; r < layout.Count; r++)
                        if (layout.Bottom(r) + 4 <= keep) whole = layout.Bottom(r) + 4;
                    keep = whole > 0 ? whole : Math.Max(12, keep);

                    int at = content.Children.IndexOf(rows);
                    double top = rows.Margin.Top;
                    content.Children.RemoveAt(at);
                    // Room under the last row, so scrolled to the end the top row in view is still a whole row.
                    int last = layout.Count - 1, end = last;
                    for (int r = 0; r <= last; r++)
                        if (layout.Bottom(last) + 4 - layout.Tops[r] <= keep) { end = r; break; }
                    rows.Margin = Px.T(0, 0, 0, Math.Max(4, layout.Tops[end] + keep - layout.Bottom(last)));
                    // 4 px wider than the planks, so the wax seals on the right-hand notes are not cut off. No scroll bar.
                    view = new ScrollViewer
                    {
                        Content = rows, Width = Px.S(Area + 4), Height = Px.S(keep), Margin = new Thickness(0, top, -Px.S(4), 0),
                        HorizontalAlignment = HorizontalAlignment.Left, Focusable = false,
                        VerticalScrollBarVisibility = ScrollBarVisibility.Hidden, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled
                    };
                    content.Children.Insert(at, view);
                    FrameworkElement more = More(t, view, layout, keep - 4);
                    content.Children.Insert(at + 1, Pin(parts, Space(more, 5)));
                    written.Add(more);
                }
            }
            OnPlanks(content, written);
            content.Measure(new Size(Px.S(Area), double.PositiveInfinity));
            tall = Whole(content.DesiredSize.Height);
            // The planks repeat down as far as the contents need, in whole planks.
            int mid = Math.Max(PlankH, ContentTop + tall + ContentEnd - TopH);
            mid = (mid + PlankH - 1) / PlankH * PlankH;
            int high = TopH + mid + BottomH;

            Canvas root = new Canvas { Width = Px.S(Wide), Height = Px.S(high), ClipToBounds = true };
            Px.Crisp(root);
            if (view != null)
            {
                // The wheel anywhere on the board moves the notes a whole row at a time.
                ScrollViewer notes = view;
                root.PreviewMouseWheel += delegate(object s, MouseWheelEventArgs e)
                {
                    e.Handled = true;
                    ScrollRow(notes, layout, e.Delta < 0 ? 1 : -1);
                };
            }

            // The posts with the planks, the ledge and the grass: they slide up out of the taskbar together.
            Canvas body = new Canvas { Width = Px.S(Wide), Height = Px.S(high) };
            Place(body, Looks.Tile("board_mid.png", Wide, mid), 0, TopH);
            Place(body, Looks.Image("board_bottom.png"), 0, TopH + mid);
            Flowers(body, Math.Min(p.WeekPaws, 24), TopH + mid);
            parts.Body = body;
            parts.BodyMove = new TranslateTransform();
            body.RenderTransform = parts.BodyMove;
            parts.BodyTall = mid + BottomH;
            root.Children.Add(body);

            // The roof, the beam and the hanging sign, with QUEST BOARD carved on it.
            Canvas roof = new Canvas { Width = Px.S(Wide), Height = Px.S(TopH) };
            Place(roof, Looks.Image("board_top.png"), 0, 0);
            Int32Rect face = SignRect();
            Place(roof, SignWords(t, face), face.X, face.Y);
            parts.Roof = roof;
            parts.RoofMove = new TranslateTransform();
            roof.RenderTransform = parts.RoofMove;
            root.Children.Add(roof);

            Place(root, content, AreaX, ContentTop);

            // The game menu, standing in the calm grass at the bottom left: 41 tall, so it stays below the ledge.
            RpgBox box = new RpgBox(t, Px.T(3, 0, 5, 0));
            StackPanel items = new StackPanel();
            items.Children.Add(MenuItem(p, t, "Quests", PanelWindow.Page.List, false));
            items.Children.Add(MenuItem(p, t, "Focus", PanelWindow.Page.Focus, false));
            items.Children.Add(MenuItem(p, t, "Options", PanelWindow.Page.Settings, false));
            box.Child = items;
            Opener menu = new Opener(t, box);
            menu.Holder.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            Place(root, menu.Holder, MenuX, high - MenuDrop - Whole(menu.Holder.DesiredSize.Height));
            parts.Menu = menu;

            root.Tag = parts;
            return root;
        }

        /// <summary>The carved title on the hanging sign: big dark letters with a light edge under them, or small ones if the sign is narrow.</summary>
        static FrameworkElement SignWords(Theme t, Int32Rect face)
        {
            const string title = "Quest Board";
            // Big letters are plain Dora Pixel at twice its size: its strokes are then two pixels wide, as heavy as the
            // bold cut the rest of the village uses. Small ones (a narrow sign) are the bold cut itself.
            FontFamily big = Px.Font;
            bool large = TextWide(big, title, 2 * t.TextSize) + 4 <= face.Width && face.Height >= 17;
            double size = large ? 2 * t.TextSize : t.TextSize;
            FontFamily font = large ? big : t.Font;
            int scale = (int)Math.Round(size / t.TextSize), w = TextWide(font, title, size);
            // The capitals of Dora Pixel are 7 font pixels tall; put them in the middle of the face.
            double baseline = Art.Letters(title, size, SignInk, font).Baseline / Px.U;
            int x = (face.Width - w) / 2, y = (face.Height - 7 * scale) / 2 - (int)Math.Round(baseline - 7 * scale);
            return new Carved(font, title, size, x, y) { Width = Px.S(face.Width), Height = Px.S(face.Height) };
        }

        /// <summary>Words cut into wood: a light edge one pixel under dark letters.</summary>
        class Carved : FrameworkElement
        {
            readonly FontFamily font;
            readonly string text;
            readonly double size;
            readonly int x, y;

            public Carved(FontFamily font, string text, double size, int x, int y)
            {
                this.font = font; this.text = text; this.size = size; this.x = x; this.y = y;
                IsHitTestVisible = false;
                Px.Crisp(this);
            }

            protected override void OnRender(DrawingContext d)
            {
                Art.Plain(d, text, size, x, y + 1, SignLight, font);
                Art.Plain(d, text, size, x, y, SignInk, font);
            }
        }

        static BitmapSource signFrom;
        static Int32Rect signAt;

        /// <summary>Where the blank face of the hanging sign is: found by its flat colour on board_top.png, or the rect from the parts notes.</summary>
        static Int32Rect SignRect()
        {
            BitmapSource top = Looks.Part("board_top.png");
            if (top == null) return SignFace;
            if (top == signFrom) return signAt;
            Int32Rect found = SignFace;
            try
            {
                int w = top.PixelWidth, h = top.PixelHeight, x0 = w, y0 = h, x1 = -1, y1 = -1, n = 0;
                int[] px = new int[w * h];
                new FormatConvertedBitmap(top, PixelFormats.Bgra32, null, 0).CopyPixels(px, w * 4, 0);
                for (int y = 0; y < h; y++)
                    for (int x = 0; x < w; x++)
                    {
                        int c = px[y * w + x];
                        if ((c & 0xFFFFFF) != SignColour || ((c >> 24) & 0xFF) == 0) continue;
                        n++;
                        x0 = Math.Min(x0, x); x1 = Math.Max(x1, x);
                        y0 = Math.Min(y0, y); y1 = Math.Max(y1, y);
                    }
                if (n > 200 && x1 - x0 >= 40 && y1 - y0 >= 9) found = new Int32Rect(x0, y0, x1 - x0 + 1, y1 - y0 + 1);
            }
            catch (Exception) { found = SignFace; }
            signFrom = top;
            signAt = found;
            return found;
        }

        /// <summary>The line under the sign, written on the planks: ◀ and ▶ at the ends, and in the middle the day and how
        /// it is going ("Today, Thu 3 Dec · 2 left"), or just the day when both do not fit.</summary>
        FrameworkElement DayLine(PanelWindow p, Theme t, bool today)
        {
            bool back = p.CanShift(-1), on = p.CanShift(1);
            string said = p.DayText + " · " + p.Status;
            if (TextWide(t, said, t.TextSize) > Area - 2 * 12) said = p.DayText;
            Grid line = new Grid { Width = Px.S(Area), Height = Px.S(11) };
            line.Children.Add(Centred(t, said, PlankInk, Area));
            FrameworkElement left = Arrow(LeftArrow, PlankInk, PlankLit, back, delegate { p.ShiftDay(-1); });
            FrameworkElement right = Arrow(RightArrow, PlankInk, PlankLit, on, delegate { p.ShiftDay(1); });
            left.HorizontalAlignment = HorizontalAlignment.Left;
            right.HorizontalAlignment = HorizontalAlignment.Right;
            left.Margin = Px.T(-1, 0, 0, 0);
            right.Margin = Px.T(0, 0, -1, 0);
            line.Children.Add(left);
            line.Children.Add(right);
            return line;
        }

        /// <summary>Moves each line of words written on the planks down to the next spot between two seams.</summary>
        static void OnPlanks(StackPanel content, List<FrameworkElement> written)
        {
            int y = ContentTop;
            foreach (UIElement child in content.Children)
            {
                FrameworkElement e = child as FrameworkElement;
                if (e == null) continue;
                if (written.Contains(e))
                {
                    int at = y + (int)Math.Round(e.Margin.Top / Px.U);
                    int down = ((LineOnPlank - at) % SeamEvery + SeamEvery) % SeamEvery;
                    if (down > 0) Space(e, down);
                }
                e.Measure(new Size(Px.S(Area), double.PositiveInfinity));
                y += Whole(e.DesiredSize.Height);
            }
        }

        /// <summary>Where each row of notes is, in art px from the top of the first row, and how many notes it holds.</summary>
        class NoteRows
        {
            public readonly List<int> Tops = new List<int>(), Heights = new List<int>(), Counts = new List<int>();
            public int Count { get { return Tops.Count; } }
            /// <summary>Just under row r (every other note hangs 1 px lower).</summary>
            public int Bottom(int r) { return Tops[r] + Heights[r] + 1; }
        }

        /// <summary>The day's tasks as notes pinned two to a row. "layout" gets where each row is.</summary>
        StackPanel Notes(PanelWindow p, Theme t, IList<TaskItem> tasks, bool today, Parts parts, NoteRows layout)
        {
            // First the words on each note, so every note in a row can be as tall as the tallest one.
            List<FrameworkElement> words = new List<FrameworkElement>();
            foreach (TaskItem task in tasks) words.Add(NoteWords(p, t, task));
            StackPanel rows = new StackPanel();
            int top = 0;
            for (int r = 0; r * PerRow < tasks.Count; r++)
            {
                int tall = 34;
                for (int i = r * PerRow; i < Math.Min(tasks.Count, r * PerRow + PerRow); i++)
                {
                    words[i].Measure(new Size(Px.S(NoteW - 2 * NoteIn), double.PositiveInfinity));
                    tall = Math.Max(tall, Whole(words[i].DesiredSize.Height) + 2 * NoteIn + (p.IsDone(tasks[i]) ? DoneRoom : 0));
                }
                StackPanel row = new StackPanel { Orientation = Orientation.Horizontal };
                if (r > 0) row.Margin = Px.T(0, NoteGap, 0, 0);
                for (int i = r * PerRow; i < Math.Min(tasks.Count, r * PerRow + PerRow); i++)
                {
                    FrameworkElement note = Pin(parts, Note(p, t, tasks[i], i, tall, words[i], today));
                    // Every other note hangs a pixel lower, so the row looks pinned up by hand.
                    note.Margin = Px.T(i % PerRow == 0 ? 0 : NoteSide, i % 2, 0, 1 - i % 2);
                    note.VerticalAlignment = VerticalAlignment.Top;
                    row.Children.Add(note);
                }
                rows.Children.Add(row);
                layout.Tops.Add(top);
                layout.Heights.Add(tall);
                layout.Counts.Add(Math.Min(PerRow, tasks.Count - r * PerRow));
                top += tall + 1 + NoteGap;
            }
            return rows;
        }

        static readonly string[] Down = { "XXXXXXX", ".XXXXX.", "..XXX..", "...X..." };
        static readonly string[] Up = { "...X...", "..XXX..", ".XXXXX.", "XXXXXXX" };
        const int MoreH = 5 + 11 + 5;                // the line under notes that scroll: its gap, the line, and how far it may move to sit between seams

        /// <summary>Under notes that scroll: "▲ 2 more" when notes are hidden above and "▼ 3 more" when some are hidden below,
        /// written on the planks. Clicking one moves the notes a row that way. "shown" is how much of the rows is in view.</summary>
        static FrameworkElement More(Theme t, ScrollViewer view, NoteRows layout, int shown)
        {
            TextBlock upWords = Words(t, "", PlankInk), downWords = Words(t, "", PlankInk);
            FrameworkElement up = MoreTag(Up, upWords, delegate { ScrollRow(view, layout, -1); });
            FrameworkElement down = MoreTag(Down, downWords, delegate { ScrollRow(view, layout, 1); });
            StackPanel line = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Left };
            line.Children.Add(up);
            line.Children.Add(down);
            Action<double> show = delegate(double at)
            {
                int above = 0, below = 0;
                for (int r = 0; r < layout.Count; r++)
                {
                    if (layout.Tops[r] < at - 0.5) above += layout.Counts[r];
                    else if (layout.Bottom(r) > at + shown + 0.5) below += layout.Counts[r];
                }
                upWords.Text = above + " more";
                downWords.Text = below + " more";
                up.Visibility = above > 0 ? Visibility.Visible : Visibility.Collapsed;
                down.Visibility = below > 0 ? Visibility.Visible : Visibility.Collapsed;
                // Both in the middle of the board, on whole art pixels, 12 px apart.
                int upW = above > 0 ? 11 + TextWide(t, upWords.Text, t.TextSize) : 0;
                int downW = below > 0 ? 11 + TextWide(t, downWords.Text, t.TextSize) : 0;
                int gap = above > 0 && below > 0 ? 12 : 0;
                down.Margin = Px.T(gap, 0, 0, 0);
                line.Margin = Px.T(Math.Max(0, (Area - upW - gap - downW) / 2), 0, 0, 0);
            };
            show(0);
            view.ScrollChanged += delegate { show(view.VerticalOffset / Px.U); };
            Grid g = new Grid { Width = Px.S(Area), Height = Px.S(11) };
            g.Children.Add(line);
            return g;
        }

        /// <summary>A little arrow and "n more", clickable.</summary>
        static FrameworkElement MoreTag(string[] arrow, TextBlock words, Action click)
        {
            StackPanel row = new StackPanel { Orientation = Orientation.Horizontal };
            PatternView pic = Art.Picture(arrow, new Dictionary<char, Brush> { { 'X', PlankInk } });
            pic.Margin = Px.T(0, 4, 4, 0);
            pic.VerticalAlignment = VerticalAlignment.Top;
            row.Children.Add(pic);
            row.Children.Add(words);
            Border b = new Border { Background = Brushes.Transparent, Child = row, Cursor = Cursors.Hand };
            b.MouseEnter += delegate { words.Foreground = PlankLit; pic.Map = new Dictionary<char, Brush> { { 'X', PlankLit } }; };
            b.MouseLeave += delegate { words.Foreground = PlankInk; pic.Map = new Dictionary<char, Brush> { { 'X', PlankInk } }; };
            b.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; click(); };
            return b;
        }

        /// <summary>Moves notes that scroll to the next row down (1) or up (-1), always onto whole art pixels.</summary>
        static void ScrollRow(ScrollViewer view, NoteRows layout, int way)
        {
            double at = view.VerticalOffset / Px.U, to = way > 0 ? double.MaxValue : 0;
            for (int r = 0; r < layout.Count; r++)
            {
                if (way > 0 && layout.Tops[r] > at + 0.5) { to = layout.Tops[r]; break; }
                if (way < 0 && layout.Tops[r] < at - 0.5) to = layout.Tops[r];
            }
            double most = Math.Round(view.ScrollableHeight / Px.U);
            view.ScrollToVerticalOffset(Px.S(Math.Max(0, Math.Min(most, to))));
        }

        /// <summary>How tall the panel may be, in art px: the host's limit, or the screen's work area less a little.</summary>
        static int Room(PanelWindow p)
        {
            try
            {
                double max = p.MaxContentHeight;
                if (max > 0) return (int)Math.Floor(max);
            }
            catch (Exception) { }
            return (int)Math.Floor(Native.WorkArea.Height / Px.U) - 16;
        }

        /// <summary>What a note says under its time: the task wrapped to three lines at most in dark ink, then the repeat
        /// in lighter brown, all from the left. (The time is written next to the star, see Note.)</summary>
        static FrameworkElement NoteWords(PanelWindow p, Theme t, TaskItem task)
        {
            bool done = p.IsDone(task);
            int room = NoteW - 2 * TextIn;
            StackPanel s = new StackPanel { Margin = Px.T(TextIn - NoteIn, HeadH - NoteIn, TextIn - NoteIn, 0) };
            foreach (string line in Wrap(t, Theme.Sentence(task.Text), room, 3)) s.Children.Add(Words(t, line, done ? Faded : Ink));
            string again = p.RepeatText(task);
            if (!string.IsNullOrEmpty(again))
                foreach (string line in Wrap(t, again, room, 2)) s.Children.Add(Words(t, line, done ? Faded : Brown));
            return s;
        }

        const int HeadH = 13;   // a note's first line: the star, and the time beside it in red-brown

        /// <summary>One parchment note: a pin at the top, a star in the corner, the wax DONE seal once done, and an x to take it down.</summary>
        static FrameworkElement Note(PanelWindow p, Theme t, TaskItem task, int i, int tall, FrameworkElement words, bool today)
        {
            bool done = p.IsDone(task);
            Grid g = new Grid { Width = Px.S(NoteW), Height = Px.S(tall), Background = Brushes.Transparent };
            g.Children.Add(Looks.Nine("note_" + (i % 3 + 1) + ".png", new Thickness(NoteIn), NoteW, tall, words));
            Canvas over = new Canvas();
            Place(over, Looks.Image("star.png"), 3, 3);
            Place(over, Words(t, p.TimeText(task), done ? Faded : Rust), 13, 1);
            // The pin two thirds across, clear of the time.
            Place(over, Looks.Image("pin.png"), NoteW * 2 / 3 - 3, 1);
            // The seal sits on the bottom-right corner, in the room kept for it under the words, hanging a little over the edge.
            if (done) Place(over, Looks.Image("stamp_done.png"), NoteW - 24, tall - 24);
            FrameworkElement x = Looks.Image("board_x.png");
            Border remove = new Border { Background = Brushes.Transparent, Padding = Px.T(2, 2, 2, 2), Child = x, Cursor = Cursors.Hand, Visibility = Visibility.Hidden };
            remove.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; p.Remove(task); };
            Place(over, remove, NoteW - 12, 1);    // the x itself at (w - 10, 3)
            g.Children.Add(over);
            g.MouseEnter += delegate { remove.Visibility = Visibility.Visible; };
            g.MouseLeave += delegate { remove.Visibility = Visibility.Hidden; };
            // Only today's notes can be ticked off.
            if (today)
            {
                g.Cursor = Cursors.Hand;
                g.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; p.Toggle(task); };
            }
            return g;
        }

        /// <summary>The long NEW QUEST... note with the quill: type here and press Enter to pin a new one.</summary>
        static FrameworkElement NewQuest(PanelWindow p, Theme t)
        {
            const int tall = QuestH;
            TextBox box = p.NewTask;
            Detach(box);
            box.FontFamily = t.Font;
            box.FontSize = Px.S(t.TextSize);
            box.Foreground = Ink;
            box.CaretBrush = Ink;
            box.SelectionBrush = Brown;
            box.Background = Brushes.Transparent;
            box.BorderThickness = new Thickness(0);
            box.Padding = new Thickness(0);
            box.VerticalAlignment = VerticalAlignment.Center;
            box.FocusVisualStyle = null;
            Px.Crisp(box);
            // The words start 4 px right of the star (x 6..12) and stop 3 px short of the quill (at w - 22).
            Grid field = Hinted(t, box, "New quest…", Brown);
            field.Margin = Px.T(17 - NoteIn, 0, 22 + 3 - NoteIn, 0);

            Grid g = new Grid { Width = Px.S(Area), Height = Px.S(tall) };
            g.Children.Add(Looks.Nine("note_1.png", new Thickness(NoteIn), Area, tall, field));
            Canvas over = new Canvas { IsHitTestVisible = false };
            Place(over, Looks.Image("star.png"), 6, (tall - 1 - 7) / 2);
            Place(over, Looks.Image("pin.png"), Area / 2 - 3, 1);
            Place(over, Looks.Image("quill.png"), Area - 22, 7);
            g.Children.Add(over);
            // A click anywhere on the note puts the caret in the box.
            g.MouseLeftButtonDown += delegate { Keyboard.Focus(box); };
            return g;
        }

        /// <summary>The cyclers, on the planks (the board) or in the menu window: label on the left, ◀ value ▶ on the right.</summary>
        static FrameworkElement Cyclers(Theme t, Choice[] choices, Brush label, Brush value, Brush arrow, Brush hover, bool plank)
        {
            StackPanel s = new StackPanel();
            int valueW = 0;
            foreach (Choice c in choices)
                if (c != null && c.Values != null)
                    foreach (string v in c.Values) valueW = Math.Max(valueW, TextWide(t, v, t.TextSize));
            foreach (Choice c in choices)
            {
                if (c == null || c.Values == null || c.Values.Length == 0) continue;
                FrameworkElement row = Cycler(t, c, label, value, arrow, hover, valueW);
                if (s.Children.Count > 0) row.Margin = Px.T(0, plank ? 1 : 2, 0, 0);
                s.Children.Add(row);
            }
            // On the board: written straight on the planks, one plank pair (12 rows) per line, the words 3 px in from the frame.
            if (plank) s.Margin = Px.T(3, 0, 0, 0);
            return s;
        }

        static FrameworkElement Cycler(Theme t, Choice c, Brush label, Brush value, Brush arrow, Brush hover, int valueW)
        {
            DockPanel row = new DockPanel { LastChildFill = false };
            FrameworkElement name = Words(t, c.Label, label);
            DockPanel.SetDock(name, Dock.Left);
            row.Children.Add(name);

            Grid cell = new Grid { Width = Px.S(valueW), Background = Brushes.Transparent, Cursor = Cursors.Hand, Margin = Px.T(2, 0, 2, 0) };
            TextBlock shown = Words(t, c.Text, value);
            shown.HorizontalAlignment = HorizontalAlignment.Left;
            Step(t, shown, c.Text, valueW);
            cell.Children.Add(shown);
            Action<int> step = delegate(int by)
            {
                c.Step(by);
                Step(t, shown, c.Text, valueW);
            };
            cell.MouseEnter += delegate { shown.Foreground = hover; };
            cell.MouseLeave += delegate { shown.Foreground = value; };
            cell.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; step(1); };

            StackPanel pick = new StackPanel { Orientation = Orientation.Horizontal };
            pick.Children.Add(Arrow(LeftArrow, arrow, hover, true, delegate { step(-1); }));
            pick.Children.Add(cell);
            pick.Children.Add(Arrow(RightArrow, arrow, hover, true, delegate { step(1); }));
            DockPanel.SetDock(pick, Dock.Right);
            row.Children.Add(pick);
            return row;
        }

        /// <summary>Shows a cycler's value in the middle of its column, on whole art pixels.</summary>
        static void Step(Theme t, TextBlock shown, string text, int width)
        {
            shown.Text = text;
            shown.Margin = Px.T(Math.Floor((width - TextWide(t, text, t.TextSize)) / 2.0), 0, 0, 0);
        }

        /// <summary>A little ◀ or ▶ that steps something; greyed out when there is nowhere to go.</summary>
        static FrameworkElement Arrow(string[] shape, Brush ink, Brush hover, bool enabled, Action click)
        {
            PatternView pic = Art.Picture(shape, new Dictionary<char, Brush> { { 'X', ink } });
            pic.VerticalAlignment = VerticalAlignment.Top;
            Border b = new Border { Background = Brushes.Transparent, Padding = Px.T(3, 2, 3, 2), Child = pic, VerticalAlignment = VerticalAlignment.Top };
            if (!enabled) { b.Opacity = 0.35; return b; }
            b.Cursor = Cursors.Hand;
            b.MouseEnter += delegate { pic.Map = new Dictionary<char, Brush> { { 'X', hover } }; };
            b.MouseLeave += delegate { pic.Map = new Dictionary<char, Brush> { { 'X', ink } }; };
            b.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; click(); };
            return b;
        }

        /// <summary>Everything ticked off: the real Dora's photo pinned to the board, very proud.</summary>
        static FrameworkElement RewardNote(PanelWindow p, Theme t, FrameworkElement photo)
        {
            Detach(photo);
            PixelBox frame = new PixelBox(Cream, PhotoEdge, Px.T(1, 1, 1, 1));
            frame.Child = photo;
            frame.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            // The words get what is left of the note beside the photo, and wrap to it.
            int room = Area - 2 * NoteIn - 6 - Whole(frame.DesiredSize.Width) - 8 - 2;
            StackPanel words = new StackPanel { Margin = Px.T(8, 2, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            words.Children.Add(Words(t, "All done!", Ink));
            bool first = true;
            foreach (string line in Wrap(t, "The real Dora is very proud of you", room, 3))
            {
                words.Children.Add(first ? Space(Words(t, line, Brown), 2) : Words(t, line, Brown));
                first = false;
            }
            first = true;
            foreach (string line in Wrap(t, p.PawsLine, room, 2))
            {
                words.Children.Add(first ? Space(Words(t, line, Rust), 4) : Words(t, line, Rust));
                first = false;
            }
            // The photo starts clear of the star in the corner.
            StackPanel row = new StackPanel { Orientation = Orientation.Horizontal, Margin = Px.T(6, 4, 0, 1) };
            row.Children.Add(frame);
            row.Children.Add(words);
            Grid g = new Grid { Width = Px.S(Area) };
            g.Children.Add(Looks.Nine("note_1.png", new Thickness(NoteIn), Area, 0, row));
            Canvas over = new Canvas { IsHitTestVisible = false };
            Place(over, Looks.Image("star.png"), 3, 3);
            Place(over, Looks.Image("pin.png"), Area / 2 - 3, 1);
            g.Children.Add(over);
            return g;
        }

        /// <summary>One flower on the grass for every paw this week, drawn like the village yard's flowers.
        /// They stand in a row along the flower strip, right of the menu; once the row is full a second row grows behind it.</summary>
        static void Flowers(Canvas c, int n, int top)
        {
            if (n <= 0) return;
            Int32Rect s = FlowerStrip;
            int front = n > 12 ? (n + 1) / 2 : n;
            // The flowers are 8x14; the front row's tops are at y 24..26 of board_bottom, so the stems root in the grass (y 33 down).
            FlowerRow(c, n - front, front, s.X + 4, s.Width - 8, top + s.Y - 3);
            FlowerRow(c, front, 0, s.X, s.Width, top + s.Y + 1);
        }

        static void FlowerRow(Canvas c, int count, int first, int x, int width, int y)
        {
            if (count <= 0) return;
            double step = count == 1 ? 0 : Math.Min(16, (width - 8) / (double)(count - 1));
            double from = x + (width - 8 - step * (count - 1)) / 2;
            for (int i = 0; i < count; i++)
                PanelWindow.DrawFlower(c, first + i, Math.Round(from + i * step), y + (i % 3 == 1 ? -1 : i % 3 == 2 ? 1 : 0));
        }

        // =====================================================================
        // The RPG pause menu (focus and options pages)
        // =====================================================================

        FrameworkElement Menu(PanelWindow p, Theme t)
        {
            bool focus = p.Current == PanelWindow.Page.Focus;
            clockText = null;
            StackPanel all = new StackPanel(), section = new StackPanel();
            if (focus) FocusSection(p, t, section);
            else OptionsSection(p, t, section);
            all.Children.Add(Header(p, t));
            all.Children.Add(Seam(t));
            all.Children.Add(section);
            all.Children.Add(Seam(t));
            all.Children.Add(Footer(p, t));

            RpgBox box = new RpgBox(t, Px.T(6, 6, 6, 5));
            box.Child = all;
            box.Width = Px.S(Wide);
            box.Measure(new Size(Px.S(Wide), double.PositiveInfinity));
            int over = Whole(box.DesiredSize.Height) - Room(p);
            if (over > 0)
            {
                // On a screen too short for the whole window, the middle of it scrolls with the wheel (no scroll bar);
                // the portrait and the page names stay where they are.
                section.Measure(new Size(Px.S(Inner), double.PositiveInfinity));
                int shown = Math.Max(24, Whole(section.DesiredSize.Height) - over);
                all.Children.Remove(section);
                ScrollViewer view = new ScrollViewer
                {
                    Content = section, Height = Px.S(shown), Focusable = false,
                    VerticalScrollBarVisibility = ScrollBarVisibility.Hidden, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled
                };
                view.PreviewMouseWheel += delegate(object s, MouseWheelEventArgs e)
                {
                    e.Handled = true;
                    double to = Math.Round(view.VerticalOffset / Px.U) + (e.Delta < 0 ? 24 : -24);
                    view.ScrollToVerticalOffset(Px.S(Math.Max(0, Math.Min(Math.Round(view.ScrollableHeight / Px.U), to))));
                };
                all.Children.Insert(2, view);
            }
            Opener open = new Opener(t, box);
            Px.Crisp(open.Holder);
            open.Holder.Width = Px.S(Wide);
            Parts parts = new Parts { Board = false, Menu = open };
            open.Holder.Tag = parts;
            if (focus && clockText != null)
            {
                // The host calls this every tick while the panel is open, so the countdown keeps going.
                TextBlock clock = clockText;
                p.EveryTick(delegate { if (clock.Text != p.FocusClock) clock.Text = p.FocusClock; });
            }
            return open.Holder;
        }

        /// <summary>Dora's portrait, her name, the paws this week, and how much of today is done.</summary>
        static FrameworkElement Header(PanelWindow p, Theme t)
        {
            Grid g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(Px.S(40)) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            RpgBox frame = new RpgBox(t, new Thickness(0));
            BitmapSource face = Face();
            if (face != null) frame.Child = Sprites.Make(face);
            else frame.Child = new Border { Width = Px.S(32), Height = Px.S(32), Background = t.Row };
            frame.Width = frame.Height = Px.S(40);
            g.Children.Add(frame);

            Grid right = new Grid { Margin = Px.T(7, 0, 0, 0) };
            Grid.SetColumn(right, 1);
            TextBlock name = Words(t, "Dora", t.Ink);
            name.FontSize = Px.S(20);
            name.LineHeight = Px.S(22);
            name.VerticalAlignment = VerticalAlignment.Top;
            name.HorizontalAlignment = HorizontalAlignment.Left;
            name.Margin = Px.T(0, 1, 0, 0);
            right.Children.Add(name);

            StackPanel paws = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top, Margin = Px.T(0, 3, 0, 0) };
            FrameworkElement paw = Looks.Image("paw_gold.png");
            paw.Margin = Px.T(0, 2, 3, 0);
            paw.VerticalAlignment = VerticalAlignment.Top;
            paws.Children.Add(paw);
            paws.Children.Add(Words(t, "Paws " + p.WeekPaws, t.Accent));
            right.Children.Add(paws);

            DockPanel bar = new DockPanel { LastChildFill = true, VerticalAlignment = VerticalAlignment.Bottom, Margin = Px.T(0, 0, 0, 2) };
            int done = p.DoneToday, total = p.TotalToday;
            TextBlock count = Words(t, "Today " + done + "/" + total, t.Ink);
            count.Margin = Px.T(6, 0, 0, 0);
            DockPanel.SetDock(count, Dock.Right);
            bar.Children.Add(count);
            bar.Children.Add(new Bar(total > 0 ? (double)done / total : 0) { Height = Px.S(8), VerticalAlignment = VerticalAlignment.Top, Margin = Px.T(0, 1, 0, 0) });
            right.Children.Add(bar);
            g.Children.Add(right);
            return g;
        }

        /// <summary>The countdown, its length, START or STOP, and what it earns.</summary>
        void FocusSection(PanelWindow p, Theme t, StackPanel all)
        {
            all.Children.Add(Title(t, "Focus"));
            TextBlock clock = Words(t, p.FocusClock, p.Focusing ? t.Accent : t.Ink);
            clock.FontSize = Px.S(30);
            clock.LineHeight = Px.S(31);
            clock.HorizontalAlignment = HorizontalAlignment.Left;
            int w = TextWide(t, p.FocusClock, 30);
            clock.Margin = Px.T(Math.Floor((Inner - w) / 2.0), 4, 0, 2);
            clockText = clock;
            all.Children.Add(clock);
            if (!p.Focusing) all.Children.Add(Space(Cyclers(t, new[] { p.FocusLength }, t.Ink, t.Ink, t.Ink, t.Accent, false), 4));
            FrameworkElement go = p.Focusing
                ? MenuLine(t, "Stop", StopBox, true, delegate { p.StopFocus(); })
                : MenuLine(t, "Start", RightArrow, true, delegate { p.StartFocus(); });
            all.Children.Add(Space(go, 5));
            TextBlock hint = Words(t, p.FocusHint, t.Soft);
            hint.Margin = Px.T(14, 3, 0, 1);
            hint.HorizontalAlignment = HorizontalAlignment.Left;
            all.Children.Add(hint);
        }

        TextBlock clockText;

        /// <summary>The look first, then the cyclers, the break-walk words, walk now and quit.</summary>
        static void OptionsSection(PanelWindow p, Theme t, StackPanel all)
        {
            all.Children.Add(Title(t, "Options"));
            TextBlock look = Words(t, "Look", t.Ink);
            look.HorizontalAlignment = HorizontalAlignment.Left;
            look.Margin = Px.T(0, 3, 0, 0);
            all.Children.Add(look);
            StackPanel picks = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Left, Margin = Px.T(10, 1, 0, 0) };
            foreach (Theme x in Theme.All)
            {
                Theme pick = x;
                FrameworkElement one = Ui.LookPick(pick, Store.Data.Look == pick.Name, delegate { p.SetLook(pick.Name); });
                one.VerticalAlignment = VerticalAlignment.Top;
                if (picks.Children.Count > 0) one.Margin = Px.T(4, 0, 0, 0);
                picks.Children.Add(one);
            }
            picks.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            picks.Margin = Px.T(Math.Max(0, Math.Floor((Inner - picks.DesiredSize.Width / Px.U) / 2)), 1, 0, 0);
            all.Children.Add(picks);

            List<Choice> settings = new List<Choice>();
            if (p.Settings != null) foreach (Choice c in p.Settings) settings.Add(c);
            all.Children.Add(Space(Cyclers(t, settings.ToArray(), t.Ink, t.Ink, t.Ink, t.Accent, false), 5));

            TextBox walk = p.WalkText;
            Detach(walk);
            walk.FontFamily = t.Font;
            walk.FontSize = Px.S(t.TextSize);
            walk.Foreground = t.Ink;
            walk.CaretBrush = t.Ink;
            walk.Background = Brushes.Transparent;
            walk.BorderThickness = new Thickness(0);
            walk.Padding = new Thickness(0);
            walk.VerticalAlignment = VerticalAlignment.Center;
            walk.FocusVisualStyle = null;
            Px.Crisp(walk);
            PixelBox field = new PixelBox(t.Button, t.Line, Px.T(2, 1, 2, 1));
            field.Child = Hinted(t, walk, "What the paws write", t.Soft);
            field.Margin = Px.T(0, 6, 0, 0);
            all.Children.Add(field);

            all.Children.Add(Space(MenuLine(t, "Walk now", null, false, delegate { p.WalkNow(); }), 4));
            DockPanel end = new DockPanel { LastChildFill = false };
            FrameworkElement quit = MenuLine(t, "Quit Dora", null, false, delegate { p.Quit(); });
            DockPanel.SetDock(quit, Dock.Left);
            end.Children.Add(quit);
            if (!string.IsNullOrEmpty(p.KeyHint))
            {
                TextBlock key = Words(t, p.KeyHint, t.Soft);
                key.Margin = Px.T(0, 1, 0, 0);
                DockPanel.SetDock(key, Dock.Right);
                end.Children.Add(key);
            }
            all.Children.Add(end);
        }

        /// <summary>QUESTS FOCUS OPTIONS along the bottom, the hand and gold on the page that is open.</summary>
        static FrameworkElement Footer(PanelWindow p, Theme t)
        {
            string[] names = { "Quests", "Focus", "Options" };
            PanelWindow.Page[] pages = { PanelWindow.Page.List, PanelWindow.Page.Focus, PanelWindow.Page.Settings };
            int used = 0;
            foreach (string n in names) used += 14 + TextWide(t, n, t.TextSize);
            // Even gaps in whole art pixels.
            int gap = (Inner - used) / 3, left = (Inner - used - 2 * gap) / 2;
            StackPanel row = new StackPanel { Orientation = Orientation.Horizontal, Margin = Px.T(left, 1, 0, 0) };
            for (int i = 0; i < 3; i++)
            {
                FrameworkElement item = MenuItem(p, t, names[i], pages[i], true);
                if (i > 0) item.Margin = Px.T(gap, 0, 0, 0);
                row.Children.Add(item);
            }
            return row;
        }

        /// <summary>The room inside the menu window, between its padding.</summary>
        const int Inner = Wide - 8 - 12;

        /// <summary>A section title in gold with an ink line under it.</summary>
        static FrameworkElement Title(Theme t, string text)
        {
            StackPanel s = new StackPanel();
            TextBlock w = Words(t, text, t.Accent);
            w.HorizontalAlignment = HorizontalAlignment.Left;
            s.Children.Add(w);
            s.Children.Add(new Border { Height = Px.U, Background = Ivory, Margin = Px.T(0, 1, 0, 0) });
            return s;
        }

        /// <summary>Where two parts of the menu window meet: the window's own dark-ink-dark edge, run across it.</summary>
        static FrameworkElement Seam(Theme t)
        {
            StackPanel s = new StackPanel { Margin = Px.T(-7, 5, -7, 5) };
            s.Children.Add(new Border { Height = Px.U, Background = t.Dark });
            s.Children.Add(new Border { Height = Px.S(2), Background = Ivory });
            s.Children.Add(new Border { Height = Px.U, Background = t.Dark });
            return s;
        }

        /// <summary>A line of the game menu: room for the hand, an optional little picture, then the words.
        /// The hand shows when "on" and under the mouse; on lines that are "on" the words are gold.</summary>
        static FrameworkElement MenuLine(Theme t, string text, string[] icon, bool on, Action click)
        {
            PatternView hand = Ui.Hand(t);
            hand.Margin = Px.T(0, 2, 2, 0);
            hand.VerticalAlignment = VerticalAlignment.Top;
            hand.Visibility = on ? Visibility.Visible : Visibility.Hidden;
            StackPanel row = new StackPanel { Orientation = Orientation.Horizontal };
            row.Children.Add(hand);
            Brush ink = on ? t.Accent : t.Ink;
            PatternView pic = null;
            if (icon != null)
            {
                pic = Art.Picture(icon, new Dictionary<char, Brush> { { 'X', ink } });
                pic.Margin = Px.T(0, icon.Length == 7 ? 2 : 3, 3, 0);
                pic.VerticalAlignment = VerticalAlignment.Top;
                row.Children.Add(pic);
            }
            TextBlock words = Words(t, text, ink);
            row.Children.Add(words);
            Border b = new Border { Background = Brushes.Transparent, Padding = Px.T(0, 1, 2, 1), Child = row, Cursor = Cursors.Hand, HorizontalAlignment = HorizontalAlignment.Left };
            b.MouseEnter += delegate { hand.Visibility = Visibility.Visible; };
            b.MouseLeave += delegate { if (!on) hand.Visibility = Visibility.Hidden; };
            b.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; click(); };
            return b;
        }

        /// <summary>A page in a game menu: QUESTS, FOCUS or OPTIONS. The open page has the hand and gold words.</summary>
        static FrameworkElement MenuItem(PanelWindow p, Theme t, string text, PanelWindow.Page page, bool footer)
        {
            bool on = p.Current == page;
            FrameworkElement line = MenuLine(t, text, null, on, delegate { if (p.Current != page) p.Show(page); });
            ((Border)line).Padding = footer ? Px.T(0, 1, 0, 1) : new Thickness(0);
            return line;
        }

        /// <summary>When something goes wrong while drawing: a plain game window with the page names, so the panel still works.</summary>
        static FrameworkElement Fallback(PanelWindow p, Theme t)
        {
            RpgBox box = new RpgBox(t, Px.T(6, 6, 6, 6));
            box.Width = Px.S(Wide);
            box.Child = Footer(p, t);
            box.Tag = null;
            return box;
        }

        // =====================================================================
        // The opening
        // =====================================================================

        /// <summary>The pieces the opening moves, kept on the built panel's Tag.</summary>
        class Parts
        {
            public bool Board;
            public FrameworkElement Body, Roof;
            public TranslateTransform BodyMove, RoofMove;
            public int BodyTall;
            public readonly List<FrameworkElement> Pins = new List<FrameworkElement>();
            public Opener Menu;
        }

        /// <summary>Remembers something the opening pins onto the board.</summary>
        static FrameworkElement Pin(Parts parts, FrameworkElement e)
        {
            e.RenderTransformOrigin = new Point(0.5, 0);
            e.RenderTransform = new ScaleTransform(1, 1);
            parts.Pins.Add(e);
            return e;
        }

        /// <summary>
        /// The opening at t (0 to 1); t = 1 is the panel as it normally is.
        /// The board: the posts slide up out of the taskbar, the roof drops in and bounces, the notes pin on one by one, then the menu opens.
        /// The menu window: a thin line in the middle grows to full height, then its contents appear.
        /// </summary>
        public void Intro(FrameworkElement built, double t)
        {
            Parts k = built == null ? null : built.Tag as Parts;
            if (k == null) return;
            t = Clamp(t);
            if (!k.Board) { k.Menu.At(t); return; }

            double up = EaseOut(Phase(t, 0, 0.3));
            k.BodyMove.Y = Px.S(Math.Round((1 - up) * k.BodyTall));

            double r = Phase(t, 0.26, 0.48);
            k.Roof.Opacity = r > 0 ? 1 : 0;
            k.RoofMove.Y = Px.S(RoofDrop(r));

            int n = k.Pins.Count;
            const double from = 0.46, to = 0.84, each = 0.11;
            for (int i = 0; i < n; i++)
            {
                double start = n == 1 ? from : from + i * (to - from - each) / (n - 1);
                double s = Phase(t, start, start + each);
                FrameworkElement e = k.Pins[i];
                ScaleTransform grow = e.RenderTransform as ScaleTransform;
                if (grow != null) grow.ScaleY = s >= 1 ? 1 : EaseOut(s);
                e.Opacity = s > 0 ? 1 : 0;
            }
            if (t < 0.8) k.Menu.Hide();
            else k.Menu.At(Phase(t, 0.8, 1));
        }

        /// <summary>How far above its place the roof is: it falls 24 px, lands, hops up 2 px and settles.</summary>
        static double RoofDrop(double r)
        {
            if (r >= 1) return 0;
            if (r < 0.6) { double f = r / 0.6; return -Math.Round(24 * (1 - f * f)); }
            return -Math.Round(2 * Math.Sin(Math.PI * (r - 0.6) / 0.4));
        }

        static double Clamp(double x) { return x < 0 ? 0 : x > 1 ? 1 : x; }
        static double Phase(double t, double a, double b) { return Clamp((t - a) / (b - a)); }
        static double EaseOut(double x) { return 1 - (1 - x) * (1 - x); }

        /// <summary>
        /// A game window that opens like one: a 2-px line across the middle grows to the full height, then what is inside appears.
        /// Holder is what goes in the panel; it holds the finished window and the growing frame over it.
        /// </summary>
        class Opener
        {
            public readonly Grid Holder = new Grid();
            readonly RpgBox box, grow;
            readonly Border line;

            public Opener(Theme t, RpgBox finished)
            {
                box = finished;
                grow = new RpgBox(t, new Thickness(0)) { VerticalAlignment = VerticalAlignment.Top, Visibility = Visibility.Collapsed, IsHitTestVisible = false };
                line = new Border
                {
                    Height = Px.S(4), Background = Ivory, BorderBrush = t.Dark, BorderThickness = new Thickness(Px.U),
                    VerticalAlignment = VerticalAlignment.Top, Visibility = Visibility.Collapsed, IsHitTestVisible = false
                };
                Holder.Children.Add(box);
                Holder.Children.Add(grow);
                Holder.Children.Add(line);
            }

            /// <summary>Not there at all yet.</summary>
            public void Hide()
            {
                box.Opacity = 0;
                grow.Visibility = Visibility.Collapsed;
                line.Visibility = Visibility.Collapsed;
                Holder.IsHitTestVisible = false;
            }

            public void At(double t)
            {
                UIElement inside = box.Child;
                if (t >= 1)
                {
                    box.Opacity = 1;
                    if (inside != null) inside.Opacity = 1;
                    grow.Visibility = Visibility.Collapsed;
                    line.Visibility = Visibility.Collapsed;
                    Holder.IsHitTestVisible = true;
                    return;
                }
                Holder.IsHitTestVisible = false;
                double full = box.ActualHeight > 0 ? box.ActualHeight : box.DesiredSize.Height;
                if (full <= 0)
                {
                    // Not laid out yet (the opening starts before the window is on screen).
                    Holder.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                    full = box.DesiredSize.Height;
                }
                int tall = Math.Max(4, (int)Math.Round(full / Px.U));
                double g = EaseOut(Clamp(t / 0.7));
                if (g < 1)
                {
                    box.Opacity = 0;
                    int h = 2 + (int)Math.Round((tall - 2) * g);
                    if (h < 10)
                    {
                        // Still just the thin line across the middle.
                        line.Visibility = Visibility.Visible;
                        line.Margin = Px.T(0, (tall - 4) / 2, 0, 0);
                        grow.Visibility = Visibility.Collapsed;
                    }
                    else
                    {
                        grow.Visibility = Visibility.Visible;
                        grow.Height = Px.S(h);
                        grow.Margin = Px.T(0, (tall - h) / 2, 0, 0);
                        line.Visibility = Visibility.Collapsed;
                    }
                    return;
                }
                // Open: the window is all there, and its contents fade in.
                box.Opacity = 1;
                if (inside != null) inside.Opacity = Clamp((t - 0.7) / 0.3);
                grow.Visibility = Visibility.Collapsed;
                line.Visibility = Visibility.Collapsed;
            }
        }

        // =====================================================================
        // Small helpers
        // =====================================================================

        /// <summary>Dora's face from the tray icon (32x32, her own art), or a crop of her sitting picture.</summary>
        static BitmapSource face;
        static bool faceTried;

        static BitmapSource Face()
        {
            if (faceTried) return face;
            faceTried = true;
            try
            {
                BitmapDecoder icon = BitmapDecoder.Create(new Uri(Path.Combine(Px.Root, "face.ico")), BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
                foreach (BitmapFrame f in icon.Frames)
                    if (f.PixelWidth == 32 && f.PixelHeight == 32) { face = f; break; }
            }
            catch (Exception) { face = null; }
            if (face == null && Sprites.Idle != null && Sprites.Idle.PixelWidth >= 46 && Sprites.Idle.PixelHeight >= 42)
                face = new CroppedBitmap(Sprites.Idle, new Int32Rect(14, 10, 32, 32));
            if (face != null && !face.IsFrozen && face.CanFreeze) face.Freeze();
            return face;
        }

        /// <summary>A line of words in the village letters.</summary>
        static TextBlock Words(Theme t, string s, Brush ink)
        {
            TextBlock b = t.Text(s ?? "", ink);
            b.VerticalAlignment = VerticalAlignment.Top;
            return b;
        }

        /// <summary>How wide some words are, in whole art pixels.</summary>
        static int TextWide(Theme t, string s, double size) { return TextWide(t.Font, s, size); }

        static int TextWide(FontFamily font, string s, double size)
        {
            if (string.IsNullOrEmpty(s)) return 0;
            return (int)Math.Ceiling(Art.Letters(s, size, Brushes.White, font).WidthIncludingTrailingWhitespace / Px.U - 0.01);
        }

        /// <summary>Breaks words into lines that fit; a word too long for a line is split, and the last line ends in … if it all does not fit.</summary>
        static List<string> Wrap(Theme t, string text, int width, int most)
        {
            List<string> lines = new List<string>();
            string line = "";
            foreach (string word in (text ?? "").Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string longer = line == "" ? word : line + " " + word;
                if (TextWide(t, longer, t.TextSize) <= width) { line = longer; continue; }
                if (line != "") lines.Add(line);
                line = word;
                while (line.Length > 1 && TextWide(t, line, t.TextSize) > width)
                {
                    int cut = line.Length - 1;
                    while (cut > 1 && TextWide(t, line.Substring(0, cut), t.TextSize) > width) cut--;
                    lines.Add(line.Substring(0, cut));
                    line = line.Substring(cut);
                }
            }
            if (line != "") lines.Add(line);
            if (lines.Count > most)
            {
                string last = lines[most - 1];
                while (last.Length > 0 && TextWide(t, last + "…", t.TextSize) > width) last = last.Substring(0, last.Length - 1).TrimEnd();
                lines.RemoveRange(most - 1, lines.Count - most + 1);
                lines.Add(last + "…");
            }
            return lines;
        }

        /// <summary>One line of words in the middle of a column, on whole art pixels.</summary>
        static TextBlock Centred(Theme t, string s, Brush ink, int width)
        {
            TextBlock b = Words(t, s, ink);
            b.HorizontalAlignment = HorizontalAlignment.Left;
            b.Margin = Px.T(Math.Max(0, Math.Floor((width - TextWide(t, s, t.TextSize)) / 2.0)), 0, 0, 0);
            return b;
        }

        /// <summary>A text box with grey words in it while it is empty.</summary>
        static Grid Hinted(Theme t, TextBox box, string hint, Brush soft)
        {
            TextBlock ghost = Words(t, hint, soft);
            ghost.VerticalAlignment = VerticalAlignment.Center;
            ghost.IsHitTestVisible = false;
            ghost.Margin = new Thickness(Px.U + 3, 0, 0, 0);
            ghost.Visibility = box.Text == "" ? Visibility.Visible : Visibility.Hidden;
            TextChangedEventHandler update = delegate { ghost.Visibility = box.Text == "" ? Visibility.Visible : Visibility.Hidden; };
            box.TextChanged += update;
            Grid g = new Grid();
            g.Children.Add(ghost);
            g.Children.Add(box);
            g.Unloaded += delegate { box.TextChanged -= update; };
            return g;
        }

        /// <summary>Takes a reused element (a text box, the photo) out of the panel it was in before.</summary>
        static void Detach(FrameworkElement e)
        {
            if (e == null) return;
            Decorator d = e.Parent as Decorator;
            if (d != null) d.Child = null;
            Panel pn = e.Parent as Panel;
            if (pn != null) pn.Children.Remove(e);
            ContentControl cc = e.Parent as ContentControl;
            if (cc != null) cc.Content = null;
        }

        static int Whole(double wpf) { return (int)Math.Ceiling(wpf / Px.U - 0.01); }

        static FrameworkElement Space(FrameworkElement e, double top)
        {
            Thickness m = e.Margin;
            e.Margin = new Thickness(m.Left, m.Top + Px.S(top), m.Right, m.Bottom);
            return e;
        }

        static void Place(Canvas c, FrameworkElement e, double x, double y)
        {
            c.Children.Add(e);
            Canvas.SetLeft(e, Px.S(x));
            Canvas.SetTop(e, Px.S(y));
        }

        /// <summary>Today's progress: a dark trough with an ink rim, and a green fill.</summary>
        class Bar : FrameworkElement
        {
            readonly double part;

            public Bar(double part)
            {
                this.part = Clamp(part);
                Px.Crisp(this);
            }

            protected override void OnRender(DrawingContext d)
            {
                int w = (int)Math.Round(ActualWidth / Px.U), h = (int)Math.Round(ActualHeight / Px.U);
                if (w < 6 || h < 5) return;
                Fill(d, Theme.Get("village").Dark, 1, 0, w - 2, h);
                Fill(d, Theme.Get("village").Dark, 0, 1, w, h - 2);
                Fill(d, Ivory, 2, 1, w - 4, h - 2);
                Fill(d, Ivory, 1, 2, w - 2, h - 4);
                Fill(d, Trough, 2, 2, w - 4, h - 4);
                int fill = (int)Math.Round((w - 4) * part);
                Fill(d, Green, 2, 2, fill, h - 4);
                Fill(d, GreenHi, 2, 2, fill, 1);
            }

            static void Fill(DrawingContext d, Brush b, int x, int y, int w, int h)
            {
                if (w > 0 && h > 0) d.DrawRectangle(b, null, new Rect(x * Px.U, y * Px.U, w * Px.U, h * Px.U));
            }
        }
    }
}
