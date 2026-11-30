using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using YMH219.SpeechApp.Models;
using YMH219.SpeechApp.Services.Interfaces;

namespace YMH219.SpeechApp.Services;

/// <summary>
/// Cross-platform Text-to-Speech service.
/// Uses macOS native 'say' command on macOS and System.Speech via PowerShell on Windows.
/// </summary>
public partial class TextToSpeechService : CrossPlatformSpeechService, ITextToSpeechService, IDisposable
{
    private readonly object _syncLock = new();
    private Process? _activeProcess;
    private CancellationTokenSource? _playbackCts;
    private bool _stopRequested;

    public bool IsSpeaking { get; private set; }

    public override string EngineName => CurrentPlatform switch
    {
        SupportedSpeechPlatform.MacOS => "macOS Native 'say' Engine",
        SupportedSpeechPlatform.Windows => "Windows System.Speech Synthesizer",
        _ => "Unsupported Platform"
    };

    [GeneratedRegex(@"^(.+?)\s+([a-z]{2,3}_[A-Za-z0-9_]+)\s+#", RegexOptions.Compiled)]
    private static partial Regex MacVoiceRegex();

    public async Task SpeakAsync(
        string text,
        string? voiceName = null,
        double speechRate = 1.0,
        CancellationToken cancellationToken = default)
    {
        EnsurePlatformSupported();
        var validatedText = ValidateText(text);

        if (IsSpeaking)
        {
            await StopAsync();
        }

        var record = new SpeechRecord(
            SpeechDirection.TextToSpeech,
            validatedText,
            CurrentPlatform,
            voiceName: voiceName);

        var startedAt = DateTimeOffset.UtcNow;

        lock (_syncLock)
        {
            _stopRequested = false;
            _playbackCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        }

        var linkedToken = _playbackCts.Token;

        try
        {
            IsSpeaking = true;

            switch (CurrentPlatform)
            {
                case SupportedSpeechPlatform.MacOS:
                    await SpeakOnMacOsAsync(validatedText, voiceName, speechRate, linkedToken);
                    break;
                case SupportedSpeechPlatform.Windows:
                    await SpeakOnWindowsAsync(validatedText, voiceName, speechRate, linkedToken);
                    break;
                default:
                    throw new PlatformNotSupportedException("Desteklenmeyen işletim sistemi.");
            }

            record.MarkCompleted(DateTimeOffset.UtcNow - startedAt);
            AddRecord(record);
        }
        catch (OperationCanceledException) when (_stopRequested)
        {
            record.MarkCompleted(DateTimeOffset.UtcNow - startedAt);
            AddRecord(record);
        }
        catch (Exception ex)
        {
            record.MarkFailed(ex.Message);
            AddRecord(record);
            throw;
        }
        finally
        {
            IsSpeaking = false;
            CleanupPlaybackResources();
        }
    }

    public Task StopAsync()
    {
        lock (_syncLock)
        {
            _stopRequested = true;
            _playbackCts?.Cancel();
            SafeKillProcess(_activeProcess);
            _activeProcess = null;
        }

        IsSpeaking = false;
        return Task.CompletedTask;
    }

    public async Task<IReadOnlyList<string>> GetAvailableVoicesAsync(CancellationToken cancellationToken = default)
    {
        EnsurePlatformSupported();

        try
        {
            return CurrentPlatform switch
            {
                SupportedSpeechPlatform.MacOS => await GetMacOsVoicesAsync(cancellationToken),
                SupportedSpeechPlatform.Windows => await GetWindowsVoicesAsync(cancellationToken),
                _ => Array.Empty<string>()
            };
        }
        catch
        {
            return GetFallbackVoices();
        }
    }

