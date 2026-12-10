using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Forms = System.Windows.Forms;

[assembly: AssemblyTitle("Dora")]
[assembly: AssemblyProduct("Dora")]
[assembly: AssemblyVersion("1.0.0.0")]

namespace Dora
{
    public static class Program
    {
        static PanelWindow panel;
        static PetWindow pet;
        static BannerWindow banner;
        static Forms.NotifyIcon tray;
        static DateTime nextBreak;
        static int breakMinutes;
        static string message;      // something Dora wants to say when free
        static bool walkWaiting;    // a break walk held back until Dora is free

        [STAThread]
        public static void Main(string[] args)
        {
            if (args.Length == 2 && args[0] == "--snap") { Snap(Path.GetFullPath(args[1])); return; }
            bool first;
            using (Mutex mutex = new Mutex(true, "DoraDesktopPet", out first))
            using (EventWaitHandle wake = new EventWaitHandle(false, EventResetMode.AutoReset, "DoraDesktopPetOpen"))
            {
                // Already running: just ask that copy to open its panel.
                if (!first) { wake.Set(); return; }

                Application app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                Px.Init();
                Sprites.Load();
                Store.Load();
                ResetBreak();
                Store.Changed += delegate
                {
                    if (Store.Data.BreakMinutes != breakMinutes) ResetBreak();
                    Face();
                    Check();
                };

                panel = new PanelWindow();
                panel.WalkAsked += Walk;
                panel.QuitApp += delegate { app.Shutdown(); };
                MakeTray(app);
                PanelWindow.QuickKeyWorks = Native.QuickKey(panel.OpenToType);

                Thread listener = new Thread(delegate()
                {
                    while (true)
                    {
                        wake.WaitOne();
                        app.Dispatcher.BeginInvoke(new Action(panel.Open));
                    }
                });
                listener.IsBackground = true;
                listener.Start();

                DispatcherTimer timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
                timer.Tick += delegate { FocusTimer.Tick(); Check(); };
                FocusTimer.Finished += delegate(int minutes)
                {
                    message = minutes + " minutes of focus done. Stretch your paws!";
                    Store.AddFocus();
                };
                timer.Start();

                app.Startup += delegate { panel.Open(); };
                app.Run();
                tray.Visible = false;
                tray.Dispose();
            }
        }

        static void MakeTray(Application app)
        {
            tray = new Forms.NotifyIcon
            {
                Text = "Dora"
            };
            Face();
            tray.Visible = true;
            tray.MouseUp += delegate(object s, Forms.MouseEventArgs e)
            {
                if (e.Button != Forms.MouseButtons.Left) return;
                // Clicking Dora's face while the panel is open closes it (losing focus has just hidden it).
                if (panel.IsVisible || (DateTime.Now - panel.HiddenAt).TotalMilliseconds < 400) { panel.Tuck(); return; }
                panel.Open();
            };
            Forms.ContextMenuStrip menu = new Forms.ContextMenuStrip();
            menu.Items.Add("Open", null, delegate { panel.Open(); });
            menu.Items.Add("Walk now", null, delegate { Walk(); });
            menu.Items.Add("Quit", null, delegate { app.Shutdown(); });
            tray.ContextMenuStrip = menu;
        }

        /// <summary>Dora's face in the tray, with eyes shut when asleep.</summary>
        static void Face()
        {
            Icon old = tray.Icon;
            tray.Icon = new Icon(Path.Combine(Px.Root, Store.Data.OnDuty ? "face.ico" : "sleepy.ico"), Forms.SystemInformation.SmallIconSize);
            if (old != null) old.Dispose();
        }

        static void ResetBreak()
        {
            breakMinutes = Store.Data.BreakMinutes;
            nextBreak = DateTime.Now.AddMinutes(breakMinutes);
        }

