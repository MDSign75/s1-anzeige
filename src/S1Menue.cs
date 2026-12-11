// S1-Menue: Symbol in der Taskleiste (neben der Uhr) zum Umschalten der S1-Anzeige.
// Schreibt nur in s1-anzeige.ini im selben Ordner. Die Anzeige selbst liest die Datei jede Sekunde neu.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

static partial class S1Menue
{
    static string ordner, ini;
    static NotifyIcon symbol;
    static ContextMenuStrip menue;

    static readonly string[][] Designs = {
        new[] { "kacheln", "Kacheln" }, new[] { "tacho", "Tacho" }, new[] { "balken", "Balken" }, new[] { "verlauf", "Verlauf" },
        new[] { "uhr", "Großuhr" }, new[] { "analog", "Analog" }, new[] { "terminal", "Terminal" }, new[] { "nacht", "Nacht" },
        new[] { "ringe", "Ringe" }, new[] { "nadel", "Nadel" }, new[] { "saeulen", "Säulen" }, new[] { "lcd", "LCD" } };
    static readonly string[][] DesignsHoch = new string[0][];   // Designs, die es nur hochkant gibt (hier keine)
    static readonly string[][] Drehungen = {
        new[] { "0", "Hochkant" }, new[] { "180", "Hochkant, auf dem Kopf" }, new[] { "90", "Quer (90°)" }, new[] { "270", "Quer (270°)" } };
    static readonly int[] Helligkeiten = { 100, 75, 50, 25 };
    static readonly int[] NachtHelligkeiten = { 50, 30, 15 };
    static readonly string[][] NachtZeiten = { new[] { "21", "6" }, new[] { "22", "6" }, new[] { "22", "7" }, new[] { "22:30", "6:30" }, new[] { "23", "7" }, new[] { "0", "7" } };

    [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr h);

    [DllImport("user32.dll")] static extern bool SetProcessDPIAware();

    [STAThread]
    public static int Main(string[] args)
    {
        try { SetProcessDPIAware(); } catch { }
        ordner = AppDomain.CurrentDomain.BaseDirectory;
        ini = Path.Combine(ordner, "s1-anzeige.ini");
        Application.EnableVisualStyles();
        // Pruefhilfe ohne sichtbares Fenster: Bilder des Einstellungsfensters in den Programmordner schreiben
        if (args.Length > 0 && args[0].Equals("/fensterbild", StringComparison.OrdinalIgnoreCase)) { FensterBilder(); return 0; }
        bool neu;
        using (Mutex m = new Mutex(true, "Local\\S1AnzeigeMenue", out neu))
        {
            if (!neu) return 0;
            menue = new ContextMenuStrip();
            menue.Opening += delegate { Aufbauen(); };
            symbol = new NotifyIcon();
            symbol.Icon = Zeichen();
            symbol.ContextMenuStrip = menue;
            symbol.Text = Kurztext();
            // Einfacher Klick: Schnellmenue (kurz warten, ob ein Doppelklick folgt). Doppelklick: Einstellungsfenster.
            var klick = new System.Windows.Forms.Timer();
            klick.Interval = SystemInformation.DoubleClickTime;
            klick.Tick += delegate
            {
                klick.Stop();
                MethodInfo mi = typeof(NotifyIcon).GetMethod("ShowContextMenu", BindingFlags.Instance | BindingFlags.NonPublic);
                if (mi != null) mi.Invoke(symbol, null);
            };
            symbol.MouseClick += delegate(object o, MouseEventArgs e) { if (e.Button == MouseButtons.Left) klick.Start(); };
            symbol.MouseDoubleClick += delegate(object o, MouseEventArgs e) { if (e.Button == MouseButtons.Left) { klick.Stop(); FensterZeigen(); } };
            symbol.Visible = true;
            Application.Run();
            symbol.Visible = false;
            symbol.Dispose();
        }
        return 0;
    }

    // ---------- Einstellungen ----------
    static Dictionary<string, string> Lesen()
    {
        var d = new Dictionary<string, string>();
        try
        {
            if (!File.Exists(ini)) return d;
            foreach (string z in File.ReadAllLines(ini))
            {
                string t = z.Trim();
                if (t.StartsWith("#") || !t.Contains("=")) continue;
                d[t.Substring(0, t.IndexOf('=')).Trim().ToLowerInvariant()] = t.Substring(t.IndexOf('=') + 1).Trim().ToLowerInvariant();
            }
        }
        catch { }
        return d;
    }
    static string Wert(Dictionary<string, string> d, string k, string standard)
    {
        string v;
        return d.TryGetValue(k, out v) ? v : standard;
    }

