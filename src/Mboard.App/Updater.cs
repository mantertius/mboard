using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Reflection;
using System.Text.Json;
using System.Threading.Tasks;
using Mboard.Engine;

namespace Mboard.App;

public sealed record ReleaseInfo(string Tag, string DownloadUrl, string PageUrl);

/// <summary>Procura versão nova nas releases do GitHub e se atualiza trocando o próprio .exe.</summary>
public static class Updater
{
    public const string Repo = "mantertius/mboard";
    private const string AssetName = "mboard4win.exe";

    private static readonly HttpClient Http = CreateClient();

    private static HttpClient CreateClient()
    {
        var c = new HttpClient { Timeout = TimeSpan.FromMinutes(5) };
        c.DefaultRequestHeaders.UserAgent.ParseAdd("mboard4win-updater");
        c.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
        return c;
    }

    public static Version Current =>
        VersionCheck.Normalize(Assembly.GetExecutingAssembly().GetName().Version ?? new Version(0, 0, 0));

    /// <summary>A release mais nova, se for mais nova que esta e não tiver sido pulada.</summary>
    public static async Task<ReleaseInfo?> CheckAsync(string? skipped)
    {
        using var resp = await Http.GetAsync($"https://api.github.com/repos/{Repo}/releases/latest").ConfigureAwait(false);
        if (!resp.IsSuccessStatusCode) return null;
        using var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync().ConfigureAwait(false));
        var root = doc.RootElement;
        string? tag = root.GetProperty("tag_name").GetString();
        if (!VersionCheck.IsNewer(tag, Current, skipped)) return null;
        string page = root.TryGetProperty("html_url", out var h) ? h.GetString() ?? "" : "";
        var asset = root.GetProperty("assets").EnumerateArray()
            .FirstOrDefault(a => string.Equals(a.GetProperty("name").GetString(), AssetName, StringComparison.OrdinalIgnoreCase));
        if (asset.ValueKind != JsonValueKind.Object) return null;
        return new ReleaseInfo(tag!, asset.GetProperty("browser_download_url").GetString()!, page);
    }

    /// <summary>Baixa a versão nova e agenda a troca do .exe para quando este fechar.
    /// Quem chama encerra o programa logo depois.</summary>
    public static async Task InstallAsync(ReleaseInfo release)
    {
        string exe = Environment.ProcessPath ?? throw new InvalidOperationException("Caminho do programa desconhecido.");
        string dir = Path.Combine(Path.GetTempPath(), "mboard4win-update");
        Directory.CreateDirectory(dir);
        string fresh = Path.Combine(dir, AssetName);

        using (var resp = await Http.GetAsync(release.DownloadUrl, HttpCompletionOption.ResponseHeadersRead).ConfigureAwait(false))
        {
            resp.EnsureSuccessStatusCode();
            await using var fs = File.Create(fresh);
            await resp.Content.CopyToAsync(fs).ConfigureAwait(false);
        }
        if (new FileInfo(fresh).Length < 1_000_000) throw new InvalidOperationException("Download incompleto.");

        // Espera este processo sair, troca o arquivo e abre a versão nova.
        string script = Path.Combine(dir, "atualizar.cmd");
        int pid = Environment.ProcessId;
        File.WriteAllText(script,
            "@echo off\r\n" +
            ":espera\r\n" +
            $"tasklist /FI \"PID eq {pid}\" | find \"{pid}\" >nul && (timeout /t 1 /nobreak >nul & goto espera)\r\n" +
            $"copy /Y \"{fresh}\" \"{exe}\" >nul\r\n" +
            $"start \"\" \"{exe}\"\r\n");
        Process.Start(new ProcessStartInfo("cmd.exe", $"/c \"{script}\"")
        {
            CreateNoWindow = true,
            UseShellExecute = false,
            WindowStyle = ProcessWindowStyle.Hidden,
        });
    }
}
