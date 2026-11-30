using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace YMH219.SpeechApp.Services.Interfaces;

/// <summary>
/// Defines the contract for cross-platform Text-to-Speech (TTS) services.
/// </summary>
public interface ITextToSpeechService
{
    /// <summary>
    /// Gets whether the service is currently speaking audio.
    /// </summary>
    bool IsSpeaking { get; }

    /// <summary>
    /// Gets the name of the active platform speech synthesis engine.
    /// </summary>
    string EngineName { get; }

    /// <summary>
    /// Speaks the specified text asynchronously using the active platform engine.
    /// </summary>
    Task SpeakAsync(
        string text,
        string? voiceName = null,
        double speechRate = 1.0,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Stops any ongoing speech playback.
    /// </summary>
    Task StopAsync();

    /// <summary>
    /// Lists the available voices for the current operating system.
    /// </summary>
    Task<IReadOnlyList<string>> GetAvailableVoicesAsync(CancellationToken cancellationToken = default);
}