        static void Check()
        {
            DateTime now = DateTime.Now;
            List<Delivery> due = new List<Delivery>();
            // Away during games, videos and presentations; whatever is due waits.
            bool awake = Store.Data.OnDuty && !(Store.Data.Quiet && Native.FullScreen);
            if (awake)
                foreach (TaskItem t in Store.Data.Tasks)
                {
                    DateTime day, shown;
                    if (t.IsDue(now, out day, out shown)) due.Add(new Delivery { Task = t, Day = day, Shown = shown });
                }
            due = due.OrderBy(d => d.Shown).ToList();

            if (banner != null)
            {
                // Dora is out on a break walk; anything due waits for it to finish.
            }
            else if (pet == null)
            {
                if (!Theme.Chosen)
                {
                    // No look picked yet: before any greeting or task, Dora asks which one to wear.
                    if (awake) Fetch(new List<Delivery> { new Delivery { Pick = true, Shown = now } });
                }
                else
                {
                    if (due.Count == 0 && awake) Greet(now);
                    if (due.Count == 0 && awake && message != null)
                    {
                        due.Add(new Delivery { Say = message, Shown = now });
                        message = null;
                    }
                    if (due.Count > 0) Fetch(due);
                }
            }
            else if (!pet.Busy)
            {
                // The question waits as long as it takes, unless Dora goes to sleep or a look gets picked in the panel.
                if (pet.Picking) { if (!awake || Theme.Chosen) pet.Leave(); }
                else if (pet.Saying) { if (due.Count > 0 || !awake) pet.Leave(); }
                else if (due.Count == 0) pet.Leave();
                else if (!pet.Shows(due)) pet.SetItems(due);
            }

            if (breakMinutes > 0 && now >= nextBreak)
            {
                ResetBreak();
                if (awake && !FocusTimer.On) Walk();
            }
            if (walkWaiting && pet == null && awake && !FocusTimer.On) Walk();
        }

        /// <summary>Dora pops up with a sign; after the look question is answered she says how to change it later.</summary>
        static void Fetch(List<Delivery> list)
        {
            PetWindow p = new PetWindow(list);
            pet = p;
            p.Finished += delegate
            {
                pet = null;
                if (p.Picked) message = "Nice pick! Change it any time with the gear in my panel";
            };
            p.Show();
        }

        /// <summary>Once a day, the first time the PC is in use after 5 am.</summary>
        static void Greet(DateTime now)
        {
            if (now.Hour < 5 || message != null || Store.Data.LastHello == TaskItem.Key(now)) return;
            Store.Data.LastHello = TaskItem.Key(now);
            int left = Store.On(now.Date).Count(t => !t.Finished(now.Date));
            message = "Good " + (now.Hour < 12 ? "morning" : now.Hour < 17 ? "afternoon" : "evening") + "! "
                + (left == 0 ? "Nothing planned, let's play" : left + (left == 1 ? " thing" : " things") + " on the list today");
            Store.Save();
        }

        static void Walk()
        {
            if (banner != null) return;
            // One Dora on the taskbar at a time.
            walkWaiting = pet != null;
            if (walkWaiting) return;
            banner = new BannerWindow(Store.Data.BreakText);
            banner.Finished += delegate { banner = null; };
            banner.Show();
        }

        // ---- snapshots ----

        const double Off = -20000;  // snapshot windows are drawn far off the screen

