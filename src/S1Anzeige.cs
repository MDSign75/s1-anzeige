// S1-Anzeige: Daueranzeige fuer das Frontdisplay des Acemagic S1.
// Laeuft ohne Fenster im Hintergrund (Start ueber die Aufgabenplanung beim Systemstart).
// Vier Designs (kacheln, tacho, balken, verlauf), Drehung 0/90/180/270, Umschalten ueber s1-anzeige.ini ohne Neustart.
// Erstes Bild komplett, danach nur geaenderte Bloecke (Teil-Update), Lebenszeichen jede Sekunde.
// Display-Ansteuerung nach der Beschreibung von tjaworski/AceMagic-S1-LED-TFT-Linux (eigener Code).
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using HidSharp;
using LibreHardwareMonitor.Hardware;

public class AWerte
{
    public float? Temp, Last, Watt, Takt, GpuLast, RamProzent, RamGB, SsdTemp, SsdBelegt, SsdFrei, Up, Down;
}

public static class S1Anzeige
{
    const int VID = 0x04D9, PID = 0xFD01;
    const int B = 320, H = 170;          // Speicher des Displays (roh, quer)
    static readonly string[] Designs = { "kacheln", "tacho", "balken", "verlauf", "uhr", "analog", "terminal", "nacht", "ringe", "nadel", "saeulen", "lcd" };
    static CultureInfo de = new CultureInfo("de-DE");
    static string ordner, logDatei, iniDatei;
    static int paketLaenge = 4105;

    // Einstellungen
    static bool teilbild = true;
    internal static int streifen = 12;           // Streifenbreite beim Teilbild; 12 x 170 = 2040 Pixel je Paket
    static int messintervall = 2, drehung = 0, wechselminuten = 5, helligkeit = 100, nachtvon = 22 * 60, nachtbis = 7 * 60, nachthelligkeit = 30;   // Nachtzeiten in Minuten ab Mitternacht
    static string nachtmodus = "aus";   // aus | dimmen | design
    static string design = "kacheln";
    static string[] wechselliste = null;   // Designs fuer design=wechsel; null = alle
    static DateTime iniStand = DateTime.MinValue, startzeit = DateTime.Now;

    [DllImport("kernel32.dll")] static extern ulong GetTickCount64();

    // ---------- Protokoll ----------
    static void Log(string s)
    {
        try { File.AppendAllText(logDatei, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "  " + s + Environment.NewLine, Encoding.UTF8); } catch { }
    }

    public static int Main(string[] args)
    {
        ordner = AppDomain.CurrentDomain.BaseDirectory;
        logDatei = Path.Combine(ordner, "s1-anzeige.log");
        iniDatei = Path.Combine(ordner, "s1-anzeige.ini");

        if (args.Any(a => a.Equals("/muster", StringComparison.OrdinalIgnoreCase))) { Muster(); return 0; }

        bool neu;
        using (Mutex m = new Mutex(true, "Global\\S1AnzeigeDisplay", out neu))
        {
            if (!neu) { Log("Laeuft bereits, zweiter Start beendet."); return 0; }
            try
            {
                if (File.Exists(logDatei) && new FileInfo(logDatei).Length > 512 * 1024)
                { File.Copy(logDatei, logDatei + ".alt", true); File.Delete(logDatei); }
            }
            catch { }
            EinstellungenPruefen(true);

            Computer pc = new Computer();
            pc.IsCpuEnabled = true; pc.IsGpuEnabled = true; pc.IsMemoryEnabled = true; pc.IsStorageEnabled = true; pc.IsNetworkEnabled = true;
            try { pc.Open(); } catch (Exception ex) { Log("Sensoren nicht zu oeffnen: " + ex.Message); }
            try { Schleife(pc); }
            catch (Exception ex) { Log("FEHLER: " + ex); }
            finally { try { pc.Close(); } catch { } }
        }
        return 0;
    }

    // ---------- Einstellungen (werden laufend neu gelesen) ----------
    static void EinstellungenPruefen(bool start)
    {
        try
        {
            if (!File.Exists(iniDatei))
            {
                File.WriteAllText(iniDatei,
                    "# Einstellungen der S1-Anzeige. Aenderungen gelten nach etwa einer Sekunde, ohne Neustart.\r\n" +
                    "#\r\n" +
                    "# design = kacheln | tacho | balken | verlauf | uhr | analog | terminal | nacht | ringe | nadel | saeulen | lcd | wechsel\r\n" +
                    "#   wechsel: die Designs aus wechselliste wechseln sich alle 'wechselminuten' ab\r\n" +
                    "design=kacheln\r\n" +
                    "wechselminuten=5\r\n" +
                    "# wechselliste: Designs mit Komma getrennt, zum Beispiel kacheln,tacho,uhr. alle = jedes Design\r\n" +
                    "wechselliste=alle\r\n" +
                    "#\r\n" +
                    "# drehung = 0 | 90 | 180 | 270\r\n" +
                    "#   0 und 180: hochkant (180 = auf dem Kopf), 90 und 270: quer\r\n" +
                    "drehung=0\r\n" +
                    "#\r\n" +
                    "# teilbild=an   schickt nur geaenderte Stellen (schnell, Uhr laeuft sekundengenau)\r\n" +
                    "# teilbild=aus  schickt immer das ganze Bild (langsam, Uhr nur minutengenau)\r\n" +
                    "teilbild=an\r\n" +
                    "# Breite der Streifen beim Teilbild in Pixeln (4 bis 12). 12 baut das Bild am schnellsten auf.\r\n" +
                    "# Bleiben nach Aenderungen Reste stehen: 6 (jedes Paket unter 1024 Pixeln) oder 4.\r\n" +
                    "streifen=12\r\n" +
                    "#\r\n" +
                    "# Sekunden zwischen neuen Messwerten (1 bis 60)\r\n" +
                    "messintervall=2\r\n" +
                    "#\r\n" +
                    "# Helligkeit in Prozent (10 bis 100). Das Programm zeichnet die Farben entsprechend dunkler.\r\n" +
                    "helligkeit=100\r\n" +
                    "#\r\n" +
                    "# Nachtmodus zwischen nachtvon und nachtbis (Uhrzeit als 22 oder 22:30)\r\n" +
                    "#   aus    = keine Aenderung in der Nacht\r\n" +
                    "#   dimmen = Helligkeit nachts auf nachthelligkeit\r\n" +
                    "#   design = nachts das Design nacht (rote Uhr)\r\n" +
                    "nachtmodus=aus\r\n" +
                    "nachtvon=22\r\n" +
                    "nachtbis=7\r\n" +
                    "nachthelligkeit=30\r\n", new UTF8Encoding(false));
            }
            DateTime stand = File.GetLastWriteTime(iniDatei);
            if (stand == iniStand) return;
            iniStand = stand;
            string[] liste = null;
            foreach (string z in File.ReadAllLines(iniDatei))
            {
                string t = z.Trim();
                if (t.StartsWith("#") || !t.Contains("=")) continue;
                string k = t.Substring(0, t.IndexOf('=')).Trim().ToLowerInvariant(), v = t.Substring(t.IndexOf('=') + 1).Trim().ToLowerInvariant();
                int n;
                if (k == "teilbild") teilbild = v != "aus";
                if (k == "messintervall" && int.TryParse(v, out n)) messintervall = Math.Max(1, Math.Min(60, n));
                if (k == "streifen" && int.TryParse(v, out n)) streifen = Math.Max(4, Math.Min(12, n));
                if (k == "drehung" && int.TryParse(v, out n) && (n == 0 || n == 90 || n == 180 || n == 270)) drehung = n;
                if (k == "wechselminuten" && int.TryParse(v, out n)) wechselminuten = Math.Max(1, Math.Min(1440, n));
                if (k == "design" && (Designs.Contains(v) || v == "wechsel")) design = v;
                if (k == "helligkeit" && int.TryParse(v, out n)) helligkeit = Math.Max(10, Math.Min(100, n));
                if (k == "nachthelligkeit" && int.TryParse(v, out n)) nachthelligkeit = Math.Max(10, Math.Min(100, n));
                if (k == "nachtvon" && UhrzeitLesen(v, out n)) nachtvon = n;
                if (k == "nachtbis" && UhrzeitLesen(v, out n)) nachtbis = n;
                if (k == "nachtmodus" && (v == "aus" || v == "dimmen" || v == "design")) nachtmodus = v;
                if (k == "wechselliste")
                {
                    liste = v.Split(',').Select(x => x.Trim()).Where(x => Designs.Contains(x)).Distinct().ToArray();
                    if (liste.Length == 0) liste = null;
                }
            }
            wechselliste = liste;
            Log((start ? "Start. " : "Einstellungen geaendert. ") + "Design: " + design + ", Wechsel: " + (wechselliste == null ? "alle" : string.Join(",", wechselliste)) + ", Drehung: " + drehung + ", Teilbild: " + (teilbild ? "an, Streifen " + streifen + " px" : "aus") + ", Messintervall: " + messintervall + " s, Helligkeit: " + helligkeit + " %, Nachtmodus: " + nachtmodus + " (" + UhrzeitText(nachtvon) + " bis " + UhrzeitText(nachtbis) + " Uhr, " + nachthelligkeit + " %)");
        }
        catch (Exception ex) { Log("Einstellungen nicht lesbar: " + ex.Message); }
    }

