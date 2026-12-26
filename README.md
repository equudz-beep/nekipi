# NEKIPI

English | [Русский](README.ru.md)

The name is Russian for “don't boil”. NEKIPI shows your PC status right on the Windows desktop: temperature, load, memory, disk and internet with a simple verdict (good, attention or bad) and advice on what to do.

![Cards on the wallpaper](screens/en/wallpaper.png)

![Status](screens/en/status.png)

## Features

- **One main advice.** Out of everything the app sees, it picks the one thing worth doing first, says why it thinks so and how sure it is. It remembers what is normal for your PC and notices when it changes. After “I did it” it compares before and after.
- **Cards on your wallpaper.** Two views. Mini: one small panel where only a row with a problem is colored, with the reason next to it. Detailed, the default: large cards with charts. Choose which cards to show, their place, size and color. The color can follow your wallpaper.
- **In-game overlay.** Three sets: Gaming with frames per second, frame time, temperature and load; Minimal with frames per second and frame time; Custom, where you choose the readings, their order, look, place and size. You can also turn on lows, ping to the game server, video memory, full latency and a stutter graph. It appears by itself when a game is full screen.
- **Hotkeys that work in games.** Set your own key for nine commands: the overlay, the cards, the checkup and more. Any of them can be changed or cleared.
- **Helper.** Ask in your own words, like “game is slow” or “no sound”. It finds the answer, shows what the sensors see right now and gives you a button to the right place. 38 answers, no internet needed.
- **PC checkup.** 12 checks: temperature, disk space and health, memory speed, screen refresh rate, drivers, Windows support, sudden shutdowns, hardware errors, protection and more.
- **What to buy.** What your PC lacks: what to buy now, what to upgrade for more speed, what to fix for free and which parts fit. The app names no models or prices.
- **Drivers.** Which ones are missing and where to get them, what is installed now and, at the press of a button, what newer ones Windows offers. The app installs nothing itself.
- **Care.** Temporary file cleanup that shows free space now and after, startup switches with a hint on what can be turned off, power plans.
- **What uses the PC.** Which programs take the processor, memory and graphics card right now.
- **History.** Temperature and memory for an hour, a day and a week.
- **Why it lagged.** After a game: whether there were stutters, the likely reason and what to change. Choose what matters more, smoother, quieter or prettier, and the advice follows. The result can be saved as a picture for friends.
- **Headroom before overheating.** See how many degrees the processor and graphics card have left.
- **Hints.** Hover over a reading and the bottom of the window explains it in plain words.
- **One-click report.** All checks and the parts list as text, handy to send to a friend or a technician.
- **One-click updates.** Once a day the app checks whether a new version is out and shows an Update button. Nothing installs without your click.
- **Internet speed test.** One button: download, upload, whether it is enough for games, video, streams and downloads, and your past results.
- **Six languages.** English, Spanish, Portuguese, German, French and Russian. The language comes from Windows, and you can change it on the App page.

![Overlay](screens/en/overlay.png)
![Checkup](screens/en/check.png)
![Why it lagged](screens/en/games.png)
![What to buy](screens/en/advice.png)
![History](screens/en/history.png)

Some data in the screenshots is sample data.

## Install

1. Download the latest [`Nekipi-Setup.exe`](https://github.com/equudz-beep/nekipi/releases/latest/download/Nekipi-Setup.exe).
2. Run it and press Install.
3. The processor temperature is read by the [PawnIO](https://pawnio.eu/) driver. It is included in the installer and is installed with the app unless you turn off "Processor temperature sensor".

Requires 64-bit Windows 10 or 11. The app is not signed yet, so Windows may show a SmartScreen warning.

So far it has been tested on one PC with an AMD processor and graphics card. If you have Intel or NVIDIA, please tell us in Issues whether everything shows correctly.

## What the app changes on your PC

- It deletes and changes nothing by itself, only when you press a button.
- Cleanup takes only temporary files older than three days and error reports. The Recycle Bin is off by default.
- Startup items are turned off the same way Task Manager does it, and can be turned back on.
- The overlay is a separate window on top of the game. Nothing is injected into the game, and the app does not read its memory or files. Frames are counted from events that Windows itself reports. The overlay is not visible in exclusive full screen: choose Borderless in the game.
- Temperatures, game reports, speed results and advice are kept in files on your PC, and the files are not sent anywhere.
- Administrator rights are needed for the processor sensor and the frame counter.
- The app only goes online to ping 8.8.8.8 or 77.88.8.8, and the server of your game while the overlay shows game ping. Once a day it asks GitHub for the latest version number, you can turn this off in settings. The speed test runs only when you press its button: it uses Selectel, OVH and Cloudflare servers and up to 450 MB of traffic. Newer drivers are searched for by Windows Update itself, also only when you press a button. Data about your PC is sent only if you agree. Report a problem only opens a filled-in GitHub page in your browser, and you decide whether to submit it.
- If you agree, a short summary goes to the author once a day: NEKIPI and Windows version, language, processor and graphics card models, memory size, laptop or desktop, screen, whether the temperature is readable, whether there was overheating or low memory or disk space, which NEKIPI tabs and buttons you open and which helper answers helped. A random number is used instead of a name. Your name, email, files, game and app titles and helper questions are never sent. Summaries are kept in the author’s Cloudflare database, and the receiver does not store network addresses. Turn it off in App → Settings and everything already sent is deleted.

## Build

You need Windows and Visual Studio or Build Tools with the C# compiler.

```powershell
powershell -ExecutionPolicy Bypass -File src\build.ps1
```

The code comments and the text ids are in Russian. All translations are in `src/lang.txt`, one line per text.

## Licenses

Terms of the app and of the authors of the parts inside it: `src/Лицензии.txt`.

## Feedback

Found a bug or have an idea? In the app open Checkup, Helper and press Report a problem: it shows the text first, then opens a ready issue here. You can also open an issue by hand.

Native speakers have not reviewed the translations yet. If something sounds wrong, fix the line in `src/lang.txt` or open an issue.

## License

[GPL 3.0](LICENSE). The app is free to use, and you can read and change the code. If you distribute a modified version, you must publish its code too. Provided as is, without warranty.
