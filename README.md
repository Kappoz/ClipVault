# ClipVault 0.1.5 Alpha

A local-first Windows desktop utility built with **C# and WPF**. ClipVault does not use accounts, cloud services, analytics, or network connections.

## Features in 0.1

### Clipboard
- Automatically saves copied text while monitoring is enabled.
- Search clipboard history.
- Double-click or use **Copy selected** to copy an entry again.
- Pin/unpin entries and delete individual entries.
- Clear all clipboard history.
- Keeps up to 250 recent entries.
- <img width="937" height="643" alt="image" src="https://github.com/user-attachments/assets/b56d7a8a-f4be-4765-b7a3-d4e8d948c391" />


### Sticky Notes
- Create independent desktop notes.
- Notes save automatically as you type.
- Drag notes around and their positions are remembered.
- Choose from six note colors.
- Notes stay on top of other windows until hidden.
- Hide and show all notes with a global shortcut.
- Double-click a note in the Notes page to show it.
<img width="939" height="640" alt="image" src="https://github.com/user-attachments/assets/2dc58a47-9e96-4a6e-9fda-291047f1e243" />


### Color Picker
- Sample a pixel anywhere on the screen.
- View and copy HEX and RGB values.
- Save favorite colors locally; double-click a saved color to copy its HEX value.
<img width="937" height="640" alt="image" src="https://github.com/user-attachments/assets/1bc8a39e-fddb-4c23-a0cc-a7227e6bccd2" />


### General
- Customizable global shortcuts.
- Optional Windows sign-in startup.
- System tray menu and minimize-to-tray behavior.
- Remembers the main window position.
- Local JSON storage in `%LOCALAPPDATA%\Kappoz\ClipVault`.
- Custom ClipVault application icon for the executable and taskbar.
<img width="939" height="638" alt="image" src="https://github.com/user-attachments/assets/7bedbaaf-8143-4bc6-9c9f-fc4a27d228e5" />


## Default shortcuts

| Action | Shortcut |
|---|---|
| Show/hide ClipVault | `Ctrl+Shift+Space` |
| Show/hide sticky notes | `Ctrl+Shift+N` |
| Color picker | `Ctrl+Shift+C` |
| Open clipboard history | `Ctrl+Shift+V` |

Shortcuts can be changed in Settings. Every action must have a different shortcut. A shortcut may still fail if Windows or another application already uses it.

## Build and run

### Visual Studio
1. Install **Visual Studio 2022** with the **.NET desktop development** workload.
2. Open `ClipVault.csproj`.
3. Select **Release** and build the project.
4. Run the generated `ClipVault.exe` from `bin\Release\net8.0-windows\`.

### Build a standalone Windows x64 app
1. Install the **.NET 8 SDK**.
2. Double-click `Build.bat`.
3. The script publishes a self-contained executable and offers to launch it when finished.
4. The `Build` folder opens automatically when publishing finishes. Your app is `Build\ClipVault.exe`.

You can also run `Publish-Windows-x64.ps1` from PowerShell if you prefer.

The self-contained publish includes the .NET runtime, so users do not need to install .NET separately. The `Build` folder is beside `Build.bat`, making the finished executable easy to find.

## Privacy notes

- Data stays in the local AppData folder. There is no upload or sync feature.
- Clipboard monitoring stores copied **text**. Pause monitoring in Settings before copying sensitive information.
- The alpha does not yet include per-application exclusions or encryption. Do not treat the clipboard database as a secure password vault.
- Startup is opt-in and controlled by the checkbox in Settings.

## Known alpha limitations

- The color picker uses a click-to-sample flow and does not yet include a magnifier or eyedropper cursor.
- Global shortcuts may conflict with shortcuts registered by Windows or other applications.
- Windows is required. This is a WPF desktop application and will not run on macOS or Linux.

© Kappoz 2026
