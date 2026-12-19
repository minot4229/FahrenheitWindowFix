// See Build.ps1. The panel reads and writes only its game-local configuration.
using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;

internal static class DisplaySettings
{
    internal const string Modes = "ExtraEnumeratedResolutions";
    internal const string Marker = "; Fahrenheit display settings";
    internal static readonly string Folder = AppDomain.CurrentDomain.BaseDirectory;
    internal static readonly string Config = Path.Combine(Folder, "dgVoodoo.conf");
    internal static readonly string Game = Path.Combine(Folder, "FahrenheitSub.exe");
    internal static readonly string[] Ratios = { "Free", "16:9", "16:10", "4:3", "21:9", "3:2", "5:4", "Lock current" };
    internal static string Pixels(Size size) { return size.Width + "x" + size.Height; }
    internal static string Caption(Size size) { return size.Width + "  ×  " + size.Height; }
    internal static Size Reduce(Size size)
    {
        int a = size.Width, b = size.Height;
        while (b > 0) { int r = a % b; a = b; b = r; }
        return new Size(size.Width / a, size.Height / a);
    }
    internal static Size Pair(string text)
    {
        string[] parts = text.Split(':', 'x');
        return new Size(int.Parse(parts[0]), int.Parse(parts[1]));
    }
    internal static string Ratio(Size size)
    {
        Size r = Reduce(size);
        if (r.Width == 7 && r.Height == 3) return "21:9";
        return r.Width == 8 && r.Height == 5 ? "16:10" : r.Width + ":" + r.Height;
    }
    internal static Size Fit(Size bounds, Size ratio)
    {
        double scale = Math.Min((double)bounds.Width / ratio.Width, (double)bounds.Height / ratio.Height);
        if (scale >= 2 && Math.Max(ratio.Width, ratio.Height) < 100)
            scale = Math.Floor(scale / 2) * 2;
        return new Size((int)Math.Round(ratio.Width * scale), (int)Math.Round(ratio.Height * scale));
    }
    static readonly Regex ModesLine = new Regex(@"(?m)^ExtraEnumeratedResolutions[ \t]*=[ \t]*([^\r\n]+)");
    static readonly Regex SavedSize = new Regex(@"(?m)^; WindowSize = (\d+x\d+)\r?$");
    internal static Size RenderSize(string text)
    {
        if (!text.StartsWith(Marker, StringComparison.Ordinal) || ModesLine.Matches(text).Count != 1)
            throw new InvalidDataException("The local configuration has changed. No settings were overwritten.");
        string[] entries = ModesLine.Match(text).Groups[1].Value.Split(',');
        Size size = Pair(entries[entries.Length - 1].Trim());
        if (size.Width < 1 || size.Height < 1) throw new InvalidDataException("Invalid display size.");
        return size;
    }
    internal static Size ReadSize(string config)
    {
        Size target = RenderSize(config);
        Match match = SavedSize.Match(config);
        Size custom = match.Success ? Pair(match.Groups[1].Value) : target;
        return custom.Width >= 640 && custom.Height >= 480 ? custom : new Size(640,480);
    }
    internal static string ChangeSize(string original, Size target)
    {
        RenderSize(original);
        // Additional 16:9 presets can silently override a custom ratio at startup.
        return ModesLine.Replace(original, Modes + " = " + Pixels(target));
    }
    static readonly Regex ModeLine = new Regex(@"(?m)^; WindowMode = ([a-zA-Z]+)\r?$");
    internal static WindowMode ReadMode(string config)
    {
        WindowMode mode;
        return Enum.TryParse(ModeLine.Match(config).Groups[1].Value,out mode) ? mode : WindowMode.Windowed;
    }
    internal static string ChangeMode(string config, WindowMode mode)
    {
        string line = "; WindowMode = " + mode;
        if (!ModeLine.IsMatch(config)) return config.Insert(Marker.Length,Environment.NewLine + line);
        return ModeLine.Replace(config,m => line + (m.Value.EndsWith("\r") ? "\r" : ""));
    }
    internal static string Configure(string config, WindowMode mode, Size window, Size target)
    {
        config = ChangeMode(ChangeSize(config,target),mode);
        string line = "; WindowSize = " + Pixels(window);
        config = SavedSize.IsMatch(config)
            ? SavedSize.Replace(config,m => line + (m.Value.EndsWith("\r") ? "\r" : ""))
            : config.Insert(Marker.Length,Environment.NewLine + line);
        string attrs = "WindowedAttributes =" + (mode == WindowMode.Borderless ? " borderless, fullscreensize" : "");
        return Regex.Replace(config,@"(?m)^WindowedAttributes[ \t]*=[^\r\n]*",attrs);
    }
    internal static void Save(string path, string original, string updated)
    {
        if (File.ReadAllText(path) != original)
            throw new IOException("Settings changed outside this window. Reopen the tool to reload them.");
        if (original == updated) return;
        string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllText(temp, updated, new UTF8Encoding(false));
            File.Replace(temp, path, null);
        }
        finally { if (File.Exists(temp)) File.Delete(temp); }
    }
}

