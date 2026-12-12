using System;
using System.Collections.Generic;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace Dora
{
    /// <summary>
    /// Dora tows a sign on a little sled in from the nearest edge of the screen, walking backwards with the rope in her
    /// mouth. She drops the rope, sits down beside the sign and barks once. Once it has been answered the sign goes up
    /// in a puff of dust and she trots back off the way she came. The reminder (PetWindow) and the break walk
    /// (BannerWindow) are this with different signs.
    /// </summary>
    public abstract class SledWindow : Window
    {
        protected enum Mode { Enter, Wait, Celebrate, Leave }
        // Her sitting drawings are 66 by 80 and shown at Sprites.Seated, so she sits at the size she trots.
        protected const double PetW = 79, PetH = 96, DogW = 88, DogH = 84, Edge = 18, Headroom = 46, Gap = 16;
        const double K = Sprites.Seated;                // art px a pixel of the sitting drawings
        const double Lift = 2;                          // she stands on the rope, which lies along the bottom two rows
        const double PoofRoom = 24;                     // clear air over the sign for its puff of dust
        const double Pull = 115, Trot = 170;            // art px a second: towing the sign in, trotting off
        const double Stride = 14, TrotSteps = 8;        // the walk drawings change every 14 art px towing, 8 times a second trotting
        const double Sits = 0.15, Barks = 0.4;          // after she stops: when she sits down, when she barks
        const double Cheer = 0.12, Happy = 1.1, Calm = 0.4;   // after the puff: the wiggle, and when she sets off
        const double MouthX = 76, MouthY = 42;          // her mouth in the walk drawings (walk_big.png), which face right
        static readonly double[] Hop = { 2, 4, 5, 4, 2 };   // the little jump of the bark, art px, one step every 30 ms
        protected static readonly Size Any = new Size(double.PositiveInfinity, double.PositiveInfinity);

        public event Action Finished;

        readonly Canvas canvas = new Canvas { ClipToBounds = true };
        protected readonly Image pet = Sprites.Make(Sprites.Idle);
        BitmapSource drawing;                   // the drawing she shows now
        protected readonly FxLayer fx = new FxLayer();
        /// <summary>The sign with its post and sled; a subclass fills it in BuildSign.</summary>
        protected readonly Grid sign = new Grid();
        readonly RopeView rope = new RopeView();
        readonly ScaleTransform facing = new ScaleTransform(1, 1);
        readonly DispatcherTimer timer = new DispatcherTimer(DispatcherPriority.Render);
        readonly System.Diagnostics.Stopwatch clock = System.Diagnostics.Stopwatch.StartNew();
        /// <summary>Which edge she comes in from: the right one when Dora sits on the right.</summary>
        protected readonly bool fromRight = Store.Data.NotesRight;

        protected Mode mode = Mode.Enter;
        protected double high;                  // the window's height, art px
        double began, wide, left = double.NaN;  // when this mode began; the window's width and left (art px from the work area's left)
        protected double petX, signX;           // where Dora sits and where the sign stands, art px from the window's left
        double signW, signH;
        /// <summary>Where the rope is tied, art px from the sign's top-left (set by BuildSign).</summary>
        protected Point tie;
        /// <summary>Where the rope's loose end comes out of the back of the sled, art px from the sign's top-left (set by BuildSign).</summary>
        protected Point tail;
        double dogX, from, pull = double.NaN;   // the walk drawing's left while she moves; where the tow starts and how long it takes
        double setOff = double.NaN;             // where she starts trotting off from
        bool barked, poofed, cheered, sitting;
        double frozen = double.NaN;             // a fixed time, for snapshots
        /// <summary>No bark out loud (snapshots).</summary>
        protected bool Silent;

        protected SledWindow(string title)
        {
            Title = title;
            Native.MakeFloating(this);
            Px.Crisp(this);
            pet.RenderTransformOrigin = new Point(0.5, 1);
            pet.RenderTransform = facing;
            // She always faces the sign: the drawings face right.
            facing.ScaleX = fromRight ? 1 : -1;
            pet.Cursor = System.Windows.Input.Cursors.Hand;
            Show(Sprites.Idle);
            canvas.Children.Add(sign);
            canvas.Children.Add(rope);
            canvas.Children.Add(pet);
            canvas.Children.Add(fx);
            Content = canvas;
            timer.Interval = TimeSpan.FromMilliseconds(30);
            timer.Tick += delegate { Tick(); };
        }

        /// <summary>One of her drawings: a sitting one at Sprites.Seated, a walk one as drawn.</summary>
        void Show(BitmapSource s)
        {
            drawing = s;
            bool sits = s == Sprites.Idle || s == Sprites.Hold || s == Sprites.Celebrate;
            Sprites.Set(pet, s, sits ? K : 1);
        }

        /// <summary>The sign's colours for its puff of dust.</summary>
        protected virtual Brush[] Dust { get { Theme t = Theme.Now; return new[] { t.WoodHi, t.WoodMid, t.WoodLo, Brushes.White }; } }

        /// <summary>Fills "sign" (the sign standing on its sled, foot at the bottom) and sets "tie".</summary>
        protected abstract void BuildSign();

        /// <summary>Called on every tick while she sits and waits, t seconds after she sat down.</summary>
        protected virtual void Waiting(double t) { }

        /// <summary>The happy wiggle after a good answer: a subclass may add a paw or a word.</summary>
        protected virtual void Cheered(double at) { }

        /// <summary>Draws the sign afresh and works out where everything goes. Call at the end of the constructor and whenever the sign changes.</summary>
        protected void Layout()
        {
            BuildSign();
            sign.Measure(Any);
            signW = Math.Ceiling(sign.DesiredSize.Width / Px.U - 0.01);
            signH = Math.Ceiling(sign.DesiredSize.Height / Px.U - 0.01);
            high = Math.Max(PetH + Headroom, signH + PoofRoom);
            Rect work = Native.WorkArea;
            double screen = Math.Floor(work.Width / Px.U), was = left;
            if (fromRight)
            {
                // At rest she sits left of the sign, clear of the panel's place; the window reaches the screen's
                // right edge so she can tow the sign in from beyond it.
                double group = PetW + Gap + signW;
                left = Math.Max(0, Math.Floor(screen - (PanelWindow.Wide + 10) - Edge - group - Edge));
                wide = screen - left;
                petX = Edge;
                signX = Edge + PetW + Gap;
            }
            else
            {
                left = 0;
                signX = Edge;
                petX = Edge + signW + Gap;
                wide = petX + PetW + Edge;
            }
            // A sign that changes while she is still towing: she carries on from the same spot on the screen.
            if (!double.IsNaN(was) && was != left) { from += was - left; dogX += was - left; }
            Width = Px.S(wide);
            Height = Px.S(high);
            fx.Width = Width;
            fx.Height = Height;
            rope.Width = Width;
            rope.Height = Height;
            Left = work.Left + Px.S(left);
            Top = Native.Floor - Height;
            if (double.IsNaN(pull))
            {
                from = fromRight ? wide : -DogW;
                pull = Math.Max(1.4, Math.Min(3.8, Math.Abs(DogRest - from) / Pull));
                dogX = from;
            }
            Tick();
        }

        protected void Start() { timer.Start(); }

        /// <summary>How long the tow-in takes, in seconds.</summary>
        public double PullTime { get { return pull; } }

        double DogRest { get { return petX + (PetW - DogW) / 2; } }

        protected void Go(Mode m)
        {
            mode = m;
            began = Now;
        }

        double Now { get { return double.IsNaN(frozen) ? clock.Elapsed.TotalSeconds : frozen; } }

        /// <summary>For snapshots: shows the moment "t" seconds into mode "m", with no sound and no timer.</summary>
        public void PoseAt(int m, double t)
        {
            timer.Stop();
            Silent = true;
            mode = (Mode)m;
            began = 0;
            frozen = t;
            barked = poofed = cheered = false;
            setOff = double.NaN;
            sitting = false;
            dogX = DogRest;
            // Only the sitting-down moment shows the dust of her landing.
            if (mode != Mode.Enter) Sit(mode == Mode.Wait ? 0 : -10);
            Tick();
        }

        /// <summary>Straight to sitting by the sign, after the bark (used for snapshots).</summary>
        public void SkipIntro() { PoseAt((int)Mode.Wait, 30); }

        /// <summary>The sign goes up in a puff; "happy" adds a wiggle before she trots off.</summary>
        protected void Answer(bool happy) { if (mode == Mode.Wait || mode == Mode.Enter) Go(happy ? Mode.Celebrate : Mode.Leave); }

        public bool Busy { get { return mode == Mode.Celebrate || mode == Mode.Leave; } }

        /// <summary>The sign goes away and she leaves, whatever she was doing.</summary>
        public void Leave() { if (!Busy) Go(Mode.Leave); }

        void Tick()
        {
            double now = Now, t = now - began;
            if (mode == Mode.Enter)
            {
                if (t < pull)
                {
                    // Backwards, towing: quick at first, slowing down as she arrives.
                    double p = 1 - Math.Pow(1 - t / pull, 1.7);
                    dogX = from + (DogRest - from) * p;
                    double gone = Math.Abs(dogX - from);
                    Show(Sprites.Tow[(4 - (int)(gone / Stride) % 4) % 4]);
                    PlaceDog(dogX);
                    // The sled jolts over a bump now and then.
                    PlaceSign(signX + dogX - DogRest, gone % 26 < 3 && t < pull - 0.2 ? -1 : 0);
                    rope.Through(Taut(), Trail());
                }
                else if (t < pull + Sits)
                {
                    // Stopped: the rope goes slack before she lets go of it.
                    dogX = DogRest;
                    Show(Sprites.Tow[1]);
                    PlaceDog(dogX);
                    PlaceSign(signX, 0);
                    rope.Through(Slack((t - pull) / Sits), Trail());
                }
                else
                {
                    Sit(now - (t - pull - Sits));
                    Go(Mode.Wait);
                    began = now - (t - pull - Sits);
                    Tick();
                    return;
                }
            }
            else if (mode == Mode.Wait)
            {
                if (!sitting) Sit(began);
                // One bark, a moment after she sits: the sound, a little jump, and the marks of it.
                if (!barked && t >= Barks)
                {
                    barked = true;
                    if (t < Barks + 1) Bark(began + Barks);
                }
                int step = (int)((t - Barks) / 0.03);
                double jump = barked && step >= 0 && step < Hop.Length ? Hop[step] : 0;
                // She plops down from a little hop; otherwise a slow breath, so she looks alive without being distracting.
                double land = t < 0.04 ? -3 : t < 0.08 ? -1 : 0;
                PlacePet(0, jump > 0 ? -jump : land < 0 ? land : t % 1.6 < 0.8 ? 0 : 1);
                Waiting(t);
            }
            else
            {
                if (!poofed)
                {
                    poofed = true;
                    Poof(began);
                }
                // The sign vanishes once the cloud has swelled over it.
                if (t >= 0.06 && sign.Visibility == Visibility.Visible)
                {
                    sign.Visibility = Visibility.Hidden;
                    rope.Through(null);
                }
                bool happy = mode == Mode.Celebrate;
                double stay = happy ? Happy : Calm;
                if (t < stay)
                {
                    if (!sitting) { Show(Sprites.Tow[1]); PlaceDog(dogX); }
                    else if (happy && t >= Cheer)
                    {
                        if (!cheered) { cheered = true; Cheered(began + Cheer); }
                        Show(Sprites.Celebrate);
                        PlacePet(Math.Round(Math.Sin(t * 22) * 2), 0);
                    }
                    else { Show(Sprites.Idle); PlacePet(0, 0); }
                }
                else
                {
                    // Off she trots, back the way she came.
                    if (double.IsNaN(setOff)) setOff = sitting ? DogRest : dogX;
                    double x = setOff + (fromRight ? 1 : -1) * Trot * (t - stay);
                    Show(Sprites.Tow[(int)(now * TrotSteps) % 4]);
                    PlaceDog(x);
                    if ((fromRight && x > wide) || (!fromRight && x < -DogW)) { Finish(); return; }
                }
            }
            // Ride up and down with a taskbar that hides itself.
            double top = Native.Floor - Height;
            if (double.IsNaN(frozen) && Top != top) Top = top;
            fx.Tick(now);
        }

        /// <summary>She lets go of the rope and sits down by the sign, kicking up a little dust as she lands.</summary>
        void Sit(double at)
        {
            sitting = true;
            Show(Sprites.Idle);
            PlacePet(0, 0);
            PlaceSign(signX, 0);
            rope.Through(Dropped(), Trail());
            fx.Kick(petX + PetW / 2, high - Lift - 3, 22, at);
        }

        void Bark(double at)
        {
            Theme t = Theme.Now;
            double top = high - Lift - PetH + 4 * K;
            if (t.Village)
            {
                // The game's "!" floating just over her head (the middle of which is a little left of the drawing's).
                double head = petX + Math.Round(fromRight ? 30 * K : PetW - 30 * K);
                fx.Emote(head, top - 22, at);
            }
            else
            {
                // Just clear of her head, which is a little off the middle of the drawing (and the drawing is turned
                // round when she sits on the right). Rows 12 to 22 of it reach from x 4 to 53 (times K, shown bigger).
                double headLeft = Math.Round(fromRight ? 4 * K : PetW - 54 * K), headRight = Math.Round(fromRight ? 54 * K - 1 : PetW - 1 - 4 * K);
                fx.BarkMarks(petX + headLeft - 1, petX + headRight + 2, top + Math.Round(12 * K), at);
            }
            if (!Silent) Sound.Bark();
        }

        void Poof(double at)
        {
            double x = Canvas.GetLeft(sign) / Px.U, y = Canvas.GetTop(sign) / Px.U;
            fx.Poof(x, y, signW, signH, Dust, at);
        }

        /// <summary>The walk drawing with its left at x.</summary>
        void PlaceDog(double x)
        {
            Canvas.SetLeft(pet, Px.Snap(x));
            Canvas.SetTop(pet, Px.Snap(high - Lift - DogH));
        }

        /// <summary>A sitting drawing in her place, moved sideways or down.</summary>
        protected void PlacePet(double sideways, double down)
        {
            double w = pet.Width / Px.U, h = pet.Height / Px.U;
            Canvas.SetLeft(pet, Px.Snap(petX + (PetW - w) / 2 + sideways));
            // The sitting drawing has a little empty space under the paws.
            double gap = drawing == Sprites.Idle ? 4 * K : 0;
            Canvas.SetTop(pet, Px.Snap(high - Lift - h + gap + down));
        }

        void PlaceSign(double x, double down)
        {
            Canvas.SetLeft(sign, Px.Snap(x));
            Canvas.SetTop(sign, Px.Snap(high - signH + down));
        }

        Point Mouth
        {
            get { return new Point(dogX + (fromRight ? MouthX : DogW - 1 - MouthX), high - Lift - DogH + MouthY); }
        }

        Point Tied
        {
            get { return new Point(Canvas.GetLeft(sign) / Px.U + tie.X, Canvas.GetTop(sign) / Px.U + tie.Y); }
        }

        Point Behind
        {
            get { return new Point(Canvas.GetLeft(sign) / Px.U + tail.X, Canvas.GetTop(sign) / Px.U + tail.Y); }
        }

        List<Point> Taut() { return Sag(Mouth, Tied, 1.5); }

        /// <summary>From pulled tight (0) to hanging loose (1).</summary>
        List<Point> Slack(double k) { return Sag(Mouth, Tied, 1.5 + 9 * Math.Min(1, k)); }

        /// <summary>The rope she let go of: straight along the ground from the sled, under her and a little past her, to its loop.</summary>
        List<Point> Dropped()
        {
            Point a = Tied;
            double d = fromRight ? -1 : 1;
            double end = fromRight ? petX - 7 : petX + PetW + 7;
            List<Point> p = new List<Point> { a, new Point(end, a.Y) };
            Loop(p, end, a.Y, d);
            return p;
        }

        /// <summary>The rope's other end, lying along the ground behind the sled out to the sign's far side, with a loop on it.</summary>
        List<Point> Trail()
        {
            Point a = Behind;
            double d = fromRight ? 1 : -1, x = Canvas.GetLeft(sign) / Px.U;
            double end = fromRight ? Math.Max(a.X + 4, x + signW - 10) : Math.Min(a.X - 4, x + 9);
            List<Point> p = new List<Point> { a, new Point(end, a.Y) };
            Loop(p, end, a.Y, d);
            return p;
        }

        /// <summary>A small loop at the end of a rope lying along the ground at row y, reaching from x seven pixels on in direction d.</summary>
        static void Loop(List<Point> p, double x, double y, double d)
        {
            p.Add(new Point(x + 7 * d, y));
            p.Add(new Point(x + 7 * d, y - 4));
            p.Add(new Point(x + d, y - 4));
            p.Add(new Point(x + d, y - 1));
        }

        static List<Point> Sag(Point a, Point b, double depth)
        {
            List<Point> p = new List<Point>();
            for (int i = 0; i <= 16; i++)
            {
                double k = i / 16.0;
                p.Add(new Point(a.X + (b.X - a.X) * k, a.Y + (b.Y - a.Y) * k + depth * 4 * k * (1 - k)));
            }
            return p;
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
    }

    /// <summary>A thin twisted rope, two art px thick, light and dark strands taking turns.</summary>
    public class RopeView : FrameworkElement
    {
        // Gold, like plaited hemp in the sun: a light strand and a mid one taking turns, a shaded one underneath.
        static readonly Brush Light = Px.B("#F4CE8C"), Mid = Px.B("#D69A50"), Dark = Px.B("#7A4318");
        List<Point>[] pieces;

        public RopeView() { IsHitTestVisible = false; Px.Crisp(this); }

        /// <summary>Draws the rope through these runs of points (none hides it).</summary>
        public void Through(params List<Point>[] runs)
        {
            pieces = runs;
            InvalidateVisual();
        }

        protected override void OnRender(DrawingContext d)
        {
            if (pieces == null) return;
            HashSet<long> done = new HashSet<long>();
            foreach (List<Point> points in pieces)
            for (int s = 0; points != null && s + 1 < points.Count; s++)
            {
                Point a = points[s], b = points[s + 1];
                int n = (int)Math.Ceiling(Math.Max(Math.Abs(b.X - a.X), Math.Abs(b.Y - a.Y))) + 1;
                for (int i = 0; i <= n; i++)
                {
                    int x = (int)Math.Floor(a.X + (b.X - a.X) * i / n), y = (int)Math.Floor(a.Y + (b.Y - a.Y) * i / n);
                    if (!done.Add(((long)x << 32) ^ (uint)y)) continue;
                    bool twist = ((x >> 1) + (y >> 1)) % 2 == 0;
                    Art.Dot(d, twist ? Light : Mid, x, y, 1, 1);
                    Art.Dot(d, twist ? Mid : Dark, x, y + 1, 1, 1);
                }
            }
        }
    }

    /// <summary>The sled under a sign: one flat plank with rounded ends, a post standing on its top; the rope comes out of both ends.</summary>
    public class SledView : FrameworkElement
    {
        /// <summary>The plank's height.</summary>
        public const double Tall = 5;
        readonly Theme t;
        readonly bool tipLeft;
        readonly int wide;

        public SledView(Theme theme, int w, bool tipOnLeft)
        {
            t = theme;
            wide = w;
            tipLeft = tipOnLeft;
            Width = Px.S(w);
            Height = Px.S(Tall);
            IsHitTestVisible = false;
            Px.Crisp(this);
        }

        /// <summary>
        /// Where the rope comes out of the front (towards Dora) and the back, art px from the sled's top-left: just past
        /// each end, along the plank's two bottom rows, which is where a rope lying on the ground runs.
        /// </summary>
        public Point Tie { get { return new Point(tipLeft ? -1 : wide, Tall - 2); } }
        public Point Back { get { return new Point(tipLeft ? wide : -1, Tall - 2); } }

        protected override void OnRender(DrawingContext d)
        {
            // A dark edge with the corners cut off, a light row along the top, the face, and a shaded row along the bottom.
            int w = wide;
            Art.Dot(d, t.WoodDark, 1, 0, w - 2, 1);
            Art.Dot(d, t.WoodDark, 0, 1, 1, 3);
            Art.Dot(d, t.WoodDark, w - 1, 1, 1, 3);
            Art.Dot(d, t.WoodHi, 1, 1, w - 2, 1);
            Art.Dot(d, t.WoodMid, 1, 2, w - 2, 1);
            Art.Dot(d, t.WoodLo, 1, 3, w - 2, 1);
            Art.Dot(d, t.WoodDark, 1, 4, w - 2, 1);
        }
    }

    /// <summary>Wooden shapes in a look's wood colours: a dark edge all round, a light row under the top edge, a dark line every 7 rows.</summary>
    public static class Wood
    {
        public static void Fill(DrawingContext d, Theme t, bool[,] m)
        {
            int w = m.GetLength(0), h = m.GetLength(1);
            Func<int, int, bool> on = delegate(int x, int y) { return x >= 0 && y >= 0 && x < w && y < h && m[x, y]; };
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    if (!m[x, y]) continue;
                    bool edge = !on(x - 1, y) || !on(x + 1, y) || !on(x, y - 1) || !on(x, y + 1);
                    bool underTop = !edge && on(x, y - 1) && !(on(x - 1, y - 1) && on(x + 1, y - 1) && on(x, y - 2));
                    Brush b = edge ? t.WoodDark : underTop ? t.WoodHi : y % 7 == 0 ? t.WoodLo : t.WoodMid;
                    Art.Dot(d, b, x, y, 1, 1);
                }
        }
    }

    /// <summary>A signpost's wooden pole, 6 art px wide: dark edges, a shaded right side and a few grain marks.</summary>
    public class Post : FrameworkElement
    {
        public const double Wide = 6;
        readonly Theme t;
        readonly bool cap;      // the stub above a board has a dark top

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
            Art.Dot(d, t.WoodDark, 0, 0, 1, tall);
            Art.Dot(d, t.WoodMid, 1, 0, 3, tall);
            Art.Dot(d, t.WoodLo, 4, 0, 1, tall);
            Art.Dot(d, t.WoodDark, 5, 0, 1, tall);
            for (int y = 5; y + 2 < tall; y += 9) Art.Dot(d, t.WoodLo, 2, y, 1, 2);
            if (cap) Art.Dot(d, t.WoodDark, 0, 0, Wide, 1);
        }
    }

    /// <summary>An arrow-shaped wooden board pointing one way, with a few lines of words on it (the break walk).</summary>
    public class ArrowBoard : FrameworkElement
    {
        static readonly Brush Nail = Px.B("#8C8C8C"), NailShine = Px.B("#E0E0E0");
        static readonly Brush Cream = Px.B("#FBE3BF");
        readonly Theme t;
        readonly List<string> lines;
        readonly bool right;
        readonly int textW, tip, h;
        public readonly int Square;     // the width of the board without its point

        public ArrowBoard(Theme theme, string words, bool pointRight)
        {
            t = theme;
            right = pointRight;
            lines = Split(t, t.Cased(words));
            foreach (string l in lines) textW = Math.Max(textW, Wide(t, l));
            int planks = (int)Math.Ceiling((lines.Count * t.LineSize + 9) / 7.0);
            h = 7 * planks + 1;
            tip = h / 2 + 1;
            Square = textW + 17;
            Width = Px.S(Square + tip);
            Height = Px.S(h);
            Px.Crisp(this);
        }

        static int Wide(Theme t, string s)
        {
            return (int)Math.Ceiling(Art.Letters(s, t.TextSize, Brushes.White, t.Font).WidthIncludingTrailingWhitespace / Px.U - 0.01);
        }

        /// <summary>One line if it is short, else two (or three) lines as even as can be, breaking after "!" or "," where that is as good.</summary>
        static List<string> Split(Theme t, string s)
        {
            string[] w = s.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            if (w.Length < 2 || Wide(t, s) <= 150) return new List<string> { s };
            List<string> best = null;
            double score = double.MaxValue;
            for (int i = 1; i < w.Length; i++)
            {
                string a = string.Join(" ", w, 0, i), b = string.Join(" ", w, i, w.Length - i);
                double sc = Math.Max(Wide(t, a), Wide(t, b)) - (".!?,;:".IndexOf(a[a.Length - 1]) >= 0 ? 24 : 0);
                if (sc < score) { score = sc; best = new List<string> { a, b }; }
            }
            if (Math.Max(Wide(t, best[0]), Wide(t, best[1])) <= 200 || w.Length < 3) return best;
            for (int i = 1; i < w.Length - 1; i++)
                for (int j = i + 1; j < w.Length; j++)
                {
                    string a = string.Join(" ", w, 0, i), b = string.Join(" ", w, i, j - i), c = string.Join(" ", w, j, w.Length - j);
                    double sc = Math.Max(Wide(t, a), Math.Max(Wide(t, b), Wide(t, c)));
                    if (sc < score) { score = sc; best = new List<string> { a, b, c }; }
                }
            return best;
        }

        protected override void OnRender(DrawingContext d)
        {
            int w = Square + tip;
            bool[,] m = new bool[w, h];
            double c = (h - 1) / 2.0;
            for (int x = 0; x < w; x++)
                for (int y = 0; y < h; y++)
                {
                    int j = right ? x - Square : (tip - 1) - x;     // how far into the point
                    m[x, y] = right ? (x < Square || Math.Abs(y - c) <= c - j) : (x >= tip || Math.Abs(y - c) <= c - j);
                }
            Wood.Fill(d, t, m);
            int nx = right ? 3 : w - 5;
            foreach (int ny in new[] { 3, h - 5 })
            {
                Art.Dot(d, Nail, nx, ny, 2, 2);
                Art.Dot(d, NailShine, nx, ny, 1, 1);
            }
            // The words, centred on the square part, their capitals' middle on the board's middle.
            int x0 = right ? 0 : tip;
            FormattedText probe = Art.Letters("H", t.TextSize, Brushes.White, t.Font);
            double baseline = probe.Baseline / Px.U, block = (lines.Count - 1) * t.LineSize + 7;
            double y0 = Math.Round((h - block) / 2.0) - Math.Round(baseline - 7);
            for (int i = 0; i < lines.Count; i++)
            {
                double x = x0 + 9 + Math.Floor((textW - Wide(t, lines[i])) / 2.0), y = y0 + i * t.LineSize;
                Art.EdgedText(d, lines[i], t.TextSize, x, y, 1, Cream, t.WoodDark, t.Font);
            }
        }
    }

    /// <summary>Dora's one sound: a single bark when she arrives (sounds/bark.wav: a real-sounding small-dog "arf",
    /// generated as a sound effect, trimmed to a quarter second with a soft start and end).</summary>
    public static class Sound
    {
        static System.Media.SoundPlayer bark;

        public static void Bark()
        {
            if (Store.Data.Hush) return;
            try
            {
                if (bark == null)
                {
                    string file = Path.Combine(Px.Root, "sounds", "bark.wav");
                    if (!File.Exists(file)) return;
                    bark = new System.Media.SoundPlayer(file);
                    bark.Load();
                }
                bark.Play();
            }
            catch (Exception) { }
        }
    }
}
