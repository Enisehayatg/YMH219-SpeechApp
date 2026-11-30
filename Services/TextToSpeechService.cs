using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using YMH219.SpeechApp.Models;
using YMH219.SpeechApp.Services.Interfaces;

namespace YMH219.SpeechApp.Services;

/// <summary>
/// Cross-platform Text-to-Speech service skeleton.
/// Routes playback to macOS native 'say' command or Windows System.Speech engine.
/// </summary>
public class TextToSpeechService : CrossPlatformSpeechService, ITextToSpeechService
{
    public bool IsSpeaking { get; private set; }

    public override string EngineName => CurrentPlatform switch
    {
        SupportedSpeechPlatform.MacOS => "macOS Native 'say' Engine",
        SupportedSpeechPlatform.Windows => "Windows System.Speech Synthesizer",
        _ => "Unsupported Platform"
    };

    public async Task SpeakAsync(
        string text,
        string? voiceName = null,
        double speechRate = 1.0,
        CancellationToken cancellationToken = default)
    {
        EnsurePlatformSupported();
        var validatedText = ValidateText(text);

        var record = new SpeechRecord(
            SpeechDirection.TextToSpeech,
            validatedText,
            CurrentPlatform,
            voiceName: voiceName);

        try
        {
            IsSpeaking = true;

            switch (CurrentPlatform)
            {
                case SupportedSpeechPlatform.MacOS:
                    await SpeakOnMacOsAsync(validatedText, voiceName, speechRate, cancellationToken);
                    break;
                case SupportedSpeechPlatform.Windows:
                    await SpeakOnWindowsAsync(validatedText, voiceName, speechRate, cancellationToken);
                    break;
                default:
                    throw new PlatformNotSupportedException("Desteklenmeyen işletim sistemi.");
            }

            record.MarkCompleted();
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
        }
    }

    public Task StopAsync()
    {
        IsSpeaking = false;
        // TODO (Adım 2): Aktif macOS 'say' sürecini veya Windows System.Speech sentezleyicisini durdur.
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<string>> GetAvailableVoicesAsync(CancellationToken cancellationToken = default)
    {
        EnsurePlatformSupported();

        // TODO (Adım 2): macOS 'say -v ?' çıktısını veya Windows yüklü seslerini listele.
        IReadOnlyList<string> placeholderVoices = CurrentPlatform switch
        {
            SupportedSpeechPlatform.MacOS => new[] { "Yelda (tr-TR)", "Samantha (en-US)" },
            SupportedSpeechPlatform.Windows => new[] { "Microsoft Tolga (tr-TR)", "Microsoft David (en-US)" },
            _ => Array.Empty<string>()
        };

        return Task.FromResult(placeholderVoices);
    }

    protected virtual Task SpeakOnMacOsAsync(
        string text,
        string? voiceName,
        double speechRate,
        CancellationToken cancellationToken)
    {
        // TODO (Adım 2): ProcessStartInfo ile macOS 'say' komutunu çalıştır.
        throw new NotImplementedException("macOS 'say' sesli okuma implementasyonu bir sonraki adımda eklenecektir.");
    }

    protected virtual Task SpeakOnWindowsAsync(
        string text,
        string? voiceName,
        double speechRate,
        CancellationToken cancellationToken)
    {
        // TODO (Adım 2): Windows System.Speech.Synthesis / SAPI seslendirme kodunu çalıştır.
        throw new NotImplementedException("Windows System.Speech sesli okuma implementasyonu bir sonraki adımda eklenecektir.");
    }
}
