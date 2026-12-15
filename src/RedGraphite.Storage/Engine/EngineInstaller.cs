using System.Diagnostics;
using System.IO.Compression;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
using RedGraphite.Core.Engine;

namespace RedGraphite.Storage.Engine;

public sealed record EngineInstallResult(
    VpnEngineKind Engine,
    string Version,
    string ExecutablePath,
    string Sha256,
    string ReleaseUrl);

public sealed record EngineInstallStatus(
    VpnEngineKind Engine,
    bool Installed,
    string? Version,
    string? ExecutablePath,
    string? Error);

public sealed class EngineInstaller
{
    private const long MaxArchiveBytes = 120L * 1024 * 1024;
    private const long MaxExpandedBytes = 512L * 1024 * 1024;
    private const int MaxArchiveEntries = 512;
    private readonly HttpClient _http;
    private readonly string _root;

    public EngineInstaller(HttpClient? httpClient = null, string? installRoot = null)
    {
        _http = httpClient ?? new HttpClient { Timeout = TimeSpan.FromMinutes(3) };
        _http.DefaultRequestHeaders.UserAgent.ParseAdd("RED-GRAPHITE-VPN/1.0");
        _root = Path.GetFullPath(installRoot ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "RedGraphite", "engines"));
    }

    public string GetExecutablePath(VpnEngineKind engine)
    {
        var directory = Path.Combine(_root, engine == VpnEngineKind.Xray ? "xray" : "sing-box");
        var fallback = Path.Combine(directory, engine == VpnEngineKind.Xray ? "xray.exe" : "sing-box.exe");
        var manifestPath = Path.Combine(directory, "red-graphite-engine.json");
        if (!File.Exists(manifestPath)) return fallback;
        try
        {
            using var manifest = JsonDocument.Parse(File.ReadAllText(manifestPath));
            if (!manifest.RootElement.TryGetProperty("relativeExecutablePath", out var relativeElement)) return fallback;
            var relative = relativeElement.GetString();
            if (string.IsNullOrWhiteSpace(relative) || Path.IsPathRooted(relative)) return fallback;
            var candidate = Path.GetFullPath(Path.Combine(directory, relative));
            var root = Path.GetFullPath(directory) + Path.DirectorySeparatorChar;
            return candidate.StartsWith(root, StringComparison.OrdinalIgnoreCase) ? candidate : fallback;
        }
        catch { return fallback; }
    }

    public async Task<EngineInstallResult> InstallLatestAsync(
        VpnEngineKind engine, CancellationToken cancellationToken = default)
    {
        if (!OperatingSystem.IsWindows())
            throw new PlatformNotSupportedException("VPN engine installation is supported only on Windows.");
        EnsureWritableDirectory(_root);

        var repository = engine == VpnEngineKind.Xray ? "XTLS/Xray-core" : "SagerNet/sing-box";
        using var releaseResponse = await _http.GetAsync(
            $"https://api.github.com/repos/{repository}/releases/latest",
            HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        releaseResponse.EnsureSuccessStatusCode();

        await using var releaseStream = await releaseResponse.Content.ReadAsStreamAsync(cancellationToken);
        using var release = await JsonDocument.ParseAsync(releaseStream, cancellationToken: cancellationToken);
        var releaseRoot = release.RootElement;
        if (releaseRoot.GetProperty("draft").GetBoolean() ||
            releaseRoot.GetProperty("prerelease").GetBoolean())
            throw new InvalidDataException("The latest engine release is not a stable release.");

        var tag = releaseRoot.GetProperty("tag_name").GetString()
            ?? throw new InvalidDataException("Release tag is missing.");
        var releaseUrl = releaseRoot.GetProperty("html_url").GetString() ?? string.Empty;
        var architecture = GetWindowsArchitecture();
        var assetName = GetAssetName(engine, tag, architecture);
        var asset = releaseRoot.GetProperty("assets").EnumerateArray()
            .FirstOrDefault(x => string.Equals(x.GetProperty("name").GetString(), assetName, StringComparison.Ordinal));
        if (asset.ValueKind == JsonValueKind.Undefined)
            throw new InvalidDataException($"Official release asset '{assetName}' was not found.");

        var digest = asset.TryGetProperty("digest", out var digestElement)
            ? digestElement.GetString() : null;
        if (string.IsNullOrWhiteSpace(digest) || !Regex.IsMatch(digest, "^sha256:[0-9a-fA-F]{64}$"))
            throw new InvalidDataException("The official release does not provide a valid SHA-256 digest.");

        var downloadUrl = asset.GetProperty("browser_download_url").GetString()
            ?? throw new InvalidDataException("Release download URL is missing.");
        if (!Uri.TryCreate(downloadUrl, UriKind.Absolute, out var uri) ||
            uri.Scheme != Uri.UriSchemeHttps ||
            !string.Equals(uri.Host, "github.com", StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("The release asset URL is not an approved HTTPS GitHub URL.");

        var archivePath = Path.Combine(_root, $"{Guid.NewGuid():N}.download");
        var stagePath = Path.Combine(_root, $".stage-{Guid.NewGuid():N}");
        var targetPath = Path.Combine(_root, engine == VpnEngineKind.Xray ? "xray" : "sing-box");
        var backupPath = Path.Combine(_root, $".backup-{Guid.NewGuid():N}");
        try
        {
            using (var response = await _http.GetAsync(uri, HttpCompletionOption.ResponseHeadersRead, cancellationToken))
            {
                response.EnsureSuccessStatusCode();
                if (response.Content.Headers.ContentLength is long length && (length <= 0 || length > MaxArchiveBytes))
                    throw new InvalidDataException("The engine archive exceeds the allowed download size.");
                await using var input = await response.Content.ReadAsStreamAsync(cancellationToken);
                await using var output = new FileStream(archivePath, FileMode.CreateNew, FileAccess.Write, FileShare.None);
                var buffer = new byte[81920];
                long total = 0;
                int read;
                while ((read = await input.ReadAsync(buffer, cancellationToken)) > 0)
                {
                    total += read;
                    if (total > MaxArchiveBytes) throw new InvalidDataException("The engine archive exceeds the allowed download size.");
                    await output.WriteAsync(buffer.AsMemory(0, read), cancellationToken);
                }
            }

            string actualHash;
            await using (var archiveFile = File.OpenRead(archivePath))
                actualHash = Convert.ToHexString(await SHA256.HashDataAsync(archiveFile, cancellationToken)).ToLowerInvariant();
            var expectedHash = digest[7..].ToLowerInvariant();
            if (!CryptographicOperations.FixedTimeEquals(
                    Convert.FromHexString(actualHash), Convert.FromHexString(expectedHash)))
                throw new CryptographicException("Engine archive SHA-256 verification failed.");

            Directory.CreateDirectory(stagePath);
            ExtractSafeArchive(archivePath, stagePath);
            var executableName = engine == VpnEngineKind.Xray ? "xray.exe" : "sing-box.exe";
            var executable = Directory.EnumerateFiles(stagePath, executableName, SearchOption.AllDirectories)
                .FirstOrDefault() ?? throw new InvalidDataException($"Archive does not contain {executableName}.");
            var relativeExecutablePath = Path.GetRelativePath(stagePath, executable);
            var manifest = JsonSerializer.Serialize(new
            {
                engine = engine.ToString(),
                version = tag,
                asset = assetName,
                relativeExecutablePath,
                sha256 = actualHash,
                releaseUrl,
                installedAtUtc = DateTimeOffset.UtcNow
            }, new JsonSerializerOptions { WriteIndented = true });
            await File.WriteAllTextAsync(Path.Combine(stagePath, "red-graphite-engine.json"), manifest, cancellationToken);

            var backupCreated = false;
            if (Directory.Exists(targetPath))
            {
                Directory.Move(targetPath, backupPath);
                backupCreated = true;
            }
            try
            {
                Directory.Move(stagePath, targetPath);
                var finalExecutable = Path.Combine(targetPath, relativeExecutablePath);
                var version = await ReadVersionAsync(finalExecutable, cancellationToken);
                if (string.IsNullOrWhiteSpace(version))
                    throw new InvalidDataException("The installed engine did not return a version.");

                if (backupCreated) Directory.Delete(backupPath, recursive: true);
                return new EngineInstallResult(engine, version, finalExecutable, actualHash, releaseUrl);
            }
            catch
            {
                TryDeleteDirectory(targetPath);
                if (backupCreated && Directory.Exists(backupPath))
                    Directory.Move(backupPath, targetPath);
                throw;
            }
        }
        finally
        {
            TryDeleteFile(archivePath);
            TryDeleteDirectory(stagePath);
            if (Directory.Exists(backupPath) && !Directory.Exists(targetPath))
                Directory.Move(backupPath, targetPath);
            else
                TryDeleteDirectory(backupPath);
        }
    }

    public async Task<EngineInstallStatus> GetStatusAsync(
        VpnEngineKind engine, CancellationToken cancellationToken = default)
    {
        var path = GetExecutablePath(engine);
        if (!File.Exists(path))
            return new EngineInstallStatus(engine, false, null, path, "Движок не установлен.");
        try
        {
            var version = await ReadVersionAsync(path, cancellationToken);
            return new EngineInstallStatus(engine, !string.IsNullOrWhiteSpace(version), version, path,
                string.IsNullOrWhiteSpace(version) ? "Не удалось получить версию движка." : null);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return new EngineInstallStatus(engine, false, null, path, ex.GetType().Name);
        }
    }

    public static bool IsAdministrator()
    {
        if (!OperatingSystem.IsWindows()) return false;
        using var identity = System.Security.Principal.WindowsIdentity.GetCurrent();
        return new System.Security.Principal.WindowsPrincipal(identity)
            .IsInRole(System.Security.Principal.WindowsBuiltInRole.Administrator);
    }

    private static string GetWindowsArchitecture() => RuntimeInformation.ProcessArchitecture switch
    {
        Architecture.X64 => "amd64",
        Architecture.Arm64 => "arm64",
        Architecture.X86 => "386",
        _ => throw new PlatformNotSupportedException($"Unsupported Windows architecture: {RuntimeInformation.ProcessArchitecture}.")
    };

    private static string GetAssetName(VpnEngineKind engine, string tag, string architecture)
    {
        var version = tag.TrimStart('v');
        if (engine == VpnEngineKind.Xray)
            return architecture switch
            {
                "amd64" => "Xray-windows-64.zip",
                "arm64" => "Xray-windows-arm64-v8a.zip",
                "386" => "Xray-windows-32.zip",
                _ => throw new PlatformNotSupportedException()
            };
        return $"sing-box-{version}-windows-{architecture}.zip";
    }

    private static void EnsureWritableDirectory(string path)
    {
        Directory.CreateDirectory(path);
        var probe = Path.Combine(path, $".write-test-{Guid.NewGuid():N}");
        try
        {
            using (new FileStream(probe, FileMode.CreateNew, FileAccess.Write, FileShare.None)) { }
        }
        catch (UnauthorizedAccessException ex)
        {
            throw new UnauthorizedAccessException("Нет прав записи в каталог движков. Выберите доступный каталог или исправьте ACL.", ex);
        }
        finally { TryDeleteFile(probe); }
    }

    public static bool IsSafeArchiveEntry(string destination, string entryName)
    {
        if (string.IsNullOrWhiteSpace(entryName) || Path.IsPathRooted(entryName)) return false;
        var root = Path.GetFullPath(destination) + Path.DirectorySeparatorChar;
        var target = Path.GetFullPath(Path.Combine(destination, entryName.Replace('/', Path.DirectorySeparatorChar)));
        return target.StartsWith(root, StringComparison.OrdinalIgnoreCase);
    }

    private static void ExtractSafeArchive(string archivePath, string destination)
    {
        var root = Path.GetFullPath(destination) + Path.DirectorySeparatorChar;
        using var archive = ZipFile.OpenRead(archivePath);
        if (archive.Entries.Count == 0 || archive.Entries.Count > MaxArchiveEntries)
            throw new InvalidDataException("The engine archive contains an invalid number of entries.");
        long expanded = 0;
        foreach (var entry in archive.Entries)
        {
            if (!IsSafeArchiveEntry(destination, entry.FullName))
                throw new InvalidDataException("The engine archive contains an unsafe path.");
            var unixType = (entry.ExternalAttributes >> 16) & 0xF000;
            if (unixType == 0xA000)
                throw new InvalidDataException("Symbolic links are not allowed in engine archives.");
            var target = Path.GetFullPath(Path.Combine(destination, entry.FullName.Replace('/', Path.DirectorySeparatorChar)));
            if (!target.StartsWith(root, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("The engine archive attempts to write outside its installation directory.");
            if (entry.FullName.EndsWith("/", StringComparison.Ordinal) || entry.FullName.EndsWith("\\", StringComparison.Ordinal))
            {
                Directory.CreateDirectory(target);
                continue;
            }
            expanded += entry.Length;
            if (expanded > MaxExpandedBytes)
                throw new InvalidDataException("The expanded engine archive exceeds the allowed size.");
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            using var input = entry.Open();
            using var output = new FileStream(target, FileMode.CreateNew, FileAccess.Write, FileShare.None);
            var buffer = new byte[81920];
            long entryWritten = 0;
            int read;
            while ((read = input.Read(buffer, 0, buffer.Length)) > 0)
            {
                entryWritten += read;
                if (entryWritten > entry.Length || expanded - entry.Length + entryWritten > MaxExpandedBytes)
                    throw new InvalidDataException("The engine archive expands beyond its declared size.");
                output.Write(buffer, 0, read);
            }
            if (entryWritten != entry.Length)
                throw new InvalidDataException("The engine archive entry size is inconsistent.");
        }
    }

    private static async Task<string?> ReadVersionAsync(string executable, CancellationToken cancellationToken)
    {
        var info = new ProcessStartInfo
        {
            FileName = executable,
            WorkingDirectory = Path.GetDirectoryName(executable)!,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true
        };
        info.ArgumentList.Add("version");
        using var process = Process.Start(info) ?? throw new InvalidOperationException("Engine version process did not start.");
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(15));
        var stdout = process.StandardOutput.ReadToEndAsync(timeout.Token);
        var stderr = process.StandardError.ReadToEndAsync(timeout.Token);
        await process.WaitForExitAsync(timeout.Token);
        var output = (await stdout) + Environment.NewLine + (await stderr);
        if (process.ExitCode != 0) throw new InvalidOperationException("Engine version check failed.");
        return output.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)
            .Select(x => x.Trim()).FirstOrDefault(x => x.Length > 0);
    }

    private static void TryDeleteFile(string path) { try { if (File.Exists(path)) File.Delete(path); } catch { } }
    private static void TryDeleteDirectory(string path) { try { if (Directory.Exists(path)) Directory.Delete(path, recursive: true); } catch { } }
}
