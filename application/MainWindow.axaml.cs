
using System;
using System.Linq;
using System.Diagnostics;
using System.Collections.Generic;
using System.Text.Json;
using System.Globalization;

using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Threading;

using PilotReflexChallenge.Models;
using PilotReflexChallenge.Services;

namespace PilotReflexChallenge;

public partial class MainWindow : Window
{
    // SISTEM SABITLERI

    private const int HeartbeatIntervalMs = 2000;
    private const int ConnectionTimeoutMs = 6000;
    private const int MeasurementTimeoutMs = 12000;
    private const int ResetTimeoutMs = 3000;
    private const int MaxLogLength = 20000;

    // SERVISLER

    private readonly SerialService _serial = new();
    private readonly ExcelService _excel = new();
    private readonly DispatcherTimer _heartbeatTimer;

    // YARISMACI VERILERI

    private readonly List<Participant> _participants;

    private Participant? _activeParticipant;
    private LeaderboardWindow? _leaderboardWindow;

    private uint _sessionId;

    // BAGLANTI VE TEST DURUMLARI

    private bool _connected;
    private bool _deviceReady;
    private bool _testRunning;

    private long _lastResponse;
    private long _lastPing;
    private long _measurementStart;
    private long _resetStart;

    private ResetMode _resetMode;

    private enum ResetMode : byte
    {
        None,
        Synchronize,
        Recover,
        Cancel
    }

    public MainWindow()
    {
        InitializeComponent();

        _participants = _excel.Load();

        _sessionId = _participants.Count == 0
            ? 0
            : _participants.Max(p => p.SessionId);

        _serial.MessageReceived += (connectionId, message) =>
        {
            Dispatcher.UIThread.Post(() =>
            {
                if (connectionId != _serial.ConnectionId)
                    return;

                HandleSerialMessage(message);
            });
        };

        _heartbeatTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(250)
        };

        _heartbeatTimer.Tick += HeartbeatTick;
        _heartbeatTimer.Start();

        RefreshPorts();
        UpdateLeaderboard();
        UpdateControls();

        Closing += (_, e) =>
        {
            if (_activeParticipant?.IsCompleted == true)
            {
                e.Cancel = true;

                TestStatus.Text =
                    "Önce bekleyen Excel kaydını tamamlayın.";
            }
        };

