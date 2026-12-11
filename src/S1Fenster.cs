// S1-Menue: Einstellungsfenster. Oeffnet per Doppelklick auf das Symbol oder ueber "Einstellungen oeffnen" im Menue.
// Jede Aenderung landet sofort in s1-anzeige.ini, die Anzeige uebernimmt sie nach etwa einer Sekunde.
// Die Vorschaubilder liegen im Ordner "vorschau" neben dem Programm (beim Bauen erzeugt).
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

static partial class S1Menue
{
    static Form fenster;
    static readonly Dictionary<string, string> offen = new Dictionary<string, string>();
    static System.Windows.Forms.Timer spaeterTimer;
    static readonly Color Akzent = Color.FromArgb(0, 120, 215), AkzentHell = Color.FromArgb(222, 236, 250);

    static void FensterZeigen()
    {
        if (fenster != null && !fenster.IsDisposed)
        {
            if (fenster.WindowState == FormWindowState.Minimized) fenster.WindowState = FormWindowState.Normal;
            fenster.Activate();
            return;
        }
        fenster = FensterBauen();
        fenster.Show();
        fenster.Activate();
    }

    // Werte, die sich beim Ziehen oder Weiterzaehlen schnell aendern, gesammelt schreiben
    static void Spaeter(string k, string v)
    {
        offen[k] = v;
        if (spaeterTimer == null)
        {
            spaeterTimer = new System.Windows.Forms.Timer();
            spaeterTimer.Interval = 400;
            spaeterTimer.Tick += delegate { Schreiben(); };
        }
        spaeterTimer.Stop();
        spaeterTimer.Start();
    }
    static void Schreiben()
    {
        if (spaeterTimer != null) spaeterTimer.Stop();
        if (offen.Count == 0) return;
        var paare = new List<string>();
        foreach (var kv in offen) { paare.Add(kv.Key); paare.Add(kv.Value); }
        offen.Clear();
        Setzen(paare.ToArray());
    }
    static int Zahl(string v, int ersatz) { int n; return int.TryParse(v, out n) ? n : ersatz; }

    static Form FensterBauen()
    {
        var d = Lesen();
        var f = new Form();
        f.SuspendLayout();
        f.AutoScaleDimensions = new SizeF(96F, 96F);
        f.AutoScaleMode = AutoScaleMode.Dpi;
        f.Font = new Font("Segoe UI", 9F);
        f.Text = "S1-Anzeige: Einstellungen";
        f.ClientSize = new Size(880, 640);
        f.MinimumSize = new Size(660, 500);
        f.StartPosition = FormStartPosition.CenterScreen;
        f.Icon = Zeichen();

        var tabs = new TabControl();
        tabs.Dock = DockStyle.Fill;
        tabs.Padding = new Point(16, 6);
        Action vorschauNeu;
        tabs.TabPages.Add(SeiteDesign(d, out vorschauNeu));
        tabs.TabPages.Add(SeiteAnzeige(d, vorschauNeu));
        tabs.TabPages.Add(SeiteMehr(d));

        var unten = new Panel();
        unten.Dock = DockStyle.Bottom;
        unten.Height = 50;
        unten.Padding = new Padding(12, 9, 12, 9);
        bool laeuft = Process.GetProcessesByName("S1-Anzeige").Length > 0;
        var status = new Label();
        status.Dock = DockStyle.Fill;
        status.TextAlign = ContentAlignment.MiddleLeft;
        status.Text = laeuft ? "Die Anzeige läuft. Jede Änderung gilt nach etwa einer Sekunde."
                             : "Die Anzeige läuft gerade nicht. Änderungen gelten beim nächsten Start.";
        var zu = new Button();
        zu.Text = "Schließen";
        zu.Dock = DockStyle.Right;
        zu.Width = 120;
        zu.Click += delegate { f.Close(); };
        unten.Controls.Add(status);
        unten.Controls.Add(zu);

        f.Controls.Add(tabs);
        f.Controls.Add(unten);
        f.CancelButton = zu;
        f.FormClosing += delegate { Schreiben(); };
        f.FormClosed += delegate { fenster = null; };
        f.ResumeLayout(false);
        return f;
    }

