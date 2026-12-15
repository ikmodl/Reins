using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Win32;

namespace Reins;

static class Program
{
    static readonly Guid BestEfficiency = new("961cc777-2547-4f9d-8174-7d86181b8a7a");
    static readonly Guid Balanced = new("00000000-0000-0000-0000-000000000000");
    static readonly Guid BestPerformance = new("ded574b5-45a0-4f42-8737-46345c09c238");

    [DllImport("powrprof.dll", EntryPoint = "PowerSetActiveOverlayScheme")]
    static extern uint PowerSetActiveOverlayScheme(Guid OverlaySchemeGuid);

    [DllImport("powrprof.dll", EntryPoint = "PowerGetEffectiveOverlayScheme")]
    static extern uint PowerGetEffectiveOverlayScheme(out Guid EffectiveOverlayGuid);

    [DllImport("user32.dll", CharSet = CharSet.Auto)]
    static extern bool DestroyIcon(IntPtr handle);

    static Icon iconPerfDark = SystemIcons.Application;
    static Icon iconBalDark = SystemIcons.Application;
    static Icon iconEffDark = SystemIcons.Application;

    static Icon iconPerfLight = SystemIcons.Application;
    static Icon iconBalLight = SystemIcons.Application;
    static Icon iconEffLight = SystemIcons.Application;

    static NotifyIcon? trayIcon;
    static Guid lastKnownMode = Guid.Empty;
    static bool? lastKnownLightMode = null;

    static readonly (string Eff, string Bal, string Perf, string Exit) Labels =
        CultureInfo.CurrentUICulture.TwoLetterISOLanguageName switch
        {
            "de" => ("Beste Energieeffizienz", "Ausbalanciert", "Beste Leistung", "Beenden"),
            "es" => ("Mejor eficiencia energética", "Equilibrado", "Mejor rendimiento", "Salir"),
            "fr" => ("Meilleure efficacité énergétique", "Utilisation normale", "Meilleures performances", "Quitter"),
            "it" => ("Migliore efficienza energetica", "Bilanciato", "Massime prestazioni", "Esci"),
            "pt" => ("Melhor eficiência de energia", "Equilibrado", "Melhor desempenho", "Sair"),
            "pl" => ("Najlepsza wydajność energetyczna", "Zrównoważony", "Najwyższa wydajność", "Zakończ"),
            "nl" => ("Beste energie-efficiëntie", "Gebalanceerd", "Beste prestaties", "Afsluiten"),
            _    => ("Best power efficiency", "Balanced", "Best performance", "Exit")
        };

    [STAThread]
    static void Main()
    {
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        ApplicationConfiguration.Initialize();

        Size traySize = SystemInformation.SmallIconSize;

        iconPerfDark = LoadEmbeddedIcon("Reins.reins.ico", traySize);
        iconBalDark = LoadEmbeddedIcon("Reins.bal.ico", traySize);
        iconEffDark = LoadEmbeddedIcon("Reins.leaf.ico", traySize);

        iconPerfLight = InvertIcon(iconPerfDark, traySize);
        iconBalLight = InvertIcon(iconBalDark, traySize);
        iconEffLight = InvertIcon(iconEffDark, traySize);

        var menu = new ContextMenuStrip();
        var itemEff = new ToolStripMenuItem(Labels.Eff, null, (s, e) => SetMode(BestEfficiency));
        var itemBal = new ToolStripMenuItem(Labels.Bal, null, (s, e) => SetMode(Balanced));
        var itemPerf = new ToolStripMenuItem(Labels.Perf, null, (s, e) => SetMode(BestPerformance));
        var itemExit = new ToolStripMenuItem(Labels.Exit, null, (s, e) => Application.Exit());

        menu.Items.AddRange(new ToolStripItem[] { itemEff, itemBal, itemPerf, new ToolStripSeparator(), itemExit });

        menu.Opening += (s, e) =>
        {
            PowerGetEffectiveOverlayScheme(out Guid current);
            itemEff.Checked = current == BestEfficiency;
            itemBal.Checked = current == Balanced;
            itemPerf.Checked = current == BestPerformance;
        };

        trayIcon = new NotifyIcon
        {
            Icon = iconPerfDark,
            Text = "Reins",
            ContextMenuStrip = menu,
            Visible = true
        };

        trayIcon.MouseClick += (s, e) =>
        {
            if (e.Button == MouseButtons.Left)
                typeof(NotifyIcon).GetMethod("ShowContextMenu", BindingFlags.Instance | BindingFlags.NonPublic)?.Invoke(trayIcon, null);
        };

        var timer = new System.Windows.Forms.Timer { Interval = 2000 };
        timer.Tick += (s, e) => UpdateTrayVisuals();
        timer.Start();

        UpdateTrayVisuals();
        Application.Run();
        trayIcon.Dispose();
    }

    static bool IsSystemLightTheme()
    {
        using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
        var val = key?.GetValue("SystemUsesLightTheme");
        return val is int intVal && intVal == 1;
    }

    static Icon LoadEmbeddedIcon(string resourceName, Size size)
    {
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(resourceName);
        return stream != null ? new Icon(stream, size) : SystemIcons.Application;
    }

    static Icon InvertIcon(Icon original, Size size)
    {
        using var bmp = new Bitmap(size.Width, size.Height, PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(bmp))
        {
            g.DrawIcon(original, new Rectangle(0, 0, size.Width, size.Height));
        }

        for (int y = 0; y < bmp.Height; y++)
        {
            for (int x = 0; x < bmp.Width; x++)
            {
                Color c = bmp.GetPixel(x, y);
                if (c.A > 0)
                {
                    bmp.SetPixel(x, y, Color.FromArgb(c.A, 255 - c.R, 255 - c.G, 255 - c.B));
                }
            }
        }

        IntPtr hIcon = bmp.GetHicon();
        Icon inverted = (Icon)Icon.FromHandle(hIcon).Clone();
        DestroyIcon(hIcon);
        return inverted;
    }

    static void SetMode(Guid mode)
    {
        PowerSetActiveOverlayScheme(mode);
        UpdateTrayVisuals();
    }

    static void UpdateTrayVisuals()
    {
        if (trayIcon == null) return;
        PowerGetEffectiveOverlayScheme(out Guid current);
        bool isLight = IsSystemLightTheme();

        if (current == lastKnownMode && isLight == lastKnownLightMode) return;
        lastKnownMode = current;
        lastKnownLightMode = isLight;

        if (current == BestPerformance)
        {
            trayIcon.Icon = isLight ? iconPerfLight : iconPerfDark;
            trayIcon.Text = $"Reins – {Labels.Perf}";
        }
        else if (current == BestEfficiency)
        {
            trayIcon.Icon = isLight ? iconEffLight : iconEffDark;
            trayIcon.Text = $"Reins – {Labels.Eff}";
        }
        else
        {
            trayIcon.Icon = isLight ? iconBalLight : iconBalDark;
            trayIcon.Text = $"Reins – {Labels.Bal}";
        }
    }
}