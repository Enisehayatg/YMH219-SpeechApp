using System;
using System.Collections.Generic;
using System.Diagnostics;
using YMH219.SpeechApp.Models;

namespace YMH219.SpeechApp.Services;

/// <summary>
/// Abstract base class providing cross-platform detection, validation,
/// process lifecycle helpers, and shared history tracking for speech services.
/// </summary>
public abstract class CrossPlatformSpeechService
{
    private readonly List<SpeechRecord> _records = new();

    /// <summary>
    /// Gets the current operating system platform detected at runtime.
    /// </summary>
    public SupportedSpeechPlatform CurrentPlatform { get; }

    /// <summary>
    /// Gets the human-readable description of the platform backend used by this service.
    /// </summary>
    public abstract string EngineName { get; }

    /// <summary>
    /// Gets a read-only view of all speech operations recorded by this service.
    /// </summary>
    public IReadOnlyList<SpeechRecord> Records => _records.AsReadOnly();

    protected CrossPlatformSpeechService()
    {
        CurrentPlatform = DetectPlatform();
    }

    /// <summary>
    /// Detects whether the application is running on macOS, Windows, or an unsupported OS.
    /// </summary>
    protected static SupportedSpeechPlatform DetectPlatform()
    {
        if (OperatingSystem.IsMacOS())
        {
            return SupportedSpeechPlatform.MacOS;
        }

        if (OperatingSystem.IsWindows())
        {
            return SupportedSpeechPlatform.Windows;
        }

        return SupportedSpeechPlatform.Unsupported;
    }

    /// <summary>
    /// Validates that the current platform is supported before executing speech operations.
    /// </summary>
    protected void EnsurePlatformSupported()
    {
        if (CurrentPlatform == SupportedSpeechPlatform.Unsupported)
        {
            throw new PlatformNotSupportedException(
                "Bu konuşma servisi yalnızca macOS ve Windows işletim sistemlerini destekler.");
        }
    }

    /// <summary>
    /// Validates non-empty input text and returns a trimmed copy.
    /// </summary>
    protected static string ValidateText(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            throw new ArgumentException("İşlenecek metin boş olamaz.", nameof(text));
        }

        return text.Trim();
    }

    /// <summary>
    /// Extracts the raw platform voice name from a formatted display string such as "Yelda (tr_TR)".
    /// </summary>
    protected static string? ExtractVoiceName(string? formattedVoice)
    {
        if (string.IsNullOrWhiteSpace(formattedVoice))
        {
            return null;
        }

        var trimmed = formattedVoice.Trim();
        var parenIndex = trimmed.LastIndexOf(" (", StringComparison.Ordinal);
        return parenIndex > 0 ? trimmed[..parenIndex].Trim() : trimmed;
    }

    /// <summary>
    /// Safely terminates an external process if it is still running.
    /// </summary>
    protected static void SafeKillProcess(Process? process)
    {
        if (process is null)
        {
            return;
        }

        try
        {
            if (!process.HasExited)
            {
                process.Kill(entireProcessTree: true);
            }
        }
        catch
        {
            // Process already exited or cannot be terminated.
        }
        finally
        {
            process.Dispose();
        }
    }

    /// <summary>
    /// Adds a speech record to the service's internal history list.
    /// </summary>
    protected void AddRecord(SpeechRecord record)
    {
        ArgumentNullException.ThrowIfNull(record);
        _records.Add(record);
    }

    /// <summary>
    /// Clears all recorded speech entries from history.
    /// </summary>
    public void ClearRecords()
    {
        _records.Clear();
    }
}
