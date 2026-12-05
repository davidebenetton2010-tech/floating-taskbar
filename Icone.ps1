# Estrae l'icona di ogni LinkN in Collegamenti.inc e la salva in Icone\N.png (96x96, come le icone del desktop)
Add-Type -AssemblyName System.Drawing
Add-Type -ReferencedAssemblies System.Drawing -TypeDefinition @'
using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Text;

public static class IconaShell {
    [ComImport, Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IShellItemImageFactory { void GetImage(SIZE size, int flags, out IntPtr phbm); }
    [StructLayout(LayoutKind.Sequential)] struct SIZE { public int cx, cy; }
    [DllImport("shell32.dll", CharSet = CharSet.Unicode, PreserveSig = false)]
    static extern void SHCreateItemFromParsingName(string path, IntPtr pbc, [MarshalAs(UnmanagedType.LPStruct)] Guid riid, out IShellItemImageFactory item);
    [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr h);
    [DllImport("shlwapi.dll", CharSet = CharSet.Unicode)]
    static extern int AssocQueryString(int flags, int str, string assoc, string extra, StringBuilder outStr, ref uint outLen);

    // 2 = ASSOCSTR_EXECUTABLE: l'exe che apre un protocollo (es. https -> browser)
    public static string ProgrammaPer(string protocollo) {
        var sb = new StringBuilder(1024); uint len = 1024;
        return AssocQueryString(0, 2, protocollo, "open", sb, ref len) == 0 ? sb.ToString() : null;
    }

    // Stessa icona che mostra Esplora file (gestisce .lnk, .url, exe, cartelle), senza la freccina dei collegamenti
    public static void Salva(string path, string png, int px) {
        IShellItemImageFactory f;
        SHCreateItemFromParsingName(path, IntPtr.Zero, typeof(IShellItemImageFactory).GUID, out f);
        IntPtr hbm;
        f.GetImage(new SIZE { cx = px, cy = px }, 0x4 /* SIIGBF_ICONONLY */, out hbm);
        try {
            using (var b = Image.FromHbitmap(hbm)) {
                // FromHbitmap perde la trasparenza: ricopia i pixel come ARGB
                var d = b.LockBits(new Rectangle(0, 0, b.Width, b.Height), ImageLockMode.ReadOnly, b.PixelFormat);
                using (var a = new Bitmap(b.Width, b.Height, d.Stride, PixelFormat.Format32bppArgb, d.Scan0))
                    a.Save(png, ImageFormat.Png);
                b.UnlockBits(d);
            }
        } finally { DeleteObject(hbm); }
    }
}
'@

$dir = $PSScriptRoot
$out = Join-Path $dir 'Icone'
New-Item -ItemType Directory -Force $out | Out-Null

$links = @{}
foreach ($riga in Get-Content (Join-Path $dir 'Collegamenti.inc')) {
    if ($riga -match '^Link(\d+)=(.*)$') { $links[[int]$Matches[1]] = $Matches[2].Trim() }
}

# Usate = ultima casella con un nome: la skin dimensiona il vetro sulle righe davvero usate
$incPath = Join-Path $dir 'Collegamenti.inc'
$righe = @(Get-Content $incPath)
$usate = 0
foreach ($riga in $righe) { if ($riga -match '^Nome(\d+)=\s*\S') { $usate = [Math]::Max($usate, [int]$Matches[1]) } }
$righe = @($righe | Where-Object { $_ -notmatch '^Usate=' }) + "Usate=$usate"
Set-Content $incPath $righe   # ANSI, come lo legge Rainmeter

foreach ($n in $links.Keys) {
    $png = Join-Path $out "$n.png"
    Remove-Item $png -ErrorAction SilentlyContinue
    $link = [Environment]::ExpandEnvironmentVariables($links[$n].Replace('#CURRENTPATH#', "$dir\"))  # stessa variabile che usa Rainmeter
    if (-not $link) { continue }

    if (Test-Path -LiteralPath $link) { $file = $link }
    elseif ($link -match '^([a-z][a-z0-9+.-]*)://') { $file = [IconaShell]::ProgrammaPer($Matches[1]) }  # siti web e simili
    else { $file = (Get-Command $link -ErrorAction SilentlyContinue).Source }                      # es. notepad.exe

    if (-not $file) { continue }
    try { [IconaShell]::Salva($file, $png, 96) } catch { Write-Warning "Icona $n non trovata per $link" }
}
