using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using YMH219.SpeechApp.Models;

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
    /// Gets the recorded speech history managed by this service.
    /// </summary>
    IReadOnlyList<SpeechRecord> Records { get; }

    /// <summary>
    /// Raised when speech recognition produces final transcribed text.
    /// </summary>
    event EventHandler<string>? TextRecognized;

    /// <summary>
    /// Raised when the recognition state or informational status changes.
    /// </summary>
    event EventHandler<string>? StatusChanged;

    /// <summary>
    /// Raised when a non-fatal speech recognition error occurs.
    /// </summary>
    event EventHandler<string>? ErrorOccurred;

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
    /// Runs a sample Speech-to-Text simulation flow when live hardware/permissions are unavailable or for testing.
    /// </summary>
    Task<string> RunSimulationAsync(
        string? sampleText = null,
        string language = "tr-TR",
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Transcribes a recorded audio file into text.
    /// </summary>
    Task<string> TranscribeAudioFileAsync(
        string audioFilePath,
        string language = "tr-TR",
        CancellationToken cancellationToken = default);
}