    protected virtual async Task SpeakOnMacOsAsync(
        string text,
        string? voiceName,
        double speechRate,
        CancellationToken cancellationToken)
    {
        var rawVoice = ExtractVoiceName(voiceName);
        var wpm = Math.Clamp((int)Math.Round(175 * speechRate), 80, 400);

        var startInfo = new ProcessStartInfo
        {
            FileName = "say",
            UseShellExecute = false,
            RedirectStandardInput = true,
            RedirectStandardError = true,
            StandardInputEncoding = new UTF8Encoding(false),
            CreateNoWindow = true
        };

        if (!string.IsNullOrWhiteSpace(rawVoice))
        {
            startInfo.ArgumentList.Add("-v");
            startInfo.ArgumentList.Add(rawVoice);
        }

        startInfo.ArgumentList.Add("-r");
        startInfo.ArgumentList.Add(wpm.ToString());
        startInfo.ArgumentList.Add("-f");
        startInfo.ArgumentList.Add("-");

        var process = new Process { StartInfo = startInfo };

        lock (_syncLock)
        {
            if (cancellationToken.IsCancellationRequested)
            {
                throw new OperationCanceledException(cancellationToken);
            }

            _activeProcess = process;
        }

        if (!process.Start())
        {
            throw new InvalidOperationException("macOS 'say' komutu başlatılamadı.");
        }

        await process.StandardInput.WriteAsync(text);
        await process.StandardInput.FlushAsync(cancellationToken);
        process.StandardInput.Close();

        var stderrTask = process.StandardError.ReadToEndAsync(cancellationToken);
        await process.WaitForExitAsync(cancellationToken);

        if (_stopRequested || cancellationToken.IsCancellationRequested)
        {
            throw new OperationCanceledException(cancellationToken);
        }

        if (process.ExitCode != 0)
        {
            var err = await stderrTask;
            throw new InvalidOperationException(
                string.IsNullOrWhiteSpace(err)
                    ? $"macOS 'say' komutu hata kodu ile sonlandı ({process.ExitCode})."
                    : $"macOS 'say' hatası: {err.Trim()}");
        }
    }

    protected virtual async Task SpeakOnWindowsAsync(
        string text,
        string? voiceName,
        double speechRate,
        CancellationToken cancellationToken)
    {
        var rawVoice = ExtractVoiceName(voiceName);
        var sapiRate = Math.Clamp((int)Math.Round((speechRate - 1.0) * 5.0), -10, 10);
        var textBase64 = Convert.ToBase64String(Encoding.UTF8.GetBytes(text));
        var voiceBase64 = string.IsNullOrWhiteSpace(rawVoice)
            ? string.Empty
            : Convert.ToBase64String(Encoding.UTF8.GetBytes(rawVoice));

        var script = new StringBuilder()
            .Append("[Console]::InputEncoding = [System.Text.Encoding]::UTF8; ")
            .Append("[Console]::OutputEncoding = [System.Text.Encoding]::UTF8; ")
            .Append("Add-Type -AssemblyName System.Speech; ")
            .Append("$synth = New-Object System.Speech.Synthesis.SpeechSynthesizer; ")
            .Append($"$synth.Rate = {sapiRate}; ");

        if (!string.IsNullOrEmpty(voiceBase64))
        {
            script.Append($"$voice = [System.Text.Encoding]::UTF8.GetString([Convert]::FromBase64String('{voiceBase64}')); ")
                  .Append("try { $synth.SelectVoice($voice) } catch { }; ");
        }

        script.Append($"$text = [System.Text.Encoding]::UTF8.GetString([Convert]::FromBase64String('{textBase64}')); ")
              .Append("$synth.Speak($text);");

        var startInfo = new ProcessStartInfo
        {
            FileName = "powershell",
            UseShellExecute = false,
            RedirectStandardError = true,
            CreateNoWindow = true
        };
        startInfo.ArgumentList.Add("-NoProfile");
        startInfo.ArgumentList.Add("-NonInteractive");
        startInfo.ArgumentList.Add("-Command");
        startInfo.ArgumentList.Add(script.ToString());

        var process = new Process { StartInfo = startInfo };

        lock (_syncLock)
        {
            if (cancellationToken.IsCancellationRequested)
            {
                throw new OperationCanceledException(cancellationToken);
            }

            _activeProcess = process;
        }

        if (!process.Start())
        {
            throw new InvalidOperationException("Windows PowerShell SpeechSynthesizer başlatılamadı.");
        }

        var stderrTask = process.StandardError.ReadToEndAsync(cancellationToken);
        await process.WaitForExitAsync(cancellationToken);

        if (_stopRequested || cancellationToken.IsCancellationRequested)
        {
            throw new OperationCanceledException(cancellationToken);
        }

        if (process.ExitCode != 0)
        {
            var err = await stderrTask;
            throw new InvalidOperationException(
                string.IsNullOrWhiteSpace(err)
                    ? $"Windows ses sentezi hata kodu ile sonlandı ({process.ExitCode})."
                    : $"Windows System.Speech hatası: {err.Trim()}");
        }
    }

