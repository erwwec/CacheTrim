using System;
using System.Linq;
using System.Collections.Generic;
using System.Threading;

namespace DesktopPet;

// One explicitly requested short command; processing is local and never uploaded.
internal sealed class VoiceCommandSession : IDisposable
{
    private readonly OfflineKeywordSession _session;
    private readonly Action<string?, float, string?> _completed;
    private Timer? _timeout;
    private int _finished;
    public IReadOnlyList<string> IgnoredPhrases => _session.SkippedOptionalPhrases;
    public VoiceCommandSession(string[] customPhrases, Action<string?, float, string?> completed)
    {
        _completed = completed;
        var custom = new HashSet<string>(customPhrases, StringComparer.OrdinalIgnoreCase);
        _session = new OfflineKeywordSession(VoiceCommandCatalog.Phrases, text =>
            {
                string? phrase = VoiceCommandRecognition.Normalize(text);
                return phrase != null && (VoiceCommandCatalog.Parse(phrase) != PetVoiceCommand.None || custom.Contains(CustomCommands.NormalizePhrase(phrase)));
            },
            (ok, text) =>
            {
                if (Interlocked.Exchange(ref _finished, 1) != 0) return;
                _completed(ok ? VoiceCommandRecognition.Normalize(text) : null, ok ? 1 : 0, ok ? null : "Микрофон или локальное распознавание остановились.");
            }, customPhrases, finalOnly: true);
    }
    public void Start()
    {
        _session.Start();
        _timeout = new Timer(_ =>
        {
            if (Interlocked.Exchange(ref _finished, 1) == 0) _completed(null, 0, "Команда не распознана за 8 секунд.");
        }, null, TimeSpan.FromSeconds(8), Timeout.InfiniteTimeSpan);
    }
    public void Dispose()
    {
        Interlocked.Exchange(ref _finished, 1);
        _timeout?.Dispose();
        _session.Dispose();
    }
}
