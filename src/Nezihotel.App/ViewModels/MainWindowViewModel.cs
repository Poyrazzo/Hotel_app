using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using System.Windows.Input;
using System.Windows.Media;
using Microsoft.Win32;
using Nezihotel.App.Services;
using Nezihotel.Core.Models;
using Nezihotel.Core.Services;

namespace Nezihotel.App.ViewModels;

public sealed class MainWindowViewModel : ViewModelBase
{
    private readonly IExcelImportService _excelImportService = new ExcelImportService();
    private readonly ITcmbCurrencyService _tcmbCurrencyService = new TcmbCurrencyService();
    private readonly IReportCalculationService _reportCalculationService = new TgaReportCalculator();
    private readonly IFinancialCalculationService _financialCalculationService = new TgaFinancialCalculator();
    private readonly IExcelExportService _excelExportService = new ExcelExportService();
    private readonly FileLogger _logger = new();

    private bool _isDarkMode;
    private bool _isBusy;
    private double _appFontSize = 14;
    private int _selectedYear = DateTime.Today.Year;
    private MonthOption _selectedMonth;
    private string? _selectedFilePath;
    private string? _totalNetRoomRevenueTryText;
    private string? _facilityOpenDaysText;
    private string? _manualRateText;
    private string _statusTitle = "Hazir";
    private string _statusMessage = "Rapor ayini secin, Akcam Excel dosyasini yukleyin ve hesaplama bilgilerini girin.";
    private string _progressState = "Beklemede";
    private ImportResult? _lastImportResult;
    private CurrencyRate? _currencyRate;
    private MonthlyReport? _currentMonthlyReport;

    public MainWindowViewModel()
    {
        Months = new ObservableCollection<MonthOption>(
        [
            new(1, "Ocak"),
            new(2, "Subat"),
            new(3, "Mart"),
            new(4, "Nisan"),
            new(5, "Mayis"),
            new(6, "Haziran"),
            new(7, "Temmuz"),
            new(8, "Agustos"),
            new(9, "Eylul"),
            new(10, "Ekim"),
            new(11, "Kasim"),
            new(12, "Aralik")
        ]);

        Years = new ObservableCollection<int>(Enumerable.Range(2025, Math.Max(3, DateTime.Today.Year - 2024 + 2)));
        _selectedMonth = Months.First(month => month.Number == DateTime.Today.Month);

        BrowseFileCommand = new RelayCommand(BrowseFile, () => !IsBusy);
        ImportFileCommand = new RelayCommand(ImportSelectedFile, () => !IsBusy && !string.IsNullOrWhiteSpace(SelectedFilePath));
        FetchCurrencyRateCommand = new RelayCommand(FetchCurrencyRate, () => !IsBusy);
        ApplyManualRateCommand = new RelayCommand(ApplyManualRate, () => !IsBusy);
        ProcessReportCommand = new RelayCommand(ProcessReport, () => !IsBusy);
        ExportReportCommand = new RelayCommand(ExportReport, () => !IsBusy && CurrentMonthlyReport is not null && !CurrentMonthlyReport.HasErrors);
        ExportDiagnosticsCommand = new RelayCommand(ExportDiagnostics, () => !IsBusy && ActivityLogEntries.Count > 0);
        ToggleThemeCommand = new RelayCommand(ToggleTheme);

        RefreshThemeBrushes();
        AddLog("Uygulama acildi.", "Bilgi");
    }

    public string WindowTitle => "Nezihotel TGA Raporlayici";

    public ObservableCollection<int> Years { get; }

    public ObservableCollection<MonthOption> Months { get; }

    public ObservableCollection<string> ImportMessages { get; } = [];

    public ObservableCollection<string> CurrencyMessages { get; } = [];

    public ObservableCollection<string> ValidationMessages { get; } = [];

    public ObservableCollection<ReportPreviewRow> PreviewRows { get; } = [];

    public ObservableCollection<ActivityLogEntry> ActivityLogEntries { get; } = [];

    public ObservableCollection<WorkflowStepViewModel> WorkflowSteps { get; } =
    [
        new("01", "Donem", "Yil ve ay secimi", true),
        new("02", "Excel", "Akcam dosyasi", false),
        new("03", "Gelir", "Net oda geliri ve acik gun", false),
        new("04", "Kur", "TCMB EUR/TRY", false),
        new("05", "Kontrol", "Raporu hazirla", false),
        new("06", "Aktar", "Excel cikti", false)
    ];