    static string AktuellesDesign()
    {
        if (IstNacht && nachtmodus == "design") return "nacht";
        if (design != "wechsel") return design;
        int i = (int)((DateTime.Now - startzeit).TotalMinutes / wechselminuten);
        string[] liste = wechselliste == null ? Designs : Designs.Where(x => wechselliste.Contains(x)).ToArray();
        if (liste.Length == 0) liste = Designs;
        return liste[i % liste.Length];
    }
    static bool Quer { get { return drehung == 90 || drehung == 270; } }
    // "22", "22:30" oder "22.30" in Minuten ab Mitternacht
    static bool UhrzeitLesen(string v, out int min)
    {
        min = 0;
        string[] t = v.Replace(".", ":").Split(new[] { ':' }, StringSplitOptions.None);
        int h, m = 0;
        if (t.Length > 2 || !int.TryParse(t[0].Trim(), out h) || h < 0 || h > 23) return false;
        if (t.Length == 2 && (!int.TryParse(t[1].Trim(), out m) || m < 0 || m > 59)) return false;
        min = h * 60 + m;
        return true;
    }
    static string UhrzeitText(int min) { return min % 60 == 0 ? (min / 60).ToString() : (min / 60) + ":" + (min % 60).ToString("00"); }
    static bool IstNacht
    {
        get
        {
            if (nachtmodus == "aus" || nachtvon == nachtbis) return false;
            int m = DateTime.Now.Hour * 60 + DateTime.Now.Minute;
            return nachtvon < nachtbis ? (m >= nachtvon && m < nachtbis) : (m >= nachtvon || m < nachtbis);
        }
    }
    static int Helligkeit { get { return IstNacht && nachtmodus == "dimmen" ? Math.Min(helligkeit, nachthelligkeit) : helligkeit; } }

    // ---------- Hauptschleife ----------
    static void Schleife(Computer pc)
    {
        AWerte w = new AWerte();
        DateTime letzteMessung = DateTime.MinValue, letzteSsd = DateTime.MinValue;
        int fehlversuche = 0;
        while (true)
        {
            HidStream s = Oeffnen();
            if (s == null)
            {
                if (fehlversuche++ % 60 == 0) Log("Display nicht gefunden oder belegt, neuer Versuch alle 5 s.");
                Thread.Sleep(5000);
                EinstellungenPruefen(false);
                continue;
            }
            fehlversuche = 0;
            Log("Display geoeffnet.");
            byte[] alt = null;
            string aktDesign = null; int aktDrehung = -1;
            DateTime letztesGanzbild = DateTime.MinValue;
            try
            {
                using (s)
                {
                    s.WriteTimeout = 3000;
                    Herzschlag(s);
                    while (true)
                    {
                        DateTime takt = DateTime.Now;
                        EinstellungenPruefen(false);
                        string d = AktuellesDesign();
                        if (d != aktDesign || drehung != aktDrehung)
                        {
                            Ausrichtung(s, Quer);
                            aktDesign = d; aktDrehung = drehung; alt = null;
                        }
                        if ((takt - letzteMessung).TotalSeconds >= messintervall)
                        {
                            bool ssd = (takt - letzteSsd).TotalSeconds >= 10;
                            Aktualisieren(pc, ssd);
                            if (ssd) letzteSsd = takt;
                            w = Lesen(pc, w, ssd);
                            Merken(w);
                            letzteMessung = takt;
                        }
                        byte[] neu;
                        using (Bitmap bmp = Zeichnen(w, d, Quer, teilbild)) neu = Roh(bmp, drehung, Helligkeit);
                        bool ganz = alt == null || (DateTime.Now - letztesGanzbild).TotalMinutes >= 10;
                        if (ganz) { Bild(s, neu); letztesGanzbild = DateTime.Now; }
                        else if (teilbild) Streifen(s, alt, neu, Quer);
                        else if (!neu.SequenceEqual(alt)) Bild(s, neu);
                        alt = neu;
                        Herzschlag(s);
                        int rest = 1000 - (int)(DateTime.Now - takt).TotalMilliseconds;
                        if (rest > 0) Thread.Sleep(rest);
                    }
                }
            }
            catch (Exception ex)
            {
                Log("Verbindung zum Display unterbrochen (" + ex.Message + "), neuer Versuch in 5 s.");
                Thread.Sleep(5000);
            }
        }
    }

    // Musterbilder aller Designs mit Beispielwerten (zum Ansehen ohne Display)
    static void Muster()
    {
        AWerte w = new AWerte { Temp = 43, Last = 23, Watt = 7.3f, Takt = 2900, GpuLast = 12, RamProzent = 47, RamGB = 7.4f, SsdTemp = 34, SsdBelegt = 48, SsdFrei = 266, Up = 12 * 1024, Down = 1.4f * 1024 * 1024 };
        Random r = new Random(4);
        for (int i = 0; i < 150; i++)
        {
            AWerte h = new AWerte { Last = (float)(15 + 40 * Math.Abs(Math.Sin(i / 12.0)) + r.Next(10)), Temp = (float)(42 + 14 * Math.Abs(Math.Sin(i / 15.0))), Down = (float)(r.Next(200) * 1024 + (i > 100 ? 1500000 : 0)), Up = (float)(r.Next(60) * 1024) };
            Merken(h);
        }
        foreach (string d in Designs)
            for (int q = 0; q < 2; q++)
                using (Bitmap b = Zeichnen(w, d, q == 1, true))
                {
                    b.Save(Path.Combine(ordner, "muster-" + d + (q == 1 ? "-quer" : "-hoch") + ".png"), ImageFormat.Png);
                    Roh(b, q == 1 ? 90 : 0, 100);
                }
    }

    // ---------- Sensoren ----------
    static void Aktualisieren(Computer pc, bool ssd)
    {
        foreach (IHardware hw in pc.Hardware)
        {
            if (hw.HardwareType == HardwareType.Storage && !ssd) continue;
            try { hw.Update(); } catch { }
            foreach (IHardware sub in hw.SubHardware) { try { sub.Update(); } catch { } }
        }
    }
    static bool Gut(float? v) { return v.HasValue && !float.IsNaN(v.Value) && !float.IsInfinity(v.Value); }
    static float? Sensor(IHardware hw, SensorType typ, params string[] namen)
    {
        foreach (string n in namen)
            foreach (ISensor s in hw.Sensors)
                if (s.SensorType == typ && s.Name == n && Gut(s.Value)) return s.Value;
        return null;
    }
    static float? Erster(IHardware hw, SensorType typ)
    {
        foreach (ISensor s in hw.Sensors) if (s.SensorType == typ && Gut(s.Value)) return s.Value;
        return null;
    }
    static Regex virtuell = new Regex(@"VMware|VirtualBox|Bluetooth|vEthernet|Loopback|Hyper-V|Virtual|\*", RegexOptions.IgnoreCase);

    static AWerte Lesen(Computer pc, AWerte alt, bool ssd)
    {
        AWerte w = new AWerte();
        if (!ssd) { w.SsdTemp = alt.SsdTemp; w.SsdBelegt = alt.SsdBelegt; w.SsdFrei = alt.SsdFrei; }
        bool ersteSsd = true;
        foreach (IHardware hw in pc.Hardware)
        {
            switch (hw.HardwareType)
            {
                case HardwareType.Cpu:
                    if (w.Temp == null) w.Temp = Sensor(hw, SensorType.Temperature, "CPU Package", "Core Max", "Core Average") ?? Erster(hw, SensorType.Temperature);
                    if (w.Last == null) w.Last = Sensor(hw, SensorType.Load, "CPU Total");
                    if (w.Watt == null) w.Watt = Sensor(hw, SensorType.Power, "CPU Package");
                    var takte = hw.Sensors.Where(x => x.SensorType == SensorType.Clock && x.Name.Contains("Core #") && Gut(x.Value)).Select(x => x.Value.Value).ToList();
                    if (takte.Count > 0) w.Takt = takte.Average();
                    break;
                case HardwareType.GpuIntel:
                case HardwareType.GpuAmd:
                case HardwareType.GpuNvidia:
                    if (w.GpuLast == null) w.GpuLast = Sensor(hw, SensorType.Load, "D3D 3D", "GPU Core");
                    break;
                case HardwareType.Memory:
                    if (hw.Name.IndexOf("Total", StringComparison.OrdinalIgnoreCase) < 0) break;
                    w.RamProzent = Sensor(hw, SensorType.Load, "Memory");
                    w.RamGB = Sensor(hw, SensorType.Data, "Memory Used");
                    break;
                case HardwareType.Storage:
                    if (!ssd || !ersteSsd) break;
                    ersteSsd = false;
                    w.SsdTemp = Sensor(hw, SensorType.Temperature, "Composite Temperature", "Temperature") ?? Erster(hw, SensorType.Temperature);
                    w.SsdBelegt = Sensor(hw, SensorType.Load, "Used Space");
                    w.SsdFrei = Sensor(hw, SensorType.Data, "Free Space");
                    break;
                case HardwareType.Network:
                    if (virtuell.IsMatch(hw.Name)) break;
                    float? u = Sensor(hw, SensorType.Throughput, "Upload Speed"), d = Sensor(hw, SensorType.Throughput, "Download Speed");
                    if (u.HasValue) w.Up = (w.Up ?? 0) + u.Value;
                    if (d.HasValue) w.Down = (w.Down ?? 0) + d.Value;
                    break;
            }
        }
        return w;
    }

    // Verlauf der letzten 150 Messungen (bei 2 s Messintervall: 5 Minuten)
    const int VerlaufLaenge = 150;
    static List<float> vLast = new List<float>(), vTemp = new List<float>(), vDown = new List<float>(), vUp = new List<float>();
    static void Merken(AWerte w)
    {
        Rein(vLast, w.Last); Rein(vTemp, w.Temp); Rein(vDown, w.Down); Rein(vUp, w.Up);
    }
    static void Rein(List<float> l, float? v)
    {
        if (!v.HasValue) return;
        l.Add(v.Value);
        if (l.Count > VerlaufLaenge) l.RemoveAt(0);
    }

    // ---------- Texte ----------
    static string K(float? v, string fmt, string einheit) { return v.HasValue ? v.Value.ToString(fmt, de) + einheit : "k.A."; }
    static string Netz(float? v)
    {
        if (!v.HasValue) return "k.A.";
        double x = v.Value;
        if (x >= 1024 * 1024) return (x / 1024 / 1024).ToString("0.0", de) + " MB/s";
        return (x / 1024).ToString("0", de) + " KB/s";
    }
    static string Laufzeit()
    {
        TimeSpan t = TimeSpan.FromMilliseconds(GetTickCount64());
        if (t.TotalDays >= 1) return (int)t.TotalDays + " T " + t.Hours + " Std";
        return t.Hours + " Std " + t.Minutes + " Min";
    }
    static string[] tage = { "So", "Mo", "Di", "Mi", "Do", "Fr", "Sa" };
    static string Datum(bool lang) { DateTime n = DateTime.Now; return tage[(int)n.DayOfWeek] + ", " + n.ToString(lang ? "dd.MM.yyyy" : "dd.MM."); }
    static string Uhr(bool sek) { return DateTime.Now.ToString(sek ? "HH:mm:ss" : "HH:mm"); }