internal sealed class DisplayPanel : Form
{
    [DllImport("user32.dll")] static extern bool SetProcessDPIAware();
    readonly Color ink = Color.FromArgb(22,41,63), teal = Color.FromArgb(0,105,103);
    readonly Color muted = Color.FromArgb(73,93,114);
    readonly Size desktop, limit, maximized;
    readonly TextBox widthBox, heightBox;
    readonly ComboBox ratioBox;
    readonly Label status, summary;
    readonly Panel preview;
    readonly Button save, play;
    readonly Button[] modes = new Button[3];
    readonly Button[] sizes = new Button[4];
    readonly Label modeHint;
    WindowMode mode;
    readonly Timer timer = new Timer();
    readonly float scale;
    string original;
    bool editing;
    Size locked, selected, custom;
    DateTime waitUntil;

    int Px(int n) { return (int)Math.Round(n * scale); }
    T Place<T>(T control, int x, int y, int w, int h) where T : Control
    {
        control.SetBounds(Px(x),Px(y),Px(w),Px(h));
        Controls.Add(control);
        return control;
    }
    Label Caption(string text, int x, int y, int w, int h, float pt, bool bold)
    {
        return Place(new Label { Text = text, Font = new Font("Segoe UI",pt,bold ? FontStyle.Bold : FontStyle.Regular),
            ForeColor = bold ? ink : muted, TextAlign = ContentAlignment.MiddleLeft },x,y,w,h);
    }
    Button ActionButton(string label, int x, int y, int w, int h, bool primary, EventHandler evt)
    {
        var b = Place(new Button { Text = label, FlatStyle = FlatStyle.Flat,
            ForeColor = primary ? Color.White : ink, BackColor = primary ? teal : Color.White,
            Cursor = Cursors.Hand, UseVisualStyleBackColor = false },x,y,w,h);
        b.FlatAppearance.BorderColor = primary ? teal : Color.FromArgb(195,207,218);
        b.Click += evt;
        return b;
    }
    internal DisplayPanel(string config)
    {
        original = config;
        AutoScaleMode = AutoScaleMode.None;
        using (var graphics = CreateGraphics()) scale = graphics.DpiX / 96f;
        desktop = Screen.PrimaryScreen.Bounds.Size;
        Size work = Screen.PrimaryScreen.WorkingArea.Size;
        maximized = new Size(work.Width,work.Height - SystemInformation.CaptionHeight);
        limit = new Size(Math.Max(640,work.Width - Px(16)), Math.Max(480,work.Height - Px(36)));
        Font = new Font("Segoe UI",10f);
        Text = "Fahrenheit  |  Display settings";
        StartPosition = FormStartPosition.CenterScreen;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        BackColor = Color.FromArgb(245,248,250);
        ForeColor = ink;
        AutoScroll = true;
        ClientSize = new Size(Math.Min(work.Width-Px(20), Px(488) + (work.Height < Px(536) ? SystemInformation.VerticalScrollBarWidth : 0)),
            Math.Min(work.Height-Px(44),Px(492)));
        AutoScrollMinSize = new Size(Px(488),Px(492));
        if (File.Exists(DisplaySettings.Game)) Icon = Icon.ExtractAssociatedIcon(DisplaySettings.Game);
        Caption("Fahrenheit",24,16,274,35,17,true);
        summary = Caption("",24,53,284,26,11,true);
        Caption("Desktop   " + DisplaySettings.Caption(desktop),24,80,280,23,9,false);
        preview = Place(new Panel { BackColor = ink },322,22,142,80);
        preview.Paint += PaintPreview;
        Caption("Width (px)",24,124,117,25,9,true);
        Caption("Height (px)",166,124,118,25,9,true);
        Caption("Aspect ratio",304,124,160,25,9,true);
        widthBox = Place(new TextBox { MaxLength = 5, Font = new Font("Segoe UI",12) },24,151,118,32);
        heightBox = Place(new TextBox { MaxLength = 5, Font = new Font("Segoe UI",12) },166,151,118,32);
        ratioBox = Place(new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList,
            Font = new Font("Segoe UI",11.5f) },304,151,160,32);
        ratioBox.Items.AddRange(DisplaySettings.Ratios);
        widthBox.TextChanged += delegate { Edit(true); };
        heightBox.TextChanged += delegate { Edit(false); };
        ratioBox.SelectedIndexChanged += delegate { SelectRatio(); };
        sizes[0] = ActionButton("1280 × 720",24,201,103,34,false,delegate { SetSize(new Size(1280,720)); });
        sizes[1] = ActionButton("1600 × 900",135,201,103,34,false,delegate { SetSize(new Size(1600,900)); });
        sizes[2] = ActionButton("1920 × 1080",246,201,108,34,false,delegate { SetSize(new Size(1920,1080)); });
        sizes[3] = ActionButton("Fit window",362,201,102,34,false,delegate {
            Size r = locked.IsEmpty ? (selected.IsEmpty ? desktop : selected) : locked;
            SetSize(DisplaySettings.Fit(limit, DisplaySettings.Reduce(r)));
        });
        status = Caption("",24,248,440,48,9.5f,false);
        Caption("Start through this panel after changing size or mode.",24,298,444,27,9,false);
        save = ActionButton("Save",172,343,98,38,false,delegate { Apply(false); });
        play = ActionButton("Save and play",280,343,184,38,true,delegate { Apply(true); });
        ActionButton("Close",24,343,92,38,false,delegate { Close(); });
        foreach (Control c in Controls) if (c.Top >= Px(120)) c.Top += Px(88);
        for (int i = 0; i < modes.Length; i++)
        {
            WindowMode choice = (WindowMode)i;
            modes[i] = ActionButton(choice.ToString(),24+149*i,120,142,36,false,delegate { ChooseMode(choice); });
        }
        modeHint = Caption("",24,159,440,42,9,false);
        timer.Interval = 400;
        timer.Tick += delegate { CenterWhenReady(); };
        FormClosed += delegate { timer.Dispose(); };
        Size initial = DisplaySettings.ReadSize(config);
        if (initial.Width > limit.Width || initial.Height > limit.Height)
            initial = DisplaySettings.Fit(limit,DisplaySettings.Reduce(initial));
        custom = initial.Width < 640 || initial.Height < 480 ? new Size(640,480) : initial;
        ChooseMode(DisplaySettings.ReadMode(config));
        if (WindowModes.IsRunning()) play.Text = "Save and close";
    }
    void ChooseMode(WindowMode choice)
    {
        if (mode == WindowMode.Windowed && save.Enabled && !selected.IsEmpty) custom = selected;
        mode = choice;
        for (int i=0;i<modes.Length;i++)
        {
            bool active = i == (int)mode;
            modes[i].BackColor = active ? ink : Color.White;
            modes[i].ForeColor = active ? Color.White : ink;
        }
        modeHint.Text = mode == WindowMode.Windowed ? "Choose a custom window size. The game will open centered on your desktop."
            : mode == WindowMode.Maximized ? "Use the available desktop area with the title bar and taskbar visible."
            : "Fill the monitor without a frame or a display mode switch.";
        widthBox.Enabled = heightBox.Enabled = ratioBox.Enabled = mode == WindowMode.Windowed;
        foreach (Button b in sizes) b.Enabled = mode == WindowMode.Windowed;
        SetSize(mode == WindowMode.Windowed ? custom : mode == WindowMode.Maximized ? maximized : desktop);
        preview.Invalidate();
    }
    void PaintPreview(object sender, PaintEventArgs e)
    {
        if (selected.IsEmpty) return;
        Size box = preview.ClientSize;
        double f = Math.Min((box.Width - Px(6)) / (double)desktop.Width,(box.Height - Px(6)) / (double)desktop.Height);
        int w = Math.Min(box.Width, Math.Max(1,(int)(selected.Width*f)));
        int h = Math.Min(box.Height, Math.Max(1,(int)(selected.Height*f)));
        if (mode != WindowMode.Windowed) { w=box.Width; h=box.Height; }
        if (mode == WindowMode.Maximized) h -= Px(9);
        using (Brush brush = new SolidBrush(Color.FromArgb(97,214,196)))
            e.Graphics.FillRectangle(brush,(box.Width-w)/2,mode == WindowMode.Maximized ? 0 : (box.Height-h)/2,w,h);
        if (mode == WindowMode.Maximized)
            e.Graphics.FillRectangle(Brushes.WhiteSmoke,0,0,w,Px(6));
    }
    internal void SetSize(Size s)
    {
        editing = true;
        widthBox.Text = s.Width.ToString();
        heightBox.Text = s.Height.ToString();
        int index = ratioBox.Items.IndexOf(DisplaySettings.Ratio(s));
        ratioBox.SelectedIndex = index >= 0 ? index : 0;
        editing = false;
        SelectRatio();
    }
    void SelectRatio()
    {
        if (editing) return;
        if (ratioBox.SelectedIndex == 0) locked = Size.Empty;
        else if (ratioBox.SelectedIndex == 7)
        {
            if (selected.IsEmpty) { ratioBox.SelectedIndex = 0; return; }
            locked = DisplaySettings.Reduce(selected);
        }
        else locked = DisplaySettings.Pair(ratioBox.Text);
        Edit(true);
    }
    void Edit(bool byWidth)
    {
        if (editing) return;
        int w, h;
        int.TryParse(widthBox.Text,out w);
        int.TryParse(heightBox.Text,out h);
        if (!locked.IsEmpty)
        {
            editing = true;
            if (byWidth && w > 0)
                heightBox.Text = (h = (int)Math.Round(w * (double)locked.Height / locked.Width)).ToString();
            if (!byWidth && h > 0)
                widthBox.Text = (w = (int)Math.Round(h * (double)locked.Width / locked.Height)).ToString();
            editing = false;
        }
        selected = w > 0 && h > 0 ? new Size(w,h) : Size.Empty;
        preview.Invalidate();
        summary.Text = selected.IsEmpty ? "Enter a window size" : DisplaySettings.Caption(selected)
            + "    /    " + DisplaySettings.Ratio(locked.IsEmpty ? selected : locked);
        bool valid = w >= 640 && h >= 480 && (mode != WindowMode.Windowed || (w <= limit.Width && h <= limit.Height));
        save.Enabled = play.Enabled = valid && !timer.Enabled;
        status.ForeColor = valid ? muted : Color.Firebrick;
        status.Text = !valid ? "Choose a window from 640 × 480 up to " + DisplaySettings.Caption(limit) + ". Use Fit window to keep it on screen."
            : mode != WindowMode.Windowed ? "Windows sets the size automatically. Switch to Windowed to edit your saved custom size."
            : locked.IsEmpty ? "Edit both dimensions independently. Lock current keeps this shape as you resize."
            : "Change either dimension to keep the ratio. Choose Free to enter both values independently.";
    }
    void Apply(bool launch)
    {
        try
        {
            if (!save.Enabled) return;
            if (mode == WindowMode.Windowed) custom = selected;
            string changed = DisplaySettings.Configure(original,mode,custom,selected);
            DisplaySettings.Save(DisplaySettings.Config,original,changed);
            original = changed;
            status.ForeColor = teal;
            status.Text = "Saved. Choose Save and play to start with this window mode.";
            if (WindowModes.IsRunning())
            {
                status.Text = "Saved for next launch. Exit the game and use Save and play to apply the new settings.";
                if (launch) {
                    MessageBox.Show(this,status.Text,"Fahrenheit",MessageBoxButtons.OK,MessageBoxIcon.Information);
                    Close();
                }
                return;
            }
            if (!launch) return;
            if (Process.GetProcessesByName("Fahrenheit").Length == 0)
                Process.Start(new ProcessStartInfo("steam://rungameid/312840") { UseShellExecute = true });
            waitUntil = DateTime.UtcNow.AddMinutes(3);
            status.Text = "Choose Play in the launcher. Your window mode will apply as the game loads.";
            play.Enabled = save.Enabled = false;
            foreach (Control c in Controls)
                if (c is TextBox || c is ComboBox || (c is Button && c.Text != "Close")) c.Enabled=false;
            timer.Start();
        }
        catch (Exception e) { status.ForeColor = Color.Firebrick; status.Text = e.Message; }
    }
    void CenterWhenReady()
    {
        if (DateTime.UtcNow > waitUntil)
        {
            StopWaiting("Settings saved. Choose Save and play to try again.");
            return;
        }
        try { if (WindowModes.TryApply(mode,selected)) { timer.Stop(); Close(); } }
        catch (Exception e) { StopWaiting(e.Message); }
    }
    void StopWaiting(string message)
    {
        timer.Stop();
        foreach (Control c in Controls) c.Enabled = true;
        ChooseMode(mode);
        status.ForeColor = Color.Firebrick;
        status.Text = message;
    }
    [STAThread]
    static void Main(string[] args)
    {
        SetProcessDPIAware();
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        try
        {
            if (!File.Exists(DisplaySettings.Game) || !File.Exists(Path.Combine(DisplaySettings.Folder,"D3D9.dll")))
                throw new FileNotFoundException("Open this tool in Kelvin alongside FahrenheitSub.exe and dgVoodoo's D3D9.dll.");
            var panel = new DisplayPanel(File.ReadAllText(DisplaySettings.Config));
            if (args.Length == 1 && args[0] == "--play")
                panel.Shown += delegate { panel.BeginInvoke((Action)delegate { panel.Apply(true); }); };
            Application.Run(panel);
        }
        catch (Exception e) { MessageBox.Show(e.Message,"Fahrenheit display settings",MessageBoxButtons.OK,MessageBoxIcon.Warning); }
    }
}
