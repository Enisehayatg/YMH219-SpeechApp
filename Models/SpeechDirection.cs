namespace YMH219.SpeechApp.Models;

/// <summary>
/// Represents the direction of a speech processing operation.
/// </summary>
public enum SpeechDirection
{
    /// <summary>
    /// Converts written text into spoken audio.
    /// </summary>
    TextToSpeech,

    /// <summary>
    /// Converts spoken audio into written text.
    /// </summary>
    SpeechToText
}

/// <summary>
/// Represents the desktop operating systems supported by the speech service layer.
/// </summary>
public enum SupportedSpeechPlatform
{
    MacOS,
    Windows,
    Unsupported
}

/// <summary>
/// Represents the high-level UI operation state for the status badge.
/// </summary>
public enum AppOperationState
{
    Ready,
    Speaking,
    Listening,
    Success,
    Error
}
