using System;
using System.Threading;
using System.Threading.Tasks;
using YMH219.SpeechApp.Models;
using YMH219.SpeechApp.Services.Interfaces;

namespace YMH219.SpeechApp.Services;

/// <summary>
/// Cross-platform Speech-to-Text service skeleton.
/// Abstracts macOS microphone capture/recognition and Windows System.Speech recognition.
/// </summary>
public class SpeechToTextService : CrossPlatformSpeechService, ISpeechToTextService
{
    public bool IsListening { get; private set; }

    public override string EngineName => CurrentPlatform switch
    {
        SupportedSpeechPlatform.MacOS => "macOS Microphone & Speech Recognition Pipeline",
        SupportedSpeechPlatform.Windows => "Windows System.Speech Recognition Engine",
        _ => "Unsupported Platform"
    };

    public event EventHandler<string>? TextRecognized;

    public async Task StartListeningAsync(
        string language = "tr-TR",
        CancellationToken cancellationToken = default)
    {
        EnsurePlatformSupported();

        if (IsListening)
        {
            return;
        }

        IsListening = true;

        try
        {
            switch (CurrentPlatform)
            {
                case SupportedSpeechPlatform.MacOS:
                    await StartMacOsListeningAsync(language, cancellationToken);
                    break;
                case SupportedSpeechPlatform.Windows:
                    await StartWindowsListeningAsync(language, cancellationToken);
                    break;
                default:
                    throw new PlatformNotSupportedException("Desteklenmeyen işletim sistemi.");
            }
        }
        catch
        {
            IsListening = false;
            throw;
        }
    }

    public Task<string> StopListeningAsync()
    {
        EnsurePlatformSupported();
        IsListening = false;

        // TODO (Adım 2): Mikrofon kaydını durdur ve çözümlenen metni SpeechRecord olarak kaydet.
        throw new NotImplementedException("Konuşma tanıma durdurma ve çözümleme akışı bir sonraki adımda eklenecektir.");
    }

    public Task<string> TranscribeAudioFileAsync(
        string audioFilePath,
        string language = "tr-TR",
        CancellationToken cancellationToken = default)
    {
        EnsurePlatformSupported();

        if (string.IsNullOrWhiteSpace(audioFilePath))
        {
            throw new ArgumentException("Ses dosyası yolu boş olamaz.", nameof(audioFilePath));
        }

        // TODO (Adım 2): Ses dosyasını platforma uygun konuşma tanıma motoruyla metne çevir.
        throw new NotImplementedException("Ses dosyasından metne çevirme özelliği bir sonraki adımda eklenecektir.");
    }

    protected virtual Task StartMacOsListeningAsync(string language, CancellationToken cancellationToken)
    {
        // TODO (Adım 2): macOS mikrofon kaydı (ffmpeg/sox/AVFoundation) ve tanıma başlatma kodu.
        throw new NotImplementedException("macOS mikrofon dinleme ve konuşma tanıma implementasyonu bir sonraki adımda eklenecektir.");
    }

    protected virtual Task StartWindowsListeningAsync(string language, CancellationToken cancellationToken)
    {
        // TODO (Adım 2): Windows System.Speech.Recognition.SpeechRecognitionEngine başlatma kodu.
        throw new NotImplementedException("Windows System.Speech konuşma tanıma implementasyonu bir sonraki adımda eklenecektir.");
    }

    protected void OnTextRecognized(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return;
        }

        var record = new SpeechRecord(
            SpeechDirection.SpeechToText,
            text,
            CurrentPlatform);
        record.MarkCompleted();
        AddRecord(record);

        TextRecognized?.Invoke(this, text);
    }
}