    // ---------- Farben und Zeichenhilfen ----------
    static Color Hg = Color.Black, KachelFarbe = Color.FromArgb(28, 28, 32), Spur = Color.FromArgb(52, 52, 58), Grau = Color.FromArgb(150, 150, 160), Weiss = Color.FromArgb(245, 245, 247), Rot = Color.FromArgb(255, 69, 58);
    static Color Orange = Color.FromArgb(255, 159, 10), Blau = Color.FromArgb(10, 132, 255), Gruen = Color.FromArgb(48, 209, 88), Lila = Color.FromArgb(191, 90, 242), Gelb = Color.FromArgb(255, 214, 10), Tuerkis = Color.FromArgb(100, 210, 255), Rosa = Color.FromArgb(255, 55, 95);
    static StringFormat SfMitte = Sf(StringAlignment.Center), SfLinks = Sf(StringAlignment.Near), SfRechts = Sf(StringAlignment.Far);
    static StringFormat Sf(StringAlignment a)
    {
        StringFormat f = (StringFormat)StringFormat.GenericTypographic.Clone();
        f.Alignment = a; f.LineAlignment = StringAlignment.Center;
        f.FormatFlags |= StringFormatFlags.NoWrap | StringFormatFlags.MeasureTrailingSpaces;
        f.FormatFlags &= ~StringFormatFlags.LineLimit;
        return f;
    }

    // Text so gross wie moeglich (hoechstens max Pixel) in das Rechteck setzen
    static void Text(Graphics g, string t, RectangleF r, float max, bool fett, Color farbe, StringFormat sf)
    {
        TextF(g, fett ? "Segoe UI Semibold" : "Segoe UI", t, r, max, farbe, sf);
    }
    static void TextF(Graphics g, string fam, string t, RectangleF r, float max, Color farbe, StringFormat sf)
    {
        TextF(g, fam, t, r, max, farbe, sf, false);
    }
    // feste = true: jede Ziffer bekommt denselben Platz (fuer Uhrzeiten). Sonst ist die 1 schmaler,
    // die zentrierte Zeit rutscht bei jeder 1 zur Seite und die ganze Zeile muss neu uebertragen werden.
    static void TextF(Graphics g, string fam, string t, RectangleF r, float max, Color farbe, StringFormat sf, bool feste)
    {
        float s = max;
        while (true)
        {
            using (Font f = new Font(fam, s, FontStyle.Regular, GraphicsUnit.Pixel))
            {
                float[] breiten = null;
                float breite;
                if (feste)
                {
                    float ziffer = 0;
                    for (char c = '0'; c <= '9'; c++) ziffer = Math.Max(ziffer, g.MeasureString(c.ToString(), f, PointF.Empty, sf).Width);
                    breiten = new float[t.Length];
                    breite = 0;
                    for (int i = 0; i < t.Length; i++)
                    {
                        breiten[i] = char.IsDigit(t[i]) ? ziffer : g.MeasureString(t[i].ToString(), f, PointF.Empty, sf).Width;
                        breite += breiten[i];
                    }
                }
                else breite = g.MeasureString(t, f, PointF.Empty, sf).Width;
                float zh = f.GetHeight(g);
                if ((breite <= r.Width && zh * 0.86f <= r.Height) || s <= 7)
                {
                    // Feld bei Bedarf um die Mitte auf Zeilenhoehe strecken, sonst laesst Windows den Text ganz weg
                    RectangleF z = zh > r.Height ? new RectangleF(r.X, r.Y + (r.Height - zh) / 2, r.Width, zh) : r;
                    using (Brush b = new SolidBrush(farbe))
                    {
                        if (!feste) { g.DrawString(t, f, b, z, sf); return; }
                        float x = sf.Alignment == StringAlignment.Center ? z.X + (z.Width - breite) / 2
                                : sf.Alignment == StringAlignment.Far ? z.Right - breite : z.X;
                        for (int i = 0; i < t.Length; i++)
                        {
                            g.DrawString(t[i].ToString(), f, b, new RectangleF(x, z.Y, breiten[i], z.Height), SfMitte);
                            x += breiten[i];
                        }
                    }
                    return;
                }
            }
            s -= 1;
        }
    }
    static void Zeit(Graphics g, string t, RectangleF r, float max, bool fett, Color farbe, StringFormat sf)
    {
        TextF(g, fett ? "Segoe UI Semibold" : "Segoe UI", t, r, max, farbe, sf, true);
    }

    static List<RectangleF> Raster(RectangleF a, int sp, int ze, float gap)
    {
        var l = new List<RectangleF>();
        float w = (a.Width - (sp - 1) * gap) / sp, h = (a.Height - (ze - 1) * gap) / ze;
        for (int z = 0; z < ze; z++)
            for (int s = 0; s < sp; s++)
                l.Add(new RectangleF(a.X + s * (w + gap), a.Y + z * (h + gap), w, h));
        return l;
    }

    static GraphicsPath Rund(RectangleF r, float rad)
    {
        GraphicsPath p = new GraphicsPath();
        float d = Math.Min(rad * 2, Math.Min(r.Width, r.Height));
        p.AddArc(r.X, r.Y, d, d, 180, 90);
        p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure();
        return p;
    }
    static void Flaeche(Graphics g, RectangleF r, Color c, float rad)
    {
        using (GraphicsPath p = Rund(r, rad)) using (Brush b = new SolidBrush(c)) g.FillPath(b, p);
    }
    static Color Ampel(float anteil, Color normal)
    {
        if (anteil >= 0.9f) return Rot;
        if (anteil >= 0.75f) return Orange;
        return normal;
    }
    static float Anteil(float? v, float min, float max)
    {
        if (!v.HasValue) return 0;
        return Math.Max(0, Math.Min(1, (v.Value - min) / (max - min)));
    }

    // Kopf: Uhrzeit und Datum mittig ohne Kachel
    static float KopfMittig(Graphics g, int bw, bool quer, bool sek)
    {
        if (quer)
        {
            Zeit(g, Uhr(sek), new RectangleF(0, 1, bw * 0.56f, 28), 26, true, Weiss, SfRechts);
            Text(g, Datum(true), new RectangleF(bw * 0.6f, 4, bw * 0.4f - 4, 24), 14, false, Grau, SfLinks);
            return 31;
        }
        Zeit(g, Uhr(sek), new RectangleF(0, 2, bw, 34), 36, true, Weiss, SfMitte);
        Text(g, Datum(true), new RectangleF(0, 36, bw, 15), 13, false, Grau, SfMitte);
        return 54;
    }

    // ---------- Designs ----------
    static Bitmap Zeichnen(AWerte w, string design, bool quer, bool sek)
    {
        int bw = quer ? B : H, bh = quer ? H : B;
        Bitmap bmp = new Bitmap(bw, bh, PixelFormat.Format32bppArgb);
        using (Graphics g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            g.Clear(Hg);
            switch (design)
            {
                case "tacho": Tacho(g, w, bw, bh, quer, sek); break;
                case "balken": Balken(g, w, bw, bh, quer, sek); break;
                case "verlauf": Verlauf(g, w, bw, bh, quer, sek); break;
                case "uhr": Grossuhr(g, w, bw, bh, quer, sek); break;
                case "analog": Analog(g, w, bw, bh, quer); break;
                case "terminal": Terminal(g, w, bw, bh, quer, sek); break;
                case "nacht": Nacht(g, w, bw, bh, quer); break;
                case "ringe": Ringe(g, w, bw, bh, quer, sek); break;
                case "nadel": Nadel(g, w, bw, bh, quer, sek); break;
                case "saeulen": Saeulen(g, w, bw, bh, quer, sek); break;
                case "lcd": Lcd(g, w, bw, bh, quer, sek); break;
                default: Kacheln(g, w, bw, bh, quer, sek); break;
            }
        }
        return bmp;
    }

    // Design 1: Kacheln
    static void Kacheln(Graphics g, AWerte w, int bw, int bh, bool quer, bool sek)
    {
        const float m = 3;
        float kopfH;
        if (quer)
        {
            kopfH = 34;
            var kopf = Raster(new RectangleF(m, m, bw - 2 * m, kopfH), 2, 1, m);
            Flaeche(g, kopf[0], KachelFarbe, 6); Flaeche(g, kopf[1], KachelFarbe, 6);
            Zeit(g, Uhr(sek), Innen(kopf[0], 4, 2), 28, true, Weiss, SfMitte);
            Text(g, Datum(true), Innen(kopf[1], 6, 4), 18, false, Weiss, SfMitte);
        }
        else
        {
            kopfH = 58;
            RectangleF k = new RectangleF(m, m, bw - 2 * m, kopfH);
            Flaeche(g, k, KachelFarbe, 6);
            Zeit(g, Uhr(sek), new RectangleF(k.X + 4, k.Y + 2, k.Width - 8, 36), 38, true, Weiss, SfMitte);
            Text(g, Datum(true), new RectangleF(k.X + 4, k.Y + 38, k.Width - 8, 16), 14, false, Grau, SfMitte);
        }
        RectangleF feld = new RectangleF(m, m + kopfH + m, bw - 2 * m, bh - kopfH - 3 * m);
        var r = Raster(feld, quer ? 3 : 2, quer ? 2 : 3, m);
        Kachel(g, r[0], "CPU", K(w.Temp, "0", " °C"), "Last " + K(w.Last, "0", " %"), Orange, w.Temp.HasValue && w.Temp.Value >= 85);
        Kachel(g, r[1], "Leistung", K(w.Watt, "0.0", " W"), w.Takt.HasValue ? K(w.Takt / 1000, "0.0", " GHz") : "", Gelb, false);
        Kachel(g, r[2], "RAM", K(w.RamProzent, "0", " %"), K(w.RamGB, "0.0", " GB"), Lila, w.RamProzent.HasValue && w.RamProzent.Value >= 90);
        KachelNetz(g, r[3], w);
        Kachel(g, r[4], "SSD", K(w.SsdTemp, "0", " °C"), "Temperatur", Gruen, w.SsdTemp.HasValue && w.SsdTemp.Value >= 70);
        Kachel(g, r[5], "SSD belegt", K(w.SsdBelegt, "0", " %"), w.SsdFrei.HasValue ? K(w.SsdFrei, "0", " GB frei") : "", Tuerkis, w.SsdBelegt.HasValue && w.SsdBelegt.Value >= 90);
    }
    static RectangleF Innen(RectangleF r, float x, float y) { return new RectangleF(r.X + x, r.Y + y, r.Width - 2 * x, r.Height - 2 * y); }

