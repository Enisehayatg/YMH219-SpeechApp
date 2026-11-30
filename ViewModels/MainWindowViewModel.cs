using System;
using System.Collections.ObjectModel;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using Avalonia.Media;
using Avalonia.Threading;
using YMH219.SpeechApp.Models;
using YMH219.SpeechApp.Services.Interfaces;

namespace YMH219.SpeechApp.ViewModels;

/// <summary>
/// Main window ViewModel coordinating Text-to-Speech, Speech-to-Text,
/// colored status badge state, history records, and file export.
/// </summary>
public class MainWindowViewModel : ViewModelBase
{
    private readonly ITextToSpeechService _textToSpeechService;
    private readonly ISpeechToTextService _speechToTextService;

    private string _inputText = "Merhaba! Bu uygulama C# ve Avalonia UI ile macOS ve Windows üzerinde sesli okuma ve konuşma tanıma yapabilir.";
    private string _recognizedText = string.Empty;
    private string _statusMessage = "Uygulama hazır. Metni seslendirebilir veya konuşma tanımayı başlatabilirsiniz.";
    private string? _selectedVoice;
    private string _selectedLanguage = "tr-TR";
    private double _speechRate = 1.0;
    private bool _isSpeaking;
    private bool _isListening;
    private AppOperationState _operationState = AppOperationState.Ready;

    public MainWindowViewModel(
        ITextToSpeechService textToSpeechService,
        ISpeechToTextService speechToTextService)
    {
        _textToSpeechService = textToSpeechService ?? throw new ArgumentNullException(nameof(textToSpeechService));
        _speechToTextService = speechToTextService ?? throw new ArgumentNullException(nameof(speechToTextService));

        _speechToTextService.TextRecognized += OnSpeechTextRecognized;
        _speechToTextService.StatusChanged += OnSpeechStatusChanged;
        _speechToTextService.ErrorOccurred += OnSpeechErrorOccurred;

        SpeakCommand = new AsyncRelayCommand(SpeakAsync, () => !IsSpeaking);
        StopSpeakCommand = new AsyncRelayCommand(StopSpeakAsync, () => IsSpeaking);
        ClearInputCommand = new RelayCommand(ClearInput, () => !IsSpeaking && !string.IsNullOrEmpty(InputText));

        StartListeningCommand = new AsyncRelayCommand(StartListeningAsync, () => !IsListening);
        StopListeningCommand = new AsyncRelayCommand(StopListeningAsync, () => IsListening);
        SimulateSpeechCommand = new AsyncRelayCommand(RunSimulationAsync, () => !IsListening);
        ClearRecognizedCommand = new RelayCommand(ClearRecognized, () => !string.IsNullOrEmpty(RecognizedText));
        SaveTxtCommand = new AsyncRelayCommand(SaveRecognizedTextAsync, () => !string.IsNullOrWhiteSpace(RecognizedText));
        ClearHistoryCommand = new RelayCommand(ClearHistory, () => History.Count > 0);
    }

    public string Title => "YMH219 • Speech-to-Text & Text-to-Speech";
    public string Subtitle => "C# .NET 8 • Avalonia UI • Çapraz Platform OOP Mimarisi";
    public string TtsEngineInfo => $"TTS Motoru: {_textToSpeechService.EngineName}";
    public string SttEngineInfo => $"STT Motoru: {_speechToTextService.EngineName}";

    public ObservableCollection<string> AvailableVoices { get; } = new();
    public ObservableCollection<string> AvailableLanguages { get; } = new() { "tr-TR", "en-US", "de-DE", "fr-FR" };
    public ObservableCollection<SpeechRecord> History { get; } = new();

    public Func<string, Task<string?>>? RequestSaveTxtPathAsync { get; set; }