    public ICommand BrowseFileCommand { get; }

    public ICommand ImportFileCommand { get; }

    public ICommand FetchCurrencyRateCommand { get; }

    public ICommand ApplyManualRateCommand { get; }

    public ICommand ProcessReportCommand { get; }

    public ICommand ExportReportCommand { get; }

    public ICommand ExportDiagnosticsCommand { get; }

    public ICommand ToggleThemeCommand { get; }

    public int SelectedYear
    {
        get => _selectedYear;
        set
        {
            if (SetProperty(ref _selectedYear, value))
            {
                OnPropertyChanged(nameof(ReportingPeriodSummary));
                ClearMonthDependentResults();
            }
        }
    }

    public MonthOption SelectedMonth
    {
        get => _selectedMonth;
        set
        {
            if (SetProperty(ref _selectedMonth, value))
            {
                OnPropertyChanged(nameof(ReportingPeriodSummary));
                ClearMonthDependentResults();
            }
        }
    }

    public string ReportingPeriodSummary => $"{SelectedMonth.Name} {SelectedYear}";

    public string? SelectedFilePath
    {
        get => _selectedFilePath;
        private set
        {
            if (SetProperty(ref _selectedFilePath, value))
            {
                OnPropertyChanged(nameof(SelectedFileName));
                RaiseCommandStates();
            }
        }
    }

    public string SelectedFileName => string.IsNullOrWhiteSpace(SelectedFilePath)
        ? "Dosya secilmedi"
        : Path.GetFileName(SelectedFilePath);

    public string? TotalNetRoomRevenueTryText
    {
        get => _totalNetRoomRevenueTryText;
        set
        {
            if (SetProperty(ref _totalNetRoomRevenueTryText, value))
            {
                ClearPreparedReport();
            }
        }
    }

    public string? FacilityOpenDaysText
    {
        get => _facilityOpenDaysText;
        set
        {
            if (SetProperty(ref _facilityOpenDaysText, value))
            {
                ClearPreparedReport();
            }
        }
    }

    public string? ManualRateText
    {
        get => _manualRateText;
        set => SetProperty(ref _manualRateText, value);
    }

    public ImportResult? LastImportResult
    {
        get => _lastImportResult;
        private set
        {
            if (SetProperty(ref _lastImportResult, value))
            {
                OnPropertyChanged(nameof(ImportSummary));
            }
        }
    }

    public CurrencyRate? CurrencyRate
    {
        get => _currencyRate;
        private set
        {
            if (SetProperty(ref _currencyRate, value))
            {
                OnPropertyChanged(nameof(CurrencyRateSummary));
                ClearPreparedReport();
            }
        }
    }

    public string ImportSummary => LastImportResult is null
        ? "Henuz ice aktarma yapilmadi."
        : $"Okunan: {LastImportResult.TotalRows} | Kabul: {LastImportResult.AcceptedRows} | Atlanan: {LastImportResult.SkippedRows} | Uyari/Hata: {LastImportResult.Messages.Count}";

    public string CurrencyRateSummary => CurrencyRate is null
        ? "Kur secilmedi."
        : $"{CurrencyRate.Source}: {CurrencyRate.ForexSellingRate:N4} EUR/TRY | Tarih: {CurrencyRate.RateDate:yyyy-MM-dd}";

    public MonthlyReport? CurrentMonthlyReport
    {
        get => _currentMonthlyReport;
        private set
        {
            if (SetProperty(ref _currentMonthlyReport, value))
            {
                OnPropertyChanged(nameof(PreviewSummary));
                OnPropertyChanged(nameof(CanShowPreview));
                RaiseCommandStates();
            }
        }
    }

    public bool CanShowPreview => CurrentMonthlyReport is not null && PreviewRows.Count > 0;

    public string PreviewSummary => CurrentMonthlyReport is null
        ? "Rapor henuz hazirlanmadi."
        : $"Toplam: {CurrentMonthlyReport.NationalityMetrics.Sum(metric => metric.TotalEntrants)} giris, {CurrentMonthlyReport.FinancialSummary.TotalRoomNights} oda-gece, ortalama {CurrentMonthlyReport.FinancialSummary.AverageRoomPriceEur:N2} EUR.";