    // ---------- Seite Design: Vorschaubilder ----------
    static TabPage SeiteDesign(Dictionary<string, string> d, out Action neuAufbauen)
    {
        var seite = new TabPage("Design");
        seite.Padding = new Padding(10);
        var alle = new List<string[]>();
        foreach (var x in Designs) alle.Add(new[] { x[0], x[1], "" });
        foreach (var x in DesignsHoch) alle.Add(new[] { x[0], x[1], "hoch" });
        var schluessel = alle.Select(x => x[0]).ToList();
        var gewaehlt = Wert(d, "wechselliste", "alle").Split(',').Select(x => x.Trim()).Where(x => schluessel.Contains(x)).ToList();
        if (gewaehlt.Count == 0) gewaehlt = schluessel.ToList();
        string ds = Wert(d, "design", "kacheln");
        string fest = ds != "wechsel" && schluessel.Contains(ds) ? ds : "kacheln";

        var kopf = new FlowLayoutPanel();
        kopf.Dock = DockStyle.Top;
        kopf.AutoSize = true;
        var rbFest = new RadioButton();
        rbFest.Text = "Ein Design fest anzeigen";
        rbFest.AutoSize = true;
        rbFest.Margin = new Padding(3, 7, 24, 3);
        rbFest.Checked = ds != "wechsel";
        var rbWechsel = new RadioButton();
        rbWechsel.Text = "Designs wechseln, alle";
        rbWechsel.AutoSize = true;
        rbWechsel.Margin = new Padding(3, 7, 3, 3);
        rbWechsel.Checked = ds == "wechsel";
        var minuten = new NumericUpDown();
        minuten.Minimum = 1;
        minuten.Maximum = 1440;
        minuten.Width = 64;
        minuten.Value = Math.Max(1, Math.Min(1440, Zahl(Wert(d, "wechselminuten", "5"), 5)));
        var lMin = new Label();
        lMin.Text = "Minuten";
        lMin.AutoSize = true;
        lMin.Margin = new Padding(3, 7, 3, 3);
        kopf.Controls.AddRange(new Control[] { rbFest, rbWechsel, minuten, lMin });

        var hinweis = new Label();
        hinweis.Dock = DockStyle.Top;
        hinweis.Height = 30;
        hinweis.TextAlign = ContentAlignment.MiddleLeft;
        hinweis.ForeColor = SystemColors.GrayText;
        hinweis.Text = "Klick auf ein Bild zeigt dieses Design fest an. Der Haken „Im Wechsel“ bestimmt, welche Designs beim Wechseln drankommen.";

        var flaeche = new FlowLayoutPanel();
        flaeche.Dock = DockStyle.Fill;
        flaeche.AutoScroll = true;
        flaeche.BackColor = SystemColors.Window;
        flaeche.Padding = new Padding(4);
        seite.Controls.Add(flaeche);
        seite.Controls.Add(hinweis);
        seite.Controls.Add(kopf);

        var kacheln = new List<Panel>();
        var haken = new List<CheckBox>();
        var bilder = new List<Image>();
        bool sperre = false;
        var tipp = new ToolTip();

        Action markieren = delegate
        {
            foreach (var p in kacheln)
            {
                bool an = rbFest.Checked && fest == (string)p.Tag;
                p.BackColor = an ? AkzentHell : SystemColors.Window;
                p.Invalidate();
            }
        };
        Action wechselSpeichern = delegate
        {
            var an = haken.Where(h => h.Checked).Select(h => (string)h.Tag).ToList();
            Setzen("wechselliste", an.Count == haken.Count ? "alle" : string.Join(",", an));
        };

        Action aufbauen = delegate
        {
            string dr = Wert(Lesen(), "drehung", "0");
            bool quer = dr == "90" || dr == "270";
            var gesetzt = haken.Count > 0 ? haken.Where(h => h.Checked).Select(h => (string)h.Tag).ToList() : gewaehlt;
            flaeche.SuspendLayout();
            var weg = flaeche.Controls.Cast<Control>().ToList();
            flaeche.Controls.Clear();
            foreach (var c in weg) c.Dispose();
            foreach (var b in bilder) b.Dispose();
            kacheln.Clear(); haken.Clear(); bilder.Clear();
            foreach (var x in alle)
            {
                string key = x[0];
                bool nurHoch = x[2] == "hoch";
                bool bildQuer = quer && !nurHoch;
                Size gr = bildQuer ? new Size(192, 102) : new Size(104, 196);
                var p = new Panel();
                p.Tag = key;
                p.Size = new Size(gr.Width + 16, gr.Height + (nurHoch ? 84 : 68));
                p.Margin = new Padding(5);
                p.Cursor = Cursors.Hand;
                var pb = new PictureBox();
                pb.Location = new Point(8, 8);
                pb.Size = gr;
                pb.SizeMode = PictureBoxSizeMode.Zoom;
                pb.BackColor = Color.Black;
                pb.Cursor = Cursors.Hand;
                pb.Image = Vorschau(key, bildQuer);
                if (pb.Image != null) bilder.Add(pb.Image);
                var name = new Label();
                name.Text = x[1];
                name.Font = new Font(seite.Font, FontStyle.Bold);
                name.Location = new Point(2, gr.Height + 12);
                name.Size = new Size(p.Width - 4, 20);
                name.TextAlign = ContentAlignment.MiddleCenter;
                name.AutoEllipsis = true;
                name.Cursor = Cursors.Hand;
                p.Controls.Add(pb);
                p.Controls.Add(name);
                int y = gr.Height + 34;
                if (nurHoch)
                {
                    var nh = new Label();
                    nh.Text = quer ? "nur hochkant, quer nicht" : "nur hochkant";
                    nh.ForeColor = SystemColors.GrayText;
                    nh.Location = new Point(2, y);
                    nh.Size = new Size(p.Width - 4, 16);
                    nh.TextAlign = ContentAlignment.MiddleCenter;
                    p.Controls.Add(nh);
                    y += 16;
                }
                var cb = new CheckBox();
                cb.Text = "Im Wechsel";
                cb.AutoSize = true;
                cb.Tag = key;
                cb.Checked = gesetzt.Contains(key);
                cb.Location = new Point(Math.Max(4, (p.Width - 96) / 2), y);
                cb.CheckedChanged += delegate(object o, EventArgs e)
                {
                    if (sperre) return;
                    var c = (CheckBox)o;
                    if (!c.Checked && haken.All(h => !h.Checked))
                    {
                        sperre = true; c.Checked = true; sperre = false;   // eines muss bleiben
                        return;
                    }
                    wechselSpeichern();
                };
                p.Controls.Add(cb);
                EventHandler waehlen = delegate
                {
                    fest = key;
                    if (rbFest.Checked) Setzen("design", key); else rbFest.Checked = true;
                    markieren();
                };
                p.Click += waehlen; pb.Click += waehlen; name.Click += waehlen;
                p.Paint += delegate(object o, PaintEventArgs e)
                {
                    if (rbFest.Checked && fest == key)
                        using (var pen = new Pen(Akzent, 3)) e.Graphics.DrawRectangle(pen, 1, 1, p.Width - 3, p.Height - 3);
                };
                tipp.SetToolTip(pb, nurHoch ? x[1] + ": gibt es nur hochkant. Steht der S1 quer, zeigt die Anzeige stattdessen Kacheln." : x[1]);
                kacheln.Add(p);
                haken.Add(cb);
                flaeche.Controls.Add(p);
            }
            flaeche.ResumeLayout();
            markieren();
        };
        aufbauen();

        rbFest.CheckedChanged += delegate { if (rbFest.Checked) Setzen("design", fest); markieren(); };
        rbWechsel.CheckedChanged += delegate { if (rbWechsel.Checked) Setzen("design", "wechsel"); };
        minuten.ValueChanged += delegate { Spaeter("wechselminuten", ((int)minuten.Value).ToString()); };
        neuAufbauen = aufbauen;
        return seite;
    }

