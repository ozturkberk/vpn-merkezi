using System;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;
using VpnMerkezi.Models;
using VpnMerkezi.Services;

namespace VpnMerkezi;

public partial class App : Application
{
    const string MutexName = @"Local\VpnMerkezi.Single";
    const string ShowEventName = @"Local\VpnMerkezi.Show";

    Mutex? _mutex;
    EventWaitHandle? _showEvent;
    TrayIcon? _tray;
    MainWindow? _window;
    DispatcherTimer? _timer;
    volatile bool _exiting;

    public VpnManager Manager { get; } = new();

    protected override void OnStartup(StartupEventArgs e)
    {
        // Tek örnek: ikinci kez açılırsa var olan pencereyi öne getir
        _mutex = new Mutex(true, MutexName, out bool first);
        string? connectArg = ConnectArg(e.Args);
        if (!first)
        {
            if (connectArg is not null)
            {
                // Çalışan örneğe komutu pipe ile ilet; çıkış kodu 0 = bağlanma başlatıldı
                string? reply = Task.Run(() => CommandPipe.SendAsync(ConnectRequest(connectArg), TimeSpan.FromSeconds(5))).GetAwaiter().GetResult();
                Shutdown(reply is not null && reply.Contains("\"ok\":true") ? 0 : 1);
                return;
            }
            try { EventWaitHandle.OpenExisting(ShowEventName).Set(); } catch { }
            Shutdown();
            return;
        }
        _showEvent = new EventWaitHandle(false, EventResetMode.AutoReset, ShowEventName);
        new Thread(() =>
        {
            while (_showEvent.WaitOne() && !_exiting) Dispatcher.Invoke(ShowMain);
        }) { IsBackground = true }.Start();

        ShutdownMode = ShutdownMode.OnExplicitShutdown;
        DispatcherUnhandledException += (_, ex) =>
        {
            MessageBox.Show(ex.Exception.Message, "VPN Merkezi — beklenmeyen hata", MessageBoxButton.OK, MessageBoxImage.Error);
            ex.Handled = true;
        };
        base.OnStartup(e);

        Manager.Load();
        ThemeManager.Apply(Manager.Settings.Theme);
        Manager.Confirm = msg =>
            MessageBox.Show(msg, "VPN Merkezi", MessageBoxButton.YesNo, MessageBoxImage.Warning) == MessageBoxResult.Yes;

        _tray = new TrayIcon(Manager, ShowMain, ExitApp);
        Manager.StateChanged += (p, s) =>
        {
            if (!Manager.Settings.Notifications) return;
            if (s == VpnState.Connected) _tray.Notify("Bağlandı", p.Name);
            else _tray.Notify("Bağlantı kesildi", p.Name, System.Windows.Forms.ToolTipIcon.Warning);
        };
        Manager.Refreshed += () => _tray.UpdateIcon();

        _window = new MainWindow(Manager);
        if (!e.Args.Contains("--minimized", StringComparer.OrdinalIgnoreCase)) _window.Show();

        _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(4) };
        _timer.Tick += async (_, _) => await Manager.RefreshAsync();
        _timer.Start();
        _firstRefresh = Manager.RefreshAsync();

        // Komut pipe'ı: --connect <profil> çalışan örneğe buradan ulaşır
        CommandPipe.Start(line => Dispatcher.Invoke(() => HandleCommand(line)), _pipeCts.Token);
        if (connectArg is not null) Dispatcher.BeginInvoke(() => HandleCommand(ConnectRequest(connectArg)));

        // Otomatik güncelleme: her açılışta hemen denetle, sonra her 4 saatte bir
        Updates.UpdateReady += info =>
        {
            _window.ShowUpdateBanner(Updates.PendingVersion ?? "", Updates.PendingNotes);
            _tray.Notify("Yeni sürüm hazır",
                $"VPN Merkezi {Updates.PendingVersion} indirildi. Neler yeni olduğunu görmek için pencereyi açın.");
            // Güncelleme notlarını açılır pencerede göster (denetim bittikten sonra)
            Dispatcher.BeginInvoke(() => _window.ShowUpdateNotes());
        };
        _ = Updates.CheckAsync();
        _updateTimer = new DispatcherTimer { Interval = TimeSpan.FromHours(4) };
        _updateTimer.Tick += async (_, _) => await Updates.CheckAsync();
        _updateTimer.Start();
    }

    readonly CancellationTokenSource _pipeCts = new();
    Task _firstRefresh = Task.CompletedTask;

    static string? ConnectArg(string[] args)
    {
        int i = Array.FindIndex(args, a => a.Equals("--connect", StringComparison.OrdinalIgnoreCase));
        return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
    }

    static string ConnectRequest(string profile) => JsonSerializer.Serialize(new { cmd = "connect", profile });

    string HandleCommand(string line) =>
        CommandHandler.Handle(line, Manager.Profiles.ToList(), p =>
        {
            ShowMain();
            _ = ConnectAfterFirstRefreshAsync(p);
        });

    async Task ConnectAfterFirstRefreshAsync(VpnProfile p)
    {
        await _firstRefresh; // durum okunmadan bağlı profili yeniden bağlamamak için
        if (p.State is VpnState.Connected or VpnState.Connecting || p.IsBusy) return;
        await Manager.ConnectAsync(p, new WindowInteropHelper(_window!).EnsureHandle());
    }

    public UpdateService Updates { get; } = new();
    DispatcherTimer? _updateTimer;

    /// <summary>İndirilen güncellemeyi kurup uygulamayı yeniden başlatır.</summary>
    public void RestartToUpdate()
    {
        _exiting = true;
        _pipeCts.Cancel();
        _timer?.Stop();
        _updateTimer?.Stop();
        try { Manager.Save(); } catch { }
        _tray?.Dispose();
        _mutex?.Dispose(); // yeni sürüm hemen açılabilsin
        _mutex = null;
        Updates.ApplyAndRestart();
    }

    void ShowMain()
    {
        if (_window is null) return;
        _window.Show();
        if (_window.WindowState == WindowState.Minimized) _window.WindowState = WindowState.Normal;
        _window.Activate();
    }

    public void ExitApp()
    {
        _exiting = true;
        _pipeCts.Cancel();
        _timer?.Stop();
        _updateTimer?.Stop();
        _tray?.Dispose();
        try { Manager.Save(); } catch { }
        Updates.ApplyOnExit(); // indirilmiş güncelleme varsa çıkışta sessizce kurulur
        if (_window != null) { _window.AllowClose = true; _window.Close(); }
        Shutdown();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _showEvent?.Set(); // bekleyen iş parçacığını bırak
        _showEvent?.Dispose();
        _mutex?.Dispose();
        base.OnExit(e);
    }

    public void TrayNotify(string title, string text) => _tray?.Notify(title, text);
}
