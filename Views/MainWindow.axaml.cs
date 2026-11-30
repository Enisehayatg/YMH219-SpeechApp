using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Platform.Storage;
using YMH219.SpeechApp.ViewModels;

namespace YMH219.SpeechApp.Views;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        Opened += OnWindowOpened;
        Closing += OnWindowClosing;
    }

    private async void OnWindowOpened(object? sender, EventArgs e)
    {
        if (DataContext is MainWindowViewModel vm)
        {
            vm.RequestSaveTxtPathAsync = PickSaveTxtPathAsync;
            await vm.InitializeAsync();
        }
    }

    private async void OnWindowClosing(object? sender, WindowClosingEventArgs e)
    {
        if (DataContext is MainWindowViewModel vm)
        {
            await vm.ShutdownAsync();
        }
    }

    private async Task<string?> PickSaveTxtPathAsync(string suggestedFileName)
    {
        var storageProvider = StorageProvider;
        if (storageProvider is null || !storageProvider.CanSave)
        {
            return null;
        }

        var file = await storageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = "Tanınan Metni .txt Olarak Kaydet",
            SuggestedFileName = suggestedFileName,
            DefaultExtension = "txt",
            FileTypeChoices = new List<FilePickerFileType>
            {
                new("Metin Dosyası (*.txt)") { Patterns = new[] { "*.txt" } }
            }
        });

        return file?.TryGetLocalPath();
    }
}
