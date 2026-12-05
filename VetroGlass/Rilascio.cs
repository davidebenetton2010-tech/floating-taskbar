// Trascina e rilascia sul pannello: aggiunge il file come nuova casella.
// Rainmeter non accetta file trascinati sulle skin, quindi mentre trascini qualcosa sopra il pannello
// mostriamo una finestra quasi invisibile sopra di esso che riceve il rilascio.
// Tasto destro su un'icona: menu "Elimina", che toglie la casella e fa scalare le successive.
using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

class Rilascio : Form
{
    readonly string _cartellaSkin;   // cartella della skin, con "\" finale
    readonly string _config;         // nome della config Rainmeter, per ricaricarla
    const int MaxCaselle = 24;       // quante caselle ha la skin (Slot in Vetro.ini)
    bool _premuto, _partitoDentro;
    int _rilasciatoDa;

    readonly string _comando;
    readonly ContextMenuStrip _menu = new ContextMenuStrip();
    readonly FileSystemWatcher _watcher;
    int _daEliminare;

    public Rilascio(string iniSkin, string config)
    {
        _cartellaSkin = Path.GetDirectoryName(iniSkin) + "\\";
        _config = config;
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        TopMost = true;
        StartPosition = FormStartPosition.Manual;
        BackColor = System.Drawing.Color.White;
        Opacity = 0.18;               // leggero velo: "rilascia qui"
        AllowDrop = true;
        DragEnter += (s, e) => e.Effect = e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None;
        DragDrop += (s, e) =>
        {
            var files = (string[])e.Data.GetData(DataFormats.FileDrop);
            Task.Run(() => Aggiungi(files));   // il programma da cui trascini aspetta la fine di questo evento
        };

        // tasto destro su un'icona: la skin scrive "Elimina=N" in Comando.ini e noi mostriamo il menu.
        // Il file resta sempre presente perche' !WriteKeyValue di Rainmeter non crea file nuovi.
        _comando = Path.Combine(_cartellaSkin, "Comando.ini");
        File.WriteAllText(_comando, "[Comando]\r\nElimina=0\r\n");
        _menu.Items.Add("Elimina", null, (s, e) => { int n = _daEliminare; Task.Run(() => Elimina(n)); });
        _watcher = new FileSystemWatcher(_cartellaSkin, "Comando.ini") { NotifyFilter = NotifyFilters.LastWrite, EnableRaisingEvents = true };
        _watcher.Changed += (s, e) => BeginInvoke(new Action(LeggiComando));
        CreateHandle();   // serve a BeginInvoke anche se questa finestra non e' mai stata mostrata
    }

    protected override bool ShowWithoutActivation => true;
    protected override CreateParams CreateParams
    {
        get { var cp = base.CreateParams; cp.ExStyle |= 0x80 /* TOOLWINDOW */ | 0x08000000 /* NOACTIVATE */; return cp; }
    }

    void LeggiComando()
    {
        string testo;
        try { testo = File.ReadAllText(_comando); } catch (IOException) { return; }   // Rainmeter sta ancora scrivendo: arrivera' un altro evento
        var m = System.Text.RegularExpressions.Regex.Match(testo, @"Elimina=(\d+)");
        if (!m.Success || m.Groups[1].Value == "0") return;
        _daEliminare = int.Parse(m.Groups[1].Value);
        try { File.WriteAllText(_comando, "[Comando]\r\nElimina=0\r\n"); } catch (IOException) { }   // cosi' un altro clic sulla stessa icona cambia di nuovo il file
        _menu.Show(Cursor.Position);
    }

    // chiamato ogni 30 ms con il rettangolo della skin
    public void Aggiorna(int left, int top, int right, int bottom)
    {
        bool giu = (GetAsyncKeyState(0x01 /* VK_LBUTTON */) & 0x8000) != 0;
        var c = Cursor.Position;

        // il menu non ha il focus (la skin e' di Rainmeter): lo chiudiamo noi se clicchi altrove
        bool destro = (GetAsyncKeyState(0x02 /* VK_RBUTTON */) & 0x8000) != 0;
        if (_menu.Visible && (giu || destro) && !_menu.Bounds.Contains(c)) _menu.Close();

        bool dentro = c.X >= left && c.X < right && c.Y >= top && c.Y < bottom;
        if (giu && !_premuto) _partitoDentro = dentro;   // un trascinamento che parte dal pannello e' un clic o uno spostamento
        _premuto = giu;

        if (giu && dentro && !_partitoDentro)
        {
            _rilasciatoDa = 0;
            if (!Visible) { Bounds = new System.Drawing.Rectangle(left, top, right - left, bottom - top); Show(); }
        }
        else if (Visible && ++_rilasciatoDa > 10) Hide();   // aspetta ~300 ms: il rilascio arriva subito dopo il rilascio del tasto
    }

