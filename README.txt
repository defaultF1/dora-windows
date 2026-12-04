DORA FOR WINDOWS
A tiny pixel pup that lives on your desktop and looks after your to-dos.

JUST WANT TO USE DORA?
The finished app to send people is "Ready to share\Dora for Windows.zip" in the main Dora
folder. They extract it, open the Dora folder and double-click Dora.exe. The
"HOW TO OPEN (Windows).txt" inside the zip walks through the first launch.

This folder is the source code. The rest of this file is about it.

------------------------------------------------------------
RUN IT FROM THIS FOLDER
------------------------------------------------------------
1. Double-click  app\Dora.exe
   Keep the "app" folder together: Dora.exe needs the character, fonts and .ico files next to it.
   A fresh copy from GitHub has no Dora.exe yet. Build it first (see the end of this file);
   it takes a few seconds.
2. The first time, Windows may show "Windows protected your PC" (SmartScreen), because the app
   is not code-signed. Click "More info", then "Run anyway". You only have to do this once.

Dora sits at the bottom of your screen. Her face appears in the system tray (bottom-right,
you may need to click the ^ arrow to see it).
Needs Windows 10 or 11 (uses .NET Framework 4.8, which Windows already has). Nothing to install.

------------------------------------------------------------
WHAT SHE DOES
------------------------------------------------------------
- Reminders: click her face in the tray (or press Ctrl+Alt+D anywhere) to open the panel.
  Type a reminder, pick when (15 min, 1 hour, or a time like "at 5pm"), and press Enter.
- Fetch: when a reminder is due she backs in from the edge of the screen towing her sign on a
  little sled, sits down by it and barks once. Click her (or "done") to mark it done, or snooze
  it: 10 min / 1 hour / tonight. The sign goes up in a puff of dust and she trots off.
  Don't want the bark? Set "bark sound" to off in the settings.
- Focus mode: start a 15 / 25 / 45 minute focus timer. Finish it to earn paws.
- Break walks: every 45 minutes (you can pick 30, 60, 90 or never) she tows in an arrow sign
  ("walkies! time to stretch"; you can change the words). Click her or the sign to send her off.
- Two looks: "hills" (a little brick castle with an 8-bit font) and "village" (a wooden
  quest board with an RPG menu). The first time she starts, Dora asks which one you like.
  Change it any time with the gear (hills) or OPTIONS (village) at the bottom-left of the panel.
  When you open the panel, the castle builds itself up out of the taskbar brick by brick
  (the quest board rises and pins its notes on).
- Quiet: put her to sleep when you're busy. She also stays hidden while a game, video or
  presentation is full screen (you can switch that off).
- Right-click her tray face for: Open, Walk now, Quit.

------------------------------------------------------------
YOUR DATA
------------------------------------------------------------
Everything is saved on your own PC in:
    %APPDATA%\Dora\dora.json
Nothing is sent anywhere. Delete that file to start fresh.

------------------------------------------------------------
START WITH WINDOWS (optional)
------------------------------------------------------------
Press Win+R, type  shell:startup  and press Enter. Right-click app\Dora.exe, choose
"Create shortcut", and move the shortcut into the folder that opened.

------------------------------------------------------------
FOR DEVELOPERS: BUILDING FROM SOURCE
------------------------------------------------------------
The source is in "src" (C# 5, WPF, .NET Framework 4.8). It builds with the C# compiler
that comes with Windows, so nothing needs installing. In PowerShell, from this folder:

    powershell -ExecutionPolicy Bypass -File .\build.ps1

That writes app\Dora.exe. Quit Dora first (tray > Quit) or the old exe will be locked.

tools\make_font.py rebuilds app\fonts\DoraPixel.ttf, Dora's own pixel font:
    python tools\make_font.py app\fonts\DoraPixel.ttf
