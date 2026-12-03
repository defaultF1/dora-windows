using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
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
        public string Key { get { return Say ?? Task.Id + Day.Ticks + Shown.Ticks + Task.Text; } }
    }

    /// <summary>Dora peeking up from behind the taskbar with a bone-shaped sign.</summary>
    public class PetWindow : Window
    {
        enum Mode { Enter, Wait, Celebrate, Leave }
        const double PetW = 66, PetH = 80, Edge = 18, Headroom = 46, Peek = 38, SignAt = 57;
        const double Caught = 0.5, Happy = 1.75, Ducked = 2.15;

        public event Action Finished;

        readonly Canvas canvas = new Canvas { ClipToBounds = true };
        readonly Image pet;
        readonly FxLayer fx = new FxLayer();
        readonly StackPanel sign = new StackPanel();
        readonly ScaleTransform facing = new ScaleTransform(1, 1);
        readonly DispatcherTimer timer = new DispatcherTimer(DispatcherPriority.Render);
        readonly System.Diagnostics.Stopwatch clock = System.Diagnostics.Stopwatch.StartNew();
        readonly bool right = Store.Data.NotesRight;
        List<Delivery> items;
        Mode mode = Mode.Enter;
        double began, petX, signX, signH, high;
        bool thrown, caught;

        /// <summary>Is Dora only saying something (good morning, focus done) rather than bringing a task?</summary>
        public bool Saying { get { return items[0].Say != null; } }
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
            sign.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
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

        static readonly string[] Openers = { "fetched this for you:", "sniffed this out:", "dug this up:", "you buried this one:", "ears up, it's time:" };

        void BuildSign()
        {
            Theme t = Theme.Now;
            sign.Children.Clear();
            StackPanel body = new StackPanel();
            if (!Saying) body.Children.Add(Px.Text(Openers[Math.Abs(items[0].Task.Text.Sum(c => (int)c)) % Openers.Length], t.Soft));
            for (int i = 0; i < items.Count && i < 5; i++)
            {
                TextBlock line = Px.Text(items[i].Say ?? items[i].Task.Text.Trim(), t.Ink);
                line.TextWrapping = TextWrapping.Wrap;
                line.MaxWidth = Px.S(170);
                line.Margin = Px.T(0, 1, 0, 0);
                body.Children.Add(line);
            }
            if (items.Count > 5) body.Children.Add(Px.Text("+ " + (items.Count - 5) + " more", t.Soft));

            StackPanel buttons = Saying
                ? Ui.Row(3, Chip("ok", t, Done))
                : Ui.Row(3, Chip("10 min", t, delegate { Later(DateTime.Now.AddMinutes(10)); }),
                    Chip("1 hour", t, delegate { Later(DateTime.Now.AddHours(1)); }),
                    Chip(Evening.Date == DateTime.Today ? "tonight" : "tomorrow", t, delegate { Later(Evening); }));
            buttons.Margin = Px.T(0, 4, 0, 0);
            body.Children.Add(buttons);

            BoneBox bone = new BoneBox(t.Note, t.Line, t.Shade, Px.T(15, 8, 15, 9));
            bone.Child = body;
            sign.Children.Add(bone);
            sign.Children.Add(new System.Windows.Shapes.Rectangle
            {
                Width = Px.S(2), Height = Px.S(6), Fill = t.Line, Margin = Px.T(0, -3, 0, 0), HorizontalAlignment = HorizontalAlignment.Center
            });
            TagBox tag = new TagBox(t.Accent, t.Line, t.Accent, Px.T(8, 2, 8, 2));
            tag.Child = Px.Text(items.Min(i => i.Shown).ToString("HH:mm"), t.AccentInk);
            tag.HorizontalAlignment = HorizontalAlignment.Center;
            tag.Margin = Px.T(0, -1, 0, 0);
            sign.Children.Add(tag);
        }

        static FrameworkElement Chip(string text, Theme t, Action click)
        {
            PixelBox b = new PixelBox(t.Chip, t.Line, Px.T(3, 1, 3, 1));
            b.Child = Px.Text(text, t.Ink);
            return Ui.Clickable(b, click);
        }

        /// <summary>8 pm today, or 9 am tomorrow once the evening has begun.</summary>
        static DateTime Evening { get { return DateTime.Now.Hour < 20 ? DateTime.Today.AddHours(20) : DateTime.Today.AddDays(1).AddHours(9); } }

        void Done()
        {
            if (mode != Mode.Wait) return;
            bool saying = Saying;
            if (!saying) foreach (Delivery d in items) d.Task.MarkDone(d.Day);
            Go(Mode.Celebrate);
            if (!saying) Store.Save();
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

        void PlaceSign(double down) { Canvas.SetTop(sign, Px.Snap(high - 1 - signH + down)); }

        void Tick()
        {
            double now = clock.Elapsed.TotalSeconds, t = now - began;
            double cx = petX + PetW / 2, mouth = high - 41;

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
                    if (!Saying && !thrown) { fx.Biscuit(cx, -6, mouth, Caught, now); thrown = true; }
                    PlacePet(0, 0);
                }
                else if (t < Happy)
                {
                    if (!caught)
                    {
                        caught = true;
                        if (!Saying)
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
    }
}