    public AsyncRelayCommand SpeakCommand { get; }
    public AsyncRelayCommand StopSpeakCommand { get; }
    public RelayCommand ClearInputCommand { get; }
    public AsyncRelayCommand StartListeningCommand { get; }
    public AsyncRelayCommand StopListeningCommand { get; }
    public AsyncRelayCommand SimulateSpeechCommand { get; }
    public RelayCommand ClearRecognizedCommand { get; }
    public AsyncRelayCommand SaveTxtCommand { get; }
    public RelayCommand ClearHistoryCommand { get; }

    public string InputText
    {
        get => _inputText;
        set
        {
            if (SetProperty(ref _inputText, value))
            {
                ClearInputCommand.RaiseCanExecuteChanged();
            }
        }
    }

    public string RecognizedText
    {
        get => _recognizedText;
        set
        {
            if (SetProperty(ref _recognizedText, value))
            {
                ClearRecognizedCommand.RaiseCanExecuteChanged();
                SaveTxtCommand.RaiseCanExecuteChanged();
            }
        }
    }

    public string StatusMessage
    {
        get => _statusMessage;
        set => SetProperty(ref _statusMessage, value);
    }

    public string? SelectedVoice
    {
        get => _selectedVoice;
        set => SetProperty(ref _selectedVoice, value);
    }

    public string SelectedLanguage
    {
        get => _selectedLanguage;
        set => SetProperty(ref _selectedLanguage, value);
    }

    public double SpeechRate
    {
        get => _speechRate;
        set
        {
            var clamped = Math.Clamp(Math.Round(value, 1), 0.5, 2.0);
            if (SetProperty(ref _speechRate, clamped))
            {
                OnPropertyChanged(nameof(SpeechRateLabel));
            }
        }
    }

    public string SpeechRateLabel => $"{SpeechRate:0.0}x";

    public bool IsSpeaking
    {
        get => _isSpeaking;
        private set
        {
            if (SetProperty(ref _isSpeaking, value))
            {
                SpeakCommand.RaiseCanExecuteChanged();
                StopSpeakCommand.RaiseCanExecuteChanged();
                ClearInputCommand.RaiseCanExecuteChanged();
            }
        }
    }

    public bool IsListening
    {
        get => _isListening;
        private set
        {
            if (SetProperty(ref _isListening, value))
            {
                StartListeningCommand.RaiseCanExecuteChanged();
                StopListeningCommand.RaiseCanExecuteChanged();
                SimulateSpeechCommand.RaiseCanExecuteChanged();
            }
        }
    }

    public AppOperationState OperationState
    {
        get => _operationState;
        private set
        {
            if (SetProperty(ref _operationState, value))
            {
                OnPropertyChanged(nameof(StatusBadgeText));
                OnPropertyChanged(nameof(StatusBadgeBackground));
                OnPropertyChanged(nameof(StatusBadgeBorderBrush));
                OnPropertyChanged(nameof(StatusBadgeForeground));
            }
        }
    }

    public string StatusBadgeText => OperationState switch
    {
        AppOperationState.Ready => "● Hazır",
        AppOperationState.Speaking => "● Sesli Okunuyor...",
        AppOperationState.Listening => "● Mikrofon Dinleniyor...",
        AppOperationState.Success => "● İşlem Tamamlandı",
        AppOperationState.Error => "● Hata / Uyarı",
        _ => "● Hazır"
    };

    public IBrush StatusBadgeBackground => OperationState switch
    {
        AppOperationState.Ready => SolidColorBrush.Parse("#1F10B981"),
        AppOperationState.Speaking => SolidColorBrush.Parse("#243B82F6"),
        AppOperationState.Listening => SolidColorBrush.Parse("#26F59E0B"),
        AppOperationState.Success => SolidColorBrush.Parse("#2410B981"),
        AppOperationState.Error => SolidColorBrush.Parse("#24EF4444"),
        _ => SolidColorBrush.Parse("#1F10B981")
    };

    public IBrush StatusBadgeBorderBrush => OperationState switch
    {
        AppOperationState.Ready => SolidColorBrush.Parse("#6610B981"),
        AppOperationState.Speaking => SolidColorBrush.Parse("#803B82F6"),
        AppOperationState.Listening => SolidColorBrush.Parse("#80F59E0B"),
        AppOperationState.Success => SolidColorBrush.Parse("#8010B981"),
        AppOperationState.Error => SolidColorBrush.Parse("#80EF4444"),
        _ => SolidColorBrush.Parse("#6610B981")
    };