    void Aggiungi(string[] files)
    {
        string dir = Path.Combine(_cartellaSkin, "Collegamenti");
        Directory.CreateDirectory(dir);
        // Latin1: Rainmeter legge gli .inc non UTF-16 come ANSI
        var righe = File.ReadAllLines(Path.Combine(_cartellaSkin, "Collegamenti.inc"), Encoding.Latin1).ToList();
        bool aggiunto = false;

        foreach (var f in files)
        {
            int n = PrimaCasellaLibera(righe);
            if (n == 0) { System.Media.SystemSounds.Beep.Play(); break; }   // pannello pieno

            string nome = Path.GetFileNameWithoutExtension(f.TrimEnd('\\'));
            string ext = Path.GetExtension(f).ToLowerInvariant();
            string dest;
            if (File.Exists(f) && (ext == ".lnk" || ext == ".url"))
            {
                dest = Unico(Path.Combine(dir, Path.GetFileName(f)));
                File.Copy(f, dest);
            }
            else
            {
                // programmi, cartelle e altri file: non li copiamo, creiamo un collegamento che li apre
                dest = Unico(Path.Combine(dir, nome + ".lnk"));
                CreaCollegamento(dest, f);
            }

            Imposta(righe, "Nome" + n, nome);
            Imposta(righe, "Link" + n, "#CURRENTPATH#Collegamenti\\" + Path.GetFileName(dest));
            aggiunto = true;
        }
        if (aggiunto) Salva(righe);
    }

    // toglie la casella n e fa scalare quelle dopo, cosi' non restano buchi
    void Elimina(int n)
    {
        var righe = File.ReadAllLines(Path.Combine(_cartellaSkin, "Collegamenti.inc"), Encoding.Latin1).ToList();
        string link = Valore(righe, "Link" + n);
        for (int i = n; i < MaxCaselle; i++)
        {
            Imposta(righe, "Nome" + i, Valore(righe, "Nome" + (i + 1)));
            Imposta(righe, "Link" + i, Valore(righe, "Link" + (i + 1)));
        }
        Imposta(righe, "Nome" + MaxCaselle, "");
        Imposta(righe, "Link" + MaxCaselle, "");

        // il collegamento copiato nella cartella della skin non serve piu'; i file altrui non si toccano
        if (link.StartsWith("#CURRENTPATH#", StringComparison.OrdinalIgnoreCase) && !righe.Any(r => r.EndsWith("=" + link)))
            try { File.Delete(_cartellaSkin + link.Substring("#CURRENTPATH#".Length)); } catch { }
        Salva(righe);
    }

    void Salva(System.Collections.Generic.List<string> righe)
    {
        File.WriteAllLines(Path.Combine(_cartellaSkin, "Collegamenti.inc"), righe, Encoding.Latin1);
        Esegui("powershell.exe", $"-NoProfile -ExecutionPolicy Bypass -File \"{_cartellaSkin}Icone.ps1\"");
        string rainmeter = Process.GetProcessesByName("Rainmeter").FirstOrDefault()?.MainModule?.FileName;
        if (rainmeter != null) Esegui(rainmeter, $"!Refresh \"{_config}\"");   // riavvia anche questo programma
    }

    static int PrimaCasellaLibera(System.Collections.Generic.List<string> righe)
    {
        for (int n = 1; n <= MaxCaselle; n++)
            if (Valore(righe, "Nome" + n).Length == 0) return n;
        return 0;
    }

    static string Valore(System.Collections.Generic.List<string> righe, string chiave)
    {
        string r = righe.FirstOrDefault(x => x.StartsWith(chiave + "=", StringComparison.OrdinalIgnoreCase));
        return r == null ? "" : r.Substring(r.IndexOf('=') + 1).Trim();
    }

    static void Imposta(System.Collections.Generic.List<string> righe, string chiave, string valore)
    {
        int i = righe.FindIndex(x => x.StartsWith(chiave + "=", StringComparison.OrdinalIgnoreCase));
        if (i >= 0) righe[i] = chiave + "=" + valore; else righe.Add(chiave + "=" + valore);
    }

    static string Unico(string path)
    {
        string baseName = Path.Combine(Path.GetDirectoryName(path), Path.GetFileNameWithoutExtension(path)), ext = Path.GetExtension(path);
        for (int i = 2; File.Exists(path); i++) path = $"{baseName} ({i}){ext}";
        return path;
    }

    static void CreaCollegamento(string lnk, string target)
    {
        dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
        dynamic s = shell.CreateShortcut(lnk);
        s.TargetPath = target;
        if (File.Exists(target)) s.WorkingDirectory = Path.GetDirectoryName(target);
        s.Save();
    }

    static void Esegui(string exe, string args)
    {
        using var p = Process.Start(new ProcessStartInfo(exe, args) { UseShellExecute = false, CreateNoWindow = true });
        p?.WaitForExit(60000);
    }

    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int vKey);
}
