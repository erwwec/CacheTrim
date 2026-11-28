using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Security.Cryptography;
using System.Security.Principal;
using System.Text;
using System.Threading.Tasks;

namespace CacheTrim;

// PhoneBox is a separate third-party application. Never run it with CacheTrim's elevated token.
internal static class PhoneBoxLauncher
{
    internal const string InstallerUrl = "https://github.com/ersinkoc/phonebox/releases/download/v0.9.32/PhoneBox-0.9.32-win-x64-setup.exe";
    internal const string InstallerHash = "27953af1c06fcbca4d88ea56806868d0319ebf6399088cf68ac34c010632b005";
    internal const long MaxInstallerBytes = 65L * 1024 * 1024;
    internal static string InstalledPath => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PhoneBox", "app", "PhoneBoxAgent.exe");

    internal static bool HashMatches(Stream stream, string expected) => string.Equals(Convert.ToHexString(SHA256.HashData(stream)), expected, StringComparison.OrdinalIgnoreCase);
    internal static async Task CopyBoundedAsync(Stream input, Stream output, long limit)
    {
        byte[] buffer = new byte[65536]; long count = 0; int n;
        while ((n = await input.ReadAsync(buffer.AsMemory())) != 0)
        {
            count += n;
            if (count > limit) throw new InvalidDataException("Файл установщика слишком большой.");
            await output.WriteAsync(buffer.AsMemory(0, n));
        }
    }

