using System;
using System.Drawing;
using System.IO;

internal static class Tests
{
    static void Check(bool ok, string label)
    {
        if (!ok) throw new Exception(label);
        Console.WriteLine("Passed " + label);
    }

    static int Main(string[] args)
    {
        string temp = Path.GetTempFileName();
        try
        {
            string defaults = File.ReadAllText(args[0]);
            Check(defaults.Contains("AppControlledScreenMode = false") &&
                defaults.Contains("FullScreenMode = false") && defaults.Contains("FullscreenAttributes = fake"),
                "exclusive fullscreen disabled");
            Check(DisplaySettings.Ratio(new Size(2100,900)) == "21:9","ultrawide ratio");
            Check(DisplaySettings.Ratio(new Size(1920,1200)) == "16:10","16:10 ratio");
            Size fit = DisplaySettings.Fit(new Size(2540,1335),new Size(16,9));
            Check(fit.Width <= 2540 && fit.Height <= 1335 && fit.Width*9 == fit.Height*16,"window fit");
            Size custom = new Size(1700,1000);
            foreach (string newline in new [] { "\n", "\r\n" })
            {
                string current = defaults.Replace("\r\n","\n").Replace("\n",newline);
                foreach (WindowMode mode in new [] {WindowMode.Windowed, WindowMode.Maximized,
                    WindowMode.Borderless, WindowMode.Windowed})
                {
                    Size target = mode == WindowMode.Windowed ? custom :
                        mode == WindowMode.Maximized ? new Size(2560,1351) : new Size(2560,1440);
                    current = DisplaySettings.Configure(current,mode,custom,target);
                    Check(DisplaySettings.ReadSize(current) == custom && DisplaySettings.ReadMode(current) == mode &&
                        DisplaySettings.RenderSize(current) == target &&
                        current.Contains("ExtraEnumeratedResolutions = " + DisplaySettings.Pixels(target)) &&
                        current.Contains("borderless, fullscreensize") == (mode == WindowMode.Borderless) &&
                        DisplaySettings.Configure(current,mode,custom,target) == current, "round trip " + mode);
                }
            }
            string changed = DisplaySettings.Configure(defaults,WindowMode.Windowed,custom,custom);
            File.WriteAllText(temp,defaults);
            DisplaySettings.Save(temp,defaults,changed);
            bool rejected = false;
            try { DisplaySettings.Save(temp,defaults,defaults); } catch (IOException) { rejected = true; }
            Check(rejected && File.ReadAllText(temp) == changed,"save and preserve concurrent edits");
            return 0;
        }
        catch (Exception e) { Console.Error.WriteLine(e.Message); return 1; }
        finally { File.Delete(temp); }
    }
}
