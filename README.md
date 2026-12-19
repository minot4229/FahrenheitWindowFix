# Fahrenheit Window Fix

Play [Fahrenheit: Indigo Prophecy Remastered](https://store.steampowered.com/app/312840/) in a custom window, maximize it above the taskbar, or fill the screen without switching display modes. This unofficial Windows mod also fixes a widescreen bug that pulls the mouse to the left or right edge of the desktop.

**[Download FahrenheitWindowFix-v1.0.1.zip](https://github.com/minot4229/FahrenheitWindowFix/releases/download/v1.0.1/FahrenheitWindowFix-v1.0.1.zip)** · [Latest release](https://github.com/minot4229/FahrenheitWindowFix/releases/latest)

**Upgrading from v1.0.0** — Close the game, launcher and display panel, then run the new **Install.cmd**. The installer recognizes the v1.0.0 mouse fix and updates it in place, keeping your display settings. Use **Uninstall.cmd from v1.0.1** for future removal. Display-only installations lack the mouse patch and require a separate uninstall before a fresh install.

## Install

You need the Windows Steam edition (app 312840), Windows PowerShell 5.1, and write access to the game folder.

1. Close the game, the Aspyr launcher, and any open display panel. Extract the release ZIP outside the game folder.
2. Double-click **Install.cmd**. Keep the extracted folder for uninstalling later.
3. In Steam, right-click the game and choose **Manage → Browse local files**. This opens the `Kelvin` folder.
4. Open **Fahrenheit Display.exe**, choose a mode, and select **Save and play**. If the Aspyr launcher appears, keep it in windowed mode and choose **Play**.

The installer downloads [Dege's dgVoodoo2 v2.87.8](https://github.com/dege-diosg/dgVoodoo2/releases/tag/v2.87.8) and verifies the SHA-256 hashes of the archive and its 32-bit Direct3D 9 library. The release contains no game files. The installer leaves your saves and Windows display settings alone.

For a fresh install, the installer stops if `Kelvin` already contains `D3D9.dll`, `dgVoodoo.conf`, or `Fahrenheit Display.exe`. Uninstall the previous mod or back up and move the conflicting files before trying again.

## Choose a display mode

| Mode | What you get |
| --- | --- |
| **Windowed** | Enter a width and height in pixels. Pick a ratio to link them or choose **Free** to edit them independently. **Fit window** keeps the window on screen. |
| **Maximized** | Render at the size available inside a maximized window, keeping the title bar and taskbar accessible. |
| **Borderless** | Render at the desktop resolution and fill the monitor without a frame or exclusive fullscreen. |

**Changes take effect on the next launch.** Exit the game, open **Fahrenheit Display.exe** and choose **Save and play**. Starting directly from Steam skips the window frame adjustments. To launch with the saved settings, create a Windows shortcut to **Fahrenheit Display.exe** and append a space and `--play` after the closing quote in its **Target** field.

Windowed sizes start at **640 × 480** and must fit your available desktop space. Switch back to **Windowed** to edit your saved dimensions and aspect ratio. Each launch offers the game just one resolution to prevent it from falling back to another size. The game may still draw cinematic bars.

## Mouse and controller

The installer checks `FahrenheitSub.exe` before changing two bytes to skip a Direct3D cursor repositioning call. This preserves the game's widescreen calculation for deciding which control is under the pointer. Version 1.0.0 bypassed that calculation and could select the wrong letter in **New Login**. The correction applies only to the tested Steam build. The original executable has this SHA-256 hash.

```text
5d239e0e65a5af4f7b6c51c94f4d4b3c14230b49da70bc47018770e66bfd1bb6
```

If the installer reports an unrecognized executable, run `.\Install.cmd -SkipMouseFix` in Windows PowerShell from the extracted folder for the display features alone. If the mouse drifts, try a **4:3** window such as **1024 × 768**. A Steam update or file verification can replace the patched executable.

**DualSense and DualSense Edge** are optional. For Xbox-compatible controls, open the game's **Properties → Controller** in Steam and enable **Steam Input** for this game. Open **Controller Layout**, choose the **Gamepad** template, and apply the layout. Restart the game. Prompts may show Xbox buttons, with × as A, ○ as B, □ as X, and △ as Y. The installer never edits your Steam controller profiles. See [Valve's layout guide](https://store.steampowered.com/news/group/45479024/view/508485755865138098) and [Aspyr's supported gamepads](https://support.aspyr.com/hc/en-us/articles/5870787743117-Fahrenheit-Indigo-Prophecy-Remastered-FAQ).

## Uninstall

Keep `FahrenheitWindowFix.backup` in the game folder. **Uninstall.cmd** needs its installation record and original files. Close the game, launcher, and display panel, then run **Uninstall.cmd** from the latest installed release.

The uninstaller restores files that still match the installed versions. If Steam updated the executable or you edited the game configuration, it keeps the changed file and saves the original beside it as a `.bak`. It preserves customized display settings under a new name. Check any warnings for modified mod files left in place. If you enabled Steam Input manually, you can return the game's controller override to **Use default settings** in Steam.

## Custom installation and source build

For a custom Steam library, pass the path to the game's `Kelvin` folder with `-GameDir`. To install offline, pass the path to the official dgVoodoo2 v2.87.8 ZIP with `-DgVoodooZip`. Both `Install.cmd` and `Uninstall.cmd` can forward `-GameDir` and `-NonInteractive` to the PowerShell scripts.

To build from source, open Windows PowerShell 5.1 in the repository root. The build uses the .NET Framework C# compiler. Run the first command for the panel alone or the second for a release ZIP and SHA-256 checksum in `dist`.

```powershell
.\Build.ps1
.\Build.ps1 -Package
```

## Test coverage

Run `.\Test.ps1` in a source checkout to check resolution selection, ratio handling, mode changes and saving settings. These checks run without a game installation.

On a 2560 × 1440 desktop at 125% scaling, the game ran at **1920 × 1080 Windowed**, **2560 × 1351 Maximized** and **2560 × 1440 Borderless**. The maximized size depends on the taskbar, title bar and display scaling.

To check pointer alignment, open **New Login** and click the centers of **A F K P V W 5 0**. The field should read `AFKPVW50`. This sequence spans all four rows and both ends of the keyboard. Use **Clear** to remove the test text before leaving the panel.

Version 1.0.0 entered `CFJQUY49` in the maximized test. Version 1.0.1 returned the intended sequence in all three modes. Steam loaded the PlayStation gamepad template, but physical controller buttons were not tested. Testing did not cover a full playthrough or other game editions.

Fahrenheit Window Fix is an independent community project. Quantic Dream and Aspyr created the game and remaster. Dege maintains the separate [dgVoodoo2 project](https://github.com/dege-diosg/dgVoodoo2).
