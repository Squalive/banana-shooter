using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using PotassiumLauncher.Core;

namespace PotassiumLauncher;

public sealed class MainForm : Form
{
    private static readonly Color BgWindow = Color.FromArgb(24, 26, 32);
    private static readonly Color BgCard = Color.FromArgb(34, 38, 48);
    private static readonly Color BgNotes = Color.FromArgb(20, 23, 29);
    private static readonly Color BgBanner = Color.FromArgb(58, 46, 22);
    private static readonly Color BorderMuted = Color.FromArgb(55, 62, 77);
    private static readonly Color TextPrimary = Color.FromArgb(240, 243, 248);
    private static readonly Color TextMuted = Color.FromArgb(154, 164, 178);
    private static readonly Color AccentGold = Color.FromArgb(245, 197, 66);
    private static readonly Color AccentGoldText = Color.FromArgb(24, 20, 10);
    private static readonly Color AccentGreen = Color.FromArgb(46, 204, 113);
    private static readonly Color AccentGreenText = Color.FromArgb(14, 28, 18);
    private static readonly Color AccentRed = Color.FromArgb(231, 76, 60);
    private static readonly Color AccentBlue = Color.FromArgb(88, 166, 255);
    private static readonly Color ButtonSecondaryBg = Color.FromArgb(48, 54, 68);

    private readonly string _installRoot;
    private readonly GitHubReleasesClient _releasesClient = new();
    private readonly DownloadAndInstallService _installService = new();

    private InstalledGameState? _installedState;
    private string? _installedExePath;
    private ReleaseCheckResult? _lastCheck;
    private UpdateStatus _updateStatus = UpdateStatus.CheckFailed;
    private bool _isBusy;
    private bool _lastOperationFailed;
    private CancellationTokenSource? _activeCts;

    private Label _statusBadgeLabel = null!;
    private Panel _launcherUpdateBanner = null!;
    private Label _launcherUpdateLabel = null!;
    private Button _launcherUpdateButton = null!;
    private Label _installedVersionValue = null!;
    private Label _latestVersionValue = null!;
    private Button _checkAgainButton = null!;
    private Button _openFolderButton = null!;
    private Label _notesHeaderLabel = null!;
    private TextBox _releaseNotesBox = null!;
    private Label _progressStatusLabel = null!;
    private ProgressBar _progressBar = null!;
    private Button _primaryButton = null!;
    private Button _playInstalledButton = null!;
    private Button _cancelButton = null!;

    public MainForm(string installRoot)
    {
        _installRoot = installRoot;

        Text = LauncherConfig.WindowTitle;
        ClientSize = new Size(640, 540);
        MinimumSize = new Size(580, 480);
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = BgWindow;
        ForeColor = TextPrimary;
        Font = new Font("Segoe UI", 9.5f, FontStyle.Regular);
        Icon = CreateLauncherIcon();

        BuildLayout();
        RefreshLocalInstallationState();
        UpdateUiState();
    }

    protected override async void OnShown(EventArgs e)
    {
        base.OnShown(e);
        await CheckForUpdatesAsync();
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (_activeCts != null && !_activeCts.IsCancellationRequested)
        {
            _activeCts.Cancel();
        }

        base.OnFormClosing(e);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _activeCts?.Dispose();
            _releasesClient.Dispose();
            _installService.Dispose();
        }