        /// <summary>"Dora.exe --snap folder": draws the panel and Dora's signs in every look to PNG files, then quits.
        /// It skips the one-copy check, the tray and the hot key and never reads or writes dora.json, so it runs fine beside the real Dora.</summary>
        static void Snap(string folder)
        {
            Directory.CreateDirectory(folder);
            Application app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            Px.Init();
            Sprites.Load();
            Store.Sandbox = true;
            Store.Data = new Data();
            // The same pictures whatever this PC's taskbar does: no lift, except in the footing shots.
            PanelWindow.ForceLift = false;
            DateTime today = DateTime.Today;
            // A done one, a repeating one, plain timed ones and one with a long name.
            TaskItem stretch = Sample("Stand up and stretch", 11, 0);
            stretch.MarkDone(today);
            TaskItem plants = Sample("Water the plants", 18, 0);
            plants.Repeat = "daily";
            plants.Created = today.AddDays(-3).ToString("yyyy-MM-dd HH:mm:ss");
            Store.Data.Tasks.Add(stretch);
            Store.Data.Tasks.Add(Sample("Send invoice", 15, 30));
            Store.Data.Tasks.Add(Sample("Call mum about the birthday dinner on Saturday", 17, 0));
            Store.Data.Tasks.Add(plants);
            Store.Data.Focus[TaskItem.Key(today)] = 3;
            Store.Data.LastHello = TaskItem.Key(today);
            app.Startup += delegate
            {
                try { Shots(folder); }
                catch (Exception e) { File.WriteAllText(Path.Combine(folder, "snap-error.txt"), e.ToString()); }
                app.Shutdown();
            };
            app.Run();
        }

        static TaskItem Sample(string text, int hour, int minute)
        {
            return new TaskItem
            {
                Text = text, Hour = hour, Minute = minute, Date = TaskItem.Key(DateTime.Today),
                Created = DateTime.Today.ToString("yyyy-MM-dd HH:mm:ss")
            };
        }