        Closed += (_, _) =>
        {
            _heartbeatTimer.Stop();
            _leaderboardWindow?.Close();

            try
            {
                _serial.Dispose();
            }
            catch
            {
                // Uygulama kapanirken kaynak temizligi.
            }
        };
    }

    // ========================================
    // SERI PORT HABERLESMESI
    // ========================================

    private void RefreshPorts()
    {
        PortComboBox.ItemsSource = _serial.GetPorts();

        if (PortComboBox.ItemCount > 0)
            PortComboBox.SelectedIndex = 0;
    }

    private void RefreshPorts_Click(
        object? sender, RoutedEventArgs e)
    {
        RefreshPorts();
    }

    private void Connect_Click(
        object? sender, RoutedEventArgs e)
    {
        if (_connected)
            return;

        if (PortComboBox.SelectedItem is not string port)
        {
            Log("Seri port seçiniz.");
            return;
        }

        try
        {
            _serial.Connect(port);

            _connected = true;
            _deviceReady = false;
            _testRunning = false;
            _resetMode = ResetMode.None;

            _lastResponse = Stopwatch.GetTimestamp();
            _lastPing = _lastResponse;

            ConnectionStatus.Text = "ESP32 bekleniyor...";
            ConnectionStatus.Foreground = Brushes.Orange;

            TestStatus.Text = "Bağlantı doğrulanıyor...";

            Log($"Port açıldı: {port}");

            if (!SendCommand("PING"))
                return;
        }
        catch (Exception ex)
        {
            HandleConnectionLoss(
                $"Bağlantı hatası: {ex.Message}");
        }

        UpdateControls();
    }

    private void Disconnect_Click(
        object? sender, RoutedEventArgs e)
    {
        HandleConnectionLoss(
            "Bağlantı kullanıcı tarafından kesildi.");
    }

    private bool SendCommand(
        string command,
        bool showLog = true)
    {
        try
        {
            _serial.Send(command);

            if (showLog)
                Log($"TX: {command}");

            return true;
        }
        catch (Exception ex)
        {
            HandleConnectionLoss(
                $"Gönderme hatası: {ex.Message}");

            return false;
        }
    }

    // ========================================
    // HEARTBEAT VE ZAMAN ASIMI
    // ========================================

    private static double ElapsedMs(long timestamp)
    {
        return Stopwatch.GetElapsedTime(timestamp)
            .TotalMilliseconds;
    }

    private void HeartbeatTick(
        object? sender, EventArgs e)
    {
        if (!_connected)
            return;

        if (!_serial.IsConnected)
        {
            HandleConnectionLoss("Seri port kapandı.");
            return;
        }

        if (ElapsedMs(_lastResponse) >= ConnectionTimeoutMs)
        {
            HandleConnectionLoss(
                "ESP32 heartbeat zaman aşımı.");

            return;
        }

        if (_resetMode != ResetMode.None &&
            ElapsedMs(_resetStart) >= ResetTimeoutMs)
        {
            HandleConnectionLoss(
                "RESET komutuna yanıt alınamadı.");

            return;
        }

        if (_testRunning &&
            ElapsedMs(_measurementStart) >= MeasurementTimeoutMs)
        {
            _testRunning = false;

            Log("Ölçüm zaman aşımı.");

            TestStatus.Text =
                "Ölçüm yanıtı alınamadı. Cihaz sıfırlanıyor.";

            RequestReset(ResetMode.Recover);

            return;
        }

        if (ElapsedMs(_lastPing) >= HeartbeatIntervalMs)
        {
            _lastPing = Stopwatch.GetTimestamp();

            SendCommand("PING", false);
        }
    }

    private void HandleConnectionLoss(string reason)
    {
        _connected = false;
        _deviceReady = false;
        _testRunning = false;
        _resetMode = ResetMode.None;

        try
        {
            _serial.Disconnect();
        }
        catch (Exception ex)
        {
            Log($"Port kapatma hatası: {ex.Message}");
        }

        ConnectionStatus.Text = "Bağlantı yok";
        ConnectionStatus.Foreground = Brushes.OrangeRed;

        TestStatus.Text =
            _activeParticipant?.IsCompleted == true
                ? "Excel kaydı bekliyor."
                : _activeParticipant != null
                    ? "Bağlantı kesildi. Denemeler korundu."
                    : "ESP32 bağlantısı kesildi.";

        Log(reason);

        UpdateControls();
    }

    // ========================================
    // YARISMACI VE DENEME YONETIMI
    // ========================================

    private void Start_Click(
        object? sender, RoutedEventArgs e)
    {
        if (_activeParticipant?.IsCompleted == true)
        {
            SaveParticipant();
            return;
        }

        if (!_connected ||
            !_deviceReady ||
            _testRunning ||
            _resetMode != ResetMode.None)
        {
            return;
        }

        if (_activeParticipant == null)
        {
            string firstName =
                FirstNameInput.Text?.Trim() ?? "";

            string lastName =
                LastNameInput.Text?.Trim() ?? "";

            if (firstName.Length == 0 ||
                lastName.Length == 0)
            {
                TestStatus.Text = "Ad ve soyad giriniz.";
                return;
            }

            _activeParticipant = new Participant
            {
                FirstName = firstName,
                LastName = lastName
            };

            UpdateAttemptDisplay();
        }

        StartAttempt();
    }

    private void StartAttempt()
    {
        if (_activeParticipant == null)
            return;

        _activeParticipant.SessionId = ++_sessionId;

        _testRunning = true;
        _measurementStart = Stopwatch.GetTimestamp();

        TestStatus.Text =
            $"{_activeParticipant.AttemptCount + 1}. deneme başlatılıyor...";

        UpdateControls();

        SendCommand($"START {_sessionId}");
    }

    private void Reset_Click(
        object? sender, RoutedEventArgs e)
    {
        if (_activeParticipant?.IsCompleted == true)
        {
            TestStatus.Text =
                "Önce bekleyen Excel kaydını tamamlayın.";

            return;
        }

        if (!_connected)
        {
            CancelParticipant();
            return;
        }

        if (_resetMode != ResetMode.None)
            return;

        RequestReset(ResetMode.Cancel);
    }

    private void RequestReset(ResetMode mode)
    {
        _deviceReady = false;
        _testRunning = false;

        _resetMode = mode;
        _resetStart = Stopwatch.GetTimestamp();

        if (mode == ResetMode.Cancel)
        {
            TestStatus.Text = "Katılım iptal ediliyor...";
        }
        else if (mode == ResetMode.Synchronize)
        {
            TestStatus.Text = "ESP32 eşitleniyor...";
        }

        UpdateControls();

        SendCommand("RESET");
    }

    private void CancelParticipant()
    {
        _activeParticipant = null;
        _testRunning = false;

        FirstNameInput.Text = "";
        LastNameInput.Text = "";

        UpdateAttemptDisplay();

        TestStatus.Text = "Katılım iptal edildi.";

        UpdateControls();
    }

    private void UpdateControls()
    {
        bool hasParticipant = _activeParticipant != null;

        bool pendingSave =
            _activeParticipant?.IsCompleted == true;

        FirstNameInput.IsEnabled = !hasParticipant;
        LastNameInput.IsEnabled = !hasParticipant;

        StartButton.IsEnabled =
            pendingSave ||
            (_connected &&
             _deviceReady &&
             _serial.IsConnected &&
             !_testRunning &&
             _resetMode == ResetMode.None);

        int attempt =
            (_activeParticipant?.AttemptCount ?? 0) + 1;

        StartButton.Content = pendingSave
            ? "KAYDI TEKRAR DENE"
            : _testRunning
                ? "ÖLÇÜM YAPILIYOR"
                : $"{attempt}. DENEMEYİ BAŞLAT";
    }

    // ========================================
    // JSON VERI ISLEME
    // ========================================

    private void HandleSerialMessage(string message)
    {
        if (!_connected)
            return;

        if (message.StartsWith("SERIAL ERROR:"))
        {
            HandleConnectionLoss(message);
            return;
        }

        if (!message.StartsWith("{"))
        {
            Log($"RX: {message}");
            return;
        }

        try
        {
            var response =
                JsonSerializer.Deserialize<EspResponse>(message);

            if (response == null)
                return;

            // Heartbeat mesajlari konsolu doldurmasin.
            if (response.Event != "PONG")
                Log($"RX: {message}");

            switch (response.Event)
            {
                case "READY":
                    _lastResponse = Stopwatch.GetTimestamp();
                    HandleReady();
                    break;

                case "PONG":
                    _lastResponse = Stopwatch.GetTimestamp();
                    HandlePong();
                    break;

                case "STARTED":

                    if (response.SessionId ==
                        _activeParticipant?.SessionId &&
                        _testRunning &&
                        _resetMode == ResetMode.None)
                    {
                        TestStatus.Text = "LED'leri takip et!";
                    }

                    break;

                case "RESULT":

                    ProcessResult(response);
                    break;

                case "ERROR":

                    HandleDeviceError(response.Code);
                    break;

                case "STATUS":

                    Log($"Cihaz durumu: {response.State}");
                    break;
            }
        }
        catch (JsonException ex)
        {
            Log($"JSON hatası: {ex.Message}");
        }
    }

    private void HandlePong()
    {
        if (_deviceReady ||
            _resetMode != ResetMode.None)
        {
            return;
        }

        // Cihaz acik olabilir ancak eski bir olcum
        // halen devam ediyor olabilir.
        RequestReset(ResetMode.Synchronize);
    }

    private void HandleReady()
    {
        ResetMode previousMode = _resetMode;

        bool interrupted = _testRunning;

        _deviceReady = true;
        _testRunning = false;
        _resetMode = ResetMode.None;

        ConnectionStatus.Text = "ESP32 bağlı";
        ConnectionStatus.Foreground = Brushes.LimeGreen;

        if (previousMode == ResetMode.Cancel)
        {
            CancelParticipant();
            return;
        }

        if (_activeParticipant?.IsCompleted == true)
        {
            TestStatus.Text = "Excel kaydı bekliyor.";
        }
        else if (interrupted ||
                 previousMode == ResetMode.Recover)
        {
            TestStatus.Text =
                "Ölçüm kesildi. Denemeyi tekrar başlatın.";
        }
        else if (_activeParticipant != null)
        {
            TestStatus.Text =
                "ESP32 hazır. Kaldığınız yerden devam edin.";
        }
        else
        {
            TestStatus.Text = "Sistem hazır.";
        }

        UpdateControls();
    }

    private void HandleDeviceError(string? code)
    {
        if (_resetMode != ResetMode.None ||
            !_testRunning)
        {
            return;
        }

        _testRunning = false;

        if (code == "BUTTON_HELD")
        {
            TestStatus.Text =
                "Butonu serbest bırakıp tekrar deneyin.";

            UpdateControls();

            return;
        }

        TestStatus.Text =
            $"Cihaz hatası: {code}. Cihaz sıfırlanıyor.";

        RequestReset(ResetMode.Recover);
    }

    private void ProcessResult(EspResponse response)
    {
        var participant = _activeParticipant;

        if (participant == null ||
            !_deviceReady ||
            !_testRunning ||
            _resetMode != ResetMode.None ||
            response.SessionId != participant.SessionId)
        {
            Log("Eşleşmeyen sonuç yok sayıldı.");
            return;
        }

        _testRunning = false;

        if (response.Status == "VALID" &&
            response.ReactionUs is uint reaction &&
            reaction < 2000000)
        {
            participant.AddAttempt(reaction);

            UpdateAttemptDisplay();

            if (participant.IsCompleted)
            {
                SaveParticipant();
            }
            else
            {
                TestStatus.Text =
                    $"{participant.AttemptCount}. deneme tamamlandı.";
            }
        }
        else
        {
            TestStatus.Text = response.Status switch
            {
                "FALSE_START" =>
                    "Erken basış! Denemeyi tekrarla.",

                "TIMEOUT" =>
                    "Süre aşımı! Denemeyi tekrarla.",

                _ =>
                    "Geçersiz test! Tekrar dene."
            };
        }

        UpdateControls();
    }

    // ========================================
    // DENEME EKRANI
    // ========================================

    private void UpdateAttemptDisplay()
    {
        TextBlock[] displays =
        {
            Attempt1Text,
            Attempt2Text,
            Attempt3Text
        };

        var participant = _activeParticipant;

        for (int i = 0; i < displays.Length; i++)
        {
            if (participant != null &&
                i < participant.AttemptCount)
            {
                uint value = participant.Attempts[i];

                displays[i].Text =
                    $"{value / 1000m:F3} ms";

                displays[i].Foreground =
                    value == participant.ReactionUs
                        ? Brushes.LightGreen
                        : Brushes.White;
            }
            else
            {
                displays[i].Text = "--- ms";
                displays[i].Foreground = Brushes.White;
            }
        }

        AttemptCountText.Text =
            $"{participant?.AttemptCount ?? 0}/3 geçerli deneme";

        ResultText.Text =
            participant != null &&
            participant.AttemptCount > 0
                ? $"{participant.ReactionMs:F3} ms"
                : "--- ms";
    }

    // ========================================
    // EXCEL KAYIT YONETIMI
    // ========================================

    private void SaveParticipant()
    {
        var participant = _activeParticipant;

        if (participant == null ||
            !participant.IsCompleted)
        {
            return;
        }

        try
        {
            _excel.Save(participant);
        }
        catch (Exception ex)
        {
            TestStatus.Text =
                "Excel kayıt hatası! Kaydı tekrar deneyin.";

            Log($"Excel hatası: {ex.Message}");

            UpdateControls();

            return;
        }

        _participants.Add(participant);

        _activeParticipant = null;

        FirstNameInput.Text = "";
        LastNameInput.Text = "";

        TestStatus.Text =
            "Yarışma tamamlandı. Excel kaydedildi.";

        Log($"Kaydedildi: {participant.FullName}");

        UpdateLeaderboard();
        UpdateControls();
    }

    // ========================================
    // TOP 10 SKOR TABLOSU
    // ========================================

    private static string NormalizeName(string name)
    {
        return string.Join(" ", name.Split(
            (char[]?)null,
            StringSplitOptions.RemoveEmptyEntries));
    }

    private void UpdateLeaderboard()
    {
        var culture =
            CultureInfo.GetCultureInfo("tr-TR");

        var comparer =
            StringComparer.Create(culture, true);

        var bestParticipants = _participants
            .Where(p => p.IsCompleted)
            .GroupBy(
                p => NormalizeName(p.FullName),
                comparer)
            .Select(group => group
                .OrderBy(p => p.ReactionUs)
                .ThenBy(p => p.TestDate)
                .First())
            .OrderBy(p => p.ReactionUs)
            .ThenBy(p => p.TestDate)
            .ToList();

        var topTen = bestParticipants
            .Take(10)
            .ToList();

        Leaderboard.ItemsSource = topTen
            .Select((p, i) =>
                $"{i + 1}.  {p.FullName} — {p.ReactionMs:F3} ms")
            .ToList();

        ParticipantCount.Text =
            $"Yarışmacı: {bestParticipants.Count}";

        _leaderboardWindow?.UpdateScores(topTen);
    }

    // ========================================
    // CANLI SKOR PENCERESI
    // ========================================

    private void OpenLeaderboard_Click(
        object? sender, RoutedEventArgs e)
    {
        if (_leaderboardWindow != null)
        {
            _leaderboardWindow.Activate();
            return;
        }

        _leaderboardWindow = new LeaderboardWindow();

        _leaderboardWindow.Closed += (_, _) =>
        {
            _leaderboardWindow = null;
        };

        UpdateLeaderboard();

        _leaderboardWindow.Show();
    }

    // ========================================
    // HABERLESME KONSOLU
    // ========================================

    private void Log(string message)
    {
        string text =
            ConsoleOutput.Text +
            $"[{DateTime.Now:HH:mm:ss}] {message}\n";

        if (text.Length > MaxLogLength)
        {
            int cut = text.IndexOf(
                '\n', text.Length - MaxLogLength);

            text = cut >= 0
                ? text.Substring(cut + 1)
                : text.Substring(
                    text.Length - MaxLogLength);
        }

        ConsoleOutput.Text = text;
        ConsoleOutput.CaretIndex = text.Length;
    }
}