    static void KachelTitel(Graphics g, RectangleF r, string titel, Color farbe)
    {
        Flaeche(g, r, KachelFarbe, 6);
        using (Brush f = new SolidBrush(farbe)) g.FillRectangle(f, r.X + 6, r.Y + 6, 3, 11);
        Text(g, titel, new RectangleF(r.X + 12, r.Y + 3, r.Width - 14, 16), 12, false, Grau, SfLinks);
    }
    static void Kachel(Graphics g, RectangleF r, string titel, string wert, string unter, Color farbe, bool warnung)
    {
        KachelTitel(g, r, titel, farbe);
        float unterH = unter != "" ? 16 : 0;
        RectangleF wr = new RectangleF(r.X + 4, r.Y + 19, r.Width - 8, r.Height - 21 - unterH);
        Text(g, wert, wr, 36, true, warnung ? Rot : Weiss, SfMitte);
        if (unter != "") Text(g, unter, new RectangleF(r.X + 4, r.Bottom - 18, r.Width - 8, 15), 13, false, Grau, SfMitte);
    }
    static void KachelNetz(Graphics g, RectangleF r, AWerte w)
    {
        KachelTitel(g, r, "Netz", Blau);
        float h = (r.Height - 22) / 2;
        Text(g, "↓ " + Netz(w.Down), new RectangleF(r.X + 4, r.Y + 19, r.Width - 8, h), 20, true, Weiss, SfMitte);
        Text(g, "↑ " + Netz(w.Up), new RectangleF(r.X + 4, r.Y + 19 + h, r.Width - 8, h), 20, true, Weiss, SfMitte);
    }

    // Design 2: Tacho (Rundinstrumente)
    static void Tacho(Graphics g, AWerte w, int bw, int bh, bool quer, bool sek)
    {
        const float m = 3;
        float y = KopfMittig(g, bw, quer, sek);
        RectangleF feld, fuss;
        if (quer) { feld = new RectangleF(m, y, bw - 2 * m, 96); fuss = new RectangleF(m, y + 99, bw - 2 * m, bh - y - 99 - m); }
        else { feld = new RectangleF(m, y, bw - 2 * m, 176); fuss = new RectangleF(m, y + 179, bw - 2 * m, bh - y - 179 - m); }
        var r = Raster(feld, quer ? 4 : 2, quer ? 1 : 2, m);
        Rund(g, r[0], "CPU-Last", Anteil(w.Last, 0, 100), K(w.Last, "0", "%"), Orange);
        Rund(g, r[1], "CPU-Temp.", Anteil(w.Temp, 30, 100), K(w.Temp, "0", "°"), Rosa);
        Rund(g, r[2], "RAM", Anteil(w.RamProzent, 0, 100), K(w.RamProzent, "0", "%"), Lila);
        Rund(g, r[3], "SSD belegt", Anteil(w.SsdBelegt, 0, 100), K(w.SsdBelegt, "0", "%"), Tuerkis);
        string netz = "↓ " + Netz(w.Down) + "  ↑ " + Netz(w.Up);
        if (quer)
        {
            var f = Raster(fuss, 4, 1, m);
            Mini(g, f[0], "Leistung", K(w.Watt, "0.0", " W"));
            Mini(g, f[1], "SSD", K(w.SsdTemp, "0", " °C"));
            Mini(g, new RectangleF(f[2].X, f[2].Y, f[3].Right - f[2].X, f[2].Height), "Netz", netz);
        }
        else
        {
            float h = (fuss.Height - m) / 2;
            var f = Raster(new RectangleF(fuss.X, fuss.Y, fuss.Width, h), 2, 1, m);
            Mini(g, f[0], "Leistung", K(w.Watt, "0.0", " W"));
            Mini(g, f[1], "SSD", K(w.SsdTemp, "0", " °C"));
            Mini(g, new RectangleF(fuss.X, fuss.Y + h + m, fuss.Width, h), "Netz", netz);
        }
    }
    static void Rund(Graphics g, RectangleF r, string titel, float anteil, string wert, Color farbe)
    {
        float d = Math.Min(r.Width, r.Height - 15) - 2;
        float dicke = Math.Max(5, d * 0.12f);
        RectangleF kreis = new RectangleF(r.X + (r.Width - d) / 2 + dicke / 2, r.Y + 1 + dicke / 2, d - dicke, d - dicke);
        using (Pen p = new Pen(Spur, dicke)) { p.StartCap = p.EndCap = LineCap.Round; g.DrawArc(p, kreis, 135, 270); }
        if (anteil > 0.005f)
            using (Pen p = new Pen(Ampel(anteil, farbe), dicke)) { p.StartCap = p.EndCap = LineCap.Round; g.DrawArc(p, kreis, 135, 270 * anteil); }
        float innen = d * 0.62f;
        Text(g, wert, new RectangleF(r.X + (r.Width - innen) / 2, r.Y + 1 + d * 0.30f, innen, d * 0.40f), 30, true, Weiss, SfMitte);
        Text(g, titel, new RectangleF(r.X, r.Y + d - 2, r.Width, 16), 12, false, Grau, SfMitte);
    }
    static void Mini(Graphics g, RectangleF r, string titel, string wert)
    {
        Flaeche(g, r, KachelFarbe, 6);
        float h = r.Height;
        if (h >= 34)
        {
            Text(g, titel, new RectangleF(r.X + 3, r.Y + 2, r.Width - 6, 14), 11, false, Grau, SfMitte);
            Text(g, wert, new RectangleF(r.X + 3, r.Y + 15, r.Width - 6, h - 17), 20, true, Weiss, SfMitte);
        }
        else Text(g, titel + "  " + wert, Innen(r, 4, 3), 16, true, Weiss, SfMitte);
    }

    // Design 3: Balken
    static void Balken(Graphics g, AWerte w, int bw, int bh, bool quer, bool sek)
    {
        const float m = 3;
        float y = KopfMittig(g, bw, quer, sek);
        var zeilen = new List<Tuple<string, string, float, Color>>();
        zeilen.Add(Tuple.Create("CPU-Last", K(w.Last, "0", " %"), Anteil(w.Last, 0, 100), Orange));
        zeilen.Add(Tuple.Create("CPU-Temp.", K(w.Temp, "0", " °C"), Anteil(w.Temp, 30, 100), Rosa));
        zeilen.Add(Tuple.Create("CPU-Takt", K(w.Takt / 1000, "0.0", " GHz"), Anteil(w.Takt, 0, 3600), Gelb));
        zeilen.Add(Tuple.Create("Grafik", K(w.GpuLast, "0", " %"), Anteil(w.GpuLast, 0, 100), Blau));
        zeilen.Add(Tuple.Create("RAM", K(w.RamProzent, "0", " %"), Anteil(w.RamProzent, 0, 100), Lila));
        zeilen.Add(Tuple.Create("SSD belegt", K(w.SsdBelegt, "0", " %"), Anteil(w.SsdBelegt, 0, 100), Tuerkis));
        zeilen.Add(Tuple.Create("Leistung", K(w.Watt, "0.0", " W"), Anteil(w.Watt, 0, 25), Gruen));
        string fuss = "SSD " + K(w.SsdTemp, "0", " °C") + "   ↓ " + Netz(w.Down) + "  ↑ " + Netz(w.Up);
        if (quer)
        {
            var r = Raster(new RectangleF(m, y, bw - 2 * m, bh - y - m), 2, 4, 6);
            for (int i = 0; i < zeilen.Count; i++) { int sp = i < 4 ? 0 : 1, ze = i < 4 ? i : i - 4; Zeile(g, r[ze * 2 + sp], zeilen[i]); }
            RectangleF letzte = r[7];
            Text(g, "↓ " + Netz(w.Down) + "  ↑ " + Netz(w.Up), new RectangleF(letzte.X, letzte.Y, letzte.Width, letzte.Height / 2), 14, false, Weiss, SfLinks);
            Text(g, "SSD " + K(w.SsdTemp, "0", " °C") + "  ·  läuft " + Laufzeit(), new RectangleF(letzte.X, letzte.Y + letzte.Height / 2, letzte.Width, letzte.Height / 2), 12, false, Grau, SfLinks);
        }
        else
        {
            var r = Raster(new RectangleF(m + 2, y, bw - 2 * m - 4, bh - y - 40), 1, zeilen.Count, 3);
            for (int i = 0; i < zeilen.Count; i++) Zeile(g, r[i], zeilen[i]);
            Text(g, "↓ " + Netz(w.Down) + "   ↑ " + Netz(w.Up), new RectangleF(m, bh - 38, bw - 2 * m, 18), 15, true, Weiss, SfMitte);
            Text(g, "SSD " + K(w.SsdTemp, "0", " °C") + "  ·  läuft " + Laufzeit(), new RectangleF(m, bh - 19, bw - 2 * m, 16), 12, false, Grau, SfMitte);
        }
    }
    static void Zeile(Graphics g, RectangleF r, Tuple<string, string, float, Color> z)
    {
        float textH = r.Height - 8;
        Text(g, z.Item1, new RectangleF(r.X, r.Y, r.Width * 0.55f, textH), 14, false, Grau, SfLinks);
        Text(g, z.Item2, new RectangleF(r.X + r.Width * 0.4f, r.Y, r.Width * 0.6f, textH), 20, true, Weiss, SfRechts);
        RectangleF spur = new RectangleF(r.X, r.Bottom - 6, r.Width, 5);
        Flaeche(g, spur, Spur, 2.5f);
        if (z.Item3 > 0.01f) Flaeche(g, new RectangleF(spur.X, spur.Y, Math.Max(5, spur.Width * z.Item3), spur.Height), Ampel(z.Item3, z.Item4), 2.5f);
    }