    public string StatusTitle
    {
        get => _statusTitle;
        private set => SetProperty(ref _statusTitle, value);
    }

    public string StatusMessage
    {
        get => _statusMessage;
        private set => SetProperty(ref _statusMessage, value);
    }

    public string ProgressState
    {
        get => _progressState;
        private set => SetProperty(ref _progressState, value);
    }

    public bool IsBusy
    {
        get => _isBusy;
        private set
        {
            if (SetProperty(ref _isBusy, value))
            {
                RaiseCommandStates();
            }
        }
    }

    public bool IsDarkMode
    {
        get => _isDarkMode;
        set
        {
            if (SetProperty(ref _isDarkMode, value))
            {
                RefreshThemeBrushes();
                OnPropertyChanged(nameof(ThemeModeText));
            }
        }
    }

    public string ThemeModeText => IsDarkMode ? "Koyu mod" : "Acik mod";

    public double AppFontSize
    {
        get => _appFontSize;
        set
        {
            var clamped = Math.Clamp(value, 12, 22);
            if (SetProperty(ref _appFontSize, clamped))
            {
                OnPropertyChanged(nameof(HeadingFontSize));
                OnPropertyChanged(nameof(TitleFontSize));
                OnPropertyChanged(nameof(SmallFontSize));
            }
        }
    }

    public double HeadingFontSize => AppFontSize + 6;

    public double TitleFontSize => AppFontSize + 13;

    public double SmallFontSize => Math.Max(11, AppFontSize - 2);

    public Brush AppBackgroundBrush { get; private set; } = Brushes.White;

    public Brush HeaderBrush { get; private set; } = Brushes.White;

    public Brush CardBrush { get; private set; } = Brushes.White;

    public Brush SecondaryCardBrush { get; private set; } = Brushes.White;

    public Brush PrimaryTextBrush { get; private set; } = Brushes.Black;

    public Brush SecondaryTextBrush { get; private set; } = Brushes.Black;

    public Brush MutedTextBrush { get; private set; } = Brushes.Black;

    public Brush BorderBrush { get; private set; } = Brushes.Gray;

    public Brush AccentBrush { get; private set; } = Brushes.SteelBlue;

    public Brush AccentTextBrush { get; private set; } = Brushes.White;

    private ReportingMonth CurrentReportingMonth => new(SelectedYear, SelectedMonth.Number);

    private void BrowseFile()
    {
        var dialog = new OpenFileDialog
        {
            Title = "Akcam Excel Dosyasi Sec",
            Filter = "Excel dosyalari (*.xlsx;*.xls)|*.xlsx;*.xls|Tum dosyalar (*.*)|*.*",
            CheckFileExists = true,
            Multiselect = false
        };

        if (dialog.ShowDialog() == true)
        {
            SelectedFilePath = dialog.FileName;
            LastImportResult = null;
            ImportMessages.Clear();
            ClearPreparedReport();
            SetStatus("Dosya secildi", "Dosyayi ice aktararak satir ozetini ve uyarilari gorebilirsiniz.", "Dosya secildi");
            MarkStep(2, true);
        }
    }

    private async void ImportSelectedFile()
    {
        if (string.IsNullOrWhiteSpace(SelectedFilePath))
        {
            return;
        }

        await RunBusyAsync("Excel ice aktariliyor", "Excel dosyasi okunuyor ve satirlar kontrol ediliyor.", async () =>
        {
            ImportMessages.Clear();
            ClearPreparedReport();
            LastImportResult = await _excelImportService.ImportAsync(SelectedFilePath, CurrentReportingMonth, CancellationToken.None);

            foreach (var message in LastImportResult.Messages.Take(20))
            {
                var rowText = message.SourceRowNumber is null ? string.Empty : $"Satir {message.SourceRowNumber}: ";
                ImportMessages.Add($"{TranslateSeverity(message.Severity)} - {rowText}{message.Message}");
            }

            if (LastImportResult.Messages.Count > 20)
            {
                ImportMessages.Add($"Ilk 20 mesaj gosteriliyor. Toplam mesaj: {LastImportResult.Messages.Count}.");
            }

            var title = LastImportResult.HasErrors ? "Ice aktarma hatali" : "Ice aktarma tamamlandi";
            var messageText = LastImportResult.HasErrors
                ? "Engelleyici hatalari duzeltmeden rapor hazirlanamaz."
                : "Excel satirlari rapor hesaplamasi icin hazir.";

            SetStatus(title, messageText, LastImportResult.HasErrors ? "Hata" : "Hazir");
            AddLog($"{title}: {LastImportResult.AcceptedRows} kabul, {LastImportResult.SkippedRows} atlandi.", LastImportResult.HasErrors ? "Hata" : "Bilgi");
        });
    }