    static Image Vorschau(string key, bool quer)
    {
        string datei = Path.Combine(Path.Combine(ordner, "vorschau"), key + (quer ? "-quer" : "-hoch") + ".png");
        try
        {
            if (!File.Exists(datei)) return null;
            using (var ms = new MemoryStream(File.ReadAllBytes(datei)))
            using (var img = Image.FromStream(ms))
                return new Bitmap(img);
        }
        catch { return null; }
    }

    // ---------- Seite Anzeige: Ausrichtung, Helligkeit, Nacht ----------
    static GroupBox Gruppe(Control eltern, string titel, int x, int y, int w, int h)
    {
        var g = new GroupBox();
        g.Text = titel;
        g.Location = new Point(x, y);
        g.Size = new Size(w, h);
        eltern.Controls.Add(g);
        return g;
    }
    static Label Text(Control eltern, string t, int x, int y)
    {
        var l = new Label();
        l.Text = t;
        l.AutoSize = true;
        l.Location = new Point(x, y);
        eltern.Controls.Add(l);
        return l;
    }
    static void Regler(Control eltern, string k, int wert, int x, int y, int breite)
    {
        var tb = new TrackBar();
        tb.Minimum = 10;
        tb.Maximum = 100;
        tb.TickFrequency = 10;
        tb.SmallChange = 5;
        tb.LargeChange = 10;
        tb.Location = new Point(x, y);
        tb.Width = breite;
        tb.Value = Math.Max(10, Math.Min(100, wert));
        var l = Text(eltern, tb.Value + " %", x + breite + 8, y + 6);
        l.Font = new Font(eltern.Font, FontStyle.Bold);
        tb.ValueChanged += delegate { l.Text = tb.Value + " %"; Spaeter(k, tb.Value.ToString()); };
        eltern.Controls.Add(tb);
    }
    static DateTimePicker Uhrfeld(Control eltern, string k, int minuten, int x, int y)
    {
        var p = new DateTimePicker();
        p.Format = DateTimePickerFormat.Custom;
        p.CustomFormat = "HH:mm";
        p.ShowUpDown = true;
        p.Width = 72;
        p.Location = new Point(x, y);
        p.Value = DateTime.Today.AddMinutes(minuten);
        p.ValueChanged += delegate { Spaeter(k, UhrText(p.Value.Hour * 60 + p.Value.Minute)); };
        eltern.Controls.Add(p);
        return p;
    }

