using System.Diagnostics;
using System.Security.Cryptography;
using System.Text.Json;

namespace MonitorSwap;

/// <summary>GitHub Releases'taki son sürümü indirip çalışan exe'nin yerine koyar.</summary>
static class Updater
{
    public const string UpdatedArg = "--updated";
    const string LatestUrl = "https://api.github.com/repos/amigohan/MonitorSwap/releases/latest";

    static string Exe => Environment.ProcessPath;
    static string OldExe => Exe + ".old";

    /// <summary>Yeni sürüm kurulduysa true (yeniden başlatmak gerekir), zaten güncelse false döndürür.</summary>
    public static async Task<bool> Run(IProgress<int> progress, CancellationToken cancel)
    {
        using var http = new HttpClient();
        http.DefaultRequestHeaders.UserAgent.ParseAdd("MonitorSwap"); // GitHub bu başlık olmadan reddediyor
        using var doc = JsonDocument.Parse(await http.GetStringAsync(LatestUrl, cancel));
        var latest = Version.Parse(doc.RootElement.GetProperty("tag_name").GetString().TrimStart('v'));
        if (latest <= Version.Parse(Application.ProductVersion)) return false;

        var asset = doc.RootElement.GetProperty("assets").EnumerateArray()
            .First(a => a.GetProperty("name").GetString() == "MonitorSwap.exe");
        string digest = asset.GetProperty("digest").GetString();
        string temp = Exe + ".new";
        try
        {
            using (var resp = await http.GetAsync(asset.GetProperty("browser_download_url").GetString(),
                       HttpCompletionOption.ResponseHeadersRead, cancel))
            {
                resp.EnsureSuccessStatusCode();
                long total = asset.GetProperty("size").GetInt64(), done = 0;
                using var from = await resp.Content.ReadAsStreamAsync(cancel);
                using var to = File.Create(temp);
                var buf = new byte[1 << 20];
                for (int n, last = -1; (n = await from.ReadAsync(buf, cancel)) > 0;)
                {
                    await to.WriteAsync(buf.AsMemory(0, n), cancel);
                    done += n;
                    int percent = (int)(done * 100 / total);
                    if (percent != last) progress.Report(last = percent);
                }
            }
            using (var f = File.OpenRead(temp))
            {
                string hash = "sha256:" + Convert.ToHexString(await SHA256.HashDataAsync(f, cancel));
                if (!hash.Equals(digest, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("İndirilen dosya bozuk, tekrar dene.");
            }
            cancel.ThrowIfCancellationRequested();

            // Çalışan exe silinemez ama adı değiştirilebilir.
            File.Move(Exe, OldExe, overwrite: true);
            try { File.Move(temp, Exe); }
            catch { File.Move(OldExe, Exe); throw; }
        }
        catch
        {
            try { File.Delete(temp); } catch { }
            throw;
        }
        Log.Write($"Güncellendi: {Application.ProductVersion} -> {latest}");
        return true;
    }

    public static void StartNew()
    {
        try { Process.Start(Exe, UpdatedArg); }
        catch (Exception ex) { Log.Write("Yeni sürüm başlatılamadı: " + ex.Message); }
    }

    /// <summary>Önceki güncellemeden kalan eski exe'yi siler; hâlâ kilitliyse sonraki açılışta silinir.</summary>
    public static void CleanUp() => Task.Run(() =>
    {
        try { Thread.Sleep(3000); File.Delete(OldExe); } catch { }
    });
}
