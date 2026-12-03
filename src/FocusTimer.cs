using System;

namespace Dora
{
    /// <summary>The focus timer. It keeps going while the panel is closed, and stops if Dora is quit.</summary>
    public static class FocusTimer
    {
        public static int Minutes = 25;
        public static event Action<int> Finished;
        static DateTime end;

        public static bool On { get; private set; }
        public static TimeSpan Left { get { return On ? end - DateTime.Now : TimeSpan.FromMinutes(Minutes); } }

        public static void Start()
        {
            end = DateTime.Now.AddMinutes(Minutes);
            On = true;
        }

        public static void Stop() { On = false; }

        public static void Tick()
        {
            if (!On || DateTime.Now < end) return;
            On = false;
            if (Finished != null) Finished(Minutes);
        }
    }
}
