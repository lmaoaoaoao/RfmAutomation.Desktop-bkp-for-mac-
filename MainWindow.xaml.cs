using System.Diagnostics;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Extensions.Configuration;
using Microsoft.Win32;
using RfmAutomation.Desktop.Models;
using RfmAutomation.Desktop.Services;

namespace RfmAutomation.Desktop;

public partial class MainWindow : Window
{
    private readonly string _settingsPath;
    private readonly RfmOptions _options;
    private readonly CertificateProvider _certificateProvider;
    private readonly EnvelopeLogger _envelopeLogger;
    private RfmApiClient _apiClient;

    private string? _lastTeId;
    private string? _lastMvkId;
    private string? _lastUnId;

    public MainWindow()
    {
        InitializeComponent();

        _settingsPath = Path.Combine(AppContext.BaseDirectory, "appsettings.json");

        var configuration = new ConfigurationBuilder()
            .AddJsonFile(_settingsPath, optional: false, reloadOnChange: false)
            .Build();

        _options = configuration.GetSection("Rfm").Get<RfmOptions>()
                   ?? throw new InvalidOperationException("Не найдена секция Rfm в appsettings.json.");

        _certificateProvider = new CertificateProvider();
        _envelopeLogger = new EnvelopeLogger(_options);
        _apiClient = new RfmApiClient(_options, _certificateProvider, _envelopeLogger);

        InitUi();
        LoadSettingsToForm();
        CreateFolders();
    }

    private void InitUi()
    {
        ContourComboBox.SelectedIndex = _options.ActiveContour == "Production" ? 1 : 0;
        StoreLocationComboBox.SelectedIndex = 0;
    }

    private ContourOptions CurrentContour => _options.GetActiveContour();

    private void LoadSettingsToForm()
    {
        var contour = CurrentContour;

        BaseUrlTextBox.Text = contour.BaseUrl;
        UserNameTextBox.Text = contour.UserName;
        PasswordBox.Password = contour.Password;
        CertificateThumbprintTextBox.Text = contour.CertificateThumbprint;
        StoragePathTextBox.Text = _options.Storage.BasePath;

        StoreLocationComboBox.SelectedIndex =
            contour.CertificateStoreLocation.Equals("LocalMachine", StringComparison.OrdinalIgnoreCase) ? 1 : 0;

        FooterTextBlock.Text = $"Активный контур: {contour.DisplayName}";
    }

    private void SaveFormToSettings()
    {
        var contour = CurrentContour;

        contour.BaseUrl = BaseUrlTextBox.Text.Trim();
        contour.UserName = UserNameTextBox.Text.Trim();
        contour.Password = PasswordBox.Password;
        contour.CertificateThumbprint = CertificateThumbprintTextBox.Text.Trim();
        contour.CertificateStoreLocation = ((ComboBoxItem)StoreLocationComboBox.SelectedItem).Content?.ToString() ?? "CurrentUser";
        _options.Storage.BasePath = StoragePathTextBox.Text.Trim();

        _apiClient.Reset();
    }

    private async void SaveSettingsButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            SaveFormToSettings();
            await SaveSettingsFileAsync();

