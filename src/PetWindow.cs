using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;

namespace Dora
{
    public class Delivery
    {
        public TaskItem Task;
        public DateTime Day, Shown;
        public string Say;          // a plain message from Dora instead of a task
        public bool Pick;           // the first-run question: which look do you like?
        public string Key { get { return Pick ? "pick" : Say ?? Task.Id + Day.Ticks + Shown.Ticks + Task.Text; } }
    }

    /// <summary>
    /// A reminder: Dora tows her sign in from the edge of the screen and barks once. The sign is a card like the castle's
    /// over the time on a little post (hills) or a game dialogue box on a short post (village), on a little sled. Any
    /// answer sends it up in a puff of dust.
    /// </summary>
    public class PetWindow : SledWindow
    {
        static readonly Brush White = Px.B("#FFFFFF");
        // The castle cards' colours: the red of their headings, the cream of their faces and of the words on a dark plate.
        static readonly Brush Heading = Px.B("#A63A26"), Card = Px.B("#F0D5A9"), CardLight = Px.B("#FFF0D3"), CardShade = Px.B("#CBA97C"),
            Cream = Px.B("#F7E3C0");

        List<Delivery> items;
        FrameworkElement more;      // the blinking "more" arrow of a dialogue box
        bool picked, treat;

        /// <summary>Is Dora only saying something (good morning, focus done) rather than bringing a task?</summary>
        public bool Saying { get { return items[0].Say != null; } }
        /// <summary>Is Dora asking which look to wear?</summary>
        public bool Picking { get { return items[0].Pick; } }
        /// <summary>Was a look chosen on the question sign?</summary>
        public bool Picked { get { return picked; } }

        public PetWindow(List<Delivery> first) : base("Dora")
        {
            pet.MouseLeftButtonUp += delegate { Done(); };
            items = first;
            Layout();
            Start();
        }

        public bool Shows(List<Delivery> list)
        {
            return items.Count == list.Count && items.Select(i => i.Key).SequenceEqual(list.Select(i => i.Key));
        }

        public void SetItems(List<Delivery> list)
        {
            items = list;
            Layout();
        }

        // Openers that fit a sign she has just towed over.
        static readonly string[] Openers = { "Fetched this for you:", "Sniffed this out:", "Hauled this over:", "Brought you this:", "Ears up, it's time:" };

        protected override void BuildSign()
        {
            Theme t = Theme.Now;
            sign.Children.Clear();
            sign.Visibility = Visibility.Visible;
            more = null;
            if (Picking) { BuildQuestion(t); return; }
            bool rpg = t.Village;
            string opener = Saying ? null : Openers[Math.Abs(items[0].Task.Text.Sum(c => (int)c)) % Openers.Length];
            string time = items.Min(i => i.Shown).ToString("HH:mm");
            StackPanel body = new StackPanel();
            if (rpg)
            {
                // Like a game's dialogue: the speaker's name in gold, the time on the right of it.
                Grid head = new Grid();
                TextBlock name = t.Text("Dora", t.Accent);
                name.HorizontalAlignment = HorizontalAlignment.Left;
                TextBlock clock = t.Text(time, t.Time);
                clock.HorizontalAlignment = HorizontalAlignment.Right;
                clock.Margin = Px.T(12, 0, 0, 0);
                head.Children.Add(name);
                head.Children.Add(clock);
                body.Children.Add(head);
                if (opener != null) body.Children.Add(Line(t, opener, t.Soft));
            }
            // On the card the opener is its heading, in the castle cards' red.
            else if (opener != null) body.Children.Add(Line(t, opener, Heading));
            // Each task on its own bulleted line, wrapped lines indented under the first, so one task never runs into the next.
            for (int i = 0; i < items.Count && i < 5; i++)
            {
                if (items[i].Say != null) body.Children.Add(Line(t, items[i].Say, t.Ink));
                else body.Children.Add(Bullet(t, Theme.Sentence(items[i].Task.Text), t.Ink, t.Village ? t.Accent : HillsDot));
            }
            if (items.Count > 5) body.Children.Add(Line(t, "+ " + (items.Count - 5) + " more", t.Soft));

            // "done" does just what clicking Dora does; the rest put the task off.
            FrameworkElement[] chips = Saying
                ? new[] { Ui.Button("OK", true, Done) }
                : new[]
                {
                    Ui.Button(rpg ? "Done" : "Done!", true, Done),
                    Ui.Button("10 min", false, delegate { Later(DateTime.Now.AddMinutes(10)); }),
                    Ui.Button("1 hour", false, delegate { Later(DateTime.Now.AddHours(1)); }),
                    Ui.Button(Evening.Date == DateTime.Today ? "Tonight" : "Tomorrow", false, delegate { Later(Evening); })
                };
            // A village choice already starts with room for the pointing hand, so it needs less of a gap.
            StackPanel buttons = Ui.Row(rpg ? 2 : 3, chips);
            buttons.Margin = Px.T(0, rpg ? 5 : 4, 0, 0);
            body.Children.Add(buttons);

            if (rpg) Dialogue(t, body);
            else Signpost(t, body, time);
        }

