using System;
using System.Windows;
using System.Windows.Controls;

namespace Dora
{
    /// <summary>
    /// Break time: Dora tows an arrow signpost in from the edge of the screen ("walkies! time to stretch"),
    /// sits by it and barks once. Click her or the sign and it goes up in a puff; she trots off the way the arrow points.
    /// </summary>
    public class BannerWindow : SledWindow
    {
        const double Patience = 20;     // seconds she waits before going off on her own
        readonly string text;

        public BannerWindow(string words) : base("Dora break")
        {
            text = words;
            pet.MouseLeftButtonUp += delegate { Answer(true); };
            sign.Cursor = System.Windows.Input.Cursors.Hand;
            sign.MouseLeftButtonUp += delegate { Answer(true); };
            Layout();
            Start();
        }

        protected override void BuildSign()
        {
            Theme t = Theme.Now;
            sign.Children.Clear();
            sign.Visibility = Visibility.Visible;
            // The arrow points back the way she came, where she will trot off to.
            ArrowBoard board = new ArrowBoard(t, text, fromRight);
            board.HorizontalAlignment = HorizontalAlignment.Left;
            double wide = Math.Round(board.Width / Px.U), boardH = Math.Round(board.Height / Px.U);
            // The post stands under the middle of the board's square part.
            double square = board.Square, x0 = fromRight ? 0 : wide - square;
            double at = Math.Floor(x0 + (square - Post.Wide) / 2), foot = 22;

            StackPanel stand = new StackPanel { HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top };
            stand.Children.Add(new Post(t, at, 4, true));
            stand.Children.Add(board);
            Grid below = new Grid();
            below.Children.Add(new Post(t, at, foot, false));
            SledView sled = new SledView(t, 34, fromRight);
            double sx = Math.Round(at + Post.Wide / 2 - 17), top = foot;
            sled.HorizontalAlignment = HorizontalAlignment.Left;
            sled.VerticalAlignment = VerticalAlignment.Top;
            sled.Margin = Px.T(sx, top, 0, 0);
            below.Children.Add(sled);
            below.Height = Px.S(foot + SledView.Tall);
            stand.Children.Add(below);
            sign.Children.Add(stand);
            tie = new Point(sx + sled.Tie.X, 4 + boardH + top + sled.Tie.Y);
            tail = new Point(sx + sled.Back.X, 4 + boardH + top + sled.Back.Y);
        }

        protected override void Waiting(double t)
        {
            if (t > Patience) Leave();
        }

        /// <summary>A pat: a paw floats up over her head.</summary>
        protected override void Cheered(double at)
        {
            fx.PawUp(petX + PetW / 2, high - 2 - PetH - 8, "", at);
        }
    }
}
