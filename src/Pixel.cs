using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Dora
{
    /// <summary>Everything is laid out on a grid of "art pixels" that are always a whole number of screen pixels.</summary>
    public static class Px
    {
        public static double U = 2;       // one art pixel, in WPF units
        public static double Dpi = 1;     // screen pixels per WPF unit
        public static FontFamily Font;
        public static readonly string Root = AppDomain.CurrentDomain.BaseDirectory;

        public static void Init()
        {
            using (System.Drawing.Graphics g = System.Drawing.Graphics.FromHwnd(IntPtr.Zero)) Dpi = g.DpiX / 96.0;
            U = Math.Max(1, Math.Round(1.6 * Dpi)) / Dpi;
            Font = new FontFamily(new Uri("file:///" + Root.Replace('\\', '/') + "fonts/"), "./#Dora Pixel, Segoe UI");
        }

        public static double S(double art) { return art * U; }
        public static Thickness T(double l, double t, double r, double b) { return new Thickness(S(l), S(t), S(r), S(b)); }
        public static double Snap(double art) { return Math.Round(art) * U; }

        public static Brush B(string hex)
        {
            SolidColorBrush b = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
            b.Freeze();
            return b;
        }

        public static void Crisp(DependencyObject o)
        {
            RenderOptions.SetBitmapScalingMode(o, BitmapScalingMode.NearestNeighbor);
            RenderOptions.SetEdgeMode(o, EdgeMode.Aliased);
            TextOptions.SetTextFormattingMode(o, TextFormattingMode.Display);
            TextOptions.SetTextRenderingMode(o, TextRenderingMode.Aliased);
        }

        public static TextBlock Text(string s, Brush color)
        {
            return new TextBlock
            {
                Text = s, FontFamily = Font, FontSize = S(10), Foreground = color,
                LineHeight = S(11), LineStackingStrategy = LineStackingStrategy.BlockLineHeight,
                VerticalAlignment = VerticalAlignment.Center
            };
        }
    }

    public class Theme
    {
        public string Name;
        public Brush Panel, Row, Line, Ink, Soft, Accent, AccentInk, Button, Time, Note, Shade, Chip, Sky, Grass;

        public static readonly Theme[] All =
        {
            new Theme
            {
                Name = "garden", Panel = Px.B("#DDE8CC"), Row = Px.B("#EEF4E0"), Line = Px.B("#37492F"), Ink = Px.B("#33432C"), Soft = Px.B("#66795C"),
                Accent = Px.B("#E9A55F"), AccentInk = Px.B("#4B2A0C"), Button = Px.B("#FAFCF3"), Time = Px.B("#A9531A"),
                Note = Px.B("#FFFAEC"), Shade = Px.B("#F0DDB4"), Chip = Px.B("#E3EDC9"), Sky = Px.B("#BCE0E6"), Grass = Px.B("#8DBB66")
            },
            new Theme
            {
                Name = "ocean", Panel = Px.B("#CFE3EA"), Row = Px.B("#E4F0F4"), Line = Px.B("#22404F"), Ink = Px.B("#1F3B49"), Soft = Px.B("#587888"),
                Accent = Px.B("#F0B25E"), AccentInk = Px.B("#4A2C08"), Button = Px.B("#F7FCFD"), Time = Px.B("#1B7182"),
                Note = Px.B("#F8FDFE"), Shade = Px.B("#D3E6EA"), Chip = Px.B("#CDE9E4"), Sky = Px.B("#A9D8F0"), Grass = Px.B("#E8D6A4")
            },
            new Theme
            {
                Name = "biscuit", Panel = Px.B("#F0DFC3"), Row = Px.B("#F9EFDD"), Line = Px.B("#573C24"), Ink = Px.B("#523921"), Soft = Px.B("#856C4D"),
                Accent = Px.B("#8DBB76"), AccentInk = Px.B("#1E3314"), Button = Px.B("#FFFAF0"), Time = Px.B("#A8571C"),
                Note = Px.B("#FFFBF2"), Shade = Px.B("#F0DDBF"), Chip = Px.B("#E3EBCB"), Sky = Px.B("#BFDDEB"), Grass = Px.B("#A4C477")
            },
            new Theme
            {
                Name = "night", Panel = Px.B("#1D2A29"), Row = Px.B("#283938"), Line = Px.B("#0A1212"), Ink = Px.B("#E6EFE2"), Soft = Px.B("#8CA39B"),
                Accent = Px.B("#E39B52"), AccentInk = Px.B("#241304"), Button = Px.B("#344846"), Time = Px.B("#F2B676"),
                Note = Px.B("#233231"), Shade = Px.B("#1A2625"), Chip = Px.B("#3B5350"), Sky = Px.B("#21384F"), Grass = Px.B("#355B3E")
            }
        };

        public static Theme Now
        {
            get
            {
                foreach (Theme t in All) if (t.Name == Store.Data.Look) return t;
                return All[0];
            }
        }
    }

    /// <summary>A box with a one-pixel outline and notched pixel corners.</summary>
    public class PixelBox : Decorator
    {
        public Brush Fill, Line;
        public Thickness Pad;

        public PixelBox(Brush fill, Brush line, Thickness pad)
        {
            Fill = fill; Line = line; Pad = pad;
            SnapsToDevicePixels = true;
        }

        Thickness Full { get { return new Thickness(Pad.Left + Px.U, Pad.Top + Px.U, Pad.Right + Px.U, Pad.Bottom + Px.U); } }

        protected override Size MeasureOverride(Size c)
        {
            Thickness f = Full;
            double w = f.Left + f.Right, h = f.Top + f.Bottom;
            if (Child == null) return new Size(w, h);
            Child.Measure(new Size(Math.Max(0, c.Width - w), Math.Max(0, c.Height - h)));
            // Round up to whole art pixels so every edge lands on the grid.
            return new Size(Math.Ceiling((Child.DesiredSize.Width + w) / Px.U - 0.01) * Px.U,
                            Math.Ceiling((Child.DesiredSize.Height + h) / Px.U - 0.01) * Px.U);
        }

        protected override Size ArrangeOverride(Size a)
        {
            Thickness f = Full;
            if (Child != null)
                Child.Arrange(new Rect(f.Left, f.Top, Math.Max(0, a.Width - f.Left - f.Right), Math.Max(0, a.Height - f.Top - f.Bottom)));
            return a;
        }

        protected override void OnRender(DrawingContext d)
        {
            double u = Px.U, w = ActualWidth, h = ActualHeight;
            if (w < 2 * u || h < 2 * u) return;
            d.DrawRectangle(Fill, null, new Rect(u, u, w - 2 * u, h - 2 * u));
            d.DrawRectangle(Line, null, new Rect(u, 0, w - 2 * u, u));
            d.DrawRectangle(Line, null, new Rect(u, h - u, w - 2 * u, u));
            d.DrawRectangle(Line, null, new Rect(0, u, u, h - 2 * u));
            d.DrawRectangle(Line, null, new Rect(w - u, u, u, h - 2 * u));
        }
    }

    /// <summary>A bone-shaped sign: a plank with two knobs at each end.</summary>
    public class BoneBox : Decorator
    {
        protected const double Knob = 9;
        public Brush Fill, Line, Shade;
        public Thickness Pad;

        public BoneBox(Brush fill, Brush line, Brush shade, Thickness pad)
        {
            Fill = fill; Line = line; Shade = shade; Pad = pad;
            SnapsToDevicePixels = true;
        }

        protected override Size MeasureOverride(Size c)
        {
            double w = Pad.Left + Pad.Right, h = Pad.Top + Pad.Bottom;
            if (Child == null) return new Size(w, h);
            Child.Measure(new Size(Math.Max(0, c.Width - w), Math.Max(0, c.Height - h)));
            return new Size(Math.Ceiling((Child.DesiredSize.Width + w) / Px.U - 0.01) * Px.U,
                            Math.Ceiling((Child.DesiredSize.Height + h) / Px.U - 0.01) * Px.U);
        }

        protected override Size ArrangeOverride(Size a)
        {
            if (Child != null)
                Child.Arrange(new Rect(Pad.Left, Pad.Top, Math.Max(0, a.Width - Pad.Left - Pad.Right), Math.Max(0, a.Height - Pad.Top - Pad.Bottom)));
            return a;
        }

        protected static bool Round(double x, double y, double cx, double cy, double r)
        {
            return (x + 0.5 - cx) * (x + 0.5 - cx) + (y + 0.5 - cy) * (y + 0.5 - cy) <= r * r;
        }

        protected virtual bool Inside(int x, int y, int w, int h)
        {
            if (x >= 5 && x < w - 5 && y >= 3 && y < h - 3) return true;
            return Round(x, y, Knob, Knob, Knob) || Round(x, y, Knob, h - Knob, Knob)
                || Round(x, y, w - Knob, Knob, Knob) || Round(x, y, w - Knob, h - Knob, Knob);
        }

        protected override void OnRender(DrawingContext d)
        {
            int w = (int)Math.Round(ActualWidth / Px.U), h = (int)Math.Round(ActualHeight / Px.U);
            Func<int, int, bool> on = delegate(int x, int y) { return x >= 0 && y >= 0 && x < w && y < h && Inside(x, y, w, h); };
            for (int y = 0; y < h; y++)
            {
                int start = 0;
                Brush run = null;
                for (int x = 0; x <= w; x++)
                {
                    Brush b = null;
                    if (x < w && on(x, y))
                        b = !on(x - 1, y) || !on(x + 1, y) || !on(x, y - 1) || !on(x, y + 1) ? Line
                            : !on(x, y + 2) || !on(x, y + 3) ? Shade : Fill;
                    if (b == run) continue;
                    if (run != null) d.DrawRectangle(run, null, new Rect(start * Px.U, y * Px.U, (x - start) * Px.U, Px.U));
                    run = b;
                    start = x;
                }
            }
        }
    }

    /// <summary>The round collar tag that hangs under the bone.</summary>
    public class TagBox : BoneBox
    {
        public TagBox(Brush fill, Brush line, Brush shade, Thickness pad) : base(fill, line, shade, pad) { }

        protected override bool Inside(int x, int y, int w, int h)
        {
            double r = h / 2.0;
            return (x >= r && x < w - r) || Round(x, y, r, r, r) || Round(x, y, w - r, r, r);
        }
    }

    public static class Ui
    {
        public static FrameworkElement Button(string text, bool on, Action click)
        {
            Theme t = Theme.Now;
            PixelBox box = new PixelBox(on ? t.Accent : t.Button, t.Line, Px.T(3, 1, 3, 1));
            box.Child = Px.Text(text, on ? t.AccentInk : t.Ink);
            return Clickable(box, click);
        }

        public static FrameworkElement Clickable(FrameworkElement el, Action click)
        {
            el.Cursor = Cursors.Hand;
            el.VerticalAlignment = VerticalAlignment.Center;
            el.MouseEnter += delegate { el.Opacity = 0.8; };
            el.MouseLeave += delegate { el.Opacity = 1; };
            el.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; click(); };
            return el;
        }

        public static StackPanel Row(double gap, params FrameworkElement[] items)
        {
            StackPanel p = new StackPanel { Orientation = Orientation.Horizontal };
            for (int i = 0; i < items.Length; i++)
            {
                if (i > 0) items[i].Margin = Px.T(gap, 0, 0, 0);
                p.Children.Add(items[i]);
            }
            return p;
        }
    }

    /// <summary>Dora's pictures. Replace the PNG files in the "character" folder to change how Dora looks.</summary>
    public static class Sprites
    {
        public static BitmapSource Idle, Hold, Celebrate, Photo;
        public static BitmapSource[] Walk;

        public static void Load()
        {
            Idle = Read("idle.png");
            Hold = Read("hold.png");
            Celebrate = Read("celebrate.png");
            Photo = Read("photo.jpg");
            BitmapSource strip = Read("walk.png");
            Walk = new BitmapSource[4];
            int w = strip.PixelWidth / 4;
            for (int i = 0; i < 4; i++)
            {
                Walk[i] = new CroppedBitmap(strip, new Int32Rect(i * w, 0, w, strip.PixelHeight));
                Walk[i].Freeze();
            }
        }

        static BitmapSource Read(string name)
        {
            BitmapImage b = new BitmapImage();
            b.BeginInit();
            b.CacheOption = BitmapCacheOption.OnLoad;
            b.UriSource = new Uri(Path.Combine(Px.Root, "character", name));
            b.EndInit();
            b.Freeze();
            return b;
        }

        public static Image Make(BitmapSource s)
        {
            Image i = new Image { Stretch = Stretch.Fill };
            Px.Crisp(i);
            Set(i, s);
            return i;
        }

        public static void Set(Image i, BitmapSource s)
        {
            if (i.Source == s) return;
            i.Source = s;
            i.Width = Px.S(s.PixelWidth);
            i.Height = Px.S(s.PixelHeight);
        }
    }

    /// <summary>Small hand-drawn pixel shapes.</summary>
    public static class Art
    {
        public static readonly string[] Paw =
        {
            "..XX.XX..",
            "..XX.XX..",
            "XX.....XX",
            "XX.XXX.XX",
            "..XXXXX..",
            ".XXXXXXX.",
            ".XXXXXXX.",
            "..XX.XX.."
        };
        static readonly string[] Biscuit =
        {
            ".OO.........OO.",
            "OXXO.......OXXO",
            "OXXXOOOOOOOXXXO",
            ".OXXXXXXXXXXXO.",
            ".OXSXXSXXSXXXO.",
            "OXXXOOOOOOOXXXO",
            "OXXO.......OXXO",
            ".OO.........OO."
        };
        static readonly Brush Edge = Px.B("#6B4423"), Baked = Px.B("#E2AE6B"), Hole = Px.B("#B97F42");

        public static void Dot(DrawingContext d, Brush b, double x, double y, double w, double h)
        {
            d.DrawRectangle(b, null, new Rect(Px.Snap(x), Px.Snap(y), Px.S(w), Px.S(h)));
        }

        /// <summary>One colour with a pale outline, so it shows up on any wallpaper.</summary>
        public static void Stamp(DrawingContext d, string[] rows, double x, double y, Brush ink, Brush outline)
        {
            for (int pass = 0; pass < 2; pass++)
                for (int r = 0; r < rows.Length; r++)
                    for (int c = 0; c < rows[r].Length; c++)
                        if (rows[r][c] == 'X')
                        {
                            if (pass == 0) Dot(d, outline, x + c - 1, y + r - 1, 3, 3);
                            else Dot(d, ink, x + c, y + r, 1, 1);
                        }
        }

        public static void DogBiscuit(DrawingContext d, double x, double y)
        {
            for (int r = 0; r < Biscuit.Length; r++)
                for (int c = 0; c < Biscuit[r].Length; c++)
                {
                    char k = Biscuit[r][c];
                    if (k != '.') Dot(d, k == 'O' ? Edge : k == 'S' ? Hole : Baked, Math.Round(x) - 7 + c, Math.Round(y) - 4 + r, 1, 1);
                }
        }

        public static FormattedText Letters(string text, double size, Brush b)
        {
            return new FormattedText(text, System.Globalization.CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
                new Typeface(Px.Font, FontStyles.Normal, FontWeights.Normal, FontStretches.Normal), Px.S(size), b,
                null, TextFormattingMode.Display, Px.Dpi);
        }

        public static void Plain(DrawingContext d, string text, double size, double x, double y, Brush ink)
        {
            d.DrawText(Letters(text, size, ink), new Point(Px.Snap(x), Px.Snap(y)));
        }

        /// <summary>The pale edge that goes under text, "thick" art pixels wide.</summary>
        public static void Halo(DrawingContext d, string text, double size, double x, double y, int thick, Brush outline)
        {
            FormattedText back = Letters(text, size, outline);
            for (int i = -thick; i <= thick; i++)
                for (int j = -thick; j <= thick; j++)
                    if (i != 0 || j != 0) d.DrawText(back, new Point(Px.Snap(x + i), Px.Snap(y + j)));
        }
    }

    /// <summary>Draws the treats over a pet window: falling biscuit, crumbs, and the paw that floats up.</summary>
    public class FxLayer : FrameworkElement
    {
        class Bit
        {
            public double X, Y, Vx, Vy, Gravity, Born, Life;
            public Brush Color;     // crumbs only
            public string Paw;      // the words beside a floating paw
            public bool Biscuit;
        }

        static readonly Brush[] Crumb = { Px.B("#8A5A2B"), Px.B("#6B4423"), Px.B("#FFE9C2") };
        static readonly Brush Ink = Px.B("#6B4423"), Pale = Px.B("#FFF8E8");
        static readonly Random Rng = new Random();
        readonly List<Bit> bits = new List<Bit>();
        double now;

        public FxLayer() { IsHitTestVisible = false; Px.Crisp(this); }

        /// <summary>A biscuit that lands at "to" after "life" seconds.</summary>
        public void Biscuit(double x, double from, double to, double life, double at)
        {
            bits.Add(new Bit { X = x, Y = from, Gravity = 2 * (to - from) / (life * life), Born = at, Life = life, Biscuit = true });
        }

        public void Crumbs(double x, double y, double at)
        {
            for (int i = 0; i < 14; i++)
                bits.Add(new Bit
                {
                    X = x + (Rng.NextDouble() - 0.5) * 12, Y = y + (Rng.NextDouble() - 0.5) * 4,
                    Vx = (i % 2 == 0 ? 1 : -1) * (18 + Rng.NextDouble() * 40), Vy = -15 - Rng.NextDouble() * 45, Gravity = 150,
                    Born = at, Life = 0.5 + Rng.NextDouble() * 0.4, Color = Crumb[i % 3]
                });
        }

        public void PawUp(double x, double y, string words, double at)
        {
            bits.Add(new Bit { X = x, Y = y, Vy = -13, Born = at, Life = 1.2, Paw = words });
        }

        public void Tick(double time)
        {
            now = time;
            bits.RemoveAll(b => now - b.Born > b.Life);
            InvalidateVisual();
        }

        protected override void OnRender(DrawingContext d)
        {
            foreach (Bit b in bits)
            {
                double t = now - b.Born;
                double x = b.X + b.Vx * t, y = b.Y + b.Vy * t + 0.5 * b.Gravity * t * t;
                if (b.Biscuit) { Art.DogBiscuit(d, x, y); continue; }
                d.PushOpacity(Math.Max(0, Math.Min(1, (b.Life - t) * 4)));
                if (b.Paw != null)
                {
                    double wide = b.Paw == "" ? 0 : Math.Ceiling(Art.Letters(b.Paw, 10, Ink).WidthIncludingTrailingWhitespace / Px.U) + 3;
                    double left = Math.Round(x - (wide + 9) / 2), top = Math.Round(y);
                    if (wide > 0)
                    {
                        Art.Halo(d, b.Paw, 10, left, top - 2, 1, Pale);
                        Art.Plain(d, b.Paw, 10, left, top - 2, Ink);
                    }
                    Art.Stamp(d, Art.Paw, left + wide, top, Ink, Pale);
                }
                else Art.Dot(d, b.Color, x, y, 2, 2);
                d.Pop();
            }
        }
    }

    public static class Native
    {
        [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr h, int i);
        [DllImport("user32.dll")] static extern int SetWindowLong(IntPtr h, int i, int v);

        // WM_MOUSEACTIVATE -> MA_NOACTIVATE: clicking Dora never takes the keyboard from what you are doing.
        static IntPtr NeverActivate(IntPtr h, int msg, IntPtr w, IntPtr l, ref bool handled)
        {
            if (msg != 0x0021) return IntPtr.Zero;
            handled = true;
            return new IntPtr(3);
        }

        /// <summary>A see-through, always-on-top window that never takes keyboard focus and stays out of Alt+Tab.</summary>
        public static void MakeFloating(Window w) { MakeFloating(w, false); }

        /// <summary>"ghost" also lets every click pass straight through to whatever is underneath.</summary>
        public static void MakeFloating(Window w, bool ghost)
        {
            w.WindowStyle = WindowStyle.None;
            w.AllowsTransparency = true;
            w.Background = Brushes.Transparent;
            w.Topmost = true;
            w.ShowInTaskbar = false;
            w.ShowActivated = false;
            w.ResizeMode = ResizeMode.NoResize;
            w.WindowStartupLocation = WindowStartupLocation.Manual;
            w.SourceInitialized += delegate
            {
                IntPtr h = new WindowInteropHelper(w).Handle;
                SetWindowLong(h, -20, GetWindowLong(h, -20) | 0x08000000 | 0x00000080 | (ghost ? 0x00000020 : 0));
                HwndSource.FromHwnd(h).AddHook(NeverActivate);
            };
        }

        [StructLayout(LayoutKind.Sequential)] struct Box { public int Left, Top, Right, Bottom; }
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindow(string cls, string name);
        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out Box r);

        /// <summary>The line Dora walks on: the top of the taskbar when it is showing, otherwise the bottom of the screen.</summary>
        public static double Floor
        {
            get
            {
                System.Drawing.Rectangle screen = System.Windows.Forms.Screen.PrimaryScreen.Bounds;
                double floor = WorkArea.Bottom;
                Box bar;
                IntPtr h = FindWindow("Shell_TrayWnd", null);
                if (h != IntPtr.Zero && GetWindowRect(h, out bar) && bar.Right - bar.Left > bar.Bottom - bar.Top && bar.Top > screen.Height / 2)
                    floor = Math.Min(floor, bar.Top / Px.Dpi);
                return floor;
            }
        }

        [DllImport("shell32.dll")] static extern int SHQueryUserNotificationState(out int state);
        [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr h, int id, uint mods, uint key);
        static HwndSource keys;     // kept alive for as long as Dora runs

        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr h, System.Text.StringBuilder name, int max);

        /// <summary>True while a full-screen game, video or presentation is running.</summary>
        public static bool FullScreen
        {
            get
            {
                // Windows' own "busy" state (2) is also set by harmless overlays, so only trust "game" and "presenting"...
                int state;
                if (SHQueryUserNotificationState(out state) == 0 && (state == 3 || state == 4)) return true;
                // ...and otherwise see whether the window in front is a bare one covering the whole screen.
                IntPtr h = GetForegroundWindow();
                Box r;
                if (h == IntPtr.Zero || !GetWindowRect(h, out r)) return false;
                System.Drawing.Rectangle s = System.Windows.Forms.Screen.PrimaryScreen.Bounds;
                if (r.Left > s.Left || r.Top > s.Top || r.Right < s.Right || r.Bottom < s.Bottom) return false;
                int style = GetWindowLong(h, -16);
                if ((style & 0x00C00000) == 0x00C00000 || (style & 0x01000000) != 0) return false;   // has a title bar, or just maximised
                System.Text.StringBuilder name = new System.Text.StringBuilder(64);
                GetClassName(h, name, 64);
                return name.ToString() != "Progman" && name.ToString() != "WorkerW";                  // the desktop itself
            }
        }

        /// <summary>Calls back when Ctrl+Alt+D is pressed anywhere. False if another app already owns it.</summary>
        public static bool QuickKey(Action pressed)
        {
            keys = new HwndSource(new HwndSourceParameters("DoraKeys") { ParentWindow = new IntPtr(-3), WindowStyle = 0 });
            keys.AddHook(delegate(IntPtr h, int msg, IntPtr w, IntPtr l, ref bool handled)
            {
                if (msg == 0x0312) { handled = true; pressed(); }
                return IntPtr.Zero;
            });
            return RegisterHotKey(keys.Handle, 1, 0x4003, 0x44);
        }

        /// <summary>The usable screen area in WPF units.</summary>
        public static Rect WorkArea
        {
            get
            {
                System.Drawing.Rectangle r = System.Windows.Forms.Screen.PrimaryScreen.WorkingArea;
                return new Rect(r.X / Px.Dpi, r.Y / Px.Dpi, r.Width / Px.Dpi, r.Height / Px.Dpi);
            }
        }
    }
}
