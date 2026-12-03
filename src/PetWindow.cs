using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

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

    /// <summary>Dora peeking up from behind the taskbar with a sign: a wooden signpost (hills) or a game dialogue box (village).</summary>
    public class PetWindow : Window
    {
        enum Mode { Enter, Wait, Celebrate, Leave }
        const double PetW = 66, PetH = 80, Edge = 18, Headroom = 46, Peek = 38, SignAt = 57;
        const double Caught = 0.5, Happy = 1.75, Ducked = 2.15;
        static readonly Size Any = new Size(double.PositiveInfinity, double.PositiveInfinity);
        static readonly Brush White = Px.B("#FFFFFF");

        public event Action Finished;

        readonly Canvas canvas = new Canvas { ClipToBounds = true };
        readonly Image pet;
        readonly FxLayer fx = new FxLayer();
        readonly Grid sign = new Grid();
        readonly ScaleTransform facing = new ScaleTransform(1, 1);
        readonly DispatcherTimer timer = new DispatcherTimer(DispatcherPriority.Render);
        readonly System.Diagnostics.Stopwatch clock = System.Diagnostics.Stopwatch.StartNew();
        readonly bool right = Store.Data.NotesRight;
        List<Delivery> items;
        Mode mode = Mode.Enter;
        double began, petX, signX, signH, high;
        double lift;                // how far the sign's foot is above the taskbar (the signpost stands right on it)
        FrameworkElement more;      // the blinking "more" arrow of a dialogue box
        bool thrown, caught, picked;

        /// <summary>Is Dora only saying something (good morning, focus done) rather than bringing a task?</summary>
        public bool Saying { get { return items[0].Say != null; } }
        /// <summary>Is Dora asking which look to wear?</summary>
        public bool Picking { get { return items[0].Pick; } }
        /// <summary>Was a look chosen on the question sign?</summary>
        public bool Picked { get { return picked; } }
        public bool Busy { get { return mode == Mode.Celebrate || mode == Mode.Leave; } }

        public PetWindow(List<Delivery> first)
        {
            Title = "Dora";
            Native.MakeFloating(this);
            Px.Crisp(this);
            pet = Sprites.Make(Sprites.Idle);
            pet.Cursor = Cursors.Hand;
            pet.RenderTransformOrigin = new Point(0.5, 1);
            pet.RenderTransform = facing;
            facing.ScaleX = right ? -1 : 1;
            pet.MouseLeftButtonDown += delegate { Done(); };
            pet.MouseLeftButtonUp += delegate { Done(); };
            canvas.Children.Add(sign);
            canvas.Children.Add(pet);
            canvas.Children.Add(fx);
            Content = canvas;
            SetItems(first);
            timer.Interval = TimeSpan.FromMilliseconds(30);
            timer.Tick += delegate { Tick(); };
            timer.Start();
        }

        public bool Shows(List<Delivery> list)
        {
            return items.Count == list.Count && items.Select(i => i.Key).SequenceEqual(list.Select(i => i.Key));
        }

        public void SetItems(List<Delivery> list)
        {
            items = list;
            BuildSign();
            sign.Measure(Any);
            double signW = Math.Ceiling(sign.DesiredSize.Width / Px.U);
            signH = Math.Ceiling(sign.DesiredSize.Height / Px.U);
            petX = right ? Edge + signW - (PetW - SignAt) : Edge;
            signX = right ? Edge : Edge + SignAt;
            high = Math.Max(PetH + Headroom, signH + 4);
            Width = Px.S((right ? petX + PetW : signX + signW) + Edge);
            Height = Px.S(high);
            fx.Width = Width;
            fx.Height = Height;
            Canvas.SetLeft(sign, Px.S(signX));
            Rect work = Native.WorkArea;
            // On the right, leave room for the panel.
            Left = right ? work.Right - Px.S(PanelWindow.Wide + 10) - Width : work.Left;
            Top = Native.Floor - Height;
            PlaceSign(mode == Mode.Enter ? signH : 0);
            PlacePet(0, mode == Mode.Enter ? PetH : 0);
        }

        /// <summary>Straight to the waiting pose with the sign held up, skipping the peek (used for snapshots).</summary>
        public void SkipIntro()
        {
            Sprites.Set(pet, Sprites.Hold);
            Go(Mode.Wait);
            PlacePet(0, 0);
            PlaceSign(0);
            if (more != null) more.Visibility = Visibility.Visible;
        }

        static readonly string[] Openers = { "fetched this for you:", "sniffed this out:", "dug this up:", "you buried this one:", "ears up, it's time:" };

        void BuildSign()
        {
            Theme t = Theme.Now;
            sign.Children.Clear();
            more = null;
            if (Picking) { BuildQuestion(t); return; }
            bool rpg = t.Village;
            string opener = Saying ? null : Openers[Math.Abs(items[0].Task.Text.Sum(c => (int)c)) % Openers.Length];
            StackPanel body = new StackPanel();
            int from = 0;
            if (rpg)
            {
                // Like a line of game dialogue: the speaker's name first, in gold.
                TextBlock first = Line(t, "", t.Ink);
                first.Margin = new Thickness(0);
                first.Inlines.Add(new Run(t.Cased("DORA:")) { Foreground = t.Accent });
                if (Saying)
                {
                    first.Inlines.Add(new Run(t.Cased(" " + items[0].Say)) { Foreground = t.Ink });
                    from = 1;
                }
                else first.Inlines.Add(new Run(t.Cased(" " + opener)) { Foreground = t.Soft });
                body.Children.Add(first);
            }
            else if (opener != null) body.Children.Add(Line(t, opener, t.Soft));
            for (int i = from; i < items.Count && i < 5; i++)
                body.Children.Add(Line(t, items[i].Say ?? items[i].Task.Text.Trim(), t.Ink));
            if (items.Count > 5) body.Children.Add(Line(t, "+ " + (items.Count - 5) + " more", t.Soft));

            // "done" does just what clicking Dora does; the rest put the task off.
            FrameworkElement[] chips = Saying
                ? new[] { Ui.Button("ok", true, Done) }
                : new[]
                {
                    Ui.Button("done", true, Done),
                    Ui.Button("10 min", false, delegate { Later(DateTime.Now.AddMinutes(10)); }),
                    Ui.Button("1 hour", false, delegate { Later(DateTime.Now.AddHours(1)); }),
                    Ui.Button(Evening.Date == DateTime.Today ? "tonight" : "tomorrow", false, delegate { Later(Evening); })
                };
            // A village choice already starts with room for the pointing hand, so it needs less of a gap.
            StackPanel buttons = Ui.Row(rpg ? 2 : 3, chips);
            buttons.Margin = Px.T(0, rpg ? 5 : 4, 0, 0);
            body.Children.Add(buttons);

            string time = items.Min(i => i.Shown).ToString("HH:mm");
            if (rpg) Dialogue(t, body, time);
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

        /// <summary>First run: "which look do you like?", with the two looks to click. Always on the default (hills) sign.</summary>
        void BuildQuestion(Theme t)
        {
            StackPanel body = new StackPanel();
            TextBlock ask = t.Text("hi! i'm dora. which look do you like?", t.Ink);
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

        /// <summary>Hills: a wooden board on a post that stands on the taskbar, with the time on a little plate nailed below the board.</summary>
        void Signpost(Theme t, FrameworkElement body, string time)
        {
            WoodBox board = new WoodBox(t, Px.T(7, 5, 7, 6));
            board.Child = body;
            board.Measure(Any);
            // The post is centred under the board, on whole art pixels.
            double wide = Math.Round(board.DesiredSize.Width / Px.U), at = Math.Floor((wide - Post.Wide) / 2);

            StackPanel stand = new StackPanel();
            stand.Children.Add(new Post(t, at, 4, true));
            stand.Children.Add(board);
            double foot = 24;
            Grid below = new Grid();
            if (time != null)
            {
                // Wide enough sides that the nails clear the numbers.
                WoodBox plate = new WoodBox(t, Px.T(6, 1, 6, 1));
                plate.Child = t.Text(time, t.Ink);
                plate.Measure(Any);
                double w = Math.Round(plate.DesiredSize.Width / Px.U), h = Math.Round(plate.DesiredSize.Height / Px.U);
                plate.HorizontalAlignment = HorizontalAlignment.Left;
                plate.VerticalAlignment = VerticalAlignment.Top;
                plate.Margin = Px.T(Math.Max(0, at + Post.Wide / 2 - Math.Floor(w / 2)), 2, 0, 0);
                foot = h + 9;
                below.Children.Add(new Post(t, at, foot, false));
                below.Children.Add(plate);
            }
            else below.Children.Add(new Post(t, at, foot, false));
            stand.Children.Add(below);
            sign.Children.Add(stand);
            lift = 0;
        }

        /// <summary>Village: a game dialogue box, the time on a little tab over its top-left corner and a blinking "more" arrow.</summary>
        void Dialogue(Theme t, FrameworkElement body, string time)
        {
            RpgBox tab = new RpgBox(t, Px.T(3, 0, 3, 0));
            tab.Child = t.Text(time, t.Time);
            tab.Measure(Any);
            tab.HorizontalAlignment = HorizontalAlignment.Left;
            tab.VerticalAlignment = VerticalAlignment.Top;
            tab.Margin = Px.T(6, 0, 0, 0);

            RpgBox box = new RpgBox(t, Px.T(8, 6, 8, 8));
            box.Child = body;
            box.HorizontalAlignment = HorizontalAlignment.Left;
            box.VerticalAlignment = VerticalAlignment.Top;
            // The tab covers the top 2 px of the box's border.
            box.Margin = new Thickness(0, Math.Max(0, Px.Snap(tab.DesiredSize.Height / Px.U) - Px.S(2)), 0, 0);

            // The arrow sits 3 px inside the 4-px ring, in the bottom-right corner.
            more = Art.Picture(Art.More, new Dictionary<char, Brush> { { 'X', White } });
            more.IsHitTestVisible = false;
            more.HorizontalAlignment = HorizontalAlignment.Right;
            more.VerticalAlignment = VerticalAlignment.Bottom;
            more.Margin = Px.T(0, 0, 7, 7);

            Grid all = new Grid { HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top };
            all.Children.Add(box);
            all.Children.Add(tab);
            all.Children.Add(more);
            sign.Children.Add(all);
            lift = 1;
        }

        /// <summary>8 pm today, or 9 am tomorrow once the evening has begun.</summary>
        static DateTime Evening { get { return DateTime.Now.Hour < 20 ? DateTime.Today.AddHours(20) : DateTime.Today.AddDays(1).AddHours(9); } }

        void Done()
        {
            // While asking which look, only the two pictures answer.
            if (mode != Mode.Wait || Picking) return;
            bool saying = Saying;
            if (!saying) foreach (Delivery d in items) d.Task.MarkDone(d.Day);
            Go(Mode.Celebrate);
            if (!saying) Store.Save();
        }

        /// <summary>A look picked on the question sign: wear it, a happy wiggle, and off she goes.</summary>
        void Choose(Theme look)
        {
            if (mode != Mode.Wait) return;
            picked = true;
            Store.Data.Look = look.Name;
            Go(Mode.Celebrate);
            Store.Save();
        }

        void Later(DateTime back)
        {
            if (mode != Mode.Wait) return;
            foreach (Delivery d in items) d.Task.Snooze(d.Day, back);
            Go(Mode.Leave);
            Store.Save();
        }

        public void Leave() { if (!Busy) Go(Mode.Leave); }

        void Go(Mode m)
        {
            mode = m;
            began = clock.Elapsed.TotalSeconds;
        }

        /// <summary>0 to 1 as t goes from a to b, slowing down at the end.</summary>
        static double Ease(double t, double a, double b)
        {
            t = Math.Max(0, Math.Min(1, (t - a) / (b - a)));
            return 1 - (1 - t) * (1 - t);
        }

        /// <summary>"down" is how far Dora is hidden behind the taskbar.</summary>
        void PlacePet(double sideways, double down)
        {
            double w = pet.Width / Px.U, h = pet.Height / Px.U;
            Canvas.SetLeft(pet, Px.Snap(petX + (PetW - w) / 2 + sideways));
            // The sitting drawings have a little empty space under the paws.
            double gap = pet.Source == Sprites.Idle ? 4 : pet.Source == Sprites.Hold ? 3 : 0;
            Canvas.SetTop(pet, Px.Snap(high - h + gap + down));
        }

        void PlaceSign(double down) { Canvas.SetTop(sign, Px.Snap(high - lift - signH + down)); }

        void Tick()
        {
            double now = clock.Elapsed.TotalSeconds, t = now - began;
            double cx = petX + PetW / 2, mouth = high - 41;
            // Only real tasks earn a biscuit and a paw.
            bool treat = !Saying && !Picking;

            if (mode == Mode.Enter)
            {
                // Ears and eyes first, a look to each side, then all the way up, hoisting the sign.
                double down = PetH - Peek * Ease(t, 0.1, 0.4) - (PetH - Peek + 4) * Ease(t, 1.2, 1.42) + 4 * Ease(t, 1.42, 1.54);
                double look = t > 0.55 && t < 0.8 ? -2 : t > 0.8 && t < 1.05 ? 2 : 0;
                PlacePet(look, down);
                PlaceSign((signH + 4) * (1 - Ease(t, 1.6, 1.85)));
                if (t > 1.78) Sprites.Set(pet, Sprites.Hold);
                if (t > 1.9) { PlacePet(0, 0); PlaceSign(0); Go(Mode.Wait); }
            }
            else if (mode == Mode.Wait)
            {
                // A slow breath, so Dora looks alive without being distracting.
                PlacePet(0, t % 1.6 < 0.8 ? 0 : 1);
                if (Saying && t > 25) Go(Mode.Leave);
            }
            else if (mode == Mode.Celebrate)
            {
                PlaceSign((signH + 4) * Ease(t, 0, 0.25));
                if (t < Caught)
                {
                    Sprites.Set(pet, Sprites.Idle);
                    if (treat && !thrown) { fx.Biscuit(cx, -6, mouth, Caught, now); thrown = true; }
                    PlacePet(0, 0);
                }
                else if (t < Happy)
                {
                    if (!caught)
                    {
                        caught = true;
                        if (treat)
                        {
                            fx.Crumbs(cx, mouth, now);
                            fx.PawUp(cx, high - PetH - 8, "+" + items.Count, now);
                        }
                    }
                    Sprites.Set(pet, Sprites.Celebrate);
                    PlacePet(Math.Round(Math.Sin(t * 22) * 2), 0);
                }
                else
                {
                    Sprites.Set(pet, Sprites.Idle);
                    PlacePet(0, PetH * Ease(t, Happy, Ducked));
                    if (t > Ducked + 0.1) Finish();
                }
            }
            else
            {
                Sprites.Set(pet, Sprites.Idle);
                PlaceSign((signH + 4) * Ease(t, 0, 0.25));
                PlacePet(0, PetH * Ease(t, 0.25, 0.65));
                if (t > 0.75) Finish();
            }
            // The dialogue's "more" arrow blinks while Dora waits: half a second on, half a second off.
            if (more != null) more.Visibility = mode != Mode.Wait || t % 1 < 0.5 ? Visibility.Visible : Visibility.Hidden;
            // Ride up and down with a taskbar that hides itself.
            double top = Native.Floor - Height;
            if (Top != top) Top = top;
            fx.Tick(now);
        }

        void Finish()
        {
            timer.Stop();
            Close();
            if (Finished != null) Finished();
        }

        protected override void OnClosed(EventArgs e)
        {
            timer.Stop();
            base.OnClosed(e);
        }

        /// <summary>The signpost's wooden pole: dark edges, a shaded right side and a few grain marks.</summary>
        class Post : FrameworkElement
        {
            public const double Wide = 6;
            readonly Theme t;
            readonly bool cap;      // the stub above the board has a dark top

            public Post(Theme theme, double left, double tall, bool top)
            {
                t = theme;
                cap = top;
                Width = Px.S(Wide);
                Height = Px.S(tall);
                HorizontalAlignment = HorizontalAlignment.Left;
                VerticalAlignment = VerticalAlignment.Top;
                Margin = Px.T(left, 0, 0, 0);
                IsHitTestVisible = false;
            }

            protected override void OnRender(DrawingContext d)
            {
                int tall = (int)Math.Round(ActualHeight / Px.U);
                Art.Dot(d, t.Dark, 0, 0, 1, tall);
                Art.Dot(d, t.Note, 1, 0, 3, tall);
                Art.Dot(d, t.Shade, 4, 0, 1, tall);
                Art.Dot(d, t.Dark, 5, 0, 1, tall);
                for (int y = 5; y + 2 < tall; y += 9) Art.Dot(d, t.Shade, 2, y, 1, 2);
                if (cap) Art.Dot(d, t.Dark, 0, 0, Wide, 1);
            }
        }
    }
}