    public IBrush StatusBadgeForeground => OperationState switch
    {
        AppOperationState.Ready => SolidColorBrush.Parse("#10B981"),
        AppOperationState.Speaking => SolidColorBrush.Parse("#60A5FA"),
        AppOperationState.Listening => SolidColorBrush.Parse("#F59E0B"),
        AppOperationState.Success => SolidColorBrush.Parse("#10B981"),
        AppOperationState.Error => SolidColorBrush.Parse("#F87171"),
        _ => SolidColorBrush.Parse("#10B981")
    };

    public async Task InitializeAsync()
    {
        try
        {
            var voices = await _textToSpeechService.GetAvailableVoicesAsync();
            AvailableVoices.Clear();
            foreach (var voice in voices)
            {
                AvailableVoices.Add(voice);
            }

            if (AvailableVoices.Count > 0)
            {
                SelectedVoice = AvailableVoices[0];
            }
        }
        catch (Exception ex)
        {
            SetError($"Ses listesi yüklenemedi: {ex.Message}");
        }
    }

    private async Task SpeakAsync()
    {
        if (string.IsNullOrWhiteSpace(InputText))
        {
            SetError("Lütfen seslendirilecek bir metin girin; boş metin seslendirilemez.");
            return;
        }

        try
        {
            IsSpeaking = true;
            OperationState = AppOperationState.Speaking;
            StatusMessage = $"Metin seslendiriliyor ({SelectedVoice ?? "Varsayılan ses"}, {SpeechRateLabel})...";

            await _textToSpeechService.SpeakAsync(InputText, SelectedVoice, SpeechRate);

            SyncHistoryFromServices();
            OperationState = AppOperationState.Success;
            StatusMessage = "Sesli okuma tamamlandı.";
        }
        catch (OperationCanceledException)
        {
            OperationState = AppOperationState.Ready;
            StatusMessage = "Sesli okuma kullanıcı tarafından durduruldu.";
        }
        catch (Exception ex)
        {
            SyncHistoryFromServices();
            SetError($"Sesli okuma hatası: {ex.Message}");
        }
        finally
        {
            IsSpeaking = false;
            if (OperationState == AppOperationState.Speaking)
            {
                OperationState = AppOperationState.Ready;
            }
        }
    }

    private async Task StopSpeakAsync()
    {
        try
        {
            await _textToSpeechService.StopAsync();
            IsSpeaking = false;
            OperationState = AppOperationState.Ready;
            StatusMessage = "Sesli okuma durduruldu.";
        }
        catch (Exception ex)
        {
            SetError($"Sesli okuma durdurulamadı: {ex.Message}");
        }
    }

    private void ClearInput()
    {
        InputText = string.Empty;
        OperationState = AppOperationState.Ready;
        StatusMessage = "Metin giriş alanı temizlendi.";
    }

    private async Task StartListeningAsync()
    {
        try
        {
            IsListening = true;
            OperationState = AppOperationState.Listening;
            StatusMessage = $"Mikrofon dinleniyor ({SelectedLanguage})... Durdurmak için 'Durdur' butonuna basın.";

            await _speechToTextService.StartListeningAsync(SelectedLanguage);
        }
        catch (Exception ex)
        {
            IsListening = false;
            SetError(ex.Message);
        }
    }

    private async Task StopListeningAsync()
    {
        try
        {
            await _speechToTextService.StopListeningAsync();
            IsListening = false;
            OperationState = AppOperationState.Ready;
            StatusMessage = "Mikrofon dinleme durduruldu.";
        }
        catch (Exception ex)
        {
            IsListening = false;
            SetError($"Dinleme durdurulurken hata oluştu: {ex.Message}");
        }
    }

