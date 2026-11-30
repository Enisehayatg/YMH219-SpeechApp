using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using YMH219.SpeechApp.Models;
using YMH219.SpeechApp.Services.Interfaces;

namespace YMH219.SpeechApp.Services;

/// <summary>
/// Cross-platform Speech-to-Text service.
/// Integrates macOS AVAudioEngine / SFSpeechRecognizer helper and Windows System.Speech.Recognition,
/// with graceful fallback error reporting and simulation support when hardware/permissions are unavailable.
/// </summary>
public class SpeechToTextService : CrossPlatformSpeechService, ISpeechToTextService, IDisposable
{
    private static readonly string[] SimulationSamples =
    {
        "Merhaba, nesne tabanlı programlama dersi konuşma tanıma testi başarıyla çalışıyor.",
        "Bu cümle mikrofon ve konuşma tanıma servisi üzerinden zaman damgasıyla metne dönüştürüldü.",
        "Avalonia UI ile hem macOS hem de Windows üzerinde çalışan çapraz platform masaüstü uygulaması."
    };

    private readonly object _syncLock = new();
    private Process? _activeProcess;
    private CancellationTokenSource? _listeningCts;
    private Task? _readerTask;
    private string? _lastRecognizedText;
    private string? _tempScriptPath;
    private bool _stopRequested;
    private int _simulationIndex;

    public bool IsListening { get; private set; }

    public override string EngineName => CurrentPlatform switch
    {
        SupportedSpeechPlatform.MacOS => "macOS AVAudioEngine & Speech Framework",
        SupportedSpeechPlatform.Windows => "Windows System.Speech Recognition Engine",
        _ => "Unsupported Platform"
    };

    public event EventHandler<string>? TextRecognized;
    public event EventHandler<string>? StatusChanged;
    public event EventHandler<string>? ErrorOccurred;

    public async Task StartListeningAsync(
        string language = "tr-TR",
        CancellationToken cancellationToken = default)
    {
        EnsurePlatformSupported();

        if (IsListening)
        {
            return;
        }

        lock (_syncLock)
        {
            _stopRequested = false;
            _lastRecognizedText = null;
            _listeningCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        }

        IsListening = true;

        try
        {
            switch (CurrentPlatform)
            {
                case SupportedSpeechPlatform.MacOS:
                    await StartMacOsListeningAsync(language, _listeningCts.Token);
                    break;
                case SupportedSpeechPlatform.Windows:
                    await StartWindowsListeningAsync(language, _listeningCts.Token);
                    break;
                default:
                    throw new PlatformNotSupportedException("Desteklenmeyen işletim sistemi.");
            }
        }
        catch
        {
            IsListening = false;
            CleanupListeningResources();
            throw;
        }
    }

    public async Task<string> StopListeningAsync()
    {
        EnsurePlatformSupported();

        Task? readerToAwait;
        lock (_syncLock)
        {
            _stopRequested = true;
            readerToAwait = _readerTask;

            try
            {
                if (_activeProcess is { HasExited: false } proc && proc.StartInfo.RedirectStandardInput)
                {
                    proc.StandardInput.WriteLine("STOP");
                    proc.StandardInput.Flush();
                    proc.StandardInput.Close();
                }
            }
            catch
            {
                // Ignore stdin errors while stopping.
            }

            _listeningCts?.Cancel();
            SafeKillProcess(_activeProcess);
            _activeProcess = null;
        }

        if (readerToAwait is not null)
        {
            try
            {
                await readerToAwait;
            }
            catch
            {
                // Ignore reader cancellation on stop.
            }
        }

        IsListening = false;
        CleanupListeningResources();

        return _lastRecognizedText ?? string.Empty;
    }

