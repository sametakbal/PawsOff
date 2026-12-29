# PawsOff

[Türkçe](README.tr.md)

Keeps office pranksters off your Windows PC. PawsOff covers every screen, blocks the keyboard and mouse until you type your password, and photographs whoever tries to get in.

![PawsOff lock screen after a wrong password](docs/lock-screen.png)

- One C# file, no dependencies
- Builds with the compiler that ships with Windows: no SDK, no installer
- Runs without administrator rights
- Downloads, builds and other running work continue, and the PC does not go to sleep on its own
- Interface in English and Turkish

## Getting started

Requires Windows 10 or 11.

1. Download or clone this repository.
2. Double-click `build.bat`. It creates `PawsOff.exe`.
3. Run `PawsOff.exe /camera` to check that the camera works.
4. Save your work, then run `PawsOff.exe`. You choose a password on the first run, then the screen locks.

| Command | What it does |
|---|---|
| `PawsOff.exe` | Locks the computer |
| `PawsOff.exe /camera` | Takes a test photo |
| `PawsOff.exe /password` | Changes the password |

To lock with a key combination, create a desktop shortcut to `PawsOff.exe` and set a **Shortcut key** in its properties, for example Ctrl+Alt+K.

## When it takes a photo

- A wrong password is entered
- Someone presses a key or clicks and does not enter the correct password within 8 seconds
- Ctrl+Alt+Del is pressed

Photos and a log (`attempts.txt`) are saved in `Pictures\PawsOff`. Every fifth wrong password causes a 30-second wait. You can change these times in `Settings` at the top of `src/PawsOff.cs`.

## Forgot your password?

Press Ctrl+Alt+Del. Windows locks; sign in with your Windows password and PawsOff closes. Then run `PawsOff.exe /password`.

## Limits

PawsOff is a prank deterrent, not a security boundary. To protect sensitive data, use Win+L.

- No program can block Ctrl+Alt+Del. PawsOff reacts by locking Windows, so Task Manager stays behind your Windows password. This needs an account with a password or PIN, and does not work if policy disables locking.
- Someone can still sign out, restart or press the power button. They end up at the Windows sign-in screen, but unsaved work can be lost.
- Closing the lid can still put the PC to sleep, and laptops on battery may sleep too. Scripts that simulate keyboard or mouse input are blocked like everyone else.
- Antivirus software may flag PawsOff, because it is unsigned, intercepts the keyboard and uses the camera. On a work computer, ask your IT department first.

## Privacy

Photos stay on your computer; PawsOff makes no network connections. The password is stored only as a salted PBKDF2 hash in `%LOCALAPPDATA%\PawsOff`.

The lock screen says that the camera takes photos. Please keep that notice: photos of people can be personal data under laws such as the GDPR and Turkey's KVKK.

## Contributing

Issues and pull requests are welcome. Keep the code C# 5 compatible, because the compiler included with Windows supports nothing newer.

## License

[MIT](LICENSE)