            SettingsResultTextBlock.Text = "Настройки сохранены.";
            FooterTextBlock.Text = "Настройки сохранены.";
        }
        catch (Exception ex)
        {
            ShowError(ex);
        }
    }

    private async Task SaveSettingsFileAsync()
    {
        var root = new
        {
            Rfm = _options
        };

        var json = JsonSerializer.Serialize(root, new JsonSerializerOptions
        {
            WriteIndented = true
        });

        await File.WriteAllTextAsync(_settingsPath, json);
    }

    private void SelectCertificateButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var cert = _certificateProvider.SelectCertificate();

            if (cert == null)
                return;

            CertificateThumbprintTextBox.Text = cert.Thumbprint;
            SettingsResultTextBlock.Text =
                $"Выбран сертификат:\n{cert.Subject}\nДействует до: {cert.NotAfter}\nThumbprint: {cert.Thumbprint}";
        }
        catch (Exception ex)
        {
            ShowError(ex);
        }
    }

    private void CheckCertificateButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            SaveFormToSettings();

            var cert = _certificateProvider.GetCertificate(CurrentContour);

            SettingsResultTextBlock.Text =
                $"Сертификат найден.\n\n" +
                $"Subject: {cert.Subject}\n" +
                $"Issuer: {cert.Issuer}\n" +
                $"Действует с: {cert.NotBefore}\n" +
                $"Действует до: {cert.NotAfter}\n" +
                $"Thumbprint: {cert.Thumbprint}\n" +
                $"Закрытый ключ: {cert.HasPrivateKey}";
        }
        catch (Exception ex)
        {
            ShowError(ex);
        }
    }

    private void CreateFoldersButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            SaveFormToSettings();
            CreateFolders();
            SettingsResultTextBlock.Text = "Рабочие папки созданы.";
        }
        catch (Exception ex)
        {
            ShowError(ex);
        }
    }

    private void CreateFolders()
    {
        var folders = new[]
        {
            _options.Storage.BasePath,
            Path.Combine(_options.Storage.BasePath, "Logs"),
            Path.Combine(_options.Storage.BasePath, "Catalogs"),
            Path.Combine(_options.Storage.BasePath, "Tickets"),
            Path.Combine(_options.Storage.BasePath, "Envelopes"),
            Path.Combine(_options.Storage.BasePath, "Outbox"),
            Path.Combine(_options.Storage.BasePath, "Sent"),
            Path.Combine(_options.Storage.BasePath, "Error")
        };

        foreach (var folder in folders)
            Directory.CreateDirectory(folder);
    }

    private void ContourComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!IsLoaded)
            return;

        if (ContourComboBox.SelectedItem is ComboBoxItem item && item.Tag is string tag)
        {
            SaveFormToSettings();
            _options.ActiveContour = tag;
            _apiClient.Reset();
            AuthStatusTextBlock.Text = "Не авторизован";
            AuthStatusTextBlock.Foreground = System.Windows.Media.Brushes.Goldenrod;
            LoadSettingsToForm();
        }
    }

    private async void AuthButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            SetBusy("Авторизация...");
            SaveFormToSettings();

            await _apiClient.AuthenticateAsync();

            AuthStatusTextBlock.Text = "Авторизован";
            AuthStatusTextBlock.Foreground = System.Windows.Media.Brushes.LightGreen;
            FooterTextBlock.Text = "Авторизация выполнена.";
        }
        catch (Exception ex)
        {
            AuthStatusTextBlock.Text = "Ошибка";
            AuthStatusTextBlock.Foreground = System.Windows.Media.Brushes.IndianRed;
            ShowError(ex);
        }
        finally
        {
            SetReady();
        }
    }

    private async void TeInfoButton_Click(object sender, RoutedEventArgs e)
    {
        await RunCatalogInfo("suspect-catalogs/current-te21-catalog", "te21_info", id => _lastTeId = id);
    }

    private async void MvkInfoButton_Click(object sender, RoutedEventArgs e)
    {
        await RunCatalogInfo("suspect-catalogs/current-mvk-catalog", "mvk_info", id => _lastMvkId = id);
    }

    private async void UnInfoButton_Click(object sender, RoutedEventArgs e)
    {
        await RunCatalogInfo("suspect-catalogs-current-un-catalog", "un_info", id => _lastUnId = id);
    }

    private async void UnRuInfoButton_Click(object sender, RoutedEventArgs e)
    {
        await RunCatalogInfo("suspect-catalogs-current-un-catalog-rus", "un_ru_info", id => _lastUnId = id);
    }

    private async Task RunCatalogInfo(string url, string operation, Action<string?> saveId)
    {
        try
        {
            SetBusy("Получение информации о перечне...");
            SaveFormToSettings();

            var info = await _apiClient.GetCatalogInfoAsync(url, operation);
            saveId(info?.IdXml);

            CatalogResultTextBox.Text = JsonSerializer.Serialize(info, new JsonSerializerOptions { WriteIndented = true });
        }
        catch (Exception ex)
        {
            ShowErrorTo(CatalogResultTextBox, ex);
        }
        finally
        {
            SetReady();
        }
    }

    private async void TeDownloadButton_Click(object sender, RoutedEventArgs e)
    {
        await DownloadCatalog("suspect-catalogs/current-te21-file", _lastTeId, "te21", false);
    }

    private async void MvkDownloadButton_Click(object sender, RoutedEventArgs e)
    {
        await DownloadCatalog("suspect-catalogs/current-mvk-file-zip", _lastMvkId, "mvk", false);
    }

    private async void UnDownloadButton_Click(object sender, RoutedEventArgs e)
    {
        await DownloadCatalog("suspect-catalogs-current-un-file", _lastUnId, "un", true);
    }

    private async Task DownloadCatalog(string url, string? id, string prefix, bool isUn)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(id))
            {
                MessageBox.Show("Сначала получите информацию о перечне, чтобы получить idXml.");
                return;
            }

            SetBusy("Скачивание файла перечня...");

            var path = await _apiClient.DownloadCatalogFileAsync(url, id, prefix, isUn);

            CatalogResultTextBox.Text += $"\n\nФайл сохранен:\n{path}";
        }
        catch (Exception ex)
        {
            ShowErrorTo(CatalogResultTextBox, ex);
        }
        finally
        {
            SetReady();
        }
    }

    private void BrowseFesButton_Click(object sender, RoutedEventArgs e)
    {
        var path = BrowseFile("Все файлы|*.*");
        if (path != null)
            FesFileTextBox.Text = path;
    }

    private void BrowseSignButton_Click(object sender, RoutedEventArgs e)
    {
        var path = BrowseFile("Подписи|*.sig;*.sgn;*.p7s|Все файлы|*.*");
        if (path != null)
            SignFileTextBox.Text = path;
    }

    private async void SendFesButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            SetBusy("Отправка ФЭС...");
            SaveFormToSettings();

            var result = await _apiClient.SendFormalizedMessageAsync(
                FesFileTextBox.Text.Trim(),
                SignFileTextBox.Text.Trim());

            ShowFesResult(result);

            IdFormalizedMessageTextBox.Text = result?.IdFormalizedMessage ?? "";
            IdExternalTextBox.Text = result?.IdExternal ?? "";
        }
        catch (Exception ex)
        {
            ShowErrorTo(FesResultTextBox, ex);
        }
        finally
        {
            SetReady();
        }
    }

    private async void SendFesWithMchdButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            SetBusy("Отправка ФЭС с МЧД...");
            SaveFormToSettings();

            var mchd = SplitFiles(MchdFilesTextBox.Text);
            var mchdSigns = SplitFiles(MchdSignFilesTextBox.Text);

            var result = await _apiClient.SendFormalizedMessageWithMchdAsync(
                FesFileTextBox.Text.Trim(),
                SignFileTextBox.Text.Trim(),
                mchd,
                mchdSigns);

            ShowFesResult(result);

            IdFormalizedMessageTextBox.Text = result?.IdFormalizedMessage ?? "";
            IdExternalTextBox.Text = result?.IdExternal ?? "";
        }
        catch (Exception ex)
        {
            ShowErrorTo(FesResultTextBox, ex);
        }
        finally
        {
            SetReady();
        }
    }

    private async void CheckFesStatusButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            SetBusy("Проверка статуса ФЭС...");
            SaveFormToSettings();

            var result = await _apiClient.CheckFormalizedMessageStatusAsync(
                IdFormalizedMessageTextBox.Text.Trim(),
                IdExternalTextBox.Text.Trim());

            ShowFesResult(result);
        }
        catch (Exception ex)
        {
            ShowErrorTo(FesResultTextBox, ex);
        }
        finally
        {
            SetReady();
        }
    }

    private async void GetTicketButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            SetBusy("Получение квитанции...");
            SaveFormToSettings();

            var path = await _apiClient.GetFormalizedMessageTicketAsync(
                IdFormalizedMessageTextBox.Text.Trim(),
                IdExternalTextBox.Text.Trim());

            FesResultTextBox.Text += $"\n\nКвитанция сохранена:\n{path}";
        }
        catch (Exception ex)
        {
            ShowErrorTo(FesResultTextBox, ex);
        }
        finally
        {
            SetReady();
        }
    }

    private void ShowFesResult(FormalizedMessageResponse? result)
    {
        FesResultTextBox.Text = JsonSerializer.Serialize(result, new JsonSerializerOptions
        {
            WriteIndented = true
        });
    }

    private void RefreshJournalButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var envelopesDir = Path.Combine(_options.Storage.BasePath, "Envelopes");

            if (!Directory.Exists(envelopesDir))
            {
                JournalTextBox.Text = "Папка журнала отсутствует.";
                return;
            }

            var files = Directory.GetFiles(envelopesDir, "*.json")
                .OrderByDescending(File.GetLastWriteTime)
                .Take(30)
                .ToList();

            JournalTextBox.Text = string.Join(Environment.NewLine, files.Select(f =>
                $"{File.GetLastWriteTime(f):yyyy-MM-dd HH:mm:ss}  {Path.GetFileName(f)}"));
        }
        catch (Exception ex)
        {
            ShowErrorTo(JournalTextBox, ex);
        }
    }

    private void OpenStorageButton_Click(object sender, RoutedEventArgs e)
    {
        Directory.CreateDirectory(_options.Storage.BasePath);

        Process.Start(new ProcessStartInfo
        {
            FileName = _options.Storage.BasePath,
            UseShellExecute = true
        });
    }

    private static string? BrowseFile(string filter)
    {
        var dialog = new OpenFileDialog
        {
            Filter = filter,
            CheckFileExists = true
        };

        return dialog.ShowDialog() == true ? dialog.FileName : null;
    }

    private static List<string> SplitFiles(string text)
    {
        return text
            .Split([';', '\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .ToList();
    }

    private void SetBusy(string text)
    {
        FooterTextBlock.Text = text;
        IsEnabled = false;
    }

    private void SetReady()
    {
        IsEnabled = true;
        FooterTextBlock.Text = "Готово";
    }

    private void ShowError(Exception ex)
    {
        MessageBox.Show(ex.ToString(), "Ошибка", MessageBoxButton.OK, MessageBoxImage.Error);
    }

    private static void ShowErrorTo(TextBox textBox, Exception ex)
    {
        textBox.Text = ex.ToString();
    }
}