    public async Task<string> RunSimulationAsync(
        string? sampleText = null,
        string language = "tr-TR",
        CancellationToken cancellationToken = default)
    {
        EnsurePlatformSupported();

        if (IsListening)
        {
            throw new InvalidOperationException("Canlı mikrofon dinlemesi aktifken simülasyon başlatılamaz.");
        }

        IsListening = true;
        StatusChanged?.Invoke(this, "Ses tanıma simülasyonu çalışıyor...");

        try
        {
            await Task.Delay(750, cancellationToken);

            var recognized = string.IsNullOrWhiteSpace(sampleText)
                ? SimulationSamples[_simulationIndex++ % SimulationSamples.Length]
                : sampleText.Trim();

            OnTextRecognized(recognized, language);
            StatusChanged?.Invoke(this, "Simülasyon konuşma tanıma tamamlandı.");
            return recognized;
        }
        finally
        {
            IsListening = false;
        }
    }

    public async Task<string> TranscribeAudioFileAsync(
        string audioFilePath,
        string language = "tr-TR",
        CancellationToken cancellationToken = default)
    {
        EnsurePlatformSupported();

        if (string.IsNullOrWhiteSpace(audioFilePath))
        {
            throw new ArgumentException("Ses dosyası yolu boş olamaz.", nameof(audioFilePath));
        }

        if (!File.Exists(audioFilePath))
        {
            throw new FileNotFoundException("Belirtilen ses dosyası bulunamadı.", audioFilePath);
        }

        if (CurrentPlatform == SupportedSpeechPlatform.Windows)
        {
            return await TranscribeOnWindowsAsync(audioFilePath, language, cancellationToken);
        }

        return await TranscribeOnMacOsAsync(audioFilePath, language, cancellationToken);
    }

    protected virtual async Task StartMacOsListeningAsync(string language, CancellationToken cancellationToken)
    {
        var scriptPath = Path.Combine(Path.GetTempPath(), $"ymh219_stt_{Guid.NewGuid():N}.swift");
        _tempScriptPath = scriptPath;
        await File.WriteAllTextAsync(scriptPath, BuildMacOsLiveSpeechSwiftScript(), new UTF8Encoding(false), cancellationToken);

        var moduleCacheDir = Path.Combine(Path.GetTempPath(), "ymh219-swift-cache");
        Directory.CreateDirectory(moduleCacheDir);

        var startInfo = new ProcessStartInfo
        {
            FileName = "swift",
            UseShellExecute = false,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
            CreateNoWindow = true
        };
        startInfo.Environment["TMPDIR"] = Path.GetTempPath();
        startInfo.Environment["CLANG_MODULE_CACHE_PATH"] = moduleCacheDir;
        startInfo.ArgumentList.Add("-module-cache-path");
        startInfo.ArgumentList.Add(moduleCacheDir);
        startInfo.ArgumentList.Add(scriptPath);
        startInfo.ArgumentList.Add(language);

        await StartAndMonitorRecognitionProcessAsync(startInfo, language, cancellationToken);
    }