    internal static async Task StartInstallerAsync()
    {
        if (!OperatingSystem.IsWindows()) throw new PlatformNotSupportedException();
        string root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "CacheTrim-PhoneBox-" + Guid.NewGuid().ToString("N"));
        bool handedOff = false;
        FileStream locked = null;
        try
        {
            // Only admins can replace the file; the desktop user may read and execute it without elevation.
            var acl = new DirectorySecurity();
            acl.SetAccessRuleProtection(true, false);
            foreach (var sid in new[] { new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null), new SecurityIdentifier(WellKnownSidType.LocalSystemSid, null) })
                acl.AddAccessRule(new FileSystemAccessRule(sid, FileSystemRights.FullControl, InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit, PropagationFlags.None, AccessControlType.Allow));
            var user = WindowsIdentity.GetCurrent().User ?? throw new InvalidOperationException("Не удалось определить текущего пользователя.");
            acl.AddAccessRule(new FileSystemAccessRule(user, FileSystemRights.ReadAndExecute | FileSystemRights.Synchronize, InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit, PropagationFlags.None, AccessControlType.Allow));
            new DirectoryInfo(root).Create(acl);
            string installer = Path.Combine(root, "PhoneBox-setup.exe");
            using (var client = new HttpClient { Timeout = TimeSpan.FromMinutes(10) })
            {
                client.DefaultRequestHeaders.UserAgent.ParseAdd("CacheTrim/" + AppInfo.Version);
                using var response = await client.GetAsync(InstallerUrl, HttpCompletionOption.ResponseHeadersRead);
                response.EnsureSuccessStatusCode();
                if (response.Content.Headers.ContentLength is long length && length > MaxInstallerBytes) throw new InvalidDataException("Файл установщика слишком большой.");
                using var input = await response.Content.ReadAsStreamAsync();
                using var output = new FileStream(installer, FileMode.CreateNew, FileAccess.Write, FileShare.None);
                await CopyBoundedAsync(input, output, MaxInstallerBytes);
            }
            locked = new FileStream(installer, FileMode.Open, FileAccess.Read, FileShare.Read);
            if (!HashMatches(locked, InstallerHash)) throw new InvalidDataException("Контрольная сумма установщика не совпала. Запуск отменён.");
            // The verified handle stays locked while the wizard is running. No elevated fallback on failure.
            Process process = StartAsDesktopUser(installer);
            FileStream held = locked; locked = null; handedOff = true;
            _ = Task.Run(async () => { try { await process.WaitForExitAsync(); await Task.Delay(30000); } catch { } finally { process.Dispose(); held.Dispose(); TryDelete(root); } });
        }
        finally { locked?.Dispose(); if (!handedOff) TryDelete(root); }
    }

    internal static void StartInstalled()
    {
        string path = InstalledPath;
        if (!File.Exists(path)) throw new FileNotFoundException("PhoneBox не найден в стандартной папке. Сначала установи его или запусти нестандартную установку через меню «Пуск».");
        using var process = StartAsDesktopUser(path);
    }

    // Use the current desktop shell's non-elevated token, not a command line that inherits our administrator token.
    // Refuse a different account, session, an elevated shell, or any token failure; never fall back to elevated launch.
    private static Process StartAsDesktopUser(string executable)
    {
        IntPtr shell = GetShellWindow();
        if (shell == IntPtr.Zero || GetWindowThreadProcessId(shell, out uint pid) == 0) throw new InvalidOperationException("Не найден обычный рабочий стол Windows. Запусти PhoneBox вручную без администратора.");
        using var explorer = Process.GetProcessById((int)pid);
        if (explorer.SessionId != Process.GetCurrentProcess().SessionId) throw new InvalidOperationException("Рабочий стол находится в другом сеансе.");
        IntPtr token = IntPtr.Zero, primary = IntPtr.Zero, environment = IntPtr.Zero;
        try
        {
            if (!OpenProcessToken(explorer.Handle, 0x0002 | 0x0008, out token)) throw new Win32Exception(Marshal.GetLastWin32Error());
            using var identity = new WindowsIdentity(token);
            using var current = WindowsIdentity.GetCurrent();
            if (identity.User == null || !identity.User.Equals(current.User)) throw new InvalidOperationException("Учётная запись рабочего стола не совпадает с CacheTrim. Запусти PhoneBox вручную.");
            if (!GetTokenInformation(token, 20, out int elevated, sizeof(int), out _) || elevated != 0) throw new InvalidOperationException("Не удалось подтвердить обычные права рабочего стола. Запуск отменён.");
            if (!DuplicateTokenEx(token, 0x0001 | 0x0002 | 0x0008, IntPtr.Zero, 2, 1, out primary)) throw new Win32Exception(Marshal.GetLastWin32Error());
            if (!CreateEnvironmentBlock(out environment, primary, false)) throw new Win32Exception(Marshal.GetLastWin32Error());
            var si = new StartupInfo { cb = Marshal.SizeOf<StartupInfo>(), lpDesktop = @"winsta0\default" };
            var cmd = new StringBuilder("\"" + executable + "\"");
            if (!CreateProcessWithTokenW(primary, 0, executable, cmd, 0x00000400, environment, Path.GetDirectoryName(executable), ref si, out ProcessInformation pi))
                throw new Win32Exception(Marshal.GetLastWin32Error());
            try { return Process.GetProcessById((int)pi.dwProcessId); }
            finally { CloseHandle(pi.hThread); CloseHandle(pi.hProcess); }
        }
        finally { if (environment != IntPtr.Zero) DestroyEnvironmentBlock(environment); if (primary != IntPtr.Zero) CloseHandle(primary); if (token != IntPtr.Zero) CloseHandle(token); }
    }
    private static void TryDelete(string root) { try { if (Directory.Exists(root)) Directory.Delete(root, true); } catch (IOException) { } catch (UnauthorizedAccessException) { } }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] private struct StartupInfo { public int cb; public string lpReserved, lpDesktop, lpTitle; public int dwX, dwY, dwXSize, dwYSize, dwXCountChars, dwYCountChars, dwFillAttribute, dwFlags; public short wShowWindow, cbReserved2; public IntPtr lpReserved2, hStdInput, hStdOutput, hStdError; }
    [StructLayout(LayoutKind.Sequential)] private struct ProcessInformation { public IntPtr hProcess, hThread; public uint dwProcessId, dwThreadId; }
    [DllImport("user32.dll")] private static extern IntPtr GetShellWindow();
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint pid);
    [DllImport("advapi32.dll", SetLastError = true)] private static extern bool OpenProcessToken(IntPtr process, uint desiredAccess, out IntPtr token);
    [DllImport("advapi32.dll", SetLastError = true)] private static extern bool GetTokenInformation(IntPtr token, int kind, out int information, int length, out int returned);
    [DllImport("advapi32.dll", SetLastError = true)] private static extern bool DuplicateTokenEx(IntPtr token, uint access, IntPtr attributes, int level, int type, out IntPtr primary);
    [DllImport("userenv.dll", SetLastError = true)] private static extern bool CreateEnvironmentBlock(out IntPtr environment, IntPtr token, bool inherit);
    [DllImport("userenv.dll")] private static extern bool DestroyEnvironmentBlock(IntPtr environment);
    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)] private static extern bool CreateProcessWithTokenW(IntPtr token, int logonFlags, string application, StringBuilder command, int flags, IntPtr environment, string currentDirectory, ref StartupInfo startup, out ProcessInformation process);
    [DllImport("kernel32.dll")] private static extern bool CloseHandle(IntPtr handle);
}
