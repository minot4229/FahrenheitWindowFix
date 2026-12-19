# Fahrenheit Window Fix v1.0.1

**[Download FahrenheitWindowFix-v1.0.1.zip](https://github.com/minot4229/FahrenheitWindowFix/releases/download/v1.0.1/FahrenheitWindowFix-v1.0.1.zip)** · [Latest release](https://github.com/minot4229/FahrenheitWindowFix/releases/latest)

Version 1.0.1 fixes misplaced clicks on the **New Login** keyboard in [Fahrenheit: Indigo Prophecy Remastered](https://store.steampowered.com/app/312840/). The first version stopped horizontal drift but could select a neighboring key. The correction keeps the game's widescreen mouse calculation and prevents the game from moving the Windows cursor each frame.

**Already using the v1.0.0 mouse fix?** Close the game, launcher and display panel. Extract the new ZIP and run **Install.cmd** once. The update keeps your original backup and display settings. Use the **new Uninstall.cmd** for removal. If you installed only the display features, uninstall that version before reinstalling.

- **Windowed** lets you set a custom width, height and aspect ratio. Your size is saved when you switch modes.
- **Maximized** uses the available work area and keeps the title bar and taskbar.
- **Borderless** fills the monitor at desktop resolution without exclusive fullscreen.

## Install and play

1. Close the game and launcher. Extract the release ZIP outside the game folder and run **Install.cmd**.
2. In Steam, right-click Fahrenheit and choose **Manage → Browse local files**. Open **Fahrenheit Display.exe**.
3. Choose a mode and select **Save and play**. If the Aspyr launcher appears, leave it in windowed mode and choose **Play**.

Exit the game before changing modes or sizes. Launch through the panel each time, or add `--play` to a shortcut to the panel. Direct Steam launches skip the frame adjustments. The panel offers the game one resolution per launch to prevent fallback.

The installer uses Windows PowerShell 5.1 and verifies its [dgVoodoo2 v2.87.8](https://github.com/dege-diosg/dgVoodoo2/releases/tag/v2.87.8) download with SHA-256. The mouse correction requires a recognized Steam executable. For display features alone, run `.\Install.cmd -SkipMouseFix` from the extracted folder in PowerShell.

## Tested on a 2560 × 1440 desktop

Clicking the same eight keys on **New Login** entered `AFKPVW50` correctly at 1920 × 1080 Windowed, 2560 × 1351 Maximized and 2560 × 1440 Borderless. Version 1.0.0 entered `CFJQUY49` in the maximized test. No profile was submitted.

For DualSense controllers, enable Steam Input and apply the Gamepad layout in Steam. Physical controller buttons were not tested.

## Roll back

Keep `FahrenheitWindowFix.backup` in the game folder. Close the game, launcher and panel, then run **Uninstall.cmd** from the extracted release. Newer game files and manual edits are preserved. Check any warnings for files left in place. See the [README](https://github.com/minot4229/FahrenheitWindowFix#readme) for details.