    // Design 4: Verlauf (Kurven der letzten Minuten)
    static void Verlauf(Graphics g, AWerte w, int bw, int bh, bool quer, bool sek)
    {
        const float m = 3;
        float y = KopfMittig(g, bw, quer, sek);
        var r = Raster(new RectangleF(m, y, bw - 2 * m, bh - y - m), quer ? 3 : 1, quer ? 1 : 3, m);
        Kurve(g, r[0], "CPU-Last", K(w.Last, "0", " %"), vLast, null, 0, 100, Orange, Orange);
        float tmax = Math.Max(70, vTemp.Count > 0 ? vTemp.Max() + 5 : 70);
        Kurve(g, r[1], "CPU-Temp.", K(w.Temp, "0", " °C"), vTemp, null, 30, tmax, Rosa, Rosa);
        float nmax = Math.Max(64 * 1024, Math.Max(vDown.Count > 0 ? vDown.Max() : 0, vUp.Count > 0 ? vUp.Max() : 0) * 1.1f);
        Kurve(g, r[2], "Netz", "↓ " + Netz(w.Down), vDown, vUp, 0, nmax, Blau, Gruen);
    }
    static void Kurve(Graphics g, RectangleF r, string titel, string wert, List<float> a, List<float> b, float min, float max, Color fa, Color fb)
    {
        Flaeche(g, r, KachelFarbe, 6);
        float oben;
        if (r.Width < 140)
        {
            Text(g, titel, new RectangleF(r.X + 6, r.Y + 3, r.Width - 12, 16), 13, false, Grau, SfLinks);
            Text(g, wert, new RectangleF(r.X + 6, r.Y + 19, r.Width - 12, 24), 24, true, Weiss, SfLinks);
            oben = 46;
        }
        else
        {
            Text(g, titel, new RectangleF(r.X + 6, r.Y + 3, r.Width * 0.5f, 18), 13, false, Grau, SfLinks);
            Text(g, wert, new RectangleF(r.X + r.Width * 0.35f, r.Y + 2, r.Width * 0.65f - 6, 22), 20, true, Weiss, SfRechts);
            oben = 27;
        }
        RectangleF p = new RectangleF(r.X + 5, r.Y + oben, r.Width - 10, r.Height - oben - 5);
        using (Pen lin = new Pen(Spur, 1)) { lin.DashStyle = DashStyle.Dot; g.DrawLine(lin, p.X, p.Y + p.Height / 2, p.Right, p.Y + p.Height / 2); }
        Linie(g, p, a, min, max, fa, true);
        if (b != null) Linie(g, p, b, min, max, fb, false);
    }
    static void Linie(Graphics g, RectangleF p, List<float> d, float min, float max, Color farbe, bool fuellen)
    {
        if (d.Count < 2) return;
        float dx = p.Width / (VerlaufLaenge - 1);
        PointF[] pk = new PointF[d.Count];
        for (int i = 0; i < d.Count; i++)
        {
            float x = p.Right - (d.Count - 1 - i) * dx;
            float v = Math.Max(0, Math.Min(1, (d[i] - min) / (max - min)));
            pk[i] = new PointF(x, p.Bottom - v * p.Height);
        }
        if (fuellen)
        {
            var fl = new List<PointF>(pk); fl.Add(new PointF(pk[pk.Length - 1].X, p.Bottom)); fl.Add(new PointF(pk[0].X, p.Bottom));
            using (Brush br = new SolidBrush(Color.FromArgb(70, farbe))) g.FillPolygon(br, fl.ToArray());
        }
        using (Pen pen = new Pen(farbe, 1.6f)) { pen.LineJoin = LineJoin.Round; g.DrawLines(pen, pk); }
    }

    // Design 5: Grossuhr (grosse Uhrzeit, Sekundenbalken, vier kleine Werte)
    static void Grossuhr(Graphics g, AWerte w, int bw, int bh, bool quer, bool sek)
    {
        const float m = 3;
        DateTime n = DateTime.Now;
        RectangleF zeit, balken, datum, chips;
        if (quer) { zeit = new RectangleF(0, 4, bw, 80); balken = new RectangleF(40, 88, bw - 80, 4); datum = new RectangleF(0, 96, bw, 18); chips = new RectangleF(m, 118, bw - 2 * m, bh - 118 - m); }
        else { zeit = new RectangleF(0, 16, bw, 74); balken = new RectangleF(16, 96, bw - 32, 4); datum = new RectangleF(0, 106, bw, 18); chips = new RectangleF(m, 134, bw - 2 * m, bh - 134 - m); }
        TextF(g, "Segoe UI Light", n.ToString("HH:mm"), zeit, quer ? 90 : 76, Weiss, SfMitte, true);
        Flaeche(g, balken, Spur, 2);
        if (sek) Flaeche(g, new RectangleF(balken.X, balken.Y, Math.Max(4, balken.Width * (n.Second + 1) / 60f), balken.Height), Orange, 2);
        Text(g, Datum(true), datum, 15, false, Grau, SfMitte);
        var r = Raster(chips, quer ? 4 : 2, quer ? 1 : 2, m);
        Chip(g, r[0], "CPU", K(w.Temp, "0", " °C"), Orange, w.Temp.HasValue && w.Temp.Value >= 85);
        Chip(g, r[1], "Last", K(w.Last, "0", " %"), Gelb, false);
        Chip(g, r[2], "RAM", K(w.RamProzent, "0", " %"), Lila, w.RamProzent.HasValue && w.RamProzent.Value >= 90);
        Chip(g, r[3], "SSD", K(w.SsdTemp, "0", " °C"), Gruen, w.SsdTemp.HasValue && w.SsdTemp.Value >= 70);
    }
    static void Chip(Graphics g, RectangleF r, string titel, string wert, Color farbe, bool warnung)
    {
        Flaeche(g, r, KachelFarbe, 6);
        using (Brush f = new SolidBrush(farbe)) g.FillRectangle(f, r.X + r.Width / 2 - 8, r.Y + 5, 16, 3);
        Text(g, titel, new RectangleF(r.X + 2, r.Y + 9, r.Width - 4, 15), 12, false, Grau, SfMitte);
        Text(g, wert, new RectangleF(r.X + 3, r.Y + 24, r.Width - 6, r.Height - 27), 28, true, warnung ? Rot : Weiss, SfMitte);
    }

    // Design 6: Analog (Zifferblatt ohne Sekundenzeiger, darunter oder daneben drei Balken)
    static void Analog(Graphics g, AWerte w, int bw, int bh, bool quer)
    {
        DateTime n = DateTime.Now;
        float d = quer ? 158 : 154;
        PointF c = quer ? new PointF(6 + d / 2, bh / 2f) : new PointF(bw / 2f, 6 + d / 2);
        RectangleF kreis = new RectangleF(c.X - d / 2, c.Y - d / 2, d, d);
        using (Brush b = new SolidBrush(KachelFarbe)) g.FillEllipse(b, kreis);
        using (Pen p = new Pen(Spur, 2)) g.DrawEllipse(p, kreis);
        for (int i = 0; i < 60; i++)
        {
            bool lang = i % 5 == 0;
            double a = i * 6 * Math.PI / 180;
            float r1 = d / 2 - 5, r2 = r1 - (lang ? d * 0.09f : d * 0.035f);
            using (Pen p = new Pen(lang ? Weiss : Grau, lang ? 3 : 1))
                g.DrawLine(p, c.X + (float)Math.Sin(a) * r1, c.Y - (float)Math.Cos(a) * r1, c.X + (float)Math.Sin(a) * r2, c.Y - (float)Math.Cos(a) * r2);
        }
        Zeiger(g, c, ((n.Hour % 12) + n.Minute / 60.0) * 30, d * 0.26f, 6, Weiss);
        Zeiger(g, c, n.Minute * 6, d * 0.40f, 4, Weiss);
        using (Brush b = new SolidBrush(Orange)) g.FillEllipse(b, c.X - 5, c.Y - 5, 10, 10);
        TextF(g, "Segoe UI", tage[(int)n.DayOfWeek] + " " + n.Day, new RectangleF(c.X - d * 0.2f, c.Y + d * 0.14f, d * 0.4f, d * 0.13f), 14, Grau, SfMitte);
        var zeilen = new List<Tuple<string, string, float, Color>>();
        zeilen.Add(Tuple.Create("CPU-Last", K(w.Last, "0", " %"), Anteil(w.Last, 0, 100), Orange));
        zeilen.Add(Tuple.Create("CPU-Temp.", K(w.Temp, "0", " °C"), Anteil(w.Temp, 30, 100), Rosa));
        zeilen.Add(Tuple.Create("RAM", K(w.RamProzent, "0", " %"), Anteil(w.RamProzent, 0, 100), Lila));
        zeilen.Add(Tuple.Create("SSD belegt", K(w.SsdBelegt, "0", " %"), Anteil(w.SsdBelegt, 0, 100), Tuerkis));
        RectangleF feld = quer ? new RectangleF(d + 16, 8, bw - d - 22, bh - 16) : new RectangleF(8, d + 16, bw - 16, bh - d - 22);
        var r = Raster(feld, 1, zeilen.Count, 4);
        for (int i = 0; i < zeilen.Count; i++) Zeile(g, r[i], zeilen[i]);
    }
    static void Zeiger(Graphics g, PointF c, double grad, float laenge, float dicke, Color farbe)
    {
        double a = grad * Math.PI / 180;
        using (Pen p = new Pen(farbe, dicke)) { p.StartCap = p.EndCap = LineCap.Round; g.DrawLine(p, c.X, c.Y, c.X + (float)Math.Sin(a) * laenge, c.Y - (float)Math.Cos(a) * laenge); }
    }