    private async void FetchCurrencyRate()
    {
        await RunBusyAsync("TCMB kuru aliniyor", "Secili ay icin son is gunu kuru sorgulaniyor.", async () =>
        {
            CurrencyMessages.Clear();

            try
            {
                CurrencyRate = await _tcmbCurrencyService.GetEurTryForexSellingRateAsync(CurrentReportingMonth, CancellationToken.None);
                SetStatus("Kur alindi", "TCMB EUR/TRY doviz satis kuru rapora eklendi.", "Kur hazir");
                MarkStep(4, true);
                AddLog($"TCMB kuru alindi: {CurrencyRate.ForexSellingRate:N4} ({CurrencyRate.RateDate:yyyy-MM-dd}).", "Bilgi");
            }
            catch (TcmbCurrencyLookupException ex)
            {
                CurrencyRate = null;
                foreach (var message in ex.Messages)
                {
                    CurrencyMessages.Add($"{TranslateSeverity(message.Severity)} - {message.Message}");
                }

                SetStatus("TCMB kuru alinamadi", "Kuru elle girebilirsiniz. Elle girilen kur raporda belirtilecek.", "Elle kur gerekli");
                AddLog("TCMB kuru alinamadi. Elle kur girisi gerekli.", "Uyari");
            }
        });
    }

    private void ApplyManualRate()
    {
        if (!TryParseDecimal(ManualRateText, out var rate))
        {
            SetStatus("Kur gecersiz", "Elle girilen EUR/TRY kuru sayisal ve sifirdan buyuk olmalidir.", "Hata");
            return;
        }

        try
        {
            CurrencyRate = TcmbCurrencyService.CreateManualEurTryRate(rate, TcmbCurrencyService.GetLastBusinessDayOfMonth(CurrentReportingMonth));
            CurrencyMessages.Clear();
            SetStatus("Elle kur uygulandi", "EUR/TRY kuru rapor hesaplamasinda kullanilacak.", "Kur hazir");
            MarkStep(4, true);
            AddLog($"Elle kur uygulandi: {CurrencyRate.ForexSellingRate:N4}.", "Bilgi");
        }
        catch (ArgumentOutOfRangeException ex)
        {
            SetStatus("Kur gecersiz", ex.Message, "Hata");
        }
    }

