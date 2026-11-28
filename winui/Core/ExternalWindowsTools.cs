using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net.Http;
using System.Security.Cryptography;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Threading;
using System.Threading.Tasks;

namespace CacheTrim;

// Official pinned releases. The hash proves byte identity, not that third-party code is safe.
internal static class ExternalWindowsTools
{
    internal enum Tool { Win11Debloat, WinUtil, Tiny11Builder }
    internal sealed record Definition(string Name, string Url, string Sha256, long MaxBytes, bool IsZip, string EntryPoint);
    internal static Definition Get(Tool tool) => tool switch
    {
        Tool.Win11Debloat => new("Win11Debloat 2026.10.30", "https://github.com/Raphire/Win11Debloat/releases/download/2026.10.30/Win11Debloat.zip", "6830bf501d2740c3317133ac0ecdc2a3ab80ed7f6c83e7f0f20dc66afbf758a7", 5L * 1024 * 1024, true, "Win11Debloat-2026.10.30/Win11Debloat.ps1"),
        Tool.WinUtil => new("WinUtil 26.11.13", "https://github.com/ChrisTitusTech/winutil/releases/download/26.11.13/winutil.ps1", "e9d05a59d564b4fbb61fcfa1a594504a0f81e8d27c787119e72a99b57ddbe66d", 5L * 1024 * 1024, false, "winutil.ps1"),
        Tool.Tiny11Builder => new("Tiny11 Builder 0.2.0 x64", "https://github.com/ntdevlabs/tiny11builder/releases/download/winui-v0.2.0/Tiny11Builder-0.2.0-win-x64.zip", "88f4b958d45b87601b3dbc97c089712a3cedc7820744f980379055de604b5766", 120L * 1024 * 1024, true, "Tiny11Builder-0.2.0-win-x64/Tiny11Builder.exe"),
        _ => throw new ArgumentOutOfRangeException(nameof(tool))
    };

    // Call only after the user has explicitly approved download and launch.
    internal static Task LaunchAsync(Tool tool) => PrepareAndLaunchAsync(tool, true);

    // Test-only preflight uses the same protected download and extraction path but never runs the tool.
    internal static Task VerifyPreparationAsync(Tool tool) => PrepareAndLaunchAsync(tool, false);

