// S1-Pruefung: einmaliger Test fuer den Acemagic S1.
// 1) schreibt alle Sensorwerte, die LibreHardwareMonitor findet, in S1-Pruefung-Ergebnis.txt
// 2) schickt 60 Sekunden lang ein Testbild aufs Frontdisplay (erst quer, dann hoch)
// 3) beendet sich selbst und oeffnet die Ergebnisdatei (ausser mit /still)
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
using System.Security.Principal;
using System.ServiceProcess;
using System.Text;
using System.Threading;
using HidSharp;
using LibreHardwareMonitor.Hardware;

public class Werte
{
    public float? Temp, Last, Watt, Luefter, RamProzent, RamGB, SsdTemp, Up, Down;
    public string LuefterName = "";
}

public static class Pruefung
{
    const int VID = 0x04D9, PID = 0xFD01;
    const int B = 320, H = 170;
    static StringBuilder log = new StringBuilder();
    static CultureInfo de = new CultureInfo("de-DE");
    static void L(string s) { log.AppendLine(s); }

    [STAThread]
    public static int Main(string[] args)
    {
        bool still = args.Any(a => a.Equals("/still", StringComparison.OrdinalIgnoreCase));
        int dauer = 60;
        foreach (string a in args)
            if (a.StartsWith("/dauer:", StringComparison.OrdinalIgnoreCase)) int.TryParse(a.Substring(7), out dauer);

        string ordner = AppDomain.CurrentDomain.BaseDirectory;
        Computer pc = null;
        try
        {
            L("S1-Pruefung, " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
            L("Windows: " + WindowsVersion());
            L("Administratorrechte: " + (IstAdmin() ? "ja" : "NEIN (Temperaturen und Leistung fehlen dann)"));
            Treiber();
            L("");

            pc = new Computer();
            pc.IsCpuEnabled = true; pc.IsGpuEnabled = true; pc.IsMemoryEnabled = true; pc.IsMotherboardEnabled = true;
            pc.IsControllerEnabled = true; pc.IsNetworkEnabled = true; pc.IsStorageEnabled = true; pc.IsBatteryEnabled = true;
            pc.IsPsuEnabled = true;
            pc.Open();
            AlleAktualisieren(pc); Thread.Sleep(1500); AlleAktualisieren(pc);

            L("===== Alle Sensoren =====");
            foreach (IHardware hw in pc.Hardware) Liste(hw, 0);
            L("");

            Werte w = Lesen(pc);
            L("===== Werte fuers Display =====");
            L("CPU-Temperatur: " + Z(w.Temp, "0.0", " °C"));
            L("CPU-Last:       " + Z(w.Last, "0", " %"));
            L("CPU-Leistung:   " + Z(w.Watt, "0.0", " W"));
            L("Luefter:        " + Z(w.Luefter, "0", " U/min") + (w.LuefterName != "" ? " (" + w.LuefterName + ")" : ""));
            L("Arbeitsspeicher:" + Z(w.RamProzent, "0", " %") + " / " + Z(w.RamGB, "0.0", " GB"));
            L("SSD-Temperatur: " + Z(w.SsdTemp, "0", " °C"));
            L("Netz:           runter " + Netz(w.Down) + ", hoch " + Netz(w.Up));
            L("");

            // Testbilder immer auch als Datei, damit man sie ohne Display ansehen kann
            using (Bitmap q = Zeichnen(w, false, "Testbild QUER")) q.Save(Path.Combine(ordner, "testbild-quer.png"), ImageFormat.Png);
            using (Bitmap h = Zeichnen(w, true, "Testbild HOCH")) h.Save(Path.Combine(ordner, "testbild-hoch.png"), ImageFormat.Png);

            DisplayTest(pc, dauer);
        }
        catch (Exception ex)
        {
            L("FEHLER: " + ex);
        }
        finally
        {
            try { if (pc != null) pc.Close(); } catch { }
        }

        string datei = Path.Combine(ordner, "S1-Pruefung-Ergebnis.txt");
        try { File.WriteAllText(datei, log.ToString(), new UTF8Encoding(true)); }
        catch
        {
            datei = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Desktop), "S1-Pruefung-Ergebnis.txt");
            File.WriteAllText(datei, log.ToString(), new UTF8Encoding(true));
        }
        if (!still) { try { Process.Start("notepad.exe", "\"" + datei + "\""); } catch { } }
        return 0;
    }

    // ---------- Umgebung ----------
    static bool IstAdmin()
    {
        try { return new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator); }
        catch { return false; }
    }

    static string WindowsVersion()
    {
        try
        {
            using (var k = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion"))
                return k.GetValue("ProductName") + " " + k.GetValue("DisplayVersion") + ", Build " + k.GetValue("CurrentBuild");
        }
        catch { return Environment.OSVersion.VersionString; }
    }

    static void Treiber()
    {
        try
        {
            ServiceController[] tr = ServiceController.GetDevices();
            ServiceController p = tr.FirstOrDefault(d => d.ServiceName.Equals("PawnIO", StringComparison.OrdinalIgnoreCase));
            L("PawnIO-Treiber: " + (p == null ? "NICHT installiert (Temperaturen, Leistung, Luefter fehlen dann)" : p.Status.ToString()));
            var wr = tr.Where(d => d.ServiceName.IndexOf("WinRing0", StringComparison.OrdinalIgnoreCase) >= 0).ToList();
            L("WinRing0-Treiber: " + (wr.Count == 0 ? "nicht vorhanden" : string.Join(", ", wr.Select(d => d.ServiceName + " (" + d.Status + ")").ToArray())));
        }
        catch (Exception ex) { L("Treiberpruefung fehlgeschlagen: " + ex.Message); }
    }

    // ---------- Sensoren ----------
    static void AlleAktualisieren(Computer pc)
    {
        foreach (IHardware hw in pc.Hardware) Aktualisieren(hw);
    }
    static void Aktualisieren(IHardware hw)
    {
        try { hw.Update(); } catch { }
        foreach (IHardware s in hw.SubHardware) Aktualisieren(s);
    }
    static IEnumerable<IHardware> Alle(Computer pc)
    {
        var l = new List<IHardware>();
        foreach (IHardware hw in pc.Hardware) Sammeln(hw, l);
        return l;
    }
    static void Sammeln(IHardware hw, List<IHardware> l)
    {
        l.Add(hw);
        foreach (IHardware s in hw.SubHardware) Sammeln(s, l);
    }

    static void Liste(IHardware hw, int ebene)
    {
        string e = new string(' ', ebene);
        L(e + "[" + hw.HardwareType + "] " + hw.Name);
        foreach (ISensor s in hw.Sensors)
            L(e + "  " + s.SensorType + " | " + s.Name + " = " + (s.Value.HasValue ? s.Value.Value.ToString("0.##", de) : "-"));
        foreach (IHardware sub in hw.SubHardware) Liste(sub, ebene + 2);
    }

    static float? Sensor(IHardware hw, SensorType typ, params string[] namen)
    {
        foreach (string n in namen)
            foreach (ISensor s in hw.Sensors)
                if (s.SensorType == typ && s.Name == n && Gut(s.Value)) return s.Value;
        return null;
    }
    static bool Gut(float? v) { return v.HasValue && !float.IsNaN(v.Value) && !float.IsInfinity(v.Value); }

    static Werte Lesen(Computer pc)
    {
        Werte w = new Werte();
        var alle = Alle(pc).ToList();
        foreach (IHardware hw in alle)
        {
            switch (hw.HardwareType)
            {
                case HardwareType.Cpu:
                    if (w.Temp == null) w.Temp = Sensor(hw, SensorType.Temperature, "CPU Package", "Core Max", "Core Average");
                    if (w.Temp == null) w.Temp = hw.Sensors.Where(s => s.SensorType == SensorType.Temperature && Gut(s.Value)).Select(s => s.Value).FirstOrDefault();
                    if (w.Last == null) w.Last = Sensor(hw, SensorType.Load, "CPU Total");
                    if (w.Watt == null) w.Watt = Sensor(hw, SensorType.Power, "CPU Package");
                    break;
                case HardwareType.Memory:
                    if (hw.Name.IndexOf("Virtual", StringComparison.OrdinalIgnoreCase) >= 0) break;
                    if (w.RamProzent == null) w.RamProzent = Sensor(hw, SensorType.Load, "Memory");
                    if (w.RamGB == null) w.RamGB = Sensor(hw, SensorType.Data, "Memory Used");
                    break;
                case HardwareType.Storage:
                    if (w.SsdTemp == null) w.SsdTemp = hw.Sensors.Where(s => s.SensorType == SensorType.Temperature && Gut(s.Value)).Select(s => s.Value).FirstOrDefault();
                    break;
                case HardwareType.Network:
                    float? u = Sensor(hw, SensorType.Throughput, "Upload Speed"), d = Sensor(hw, SensorType.Throughput, "Download Speed");
                    if (u.HasValue) w.Up = (w.Up ?? 0) + u.Value;
                    if (d.HasValue) w.Down = (w.Down ?? 0) + d.Value;
                    break;
            }
            foreach (ISensor s in hw.Sensors)
            {
                if (s.SensorType != SensorType.Fan || !Gut(s.Value)) continue;
                if (w.Luefter == null || (w.Luefter.Value <= 0 && s.Value.Value > 0)) { w.Luefter = s.Value; w.LuefterName = hw.Name + " / " + s.Name; }
            }
        }
        return w;
    }

    static string Z(float? v, string fmt, string einheit) { return v.HasValue ? " " + v.Value.ToString(fmt, de) + einheit : " nicht gefunden"; }
    static string Netz(float? v)
    {
        if (!v.HasValue) return "nicht gefunden";
        double x = v.Value;
        if (x >= 1024 * 1024) return (x / 1024 / 1024).ToString("0.0", de) + " MB/s";
        return (x / 1024).ToString("0", de) + " KB/s";
    }
    static string K(float? v, string fmt, string einheit) { return v.HasValue ? v.Value.ToString(fmt, de) + einheit : "k.A."; }

    // ---------- Zeichnen ----------
    static Color Hg = Color.FromArgb(0, 0, 0), Kachel = Color.FromArgb(28, 28, 32), Grau = Color.FromArgb(150, 150, 160), Weiss = Color.FromArgb(245, 245, 247);
    static Color Orange = Color.FromArgb(255, 159, 10), Blau = Color.FromArgb(10, 132, 255), Gruen = Color.FromArgb(48, 209, 88), Lila = Color.FromArgb(191, 90, 242), Gelb = Color.FromArgb(255, 214, 10), Tuerkis = Color.FromArgb(100, 210, 255);

    static Bitmap Zeichnen(Werte w, bool hoch, string hinweis)
    {
        int bw = hoch ? H : B, bh = hoch ? B : H;
        Bitmap bmp = new Bitmap(bw, bh, PixelFormat.Format32bppArgb);
        using (Graphics g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            g.Clear(Hg);
            int kopf = hoch ? 50 : 34;
            using (Font fz = new Font("Segoe UI Semibold", hoch ? 20f : 18f, FontStyle.Regular, GraphicsUnit.Pixel))
            using (Font fh = new Font("Segoe UI", 11f, FontStyle.Regular, GraphicsUnit.Pixel))
            using (Brush bw1 = new SolidBrush(Weiss))
            using (Brush bg = new SolidBrush(Grau))
            {
                g.DrawString(DateTime.Now.ToString("HH:mm:ss"), fz, bw1, 4, hoch ? 2 : 4);
                SizeF sh = g.MeasureString(hinweis, fh);
                if (hoch) g.DrawString(hinweis, fh, bg, 6, 30);
                else g.DrawString(hinweis, fh, bg, bw - sh.Width - 4, 12);
            }
            var k = new List<Tuple<string, string, string, Color>>();
            k.Add(Tuple.Create("CPU", K(w.Temp, "0", " °C"), "Last " + K(w.Last, "0", " %"), Orange));
            k.Add(Tuple.Create("Leistung", K(w.Watt, "0.0", " W"), "", Gelb));
            k.Add(Tuple.Create("Lüfter", K(w.Luefter, "0", ""), w.Luefter.HasValue ? "U/min" : "", Tuerkis));
            k.Add(Tuple.Create("RAM", K(w.RamProzent, "0", " %"), K(w.RamGB, "0.0", " GB"), Lila));
            k.Add(Tuple.Create("SSD", K(w.SsdTemp, "0", " °C"), "", Gruen));
            k.Add(Tuple.Create("Netz", "↓" + KurzNetz(w.Down), "↑" + KurzNetz(w.Up), Blau));
            int spalten = hoch ? 2 : 3, zeilen = hoch ? 3 : 2, rand = 3;
            float kw = (bw - rand) / (float)spalten, kh = (bh - kopf - rand) / (float)zeilen;
            for (int i = 0; i < k.Count; i++)
            {
                int sp = i % spalten, ze = i / spalten;
                RectangleF r = new RectangleF(rand + sp * kw, kopf + ze * kh, kw - rand, kh - rand);
                KachelMalen(g, r, k[i].Item1, k[i].Item2, k[i].Item3, k[i].Item4, hoch);
            }
        }
        return bmp;
    }

    static string KurzNetz(float? v)
    {
        if (!v.HasValue) return " k.A.";
        double x = v.Value;
        if (x >= 1024 * 1024) return " " + (x / 1024 / 1024).ToString("0.0", de) + " MB/s";
        return " " + (x / 1024).ToString("0", de) + " KB/s";
    }

    static void KachelMalen(Graphics g, RectangleF r, string titel, string wert, string unter, Color farbe, bool hoch)
    {
        using (GraphicsPath p = Rund(r, 6))
        using (Brush b = new SolidBrush(Kachel)) g.FillPath(b, p);
        using (Brush f = new SolidBrush(farbe)) g.FillRectangle(f, r.X + 6, r.Y + 6, 3, 11);
        bool netz = titel == "Netz";
        using (Font ft = new Font("Segoe UI", 11f, FontStyle.Regular, GraphicsUnit.Pixel))
        using (Font fw = new Font("Segoe UI Semibold", netz ? 12f : (hoch ? 22f : 21f), FontStyle.Regular, GraphicsUnit.Pixel))
        using (Font fu = new Font("Segoe UI", netz ? 12f : 11f, netz ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel))
        using (Brush bt = new SolidBrush(Grau))
        using (Brush bw = new SolidBrush(Weiss))
        {
            g.DrawString(titel, ft, bt, r.X + 12, r.Y + 3);
            float y = r.Y + (netz ? 22 : 18);
            g.DrawString(wert, fw, bw, r.X + 5, y);
            if (unter != "")
                g.DrawString(unter, netz ? fw : fu, netz ? bw : bt, r.X + 6, netz ? y + 16 : y + fw.Height - 2);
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

    // Bild in den Speicherblock des Displays wandeln: 320 x 170, RGB565, hoeheres Byte zuerst.
    // Hochkant: Ursprung liegt dann oben rechts, also das 170 x 320-Bild um 90 Grad gegen den Uhrzeigersinn drehen.
    static byte[] Rgb565(Bitmap bild, bool hoch)
    {
        Bitmap b = hoch ? (Bitmap)bild.Clone() : bild;
        if (hoch) b.RotateFlip(RotateFlipType.Rotate270FlipNone);
        byte[] aus = new byte[B * H * 2];
        BitmapData d = b.LockBits(new Rectangle(0, 0, B, H), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
        try
        {
            byte[] px = new byte[d.Stride * H];
            System.Runtime.InteropServices.Marshal.Copy(d.Scan0, px, 0, px.Length);
            int o = 0;
            for (int y = 0; y < H; y++)
                for (int x = 0; x < B; x++)
                {
                    int i = y * d.Stride + x * 4;
                    int bl = px[i], gr = px[i + 1], rt = px[i + 2];
                    int v = ((rt >> 3) << 11) | ((gr >> 2) << 5) | (bl >> 3);
                    aus[o++] = (byte)(v >> 8);
                    aus[o++] = (byte)(v & 0xFF);
                }
        }
        finally { b.UnlockBits(d); if (hoch) b.Dispose(); }
        return aus;
    }

    // ---------- Display ----------
    static int paketLaenge = 4105;

    static void Senden(HidStream s, byte[] kopf, byte[] daten, int ab, int anzahl)
    {
        byte[] buf = new byte[paketLaenge];
        buf[0] = 0; // Report-Nummer
        Array.Copy(kopf, 0, buf, 1, kopf.Length);
        if (daten != null) Array.Copy(daten, ab, buf, 9, anzahl);
        s.Write(buf);
    }
    static void Ausrichtung(HidStream s, bool hoch) { Senden(s, new byte[] { 0x55, 0xA1, 0xF1, (byte)(hoch ? 2 : 1), 0, 0, 0, 0 }, null, 0, 0); }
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

    static void DisplayTest(Computer pc, int dauer)
    {
        L("===== Display =====");
        List<HidDevice> geraete;
        try { geraete = DeviceList.Local.GetHidDevices(VID, PID).ToList(); }
        catch (Exception ex) { L("USB-Geraete konnten nicht gelesen werden: " + ex.Message); return; }
        if (geraete.Count == 0) { L("Display (USB 04D9:FD01) nicht gefunden. Auf einem Rechner ohne S1-Display ist das normal."); return; }
        HidDevice dev = null;
        foreach (HidDevice g in geraete)
        {
            int m = -1; try { m = g.GetMaxOutputReportLength(); } catch { }
            L("Gefunden: " + g.DevicePath + "  (max. Paketlaenge " + m + ")");
            if (m >= 4105 && dev == null) dev = g;
        }
        if (dev == null) { L("Kein passender Zugang mit Paketlaenge 4105 gefunden, Test abgebrochen."); return; }
        paketLaenge = dev.GetMaxOutputReportLength();

        HidStream s;
        if (!dev.TryOpen(out s)) { L("Display gefunden, aber nicht zu oeffnen (laeuft noch ein anderes Programm darauf?)."); return; }
        int bilder = 0, fehler = 0; long ms = 0;
        using (s)
        {
            s.WriteTimeout = 3000;
            Stopwatch gesamt = Stopwatch.StartNew();
            bool hoch = false, umgestellt = false;
            try
            {
                Ausrichtung(s, false); Herzschlag(s);
                while (gesamt.Elapsed.TotalSeconds < dauer)
                {
                    if (!umgestellt && gesamt.Elapsed.TotalSeconds >= dauer / 2.0)
                    {
                        hoch = true; umgestellt = true; Ausrichtung(s, true); L("Umgestellt auf hochkant nach " + (int)gesamt.Elapsed.TotalSeconds + " s");
                    }
                    try
                    {
                        AlleAktualisieren(pc);
                        Werte w = Lesen(pc);
                        Stopwatch sw = Stopwatch.StartNew();
                        using (Bitmap b = Zeichnen(w, hoch, hoch ? "Testbild HOCH" : "Testbild QUER")) Bild(s, Rgb565(b, hoch));
                        ms += sw.ElapsedMilliseconds; bilder++;
                        Herzschlag(s); Thread.Sleep(1000);
                        Herzschlag(s); Thread.Sleep(1000);
                    }
                    catch (Exception ex)
                    {
                        fehler++; L("Sendefehler: " + ex.Message);
                        if (fehler > 5) { L("Zu viele Fehler, Test abgebrochen."); break; }
                        Thread.Sleep(1000);
                    }
                }
                // Abschlussbild
                using (Bitmap b = new Bitmap(B, H))
                using (Graphics g = Graphics.FromImage(b))
                using (Font f = new Font("Segoe UI Semibold", 20f, FontStyle.Regular, GraphicsUnit.Pixel))
                using (Font f2 = new Font("Segoe UI", 13f, FontStyle.Regular, GraphicsUnit.Pixel))
                {
                    g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                    g.Clear(Hg);
                    g.DrawString("Test beendet", f, Brushes.White, 10, 40);
                    g.DrawString("Ergebnis: S1-Pruefung-Ergebnis.txt", f2, new SolidBrush(Grau), 10, 80);
                    Ausrichtung(s, false); Bild(s, Rgb565(b, false)); Herzschlag(s);
                }
            }
            catch (Exception ex) { L("Display-Fehler: " + ex.Message); }
        }
        L("Bilder gesendet: " + bilder + ", Sendefehler: " + fehler + (bilder > 0 ? ", Zeit je Bild: " + (ms / bilder) + " ms" : ""));
        L("Nach dem Test zeigt das Display nach kurzer Zeit eine eigene Meldung, weil kein Lebenszeichen mehr kommt. Das ist normal.");
    }
}