    private async void ProcessReport()
    {
        ValidationMessages.Clear();
        PreviewRows.Clear();
        CurrentMonthlyReport = null;

        if (LastImportResult is null)
        {
            ValidationMessages.Add("Excel dosyasi ice aktarilmali.");
        }
        else if (LastImportResult.HasErrors)
        {
            ValidationMessages.Add("Ice aktarma hatalari duzeltilmeli.");
        }
        else if (LastImportResult.AcceptedRows == 0)
        {
            ValidationMessages.Add("Hesaplanacak kabul edilmis satir bulunamadi.");
        }

        if (!TryParseDecimal(TotalNetRoomRevenueTryText, out var revenue) || revenue < 0)
        {
            ValidationMessages.Add("Toplam net oda geliri gecerli bir TRY tutari olmalidir.");
        }

        if (!int.TryParse(FacilityOpenDaysText, out var openDays) || openDays < 0 || openDays > CurrentReportingMonth.DaysInMonth)
        {
            ValidationMessages.Add($"Acik gun sayisi 0 ile {CurrentReportingMonth.DaysInMonth} arasinda olmalidir.");
        }

        if (CurrencyRate is null)
        {
            ValidationMessages.Add("TCMB kuru alinmali veya elle kur girilmelidir.");
        }

        if (ValidationMessages.Count > 0)
        {
            SetStatus("Eksik bilgiler var", "Rapor hazirlanmadan once dogrulama mesajlarini kontrol edin.", "Dogrulama gerekli");
            AddLog("Rapor dogrulamasi basarisiz. Eksik veya hatali bilgiler var.", "Uyari");
            return;
        }

        await RunBusyAsync("Rapor hazirlaniyor", "Misafir verileri hesaplanıyor ve onizleme tablosu olusturuluyor.", async () =>
        {
            var report = await Task.Run(() =>
            {
                var calculation = _reportCalculationService.Calculate(CurrentReportingMonth, LastImportResult!.Stays);
                var inputs = new FinancialInputs(openDays, revenue, CurrencyRate!);
                return _financialCalculationService.CreateMonthlyReport(calculation, inputs);
            });

            CurrentMonthlyReport = report;
            foreach (var metric in report.NationalityMetrics)
            {
                PreviewRows.Add(ReportPreviewRow.FromMetric(metric));
            }
            OnPropertyChanged(nameof(PreviewSummary));
            OnPropertyChanged(nameof(CanShowPreview));

            foreach (var messageItem in report.Messages.Where(message => message.Severity != ValidationSeverity.Info).Take(30))
            {
                var rowText = messageItem.SourceRowNumber is null ? string.Empty : $"Satir {messageItem.SourceRowNumber}: ";
                ValidationMessages.Add($"{TranslateSeverity(messageItem.Severity)} - {rowText}{messageItem.Message}");
            }

            if (report.HasErrors)
            {
                SetStatus("Rapor hatali", "Hesaplama tamamlandi ancak engelleyici dogrulama hatalari var.", "Hata");
                AddLog("Rapor hesaplandi fakat dogrulama hatalari bulundu.", "Hata");
                return;
            }

            var message = $"Hesaplama hazir: {PreviewSummary}";
            SetStatus("Rapor hazir", message, "Hazir");
            MarkStep(3, true);
            MarkStep(5, true);
            AddLog($"Rapor hazirlandi. {report.NationalityMetrics.Count} milliyet satiri olustu.", "Bilgi");
        });
    }

    private async void ExportReport()
    {
        if (CurrentMonthlyReport is null || CurrentMonthlyReport.HasErrors)
        {
            SetStatus("Aktarma yapilamaz", "Once gecerli bir rapor hazirlayin.", "Beklemede");
            return;
        }

        var dialog = new SaveFileDialog
        {
            Title = "TGA Excel Raporunu Kaydet",
            Filter = "Excel calisma kitabi (*.xlsx)|*.xlsx",
            FileName = $"nezihotel-tga-{CurrentReportingMonth}.xlsx",
            DefaultExt = ".xlsx",
            AddExtension = true,
            OverwritePrompt = true
        };

        if (dialog.ShowDialog() != true)
        {
            return;
        }

        var targetPath = dialog.FileName;

        await RunBusyAsync("Excel aktariliyor", "TGA rapor calisma kitabi olusturuluyor.", async () =>
        {
            try
            {
                await _excelExportService.ExportAsync(CurrentMonthlyReport, targetPath, CancellationToken.None);
                MarkStep(6, true);
                SetStatus("Excel kaydedildi", $"Rapor su konuma kaydedildi: {targetPath}", "Hazir");
                AddLog($"TGA Excel raporu kaydedildi: {targetPath}", "Bilgi");
            }
            catch (IOException ex)
            {
                SetStatus("Dosya kaydedilemedi", $"Dosya yazilamadi. Acik bir Excel penceresi olabilir. {ex.Message}", "Hata");
                AddLog($"Excel kaydedilemedi: {ex.Message}", "Hata");
            }
            catch (UnauthorizedAccessException ex)
            {
                SetStatus("Dosya kaydedilemedi", $"Bu konuma yazma izni yok. {ex.Message}", "Hata");
                AddLog($"Excel kaydedilemedi: {ex.Message}", "Hata");
            }
        });
    }

