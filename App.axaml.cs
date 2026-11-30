using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using YMH219.SpeechApp.Services;
using YMH219.SpeechApp.ViewModels;
using YMH219.SpeechApp.Views;

namespace YMH219.SpeechApp;

public partial class App : Application
{
    private TextToSpeechService? _ttsService;
    private SpeechToTextService? _sttService;

    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            _ttsService = new TextToSpeechService();
            _sttService = new SpeechToTextService();
            var viewModel = new MainWindowViewModel(_ttsService, _sttService);

            desktop.MainWindow = new MainWindow
            {
                DataContext = viewModel
            };

            desktop.Exit += (_, _) =>
            {
                _ttsService?.Dispose();
                _sttService?.Dispose();
            };
        }

        base.OnFrameworkInitializationCompleted();
    }
}