    private async Task RunSimulationAsync()
    {
        try
        {
            IsListening = true;
            OperationState = AppOperationState.Listening;
            StatusMessage = "Ses-metin simülasyonu çalıştırılıyor...";

            await _speechToTextService.RunSimulationAsync(language: SelectedLanguage);

            OperationState = AppOperationState.Success;
            StatusMessage = "Simülasyon konuşma tanıma tamamlandı ve zaman damgasıyla eklendi.";
        }
        catch (Exception ex)
        {
            SetError($"Simülasyon hatası: {ex.Message}");
        }
        finally
        {
            IsListening = false;
        }
    }

    private void ClearRecognized()
    {
        RecognizedText = string.Empty;
        OperationState = AppOperationState.Ready;
        StatusMessage = "Tanınan metin alanı temizlendi.";
    }

    private async Task SaveRecognizedTextAsync()
    {
        if (string.IsNullOrWhiteSpace(RecognizedText))
        {
            SetError("Kaydedilecek tanınmış metin bulunmuyor.");
            return;
        }

        if (RequestSaveTxtPathAsync is null)
        {
            SetError("Dosya kaydetme iletişim kutusu başlatılamadı.");
            return;
        }

        try
        {
            var suggestedName = $"speech_transcript_{DateTime.Now:yyyyMMdd_HHmmss}.txt";
            var filePath = await RequestSaveTxtPathAsync(suggestedName);
            if (string.IsNullOrWhiteSpace(filePath))
            {
                StatusMessage = "Dosya kaydetme işlemi iptal edildi.";
                return;
            }

            await File.WriteAllTextAsync(filePath, RecognizedText, new UTF8Encoding(false));
            OperationState = AppOperationState.Success;
            StatusMessage = $"Metin başarıyla kaydedildi: {filePath}";
        }
        catch (Exception ex)
        {
            SetError($"Dosya kaydedilirken hata oluştu: {ex.Message}");
        }
    }

    private void ClearHistory()
    {
        History.Clear();
        ClearHistoryCommand.RaiseCanExecuteChanged();
        StatusMessage = "İşlem geçmişi listesi temizlendi.";
    }

    private void OnSpeechTextRecognized(object? sender, string text)
    {
        Dispatcher.UIThread.Post(() =>
        {
            var timestampedLine = $"[{DateTime.Now:HH:mm:ss}] {text}";
            RecognizedText = string.IsNullOrWhiteSpace(RecognizedText)
                ? timestampedLine
                : $"{RecognizedText}{Environment.NewLine}{timestampedLine}";

            SyncHistoryFromServices();
        });
    }

    private void OnSpeechStatusChanged(object? sender, string status)
    {
        Dispatcher.UIThread.Post(() =>
        {
            StatusMessage = status;
        });
    }

    private void OnSpeechErrorOccurred(object? sender, string errorMessage)
    {
        Dispatcher.UIThread.Post(() =>
        {
            IsListening = false;
            SetError(errorMessage);
        });
    }

    private void SyncHistoryFromServices()
    {
        History.Clear();

        foreach (var record in _textToSpeechService.Records)
        {
            History.Add(record);
        }

        foreach (var record in _speechToTextService.Records)
        {
            History.Add(record);
        }

        var sorted = new System.Collections.Generic.List<SpeechRecord>(History);
        sorted.Sort((a, b) => b.CreatedAt.CompareTo(a.CreatedAt));

        History.Clear();
        foreach (var item in sorted)
        {
            History.Add(item);
        }

        ClearHistoryCommand.RaiseCanExecuteChanged();
    }

    private void SetError(string message)
    {
        OperationState = AppOperationState.Error;
        StatusMessage = message;
    }

    public async Task ShutdownAsync()
    {
        try
        {
            if (IsSpeaking)
            {
                await _textToSpeechService.StopAsync();
            }

            if (IsListening)
            {
                await _speechToTextService.StopListeningAsync();
            }
        }
        catch
        {
            // Ignore shutdown cleanup errors.
        }
    }
}