    private void ExportDiagnostics()
    {
        var dialog = new SaveFileDialog
        {
            Title = "Tanilama Kaydini Kaydet",
            Filter = "Metin dosyasi (*.txt)|*.txt",
            FileName = $"nezihotel-tanilama-{DateTime.Now:yyyyMMdd-HHmm}.txt",
            OverwritePrompt = true
        };

        if (dialog.ShowDialog() != true)
        {
            return;
        }

        var lines = new List<string>
        {
            "Nezihotel TGA Raporlayici - Tanilama Kaydi",
            $"Olusturma zamani: {DateTime.Now:yyyy-MM-dd HH:mm:ss}",
            $"Rapor donemi: {ReportingPeriodSummary}",
            $"Secili dosya: {SelectedFilePath ?? "Yok"}",
            $"Log dosyasi: {_logger.CurrentLogFilePath ?? "Henuz olusturulmadi"}",
            ImportSummary,
            CurrencyRateSummary,
            PreviewSummary,
            string.Empty,
            "Aktivite Kaydi"
        };

        lines.AddRange(ActivityLogEntries.Select(entry => $"{entry.Timestamp:yyyy-MM-dd HH:mm:ss} [{entry.Level}] {entry.Message}"));

        File.WriteAllLines(dialog.FileName, lines);
        SetStatus("Tanilama kaydedildi", "Aktivite ve ozet bilgileri metin dosyasina aktarildi.", "Hazir");
        AddLog($"Tanilama kaydi kaydedildi: {dialog.FileName}", "Bilgi");
    }

    private void ToggleTheme()
    {
        IsDarkMode = !IsDarkMode;
    }

    private async Task RunBusyAsync(string title, string message, Func<Task> action)
    {
        try
        {
            IsBusy = true;
            SetStatus(title, message, "Calisiyor");
            await action();
        }
        catch (Exception ex)
        {
            _logger.LogException(title, ex);
            SetStatus("Islem basarisiz", "Beklenmeyen bir hata olustu. Ayrintilar tanilama/log kaydina yazildi.", "Hata");
            AddLog($"Islem basarisiz ({title}): {ex.Message}", "Hata");
        }
        finally
        {
            IsBusy = false;
        }
    }

    private void ClearPreparedReport()
    {
        if (CurrentMonthlyReport is null && PreviewRows.Count == 0)
        {
            return;
        }

        CurrentMonthlyReport = null;
        PreviewRows.Clear();
        ValidationMessages.Clear();
        ResetStepsAfter(4);
    }

    private void ClearMonthDependentResults()
    {
        LastImportResult = null;
        CurrencyRate = null;
        ImportMessages.Clear();
        CurrencyMessages.Clear();
        ValidationMessages.Clear();
        PreviewRows.Clear();
        CurrentMonthlyReport = null;
        ResetStepsAfter(1);
        SetStatus("Donem degisti", "Secili ay degistigi icin dosya ve kur bilgileri yeniden hazirlanmali.", "Beklemede");
        AddLog($"Rapor donemi degisti: {ReportingPeriodSummary}.", "Bilgi");
    }

    private void SetStatus(string title, string message, string progressState)
    {
        StatusTitle = title;
        StatusMessage = message;
        ProgressState = progressState;
    }

    private void MarkStep(int number, bool completed)
    {
        var step = WorkflowSteps.FirstOrDefault(item => item.Number == number.ToString("D2", CultureInfo.InvariantCulture));
        if (step is not null)
        {
            step.IsCompleted = completed;
        }
    }

    private void ResetStepsAfter(int stepNumber)
    {
        foreach (var step in WorkflowSteps.Where(item => int.Parse(item.Number, CultureInfo.InvariantCulture) > stepNumber))
        {
            step.IsCompleted = false;
        }
    }

    private void RaiseCommandStates()
    {
        if (BrowseFileCommand is RelayCommand browse)
        {
            browse.RaiseCanExecuteChanged();
        }

        if (ImportFileCommand is RelayCommand import)
        {
            import.RaiseCanExecuteChanged();
        }

        if (FetchCurrencyRateCommand is RelayCommand fetch)
        {
            fetch.RaiseCanExecuteChanged();
        }

        if (ApplyManualRateCommand is RelayCommand manual)
        {
            manual.RaiseCanExecuteChanged();
        }

        if (ProcessReportCommand is RelayCommand process)
        {
            process.RaiseCanExecuteChanged();
        }

        if (ExportReportCommand is RelayCommand export)
        {
            export.RaiseCanExecuteChanged();
        }

        if (ExportDiagnosticsCommand is RelayCommand diagnostics)
        {
            diagnostics.RaiseCanExecuteChanged();
        }
    }

    private void AddLog(string message, string level)
    {
        _logger.Log(level, message);
        ActivityLogEntries.Insert(0, new ActivityLogEntry(DateTime.Now, level, message));

        while (ActivityLogEntries.Count > 200)
        {
            ActivityLogEntries.RemoveAt(ActivityLogEntries.Count - 1);
        }

        if (ExportDiagnosticsCommand is RelayCommand diagnostics)
        {
            diagnostics.RaiseCanExecuteChanged();
        }
    }

