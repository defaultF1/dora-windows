using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace Dora
{
    /// <summary>Break time: Dora trots along the taskbar and the paw prints turn into a message.</summary>
    public class BannerWindow : Window
    {
        enum Mode { Come, Wait, Petted, Go }
        const double DogW = 44, DogH = 42, Head = 26, Side = 12, Speed = 85, Patience = 15;

        public event Action Finished;

        readonly Image dog = Sprites.Make(Sprites.Walk[0]);
        readonly FxLayer fx = new FxLayer();
        readonly Trail trail;
        readonly Window ground = new Window();
        readonly DispatcherTimer timer = new DispatcherTimer(DispatcherPriority.Render);
        readonly System.Diagnostics.Stopwatch clock = System.Diagnostics.Stopwatch.StartNew();
        readonly Rect work = Native.WorkArea;
        readonly double trailX, stopX;
        Mode mode = Mode.Come;
        double x = -DogW - Side, last, began, gone = -1, settled;

        public BannerWindow(string text)
        {
            Title = "Dora break";
            Native.MakeFloating(this);
            Px.Crisp(this);
            Canvas canvas = new Canvas();
            canvas.Children.Add(dog);
            canvas.Children.Add(fx);
            Canvas.SetTop(dog, Px.S(Head));
            Content = canvas;
            dog.Cursor = Cursors.Hand;
            dog.MouseLeftButtonDown += delegate { Pet(); };
            Width = Px.S(DogW + Side * 2);
            Height = Px.S(Head + DogH);
            fx.Width = Width;
            fx.Height = Height;

            // The message lies still in the middle of the screen while Dora moves.
            trail = new Trail(text);
            trailX = Math.Max(4, Math.Round((work.Width / Px.U - trail.Wide) / 2));
            stopX = trailX + trail.Wide + 4;
            ground.Title = "Dora trail";
            Native.MakeFloating(ground, true);
            Px.Crisp(ground);
            ground.Content = trail;
            ground.Width = Px.S(trail.Wide);
            ground.Height = Px.S(Trail.Tall);
            ground.Left = work.Left + Px.S(trailX);
            Place();
            Loaded += delegate { ground.Show(); };
            timer.Interval = TimeSpan.FromMilliseconds(30);
            timer.Tick += delegate { Tick(); };
            timer.Start();
        }

        void Place()
        {
            double floor = Native.Floor;
            Left = work.Left + Px.Snap(x - Side);
            Top = floor - Height;
            ground.Top = floor - ground.Height;
        }

        void Pet()
        {
            if (mode != Mode.Come && mode != Mode.Wait) return;
            Switch(Mode.Petted);
            fx.PawUp(Side + DogW / 2, Head - 12, "", began);
        }

        void Switch(Mode m)
        {
            mode = m;
            began = clock.Elapsed.TotalSeconds;
        }

        void Tick()
        {
            double now = clock.Elapsed.TotalSeconds, t = now - began, dt = Math.Min(0.1, now - last);
            last = now;
            double wiggle = 0;
            if (mode == Mode.Come)
            {
                x += Speed * dt;
                if (x >= stopX) { x = stopX; Switch(Mode.Wait); }
            }
            else if (mode == Mode.Wait) { if (t > Patience) Switch(Mode.Go); }
            else if (mode == Mode.Petted)
            {
                wiggle = Math.Round(Math.Sin(t * 22) * 2);
                if (t > 1) Switch(Mode.Go);
            }
            else x += Speed * 1.5 * dt;

            bool walking = mode == Mode.Come || mode == Mode.Go;
            Sprites.Set(dog, Sprites.Walk[walking ? (int)(now * (mode == Mode.Go ? 12 : 8)) % 4 : 1]);
            Canvas.SetLeft(dog, Px.S(Side + wiggle));
            // The last prints go on turning into letters after Dora has stopped.
            if (!walking) settled += Speed * dt;
            trail.Reach(x + 4 - trailX + settled);

            // Once Dora has trotted off past the end, the message fades.
            if (gone < 0 && mode == Mode.Go && x > stopX + 60) gone = now;
            if (gone >= 0) ground.Opacity = Math.Max(0, 1 - (now - gone) / 0.8);
            Place();
            fx.Tick(now);
            if (work.Left + Px.S(x - Side) > work.Right && (gone < 0 || now - gone > 0.9)) Finish();
        }

        void Finish()
        {
            timer.Stop();
            ground.Close();
            Close();
            if (Finished != null) Finished();
        }

        /// <summary>The message with every letter already written (used for snapshots).</summary>
        public static FrameworkElement Written(string text)
        {
            Trail written = new Trail(text);
            written.Reach(written.Wide * 10 + 1000);
            return written;
        }

        /// <summary>Paw prints that turn into letters a moment after Dora has stepped off them.</summary>
        class Trail : FrameworkElement
        {
            public const double Tall = 26;
            const double Pad = 4, Stride = 15, Delay = 34;
            readonly Brush ink, pale;      // the look's trail colours: dark prints with a light edge
            readonly FontFamily font;      // the look's letters, twice their usual size
            readonly double Size;
            /// <summary>The top of the letters' line box, art px down. The arcade capitals fill the top of their
            /// line box, so they sit lower, or the top of their 2 px halo is cut off at the window's edge.</summary>
            readonly double top;
            public readonly double Wide;
            readonly string text;
            readonly double[] at;
            double reached = -1;

            public Trail(string words)
            {
                Theme look = Theme.Now;
                text = look.Cased(words);
                ink = look.TrailInk;
                pale = look.TrailHalo;
                font = look.Font;
                Size = look.TextSize * 2;
                top = look.Caps ? 6 : 1;
                IsHitTestVisible = false;
                Px.Crisp(this);
                at = new double[text.Length + 1];
                for (int i = 1; i <= text.Length; i++)
                    at[i] = Math.Round(Art.Letters(text.Substring(0, i), Size, ink, font).WidthIncludingTrailingWhitespace / Px.U);
                Wide = at[text.Length] + Pad * 2;
                Width = Px.S(Wide);
                Height = Px.S(Tall);
            }

            public void Reach(double art)
            {
                if (Math.Round(art) == Math.Round(reached)) return;
                reached = art;
                InvalidateVisual();
            }

            protected override void OnRender(DrawingContext d)
            {
                for (int i = 0; i < text.Length; i++)
                    if (text[i] != ' ' && reached > Pad + at[i + 1] + Delay)
                        Art.Halo(d, text[i].ToString(), Size, Pad + at[i], top, 2, pale, font);
                for (int i = 0; i < text.Length; i++)
                    if (text[i] != ' ' && reached > Pad + at[i + 1] + Delay)
                        Art.Plain(d, text[i].ToString(), Size, Pad + at[i], top, ink, font);
                int step = 0;
                for (double p = Pad; p + 9 <= Wide; p += Stride, step++)
                    if (reached > p + 9 && reached <= p + 9 + Delay)
                        Art.Stamp(d, Art.Paw, p, step % 2 == 0 ? 8 : 15, ink, pale);
            }
        }
    }
}
