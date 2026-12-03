using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows;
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
        public static void Main()
        {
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
                panel.WalkNow += Walk;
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
                    message = minutes + " minutes of focus done. stretch your paws!";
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
                if (due.Count == 0 && awake) Greet(now);
                if (due.Count == 0 && awake && message != null)
                {
                    due.Add(new Delivery { Say = message, Shown = now });
                    message = null;
                }
                if (due.Count > 0)
                {
                    pet = new PetWindow(due);
                    pet.Finished += delegate { pet = null; };
                    pet.Show();
                }
            }
            else if (!pet.Busy)
            {
                if (pet.Saying) { if (due.Count > 0 || !awake) pet.Leave(); }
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

        /// <summary>Once a day, the first time the PC is in use after 5 am.</summary>
        static void Greet(DateTime now)
        {
            if (now.Hour < 5 || message != null || Store.Data.LastHello == TaskItem.Key(now)) return;
            Store.Data.LastHello = TaskItem.Key(now);
            int left = Store.On(now.Date).Count(t => !t.Finished(now.Date));
            message = "good " + (now.Hour < 12 ? "morning" : now.Hour < 17 ? "afternoon" : "evening") + "! "
                + (left == 0 ? "nothing planned, let's play" : left + (left == 1 ? " thing" : " things") + " on the list today");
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
    }
}