    private void RefreshThemeBrushes()
    {
        if (IsDarkMode)
        {
            AppBackgroundBrush = Brush("#0F172A");
            HeaderBrush = Brush("#111827");
            CardBrush = Brush("#1F2937");
            SecondaryCardBrush = Brush("#273449");
            PrimaryTextBrush = Brush("#F8FAFC");
            SecondaryTextBrush = Brush("#CBD5E1");
            MutedTextBrush = Brush("#94A3B8");
            BorderBrush = Brush("#334155");
            AccentBrush = Brush("#38BDF8");
            AccentTextBrush = Brush("#082F49");
        }
        else
        {
            AppBackgroundBrush = Brush("#EEF2F7");
            HeaderBrush = Brush("#0F172A");
            CardBrush = Brush("#FFFFFF");
            SecondaryCardBrush = Brush("#F8FAFC");
            PrimaryTextBrush = Brush("#111827");
            SecondaryTextBrush = Brush("#374151");
            MutedTextBrush = Brush("#6B7280");
            BorderBrush = Brush("#CBD5E1");
            AccentBrush = Brush("#0EA5E9");
            AccentTextBrush = Brush("#FFFFFF");
        }

        OnPropertyChanged(nameof(AppBackgroundBrush));
        OnPropertyChanged(nameof(HeaderBrush));
        OnPropertyChanged(nameof(CardBrush));
        OnPropertyChanged(nameof(SecondaryCardBrush));
        OnPropertyChanged(nameof(PrimaryTextBrush));
        OnPropertyChanged(nameof(SecondaryTextBrush));
        OnPropertyChanged(nameof(MutedTextBrush));
        OnPropertyChanged(nameof(BorderBrush));
        OnPropertyChanged(nameof(AccentBrush));
        OnPropertyChanged(nameof(AccentTextBrush));
    }

    private static SolidColorBrush Brush(string color)
    {
        var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(color));
        brush.Freeze();
        return brush;
    }

    private static bool TryParseDecimal(string? value, out decimal result)
    {
        return decimal.TryParse(value, NumberStyles.Number, CultureInfo.CurrentCulture, out result) ||
               decimal.TryParse(value, NumberStyles.Number, CultureInfo.InvariantCulture, out result);
    }

    private static string TranslateSeverity(ValidationSeverity severity)
    {
        return severity switch
        {
            ValidationSeverity.Error => "Hata",
            ValidationSeverity.Warning => "Uyari",
            _ => "Bilgi"
        };
    }
}

public sealed record MonthOption(int Number, string Name);

public sealed class WorkflowStepViewModel : ViewModelBase
{
    private bool _isCompleted;

    public WorkflowStepViewModel(string number, string title, string description, bool isCompleted)
    {
        Number = number;
        Title = title;
        Description = description;
        _isCompleted = isCompleted;
    }

    public string Number { get; }

    public string Title { get; }

    public string Description { get; }

    public bool IsCompleted
    {
        get => _isCompleted;
        set => SetProperty(ref _isCompleted, value);
    }
}

public sealed record ReportPreviewRow(
    string Nationality,
    int EntrantsWeekday,
    int EntrantsWeekend,
    int PersonNightsWeekday,
    int PersonNightsWeekend,
    int RoomNightsWeekday,
    int RoomNightsWeekend,
    decimal AverageRoomPriceEur)
{
    public int TotalEntrants => EntrantsWeekday + EntrantsWeekend;

    public int TotalPersonNights => PersonNightsWeekday + PersonNightsWeekend;

    public int TotalRoomNights => RoomNightsWeekday + RoomNightsWeekend;

    public static ReportPreviewRow FromMetric(NationalityMetric metric)
    {
        return new ReportPreviewRow(
            metric.Nationality,
            metric.EntrantsWeekday,
            metric.EntrantsWeekend,
            metric.PersonNightsWeekday,
            metric.PersonNightsWeekend,
            metric.RoomNightsWeekday,
            metric.RoomNightsWeekend,
            metric.AverageRoomPriceEur);
    }
}

public sealed record ActivityLogEntry(DateTime Timestamp, string Level, string Message);