        static void Shots(string folder)
        {
            DateTime today = DateTime.Today;
            List<Delivery> due = Store.Data.Tasks.Where(t => !t.IsDone(today))
                .Select(t => new Delivery { Task = t, Day = today, Shown = t.TimeOn(today) }).OrderBy(d => d.Shown).ToList();
            PanelWindow panel = new PanelWindow();
            foreach (Theme look in Theme.All)
            {
                Store.Data.Look = look.Name;
                foreach (PanelWindow.Page page in new[] { PanelWindow.Page.List, PanelWindow.Page.Settings, PanelWindow.Page.Focus })
                {
                    panel.Show(page);
                    PanelShot(panel, folder, "panel-" + page.ToString().ToLowerInvariant() + "-" + look.Name + ".png");
                }
                // The opening animation, frozen part of the way through.
                double[] moments = { 0.3, 0.6, 0.85 };
                for (int i = 0; i < moments.Length; i++)
                {
                    panel.Show(PanelWindow.Page.List);
                    panel.IntroAt(moments[i]);
                    PanelShot(panel, folder, "panel-intro-" + look.Name + "-" + (i + 1) + ".png");
                }
                // Everything ticked off: the reward.
                List<TaskItem> open = Store.On(today).Where(t => !t.Finished(today)).ToList();
                foreach (TaskItem t in open) t.MarkDone(today);
                panel.Show(PanelWindow.Page.List);
                PanelShot(panel, folder, "panel-done-" + look.Name + ".png");
                foreach (TaskItem t in open) t.Undo(today);
                // Nine tasks, too many for the screen: the panel must still fit, showing a few with "▼ 5 MORE", and scroll.
                List<TaskItem> extra = new List<TaskItem>
                {
                    Sample("Book the dentist", 9, 0), Sample("Buy dog food", 12, 30), Sample("Reply to emails", 14, 0),
                    Sample("Take Dora to the park", 19, 0), Sample("Read a chapter of my book before bed", 21, 30)
                };
                foreach (TaskItem t in extra) Store.Data.Tasks.Add(t);
                panel.Show(PanelWindow.Page.List);
                PanelShot(panel, folder, "panel-many-" + look.Name + ".png");
                panel.Show(PanelWindow.Page.List);
                if (Wheel(panel, 2)) PanelShot(panel, folder, "panel-many-" + look.Name + "-scrolled.png");
                // ...and on a short screen (360 art pixels): only whole rows of notes, never a cut-off sliver of one.
                PanelWindow.ShortScreen = 360;
                panel.Show(PanelWindow.Page.List);
                PanelShot(panel, folder, "panel-short-many-" + look.Name + ".png");
                PanelWindow.ShortScreen = 0;
                foreach (TaskItem t in extra) Store.Data.Tasks.Remove(t);
                // An auto-hiding taskbar: the panel stands up clear of it, on its footing down to the screen bottom.
                PanelWindow.ForceLift = true;
                panel.Show(PanelWindow.Page.List);
                PanelShot(panel, folder, "panel-footing-list-" + look.Name + ".png");
                panel.Show(PanelWindow.Page.Settings);
                PanelShot(panel, folder, "panel-footing-settings-" + look.Name + ".png");
                double[] rising = { 0.3, 0.6 };
                for (int i = 0; i < rising.Length; i++)
                {
                    panel.Show(PanelWindow.Page.List);
                    panel.IntroAt(rising[i]);
                    PanelShot(panel, folder, "panel-footing-intro-" + look.Name + "-" + (i + 1) + ".png");
                }
                PanelWindow.ForceLift = false;
                // A short screen (360 art pixels): the list and the settings must fit too.
                PanelWindow.ShortScreen = 360;
                panel.Show(PanelWindow.Page.List);
                PanelShot(panel, folder, "panel-short-list-" + look.Name + ".png");
                panel.Show(PanelWindow.Page.Settings);
                PanelShot(panel, folder, "panel-short-settings-" + look.Name + ".png");
                panel.Show(PanelWindow.Page.Settings);
                if (Wheel(panel, 3)) PanelShot(panel, folder, "panel-short-settings-" + look.Name + "-scrolled.png");
                PanelWindow.ShortScreen = 0;
                Pose(due, folder, "sign-task-" + look.Name + ".png");
                Pose(new List<Delivery> { new Delivery { Say = "Good morning! 2 things on the list today", Shown = DateTime.Now } },
                    folder, "sign-say-" + look.Name + ".png");
                // The reminder on its way in, the bark, the puff and off she goes; then the break walk's arrow sign.
                Frames(delegate { return new PetWindow(due); }, folder, "task-" + look.Name);
                Frames(delegate { return new BannerWindow(Store.Data.BreakText); }, folder, "walk-" + look.Name);
                // ...and when Dora sits on the right, coming in from the right-hand edge.
                Store.Data.NotesRight = true;
                Frames(delegate { return new PetWindow(due); }, folder, "task-right-" + look.Name);
                Frames(delegate { return new BannerWindow(Store.Data.BreakText); }, folder, "walk-right-" + look.Name);
                Store.Data.NotesRight = false;
            }
            Store.Data.Look = "";
            Pose(new List<Delivery> { new Delivery { Pick = true, Shown = DateTime.Now } }, folder, "sign-pick.png");
            panel.Close();
        }

        /// <summary>The panel is never shown (it would jump onto the screen): its drawing is moved into an off-screen window and saved.</summary>
        static void PanelShot(PanelWindow panel, string folder, string file)
        {
            FrameworkElement shell = (FrameworkElement)panel.Content;
            panel.Content = null;
            Window host = Host(shell, 0);
            Shoot(shell, folder, file);
            host.Content = null;
            host.Close();
        }

        /// <summary>Turns the mouse wheel over the panel's scrolling rows (named "Rows"), "notches" towards the end. False if nothing scrolls.</summary>
        static bool Wheel(PanelWindow panel, int notches)
        {
            FrameworkElement rows = Find(panel.Content as DependencyObject, "Rows");
            if (rows == null) return false;
            for (int i = 0; i < Math.Abs(notches); i++)
                rows.RaiseEvent(new System.Windows.Input.MouseWheelEventArgs(System.Windows.Input.Mouse.PrimaryDevice, Environment.TickCount,
                    notches > 0 ? -120 : 120) { RoutedEvent = UIElement.MouseWheelEvent });
            return true;
        }

