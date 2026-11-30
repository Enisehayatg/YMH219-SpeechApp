using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using YMH219.SpeechApp.Services;
using YMH219.SpeechApp.ViewModels;
using YMH219.SpeechApp.Views;

namespace YMH219.SpeechApp;

public partial class App : Application
{
    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var ttsService = new TextToSpeechService();
            var sttService = new SpeechToTextService();
            var viewModel = new MainWindowViewModel(ttsService, sttService);

            desktop.MainWindow = new MainWindow
            {
                DataContext = viewModel
            };
        }

        base.OnFrameworkInitializationCompleted();
    }
}