        base.Dispose(disposing);
    }

    private void BuildLayout()
    {
        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(18, 16, 18, 16),
            ColumnCount = 1,
            RowCount = 6,
            BackColor = BgWindow,
        };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));      // Header
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));      // Optional launcher self-update banner
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));      // Version card
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100f)); // Release notes
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));      // Progress area
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));      // Buttons

        // 1. Header
        var headerPanel = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            ColumnCount = 2,
            RowCount = 2,
            Margin = new Padding(0, 0, 0, 10),
            BackColor = BgWindow,
        };
        headerPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
        headerPanel.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

        var titleLabel = new Label
        {
            Text = "POTASSIUM WARRIORS",
            Font = new Font("Segoe UI", 16f, FontStyle.Bold),
            ForeColor = AccentGold,
            AutoSize = true,
            Margin = new Padding(0, 0, 8, 2),
        };

        _statusBadgeLabel = new Label
        {
            Text = "CHECKING...",
            Font = new Font("Segoe UI", 8.5f, FontStyle.Bold),
            ForeColor = TextPrimary,
            BackColor = ButtonSecondaryBg,
            AutoSize = true,
            Padding = new Padding(10, 4, 10, 4),
            Anchor = AnchorStyles.Right | AnchorStyles.Top,
            Margin = new Padding(0, 4, 0, 0),
        };

        var steamHintLabel = new Label
        {
            Text = "Tip: Keep Steam running with free Banana Shooter in your library before clicking Play.",
            Font = new Font("Segoe UI", 8.5f, FontStyle.Regular),
            ForeColor = TextMuted,
            AutoSize = true,
            Margin = new Padding(0, 0, 0, 0),
        };

        headerPanel.Controls.Add(titleLabel, 0, 0);
        headerPanel.Controls.Add(_statusBadgeLabel, 1, 0);
        headerPanel.Controls.Add(steamHintLabel, 0, 1);
        headerPanel.SetColumnSpan(steamHintLabel, 2);
        root.Controls.Add(headerPanel, 0, 0);

        // 2. Optional launcher self-update banner
        _launcherUpdateBanner = new Panel
        {
            Dock = DockStyle.Top,
            Height = 40,
            BackColor = BgBanner,
            Padding = new Padding(12, 6, 10, 6),
            Margin = new Padding(0, 0, 0, 10),
            Visible = false,
        };

        _launcherUpdateButton = CreateFlatButton("Update Launcher", AccentGold, AccentGoldText, 128, 28);
        _launcherUpdateButton.Dock = DockStyle.Right;
        _launcherUpdateButton.Click += async (_, _) => await RunLauncherSelfUpdateAsync();

        _launcherUpdateLabel = new Label
        {
            Text = "A newer launcher update is available.",
            ForeColor = AccentGold,
            Font = new Font("Segoe UI", 9f, FontStyle.Bold),
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft,
        };

        _launcherUpdateBanner.Controls.Add(_launcherUpdateLabel);
        _launcherUpdateBanner.Controls.Add(_launcherUpdateButton);
        root.Controls.Add(_launcherUpdateBanner, 0, 1);

        // 3. Version card
        var versionCard = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            ColumnCount = 3,
            RowCount = 2,
            BackColor = BgCard,
            Padding = new Padding(14, 12, 14, 12),
            Margin = new Padding(0, 0, 0, 12),
        };
        versionCard.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 45f));
        versionCard.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 55f));
        versionCard.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

        var installedCaption = new Label
        {
            Text = "INSTALLED VERSION",
            Font = new Font("Segoe UI", 7.8f, FontStyle.Bold),
            ForeColor = TextMuted,
            AutoSize = true,
            Margin = new Padding(0, 0, 8, 2),
        };

        var latestCaption = new Label
        {
            Text = "LATEST GITHUB RELEASE",
            Font = new Font("Segoe UI", 7.8f, FontStyle.Bold),
            ForeColor = TextMuted,
            AutoSize = true,
            Margin = new Padding(0, 0, 8, 2),
        };

        _installedVersionValue = new Label
        {
            Text = "Not installed",
            Font = new Font("Segoe UI", 11.5f, FontStyle.Bold),
            ForeColor = TextPrimary,
            AutoSize = true,
            Margin = new Padding(0, 0, 8, 0),
        };

        _latestVersionValue = new Label
        {
            Text = "Checking...",
            Font = new Font("Segoe UI", 11.5f, FontStyle.Bold),
            ForeColor = AccentGold,
            AutoSize = true,
            Margin = new Padding(0, 0, 8, 0),
        };

        var utilityFlow = new FlowLayoutPanel
        {
            AutoSize = true,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            Anchor = AnchorStyles.Right | AnchorStyles.Top,
            Margin = new Padding(0),
            BackColor = BgCard,
        };

        _checkAgainButton = CreateFlatButton("Check Again", ButtonSecondaryBg, TextPrimary, 96, 30);
        _checkAgainButton.Margin = new Padding(0, 4, 6, 0);
        _checkAgainButton.Click += async (_, _) => await CheckForUpdatesAsync();

        _openFolderButton = CreateFlatButton("Open Folder", ButtonSecondaryBg, TextPrimary, 94, 30);
        _openFolderButton.Margin = new Padding(0, 4, 0, 0);
        _openFolderButton.Click += (_, _) => OpenInstallFolder();

        utilityFlow.Controls.Add(_checkAgainButton);
        utilityFlow.Controls.Add(_openFolderButton);

        versionCard.Controls.Add(installedCaption, 0, 0);
        versionCard.Controls.Add(latestCaption, 1, 0);
        versionCard.Controls.Add(_installedVersionValue, 0, 1);
        versionCard.Controls.Add(_latestVersionValue, 1, 1);
        versionCard.Controls.Add(utilityFlow, 2, 0);
        versionCard.SetRowSpan(utilityFlow, 2);
        root.Controls.Add(versionCard, 0, 2);

        // 4. Release notes container
        var notesPanel = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2,
            BackColor = BgCard,
            Padding = new Padding(12, 10, 12, 12),
            Margin = new Padding(0, 0, 0, 12),
        };
        notesPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
        notesPanel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        notesPanel.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

        _notesHeaderLabel = new Label
        {
            Text = "RELEASE NOTES",
            Font = new Font("Segoe UI", 8.2f, FontStyle.Bold),
            ForeColor = TextMuted,
            AutoSize = true,
            Margin = new Padding(0, 0, 0, 6),
        };

        _releaseNotesBox = new TextBox
        {
            Dock = DockStyle.Fill,
            Multiline = true,
            ReadOnly = true,
            TabStop = false,
            ScrollBars = ScrollBars.Vertical,
            WordWrap = true,
            BorderStyle = BorderStyle.FixedSingle,
            BackColor = BgNotes,
            ForeColor = TextPrimary,
            Font = new Font("Segoe UI", 9.5f, FontStyle.Regular),
            Text = "Checking GitHub for the latest Potassium Warriors release...",
        };

        notesPanel.Controls.Add(_notesHeaderLabel, 0, 0);
        notesPanel.Controls.Add(_releaseNotesBox, 0, 1);
        root.Controls.Add(notesPanel, 0, 3);

        // 5. Progress & status area
        var progressPanel = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            ColumnCount = 1,
            RowCount = 2,
            Margin = new Padding(0, 0, 0, 12),
            BackColor = BgWindow,
        };
        progressPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));

        _progressStatusLabel = new Label
        {
            Text = "Checking GitHub Releases...",
            Font = new Font("Segoe UI", 9f, FontStyle.Regular),
            ForeColor = TextMuted,
            AutoSize = true,
            Margin = new Padding(0, 0, 0, 6),
        };

        _progressBar = new ProgressBar
        {
            Dock = DockStyle.Top,
            Height = 18,
            Minimum = 0,
            Maximum = 1000,
            Value = 0,
            Style = ProgressBarStyle.Marquee,
            MarqueeAnimationSpeed = 28,
        };

        progressPanel.Controls.Add(_progressStatusLabel, 0, 0);
        progressPanel.Controls.Add(_progressBar, 0, 1);
        root.Controls.Add(progressPanel, 0, 4);

        // 6. Action bar
        var actionPanel = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            ColumnCount = 3,
            RowCount = 1,
            BackColor = BgWindow,
        };
        actionPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
        actionPanel.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        actionPanel.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

        _primaryButton = CreateFlatButton("Checking...", AccentGold, AccentGoldText, 210, 42);
        _primaryButton.Font = new Font("Segoe UI", 11f, FontStyle.Bold);
        _primaryButton.Dock = DockStyle.Fill;
        _primaryButton.Margin = new Padding(0, 0, 8, 0);
        _primaryButton.Click += async (_, _) => await OnPrimaryButtonClickedAsync();

        _playInstalledButton = CreateFlatButton("Play Installed", AccentGreen, AccentGreenText, 140, 42);
        _playInstalledButton.Font = new Font("Segoe UI", 10f, FontStyle.Bold);
        _playInstalledButton.Margin = new Padding(0, 0, 8, 0);
        _playInstalledButton.Visible = false;
        _playInstalledButton.Click += (_, _) => LaunchInstalledGame();

        _cancelButton = CreateFlatButton("Cancel", AccentRed, Color.White, 104, 42);
        _cancelButton.Font = new Font("Segoe UI", 10f, FontStyle.Bold);
        _cancelButton.Margin = new Padding(0);
        _cancelButton.Visible = false;
        _cancelButton.Enabled = false;
        _cancelButton.Click += (_, _) => _activeCts?.Cancel();

        actionPanel.Controls.Add(_primaryButton, 0, 0);
        actionPanel.Controls.Add(_playInstalledButton, 1, 0);
        actionPanel.Controls.Add(_cancelButton, 2, 0);
        root.Controls.Add(actionPanel, 0, 5);

        Controls.Add(root);
    }

    private static Button CreateFlatButton(string text, Color backColor, Color foreColor, int width, int height)
    {
        var btn = new Button
        {
            Text = text,
            Width = width,
            Height = height,
            FlatStyle = FlatStyle.Flat,
            BackColor = backColor,
            ForeColor = foreColor,
            Cursor = Cursors.Hand,
            UseVisualStyleBackColor = false,
        };
        btn.FlatAppearance.BorderSize = 1;
        btn.FlatAppearance.BorderColor = BorderMuted;
        return btn;
    }

    private void RefreshLocalInstallationState()
    {
        _installedState = InstalledStateStore.Load(_installRoot);
        string gameDir = LauncherConfig.GetGameDirectory(_installRoot);
        _installedExePath = GamePathFinder.FindGameExecutable(gameDir, LauncherConfig.GameExecutableName);
    }

    private async Task CheckForUpdatesAsync()
    {
        if (_isBusy)
        {
            return;
        }

        _isBusy = true;
        _lastOperationFailed = false;
        _activeCts?.Dispose();
        _activeCts = new CancellationTokenSource();

        RefreshLocalInstallationState();
        SetStatusBadge("CHECKING...", ButtonSecondaryBg, TextPrimary);
        SetProgressMarquee("Checking GitHub Releases...");
        UpdateUiState();

        try
        {
            _lastCheck = await _releasesClient.CheckForUpdatesAsync(_activeCts.Token);
            RefreshLocalInstallationState();

            if (_lastCheck.Succeeded)
            {
                _updateStatus = ReleaseSelector.EvaluateGameUpdateStatus(
                    _installedState,
                    !string.IsNullOrEmpty(_installedExePath),
                    _lastCheck.GameRelease,
                    _lastCheck.GameAsset);

                string releaseTitle = !string.IsNullOrWhiteSpace(_lastCheck.GameRelease?.Name)
                    ? _lastCheck.GameRelease!.Name
                    : _lastCheck.GameRelease?.TagName ?? "Latest Release";
                _notesHeaderLabel.Text = $"RELEASE NOTES — {releaseTitle.ToUpperInvariant()}";
                _releaseNotesBox.Text = ReleaseNotesFormatter.ToPlainText(_lastCheck.GameRelease?.Body);

                bool selfUpdateAvailable = ReleaseSelector.IsLauncherSelfUpdateAvailable(
                    LauncherConfig.CurrentLauncherVersion,
                    _lastCheck.LauncherRelease,
                    _lastCheck.LauncherAsset);
                _launcherUpdateBanner.Visible = selfUpdateAvailable;
                if (selfUpdateAvailable && _lastCheck.LauncherRelease != null)
                {
                    _launcherUpdateLabel.Text = $"Launcher update available ({_lastCheck.LauncherRelease.TagName}).";
                }

                SetProgressIdle(GetIdleStatusLine(), isError: _updateStatus == UpdateStatus.NoReleaseAsset);
            }
            else
            {
                _updateStatus = UpdateStatus.CheckFailed;
                _launcherUpdateBanner.Visible = false;
                _notesHeaderLabel.Text = "RELEASE NOTES";

                if (!string.IsNullOrEmpty(_installedExePath))
                {
                    string installedTag = _installedState?.TagName ?? "Installed build";
                    _releaseNotesBox.Text =
                        $"Couldn't check GitHub for updates:\r\n{_lastCheck.ErrorMessage}\r\n\r\n"
                        + $"Your installed build ({installedTag}) is ready to play offline.";
                    SetProgressIdle(
                        $"Couldn't check for updates ({_lastCheck.ErrorMessage}) — you can still Play your installed version.",
                        isError: false);
                }
                else
                {
                    _lastOperationFailed = true;
                    _releaseNotesBox.Text =
                        $"Couldn't check GitHub for updates:\r\n{_lastCheck.ErrorMessage}\r\n\r\n"
                        + "Check your internet connection and click Retry.";
                    SetProgressIdle(_lastCheck.ErrorMessage ?? "Couldn't check for updates.", isError: true);
                }
            }
        }
        catch (OperationCanceledException)
        {
            SetProgressIdle("Update check cancelled.", isError: false);
        }
        finally
        {
            _isBusy = false;
            UpdateUiState();
        }
    }

    private async Task OnPrimaryButtonClickedAsync()
    {
        if (_isBusy)
        {
            return;
        }

        if (_lastOperationFailed && (_lastCheck == null || !_lastCheck.Succeeded || _lastCheck.GameAsset == null))
        {
            await CheckForUpdatesAsync();
            return;
        }

        switch (_updateStatus)
        {
            case UpdateStatus.NotInstalled:
            case UpdateStatus.UpdateAvailable:
                await DownloadAndInstallLatestAsync();
                break;

            case UpdateStatus.UpToDate:
                LaunchInstalledGame();
                break;

            case UpdateStatus.CheckFailed:
                if (!string.IsNullOrEmpty(_installedExePath))
                {
                    LaunchInstalledGame();
                }
                else
                {
                    await CheckForUpdatesAsync();
                }

                break;

            default:
                await CheckForUpdatesAsync();
                break;
        }
    }

    private async Task DownloadAndInstallLatestAsync()
    {
        if (_lastCheck?.GameRelease == null || _lastCheck.GameAsset == null)
        {
            await CheckForUpdatesAsync();
            return;
        }

        _isBusy = true;
        _lastOperationFailed = false;
        _activeCts?.Dispose();
        _activeCts = new CancellationTokenSource();

        SetStatusBadge("DOWNLOADING", AccentBlue, Color.White);
        _progressBar.Style = ProgressBarStyle.Continuous;
        _progressBar.Value = 0;
        _progressStatusLabel.ForeColor = TextPrimary;
        _progressStatusLabel.Text = "Starting download...";
        UpdateUiState();

        var progress = new Progress<DownloadProgressReport>(report =>
        {
            if (IsDisposed)
            {
                return;
            }

            _progressStatusLabel.ForeColor = TextPrimary;
            _progressStatusLabel.Text = report.StatusText;

            switch (report.Phase)
            {
                case InstallPhase.Downloading:
                case InstallPhase.Extracting:
                    if (_progressBar.Style != ProgressBarStyle.Continuous)
                    {
                        _progressBar.Style = ProgressBarStyle.Continuous;
                    }

                    if (report.TotalBytes > 0)
                    {
                        int scaled = (int)Math.Clamp(
                            Math.Round(report.BytesDownloaded * 1000.0 / report.TotalBytes),
                            0,
                            1000);
                        _progressBar.Value = scaled;
                    }

                    SetStatusBadge(
                        report.Phase == InstallPhase.Downloading ? "DOWNLOADING" : "EXTRACTING",
                        AccentBlue,
                        Color.White);
                    break;

                case InstallPhase.Verifying:
                case InstallPhase.Installing:
                    if (_progressBar.Style != ProgressBarStyle.Marquee)
                    {
                        _progressBar.Style = ProgressBarStyle.Marquee;
                    }

                    SetStatusBadge(
                        report.Phase == InstallPhase.Verifying ? "VERIFYING" : "INSTALLING",
                        AccentGold,
                        AccentGoldText);
                    break;

                case InstallPhase.Complete:
                    _progressBar.Style = ProgressBarStyle.Continuous;
                    _progressBar.Value = 1000;
                    break;
            }
        });

        try
        {
            await _installService.DownloadAndInstallAsync(
                _installRoot,
                _lastCheck.GameRelease,
                _lastCheck.GameAsset,
                progress,
                _activeCts.Token);

            RefreshLocalInstallationState();
            _updateStatus = UpdateStatus.UpToDate;
            _lastOperationFailed = false;
            SetProgressIdle($"Installed {_installedState?.TagName ?? _lastCheck.GameRelease.TagName}. Ready to play!", isError: false);
            _progressBar.Value = 1000;
        }
        catch (OperationCanceledException)
        {
            RefreshLocalInstallationState();
            _lastOperationFailed = false;
            SetProgressIdle("Download cancelled. Click Download to resume where you left off.", isError: false);
        }
        catch (Exception ex)
        {
            RefreshLocalInstallationState();
            _lastOperationFailed = true;
            string preservedNote = !string.IsNullOrEmpty(_installedExePath)
                ? " Your previous installation was preserved."
                : string.Empty;
            SetProgressIdle($"Update failed: {ex.Message}{preservedNote}", isError: true);
        }
        finally
        {
            _isBusy = false;
            UpdateUiState();
        }
    }

    private async Task RunLauncherSelfUpdateAsync()
    {
        if (_isBusy || _lastCheck?.LauncherAsset == null)
        {
            return;
        }

        string? currentExe = Environment.ProcessPath;
        if (string.IsNullOrWhiteSpace(currentExe) || !File.Exists(currentExe))
        {
            SetProgressIdle("Could not determine the current launcher executable path for self-update.", isError: true);
            return;
        }

        _isBusy = true;
        _activeCts?.Dispose();
        _activeCts = new CancellationTokenSource();
        UpdateUiState();

        var progress = new Progress<DownloadProgressReport>(report =>
        {
            if (IsDisposed)
            {
                return;
            }

            _progressStatusLabel.ForeColor = TextPrimary;
            _progressStatusLabel.Text = report.StatusText;
            if (report.Phase == InstallPhase.Downloading && report.TotalBytes > 0)
            {
                _progressBar.Style = ProgressBarStyle.Continuous;
                _progressBar.Value = (int)Math.Clamp(Math.Round(report.BytesDownloaded * 1000.0 / report.TotalBytes), 0, 1000);
            }
            else
            {
                _progressBar.Style = ProgressBarStyle.Marquee;
            }
        });

        try
        {
            string newExe = await _installService.DownloadLauncherSelfUpdateAsync(
                _installRoot,
                _lastCheck.LauncherAsset,
                progress,
                _activeCts.Token);
            DownloadAndInstallService.LaunchSelfUpdateSwapScript(currentExe, newExe);
            Close();
        }
        catch (OperationCanceledException)
        {
            SetProgressIdle("Launcher self-update cancelled.", isError: false);
        }
        catch (Exception ex)
        {
            SetProgressIdle($"Launcher update failed: {ex.Message}", isError: true);
        }
        finally
        {
            _isBusy = false;
            UpdateUiState();
        }
    }

    private void LaunchInstalledGame()
    {
        RefreshLocalInstallationState();
        if (string.IsNullOrEmpty(_installedExePath) || !File.Exists(_installedExePath))
        {
            SetProgressIdle($"Could not find {LauncherConfig.GameExecutableName}. Please download the game.", isError: true);
            _updateStatus = UpdateStatus.NotInstalled;
            UpdateUiState();
            return;
        }

        try
        {
            string workDir = Path.GetDirectoryName(_installedExePath) ?? LauncherConfig.GetGameDirectory(_installRoot);
            Process.Start(new ProcessStartInfo
            {
                FileName = _installedExePath,
                WorkingDirectory = workDir,
                UseShellExecute = true,
            });
            Close();
        }
        catch (Exception ex)
        {
            SetProgressIdle($"Failed to launch {LauncherConfig.GameExecutableName}: {ex.Message}", isError: true);
        }
    }

    private void OpenInstallFolder()
    {
        string gameDir = LauncherConfig.GetGameDirectory(_installRoot);
        string target = Directory.Exists(gameDir) ? gameDir : _installRoot;
        Directory.CreateDirectory(target);
        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = target,
                UseShellExecute = true,
            });
        }
        catch (Exception ex)
        {
            SetProgressIdle($"Could not open folder: {ex.Message}", isError: true);
        }
    }

    private void UpdateUiState()
    {
        bool hasInstalledGame = !string.IsNullOrEmpty(_installedExePath);

        _installedVersionValue.Text = hasInstalledGame
            ? (!string.IsNullOrWhiteSpace(_installedState?.TagName) ? _installedState!.TagName : "Installed (unknown version)")
            : "Not installed";

        if (_lastCheck == null)
        {
            _latestVersionValue.Text = "Checking...";
            _latestVersionValue.ForeColor = TextMuted;
        }
        else if (_lastCheck.Succeeded && _lastCheck.GameRelease != null)
        {
            string sizeLabel = _lastCheck.GameAsset != null && _lastCheck.GameAsset.Size > 0
                ? $"  ({_lastCheck.GameAsset.Size / (1024.0 * 1024.0):F1} MB)"
                : string.Empty;
            _latestVersionValue.Text = _lastCheck.GameRelease.TagName + sizeLabel;
            _latestVersionValue.ForeColor = AccentGold;
        }
        else
        {
            _latestVersionValue.Text = "Unavailable";
            _latestVersionValue.ForeColor = TextMuted;
        }

        _checkAgainButton.Enabled = !_isBusy;
        _openFolderButton.Enabled = Directory.Exists(_installRoot);
        _launcherUpdateButton.Enabled = !_isBusy;
        _cancelButton.Visible = _isBusy;
        _cancelButton.Enabled = _isBusy;

        if (_isBusy)
        {
            _primaryButton.Enabled = false;
            _primaryButton.BackColor = ButtonSecondaryBg;
            _primaryButton.ForeColor = TextMuted;
            _playInstalledButton.Visible = false;
            return;
        }

        _primaryButton.Enabled = true;

        if (_lastOperationFailed)
        {
            SetStatusBadge("ERROR", AccentRed, Color.White);
            _primaryButton.Text = "Retry";
            _primaryButton.BackColor = AccentGold;
            _primaryButton.ForeColor = AccentGoldText;
            _playInstalledButton.Visible = hasInstalledGame;
            return;
        }

        switch (_updateStatus)
        {
            case UpdateStatus.NotInstalled:
                SetStatusBadge("NOT INSTALLED", AccentGold, AccentGoldText);
                _primaryButton.Text = _lastCheck?.GameRelease != null
                    ? $"Download {_lastCheck.GameRelease.TagName}"
                    : "Download";
                _primaryButton.BackColor = AccentGold;
                _primaryButton.ForeColor = AccentGoldText;
                _playInstalledButton.Visible = false;
                break;

            case UpdateStatus.UpdateAvailable:
                SetStatusBadge("UPDATE AVAILABLE", AccentGold, AccentGoldText);
                _primaryButton.Text = _lastCheck?.GameRelease != null
                    ? $"Download Update ({_lastCheck.GameRelease.TagName})"
                    : "Download Update";
                _primaryButton.BackColor = AccentGold;
                _primaryButton.ForeColor = AccentGoldText;
                _playInstalledButton.Visible = hasInstalledGame;
                break;

            case UpdateStatus.UpToDate:
                SetStatusBadge("READY TO PLAY", AccentGreen, AccentGreenText);
                _primaryButton.Text = "Play";
                _primaryButton.BackColor = AccentGreen;
                _primaryButton.ForeColor = AccentGreenText;
                _playInstalledButton.Visible = false;
                break;

            case UpdateStatus.CheckFailed:
                if (hasInstalledGame)
                {
                    SetStatusBadge("OFFLINE — READY", ButtonSecondaryBg, AccentGold);
                    _primaryButton.Text = "Play (Installed)";
                    _primaryButton.BackColor = AccentGreen;
                    _primaryButton.ForeColor = AccentGreenText;
                    _playInstalledButton.Visible = false;
                }
                else
                {
                    SetStatusBadge("OFFLINE", AccentRed, Color.White);
                    _primaryButton.Text = "Retry";
                    _primaryButton.BackColor = AccentGold;
                    _primaryButton.ForeColor = AccentGoldText;
                    _playInstalledButton.Visible = false;
                }

                break;

            case UpdateStatus.NoReleaseAsset:
                SetStatusBadge("NO WINDOWS ZIP", AccentRed, Color.White);
                _primaryButton.Text = hasInstalledGame ? "Play (Installed)" : "Check Again";
                _primaryButton.BackColor = hasInstalledGame ? AccentGreen : AccentGold;
                _primaryButton.ForeColor = hasInstalledGame ? AccentGreenText : AccentGoldText;
                _playInstalledButton.Visible = false;
                break;
        }
    }

    private string GetIdleStatusLine()
    {
        return _updateStatus switch
        {
            UpdateStatus.NotInstalled => $"Ready to download {_lastCheck?.GameRelease?.TagName ?? "the latest build"}.",
            UpdateStatus.UpdateAvailable => $"Update available: {_lastCheck?.GameRelease?.TagName} is ready to download.",
            UpdateStatus.UpToDate => $"You have the latest build ({_installedState?.TagName}). Click Play to start.",
            UpdateStatus.NoReleaseAsset => "Latest GitHub release has no Windows .zip asset attached yet.",
            _ => "Ready.",
        };
    }

    private void SetStatusBadge(string text, Color backColor, Color foreColor)
    {
        _statusBadgeLabel.Text = text;
        _statusBadgeLabel.BackColor = backColor;
        _statusBadgeLabel.ForeColor = foreColor;
    }

    private void SetProgressMarquee(string statusText)
    {
        _progressStatusLabel.ForeColor = TextMuted;
        _progressStatusLabel.Text = statusText;
        _progressBar.Style = ProgressBarStyle.Marquee;
    }

    private void SetProgressIdle(string statusText, bool isError)
    {
        _progressStatusLabel.ForeColor = isError ? AccentRed : TextMuted;
        _progressStatusLabel.Text = statusText;
        _progressBar.Style = ProgressBarStyle.Continuous;
        _progressBar.Value = _updateStatus == UpdateStatus.UpToDate ? 1000 : 0;
    }

    private static Icon CreateLauncherIcon()
    {
        try
        {
            using var bmp = new Bitmap(32, 32);
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.Clear(Color.Transparent);

                using var bgBrush = new SolidBrush(Color.FromArgb(24, 26, 32));
                using var goldBrush = new SolidBrush(AccentGold);
                using var goldPen = new Pen(AccentGold, 2.2f);
                g.FillEllipse(bgBrush, 1, 1, 30, 30);
                g.DrawEllipse(goldPen, 2, 2, 28, 28);

                using var font = new Font("Segoe UI", 14f, FontStyle.Bold, GraphicsUnit.Pixel);
                using var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
                g.DrawString("K", font, goldBrush, new RectangleF(1, 2, 30, 29), sf);
            }

            IntPtr hIcon = bmp.GetHicon();
            try
            {
                using var temp = Icon.FromHandle(hIcon);
                return (Icon)temp.Clone();
            }
            finally
            {
                DestroyIcon(hIcon);
            }
        }
        catch
        {
            return SystemIcons.Application;
        }
    }

    [System.Runtime.InteropServices.DllImport("user32.dll", SetLastError = true)]
    private static extern bool DestroyIcon(IntPtr hIcon);
}
