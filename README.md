# YMH219-SpeechApp

**YMH219-SpeechApp**, C# ve .NET 8 ile geliştirilmiş, **Nesne Tabanlı Programlama (NTP)** dersi kapsamında tasarlanan, hem **macOS** hem de **Windows** üzerinde çalışan **Avalonia UI** tabanlı çift yönlü **Text-to-Speech (TTS)** ve **Speech-to-Text (STT)** masaüstü uygulamasıdır.

---

## Kullanılan Teknolojiler

- **Programlama Dili:** C# (12)
- **Framework / Çalışma Zamanı:** .NET 8 (`net8.0`, `<RollForward>LatestMajor</RollForward>` ile .NET 9/10 uyumluluğu)
- **Arayüz Kütüphanesi:** Avalonia UI `11.2.1` (`Avalonia.Desktop`, `Avalonia.Themes.Fluent`, `Avalonia.Fonts.Inter`)
- **Platform Konuşma Altyapıları:**
  - **macOS:** Yerel `say` komutu (TTS), `AVAudioEngine` & `SFSpeechRecognizer` (STT)
  - **Windows:** `System.Speech.Synthesis.SpeechSynthesizer` (TTS), `System.Speech.Recognition.SpeechRecognitionEngine` (STT)
- **Mimari Yaklaşım:** MVVM + Arayüz ve Kalıtım tabanlı OOP servis katmanı (`ITextToSpeechService`, `ISpeechToTextService`, `CrossPlatformSpeechService`, `TextToSpeechService`, `SpeechToTextService`, `SpeechRecord`)

---

## Kurulum ve Çalıştırma Adımları

### Gereksinimler
- [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0) (veya `RollForward` desteği sayesinde .NET 9 / .NET 10 SDK)
- macOS (Apple Silicon / Intel) veya Windows 10/11

### Adımlar

1. **Projeyi klonlayın ve klasöre girin:**
   ```bash
   git clone <repo-url>
   cd YMH219-SpeechApp
   ```

2. **Bağımlılıkları yükleyin:**
   ```bash
   dotnet restore
   ```

3. **Uygulamayı derleyin ve çalıştırın:**
   ```bash
   dotnet run
   ```

---

## Uygulamanın Temel Özellikleri

- **Metin Seslendirme (Text-to-Speech):**
  - Çok satırlı metin girişi ve yüklü sistem sesleri arasından seçim yapabilme (ör. macOS'te `Yelda (tr_TR)`, Windows'ta `System.Speech` sesleri).
  - Konuşmayı **Sesli Oku** ile başlatma, **Durdur** ile aktif süreci anında sonlandırma ve **Temizle** ile alanı sıfırlama.
- **Konuşma Hızı Kontrolü:**
  - `0.5x` ile `2.0x` arasında adım adım ayarlanabilen konuşma hızı (`Slider`) ve anlık hız göstergesi.
- **Konuşma Tanıma (Speech-to-Text):**
  - Seçilebilir dil desteği (`tr-TR`, `en-US`, `de-DE`, `fr-FR`) ile mikrofon dinleme (**Mikrofonu Başlat** / **Durdur**).
  - Donanım veya izin kısıtlaması olan ortamlarda akışı test edebilmek için **Simülasyon Testi** desteği.
- **Zaman Damgalı Kayıt ve `.txt` Dışa Aktarma:**
  - Tanınan her konuşma `[HH:mm:ss]` zaman damgasıyla metin alanına eklenir.
  - Tüm TTS ve STT işlemleri `SpeechRecord` nesneleri olarak **İşlem Geçmişi** listesinde saklanır.
  - Tanınan metinler **Metni .txt Olarak Kaydet** butonu aracılığıyla UTF-8 `.txt` dosyası olarak dışa aktarılabilir.
- **Hata Yönetimi ve Durum Göstergesi:**
  - Üst bölümde aktif durumu gösteren renkli durum rozeti yer alır (`Hazır`, `Sesli Okunuyor...`, `Mikrofon Dinleniyor...`, `İşlem Tamamlandı`, `Hata / Uyarı`).
  - Boş metin okutma girişimi, mikrofon izni reddi, ses aygıtı eksikliği veya servis hataları `try-catch` ile yakalanarak uygulama çökmeden kullanıcıya arayüzde net bildirim olarak gösterilir.

---

## Proje Klasör Yapısı

```text
YMH219-SpeechApp/
├── Models/
│   ├── SpeechDirection.cs
│   └── SpeechRecord.cs
├── Services/
│   ├── Interfaces/
│   │   ├── ITextToSpeechService.cs
│   │   └── ISpeechToTextService.cs
│   ├── CrossPlatformSpeechService.cs
│   ├── TextToSpeechService.cs
│   └── SpeechToTextService.cs
├── ViewModels/
│   ├── ViewModelBase.cs
│   ├── RelayCommand.cs
│   └── MainWindowViewModel.cs
├── Views/
│   ├── MainWindow.axaml
│   └── MainWindow.axaml.cs
├── screenshots/
│   ├── ss1.png
│   └── ss2.png
├── App.axaml
├── App.axaml.cs
├── Program.cs
├── YMH219-SpeechApp.csproj
├── YMH219-SpeechApp.sln
├── .gitignore
└── README.md
```

---

## Ekran Görüntüleri

### Ana Arayüz ve Text-to-Speech / Durum Rozeti
![Ana Arayüz Ekran Görüntüsü 1](screenshots/ss1.png)

### Speech-to-Text, Zaman Damgalı Kayıt ve İşlem Geçmişi
![Ana Arayüz Ekran Görüntüsü 2](screenshots/ss2.png)

---

## Bilinen Sınırlamalar / Geliştirme Notları

- **Platform Seçimi:** macOS geliştirme ortamı nedeniyle cross-platform **Avalonia UI** tercih edilmiştir; bu sayede aynı C# kod tabanı hem macOS hem de Windows masaüstü ortamlarında çalışabilmektedir.
- **macOS Mikrofon ve Konuşma Tanıma İzinleri:** Uygulama `.app` paketi (`Info.plist` içinde `NSMicrophoneUsageDescription` ve `NSSpeechRecognitionUsageDescription` anahtarları) olmadan doğrudan `dotnet run` ile çalıştırıldığında macOS gizlilik politikası (TCC) nedeniyle canlı mikrofon erişimi engellenebilir. Bu durumda uygulama çökmeden kullanıcıyı bilgilendirir ve test amacıyla **Simülasyon Testi** akışı sorunsuz kullanılabilir.
- **Windows Konuşma Tanıma Paketi:** Windows üzerinde canlı STT için ilgili dilin Windows Konuşma Tanıma paketinin ve bir mikrofon giriş aygıtının sistemde etkin olması gerekir.
- **.NET Çalışma Zamanı:** Proje `net8.0` hedeflemektedir; yalnızca .NET 9 veya .NET 10 runtime kurulu sistemlerde de doğrudan çalışabilmesi için `RollForward=LatestMajor` yapılandırması eklenmiştir.

---

## Öğrenci Bilgileri

- **Ad Soyad:** Enise Hayat Göğebakan
- **Öğrenci Numarası:** 220541065
- **Ders:** YMH219 — Nesne Tabanlı Programlama
