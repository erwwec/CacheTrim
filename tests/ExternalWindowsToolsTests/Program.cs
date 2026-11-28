using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using CacheTrim;

string root = Path.Combine(Path.GetTempPath(), "CacheTrim-external-test-" + Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(root);
void Require(bool value, string message) { if (!value) throw new Exception(message); }
void Reject(Action action, string label) { try { action(); } catch (InvalidDataException) { return; } throw new Exception("Expected rejection: " + label); }
MemoryStream MakeZip(params (string Name, string Content)[] entries) {
    var stream = new MemoryStream(); using (var zip = new ZipArchive(stream, ZipArchiveMode.Create, true)) {
        foreach (var item in entries) { var entry = zip.CreateEntry(item.Name); using var writer = new StreamWriter(entry.Open()); writer.Write(item.Content); }
    } stream.Position = 0; return stream;
}
try {
    var bytes = Encoding.UTF8.GetBytes("trusted");
    string sha = Convert.ToHexString(SHA256.HashData(bytes));
    Require(ExternalWindowsTools.HashMatches(new MemoryStream(bytes), sha), "Hash should match");
    Require(!ExternalWindowsTools.HashMatches(new MemoryStream(bytes), new string('0', 64)), "Hash mismatch must fail");
    Require(ExternalWindowsTools.SafePath(root, "inside\\sub/file.txt").StartsWith(Path.GetFullPath(root), StringComparison.OrdinalIgnoreCase), "Nested path");
    foreach (var bad in new[] { "../escape", "nested/../../escape", "C:/outside", "/absolute", "a/./b", "a /file" })
        Reject(() => ExternalWindowsTools.SafePath(root, bad), bad);
    var held = new List<FileStream>();
    string good = Path.Combine(root, "good"); Directory.CreateDirectory(good);
    using (var z = MakeZip(("sub\\file.txt", "hello"))) ExternalWindowsTools.ExtractLocked(z, good, held);
    Require(File.ReadAllText(Path.Combine(good, "sub", "file.txt")) == "hello", "Extracted contents");
    ExternalWindowsTools.DisposeLocks(held);
    string badDir = Path.Combine(root, "bad"); Directory.CreateDirectory(badDir);
    using (var z = MakeZip(("../escape.txt", "x"))) Reject(() => ExternalWindowsTools.ExtractLocked(z, badDir, held), "zip traversal");
    Require(!File.Exists(Path.Combine(root, "escape.txt")), "No outside write");
    string dup = Path.Combine(root, "dup"); Directory.CreateDirectory(dup);
    try { using var z = MakeZip(("one.txt", "a"), ("ONE.txt", "b")); Reject(() => ExternalWindowsTools.ExtractLocked(z, dup, held), "duplicate names"); }
    finally { ExternalWindowsTools.DisposeLocks(held); }
    using var input = new MemoryStream(new byte[9]); using var output = new MemoryStream();
    try { await ExternalWindowsTools.CopyBoundedAsync(input, output, 8); throw new Exception("Size limit not enforced"); } catch (InvalidDataException) { }
    foreach (ExternalWindowsTools.Tool tool in Enum.GetValues<ExternalWindowsTools.Tool>()) {
        var def = ExternalWindowsTools.Get(tool);
        Require(def.Url.StartsWith("https://github.com/", StringComparison.Ordinal) && def.Sha256.Length == 64, "Official pinned source");
    }
    if (args.Contains("--official-packages")) {
        using var client = new HttpClient { Timeout = TimeSpan.FromMinutes(10) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("CacheTrim-Tests/1.0");
        foreach (ExternalWindowsTools.Tool tool in Enum.GetValues<ExternalWindowsTools.Tool>()) {
            var def = ExternalWindowsTools.Get(tool);
            using var response = await client.GetAsync(def.Url, HttpCompletionOption.ResponseHeadersRead);
            response.EnsureSuccessStatusCode();
            using var source = await response.Content.ReadAsStreamAsync();
            using var package = new MemoryStream();
            await ExternalWindowsTools.CopyBoundedAsync(source, package, def.MaxBytes);
            package.Position = 0;
            Require(ExternalWindowsTools.HashMatches(package, def.Sha256), "Official package hash: " + def.Name);
            if (!def.IsZip) continue;
            package.Position = 0;
            string unpack = Path.Combine(root, tool.ToString()); Directory.CreateDirectory(unpack);
            try {
                ExternalWindowsTools.ExtractLocked(package, unpack, held);
                Require(File.Exists(ExternalWindowsTools.SafePath(unpack, def.EntryPoint)), "Official entry point: " + def.Name);
            } finally { ExternalWindowsTools.DisposeLocks(held); }
        }
    }
    string emptyError = ExternalWindowsTools.DescribeFailure("test", "загрузка", new Exception(""));
    Require(emptyError.Contains("загрузка") && emptyError.Contains("Система не предоставила описание") && emptyError.Contains("Exception") && emptyError.Contains("0x"), "Empty errors must remain diagnosable");
    if (args.Contains("--preflight")) {
        foreach (var tool in new[] { ExternalWindowsTools.Tool.Win11Debloat, ExternalWindowsTools.Tool.WinUtil }) {
            await ExternalWindowsTools.VerifyPreparationAsync(tool);
            Console.WriteLine("Protected download and preparation passed: " + tool);
        }
    }
    Console.WriteLine("External tool safeguards passed.");
} finally { try { Directory.Delete(root, true); } catch { } }
