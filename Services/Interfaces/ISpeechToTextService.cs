using System;
using System.Threading;
using System.Threading.Tasks;

namespace YMH219.SpeechApp.Services.Interfaces;

/// <summary>
/// Defines the contract for cross-platform Speech-to-Text (STT) services.
/// </summary>
public interface ISpeechToTextService
{
    /// <summary>
    /// Gets whether the service is currently capturing and recognizing speech.
    /// </summary>
    bool IsListening { get; }

    /// <summary>
    /// Gets the name of the active platform speech recognition engine.
    /// </summary>
    string EngineName { get; }

    /// <summary>
    /// Raised when speech recognition produces transcribed text.
    /// </summary>
    event EventHandler<string>? TextRecognized;

    /// <summary>
    /// Starts microphone capture and speech recognition asynchronously.
    /// </summary>
    Task StartListeningAsync(
        string language = "tr-TR",
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Stops active microphone capture and recognition.
    /// </summary>
    Task<string> StopListeningAsync();

    /// <summary>
    /// Transcribes a recorded audio file into text.
    /// </summary>
    Task<string> TranscribeAudioFileAsync(
        string audioFilePath,
        string language = "tr-TR",
        CancellationToken cancellationToken = default);
}