    static void Setzen(params string[] paare)
    {
        try
        {
            var zeilen = File.Exists(ini) ? File.ReadAllLines(ini).ToList() : new List<string>();
            for (int p = 0; p + 1 < paare.Length; p += 2)
            {
                string k = paare[p], v = paare[p + 1];
                bool gefunden = false;
                for (int i = 0; i < zeilen.Count; i++)
                {
                    string t = zeilen[i].Trim();
                    if (t.StartsWith("#") || !t.Contains("=")) continue;
                    if (t.Substring(0, t.IndexOf('=')).Trim().Equals(k, StringComparison.OrdinalIgnoreCase)) { zeilen[i] = k + "=" + v; gefunden = true; }
                }
                if (!gefunden) zeilen.Add(k + "=" + v);
            }
            File.WriteAllLines(ini, zeilen, new UTF8Encoding(false));
            if (symbol != null) symbol.Text = Kurztext();
        }
        catch (Exception ex)
        {
            MessageBox.Show("Die Einstellung lässt sich nicht speichern:\n" + ex.Message +
                "\n\neinrichten.cmd noch einmal ausführen, dann darf das Menü die Datei ändern.", "S1-Anzeige", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    static string Kurztext()
    {
        var d = Lesen();
        string ds = Wert(d, "design", "kacheln");
        string name = ds == "wechsel" ? "Wechsel" : Designs.Where(x => x[0] == ds).Select(x => x[1]).FirstOrDefault() ?? ds;
        string t = "S1-Anzeige: " + name + ", " + Wert(d, "helligkeit", "100") + " %";
        return t.Length > 63 ? t.Substring(0, 63) : t;
    }

    // ---------- Menue ----------
    static void Aufbauen()
    {
        var d = Lesen();
        menue.Items.Clear();
        bool laeuft = Process.GetProcessesByName("S1-Anzeige").Length > 0;
        var kopf = new ToolStripMenuItem("S1-Anzeige " + (laeuft ? "läuft" : "läuft nicht"));
        kopf.Enabled = false;
        menue.Items.Add(kopf);
        var einst = new ToolStripMenuItem("Einstellungen öffnen …");
        einst.Font = new Font(einst.Font, FontStyle.Bold);
        einst.Click += delegate { FensterZeigen(); };
        menue.Items.Add(einst);
        menue.Items.Add(new ToolStripSeparator());

        string ds = Wert(d, "design", "kacheln");
        var design = new ToolStripMenuItem("Design");
        for (int i = 0; i < Designs.Length; i++)
            design.DropDownItems.Add(Punkt((i + 1) + "  " + Designs[i][1], ds == Designs[i][0], "design", Designs[i][0]));
        design.DropDownItems.Add(new ToolStripSeparator());
        design.DropDownItems.Add(Punkt("Im Wechsel", ds == "wechsel", "design", "wechsel"));
        design.DropDownItems.Add(WechselAuswahl(d));
        var wechsel = new ToolStripMenuItem("Wechsel alle");
        string wm = Wert(d, "wechselminuten", "5");
        Stufen(wechsel, "wechselminuten", wm, new[] { 1, 5, 15, 60 }, " Minuten");
        design.DropDownItems.Add(wechsel);
        menue.Items.Add(design);

        string dr = Wert(d, "drehung", "0");
        var drehung = new ToolStripMenuItem("Ausrichtung");
        foreach (string[] x in Drehungen) drehung.DropDownItems.Add(Punkt(x[1], dr == x[0], "drehung", x[0]));
        menue.Items.Add(drehung);

        string he = Wert(d, "helligkeit", "100");
        var hell = new ToolStripMenuItem("Helligkeit");
        Stufen(hell, "helligkeit", he, Helligkeiten, " %");
        menue.Items.Add(hell);

        string nm = Wert(d, "nachtmodus", "aus"), nv = Wert(d, "nachtvon", "22"), nb = Wert(d, "nachtbis", "7"), nh = Wert(d, "nachthelligkeit", "30");
        var nacht = new ToolStripMenuItem("Nachtmodus");
        nacht.DropDownItems.Add(Punkt("Aus", nm == "aus", "nachtmodus", "aus"));
        nacht.DropDownItems.Add(Punkt("Nachts dunkler", nm == "dimmen", "nachtmodus", "dimmen"));
        nacht.DropDownItems.Add(Punkt("Nachts rote Uhr (Design Nacht)", nm == "design", "nachtmodus", "design"));
        nacht.DropDownItems.Add(new ToolStripSeparator());
        var zeit = new ToolStripMenuItem("Zeitraum");
        int vonM = Minuten(nv, 22 * 60), bisM = Minuten(nb, 7 * 60);
        bool vorschlag = false;
        foreach (string[] z in NachtZeiten)
        {
            var p = new ToolStripMenuItem(z[0] + " bis " + z[1] + " Uhr");
            p.Checked = vonM == Minuten(z[0], -1) && bisM == Minuten(z[1], -1);
            if (p.Checked) vorschlag = true;
            string von = z[0], bis = z[1];
            p.Click += delegate { Setzen("nachtvon", von, "nachtbis", bis); };
            zeit.DropDownItems.Add(p);
        }
        Eigenes(zeit, vorschlag, "Eigene Zeit: " + UhrText(vonM) + " bis " + UhrText(bisM) + " Uhr", "Andere Zeit in der Einstellungsdatei");
        nacht.DropDownItems.Add(zeit);
        var nhell = new ToolStripMenuItem("Helligkeit nachts");
        Stufen(nhell, "nachthelligkeit", nh, NachtHelligkeiten, " %");
        nacht.DropDownItems.Add(nhell);
        menue.Items.Add(nacht);

        menue.Items.Add(new ToolStripSeparator());
        var datei = new ToolStripMenuItem("Einstellungsdatei öffnen");
        datei.Click += delegate { Oeffnen(ini); };
        menue.Items.Add(datei);
        var log = new ToolStripMenuItem("Protokoll öffnen");
        log.Click += delegate { Oeffnen(Path.Combine(ordner, "s1-anzeige.log")); };
        menue.Items.Add(log);
        menue.Items.Add(new ToolStripSeparator());
        var ende = new ToolStripMenuItem("Symbol ausblenden (Anzeige läuft weiter)");
        ende.Click += delegate { Application.Exit(); };
        menue.Items.Add(ende);
    }

    // Feste Stufen anbieten, einen abweichenden Wert aus der Datei als "Eigener Wert" zeigen
    static void Stufen(ToolStripMenuItem ziel, string k, string aktuell, int[] stufen, string einheit)
    {
        bool vorschlag = false;
        foreach (int s in stufen)
        {
            bool an = aktuell == s.ToString();
            if (an) vorschlag = true;
            ziel.DropDownItems.Add(Punkt(s + einheit, an, k, s.ToString()));
        }
        Eigenes(ziel, vorschlag, "Eigener Wert: " + aktuell + einheit, "Anderer Wert in der Einstellungsdatei");
    }
    static void Eigenes(ToolStripMenuItem ziel, bool vorschlag, string eigenText, string dateiText)
    {
        ziel.DropDownItems.Add(new ToolStripSeparator());
        if (!vorschlag)
        {
            var e = new ToolStripMenuItem(eigenText);
            e.Checked = true;
            e.Click += delegate { Oeffnen(ini); };
            ziel.DropDownItems.Add(e);
        }
        var d = new ToolStripMenuItem(dateiText + " …");
        d.Click += delegate { Oeffnen(ini); };
        ziel.DropDownItems.Add(d);
    }
    // "22", "22:30" oder "22.30" in Minuten ab Mitternacht, sonst ersatz
    static int Minuten(string v, int ersatz)
    {
        string[] t = v.Replace(".", ":").Split(':');
        int h, m = 0;
        if (t.Length > 2 || !int.TryParse(t[0].Trim(), out h) || h < 0 || h > 23) return ersatz;
        if (t.Length == 2 && (!int.TryParse(t[1].Trim(), out m) || m < 0 || m > 59)) return ersatz;
        return h * 60 + m;
    }
    static string UhrText(int min) { return min % 60 == 0 ? (min / 60).ToString() : (min / 60) + ":" + (min % 60).ToString("00"); }

    // Haken setzen, welche Designs im Wechsel erscheinen. Das Untermenue bleibt beim Anklicken offen.
    static ToolStripMenuItem WechselAuswahl(Dictionary<string, string> d)
    {
        var gueltig = Designs.Select(x => x[0]).ToList();
        var gewaehlt = Wert(d, "wechselliste", "alle").Split(',').Select(x => x.Trim()).Where(x => gueltig.Contains(x)).ToList();
        if (gewaehlt.Count == 0) gewaehlt = gueltig.ToList();

        var menu = new ToolStripMenuItem("Welche im Wechsel");
        menu.DropDown.Closing += delegate(object o, ToolStripDropDownClosingEventArgs e)
        {
            if (e.CloseReason == ToolStripDropDownCloseReason.ItemClicked) e.Cancel = true;
        };
        var punkte = new List<ToolStripMenuItem>();
        for (int i = 0; i < Designs.Length; i++)
        {
            var p = new ToolStripMenuItem((i + 1) + "  " + Designs[i][1]);
            p.Checked = gewaehlt.Contains(Designs[i][0]);
            p.Tag = Designs[i][0];
            p.Click += delegate(object o, EventArgs e)
            {
                var pk = (ToolStripMenuItem)o;
                if (pk.Checked && punkte.Count(x => x.Checked) == 1) return;   // eines muss bleiben
                pk.Checked = !pk.Checked;
                SpeichereWechsel(punkte);
            };
            punkte.Add(p);
            menu.DropDownItems.Add(p);
        }
        menu.DropDownItems.Add(new ToolStripSeparator());
        var alleAn = new ToolStripMenuItem("Alle anhaken");
        alleAn.Click += delegate { foreach (var p in punkte) p.Checked = true; SpeichereWechsel(punkte); };
        menu.DropDownItems.Add(alleAn);
        return menu;
    }
    static void SpeichereWechsel(List<ToolStripMenuItem> punkte)
    {
        var an = punkte.Where(x => x.Checked).Select(x => (string)x.Tag).ToList();
        Setzen("wechselliste", an.Count == punkte.Count ? "alle" : string.Join(",", an));
    }

    static ToolStripMenuItem Punkt(string text, bool an, string k, string v)
    {
        var p = new ToolStripMenuItem(text);
        p.Checked = an;
        p.Click += delegate { Setzen(k, v); };
        return p;
    }

    static void Oeffnen(string datei)
    {
        try
        {
            if (File.Exists(datei)) Process.Start("notepad.exe", "\"" + datei + "\"");
            else MessageBox.Show("Datei noch nicht vorhanden:\n" + datei, "S1-Anzeige");
        }
        catch { }
    }

    // ---------- Symbol: kleines hochkant stehendes Display mit drei Balken ----------
    static Icon Zeichen()
    {
        int s = SystemInformation.SmallIconSize.Width;
        if (s < 16) s = 16;
        using (Bitmap b = new Bitmap(s, s))
        {
            using (Graphics g = Graphics.FromImage(b))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.Clear(Color.Transparent);
                float f = s / 16f;
                RectangleF r = new RectangleF(3.5f * f, 0.5f * f, 9 * f, 15 * f);
                using (GraphicsPath p = Rund(r, 2 * f))
                {
                    using (Brush hg = new SolidBrush(Color.FromArgb(24, 24, 28))) g.FillPath(hg, p);
                    using (Pen rand = new Pen(Color.FromArgb(150, 150, 160), Math.Max(1, f))) g.DrawPath(rand, p);
                }
                Color[] farben = { Color.FromArgb(255, 152, 0), Color.FromArgb(255, 64, 96), Color.FromArgb(80, 200, 255) };
                float[] laenge = { 0.8f, 0.55f, 0.35f };
                for (int i = 0; i < 3; i++)
                    using (Brush br = new SolidBrush(farben[i]))
                        g.FillRectangle(br, 5.5f * f, (3.5f + i * 3.5f) * f, 5 * f * laenge[i], 2 * f);
            }
            IntPtr h = b.GetHicon();
            Icon ic = (Icon)Icon.FromHandle(h).Clone();
            DestroyIcon(h);
            return ic;
        }
    }
    static GraphicsPath Rund(RectangleF r, float rad)
    {
        GraphicsPath p = new GraphicsPath();
        float d = rad * 2;
        p.AddArc(r.X, r.Y, d, d, 180, 90);
        p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure();
        return p;
    }
}