    private static async Task PrepareAndLaunchAsync(Tool tool, bool launch)
    {
        var definition = Get(tool);
        if (!OperatingSystem.IsWindows()) throw new PlatformNotSupportedException("Нужна Windows x64.");
        string root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "CacheTrim-External-" + Guid.NewGuid().ToString("N"));
        var locks = new List<FileStream>();
        bool started = false, rootCreated = false;
        string stage = "создание защищённой папки";
        try
        {
            CreateRestrictedDirectory(root);
            rootCreated = true;
            CheckNoReparse(root);
            string package = Path.Combine(root, "download.bin");
            stage = "загрузка пакета";
            using (var client = new HttpClient { Timeout = TimeSpan.FromMinutes(20) })
            {
                client.DefaultRequestHeaders.UserAgent.ParseAdd("CacheTrim/" + AppInfo.Version);
                using var response = await client.GetAsync(definition.Url, HttpCompletionOption.ResponseHeadersRead);
                response.EnsureSuccessStatusCode();
                if (response.Content.Headers.ContentLength is long length && length > definition.MaxBytes)
                    throw new InvalidDataException("Размер загрузки превышает допустимый.");
                using var source = await response.Content.ReadAsStreamAsync();
                using var output = new FileStream(package, FileMode.CreateNew, FileAccess.Write, FileShare.None);
                await CopyBoundedAsync(source, output, definition.MaxBytes);
            }
            stage = "проверка контрольной суммы";
            using (var archive = new FileStream(package, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                if (!HashMatches(archive, definition.Sha256)) throw new InvalidDataException("Контрольная сумма не совпала. Запуск отменён.");
                archive.Position = 0;
                stage = "подготовка файлов";
                string extract = Path.Combine(root, "files");
                Directory.CreateDirectory(extract);
                CheckNoReparse(extract);
                if (definition.IsZip) ExtractLocked(archive, extract, locks);
                else
                {
                    string destination = Path.Combine(extract, definition.EntryPoint);
                    CopyAndLock(archive, destination, locks, definition.MaxBytes);
                }
                string executable = SafePath(extract, definition.EntryPoint);
                if (!File.Exists(executable)) throw new InvalidDataException("В пакете отсутствует программа запуска.");
                CheckNoReparse(Path.GetDirectoryName(executable)!);
                if (!launch) return; // Tests verify preparation only; external tools are not executed.
                stage = "запуск программы";
                ProcessStartInfo start;
                if (executable.EndsWith(".ps1", StringComparison.OrdinalIgnoreCase))
                {
                    start = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "WindowsPowerShell", "v1.0", "powershell.exe"));
                    start.ArgumentList.Add("-NoProfile"); start.ArgumentList.Add("-ExecutionPolicy"); start.ArgumentList.Add("Bypass");
                    start.ArgumentList.Add("-File"); start.ArgumentList.Add(executable);
                }
                else start = new ProcessStartInfo(executable);
                start.WorkingDirectory = Path.GetDirectoryName(executable)!;
                start.UseShellExecute = false;
                Process process = Process.Start(start) ?? throw new InvalidOperationException("Не удалось запустить инструмент.");
                started = true;
                _ = Task.Run(async () => {
                    try { await process.WaitForExitAsync(); }
                    finally { process.Dispose(); DisposeLocks(locks); TryDelete(root); }
                });
            }
        }
        catch (Exception ex)
        {
            throw new InvalidOperationException(DescribeFailure(definition.Name, stage, ex), ex);
        }
        finally { if (!started) { DisposeLocks(locks); if (rootCreated) TryDelete(root); } }
    }

    internal static string DescribeFailure(string name, string stage, Exception error)
    {
        string detail = string.IsNullOrWhiteSpace(error.Message) ? "Система не предоставила описание." : error.Message.Trim();
        return $"Не удалось открыть {name}. Этап: {stage}.\n{detail}\nТип: {error.GetType().Name}; код: 0x{unchecked((uint)error.HResult):X8}.";
    }

    internal static async Task CopyBoundedAsync(Stream source, Stream output, long maxBytes)
    {
        var buffer = new byte[65536]; long total = 0; int n;
        while ((n = await source.ReadAsync(buffer.AsMemory())) > 0)
        {
            total += n;
            if (total > maxBytes) throw new InvalidDataException("Размер загрузки превышает допустимый.");
            await output.WriteAsync(buffer.AsMemory(0, n));
        }
    }
    internal static bool HashMatches(Stream source, string expected) =>
        string.Equals(Convert.ToHexString(SHA256.HashData(source)), expected, StringComparison.OrdinalIgnoreCase);

    internal static string SafePath(string root, string name)
    {
        string normalized = name.Replace('\\', '/');
        if (string.IsNullOrWhiteSpace(normalized) || normalized.StartsWith('/') || normalized.Contains(':') || normalized.Contains('\0'))
            throw new InvalidDataException("Недопустимый путь в архиве.");
        string[] parts = normalized.Split('/', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 0 || parts.Any(p => p == "." || p == ".." || p.EndsWith('.') || p.EndsWith(' ')))
            throw new InvalidDataException("Недопустимый путь в архиве.");
        string prefix = Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
        string path = Path.GetFullPath(Path.Combine(root, Path.Combine(parts)));
        if (!path.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("Путь выходит за пределы каталога.");
        return path;
    }

    internal static void ExtractLocked(Stream source, string root, List<FileStream> held)
    {
        using var zip = new ZipArchive(source, ZipArchiveMode.Read, leaveOpen: true);
        if (zip.Entries.Count > 2000) throw new InvalidDataException("Слишком много файлов в архиве.");
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        long total = 0;
        foreach (var entry in zip.Entries)
        {
            string name = entry.FullName.Replace('\\', '/');
            bool directory = name.EndsWith('/');
            string trimmed = name.TrimEnd('/');
            string target = SafePath(root, trimmed);
            if (!seen.Add(target)) throw new InvalidDataException("Повторяющийся путь в архиве.");
            int unixMode = (entry.ExternalAttributes >> 16) & 0xF000;
            if (unixMode == 0xA000 || (entry.ExternalAttributes & (int)FileAttributes.ReparsePoint) != 0)
                throw new InvalidDataException("Ссылки в архиве не поддерживаются.");
            if (directory) { Directory.CreateDirectory(target); CheckNoReparse(target); continue; }
            total = checked(total + entry.Length);
            if (entry.Length > 300L * 1024 * 1024 || total > 600L * 1024 * 1024)
                throw new InvalidDataException("Распакованный архив слишком велик.");
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            CheckNoReparse(Path.GetDirectoryName(target)!);
            using var input = entry.Open();
            CopyAndLock(input, target, held, entry.Length);
        }
    }

    private static void CopyAndLock(Stream source, string destination, List<FileStream> held, long maxBytes)
    {
        byte[] expected;
        using (var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256))
        using (var output = new FileStream(destination, FileMode.CreateNew, FileAccess.Write, FileShare.None))
        {
            byte[] buffer = new byte[65536]; long total = 0; int n;
            while ((n = source.Read(buffer, 0, buffer.Length)) > 0)
            {
                total += n; if (total > maxBytes) throw new InvalidDataException("Файл превышает допустимый размер.");
                hash.AppendData(buffer, 0, n); output.Write(buffer, 0, n);
            }
            output.Flush(true); expected = hash.GetHashAndReset();
        }
        var locked = new FileStream(destination, FileMode.Open, FileAccess.Read, FileShare.Read);
        try
        {
            if (!CryptographicOperations.FixedTimeEquals(SHA256.HashData(locked), expected)) throw new InvalidDataException("Файл изменился при распаковке.");
            locked.Position = 0; held.Add(locked);
        }
        catch { locked.Dispose(); throw; }
    }
    // A normal user process must not be able to replace a file that an elevated tool will load.
    // Create the randomized directory with a non-inheriting Administrators/SYSTEM ACL.
    private static void CreateRestrictedDirectory(string root)
    {
        if (Directory.Exists(root) || File.Exists(root)) throw new IOException("Временный каталог уже существует.");
        var security = new DirectorySecurity();
        security.SetAccessRuleProtection(isProtected: true, preserveInheritance: false);
        foreach (var sid in new[] { new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null), new SecurityIdentifier(WellKnownSidType.LocalSystemSid, null) })
            security.AddAccessRule(new FileSystemAccessRule(sid, FileSystemRights.FullControl, InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit, PropagationFlags.None, AccessControlType.Allow));
        new DirectoryInfo(root).Create(security);
        CheckNoReparse(root);
    }
    private static void CheckNoReparse(string path)
    {
        for (DirectoryInfo? d = new DirectoryInfo(Path.GetFullPath(path)); d != null; d = d.Parent)
            if ((d.Attributes & FileAttributes.ReparsePoint) != 0) throw new InvalidDataException("Каталог содержит ссылку или точку повторной обработки.");
    }
    internal static void DisposeLocks(List<FileStream> held) { foreach (var item in held) item.Dispose(); held.Clear(); }
    private static void TryDelete(string root) { try { Directory.Delete(root, true); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
}