    static TabPage SeiteAnzeige(Dictionary<string, string> d, Action vorschauNeu)
    {
        var seite = new TabPage("Anzeige");
        seite.AutoScroll = true;

        var gAus = Gruppe(seite, "Ausrichtung: Wie steht der S1?", 14, 14, 400, 160);
        string dr = Wert(d, "drehung", "0");
        int y = 28;
        foreach (string[] x in Drehungen)
        {
            var rb = new RadioButton();
            rb.Text = x[1];
            rb.AutoSize = true;
            rb.Location = new Point(18, y);
            rb.Checked = dr == x[0];
            string wert = x[0];
            rb.CheckedChanged += delegate(object o, EventArgs e)
            {
                if (!((RadioButton)o).Checked) return;
                Setzen("drehung", wert);
                if (vorschauNeu != null) vorschauNeu();
            };
            gAus.Controls.Add(rb);
            y += 30;
        }

        var gHell = Gruppe(seite, "Helligkeit", 14, 186, 400, 110);
        Regler(gHell, "helligkeit", Zahl(Wert(d, "helligkeit", "100"), 100), 14, 28, 290);
        var hh = Text(gHell, "Das Programm zeichnet die Farben dunkler.\nDas Display hat keine eigene Helligkeitsregelung.", 18, 70);
        hh.ForeColor = SystemColors.GrayText;

        var gNacht = Gruppe(seite, "Nachtmodus", 430, 14, 420, 282);
        string nm = Wert(d, "nachtmodus", "aus");
        string[][] modi = { new[] { "aus", "Aus" }, new[] { "dimmen", "Nachts dunkler" }, new[] { "design", "Nachts rote Uhr (Design Nacht)" } };
        y = 28;
        foreach (string[] m in modi)
        {
            var rb = new RadioButton();
            rb.Text = m[1];
            rb.AutoSize = true;
            rb.Location = new Point(18, y);
            rb.Checked = nm == m[0];
            string wert = m[0];
            rb.CheckedChanged += delegate(object o, EventArgs e) { if (((RadioButton)o).Checked) Setzen("nachtmodus", wert); };
            gNacht.Controls.Add(rb);
            y += 30;
        }
        Text(gNacht, "Nacht von", 18, 132);
        Uhrfeld(gNacht, "nachtvon", Minuten(Wert(d, "nachtvon", "22"), 22 * 60), 100, 128);
        Text(gNacht, "bis", 184, 132);
        Uhrfeld(gNacht, "nachtbis", Minuten(Wert(d, "nachtbis", "7"), 7 * 60), 214, 128);
        Text(gNacht, "Uhr", 294, 132);
        Text(gNacht, "Helligkeit nachts (bei „Nachts dunkler“):", 18, 176);
        Regler(gNacht, "nachthelligkeit", Zahl(Wert(d, "nachthelligkeit", "30"), 30), 14, 200, 300);
        return seite;
    }