        static FrameworkElement Find(DependencyObject root, string name)
        {
            if (root == null) return null;
            FrameworkElement f = root as FrameworkElement;
            if (f != null && f.Name == name) return f;
            foreach (object child in LogicalTreeHelper.GetChildren(root))
            {
                FrameworkElement hit = Find(child as DependencyObject, name);
                if (hit != null) return hit;
            }
            return null;
        }

        /// <summary>Dora sitting by her sign, straight in the waiting pose.</summary>
        static void Pose(List<Delivery> list, string folder, string file)
        {
            PetWindow w = new PetWindow(list);
            w.Left = Off;
            w.Show();
            w.SkipIntro();
            Shoot((FrameworkElement)w.Content, folder, file);
            w.Close();
        }

        /// <summary>Moments of the tow-in, the bark, the puff and the trot off, each saved as "name-moment.png".</summary>
        static void Frames(Func<SledWindow> make, string folder, string name)
        {
            // mode (0 towing, 1 sitting, 2 answered happily), seconds into it, and the file's ending
            object[][] moments =
            {
                new object[] { 0, 0.35, "pull-1" }, new object[] { 0, 1.0, "pull-2" }, new object[] { 0, -0.1, "pull-3" },
                new object[] { 0, 0.07, "slack" }, new object[] { 1, 0.02, "sit" }, new object[] { 1, 0.12, "sit-2" }, new object[] { 1, 0.47, "bark" }, new object[] { 1, 30.0, "rest" },
                new object[] { 2, 0.03, "poof-1" }, new object[] { 2, 0.08, "poof-2" }, new object[] { 2, 0.16, "poof-3" },
                new object[] { 2, 0.28, "poof-4" }, new object[] { 2, 0.42, "poof-5" },
                new object[] { 2, 0.6, "cheer" }, new object[] { 2, 1.5, "trot" }
            };
            foreach (object[] m in moments)
            {
                SledWindow w = make();
                w.Left = Off;
                w.Show();
                double t = (double)m[1];
                // pull-3 is just before she stops; slack is just after.
                if ((string)m[2] == "pull-3") t += w.PullTime;
                if ((string)m[2] == "slack") t += w.PullTime;
                w.PoseAt((int)m[0], t);
                Shoot((FrameworkElement)w.Content, folder, name + "-" + m[2] + ".png");
                w.Close();
            }
        }

        /// <summary>An off-screen window to lay something out in; "wide" 0 means as wide as it wants.</summary>
        static Window Host(FrameworkElement content, double wide)
        {
            Window w = new Window { Title = "Dora snapshot" };
            Native.MakeFloating(w);
            Px.Crisp(w);
            w.UseLayoutRounding = true;
            if (wide > 0) { w.Width = wide; w.SizeToContent = SizeToContent.Height; }
            else w.SizeToContent = SizeToContent.WidthAndHeight;
            w.Content = content;
            w.Left = Off;
            w.Top = 0;
            w.Show();
            return w;
        }

        /// <summary>Saves what an element shows as a PNG at the screen's real pixels.</summary>
        static void Shoot(FrameworkElement e, string folder, string file)
        {
            // Drawn on its own, the element must carry the window's crisp pixel settings itself.
            Px.Crisp(e);
            e.UpdateLayout();
            int w = (int)Math.Round(e.ActualWidth * Px.Dpi), h = (int)Math.Round(e.ActualHeight * Px.Dpi);
            RenderTargetBitmap shot = new RenderTargetBitmap(Math.Max(1, w), Math.Max(1, h), 96 * Px.Dpi, 96 * Px.Dpi, System.Windows.Media.PixelFormats.Pbgra32);
            shot.Render(e);
            PngBitmapEncoder png = new PngBitmapEncoder();
            png.Frames.Add(BitmapFrame.Create(shot));
            using (FileStream f = File.Create(Path.Combine(folder, file))) png.Save(f);
        }
    }
}