    protected virtual async Task StartWindowsListeningAsync(string language, CancellationToken cancellationToken)
    {
        var langLiteral = string.IsNullOrWhiteSpace(language) ? "tr-TR" : language.Trim();
        var script = $$"""
            [Console]::InputEncoding = [System.Text.Encoding]::UTF8
            [Console]::OutputEncoding = [System.Text.Encoding]::UTF8
            try {
                Add-Type -AssemblyName System.Speech
                $culture = [System.Globalization.CultureInfo]::GetCultureInfo('{{langLiteral}}')
                $recognizer = $null
                try {
                    $recognizer = New-Object System.Speech.Recognition.SpeechRecognitionEngine($culture)
                } catch {
                    $installed = [System.Speech.Recognition.SpeechRecognitionEngine]::InstalledRecognizers()
                    if ($installed.Count -eq 0) {
                        Write-Output "ERROR:Windows üzerinde yüklü konuşma tanıma paketi bulunamadı. Ayarlar > Konuşma bölümünden dil paketi yükleyin veya 'Simülasyon Testi' kullanın."
                        exit 2
                    }
                    $recognizer = New-Object System.Speech.Recognition.SpeechRecognitionEngine($installed[0])
                }

                $recognizer.LoadGrammar((New-Object System.Speech.Recognition.DictationGrammar))
                try {
                    $recognizer.SetInputToDefaultAudioDevice()
                } catch {
                    Write-Output "ERROR:Varsayılan mikrofon aygıtına erişilemedi veya mikrofon bağlı değil."
                    exit 3
                }

                $null = Register-ObjectEvent -InputObject $recognizer -EventName SpeechRecognized -Action {
                    $txt = $EventArgs.Result.Text
                    if (-not [string]::IsNullOrWhiteSpace($txt)) {
                        Write-Output ("TEXT:" + $txt)
                    }
                }

                $recognizer.RecognizeAsync([System.Speech.Recognition.RecognizeMode]::Multiple)
                Write-Output "STATUS:Windows konuşma tanıma başlatıldı."

                while ($true) {
                    $line = [Console]::In.ReadLine()
                    if ($null -eq $line -or $line -eq "STOP") { break }
                }

                $recognizer.RecognizeAsyncCancel()
                $recognizer.Dispose()
            } catch {
                Write-Output ("ERROR:" + $_.Exception.Message)
                exit 1
            }
            """;

        var startInfo = new ProcessStartInfo
        {
            FileName = "powershell",
            UseShellExecute = false,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
            CreateNoWindow = true
        };
        startInfo.ArgumentList.Add("-NoProfile");
        startInfo.ArgumentList.Add("-NonInteractive");
        startInfo.ArgumentList.Add("-Command");
        startInfo.ArgumentList.Add(script);

        await StartAndMonitorRecognitionProcessAsync(startInfo, language, cancellationToken);
    }

    private async Task StartAndMonitorRecognitionProcessAsync(
        ProcessStartInfo startInfo,
        string language,
        CancellationToken cancellationToken)
    {
        var process = new Process { StartInfo = startInfo };

        lock (_syncLock)
        {
            _activeProcess = process;
        }

        if (!process.Start())
        {
            throw new InvalidOperationException("Konuşma tanıma alt süreci başlatılamadı.");
        }

        var startupTcs = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);

        _readerTask = Task.Run(async () =>
        {
            var reportedError = false;
            var stderrBuffer = new StringBuilder();

            var stderrTask = Task.Run(async () =>
            {
                while (!process.StandardError.EndOfStream)
                {
                    var errLine = await process.StandardError.ReadLineAsync();
                    if (!string.IsNullOrWhiteSpace(errLine))
                    {
                        stderrBuffer.AppendLine(errLine);
                    }
                }
            }, CancellationToken.None);

            try
            {
                while (!process.StandardOutput.EndOfStream)
                {
                    var line = await process.StandardOutput.ReadLineAsync();
                    if (line is null)
                    {
                        break;
                    }

                    if (line.StartsWith("STATUS:", StringComparison.Ordinal))
                    {
                        startupTcs.TrySetResult(true);
                        StatusChanged?.Invoke(this, line["STATUS:".Length..].Trim());
                    }
                    else if (line.StartsWith("TEXT:", StringComparison.Ordinal))
                    {
                        startupTcs.TrySetResult(true);
                        var recognized = line["TEXT:".Length..].Trim();
                        if (!string.IsNullOrWhiteSpace(recognized))
                        {
                            OnTextRecognized(recognized, language);
                        }
                    }
                    else if (line.StartsWith("ERROR:", StringComparison.Ordinal))
                    {
                        reportedError = true;
                        var errorMessage = line["ERROR:".Length..].Trim();
                        startupTcs.TrySetException(new InvalidOperationException(errorMessage));
                        ErrorOccurred?.Invoke(this, errorMessage);
                    }
                }

                await Task.WhenAll(process.WaitForExitAsync(CancellationToken.None), stderrTask);

                if (!reportedError && !_stopRequested && process.ExitCode != 0)
                {
                    var stderrText = stderrBuffer.ToString().Trim();
                    var fallbackMsg = string.IsNullOrWhiteSpace(stderrText)
                        ? $"Canlı konuşma tanıma servisi başlatılamadı (çıkış kodu: {process.ExitCode}). Test için 'Simülasyon Testi' butonunu kullanabilirsiniz."
                        : $"Canlı konuşma tanıma başlatılamadı: {stderrText}";

                    startupTcs.TrySetException(new InvalidOperationException(fallbackMsg));
                    ErrorOccurred?.Invoke(this, fallbackMsg);
                }
                else
                {
                    startupTcs.TrySetResult(true);
                }
            }
            catch (Exception ex) when (!_stopRequested)
            {
                startupTcs.TrySetException(ex);
                ErrorOccurred?.Invoke(this, ex.Message);
            }
            finally
            {
                if (!_stopRequested)
                {
                    IsListening = false;
                }
            }
        }, cancellationToken);