    private static async Task<IReadOnlyList<string>> GetMacOsVoicesAsync(CancellationToken cancellationToken)
    {
        var startInfo = new ProcessStartInfo
        {
            FileName = "say",
            UseShellExecute = false,
            RedirectStandardOutput = true,
            StandardOutputEncoding = Encoding.UTF8,
            CreateNoWindow = true
        };
        startInfo.ArgumentList.Add("-v");
        startInfo.ArgumentList.Add("?");

        using var process = Process.Start(startInfo);
        if (process is null)
        {
            return GetMacFallbackVoices();
        }

        var output = await process.StandardOutput.ReadToEndAsync(cancellationToken);
        await process.WaitForExitAsync(cancellationToken);

        var voices = new List<(string Display, string Locale)>();
        foreach (var line in output.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var match = MacVoiceRegex().Match(line);
            if (!match.Success)
            {
                continue;
            }

            var name = match.Groups[1].Value.Trim();
            var locale = match.Groups[2].Value.Trim();
            voices.Add(($"{name} ({locale})", locale));
        }

        if (voices.Count == 0)
        {
            return GetMacFallbackVoices();
        }

        return voices
            .OrderByDescending(v => v.Locale.StartsWith("tr", StringComparison.OrdinalIgnoreCase))
            .ThenByDescending(v => v.Locale.StartsWith("en", StringComparison.OrdinalIgnoreCase))
            .ThenBy(v => v.Display, StringComparer.OrdinalIgnoreCase)
            .Select(v => v.Display)
            .Distinct()
            .ToList();
    }

    private static async Task<IReadOnlyList<string>> GetWindowsVoicesAsync(CancellationToken cancellationToken)
    {
        var startInfo = new ProcessStartInfo
        {
            FileName = "powershell",
            UseShellExecute = false,
            RedirectStandardOutput = true,
            StandardOutputEncoding = Encoding.UTF8,
            CreateNoWindow = true
        };
        startInfo.ArgumentList.Add("-NoProfile");
        startInfo.ArgumentList.Add("-NonInteractive");
        startInfo.ArgumentList.Add("-Command");
        startInfo.ArgumentList.Add(
            "[Console]::OutputEncoding = [System.Text.Encoding]::UTF8; " +
            "Add-Type -AssemblyName System.Speech; " +
            "(New-Object System.Speech.Synthesis.SpeechSynthesizer).GetInstalledVoices() | " +
            "ForEach-Object { $_.VoiceInfo.Name + ' (' + $_.VoiceInfo.Culture.Name + ')' }");

        using var process = Process.Start(startInfo);
        if (process is null)
        {
            return GetWindowsFallbackVoices();
        }

        var output = await process.StandardOutput.ReadToEndAsync(cancellationToken);
        await process.WaitForExitAsync(cancellationToken);

        var voices = output
            .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Distinct()
            .ToList();

        return voices.Count > 0 ? voices : GetWindowsFallbackVoices();
    }

    private IReadOnlyList<string> GetFallbackVoices() => CurrentPlatform switch
    {
        SupportedSpeechPlatform.MacOS => GetMacFallbackVoices(),
        SupportedSpeechPlatform.Windows => GetWindowsFallbackVoices(),
        _ => Array.Empty<string>()
    };

    private static IReadOnlyList<string> GetMacFallbackVoices() =>
        new[] { "Yelda (tr_TR)", "Samantha (en_US)", "Daniel (en_GB)" };

    private static IReadOnlyList<string> GetWindowsFallbackVoices() =>
        new[] { "Microsoft Tolga (tr-TR)", "Microsoft David Desktop (en-US)", "Microsoft Zira Desktop (en-US)" };

    private void CleanupPlaybackResources()
    {
        lock (_syncLock)
        {
            SafeKillProcess(_activeProcess);
            _activeProcess = null;
            _playbackCts?.Dispose();
            _playbackCts = null;
        }
    }

    public void Dispose()
    {
        CleanupPlaybackResources();
        GC.SuppressFinalize(this);
    }
}