        static TextBlock Line(Theme t, string text, Brush ink)
        {
            TextBlock line = t.Text(text, ink);
            line.TextWrapping = TextWrapping.Wrap;
            line.MaxWidth = Px.S(170);
            // Left, or WPF centres a line held narrower than a wide row of buttons.
            line.HorizontalAlignment = HorizontalAlignment.Left;
            line.Margin = Px.T(0, 1, 0, 0);
            return line;
        }

        static readonly Brush HillsDot = Px.B("#A4421E");

        /// <summary>A task: a little square in the look's accent colour, then the words, wrapping under themselves.</summary>
        static FrameworkElement Bullet(Theme t, string text, Brush ink, Brush dot)
        {
            DockPanel row = new DockPanel { HorizontalAlignment = HorizontalAlignment.Left, LastChildFill = true, Margin = Px.T(0, 2, 0, 0) };
            PatternView mark = Art.Picture(new[] { "XXX", "XXX", "XXX" }, new Dictionary<char, Brush> { { 'X', dot } });
            mark.VerticalAlignment = VerticalAlignment.Top;
            mark.Margin = Px.T(1, 4, 4, 0);
            DockPanel.SetDock(mark, Dock.Left);
            row.Children.Add(mark);
            TextBlock line = t.Text(text, ink);
            line.TextWrapping = TextWrapping.Wrap;
            line.MaxWidth = Px.S(170 - 8);
            line.HorizontalAlignment = HorizontalAlignment.Left;
            row.Children.Add(line);
            return row;
        }

        /// <summary>First run: "which look do you like?", with the two looks to click. Always on the default (hills) sign.</summary>
        void BuildQuestion(Theme t)
        {
            StackPanel body = new StackPanel();
            TextBlock ask = t.Text("Hi! I'm Dora. Which look do you like?", t.Ink);
            ask.TextWrapping = TextWrapping.Wrap;
            ask.MaxWidth = Px.S(196);
            ask.HorizontalAlignment = HorizontalAlignment.Left;
            body.Children.Add(ask);
            FrameworkElement[] looks = Theme.All.Select(look => (FrameworkElement)Ui.LookPick(look, false, delegate { Choose(look); })).ToArray();
            // The two frames differ a little in height; this keeps their names on one line.
            foreach (FrameworkElement pick in looks) pick.VerticalAlignment = VerticalAlignment.Bottom;
            StackPanel picks = Ui.Row(6, looks);
            picks.Margin = Px.T(0, 5, 0, 0);
            body.Children.Add(picks);
            Signpost(t, body, null);
        }

        const int SledW = 34;

        /// <summary>
        /// The sled under a post whose middle is at "mid" (art px from the sign's left), its top at "top", its front
        /// towards Dora; "front" and "back" are where the rope comes out of either end.
        /// </summary>
        FrameworkElement Sled(Theme t, double mid, double top, out Point front, out Point back)
        {
            SledView sled = new SledView(t, SledW, fromRight);
            double x = Math.Round(mid - SledW / 2.0);
            sled.HorizontalAlignment = HorizontalAlignment.Left;
            sled.VerticalAlignment = VerticalAlignment.Top;
            sled.Margin = Px.T(x, top, 0, 0);
            front = new Point(x + sled.Tie.X, top + sled.Tie.Y);
            back = new Point(x + sled.Back.X, top + sled.Back.Y);
            return sled;
        }

        /// <summary>
        /// Hills: a card like the castle's (cream stone, a dark edge, a rivet in each corner) standing clear above the
        /// sled, with the time below it on the castle's dark plate, on a short post of the quest board's wood. (The look
        /// question has no time, so its card stands on the post itself.)
        /// </summary>
        void Signpost(Theme t, FrameworkElement body, string time)
        {
            // The words start 9 in from the card's sides and their capitals 7 down from its top, as on the castle cards
            // (the card's own edge takes 6 at the sides and 5 at the top and bottom; a line's capitals start 3 below its top).
            body.Margin = Px.T(3, -1, 3, 2);
            FrameworkElement board = Looks.Nine("castle_plaque.png", new Thickness(6, 5, 6, 5), 0, 0, body);
            board.HorizontalAlignment = HorizontalAlignment.Left;
            board.VerticalAlignment = VerticalAlignment.Top;
            board.Measure(Any);
            // The post is centred under the board, on whole art pixels.
            double wide = Math.Round(board.DesiredSize.Width / Px.U), at = Math.Floor((wide - Post.Wide) / 2);
            double boardH = Math.Round(board.DesiredSize.Height / Px.U);

            StackPanel stand = new StackPanel();
            stand.Children.Add(board);
            double foot = 16;           // from the card's bottom to the sled's top
            Grid below = new Grid();
            if (time != null)
            {
                // The castle's dark time plate: 13 tall, the cream numbers 5 in from its sides with their capitals 3 down.
                int span = Math.Max(0, (int)Math.Round(Art.Letters(time, 10, Cream, t.Font).Width / Px.U) - 1);
                double w = span + 10, h = 13;
                Canvas plate = new Canvas { Width = Px.S(w), Height = Px.S(h), HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top };
                plate.Children.Add(Looks.Nine("castle_plate.png", new Thickness(3, 3, 3, 3), w, h, null));
                // HudText draws its line box one pixel in from its corner, and the capitals start a pixel below the line box's top.
                HudText numbers = new HudText(time, t, Cream, null, 10);
                Canvas.SetLeft(numbers, Px.S(5 - 1));
                Canvas.SetTop(numbers, Px.S(3 - 2));
                plate.Children.Add(numbers);
                // 7 clear under the card, then the plate, centred under it, and 8 of post down to the sled.
                const double clear = 7, stub = 8;
                plate.Margin = Px.T(Math.Max(0, at + Post.Wide / 2 - Math.Floor(w / 2)), clear, 0, 0);
                foot = clear + h + stub;
                Post post = new Post(t, at, stub, false);
                post.Margin = Px.T(at, clear + h, 0, 0);
                below.Children.Add(post);
                below.Children.Add(plate);
            }
            else below.Children.Add(new Post(t, at, foot, false));
            Point front, back;
            below.Children.Add(Sled(t, at + Post.Wide / 2, foot, out front, out back));
            below.Height = Px.S(foot + SledView.Tall);
            stand.Children.Add(below);
            sign.Children.Add(stand);
            tie = new Point(front.X, boardH + front.Y);
            tail = new Point(back.X, boardH + back.Y);
        }