    // Design 7: Terminal (gruene Schrift wie auf einer alten Konsole)
    static Color TGruen = Color.FromArgb(51, 255, 102), TDunkel = Color.FromArgb(25, 120, 50), TRot = Color.FromArgb(255, 80, 60);
    static string Ascii(float anteil, int n)
    {
        int k = (int)Math.Round(anteil * n);
        return "[" + new string('#', k) + new string('.', n - k) + "]";
    }
    static string NetzKurz(float? v)
    {
        if (!v.HasValue) return "-";
        double x = v.Value;
        if (x >= 1024 * 1024) return (x / 1024 / 1024).ToString("0.0", de) + "M";
        return (x / 1024).ToString("0", de) + "K";
    }
    static void Terminal(Graphics g, AWerte w, int bw, int bh, bool quer, bool sek)
    {
        DateTime n = DateTime.Now;
        string cursor = (!sek || n.Second % 2 == 0) ? "█" : " ";
        var a = new List<Tuple<string, Color>>();
        a.Add(Tuple.Create(n.ToString(sek ? "HH:mm:ss" : "HH:mm") + "  " + n.ToString("dd.MM."), TGruen));
        a.Add(Tuple.Create("", TGruen));
        a.Add(Tuple.Create("CPU  " + K(w.Temp, "0", "°C").PadLeft(5) + " " + K(w.Last, "0", "%").PadLeft(4), w.Temp.HasValue && w.Temp.Value >= 85 ? TRot : TGruen));
        a.Add(Tuple.Create(Ascii(Anteil(w.Last, 0, 100), 14), TDunkel));
        a.Add(Tuple.Create("TAKT " + K(w.Takt / 1000, "0.0", " GHz"), TGruen));
        a.Add(Tuple.Create("WATT " + K(w.Watt, "0.0", " W"), TGruen));
        a.Add(Tuple.Create("GPU  " + K(w.GpuLast, "0", "%").PadLeft(4), TGruen));
        var b = new List<Tuple<string, Color>>();
        b.Add(Tuple.Create("RAM  " + K(w.RamProzent, "0", "%").PadLeft(4) + " " + K(w.RamGB, "0.0", "G"), w.RamProzent.HasValue && w.RamProzent.Value >= 90 ? TRot : TGruen));
        b.Add(Tuple.Create(Ascii(Anteil(w.RamProzent, 0, 100), 14), TDunkel));
        b.Add(Tuple.Create("SSD  " + K(w.SsdTemp, "0", "°C").PadLeft(5) + " " + K(w.SsdBelegt, "0", "%").PadLeft(4), TGruen));
        b.Add(Tuple.Create("NET ↓" + NetzKurz(w.Down) + " ↑" + NetzKurz(w.Up), TGruen));
        b.Add(Tuple.Create("UP   " + Laufzeit().Replace(" Std", "h").Replace(" Min", "m").Replace(" T", "d"), TGruen));
        b.Add(Tuple.Create("", TGruen));
        b.Add(Tuple.Create("$ " + cursor, TGruen));
        if (quer)
        {
            Konsole(g, a, new RectangleF(6, 4, bw / 2f - 8, bh - 8), 18);
            Konsole(g, b, new RectangleF(bw / 2f + 4, 4, bw / 2f - 8, bh - 8), 18);
        }
        else
        {
            var alle = new List<Tuple<string, Color>>(a); alle.Add(Tuple.Create("", TGruen)); alle.AddRange(b);
            Konsole(g, alle, new RectangleF(6, 6, bw - 10, bh - 10), 18);
        }
    }
    static void Konsole(Graphics g, List<Tuple<string, Color>> zeilen, RectangleF r, int spalten)
    {
        float zh = r.Height / zeilen.Count;
        float s = Math.Min(zh / 1.2f, 30);
        while (s > 7)
        {
            using (Font f = new Font("Consolas", s, FontStyle.Regular, GraphicsUnit.Pixel))
                if (g.MeasureString(new string('0', spalten), f, PointF.Empty, StringFormat.GenericTypographic).Width <= r.Width) break;
            s -= 0.5f;
        }
        using (Font f = new Font("Consolas", s, FontStyle.Regular, GraphicsUnit.Pixel))
            for (int i = 0; i < zeilen.Count; i++)
                using (Brush b = new SolidBrush(zeilen[i].Item2))
                    g.DrawString(zeilen[i].Item1, f, b, new RectangleF(r.X, r.Y + i * zh, r.Width, zh), SfLinks);
    }

    // Design 8: Nacht (dunkles Rot, grosse Uhr ohne Sekunden, sehr wenig Licht)
    static Color NHell = Color.FromArgb(160, 24, 24), NDunkel = Color.FromArgb(90, 14, 14);
    static void Nacht(Graphics g, AWerte w, int bw, int bh, bool quer)
    {
        DateTime n = DateTime.Now;
        string info = "CPU " + K(w.Temp, "0", "°") + "  ·  " + K(w.Last, "0", " %");
        if (quer)
        {
            TextF(g, "Segoe UI Light", n.ToString("HH:mm"), new RectangleF(0, 8, bw, 112), 120, NHell, SfMitte, true);
            Text(g, Datum(false) + "   " + info, new RectangleF(0, 126, bw, 26), 18, false, NDunkel, SfMitte);
        }
        else
        {
            TextF(g, "Segoe UI Light", n.ToString("HH"), new RectangleF(0, 14, bw, 116), 120, NHell, SfMitte, true);
            TextF(g, "Segoe UI Light", n.ToString("mm"), new RectangleF(0, 128, bw, 116), 120, NHell, SfMitte, true);
            Text(g, Datum(false), new RectangleF(0, 256, bw, 22), 17, false, NDunkel, SfMitte);
            Text(g, info, new RectangleF(0, 282, bw, 22), 17, false, NDunkel, SfMitte);
        }
    }

    // Uhr und Datum rechts oben (Querlage, wenn links eine runde Grafik steht)
    static void KopfRechts(Graphics g, float x, int bw, bool sek)
    {
        Zeit(g, Uhr(sek), new RectangleF(x, 2, bw - x - 4, 38), 36, true, Weiss, SfMitte);
        Text(g, Datum(true), new RectangleF(x, 40, bw - x - 4, 17), 14, false, Grau, SfMitte);
    }

    // Design 9: Ringe (CPU-Last, CPU-Temperatur und RAM als Ringe ineinander)
    static void Ringe(Graphics g, AWerte w, int bw, int bh, bool quer, bool sek)
    {
        var werte = new List<Tuple<string, string, float, Color>>();
        werte.Add(Tuple.Create("CPU-Last", K(w.Last, "0", " %"), Anteil(w.Last, 0, 100), Orange));
        werte.Add(Tuple.Create("CPU-Temp.", K(w.Temp, "0", " °C"), Anteil(w.Temp, 30, 100), Rosa));
        werte.Add(Tuple.Create("RAM", K(w.RamProzent, "0", " %"), Anteil(w.RamProzent, 0, 100), Lila));
        RectangleF kreis, liste;
        if (quer)
        {
            kreis = new RectangleF(8, 10, 150, 150);
            KopfRechts(g, 164, bw, sek);
            liste = new RectangleF(170, 62, bw - 176, bh - 66);
        }
        else
        {
            float y = KopfMittig(g, bw, quer, sek);
            kreis = new RectangleF((bw - 150) / 2f, y + 2, 150, 150);
            liste = new RectangleF(8, y + 160, bw - 16, bh - y - 163);
        }
        const float dicke = 13, abst = 3;
        for (int i = 0; i < werte.Count; i++)
        {
            float e = dicke / 2 + i * (dicke + abst);
            RectangleF r = Innen(kreis, e, e);
            Color fa = werte[i].Item4;
            using (Pen p = new Pen(Color.FromArgb(55, fa), dicke)) g.DrawEllipse(p, r);
            float a = werte[i].Item3;
            if (a > 0.005f)
                using (Pen p = new Pen(Ampel(a, fa), dicke)) { p.StartCap = p.EndCap = LineCap.Round; g.DrawArc(p, r, -90, Math.Max(2, 360 * a)); }
        }
        DateTime n = DateTime.Now;
        Text(g, tage[(int)n.DayOfWeek] + " " + n.Day, new RectangleF(kreis.X + kreis.Width / 2 - 24, kreis.Y + kreis.Height / 2 - 10, 48, 20), 15, false, Grau, SfMitte);
        var z = Raster(liste, 1, 3, 3);
        for (int i = 0; i < werte.Count; i++)
        {
            RectangleF r = z[i];
            using (Brush b = new SolidBrush(werte[i].Item4)) g.FillEllipse(b, r.X, r.Y + r.Height / 2 - 5, 10, 10);
            Text(g, werte[i].Item1, new RectangleF(r.X + 16, r.Y, r.Width * 0.55f, r.Height), 14, false, Grau, SfLinks);
            Text(g, werte[i].Item2, new RectangleF(r.X + r.Width * 0.4f, r.Y, r.Width * 0.6f, r.Height), 22, true, Weiss, SfRechts);
        }
    }

