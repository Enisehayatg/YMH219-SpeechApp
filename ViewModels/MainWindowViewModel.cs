using System.Collections.ObjectModel;
using YMH219.SpeechApp.Models;
using YMH219.SpeechApp.Services.Interfaces;

namespace YMH219.SpeechApp.ViewModels;

/// <summary>
/// Main window ViewModel coordinating Text-to-Speech and Speech-to-Text UI state.
/// </summary>
public class MainWindowViewModel : ViewModelBase
{
    private readonly ITextToSpeechService _textToSpeechService;
    private readonly ISpeechToTextService _speechToTextService;

    private string _inputText = "Merhaba, bu YMH219 SpeechApp projesinin temel iskeletidir.";
    private string _recognizedText = string.Empty;
    private string _statusMessage = "Hazır (İskelet sürüm - Ses motorları bir sonraki adımda eklenecek)";

    public MainWindowViewModel(
        ITextToSpeechService textToSpeechService,
        ISpeechToTextService speechToTextService)
    {
        _textToSpeechService = textToSpeechService;
        _speechToTextService = speechToTextService;
    }

    public string Title => "YMH219 - Speech-to-Text & Text-to-Speech";

    public string TtsEngineInfo => $"TTS Motoru: {_textToSpeechService.EngineName}";

    public string SttEngineInfo => $"STT Motoru: {_speechToTextService.EngineName}";

    public string InputText
    {
        get => _inputText;
        set => SetProperty(ref _inputText, value);
    }

    public string RecognizedText
    {
        get => _recognizedText;
        set => SetProperty(ref _recognizedText, value);
    }

    public string StatusMessage
    {
        get => _statusMessage;
        set => SetProperty(ref _statusMessage, value);
    }

    public ObservableCollection<SpeechRecord> History { get; } = new();
}
