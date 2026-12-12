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
        /// <summary>Press Start 2P, the arcade letters of the hills look: 8 art pixels to the em, so one font pixel is one art pixel.</summary>
        public static FontFamily Arcade;
        /// <summary>Dora Pixel Bold, the village letters: Dora Pixel with every stroke two pixels wide, like an old console game menu.</summary>
        public static FontFamily Bold;
        public static readonly string Root = AppDomain.CurrentDomain.BaseDirectory;

        public static void Init()
        {
            using (System.Drawing.Graphics g = System.Drawing.Graphics.FromHwnd(IntPtr.Zero)) Dpi = g.DpiX / 96.0;
            U = Math.Max(1, Math.Round(1.6 * Dpi)) / Dpi;
            Uri fonts = new Uri("file:///" + Root.Replace('\\', '/') + "fonts/");
            Font = new FontFamily(fonts, "./#Dora Pixel, Segoe UI");
            Arcade = new FontFamily(fonts, "./#Press Start 2P, Segoe UI");
            Bold = new FontFamily(fonts, "./#Dora Pixel Bold, Segoe UI");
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

    /// <summary>
    /// A look for everything around Dora: "hills" is a side-scrolling platformer, "village" a top-down RPG town.
    /// Store.Data.Look holds the name; anything else (an old colour name, or nothing) means no look has been picked yet.
    /// </summary>
    public class Theme
    {
        public string Name, Label;
        public Brush Panel, Row, Line, Ink, Soft, Accent, AccentInk, Button, Time, Note, Shade, Chip, Sky, Grass;
        public Brush Dark, Shine, TrailInk, TrailHalo;
        /// <summary>The wood of signposts, sleds and the break-walk arrow, the quest board's in both looks: edge, light top row, face, shade.</summary>
        public Brush WoodDark, WoodHi, WoodMid, WoodLo;

        public static readonly Theme[] All =
        {
            new Theme
            {
                Name = "hills", Label = "Hills", Panel = Px.B("#F3E7CF"), Row = Px.B("#E9D8B4"), Line = Px.B("#5A3A22"), Ink = Px.B("#3A2414"), Soft = Px.B("#5A3A22"),
                Accent = Px.B("#5CB83C"), AccentInk = Px.B("#FFFFFF"), Button = Px.B("#FFF8EA"), Time = Px.B("#C2541B"),
                Note = Px.B("#DDA46A"), Shade = Px.B("#B97B45"), Chip = Px.B("#F7E7C4"), Sky = Px.B("#9DD3F5"), Grass = Px.B("#8CC47A"),
                Dark = Px.B("#2E1C10"), Shine = Px.B("#FFFFFF"), TrailInk = Px.B("#3A2414"), TrailHalo = Px.B("#FFF8EA"),
                WoodDark = Px.B("#2C150E"), WoodHi = Px.B("#C97C48"), WoodMid = Px.B("#B46A3E"), WoodLo = Px.B("#8F4F2D")
            },
            new Theme
            {
                // The night skin: night #232946, card #2F3760, ink #F5EFE6.
                Name = "village", Label = "Village", Panel = Px.B("#232946"), Row = Px.B("#2F3760"), Line = Px.B("#F5EFE6"), Ink = Px.B("#F5EFE6"), Soft = Px.B("#A9AECB"),
                Accent = Px.B("#FFE27A"), AccentInk = Px.B("#232946"), Button = Px.B("#1A1E36"), Time = Px.B("#FFD36B"),
                Note = Px.B("#232946"), Shade = Px.B("#1F2440"), Chip = Px.B("#1A1E36"), Sky = Px.B("#6DB94A"), Grass = Px.B("#9A9A9A"),
                Dark = Px.B("#12152A"), Shine = Px.B("#F5EFE6"), TrailInk = Px.B("#2F3760"), TrailHalo = Px.B("#F5EFE6"),
                WoodDark = Px.B("#2C150E"), WoodHi = Px.B("#C97C48"), WoodMid = Px.B("#B46A3E"), WoodLo = Px.B("#8F4F2D")
            }
        };

        /// <summary>The RPG look, where buttons are words with a pointing hand instead of boxes.</summary>
        public bool Village { get { return Name == "village"; } }

        /// <summary>The letters of both looks: Dora Pixel Bold, in sentence case (capitals only where a sentence or a name starts).</summary>
        public FontFamily Font { get { return Px.Bold ?? Px.Font; } }
        /// <summary>The usual text size, in art pixels: 10, so one font pixel is one art pixel (capitals 7 tall, descenders 2 more).</summary>
        public double TextSize { get { return 10; } }
        /// <summary>The height of one line of text, in art pixels.</summary>
        public double LineSize { get { return 11; } }

        /// <summary>The words as written (no look changes their case any more).</summary>
        public string Cased(string s) { return s ?? ""; }

        /// <summary>What someone typed, with its first letter a capital, so a list reads in sentence case ("buy milk" shows as "Buy milk").</summary>
        public static string Sentence(string s)
        {
            s = (s ?? "").Trim();
            return s.Length == 0 ? s : char.ToUpper(s[0], System.Globalization.CultureInfo.CurrentCulture) + s.Substring(1);
        }

        /// <summary>A line of words in this look's letters and size.</summary>
        public TextBlock Text(string s, Brush color)
        {
            TextBlock b = Px.Text(Cased(s), color);
            b.FontFamily = Font;
            b.FontSize = Px.S(TextSize);
            b.LineHeight = Px.S(LineSize);
            return b;
        }

        public static Theme Now { get { return Get(Store.Data.Look); } }

        /// <summary>Has a look been picked yet? Until then Dora asks which one.</summary>
        public static bool Chosen { get { return Store.Data.Look == "hills" || Store.Data.Look == "village"; } }

        /// <summary>The look with that name, or hills.</summary>
        public static Theme Get(string name)
        {
            foreach (Theme t in All) if (t.Name == name) return t;
            return All[0];
        }
    }

    /// <summary>A box with a one-pixel outline and notched pixel corners.</summary>
    public class PixelBox : Decorator
    {
        public Brush Fill, Line;
        public Brush Hi, Lo;        // optional: a row just under the top edge and a row just above the bottom one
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
            if (Hi != null && h >= 4 * u) d.DrawRectangle(Hi, null, new Rect(u, u, w - 2 * u, u));
            if (Lo != null && h >= 4 * u) d.DrawRectangle(Lo, null, new Rect(u, h - 2 * u, w - 2 * u, u));
            d.DrawRectangle(Line, null, new Rect(u, 0, w - 2 * u, u));
            d.DrawRectangle(Line, null, new Rect(u, h - u, w - 2 * u, u));
            d.DrawRectangle(Line, null, new Rect(0, u, u, h - 2 * u));
            d.DrawRectangle(Line, null, new Rect(w - u, u, u, h - 2 * u));
        }
    }

    /// <summary>A frame drawn in whole art pixels around one child. The frame is "rim" art pixels thick; the padding counts from inside it.</summary>
    public abstract class ArtBox : Decorator
    {
        public Theme T;
        public Thickness Pad;
        readonly double rim;

        protected ArtBox(Theme t, Thickness pad, double rim)
        {
            T = t; Pad = pad; this.rim = rim;
            SnapsToDevicePixels = true;
        }

        Thickness Full { get { double r = Px.S(rim); return new Thickness(Pad.Left + r, Pad.Top + r, Pad.Right + r, Pad.Bottom + r); } }

        protected override Size MeasureOverride(Size c)
        {
            Thickness f = Full;
            double w = f.Left + f.Right, h = f.Top + f.Bottom;
            if (Child == null) return new Size(w, h);
            Child.Measure(new Size(Math.Max(0, c.Width - w), Math.Max(0, c.Height - h)));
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
            int w = (int)Math.Round(ActualWidth / Px.U), h = (int)Math.Round(ActualHeight / Px.U);
            if (w > 2 * rim && h > 2 * rim) Draw(d, w, h);
        }

        /// <summary>Draws the box, w by h art pixels.</summary>
        protected abstract void Draw(DrawingContext d, int w, int h);

        protected static void Fill(DrawingContext d, Brush b, int x, int y, int w, int h)
        {
            if (b != null && w > 0 && h > 0) d.DrawRectangle(b, null, new Rect(x * Px.U, y * Px.U, w * Px.U, h * Px.U));
        }

        /// <summary>A one-pixel outline round the whole box, leaving out the four corner pixels.</summary>
        protected static void Notched(DrawingContext d, Brush b, int w, int h)
        {
            Fill(d, b, 1, 0, w - 2, 1);
            Fill(d, b, 1, h - 1, w - 2, 1);
            Fill(d, b, 0, 1, 1, h - 2);
            Fill(d, b, w - 1, 1, 1, h - 2);
        }
    }

    /// <summary>The hills panel: parchment inside a wall of grey stones, with vines hanging over two corners.</summary>
    public class StoneBox : ArtBox
    {
        static readonly Brush StoneA = Px.B("#B9B4AA"), StoneB = Px.B("#A49F95"), Mortar = Px.B("#6E6962"), Edge = Px.B("#D9C7A3");
        static readonly int[] Lengths = { 11, 8, 13, 9, 14, 10, 12, 9, 13, 8, 12, 10 };
        static readonly Dictionary<char, Brush> Green = new Dictionary<char, Brush> { { 'g', Px.B("#5DA63A") }, { 'd', Px.B("#3E7F2A") } };
        static readonly string[][] LeafShapes =
        {
            new[] { ".gg.", "gggd", "ggdd", ".dd." },
            new[] { ".ggg.", "ggggg", "ggggd", "gggdd", ".ddd." }
        };
        // The top-left cluster as (x, y, shape), the far ends first so the leaves at the corner lie on top.
        // The bottom-right cluster puts the same leaves in mirrored places, still lit from the top left.
        static readonly int[] Leaves =
        {
            26, 3, 0, 23, 1, 1, 0, 30, 0, 2, 27, 1, 19, 2, 1, 1, 23, 1, 15, 0, 1, 0, 19, 1, 11, 2, 1, 2, 15, 1,
            9, 5, 0, 5, 9, 0, 7, 0, 1, 0, 11, 1, 5, 4, 1, 3, 7, 1, 0, 4, 1, 2, 0, 1
        };

        public StoneBox(Theme t, Thickness pad) : base(t, pad, 7) { }
        public StoneBox(Thickness pad) : this(Theme.Now, pad) { }

        protected override void Draw(DrawingContext d, int w, int h)
        {
            // Parchment, with a faint line along the stones.
            Fill(d, Edge, 7, 7, w - 14, h - 14);
            Fill(d, T.Panel, 8, 8, w - 16, h - 16);
            // Mortar behind the whole wall, then the stones over it: a square one in each corner and staggered runs along the sides.
            Fill(d, Mortar, 1, 1, w - 2, 6);
            Fill(d, Mortar, 1, h - 7, w - 2, 6);
            Fill(d, Mortar, 1, 7, 6, h - 14);
            Fill(d, Mortar, w - 7, 7, 6, h - 14);
            Stone(d, 1, 1, 5, 5, 0);
            Stone(d, w - 6, 1, 5, 5, 1);
            Stone(d, 1, h - 6, 5, 5, 1);
            Stone(d, w - 6, h - 6, 5, 5, 0);
            Run(d, 7, 1, w - 14, true, 0);
            Run(d, 7, h - 6, w - 14, true, 5);
            Run(d, 7, 1, h - 14, false, 3);
            Run(d, 7, w - 6, h - 14, false, 8);
            // The dark edge, with rounded corners.
            Fill(d, T.Dark, 2, 0, w - 4, 1);
            Fill(d, T.Dark, 2, h - 1, w - 4, 1);
            Fill(d, T.Dark, 0, 2, 1, h - 4);
            Fill(d, T.Dark, w - 1, 2, 1, h - 4);
            Fill(d, T.Dark, 1, 1, 1, 1);
            Fill(d, T.Dark, w - 2, 1, 1, 1);
            Fill(d, T.Dark, 1, h - 2, 1, 1);
            Fill(d, T.Dark, w - 2, h - 2, 1, 1);
            Vine(d, w, h, false);
            Vine(d, w, h, true);
        }

        /// <summary>A row of stones 8 to 14 long down one side, from "from"; "at" is where the 5-px-deep row starts across the side.</summary>
        static void Run(DrawingContext d, int from, int at, int length, bool flat, int seed)
        {
            for (int p = 0, k = 0; p < length; k++)
            {
                int left = length - p, len = Lengths[(seed + k) % Lengths.Length];
                if (left <= 14) len = left;
                else if (left - len - 1 < 8) len = (left - 1) / 2;
                // Now and then two thin stones lie in place of a big one, so the rows look staggered.
                bool pair = len >= 10 && (seed + k) % 3 == 1;
                for (int s = 0; s < (pair ? 2 : 1); s++)
                {
                    int deep = pair ? 2 : 5, across = at + s * 3;
                    if (flat) Stone(d, from + p, across, len, deep, seed + k + s);
                    else Stone(d, across, from + p, deep, len, seed + k + s);
                }
                p += len + 1;
            }
        }

        /// <summary>One stone with its corners rounded off, so the mortar shows between them.</summary>
        static void Stone(DrawingContext d, int x, int y, int w, int h, int n)
        {
            Brush b = n % 2 == 0 ? StoneA : StoneB;
            Fill(d, b, x + 1, y, w - 2, h);
            Fill(d, b, x, y + 1, w, h - 2);
            // A small chip in the bigger stones.
            if (w >= 10 && h >= 4) Fill(d, Mortar, x + 2 + n % 5, y + 1 + n % 2 * 2, 1, 1);
            if (h >= 10 && w >= 4) Fill(d, Mortar, x + 1 + n % 2 * 2, y + 2 + n % 5, 1, 1);
        }

        /// <summary>Round leaves along the top and down the left of the top-left corner, or along the bottom and up the right.</summary>
        static void Vine(DrawingContext d, int w, int h, bool turned)
        {
            for (int i = 0; i < Leaves.Length; i += 3)
            {
                string[] leaf = LeafShapes[Leaves[i + 2]];
                int size = leaf.Length;
                Art.Pattern(d, leaf, turned ? w - size - Leaves[i] : Leaves[i], turned ? h - size - Leaves[i + 1] : Leaves[i + 1], Green);
            }
        }
    }

    /// <summary>A wooden board with planks and a nail in each corner: the frame of the hills picture on the first-run question.</summary>
    public class WoodBox : ArtBox
    {
        static readonly Brush Top = Px.B("#EBC28E"), Nail = Px.B("#8C8C8C"), NailShine = Px.B("#E0E0E0");

        public WoodBox(Theme t, Thickness pad) : base(t, pad, 1) { }
        public WoodBox(Thickness pad) : this(Theme.Now, pad) { }

        protected override void Draw(DrawingContext d, int w, int h)
        {
            Fill(d, T.Note, 1, 1, w - 2, h - 2);
            for (int y = 7; y < h - 1; y += 7) Fill(d, T.Shade, 1, y, w - 2, 1);
            Fill(d, Top, 1, 1, w - 2, 1);
            Notched(d, T.Dark, w, h);
            if (w < 12 || h < 10) return;
            int[] xs = { 3, w - 5 }, ys = { 3, h - 5 };
            foreach (int x in xs)
                foreach (int y in ys)
                {
                    Fill(d, Nail, x, y, 2, 2);
                    Fill(d, NailShine, x, y, 1, 1);
                }
        }
    }

    /// <summary>The village box: dark, white and dark rings with rounded corners, round a blue that darkens downwards.</summary>
    public class RpgBox : ArtBox
    {
        // Night bands: the card colour at the top, sinking to the night colour at the bottom.
        static readonly Brush[] Bands = { Px.B("#353E6B"), Px.B("#313965"), Px.B("#2D345C"), Px.B("#282F51"), Px.B("#232946") };
        // The top-left corner of the rings: -1 is see-through, 0 the outer dark ring, 1 and 2 the light (ink) ring.
        static readonly int[,] Corner = { { -1, -1, 0, 0 }, { -1, 0, 1, 1 }, { 0, 1, 2, 2 }, { 0, 1, 2, 2 } };

        public RpgBox(Theme t, Thickness pad) : base(t, pad, 4) { }
        public RpgBox(Thickness pad) : this(Theme.Now, pad) { }

        Brush Ring(int depth) { return depth == 1 || depth == 2 ? T.Line : T.Dark; }

        protected override void Draw(DrawingContext d, int w, int h)
        {
            // Five equal bands, lightest at the top.
            int inner = h - 8;
            for (int k = 0; k < 5; k++)
            {
                int a = k * inner / 5, b = (k + 1) * inner / 5;
                Fill(d, Bands[k], 4, 4 + a, w - 8, b - a);
            }
            for (int i = 0; i < 4; i++)
            {
                Fill(d, Ring(i), 4, i, w - 8, 1);
                Fill(d, Ring(i), 4, h - 1 - i, w - 8, 1);
                Fill(d, Ring(i), i, 4, 1, h - 8);
                Fill(d, Ring(i), w - 1 - i, 4, 1, h - 8);
            }
            for (int y = 0; y < 4; y++)
                for (int x = 0; x < 4; x++)
                {
                    if (Corner[y, x] < 0) continue;
                    Brush b = Ring(Corner[y, x]);
                    Fill(d, b, x, y, 1, 1);
                    Fill(d, b, w - 1 - x, y, 1, 1);
                    Fill(d, b, x, h - 1 - y, 1, 1);
                    Fill(d, b, w - 1 - x, h - 1 - y, 1, 1);
                }
        }
    }

    /// <summary>A plain ring of one colour with cut corners, or with no ink just the room for one. Marks the chosen look.</summary>
    public class RingBox : ArtBox
    {
        readonly Brush ink;
        readonly int thick;

        public RingBox(Brush ink, int thick) : base(null, new Thickness(0), thick) { this.ink = ink; this.thick = thick; }

        protected override void Draw(DrawingContext d, int w, int h)
        {
            Fill(d, ink, 1, 0, w - 2, thick);
            Fill(d, ink, 1, h - thick, w - 2, thick);
            Fill(d, ink, 0, 1, thick, h - 2);
            Fill(d, ink, w - thick, 1, thick, h - 2);
        }
    }

    /// <summary>Game-screen words in the 16-bit style: white letters, a hard dark drop shadow and a one-screen-pixel edge (the hills yard).</summary>
    public class HudText : FrameworkElement
    {
        string text;
        readonly Brush ink, edge;
        readonly FontFamily font;
        readonly double size;

        public HudText(string text, Theme t) : this(text, t, t.Shine, t.Dark, t.TextSize) { }

        /// <summary>Any ink and edge colour, at "size" art pixels, in the look's letters.</summary>
        public HudText(string text, Theme t, Brush ink, Brush edge, double size)
        {
            this.text = t.Cased(text);
            this.ink = ink;
            this.edge = edge;
            font = t.Font;
            this.size = size;
            IsHitTestVisible = false;
            Px.Crisp(this);
        }

        /// <summary>The words shown; setting them redraws (the focus countdown).</summary>
        public string Text
        {
            get { return text; }
            set { if (value == text) return; text = value; InvalidateMeasure(); InvalidateVisual(); }
        }

        protected override Size MeasureOverride(Size c)
        {
            return new Size(Px.S(Math.Ceiling(Art.Letters(text, size, ink, font).WidthIncludingTrailingWhitespace / Px.U) + 2),
                Px.S(Math.Round(size * 1.3)));
        }

        protected override void OnRender(DrawingContext d)
        {
            Art.EdgedText(d, text, size, 1, 1, 1, ink, edge, font);
        }
    }

    /// <summary>One of the Art patterns as a little element, one character per art pixel.</summary>
    public class PatternView : FrameworkElement
    {
        readonly string[] rows;
        IDictionary<char, Brush> map;

        public PatternView(string[] rows, IDictionary<char, Brush> map)
        {
            this.rows = rows;
            this.map = map;
            Width = Px.S(rows[0].Length);
            Height = Px.S(rows.Length);
            Px.Crisp(this);
        }

        /// <summary>Which brush each character is drawn in; setting it redraws.</summary>
        public IDictionary<char, Brush> Map { get { return map; } set { map = value; InvalidateVisual(); } }

        protected override void OnRender(DrawingContext d) { Art.Pattern(d, rows, 0, 0, map); }
    }

    public static class Ui
    {
        static readonly Brush Low = Px.B("#D8C7A6"), LowOn = Px.B("#3E8A26"), White = Px.B("#FFFFFF");

        /// <summary>A button in the current look.</summary>
        public static FrameworkElement Button(string text, bool on, Action click) { return Button(Theme.Now, text, on, click); }

        public static FrameworkElement Button(Theme t, string text, bool on, Action click)
        {
            if (t.Village) return Pointer(t, text, on, click, false);
            return Clickable(PlankButton(t, text, on), click);
        }

        /// <summary>
        /// The hills button: a little wooden plank like the castle's "New task" sign (its 9-slice), 20 art pixels tall,
        /// with cream words edged in dark brown so they read on the wood. The main one ("Done!", "OK") has a gold coin on
        /// its left. The words keep 7 pixels clear of each side, so they stay off the rivets in the corners.
        /// </summary>
        static FrameworkElement PlankButton(Theme t, string text, bool on)
        {
            string s = t.Cased(text);
            int span = s.Length == 0 ? 0 : Math.Max(0, (int)Math.Round(Art.Letters(s, 10, PlankInk, t.Font).Width / Px.U) - 1);
            int from = on ? 21 : 7, w = from + span + 7, h = 20;
            Canvas c = new Canvas { Width = Px.S(w), Height = Px.S(h), Background = Brushes.Transparent };
            FrameworkElement plank = Looks.Nine("castle_sign.png", new Thickness(6, 5, 6, 5), w, h, null);
            c.Children.Add(plank);
            if (on)
            {
                FrameworkElement coin = Looks.Image("castle_coin.png");
                Canvas.SetLeft(coin, Px.S(5));
                Canvas.SetTop(coin, Px.S(4));
                c.Children.Add(coin);
            }
            // HudText draws its line box one pixel in from its corner, and the capitals start a pixel below the line box's top.
            HudText words = new HudText(text, t, PlankInk, PlankEdge, 10);
            Canvas.SetLeft(words, Px.S(from - 1));
            Canvas.SetTop(words, Px.S(6 - 2));
            c.Children.Add(words);
            return c;
        }

        static readonly Brush PlankInk = Px.B("#F7E3C0"), PlankEdge = Px.B("#2E1C10");

        /// <summary>A button that fills the width it is given, with its words in the middle (the page tabs). 17 art pixels tall.</summary>
        public static FrameworkElement Wide(string text, bool on, Action click)
        {
            Theme t = Theme.Now;
            if (t.Village) return Pointer(t, text, on, click, true);
            PixelBox box = Plate(t, on, Px.T(3, 2, 3, 2));
            TextBlock label = t.Text(text, on ? t.AccentInk : t.Ink);
            label.HorizontalAlignment = HorizontalAlignment.Center;
            box.Child = label;
            return Clickable(box, click);
        }

        /// <summary>A 17x17 button with a picture in the middle, like the settings gear.</summary>
        public static FrameworkElement Icon(string[] picture, bool on, Action click)
        {
            Theme t = Theme.Now;
            int pw = picture[0].Length, ph = picture.Length, left = (15 - pw) / 2, top = (15 - ph) / 2;
            Thickness pad = Px.T(left, top, 15 - pw - left, 15 - ph - top);
            // Village has no button boxes, so this one is a little inset square like the tick boxes.
            PixelBox box = t.Village ? new PixelBox(t.Button, t.Line, pad) : Plate(t, on, pad);
            Brush ink = t.Village ? (on ? t.Accent : t.Ink) : (on ? t.AccentInk : t.Ink);
            PatternView pic = Art.Picture(picture, new Dictionary<char, Brush> { { 'X', ink } });
            box.Child = pic;
            if (!t.Village) return Clickable(box, click);
            // Like a village choice, it turns gold under the mouse.
            box.MouseEnter += delegate { pic.Map = new Dictionary<char, Brush> { { 'X', t.Accent } }; };
            box.MouseLeave += delegate { pic.Map = new Dictionary<char, Brush> { { 'X', ink } }; };
            return Press(box, click);
        }

        /// <summary>The hills button: a white row under the top edge and a darker row above the bottom one.</summary>
        static PixelBox Plate(Theme t, bool on, Thickness pad)
        {
            PixelBox box = new PixelBox(on ? t.Accent : t.Button, t.Line, pad);
            box.Hi = t.Shine;
            box.Lo = on ? LowOn : Low;
            return box;
        }

        /// <summary>A village choice: a 12-px slot for the pointing hand, a 2-px gap, then the words, gold when chosen.
        /// The hand shows on the chosen one and under the mouse.</summary>
        static FrameworkElement Pointer(Theme t, string text, bool on, Action click, bool wide)
        {
            PatternView hand = Hand(t);
            hand.Margin = Px.T(0, HandTop, 2, 0);
            hand.VerticalAlignment = VerticalAlignment.Top;
            hand.Visibility = on ? Visibility.Visible : Visibility.Hidden;
            StackPanel row = new StackPanel { Orientation = Orientation.Horizontal };
            row.Children.Add(hand);
            row.Children.Add(t.Text(text, on ? t.Accent : t.Ink));
            if (wide) row.HorizontalAlignment = HorizontalAlignment.Center;
            Border b = new Border { Background = Brushes.Transparent, Padding = wide ? Px.T(0, 3, 0, 3) : Px.T(0, 2, 1, 2), Child = row };
            b.MouseEnter += delegate { hand.Visibility = Visibility.Visible; };
            b.MouseLeave += delegate { if (!on) hand.Visibility = Visibility.Hidden; };
            return Press(b, click);
        }

        /// <summary>How far down an 11-px line of words the hand sits.</summary>
        const double HandTop = 2;

        /// <summary>The white pointing hand of the village look, 12x8.</summary>
        public static PatternView Hand(Theme t)
        {
            return Art.Picture(Art.Hand, new Dictionary<char, Brush> { { 'O', t.Dark }, { 'X', t.Village ? t.Ink : White } });
        }

        /// <summary>
        /// One look to pick: a window onto that look's yard in that look's own frame, with its name under it.
        /// The chosen one gets a 2-px green ring (on hills) or the hand by its name (on village): the look of whatever it sits on.
        /// </summary>
        public static FrameworkElement LookPick(Theme look, bool chosen, Action click)
        {
            return LookPick(look, chosen, click, null, null);
        }

        /// <summary>The same, with the name in "ink" with an "edge" outline on hills (the castle's stone plaque).</summary>
        public static FrameworkElement LookPick(Theme look, bool chosen, Action click, Brush ink, Brush edge)
        {
            Theme t = Theme.Now;
            FrameworkElement view;
            BitmapSource thumb = Scenery.Thumb(look.Name);
            if (thumb != null) view = Sprites.Make(thumb);
            else
            {
                // No picture yet: plain sky over ground.
                StackPanel plain = new StackPanel();
                plain.Children.Add(new Border { Width = Px.S(88), Height = Px.S(22), Background = look.Sky });
                plain.Children.Add(new Border { Width = Px.S(88), Height = Px.S(10), Background = look.Grass });
                view = plain;
            }
            Decorator frame = look.Village ? (Decorator)new RpgBox(look, new Thickness(0)) : new WoodBox(look, Px.T(2, 2, 2, 2));
            frame.Child = view;
            RingBox ring = new RingBox(chosen && !t.Village ? t.Accent : null, 2);
            ring.Child = frame;
            ring.HorizontalAlignment = HorizontalAlignment.Center;
            ring.VerticalAlignment = VerticalAlignment.Center;
            // Both frames get the height of the taller (village) one, so the two names line up side by side.
            Grid top = new Grid { Height = Px.S(44) };
            top.Children.Add(ring);

            StackPanel pick = new StackPanel { Background = Brushes.Transparent };
            pick.Children.Add(top);
            TextBlock name = t.Text(look.Label, chosen && t.Village ? t.Accent : t.Ink);
            if (!t.Village)
            {
                FrameworkElement label = name;
                if (ink != null) label = new HudText(look.Label, t, ink, edge, t.TextSize);
                label.HorizontalAlignment = HorizontalAlignment.Center;
                label.Margin = Px.T(0, 1, 0, 0);
                pick.Children.Add(label);
                return Clickable(pick, click);
            }
            PatternView hand = Hand(t);
            hand.Margin = Px.T(0, HandTop, 2, 0);
            hand.VerticalAlignment = VerticalAlignment.Top;
            hand.Visibility = chosen ? Visibility.Visible : Visibility.Hidden;
            StackPanel under = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Margin = Px.T(0, 1, 0, 0) };
            under.Children.Add(hand);
            under.Children.Add(name);
            pick.Children.Add(under);
            pick.MouseEnter += delegate { hand.Visibility = Visibility.Visible; };
            pick.MouseLeave += delegate { if (!chosen) hand.Visibility = Visibility.Hidden; };
            return Press(pick, click);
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

        /// <summary>Like Clickable, without the fade under the mouse (village choices show the hand instead).</summary>
        static FrameworkElement Press(FrameworkElement el, Action click)
        {
            el.Cursor = Cursors.Hand;
            el.VerticalAlignment = VerticalAlignment.Center;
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

    /// <summary>
    /// The yard pictures in the "looks" folder: one 196x64 scene per look, one image pixel to one art pixel.
    /// While a picture is missing these return null, and the yard falls back to plain sky and grass.
    /// </summary>
    public static class Scenery
    {
        static readonly Dictionary<string, BitmapSource> yards = new Dictionary<string, BitmapSource>(), thumbs = new Dictionary<string, BitmapSource>();

        public static BitmapSource Yard(Theme t) { return Yard(t.Name); }

        public static BitmapSource Yard(string look)
        {
            BitmapSource b;
            if (look == null) return null;
            if (yards.TryGetValue(look, out b)) return b;
            string file = Path.Combine(Px.Root, "looks", look + ".png");
            if (!File.Exists(file)) return null;
            try
            {
                BitmapImage i = new BitmapImage();
                i.BeginInit();
                i.CacheOption = BitmapCacheOption.OnLoad;
                i.UriSource = new Uri(file);
                i.EndInit();
                i.Freeze();
                b = i;
            }
            catch (Exception) { return null; }
            yards[look] = b;
            return b;
        }

        public static BitmapSource Thumb(Theme t) { return Thumb(t.Name); }

        /// <summary>A small window onto the yard, 88x32 from x=54, y=32, for the look pickers. Show it at 1:1 art pixels.</summary>
        public static BitmapSource Thumb(string look)
        {
            BitmapSource b;
            if (look == null) return null;
            if (thumbs.TryGetValue(look, out b)) return b;
            BitmapSource yard = Yard(look);
            if (yard == null) return null;
            int w = Math.Min(88, yard.PixelWidth), h = Math.Min(32, yard.PixelHeight);
            int x = Math.Min(54, yard.PixelWidth - w), y = Math.Min(32, yard.PixelHeight - h);
            b = new CroppedBitmap(yard, new Int32Rect(x, y, w, h));
            b.Freeze();
            thumbs[look] = b;
            return b;
        }
    }

    /// <summary>
    /// The pixel-art parts of the panels in the "looks" folder (castle bricks, plaques, notes...), one image pixel to one art pixel.
    /// Every size and inset here is in art pixels. A missing part never crashes: it shows as a flat placeholder block.
    /// </summary>
    public static class Looks
    {
        static readonly Dictionary<string, BitmapSource> parts = new Dictionary<string, BitmapSource>();
        static readonly Dictionary<string, int[]> pixels = new Dictionary<string, int[]>();
        static readonly Dictionary<string, BitmapSource> made = new Dictionary<string, BitmapSource>();

        /// <summary>The sizes the parts are drawn at, so a missing one still takes up its room.</summary>
        static readonly Dictionary<string, Size> Sizes = new Dictionary<string, Size>
        {
            { "castle_top.png", new Size(264, 56) }, { "castle_wall.png", new Size(264, 12) }, { "castle_base.png", new Size(264, 44) },
            { "castle_arch.png", new Size(208, 80) }, { "castle_arch_mask.png", new Size(196, 64) }, { "castle_plaque.png", new Size(48, 20) },
            { "castle_hole.png", new Size(12, 12) }, { "castle_coin.png", new Size(12, 12) }, { "castle_plate.png", new Size(12, 12) },
            { "castle_sign.png", new Size(48, 20) }, { "castle_chain.png", new Size(5, 10) }, { "castle_block.png", new Size(22, 22) },
            { "castle_block_on.png", new Size(22, 22) }, { "icon_gear.png", new Size(14, 14) }, { "icon_scroll.png", new Size(14, 14) },
            { "icon_hourglass.png", new Size(14, 14) }, { "icon_play.png", new Size(14, 14) }, { "icon_left.png", new Size(7, 9) },
            { "icon_right.png", new Size(7, 9) }, { "icon_x.png", new Size(7, 7) },
            { "board_top.png", new Size(264, 64) }, { "board_mid.png", new Size(264, 12) }, { "board_bottom.png", new Size(264, 56) },
            { "note_1.png", new Size(40, 40) }, { "note_2.png", new Size(40, 40) }, { "note_3.png", new Size(40, 40) },
            { "pin.png", new Size(6, 6) }, { "star.png", new Size(7, 7) }, { "stamp_done.png", new Size(30, 30) },
            { "quill.png", new Size(14, 18) }, { "board_x.png", new Size(7, 7) }, { "paw_gold.png", new Size(9, 8) },
            { "check_gold.png", new Size(10, 10) }, { "scroll_red.png", new Size(10, 10) },
            { "castle_footing.png", new Size(264, 16) }, { "board_footing.png", new Size(264, 16) }
        };

        /// <summary>The part from app\looks\, cached; null while the file is missing or unreadable.</summary>
        public static BitmapSource Part(string file)
        {
            BitmapSource b;
            if (file == null) return null;
            if (parts.TryGetValue(file, out b)) return b;
            string path = Path.Combine(Px.Root, "looks", file);
            if (!File.Exists(path)) return null;
            try
            {
                BitmapImage i = new BitmapImage();
                i.BeginInit();
                i.CacheOption = BitmapCacheOption.OnLoad;
                i.UriSource = new Uri(path);
                i.EndInit();
                // Straight 32-bit colour, so the parts can be cut up and stitched pixel by pixel.
                FormatConvertedBitmap c = new FormatConvertedBitmap(i, PixelFormats.Bgra32, null, 0);
                c.Freeze();
                b = c;
            }
            catch (Exception) { return null; }
            parts[file] = b;
            return b;
        }

        /// <summary>A part's size in art pixels (its known size when the file is missing).</summary>
        public static Size SizeOf(string file)
        {
            BitmapSource b = Part(file);
            if (b != null) return new Size(b.PixelWidth, b.PixelHeight);
            Size s;
            return file != null && Sizes.TryGetValue(file, out s) ? s : new Size(8, 8);
        }

        /// <summary>The part at one art pixel per image pixel, or a flat block of the same size.</summary>
        public static FrameworkElement Image(string file)
        {
            BitmapSource b = Part(file);
            if (b != null) return Sprites.Make(b);
            Size s = SizeOf(file);
            return Placeholder(s.Width, s.Height);
        }

        /// <summary>
        /// A 9-slice of the part, w by h art pixels: the corners stay as drawn, the edges and middle repeat.
        /// The child sits inside, padded by the insets. A w or h of 0 fits that side to the child instead.
        /// </summary>
        public static FrameworkElement Nine(string file, Thickness insets, double w, double h, FrameworkElement child)
        {
            NineBox box = new NineBox(file, insets, w, h);
            box.Child = child;
            return box;
        }

        /// <summary>The part repeated across and down to fill w by h art pixels.</summary>
        public static FrameworkElement Tile(string file, double w, double h)
        {
            int iw = (int)Math.Round(w), ih = (int)Math.Round(h);
            BitmapSource b = TileBitmap(file, iw, ih);
            if (b != null) return Sprites.Make(b);
            return Placeholder(iw, ih);
        }

        /// <summary>A flat block in the current look's colours, standing in for a missing part.</summary>
        public static FrameworkElement Placeholder(double w, double h)
        {
            Theme t = Theme.Now;
            return new Border
            {
                Width = Px.S(Math.Max(1, w)), Height = Px.S(Math.Max(1, h)), Background = t.Shade,
                BorderBrush = t.Dark, BorderThickness = new Thickness(Px.U), SnapsToDevicePixels = true
            };
        }

        /// <summary>A part's pixels as straight BGRA, one int each, row by row (shared: do not change them). Null if missing.</summary>
        public static int[] PixelsOf(string file, out int w, out int h) { return Pixels(file, out w, out h); }

        static int[] Pixels(string file, out int w, out int h)
        {
            w = h = 0;
            BitmapSource b = Part(file);
            if (b == null) return null;
            w = b.PixelWidth;
            h = b.PixelHeight;
            int[] p;
            if (pixels.TryGetValue(file, out p)) return p;
            p = new int[w * h];
            b.CopyPixels(p, w * 4, 0);
            pixels[file] = p;
            return p;
        }

        static BitmapSource Made(string key, int[] p, int w, int h)
        {
            BitmapSource b = BitmapSource.Create(w, h, 96, 96, PixelFormats.Bgra32, null, p, w * 4);
            b.Freeze();
            // Keep a fair number of recent sizes; the panel only ever needs a handful.
            if (made.Count > 300) made.Clear();
            made[key] = b;
            return b;
        }

        /// <summary>The part repeated to w by h pixels.</summary>
        public static BitmapSource TileBitmap(string file, int w, int h)
        {
            if (w <= 0 || h <= 0) return null;
            string key = "tile|" + file + "|" + w + "|" + h;
            BitmapSource done;
            if (made.TryGetValue(key, out done)) return done;
            int sw, sh;
            int[] src = Pixels(file, out sw, out sh);
            if (src == null) return null;
            int[] p = new int[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    p[y * w + x] = src[(y % sh) * sw + x % sw];
            return Made(key, p, w, h);
        }

        /// <summary>The 9-slice of the part at w by h pixels; the insets are whole pixels.</summary>
        public static BitmapSource NineBitmap(string file, Thickness insets, int w, int h)
        {
            if (w <= 0 || h <= 0) return null;
            int l = (int)insets.Left, t = (int)insets.Top, r = (int)insets.Right, bo = (int)insets.Bottom;
            string key = "nine|" + file + "|" + l + "," + t + "," + r + "," + bo + "|" + w + "|" + h;
            BitmapSource done;
            if (made.TryGetValue(key, out done)) return done;
            int sw, sh;
            int[] src = Pixels(file, out sw, out sh);
            if (src == null) return null;
            // Insets that do not fit the part or the box are trimmed.
            l = Math.Min(l, sw - 1); r = Math.Min(r, sw - 1 - l); t = Math.Min(t, sh - 1); bo = Math.Min(bo, sh - 1 - t);
            int midW = Math.Max(1, sw - l - r), midH = Math.Max(1, sh - t - bo);
            int[] p = new int[w * h];
            for (int y = 0; y < h; y++)
            {
                int sy = y < t ? y : y >= h - bo ? sh - (h - y) : t + (y - t) % midH;
                if (y < t && y >= h - bo) sy = y < h / 2 ? y : sh - (h - y);
                for (int x = 0; x < w; x++)
                {
                    int sx = x < l ? x : x >= w - r ? sw - (w - x) : l + (x - l) % midW;
                    if (x < l && x >= w - r) sx = x < w / 2 ? x : sw - (w - x);
                    p[y * w + x] = src[sy * sw + sx];
                }
            }
            return Made(key, p, w, h);
        }
    }

    /// <summary>A 9-sliced part drawn behind one child, in whole art pixels (see Looks.Nine).</summary>
    public class NineBox : Decorator
    {
        readonly string file;
        readonly Thickness insets;     // art pixels
        readonly double wide, tall;    // art pixels; 0 = fit the child

        public NineBox(string file, Thickness insets, double w, double h)
        {
            this.file = file;
            this.insets = insets;
            wide = w;
            tall = h;
            SnapsToDevicePixels = true;
            Px.Crisp(this);
        }

        Thickness Pad { get { return Px.T(insets.Left, insets.Top, insets.Right, insets.Bottom); } }

        protected override Size MeasureOverride(Size c)
        {
            Thickness p = Pad;
            double padW = p.Left + p.Right, padH = p.Top + p.Bottom;
            double w = wide > 0 ? Px.S(wide) : double.PositiveInfinity, h = tall > 0 ? Px.S(tall) : double.PositiveInfinity;
            if (wide <= 0 && !double.IsInfinity(c.Width)) w = c.Width;
            if (Child != null) Child.Measure(new Size(Math.Max(0, w - padW), Math.Max(0, h - padH)));
            Size kid = Child != null ? Child.DesiredSize : new Size(0, 0);
            double outW = wide > 0 ? Px.S(wide) : Math.Ceiling((kid.Width + padW) / Px.U - 0.01) * Px.U;
            double outH = tall > 0 ? Px.S(tall) : Math.Ceiling((kid.Height + padH) / Px.U - 0.01) * Px.U;
            return new Size(outW, outH);
        }

        protected override Size ArrangeOverride(Size a)
        {
            Thickness p = Pad;
            if (Child != null)
                Child.Arrange(new Rect(p.Left, p.Top, Math.Max(0, a.Width - p.Left - p.Right), Math.Max(0, a.Height - p.Top - p.Bottom)));
            return a;
        }

        protected override void OnRender(DrawingContext d)
        {
            int w = (int)Math.Round(ActualWidth / Px.U), h = (int)Math.Round(ActualHeight / Px.U);
            if (w <= 0 || h <= 0) return;
            BitmapSource b = Looks.NineBitmap(file, insets, w, h);
            if (b != null) { d.DrawImage(b, new Rect(0, 0, Px.S(w), Px.S(h))); return; }
            // The part is missing: a flat block with a dark edge.
            Theme t = Theme.Now;
            d.DrawRectangle(t.Dark, null, new Rect(0, 0, Px.S(w), Px.S(h)));
            if (w > 2 && h > 2) d.DrawRectangle(t.Shade, null, new Rect(Px.U, Px.U, Px.S(w - 2), Px.S(h - 2)));
        }
    }

    /// <summary>Dora's pictures. Replace the PNG files in the "character" folder to change how Dora looks.</summary>
    public static class Sprites
    {
        public static BitmapSource Idle, Hold, Celebrate, Photo;
        public static BitmapSource[] Walk;
        /// <summary>The walk drawings at the scale of the sitting ones (walk_big.png, Scale2x of walk.png), for the sign scenes.</summary>
        public static BitmapSource[] Tow;

        public static void Load()
        {
            Idle = Read("idle.png");
            Hold = Read("hold.png");
            Celebrate = Read("celebrate.png");
            Photo = Read("photo.jpg");
            Walk = Frames(Read("walk.png"));
            Tow = File.Exists(Path.Combine(Px.Root, "character", "walk_big.png")) ? Frames(Read("walk_big.png")) : Walk;
        }

        /// <summary>A strip of four drawings side by side, cut apart.</summary>
        static BitmapSource[] Frames(BitmapSource strip)
        {
            BitmapSource[] f = new BitmapSource[4];
            int w = strip.PixelWidth / 4;
            for (int i = 0; i < 4; i++)
            {
                f[i] = new CroppedBitmap(strip, new Int32Rect(i * w, 0, w, strip.PixelHeight));
                f[i].Freeze();
            }
            return f;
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

        /// <summary>
        /// How much bigger than drawn her sitting drawings (idle, hold, celebrate) are shown beside a sign. Her head is 39
        /// art px tall in idle.png and 47 in walk_big.png, so at 1.2 she is the same size sitting down as trotting off.
        /// </summary>
        public const double Seated = 1.2;

        public static Image Make(BitmapSource s)
        {
            Image i = new Image { Stretch = Stretch.Fill };
            Px.Crisp(i);
            Set(i, s);
            return i;
        }

        public static void Set(Image i, BitmapSource s) { Set(i, s, 1); }

        /// <summary>
        /// Shows drawing s at "scale" times its size. At a size that is not a whole number of screen pixels to a drawing
        /// pixel, plain nearest-neighbour would make some of its pixels a screen pixel wider than others; so the drawing is
        /// blown up a whole number of times with hard edges first and then shrunk smoothly to the size, which keeps every
        /// pixel the same size and only softens its edges by part of a screen pixel.
        /// </summary>
        public static void Set(Image i, BitmapSource s, double scale)
        {
            BitmapSource shown = scale == 1 ? s : Blown(s, (int)Math.Max(2, Math.Ceiling(scale * Px.U * Px.Dpi)));
            if (i.Source == shown) return;
            i.Source = shown;
            i.Width = Whole(s.PixelWidth * scale);
            i.Height = Whole(s.PixelHeight * scale);
            RenderOptions.SetBitmapScalingMode(i, scale == 1 ? BitmapScalingMode.NearestNeighbor : BitmapScalingMode.HighQuality);
        }

        /// <summary>A size in art pixels, to the nearest whole screen pixel, in WPF units.</summary>
        static double Whole(double art) { return Math.Round(art * Px.U * Px.Dpi) / Px.Dpi; }

        static readonly Dictionary<BitmapSource, BitmapSource> blown = new Dictionary<BitmapSource, BitmapSource>();

        /// <summary>The drawing with every pixel made k by k (kept, as the same few drawings are shown over and over).</summary>
        static BitmapSource Blown(BitmapSource s, int k)
        {
            BitmapSource b;
            if (blown.TryGetValue(s, out b) && b.PixelWidth == s.PixelWidth * k) return b;
            FormatConvertedBitmap c = new FormatConvertedBitmap(s, PixelFormats.Pbgra32, null, 0);
            int w = c.PixelWidth, h = c.PixelHeight;
            int[] p = new int[w * h], q = new int[w * k * h * k];
            c.CopyPixels(p, w * 4, 0);
            for (int y = 0; y < h * k; y++)
                for (int x = 0; x < w * k; x++) q[y * w * k + x] = p[(y / k) * w + x / k];
            b = BitmapSource.Create(w * k, h * k, 96, 96, PixelFormats.Pbgra32, null, q, w * k * 4);
            b.Freeze();
            blown[s] = b;
            return b;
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

        // The patterns below are drawn with Pattern(), which maps each character to a brush; '.' stays see-through.

        /// <summary>The RPG pointing hand (village choices): O dark edge, X white.</summary>
        public static readonly string[] Hand =
        {
            "..OOOOOOOOO.",
            ".OXXXXXXXXXO",
            "OXXXXOOOOOO.",
            "OXXXXXXO....",
            "OXXXXOOO....",
            "OXXXXXXO....",
            ".OXXXXO.....",
            "..OOOO......"
        };

        /// <summary>The settings gear: X in the ink colour.</summary>
        public static readonly string[] Gear =
        {
            "....XXX....",
            ".XX.XXX.XX.",
            ".XXXXXXXXX.",
            "..XXXXXXX..",
            "XXXX...XXXX",
            "XXXX...XXXX",
            "XXXX...XXXX",
            "..XXXXXXX..",
            ".XXXXXXXXX.",
            ".XX.XXX.XX.",
            "....XXX...."
        };

        /// <summary>A paw earned this week, floating in the hills sky: O #7A4A0C, X #FFD23F gold, W #FFF4B0.</summary>
        public static readonly string[] GoldBone =
        {
            ".OO....OO.",
            "OXWOOOOXXO",
            ".OXWWXXXO.",
            ".OXXXXXXO.",
            "OXXOOOOXXO",
            ".OO....OO."
        };

        /// <summary>The blinking "more" triangle in a village dialogue box: X white.</summary>
        public static readonly string[] More =
        {
            "XXXXX",
            ".XXX.",
            "..X.."
        };

        public static readonly Dictionary<char, Brush> GoldBoneInk = new Dictionary<char, Brush>
        {
            { 'O', Px.B("#7A4A0C") }, { 'X', Px.B("#FFD23F") }, { 'W', Px.B("#FFF4B0") }
        };

        public static void Dot(DrawingContext d, Brush b, double x, double y, double w, double h)
        {
            d.DrawRectangle(b, null, new Rect(Px.Snap(x), Px.Snap(y), Px.S(w), Px.S(h)));
        }

        /// <summary>Draws a pattern with its top-left at (x, y) art pixels. Characters missing from the map stay see-through.</summary>
        public static void Pattern(DrawingContext d, string[] rows, double x, double y, IDictionary<char, Brush> map)
        {
            for (int r = 0; r < rows.Length; r++)
            {
                // One rectangle for each run of the same colour.
                int start = 0;
                Brush run = null;
                for (int c = 0; c <= rows[r].Length; c++)
                {
                    Brush b = null;
                    if (c < rows[r].Length) map.TryGetValue(rows[r][c], out b);
                    if (b == run) continue;
                    if (run != null) Dot(d, run, x + start, y + r, c - start, 1);
                    run = b;
                    start = c;
                }
            }
        }

        /// <summary>A pattern as a little element of its own, sized one art pixel per character.</summary>
        public static PatternView Picture(string[] rows, IDictionary<char, Brush> map) { return new PatternView(rows, map); }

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

        public static FormattedText Letters(string text, double size, Brush b) { return Letters(text, size, b, Px.Font); }

        public static FormattedText Letters(string text, double size, Brush b, FontFamily font)
        {
            return new FormattedText(text, System.Globalization.CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
                new Typeface(font ?? Px.Font, FontStyles.Normal, FontWeights.Normal, FontStretches.Normal), Px.S(size), b,
                null, TextFormattingMode.Display, Px.Dpi);
        }

        public static void Plain(DrawingContext d, string text, double size, double x, double y, Brush ink) { Plain(d, text, size, x, y, ink, Px.Font); }

        public static void Plain(DrawingContext d, string text, double size, double x, double y, Brush ink, FontFamily font)
        {
            d.DrawText(Letters(text, size, ink, font), new Point(Px.Snap(x), Px.Snap(y)));
        }

        /// <summary>The pale edge that goes under text, "thick" art pixels wide.</summary>
        public static void Halo(DrawingContext d, string text, double size, double x, double y, int thick, Brush outline) { Halo(d, text, size, x, y, thick, outline, Px.Font); }

        public static void Halo(DrawingContext d, string text, double size, double x, double y, int thick, Brush outline, FontFamily font)
        {
            FormattedText back = Letters(text, size, outline, font);
            for (int i = -thick; i <= thick; i++)
                for (int j = -thick; j <= thick; j++)
                    if (i != 0 || j != 0) d.DrawText(back, new Point(Px.Snap(x + i), Px.Snap(y + j)));
        }

        /// <summary>
        /// The 16-bit letter style that goes under text: a hard drop shadow "drop" art pixels down and to the right, and an
        /// edge only one screen pixel thin all round, both in "edge". Draw the letters themselves over it with Plain.
        /// It stays inside the same room as a Halo of "drop" art pixels.
        /// </summary>
        public static void Edged(DrawingContext d, string text, double size, double x, double y, int drop, Brush edge, FontFamily font)
        {
            FormattedText back = Letters(text, size, edge, font);
            double left = Px.Snap(x), top = Px.Snap(y), one = 1 / Px.Dpi;
            // The shadow, solid: one copy per screen pixel down the diagonal, so even a thin stroke leaves no gap.
            int steps = Math.Max(1, (int)Math.Round(drop * Px.U * Px.Dpi));
            for (int k = 1; k <= steps; k++) d.DrawText(back, new Point(left + k * one, top + k * one));
            for (int i = -1; i <= 1; i++)
                for (int j = -1; j <= 1; j++)
                    if (i != 0 || j != 0) d.DrawText(back, new Point(left + i * one, top + j * one));
        }

        /// <summary>Edged letters, then the letters themselves in "ink".</summary>
        public static void EdgedText(DrawingContext d, string text, double size, double x, double y, int drop, Brush ink, Brush edge, FontFamily font)
        {
            if (edge != null) Edged(d, text, size, x, y, drop, edge, font);
            Plain(d, text, size, x, y, ink, font);
        }
    }

    /// <summary>Draws the little effects over a pet window: falling biscuit, crumbs, the paw that floats up, the marks of
    /// a bark (or the village's "!"), and the puff of dust a sign goes up in.</summary>
    public class FxLayer : FrameworkElement
    {
        enum Kind { Crumb, Paw, Biscuit, Marks, Emote, Puff, Dust }

        class Bit
        {
            public Kind What;
            public double X, Y, Vx, Vy, Gravity, Born, Life;
            public double X2, R;        // marks: the right-hand set's x; puffs: the full radius
            public Brush Color;         // crumbs and dust
            public string Paw;          // the words beside a floating paw
        }

        static readonly Brush[] Crumb = { Px.B("#8A5A2B"), Px.B("#6B4423"), Px.B("#FFE9C2") };
        static readonly Brush PuffEdge = Px.B("#A39D93"), PuffShade = Px.B("#E6E1D8"), PuffWhite = Px.B("#FFFFFF");
        static readonly Brush Red = Px.B("#E0403A");
        /// <summary>The three strokes of a bark on her left; mirrored for the right.</summary>
        static readonly string[] Shout =
        {
            "X.....",
            ".X....",
            "..X...",
            "...X..",
            "......",
            "XXXX..",
            "......",
            "...X..",
            "..X...",
            ".X....",
            "X....."
        };
        static readonly string[] ShoutRight = Mirror(Shout);
        /// <summary>The game's surprise bubble: O dark edge, W white, R the red "!".</summary>
        static readonly string[] Bubble =
        {
            "..OOOOOOOOOO..",
            ".OWWWWWWWWWWO.",
            "OWWWWWRRWWWWWO",
            "OWWWWWRRWWWWWO",
            "OWWWWWRRWWWWWO",
            "OWWWWWRRWWWWWO",
            "OWWWWWRRWWWWWO",
            "OWWWWWWWWWWWWO",
            "OWWWWWRRWWWWWO",
            "OWWWWWRRWWWWWO",
            ".OWWWWWWWWWWO.",
            "..OOOOWWOOOO..",
            ".....OWWO.....",
            "......OO......"
        };
        static readonly Random Rng = new Random();
        readonly List<Bit> bits = new List<Bit>();
        double now;

        public FxLayer() { IsHitTestVisible = false; Px.Crisp(this); }

        static string[] Mirror(string[] rows)
        {
            string[] m = new string[rows.Length];
            for (int i = 0; i < rows.Length; i++)
            {
                char[] c = rows[i].ToCharArray();
                Array.Reverse(c);
                m[i] = new string(c);
            }
            return m;
        }

        /// <summary>A biscuit that lands at "to" after "life" seconds.</summary>
        public void Biscuit(double x, double from, double to, double life, double at)
        {
            bits.Add(new Bit { What = Kind.Biscuit, X = x, Y = from, Gravity = 2 * (to - from) / (life * life), Born = at, Life = life });
        }

        public void Crumbs(double x, double y, double at)
        {
            for (int i = 0; i < 14; i++)
                bits.Add(new Bit
                {
                    What = Kind.Crumb, X = x + (Rng.NextDouble() - 0.5) * 12, Y = y + (Rng.NextDouble() - 0.5) * 4,
                    Vx = (i % 2 == 0 ? 1 : -1) * (18 + Rng.NextDouble() * 40), Vy = -15 - Rng.NextDouble() * 45, Gravity = 150,
                    Born = at, Life = 0.5 + Rng.NextDouble() * 0.4, Color = Crumb[i % 3]
                });
        }

        public void PawUp(double x, double y, string words, double at)
        {
            bits.Add(new Bit { What = Kind.Paw, X = x, Y = y, Vy = -13, Born = at, Life = 1.2, Paw = words });
        }

        /// <summary>The marks of one bark: three short strokes each side of her head, the left set's right end at "left", the right set starting at "right".</summary>
        public void BarkMarks(double left, double right, double top, double at)
        {
            bits.Add(new Bit { What = Kind.Marks, X = left - Shout[0].Length, X2 = right, Y = top, Born = at, Life = 0.5 });
        }

        /// <summary>The "!" bubble: its middle at x, its top at y and its tail's tip at y + 14.</summary>
        public void Emote(double x, double y, double at)
        {
            bits.Add(new Bit { What = Kind.Emote, X = x - Bubble[0].Length / 2, Y = y, Born = at, Life = 0.9 });
        }

        /// <summary>A puff of dust over the rectangle (art px): one round cloud of big puffs that swell together, then
        /// break up and dwindle as they drift apart, with a few chips flying out.</summary>
        public void Poof(double x, double y, double w, double h, Brush[] specks, double at)
        {
            double r = Math.Max(10, Math.Min(30, h * 0.42));
            int across = Math.Max(2, (int)Math.Ceiling(w / (r * 1.25))), down = Math.Max(1, (int)Math.Ceiling(h / (r * 1.25)));
            double mx = x + w / 2, my = y + h / 2;
            for (int i = 0; i < across; i++)
                for (int j = 0; j < down; j++)
                {
                    // The outer puffs sit well inside the ends, so the cloud stays clear of Dora beside the sign.
                    double cx = x + r * 0.8 + i * (w - r * 1.6) / (across - 1) + (Rng.NextDouble() - 0.5) * r * 0.3;
                    double cy = y + (j + 0.5) * h / down + (Rng.NextDouble() - 0.5) * r * 0.25;
                    // Leave out the corners, so the cloud is round rather than a block.
                    double nx = (cx - mx) / (w / 2), ny = (cy - my) / (h / 2), far = nx * nx + ny * ny;
                    if (far > 1.15 && across > 2) continue;
                    double len = Math.Max(1, Math.Sqrt((cx - mx) * (cx - mx) + (cy - my) * (cy - my))), v = 10 + Rng.NextDouble() * 14;
                    bits.Add(new Bit
                    {
                        What = Kind.Puff, X = cx, Y = cy, Vx = (cx - mx) / len * v * 0.4, Vy = (cy - my) / len * v * 0.6 - 8,
                        R = r * (0.9 + 0.3 * Math.Max(0, 1 - Math.Sqrt(far)) + Rng.NextDouble() * 0.15),
                        Born = at + Rng.NextDouble() * 0.03, Life = 0.48 + Rng.NextDouble() * 0.12
                    });
                }
            int n = (int)Math.Min(24, 10 + w * h / 1500);
            for (int i = 0; i < n; i++)
            {
                double a = Rng.NextDouble() * Math.PI * 2, v = 50 + Rng.NextDouble() * 60;
                bits.Add(new Bit
                {
                    What = Kind.Dust, X = mx + Math.Cos(a) * w * 0.3, Y = my + Math.Sin(a) * h * 0.3,
                    Vx = Math.Cos(a) * v, Vy = Math.Sin(a) * v * 0.7 - 40, Gravity = 160,
                    Born = at + 0.05 + Rng.NextDouble() * 0.05, Life = 0.4 + Rng.NextDouble() * 0.3, Color = specks[i % specks.Length]
                });
            }
        }

        /// <summary>A little dust where she lands: small puffs either side of x on the ground at y, drifting outwards.</summary>
        public void Kick(double x, double y, double spread, double at)
        {
            for (int side = -1; side <= 1; side += 2)
                for (int i = 0; i < 2; i++)
                    bits.Add(new Bit
                    {
                        What = Kind.Puff, X = x + side * (spread - 6 * i), Y = y - i * 2, Vx = side * (14 + 10 * i), Vy = -4,
                        R = 4 + i + Rng.NextDouble() * 1.5, Born = at + i * 0.03, Life = 0.3 + Rng.NextDouble() * 0.06
                    });
        }

        public void Tick(double time)
        {
            now = time;
            bits.RemoveAll(b => now - b.Born > b.Life);
            InvalidateVisual();
        }

        static double Fade(Bit b, double t, double over) { return Math.Max(0, Math.Min(1, (b.Life - t) / over)); }

        /// <summary>How big a puff is t seconds in: it swells to full size in a tenth of a second, holds, then dwindles
        /// away to nothing (puffs never fade, so overlapping ones never show grey through each other).</summary>
        static double Radius(Bit b, double t)
        {
            double k = Math.Min(1, t / 0.1), grow = 1 - (1 - k) * (1 - k);
            double gone = Math.Min(1, Math.Max(0, t - 0.18) / Math.Max(0.01, b.Life - 0.18)), shrink = 1 - gone * gone * 0.4 - gone * 0.6;
            return Math.Round(b.R * (0.3 + 0.7 * grow) * shrink);
        }

        static void Disc(DrawingContext d, Brush b, double cx, double cy, double r)
        {
            int x0 = (int)Math.Round(cx), y0 = (int)Math.Round(cy), ri = (int)r;
            for (int dy = -ri; dy <= ri; dy++)
            {
                int half = (int)Math.Round(Math.Sqrt(Math.Max(0, r * r - dy * dy)));
                Art.Dot(d, b, x0 - half, y0 + dy, 2 * half + 1, 1);
            }
        }

        protected override void OnRender(DrawingContext d)
        {
            // The floating paw is written in the same colours as the break-walk trail.
            Theme look = Theme.Now;
            Brush ink = look.TrailInk, pale = look.TrailHalo;
            // Clouds first, in three passes so overlapping puffs merge into one cloud: edge, shade, white.
            for (int pass = 0; pass < 3; pass++)
                foreach (Bit b in bits)
                {
                    double t = now - b.Born;
                    if (b.What != Kind.Puff || t < 0) continue;
                    double r = Radius(b, t), x = b.X + b.Vx * t, y = b.Y + b.Vy * t;
                    if (r < 1) continue;
                    if (pass == 0) Disc(d, PuffEdge, x, y, r + 1);
                    else if (pass == 1) Disc(d, PuffShade, x, y, r);
                    else if (r >= 2) Disc(d, PuffWhite, x - Math.Max(1, r / 5), y - Math.Max(1, r / 5), Math.Max(1, r - Math.Max(1, r / 4)));
                }
            foreach (Bit b in bits)
            {
                double t = now - b.Born;
                if (t < 0 || b.What == Kind.Puff) continue;
                double x = b.X + b.Vx * t, y = b.Y + b.Vy * t + 0.5 * b.Gravity * t * t;
                if (b.What == Kind.Biscuit) { Art.DogBiscuit(d, x, y); continue; }
                if (b.What == Kind.Marks)
                {
                    // Out from her head a pixel at the start, as if pushed by the sound.
                    double push = t < 0.06 ? 0 : 1;
                    Art.Stamp(d, Shout, b.X - push, b.Y, ink, pale);
                    Art.Stamp(d, ShoutRight, b.X2 + push, b.Y, ink, pale);
                    continue;
                }
                if (b.What == Kind.Emote)
                {
                    double rise = t < 0.08 ? 2 : 0;
                    d.PushOpacity(Fade(b, t, 0.12));
                    Art.Pattern(d, Bubble, b.X, b.Y + rise, new Dictionary<char, Brush> { { 'O', look.Dark }, { 'W', PuffWhite }, { 'R', Red } });
                    d.Pop();
                    continue;
                }
                d.PushOpacity(Math.Max(0, Math.Min(1, (b.Life - t) * 4)));
                if (b.What == Kind.Paw)
                {
                    double wide = b.Paw == "" ? 0 : Math.Ceiling(Art.Letters(b.Paw, look.TextSize, ink, look.Font).WidthIncludingTrailingWhitespace / Px.U) + 3;
                    double left = Math.Round(x - (wide + 9) / 2), top = Math.Round(y);
                    if (wide > 0)
                    {
                        Art.Halo(d, b.Paw, look.TextSize, left, top - 2, 1, pale, look.Font);
                        Art.Plain(d, b.Paw, look.TextSize, left, top - 2, ink, look.Font);
                    }
                    Art.Stamp(d, Art.Paw, left + wide, top, ink, pale);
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