    // Design 10: Nadel (zwei Zeigerinstrumente mit Skala und rotem Bereich)
    static void Nadel(Graphics g, AWerte w, int bw, int bh, bool quer, bool sek)
    {
        KopfMittig(g, bw, quer, sek);
        string fuss = "RAM " + K(w.RamProzent, "0", " %") + "   SSD " + K(w.SsdBelegt, "0", " %");
        if (quer)
        {
            Zeigerinstrument(g, new PointF(82, 100), 64, "CPU-Last", Anteil(w.Last, 0, 100), K(w.Last, "0", " %"), Orange);
            Zeigerinstrument(g, new PointF(bw - 82, 100), 64, "CPU-Temp.", Anteil(w.Temp, 30, 100), K(w.Temp, "0", " °C"), Rosa);
            Text(g, fuss + "   ↓ " + Netz(w.Down), new RectangleF(4, 149, bw - 8, 20), 15, false, Weiss, SfMitte);
        }
        else
        {
            Zeigerinstrument(g, new PointF(bw / 2f, 136), 74, "CPU-Last", Anteil(w.Last, 0, 100), K(w.Last, "0", " %"), Orange);
            Zeigerinstrument(g, new PointF(bw / 2f, 246), 60, "CPU-Temp.", Anteil(w.Temp, 30, 100), K(w.Temp, "0", " °C"), Rosa);
            Text(g, fuss, new RectangleF(4, bh - 24, bw - 8, 22), 15, false, Weiss, SfMitte);
        }
    }
    static void Zeigerinstrument(Graphics g, PointF c, float r, string titel, float anteil, string wert, Color farbe)
    {
        RectangleF bogen = new RectangleF(c.X - r + 4, c.Y - r + 4, 2 * r - 8, 2 * r - 8);
        using (Pen p = new Pen(Spur, 7)) g.DrawArc(p, bogen, 180, 180);
        using (Pen p = new Pen(Color.FromArgb(170, Rot), 7)) g.DrawArc(p, bogen, 342, 18);
        if (anteil > 0.005f) using (Pen p = new Pen(Color.FromArgb(150, farbe), 7)) g.DrawArc(p, bogen, 180, 180 * Math.Min(anteil, 0.9f));
        for (int i = 0; i <= 10; i++)
        {
            double a = Math.PI + i * Math.PI / 10;
            bool gross = i % 5 == 0;
            float r1 = r - 12, r2 = r - (gross ? 24 : 18);
            using (Pen p = new Pen(gross ? Weiss : Grau, gross ? 2.5f : 1.5f))
                g.DrawLine(p, c.X + (float)Math.Cos(a) * r1, c.Y + (float)Math.Sin(a) * r1, c.X + (float)Math.Cos(a) * r2, c.Y + (float)Math.Sin(a) * r2);
        }
        double na = Math.PI + anteil * Math.PI;
        using (Pen p = new Pen(Weiss, 3.5f)) { p.StartCap = p.EndCap = LineCap.Round; g.DrawLine(p, c.X, c.Y, c.X + (float)Math.Cos(na) * (r - 16), c.Y + (float)Math.Sin(na) * (r - 16)); }
        using (Brush b = new SolidBrush(farbe)) g.FillEllipse(b, c.X - 6, c.Y - 6, 12, 12);
        Text(g, wert, new RectangleF(c.X - r, c.Y + 6, 2 * r, 27), 28, true, Ampel(anteil, Weiss), SfMitte);
        Text(g, titel, new RectangleF(c.X - r, c.Y + 33, 2 * r, 15), 13, false, Grau, SfMitte);
    }

    // Design 11: Saeulen (Pegelanzeige aus Segmenten, oben orange und rot)
    static void Saeulen(Graphics g, AWerte w, int bw, int bh, bool quer, bool sek)
    {
        var s = new List<Tuple<string, string, float, Color>>();
        s.Add(Tuple.Create("CPU", K(w.Last, "0", "%"), Anteil(w.Last, 0, 100), Orange));
        s.Add(Tuple.Create("Temp", K(w.Temp, "0", "°"), Anteil(w.Temp, 30, 100), Rosa));
        if (quer)
        {
            s.Add(Tuple.Create("GHz", K(w.Takt / 1000, "0.0", ""), Anteil(w.Takt, 0, 3600), Gelb));
            s.Add(Tuple.Create("GPU", K(w.GpuLast, "0", "%"), Anteil(w.GpuLast, 0, 100), Blau));
        }
        s.Add(Tuple.Create("RAM", K(w.RamProzent, "0", "%"), Anteil(w.RamProzent, 0, 100), Lila));
        s.Add(Tuple.Create("SSD", K(w.SsdBelegt, "0", "%"), Anteil(w.SsdBelegt, 0, 100), Tuerkis));
        float y = KopfMittig(g, bw, quer, sek);
        const float wertH = 22, titelH = 17;
        float fussH = quer ? 0 : 26;
        var sp = Raster(new RectangleF(8, y + 2, bw - 16, bh - y - 4 - fussH), s.Count, 1, quer ? 10 : 8);
        for (int i = 0; i < s.Count; i++)
        {
            RectangleF c = sp[i];
            Text(g, s[i].Item2, new RectangleF(c.X - 5, c.Y, c.Width + 10, wertH), 19, true, Weiss, SfMitte);
            RectangleF saeule = new RectangleF(c.X + 2, c.Y + wertH + 3, c.Width - 4, c.Height - wertH - titelH - 6);
            int n = (int)((saeule.Height + 2) / 8);
            int an = (int)Math.Round(s[i].Item3 * n);
            float sh = (saeule.Height - (n - 1) * 2) / n;
            for (int k = 0; k < n; k++)
            {
                float pos = (k + 1f) / n;
                Color fa = k < an ? (pos > 0.9f ? Rot : pos > 0.75f ? Orange : s[i].Item4) : Spur;
                using (Brush b = new SolidBrush(fa)) g.FillRectangle(b, saeule.X, saeule.Bottom - (k + 1) * sh - k * 2, saeule.Width, sh);
            }
            Text(g, s[i].Item1, new RectangleF(c.X - 5, c.Bottom - titelH, c.Width + 10, titelH), 13, false, Grau, SfMitte);
        }
        if (!quer) Text(g, "↓ " + Netz(w.Down) + "   ↑ " + Netz(w.Up), new RectangleF(4, bh - 24, bw - 8, 22), 15, true, Weiss, SfMitte);
    }

    // Design 12: LCD (Ziffern aus sieben Balken in Bernstein, ausgeschaltete Balken ganz schwach sichtbar)
    static Color LcdAn = Color.FromArgb(255, 176, 40), LcdAus = Color.FromArgb(24, 17, 5), LcdText = Color.FromArgb(214, 150, 50);
    static readonly string[] SegMuster = { "abcdef", "bc", "abdeg", "abcdg", "bcfg", "acdfg", "acdefg", "abc", "abcdefg", "abcdfg" };
    static void Lcd(Graphics g, AWerte w, int bw, int bh, bool quer, bool sek)
    {
        DateTime n = DateTime.Now;
        var werte = new List<Tuple<string, string, bool>>();
        werte.Add(Tuple.Create("CPU °C", Seg(w.Temp, "0"), w.Temp.HasValue && w.Temp.Value >= 85));
        werte.Add(Tuple.Create("Last %", Seg(w.Last, "0"), false));
        werte.Add(Tuple.Create("RAM %", Seg(w.RamProzent, "0"), w.RamProzent.HasValue && w.RamProzent.Value >= 90));
        werte.Add(Tuple.Create("SSD %", Seg(w.SsdBelegt, "0"), w.SsdBelegt.HasValue && w.SsdBelegt.Value >= 90));
        if (quer)
        {
            Seg7(g, n.ToString("HH:mm"), new RectangleF(20, 8, bw - 40, 68), LcdAn, LcdAus, StringAlignment.Center);
            Text(g, Datum(true), new RectangleF(0, 80, bw, 18), 15, false, LcdText, SfMitte);
            var r = Raster(new RectangleF(6, 104, bw - 12, bh - 107), 4, 1, 8);
            for (int i = 0; i < 4; i++)
            {
                Text(g, werte[i].Item1, new RectangleF(r[i].X, r[i].Y, r[i].Width, 16), 13, false, LcdText, SfMitte);
                Seg7(g, werte[i].Item2, new RectangleF(r[i].X + 4, r[i].Y + 20, r[i].Width - 8, r[i].Height - 22), werte[i].Item3 ? Rot : LcdAn, LcdAus, StringAlignment.Center);
            }
        }
        else
        {
            Seg7(g, n.ToString("HH:mm"), new RectangleF(6, 10, bw - 12, 58), LcdAn, LcdAus, StringAlignment.Center);
            Text(g, Datum(true), new RectangleF(0, 72, bw, 18), 15, false, LcdText, SfMitte);
            werte.Add(Tuple.Create("Watt", Seg(w.Watt, "0.0"), false));
            var r = Raster(new RectangleF(8, 100, bw - 16, bh - 104), 1, werte.Count, 6);
            for (int i = 0; i < werte.Count; i++)
            {
                using (Pen p = new Pen(LcdAus, 1)) g.DrawLine(p, r[i].X, r[i].Y - 3, r[i].Right, r[i].Y - 3);
                Text(g, werte[i].Item1, new RectangleF(r[i].X, r[i].Y, 66, r[i].Height), 15, false, LcdText, SfLinks);
                Seg7(g, werte[i].Item2, new RectangleF(r[i].X + 70, r[i].Y + 3, r[i].Width - 70, r[i].Height - 6), werte[i].Item3 ? Rot : LcdAn, LcdAus, StringAlignment.Far);
            }
        }
    }
    static string Seg(float? v, string fmt) { return v.HasValue ? v.Value.ToString(fmt, de) : "--"; }
    static float SegBreite(char c, float h) { return c == ':' ? h * 0.22f : (c == ',' || c == '.') ? h * 0.14f : h * 0.52f; }
    // Zeichenkette aus Siebensegment-Ziffern; jede Ziffer hat dieselbe Breite, die Zeile springt also nicht
    static void Seg7(Graphics g, string s, RectangleF r, Color an, Color aus, StringAlignment ausr)
    {
        float h = r.Height, luecke = 0, gesamt = 0;
        while (true)
        {
            luecke = h * 0.1f; gesamt = -luecke;
            foreach (char c in s) gesamt += SegBreite(c, h) + luecke;
            if (gesamt <= r.Width || h < 8) break;
            h -= 1;
        }
        float x = ausr == StringAlignment.Center ? r.X + (r.Width - gesamt) / 2 : ausr == StringAlignment.Far ? r.Right - gesamt : r.X;
        float y = r.Y + (r.Height - h) / 2, dd = h * 0.11f;
        using (Brush b = new SolidBrush(an))
            foreach (char c in s)
            {
                float zb = SegBreite(c, h);
                if (c == ':') { g.FillEllipse(b, x + (zb - dd) / 2, y + h * 0.3f - dd / 2, dd, dd); g.FillEllipse(b, x + (zb - dd) / 2, y + h * 0.7f - dd / 2, dd, dd); }
                else if (c == ',' || c == '.') g.FillEllipse(b, x + (zb - dd) / 2, y + h - dd, dd, dd);
                else Ziffer(g, c, new RectangleF(x, y, zb, h), an, aus);
                x += zb + luecke;
            }
    }
    static void Ziffer(Graphics g, char c, RectangleF r, Color an, Color aus)
    {
        string m = c >= '0' && c <= '9' ? SegMuster[c - '0'] : c == '-' ? "g" : "";
        float t = r.Width * 0.2f, k = t * 0.2f;
        float L = r.X + t / 2, R = r.Right - t / 2, T = r.Y + t / 2, M = r.Y + r.Height / 2, U = r.Bottom - t / 2;
        var seg = new Dictionary<char, PointF[]>();
        seg['a'] = Hor(L + k, R - k, T, t); seg['g'] = Hor(L + k, R - k, M, t); seg['d'] = Hor(L + k, R - k, U, t);
        seg['f'] = Ver(L, T + k, M - k, t); seg['b'] = Ver(R, T + k, M - k, t);
        seg['e'] = Ver(L, M + k, U - k, t); seg['c'] = Ver(R, M + k, U - k, t);
        using (Brush ba = new SolidBrush(an)) using (Brush bo = new SolidBrush(aus))
            foreach (var kv in seg) g.FillPolygon(m.IndexOf(kv.Key) >= 0 ? ba : bo, kv.Value);
    }
    static PointF[] Hor(float x1, float x2, float y, float t)
    {
        return new[] { new PointF(x1, y), new PointF(x1 + t / 2, y - t / 2), new PointF(x2 - t / 2, y - t / 2), new PointF(x2, y), new PointF(x2 - t / 2, y + t / 2), new PointF(x1 + t / 2, y + t / 2) };
    }
    static PointF[] Ver(float x, float y1, float y2, float t)
    {
        return new[] { new PointF(x, y1), new PointF(x + t / 2, y1 + t / 2), new PointF(x + t / 2, y2 - t / 2), new PointF(x, y2), new PointF(x - t / 2, y2 - t / 2), new PointF(x - t / 2, y1 + t / 2) };
    }