        /// <summary>Village: a game dialogue box with a blinking "more" arrow, on a short post standing on the sled.</summary>
        void Dialogue(Theme t, FrameworkElement body)
        {
            RpgBox box = new RpgBox(t, Px.T(8, 6, 8, 8));
            box.Child = body;
            box.HorizontalAlignment = HorizontalAlignment.Left;
            box.VerticalAlignment = VerticalAlignment.Top;
            box.Measure(Any);
            double wide = Math.Round(box.DesiredSize.Width / Px.U), boxH = Math.Round(box.DesiredSize.Height / Px.U);

            // The arrow sits 3 px inside the 4-px ring, in the bottom-right corner.
            more = Art.Picture(Art.More, new Dictionary<char, Brush> { { 'X', White } });
            more.IsHitTestVisible = false;
            more.HorizontalAlignment = HorizontalAlignment.Right;
            more.VerticalAlignment = VerticalAlignment.Bottom;
            more.Margin = Px.T(0, 0, 7, 7);
            Grid face = new Grid { HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top };
            face.Children.Add(box);
            face.Children.Add(more);

            double at = Math.Floor((wide - Post.Wide) / 2), foot = 10;
            Grid below = new Grid();
            below.Children.Add(new Post(t, at, foot, false));
            Point front, back;
            below.Children.Add(Sled(t, at + Post.Wide / 2, foot, out front, out back));
            below.Height = Px.S(foot + SledView.Tall);

            StackPanel stand = new StackPanel { HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top };
            stand.Children.Add(face);
            stand.Children.Add(below);
            sign.Children.Add(stand);
            tie = new Point(front.X, boxH + front.Y);
            tail = new Point(back.X, boxH + back.Y);
        }

        /// <summary>The hills card bursts into its cream and the post's wood; the village box into wood and white, as before.</summary>
        protected override Brush[] Dust
        {
            get
            {
                Theme t = Theme.Now;
                return t.Village ? base.Dust : new[] { CardLight, Card, CardShade, t.WoodMid };
            }
        }

        /// <summary>8 pm today, or 9 am tomorrow once the evening has begun.</summary>
        static DateTime Evening { get { return DateTime.Now.Hour < 20 ? DateTime.Today.AddHours(20) : DateTime.Today.AddDays(1).AddHours(9); } }

        void Done()
        {
            // While asking which look, only the two pictures answer.
            if (mode != Mode.Wait || Picking) return;
            bool saying = Saying;
            treat = !saying;
            if (!saying) foreach (Delivery d in items) d.Task.MarkDone(d.Day);
            Answer(!saying);
            if (!saying) Store.Save();
        }

        /// <summary>A look picked on the question sign: wear it, a happy wiggle, and off she goes.</summary>
        void Choose(Theme look)
        {
            if (mode != Mode.Wait) return;
            picked = true;
            Store.Data.Look = look.Name;
            Answer(true);
            Store.Save();
        }

        void Later(DateTime back)
        {
            if (mode != Mode.Wait) return;
            foreach (Delivery d in items) d.Task.Snooze(d.Day, back);
            Answer(false);
            Store.Save();
        }

        /// <summary>Only real tasks earn a paw: "+1" floats up over her head.</summary>
        protected override void Cheered(double at)
        {
            if (treat) fx.PawUp(petX + PetW / 2, high - 2 - PetH - 8, "+" + items.Count, at);
        }

        protected override void Waiting(double t)
        {
            // The dialogue's "more" arrow blinks while Dora waits: half a second on, half a second off.
            if (more != null) more.Visibility = t % 1 < 0.5 ? Visibility.Visible : Visibility.Hidden;
            if (Saying && t > 25) Leave();
        }
    }
}