        await startupTcs.Task.WaitAsync(cancellationToken);
    }

    private async Task<string> TranscribeOnMacOsAsync(
        string audioFilePath,
        string language,
        CancellationToken cancellationToken)
    {
        var scriptPath = Path.Combine(Path.GetTempPath(), $"ymh219_stt_file_{Guid.NewGuid():N}.swift");
        var moduleCacheDir = Path.Combine(Path.GetTempPath(), "ymh219-swift-cache");
        Directory.CreateDirectory(moduleCacheDir);

        var swiftScript = """
            import Foundation
            import Speech

            let args = CommandLine.arguments
            guard args.count >= 3 else {
                print("ERROR:Dosya yolu veya dil parametresi eksik.")
                exit(1)
            }

            let filePath = args[1]
            let localeId = args[2]
            let status = SFSpeechRecognizer.authorizationStatus()

            guard status == .authorized else {
                print("ERROR:macOS konuşma tanıma izni verilmemiş. Sistem Ayarları üzerinden izin verin veya Simülasyon Testi kullanın.")
                exit(2)
            }

            guard let recognizer = SFSpeechRecognizer(locale: Locale(identifier: localeId)), recognizer.isAvailable else {
                print("ERROR:Seçili dil için konuşma tanıma motoru kullanılamıyor.")
                exit(3)
            }

            let semaphore = DispatchSemaphore(value: 0)
            let request = SFSpeechURLRecognitionRequest(url: URL(fileURLWithPath: filePath))
            var finalResult = ""

            recognizer.recognitionTask(with: request) { result, error in
                if let error = error {
                    print("ERROR:\(error.localizedDescription)")
                    semaphore.signal()
                    return
                }
                if let result = result, result.isFinal {
                    finalResult = result.bestTranscription.formattedString
                    print("TEXT:\(finalResult)")
                    semaphore.signal()
                }
            }

            _ = semaphore.wait(timeout: .now() + 30)
            """;

        try
        {
            await File.WriteAllTextAsync(scriptPath, swiftScript, new UTF8Encoding(false), cancellationToken);

            var startInfo = new ProcessStartInfo
            {
                FileName = "swift",
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                StandardOutputEncoding = Encoding.UTF8,
                CreateNoWindow = true
            };
            startInfo.Environment["TMPDIR"] = Path.GetTempPath();
            startInfo.Environment["CLANG_MODULE_CACHE_PATH"] = moduleCacheDir;
            startInfo.ArgumentList.Add("-module-cache-path");
            startInfo.ArgumentList.Add(moduleCacheDir);
            startInfo.ArgumentList.Add(scriptPath);
            startInfo.ArgumentList.Add(audioFilePath);
            startInfo.ArgumentList.Add(language);

            using var process = Process.Start(startInfo)
                ?? throw new InvalidOperationException("macOS ses dosyası çözümleme süreci başlatılamadı.");

            var output = await process.StandardOutput.ReadToEndAsync(cancellationToken);
            await process.WaitForExitAsync(cancellationToken);

            foreach (var line in output.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                if (line.StartsWith("ERROR:", StringComparison.Ordinal))
                {
                    throw new InvalidOperationException(line["ERROR:".Length..].Trim());
                }

                if (line.StartsWith("TEXT:", StringComparison.Ordinal))
                {
                    var text = line["TEXT:".Length..].Trim();
                    OnTextRecognized(text, language, audioFilePath);
                    return text;
                }
            }

            throw new InvalidOperationException("Ses dosyasından metin çözümlenemedi.");
        }
        finally
        {
            TryDeleteFile(scriptPath);
        }
    }

    private async Task<string> TranscribeOnWindowsAsync(
        string audioFilePath,
        string language,
        CancellationToken cancellationToken)
    {
        var pathBase64 = Convert.ToBase64String(Encoding.UTF8.GetBytes(audioFilePath));
        var langLiteral = string.IsNullOrWhiteSpace(language) ? "tr-TR" : language.Trim();

        var script = $$"""
            [Console]::OutputEncoding = [System.Text.Encoding]::UTF8
            try {
                Add-Type -AssemblyName System.Speech
                $file = [System.Text.Encoding]::UTF8.GetString([Convert]::FromBase64String('{{pathBase64}}'))
                $culture = [System.Globalization.CultureInfo]::GetCultureInfo('{{langLiteral}}')
                $recognizer = New-Object System.Speech.Recognition.SpeechRecognitionEngine($culture)
                $recognizer.LoadGrammar((New-Object System.Speech.Recognition.DictationGrammar))
                $recognizer.SetInputToWaveFile($file)
                $result = $recognizer.Recognize()
                if ($null -ne $result -and -not [string]::IsNullOrWhiteSpace($result.Text)) {
                    Write-Output ("TEXT:" + $result.Text)
                } else {
                    Write-Output "ERROR:Ses dosyasında tanınabilir konuşma bulunamadı."
                }
                $recognizer.Dispose()
            } catch {
                Write-Output ("ERROR:" + $_.Exception.Message)
            }
            """;

        var startInfo = new ProcessStartInfo
        {
            FileName = "powershell",
            UseShellExecute = false,
            RedirectStandardOutput = true,
            StandardOutputEncoding = Encoding.UTF8,
            CreateNoWindow = true
        };
        startInfo.ArgumentList.Add("-NoProfile");
        startInfo.ArgumentList.Add("-NonInteractive");
        startInfo.ArgumentList.Add("-Command");
        startInfo.ArgumentList.Add(script);

        using var process = Process.Start(startInfo)
            ?? throw new InvalidOperationException("Windows ses çözümleme süreci başlatılamadı.");

        var output = await process.StandardOutput.ReadToEndAsync(cancellationToken);
        await process.WaitForExitAsync(cancellationToken);

        foreach (var line in output.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (line.StartsWith("ERROR:", StringComparison.Ordinal))
            {
                throw new InvalidOperationException(line["ERROR:".Length..].Trim());
            }

            if (line.StartsWith("TEXT:", StringComparison.Ordinal))
            {
                var text = line["TEXT:".Length..].Trim();
                OnTextRecognized(text, language, audioFilePath);
                return text;
            }
        }

        throw new InvalidOperationException("Ses dosyası metne dönüştürülemedi.");
    }

    private static string BuildMacOsLiveSpeechSwiftScript() => """
        import Foundation
        import AVFoundation
        import Speech

        let localeId = CommandLine.arguments.count > 1 ? CommandLine.arguments[1] : "tr-TR"

        let micStatus = AVCaptureDevice.authorizationStatus(for: .audio)
        let hasMicKey = Bundle.main.object(forInfoDictionaryKey: "NSMicrophoneUsageDescription") != nil

        if micStatus == .denied || micStatus == .restricted {
            print("ERROR:Mikrofon erişim izni reddedildi. Lütfen macOS Sistem Ayarları > Gizlilik ve Güvenlik > Mikrofon bölümünden izin verin.")
            fflush(stdout)
            exit(2)
        }

        if micStatus == .notDetermined && !hasMicKey {
            print("ERROR:Doğrudan dotnet run ile çalışırken macOS mikrofon gizlilik anahtarı (NSMicrophoneUsageDescription) bulunamadığı için canlı mikrofon izni açılamadı. Test için 'Simülasyon Testi' butonunu kullanabilirsiniz.")
            fflush(stdout)
            exit(2)
        }

        let speechStatus = SFSpeechRecognizer.authorizationStatus()
        let hasSpeechKey = Bundle.main.object(forInfoDictionaryKey: "NSSpeechRecognitionUsageDescription") != nil

        if speechStatus == .denied || speechStatus == .restricted {
            print("ERROR:macOS Konuşma Tanıma izni reddedildi. Sistem Ayarları > Gizlilik ve Güvenlik > Konuşma Tanıma bölümünü kontrol edin.")
            fflush(stdout)
            exit(3)
        }

        if speechStatus == .notDetermined && !hasSpeechKey {
            print("ERROR:macOS Konuşma Tanıma gizlilik anahtarı (NSSpeechRecognitionUsageDescription) bulunamadı. Test için 'Simülasyon Testi' butonunu kullanabilirsiniz.")
            fflush(stdout)
            exit(3)
        }

        guard let recognizer = SFSpeechRecognizer(locale: Locale(identifier: localeId)), recognizer.isAvailable else {
            print("ERROR:Seçili dil (\(localeId)) için macOS konuşma tanıma servisi şu anda kullanılamıyor.")
            fflush(stdout)
            exit(4)
        }

        let audioEngine = AVAudioEngine()
        let inputNode = audioEngine.inputNode
        let recordingFormat = inputNode.outputFormat(forBus: 0)

        guard recordingFormat.channelCount > 0, recordingFormat.sampleRate > 0 else {
            print("ERROR:Aktif bir mikrofon giriş aygıtı algılanamadı.")
            fflush(stdout)
            exit(5)
        }

        let request = SFSpeechAudioBufferRecognitionRequest()
        request.shouldReportPartialResults = false

        inputNode.installTap(onBus: 0, bufferSize: 1024, format: recordingFormat) { buffer, _ in
            request.append(buffer)
        }

        do {
            audioEngine.prepare()
            try audioEngine.start()
        } catch {
            print("ERROR:Ses motoru başlatılamadı: \(error.localizedDescription)")
            fflush(stdout)
            exit(6)
        }

        print("STATUS:macOS mikrofon dinleniyor...")
        fflush(stdout)

        let task = recognizer.recognitionTask(with: request) { result, error in
            if let result = result, result.isFinal {
                let text = result.bestTranscription.formattedString.trimmingCharacters(in: .whitespacesAndNewlines)
                if !text.isEmpty {
                    print("TEXT:\(text)")
                    fflush(stdout)
                }
            }
            if let error = error {
                print("ERROR:Konuşma tanıma hatası: \(error.localizedDescription)")
                fflush(stdout)
            }
        }

        while let line = readLine() {
            if line.trimmingCharacters(in: .whitespacesAndNewlines) == "STOP" {
                break
            }
        }

        audioEngine.stop()
        inputNode.removeTap(onBus: 0)
        request.endAudio()
        task.finish()
        """;

    protected void OnTextRecognized(string text, string language = "tr-TR", string? audioFilePath = null)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return;
        }

        var trimmed = text.Trim();
        _lastRecognizedText = trimmed;

        var record = new SpeechRecord(
            SpeechDirection.SpeechToText,
            trimmed,
            CurrentPlatform,
            language: language,
            audioFilePath: audioFilePath);
        record.MarkCompleted();
        AddRecord(record);

        TextRecognized?.Invoke(this, trimmed);
    }

    private void CleanupListeningResources()
    {
        lock (_syncLock)
        {
            SafeKillProcess(_activeProcess);
            _activeProcess = null;
            _listeningCts?.Dispose();
            _listeningCts = null;
            _readerTask = null;

            if (!string.IsNullOrWhiteSpace(_tempScriptPath))
            {
                TryDeleteFile(_tempScriptPath);
                _tempScriptPath = null;
            }
        }
    }

    private static void TryDeleteFile(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch
        {
            // Ignore temp cleanup failure.
        }
    }

    public void Dispose()
    {
        CleanupListeningResources();
        GC.SuppressFinalize(this);
    }
}