    // ---------- Umwandlung in den Speicher des Displays ----------
    // Hochkant-Bild (drehung 0/180) oder Quer-Bild (90/270) auf 320 x 170 drehen, RGB565, hoeheres Byte zuerst.
    static byte[] Roh(Bitmap bild, int dreh, int hell)
    {
        using (Bitmap b = (Bitmap)bild.Clone())
        {
            RotateFlipType t = dreh == 0 ? RotateFlipType.Rotate270FlipNone : dreh == 180 ? RotateFlipType.Rotate90FlipNone : dreh == 90 ? RotateFlipType.Rotate180FlipNone : RotateFlipType.RotateNoneFlipNone;
            b.RotateFlip(t);
            if (b.Width != B || b.Height != H) throw new InvalidOperationException("Bildgroesse passt nicht zur Drehung");
            byte[] aus = new byte[B * H * 2];
            BitmapData d = b.LockBits(new Rectangle(0, 0, B, H), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
            try
            {
                byte[] px = new byte[d.Stride * H];
                Marshal.Copy(d.Scan0, px, 0, px.Length);
                int o = 0;
                for (int y = 0; y < H; y++)
                    for (int x = 0; x < B; x++)
                    {
                        int i = y * d.Stride + x * 4;
                        int r = px[i + 2] * hell / 100, gr = px[i + 1] * hell / 100, bl = px[i] * hell / 100;
                        int v = ((r >> 3) << 11) | ((gr >> 2) << 5) | (bl >> 3);
                        aus[o++] = (byte)(v >> 8);
                        aus[o++] = (byte)(v & 0xFF);
                    }
            }
            finally { b.UnlockBits(d); }
            return aus;
        }
    }

    // ---------- Display ----------
    static HidStream Oeffnen()
    {
        try
        {
            foreach (HidDevice g in DeviceList.Local.GetHidDevices(VID, PID))
            {
                int m = 0; try { m = g.GetMaxOutputReportLength(); } catch { }
                if (m < 4105) continue;
                HidStream s;
                if (g.TryOpen(out s)) { paketLaenge = m; return s; }
            }
        }
        catch (Exception ex) { Log("USB-Suche: " + ex.Message); }
        return null;
    }

    static void Senden(HidStream s, byte[] kopf, byte[] daten, int ab, int anzahl)
    {
        byte[] buf = new byte[paketLaenge];
        Array.Copy(kopf, 0, buf, 1, kopf.Length);
        if (daten != null) Array.Copy(daten, ab, buf, 9, anzahl);
        s.Write(buf);
    }
    static void Ausrichtung(HidStream s, bool quer) { Senden(s, new byte[] { 0x55, 0xA1, 0xF1, (byte)(quer ? 1 : 2), 0, 0, 0, 0 }, null, 0, 0); }
    static void Herzschlag(HidStream s)
    {
        DateTime n = DateTime.Now;
        Senden(s, new byte[] { 0x55, 0xA1, 0xF2, (byte)n.Hour, (byte)n.Minute, (byte)n.Second, 0, 0 }, null, 0, 0);
    }
    static void Bild(HidStream s, byte[] daten)
    {
        for (int i = 0; i < 27; i++)
        {
            int laenge = i < 26 ? 4096 : 2304;
            int off = (i * 4096) & 0xFFFF;
            byte art = (byte)(i == 0 ? 0xF0 : (i == 26 ? 0xF2 : 0xF1));
            Senden(s, new byte[] { 0x55, 0xA3, art, (byte)(i + 1), 0, (byte)(off >> 8), (byte)(off & 0xFF), (byte)(laenge >> 8) }, daten, i * 4096, laenge);
            Thread.Sleep(3);
        }
    }

    // Nur geaenderte Stellen schicken, in Streifen, die zur Lage des Bildes passen:
    // hochkant 'streifen' x bis 170 Pixel (im Speicher senkrecht), quer bis 160 x 'streifen' Pixel (waagrecht).
    // Ein Balken, eine Zeile oder ein Zeiger passt so meist in wenige Pakete und springt nicht stueckweise.
    // Standard 12 (bis 2040 Pixel, baut zuegig auf); 6 haelt jedes Paket unter 1024 Pixeln. Die Firmware quittiert
    // fast volle Pakete aber gelegentlich mit Fehlern (beobachtet im Projekt M-Lietz/acemagic-s1-display).
    // Dazu wird jede Sekunde ein weiterer Streifen aufgefrischt, falls das Display einmal ein Paket verschluckt hat.
    static int auffrischen = 0;
    static void Streifen(HidStream s, byte[] alt, byte[] neu, bool quer)
    {
        foreach (int[] r in StreifenListe(alt, neu, quer)) Rechteck(s, neu, r[0], r[1], r[2], r[3]);
    }
    // Liefert die zu sendenden Rechtecke als { x, y, Breite, Hoehe } im Speicher des Displays.
    internal static List<int[]> StreifenListe(byte[] alt, byte[] neu, bool quer)
    {
        var liste = new List<int[]>();
        int sb = streifen;
        if (!quer)
        {
            for (int x0 = 0; x0 < B; x0 += sb)
            {
                int w = Math.Min(sb, B - x0), ymin = -1, ymax = -1;
                for (int y = 0; y < H; y++)
                {
                    int st = (y * B + x0) * 2;
                    for (int i = 0; i < w * 2; i++) if (alt[st + i] != neu[st + i]) { if (ymin < 0) ymin = y; ymax = y; break; }
                }
                if (ymin >= 0) liste.Add(new[] { x0, ymin, w, ymax - ymin + 1 });
            }
            int n = (B + sb - 1) / sb, k = auffrischen++ % n, kx = k * sb;
            if (!liste.Any(r => r[0] == kx)) liste.Add(new[] { kx, 0, Math.Min(sb, B - kx), H });
        }
        else
        {
            for (int y0 = 0; y0 < H; y0 += sb)
            {
                int h = Math.Min(sb, H - y0);
                for (int hx = 0; hx < B; hx += 160)
                {
                    int xmin = -1, xmax = -1;
                    for (int y = y0; y < y0 + h; y++)
                        for (int x = hx; x < hx + 160; x++)
                        {
                            int st = (y * B + x) * 2;
                            if (alt[st] != neu[st] || alt[st + 1] != neu[st + 1]) { if (xmin < 0 || x < xmin) xmin = x; if (x > xmax) xmax = x; }
                        }
                    if (xmin >= 0) liste.Add(new[] { xmin, y0, xmax - xmin + 1, h });
                }
            }
            int n = ((H + sb - 1) / sb) * 2, k = auffrischen++ % n, ky = (k / 2) * sb, kx = (k % 2) * 160;
            if (!liste.Any(r => r[1] == ky && r[0] >= kx && r[0] < kx + 160)) liste.Add(new[] { kx, ky, 160, Math.Min(sb, H - ky) });
        }
        return liste;
    }
    static void Rechteck(HidStream s, byte[] neu, int x, int y, int w, int h)
    {
        byte[] blk = new byte[w * h * 2];
        for (int r = 0; r < h; r++) Array.Copy(neu, ((y + r) * B + x) * 2, blk, r * w * 2, w * 2);
        Senden(s, new byte[] { 0x55, 0xA2, (byte)(x & 0xFF), (byte)(x >> 8), (byte)(y & 0xFF), (byte)(y >> 8), (byte)w, (byte)h }, blk, 0, blk.Length);
        Thread.Sleep(5);
    }
}