    // ---------- Seite Erweitert ----------
    static TabPage SeiteMehr(Dictionary<string, string> d)
    {
        var seite = new TabPage("Erweitert");
        seite.AutoScroll = true;

        var gUeb = Gruppe(seite, "Übertragung zum Display", 14, 14, 600, 156);
        var cbTeil = new CheckBox();
        cbTeil.Text = "Nur geänderte Stellen schicken (schnell, empfohlen)";
        cbTeil.AutoSize = true;
        cbTeil.Location = new Point(18, 28);
        cbTeil.Checked = Wert(d, "teilbild", "an") != "aus";
        cbTeil.CheckedChanged += delegate { Setzen("teilbild", cbTeil.Checked ? "an" : "aus"); };
        gUeb.Controls.Add(cbTeil);
        Text(gUeb, "Streifenbreite in Pixeln:", 18, 66);
        var st = new NumericUpDown();
        st.Minimum = 4;
        st.Maximum = 12;
        st.Width = 60;
        st.Location = new Point(190, 63);
        st.Value = Math.Max(4, Math.Min(12, Zahl(Wert(d, "streifen", "12"), 12)));
        st.ValueChanged += delegate { Spaeter("streifen", ((int)st.Value).ToString()); };
        gUeb.Controls.Add(st);
        var sh = Text(gUeb, "12 baut das Bild am schnellsten auf. Bleiben nach Änderungen Reste des alten\nBildes stehen, 6 oder 4 einstellen. Ohne Haken oben wird immer das ganze Bild\ngeschickt (langsam, die Uhr läuft dann nur minutengenau).", 18, 96);
        sh.ForeColor = SystemColors.GrayText;

        var gMess = Gruppe(seite, "Messwerte", 14, 182, 600, 66);
        Text(gMess, "Neue Messwerte alle", 18, 30);
        var mi = new NumericUpDown();
        mi.Minimum = 1;
        mi.Maximum = 60;
        mi.Width = 60;
        mi.Location = new Point(160, 27);
        mi.Value = Math.Max(1, Math.Min(60, Zahl(Wert(d, "messintervall", "2"), 2)));
        mi.ValueChanged += delegate { Spaeter("messintervall", ((int)mi.Value).ToString()); };
        gMess.Controls.Add(mi);
        Text(gMess, "Sekunden", 226, 30);

        var gDat = Gruppe(seite, "Dateien", 14, 260, 600, 74);
        string[][] knoepfe = { new[] { "Einstellungsdatei öffnen", "ini" }, new[] { "Protokoll öffnen", "log" }, new[] { "Programmordner öffnen", "ordner" } };
        int x = 18;
        foreach (string[] k in knoepfe)
        {
            var b = new Button();
            b.Text = k[0];
            b.Location = new Point(x, 28);
            b.Size = new Size(180, 30);
            string was = k[1];
            b.Click += delegate
            {
                Schreiben();
                if (was == "ini") Oeffnen(ini);
                else if (was == "log") Oeffnen(Path.Combine(ordner, "s1-anzeige.log"));
                else try { Process.Start("explorer.exe", "\"" + ordner.TrimEnd('\\') + "\""); } catch { }
            };
            gDat.Controls.Add(b);
            x += 190;
        }
        return seite;
    }

    // ---------- Pruefhilfe: Fenster ausserhalb des Bildschirms aufbauen und je Seite ein Bild speichern ----------
    static void FensterBilder()
    {
        var f = FensterBauen();
        f.StartPosition = FormStartPosition.Manual;
        f.Location = new Point(-30000, -30000);
        f.ShowInTaskbar = false;
        f.Show();
        var tabs = f.Controls.OfType<TabControl>().First();
        for (int i = 0; i < tabs.TabPages.Count; i++)
        {
            tabs.SelectedIndex = i;
            Application.DoEvents();
            using (var b = new Bitmap(f.Width, f.Height))
            {
                f.DrawToBitmap(b, new Rectangle(0, 0, f.Width, f.Height));
                b.Save(Path.Combine(ordner, "fenster-" + (i + 1) + ".png"));
            }
        }
        f.Close();
    }
}
