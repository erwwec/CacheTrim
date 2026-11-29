using System;
using System.Collections.Generic;
using System.Linq;

namespace DesktopPet;

internal enum PetVoiceCommand { None, Hello, Time, Date, Jump, Secret, Downloads, Desktop }

// Fixed commands only: never pass user speech to a shell or use fuzzy matching.
internal static class VoiceCommandCatalog
{
    private static readonly Dictionary<string, PetVoiceCommand> Commands = new(StringComparer.OrdinalIgnoreCase)
    {
        ["привет клод"] = PetVoiceCommand.Hello,
        ["который час"] = PetVoiceCommand.Time,
        ["сколько времени"] = PetVoiceCommand.Time,
        ["какое сегодня число"] = PetVoiceCommand.Date,
        ["прыгни"] = PetVoiceCommand.Jump,
        ["принеси секрет"] = PetVoiceCommand.Secret,
        ["открой загрузки"] = PetVoiceCommand.Downloads,
        ["покажи рабочий стол"] = PetVoiceCommand.Desktop
    };
    public static string[] Phrases => Commands.Keys.ToArray();
    public static PetVoiceCommand Parse(string? text, float confidence = 1f)
    {
        if (string.IsNullOrWhiteSpace(text) || !float.IsFinite(confidence) || confidence < 0.75f) return PetVoiceCommand.None;
        var normalized = string.Join(" ", text.Trim().Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        return Commands.TryGetValue(normalized, out var command) ? command : PetVoiceCommand.None;
    }
}

// Quick commands must match a complete utterance; unknown words must not be discarded.
// Wake word and emergency stop remain partial-result enabled for responsiveness.
internal static class VoiceCommandRecognition
{
    internal static bool ShouldMatch(bool isFinal, bool finalOnly) => isFinal || !finalOnly;
    internal static string? Normalize(string? text)
    {
        var words = (text ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (words.Length == 0 || words.Any(word => word.Equals("[unk]", StringComparison.OrdinalIgnoreCase))) return null;
        return string.Join(" ", words);
    }
}
