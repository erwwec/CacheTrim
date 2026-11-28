using CacheTrim;
using System.Security.Cryptography;

static void Require(bool x, string message) { if (!x) throw new Exception(message); }
byte[] data = [1, 2, 3, 4];
string hash = Convert.ToHexString(SHA256.HashData(data));
Require(PhoneBoxLauncher.HashMatches(new MemoryStream(data), hash), "valid hash rejected");
Require(!PhoneBoxLauncher.HashMatches(new MemoryStream(data), new string('0', 64)), "invalid hash accepted");
using (var output = new MemoryStream()) { await PhoneBoxLauncher.CopyBoundedAsync(new MemoryStream(data), output, 4); Require(output.ToArray().SequenceEqual(data), "copy mismatch"); }
bool refused = false;
try { await PhoneBoxLauncher.CopyBoundedAsync(new MemoryStream(data), new MemoryStream(), 3); } catch (InvalidDataException) { refused = true; }
Require(refused, "oversized file accepted");
Require(PhoneBoxLauncher.InstallerUrl.StartsWith("https://github.com/ersinkoc/phonebox/releases/download/", StringComparison.Ordinal), "unexpected URL");
if (args.Contains("--official"))
{
    using var http = new HttpClient { Timeout = TimeSpan.FromMinutes(5) };
    http.DefaultRequestHeaders.UserAgent.ParseAdd("CacheTrim-test");
    using var response = await http.GetAsync(PhoneBoxLauncher.InstallerUrl, HttpCompletionOption.ResponseHeadersRead);
    response.EnsureSuccessStatusCode();
    using var copy = new MemoryStream();
    using var input = await response.Content.ReadAsStreamAsync();
    await PhoneBoxLauncher.CopyBoundedAsync(input, copy, PhoneBoxLauncher.MaxInstallerBytes);
    copy.Position = 0;
    Require(PhoneBoxLauncher.HashMatches(copy, PhoneBoxLauncher.InstallerHash), "official installer hash mismatch");
}
Console.WriteLine("PhoneBox installer checks passed; no external process launched.");
