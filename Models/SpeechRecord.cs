using System;

namespace YMH219.SpeechApp.Models;

/// <summary>
/// Domain entity representing a single Text-to-Speech or Speech-to-Text operation record.
/// </summary>
public class SpeechRecord
{
    public Guid Id { get; }
    public SpeechDirection Direction { get; }
    public string Text { get; private set; }
    public string Language { get; private set; }
    public string? VoiceName { get; private set; }
    public string? AudioFilePath { get; private set; }
    public SupportedSpeechPlatform Platform { get; }
    public DateTimeOffset CreatedAt { get; }
    public TimeSpan? Duration { get; private set; }
    public bool IsSuccess { get; private set; }
    public string? ErrorMessage { get; private set; }

    public string FormattedTimestamp => CreatedAt.ToString("HH:mm:ss");

    public string TimestampedText => $"[{FormattedTimestamp}] {Text}";

    public string SummaryLine
    {
        get
        {
            var modeLabel = Direction == SpeechDirection.TextToSpeech ? "TTS" : "STT";
            var status = IsSuccess ? "OK" : "HATA";
            return $"[{FormattedTimestamp}] [{modeLabel} • {Platform} • {status}] {Text}";
        }
    }

    public SpeechRecord(
        SpeechDirection direction,
        string text,
        SupportedSpeechPlatform platform,
        string language = "tr-TR",
        string? voiceName = null,
        string? audioFilePath = null)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            throw new ArgumentException("Metin boş olamaz.", nameof(text));
        }

        Id = Guid.NewGuid();
        Direction = direction;
        Text = text.Trim();
        Platform = platform;
        Language = string.IsNullOrWhiteSpace(language) ? "tr-TR" : language.Trim();
        VoiceName = voiceName;
        AudioFilePath = audioFilePath;
        CreatedAt = DateTimeOffset.Now;
        IsSuccess = true;
    }

    public void MarkCompleted(TimeSpan? duration = null, string? audioFilePath = null)
    {
        Duration = duration;
        if (!string.IsNullOrWhiteSpace(audioFilePath))
        {
            AudioFilePath = audioFilePath;
        }

        IsSuccess = true;
        ErrorMessage = null;
    }

    public void MarkFailed(string errorMessage)
    {
        IsSuccess = false;
        ErrorMessage = string.IsNullOrWhiteSpace(errorMessage)
            ? "Bilinmeyen bir hata oluştu."
            : errorMessage.Trim();
    }

    public override string ToString() => SummaryLine;
}
