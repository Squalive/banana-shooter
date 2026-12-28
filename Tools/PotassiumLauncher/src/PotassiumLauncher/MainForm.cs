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

    private ReleaseChannel _selectedChannel;
    private InstalledGameState? _installedState;
    private string? _installedExePath;
    private string? _installedGameDirectory;
    private ReleaseCheckResult? _lastCheck;
    private UpdateStatus _updateStatus = UpdateStatus.CheckFailed;
    private bool _isChecking;
    private bool _isDownloadingOrInstalling;
    private bool _lastOperationFailed;
    private bool _suppressChannelChanged;
    private int _checkGeneration;
    private CancellationTokenSource? _activeCts;

    private bool IsBusy => _isChecking || _isDownloadingOrInstalling;

    private Label _statusBadgeLabel = null!;
    private ComboBox _channelComboBox = null!;
    private Panel _launcherUpdateBanner = null!;
    private Label _launcherUpdateLabel = null!;
    private Button _launcherUpdateButton = null!;
    private Label _installedCaptionLabel = null!;
    private Label _latestCaptionLabel = null!;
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

        LegacyInstallMigrator.MigrateIfNeeded(_installRoot);
        _selectedChannel = LauncherSettingsStore.LoadSelectedChannel(_installRoot);

        Text = LauncherConfig.WindowTitle;
        ClientSize = new Size(650, 575);
        MinimumSize = new Size(580, 500);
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
        try
        {
            _activeCts?.Cancel();
        }
        catch (ObjectDisposedException)
        {
        }

        base.OnFormClosing(e);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            try
            {
                _activeCts?.Cancel();
            }
            catch (ObjectDisposedException)
            {
            }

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
            RowCount = 7,
            BackColor = BgWindow,
        };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));      // Header
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));      // Channel picker bar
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

        // 2. Channel picker + utility buttons bar
        var channelBar = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            ColumnCount = 3,
            RowCount = 1,
            BackColor = BgCard,
            Padding = new Padding(14, 9, 14, 9),
            Margin = new Padding(0, 0, 0, 10),
        };
        channelBar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        channelBar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
        channelBar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

        var channelLabel = new Label
        {
            Text = "Version",
            Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
            ForeColor = TextPrimary,
            AutoSize = true,
            Anchor = AnchorStyles.Left,
            Margin = new Padding(0, 5, 10, 0),
        };

        _channelComboBox = new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList,
            FlatStyle = FlatStyle.Flat,
            DrawMode = DrawMode.OwnerDrawFixed,
            ItemHeight = 22,
            Width = 160,
            BackColor = BgNotes,
            ForeColor = TextPrimary,
            Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
            Anchor = AnchorStyles.Left,
            Margin = new Padding(0, 1, 12, 0),
        };
        _channelComboBox.DrawItem += OnDrawChannelComboItem;

        _suppressChannelChanged = true;
        foreach (ReleaseChannel channel in LauncherConfig.Channels)
        {
            _channelComboBox.Items.Add(channel);
        }

        _channelComboBox.SelectedItem = _selectedChannel;
        if (_channelComboBox.SelectedIndex < 0 && _channelComboBox.Items.Count > 0)
        {
            _channelComboBox.SelectedIndex = 0;
        }
        _suppressChannelChanged = false;
        _channelComboBox.SelectedIndexChanged += async (_, _) => await OnChannelSelectionChangedAsync();

        var utilityFlow = new FlowLayoutPanel
        {
            AutoSize = true,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            Anchor = AnchorStyles.Right,
            Margin = new Padding(0),
            BackColor = BgCard,
        };

        _checkAgainButton = CreateFlatButton("Check Again", ButtonSecondaryBg, TextPrimary, 96, 30);
        _checkAgainButton.Margin = new Padding(0, 0, 6, 0);
        _checkAgainButton.Click += async (_, _) => await CheckForUpdatesAsync();

        _openFolderButton = CreateFlatButton("Open Folder", ButtonSecondaryBg, TextPrimary, 94, 30);
        _openFolderButton.Margin = new Padding(0);
        _openFolderButton.Click += (_, _) => OpenInstallFolder();

        utilityFlow.Controls.Add(_checkAgainButton);
        utilityFlow.Controls.Add(_openFolderButton);

        channelBar.Controls.Add(channelLabel, 0, 0);
        channelBar.Controls.Add(_channelComboBox, 1, 0);
        channelBar.Controls.Add(utilityFlow, 2, 0);
        root.Controls.Add(channelBar, 0, 1);

        // 3. Optional launcher self-update banner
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
        root.Controls.Add(_launcherUpdateBanner, 0, 2);

        // 4. Version card
        var versionCard = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            ColumnCount = 2,
            RowCount = 2,
            BackColor = BgCard,
            Padding = new Padding(14, 12, 14, 12),
            Margin = new Padding(0, 0, 0, 12),
        };
        versionCard.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 46f));
        versionCard.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 54f));

        _installedCaptionLabel = new Label
        {
            Text = "INSTALLED VERSION",
            Font = new Font("Segoe UI", 7.8f, FontStyle.Bold),
            ForeColor = TextMuted,
            AutoSize = true,
            Margin = new Padding(0, 0, 8, 2),
        };

        _latestCaptionLabel = new Label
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
            Font = new Font("Segoe UI", 11f, FontStyle.Bold),
            ForeColor = TextPrimary,
            AutoSize = true,
            Margin = new Padding(0, 0, 8, 0),
        };

        _latestVersionValue = new Label
        {
            Text = "Checking...",
            Font = new Font("Segoe UI", 11f, FontStyle.Bold),
            ForeColor = AccentGold,
            AutoSize = true,
            Margin = new Padding(0, 0, 8, 0),
        };

        versionCard.Controls.Add(_installedCaptionLabel, 0, 0);
        versionCard.Controls.Add(_latestCaptionLabel, 1, 0);
        versionCard.Controls.Add(_installedVersionValue, 0, 1);
        versionCard.Controls.Add(_latestVersionValue, 1, 1);
        root.Controls.Add(versionCard, 0, 3);

        // 5. Release notes container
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
            Text = $"Checking GitHub for the latest {_selectedChannel.Name} release...",
        };

        notesPanel.Controls.Add(_notesHeaderLabel, 0, 0);
        notesPanel.Controls.Add(_releaseNotesBox, 0, 1);
        root.Controls.Add(notesPanel, 0, 4);

        // 6. Progress & status area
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
        root.Controls.Add(progressPanel, 0, 5);

        // 7. Action bar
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
        _cancelButton.Click += (_, _) =>
        {
            try
            {
                _activeCts?.Cancel();
            }
            catch (ObjectDisposedException)
            {
            }
        };

        actionPanel.Controls.Add(_primaryButton, 0, 0);
        actionPanel.Controls.Add(_playInstalledButton, 1, 0);
        actionPanel.Controls.Add(_cancelButton, 2, 0);
        root.Controls.Add(actionPanel, 0, 6);

        Controls.Add(root);
    }

    private void OnDrawChannelComboItem(object? sender, DrawItemEventArgs e)
    {
        if (e.Index < 0 || e.Index >= _channelComboBox.Items.Count)
        {
            return;
        }

        bool isEditBox = (e.State & DrawItemState.ComboBoxEdit) == DrawItemState.ComboBoxEdit;
        bool selected = (e.State & DrawItemState.Selected) == DrawItemState.Selected;
        bool disabled = !_channelComboBox.Enabled;
        Color bg = disabled
            ? BgCard
            : (!isEditBox && selected ? AccentGold : BgNotes);
        Color fg = disabled
            ? TextMuted
            : (!isEditBox && selected ? AccentGoldText : TextPrimary);

        using var bgBrush = new SolidBrush(bg);
        using var fgBrush = new SolidBrush(fg);
        e.Graphics.FillRectangle(bgBrush, e.Bounds);

        string text = _channelComboBox.Items[e.Index]?.ToString() ?? string.Empty;
        using var sf = new StringFormat
        {
            Alignment = StringAlignment.Near,
            LineAlignment = StringAlignment.Center,
            Trimming = StringTrimming.EllipsisCharacter,
            FormatFlags = StringFormatFlags.NoWrap,
        };
        var textRect = new RectangleF(
            e.Bounds.X + 6,
            e.Bounds.Y,
            Math.Max(0, e.Bounds.Width - 8),
            e.Bounds.Height);
        e.Graphics.DrawString(text, e.Font ?? _channelComboBox.Font, fgBrush, textRect, sf);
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
        string channelRoot = LauncherConfig.GetChannelRoot(_installRoot, _selectedChannel);
        string channelGameDir = LauncherConfig.GetGameDirectory(channelRoot);
        string? channelExe = GamePathFinder.FindGameExecutable(channelGameDir, LauncherConfig.GameExecutableName);

        if (!string.IsNullOrEmpty(channelExe))
        {
            _installedState = InstalledStateStore.Load(channelRoot);
            _installedExePath = channelExe;
            _installedGameDirectory = channelGameDir;
            return;
        }

        // Failure-safe fallback: if legacy migration could not move the old root game\ folder on startup
        // (e.g. locked file), keep the Main channel playable from the legacy location.
        if (string.Equals(_selectedChannel.Folder, LauncherConfig.DefaultChannel.Folder, StringComparison.OrdinalIgnoreCase))
        {
            string legacyGameDir = LauncherConfig.GetGameDirectory(_installRoot);
            string? legacyExe = GamePathFinder.FindGameExecutable(legacyGameDir, LauncherConfig.GameExecutableName);
            if (!string.IsNullOrEmpty(legacyExe))
            {
                _installedState = InstalledStateStore.Load(_installRoot);
                _installedExePath = legacyExe;
                _installedGameDirectory = legacyGameDir;
                return;
            }
        }

        _installedState = InstalledStateStore.Load(channelRoot);
        _installedExePath = null;
        _installedGameDirectory = channelGameDir;
    }

    private async Task OnChannelSelectionChangedAsync()
    {
        if (_suppressChannelChanged || _isDownloadingOrInstalling)
        {
            return;
        }

        if (_channelComboBox.SelectedItem is not ReleaseChannel chosen
            || string.Equals(chosen.Folder, _selectedChannel.Folder, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        _selectedChannel = chosen;
        try
        {
            LauncherSettingsStore.SaveSelectedChannel(_installRoot, _selectedChannel);
        }
        catch
        {
            // Best-effort persistence; do not block switching channels if settings cannot be saved.
        }

        _lastCheck = null;
        _updateStatus = UpdateStatus.CheckFailed;
        _lastOperationFailed = false;
        _notesHeaderLabel.Text = $"RELEASE NOTES — {_selectedChannel.Name.ToUpperInvariant()}";
        _releaseNotesBox.Text = $"Checking GitHub for the latest {_selectedChannel.Name} release...";
        RefreshLocalInstallationState();
        UpdateUiState();

        await CheckForUpdatesAsync();
    }

    private async Task CheckForUpdatesAsync()
    {
        if (_isDownloadingOrInstalling)
        {
            return;
        }

        int generation = ++_checkGeneration;
        ReleaseChannel targetChannel = _selectedChannel;

        _isChecking = true;
        _lastOperationFailed = false;

        CancellationTokenSource? previousCts = _activeCts;
        var cts = new CancellationTokenSource();
        _activeCts = cts;
        try
        {
            previousCts?.Cancel();
        }
        catch (ObjectDisposedException)
        {
        }

        RefreshLocalInstallationState();
        SetStatusBadge("CHECKING...", ButtonSecondaryBg, TextPrimary);
        SetProgressMarquee($"Checking GitHub Releases ({targetChannel.Name})...");
        UpdateUiState();

        try
        {
            ReleaseCheckResult result = await _releasesClient.CheckForUpdatesAsync(targetChannel, cts.Token);
            if (generation != _checkGeneration || IsDisposed)
            {
                return;
            }

            _lastCheck = result;
            RefreshLocalInstallationState();

            if (_lastCheck.Succeeded)
            {
                _updateStatus = ReleaseSelector.EvaluateGameUpdateStatus(
                    _installedState,
                    !string.IsNullOrEmpty(_installedExePath),
                    _lastCheck.GameRelease,
                    _lastCheck.GameAsset,
                    checkSucceeded: true);

                bool selfUpdateAvailable = ReleaseSelector.IsLauncherSelfUpdateAvailable(
                    LauncherConfig.CurrentLauncherVersion,
                    _lastCheck.LauncherRelease,
                    _lastCheck.LauncherAsset);
                _launcherUpdateBanner.Visible = selfUpdateAvailable;
                if (selfUpdateAvailable && _lastCheck.LauncherRelease != null)
                {
                    _launcherUpdateLabel.Text = $"Launcher update available ({_lastCheck.LauncherRelease.TagName}).";
                }

                if (_updateStatus == UpdateStatus.NoBuildsPublished)
                {
                    string noBuildsMsg = GetNoBuildsMessage(targetChannel);
                    _notesHeaderLabel.Text = $"RELEASE NOTES — {targetChannel.Name.ToUpperInvariant()}";
                    _releaseNotesBox.Text = !string.IsNullOrEmpty(_installedExePath)
                        ? $"{noBuildsMsg}.\r\n\r\nYour installed {targetChannel.Name} build ({_installedState?.TagName ?? "local build"}) is ready to play."
                        : $"{noBuildsMsg}.\r\n\r\nSwitch to another version or click Check Again once a new build is published on GitHub.";
                    SetProgressIdle(GetIdleStatusLine(), isError: false);
                }
                else
                {
                    string releaseTitle = !string.IsNullOrWhiteSpace(_lastCheck.GameRelease?.Name)
                        ? _lastCheck.GameRelease!.Name
                        : _lastCheck.GameRelease?.TagName ?? "Latest Release";
                    _notesHeaderLabel.Text = $"RELEASE NOTES — {releaseTitle.ToUpperInvariant()}";
                    _releaseNotesBox.Text = ReleaseNotesFormatter.ToPlainText(_lastCheck.GameRelease?.Body);
                    SetProgressIdle(GetIdleStatusLine(), isError: _updateStatus == UpdateStatus.NoReleaseAsset);
                }
            }
            else
            {
                _updateStatus = UpdateStatus.CheckFailed;
                _launcherUpdateBanner.Visible = false;
                _notesHeaderLabel.Text = $"RELEASE NOTES — {targetChannel.Name.ToUpperInvariant()}";

                if (!string.IsNullOrEmpty(_installedExePath))
                {
                    string installedTag = _installedState?.TagName ?? "Installed build";
                    _releaseNotesBox.Text =
                        $"Couldn't check GitHub for updates:\r\n{_lastCheck.ErrorMessage}\r\n\r\n"
                        + $"Your installed {targetChannel.Name} build ({installedTag}) is ready to play offline.";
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
            if (generation == _checkGeneration && !IsDisposed)
            {
                _lastCheck = null;
                _updateStatus = UpdateStatus.CheckFailed;
                SetProgressIdle("Update check cancelled.", isError: false);
            }
        }
        finally
        {
            if (ReferenceEquals(_activeCts, cts))
            {
                _activeCts = null;
            }

            cts.Dispose();

            if (generation == _checkGeneration && !IsDisposed)
            {
                _isChecking = false;
                UpdateUiState();
            }
        }
    }

    private async Task OnPrimaryButtonClickedAsync()
    {
        if (IsBusy)
        {
            return;
        }

        if (_updateStatus == UpdateStatus.NoBuildsPublished)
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
            case UpdateStatus.NoReleaseAsset:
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

        ReleaseChannel targetChannel = _selectedChannel;
        string channelRoot = LauncherConfig.GetChannelRoot(_installRoot, targetChannel);

        _isDownloadingOrInstalling = true;
        _lastOperationFailed = false;
        var cts = new CancellationTokenSource();
        _activeCts = cts;

        SetStatusBadge("DOWNLOADING", AccentBlue, Color.White);
        _progressBar.Style = ProgressBarStyle.Continuous;
        _progressBar.Value = 0;
        _progressStatusLabel.ForeColor = TextPrimary;
        _progressStatusLabel.Text = $"Starting {targetChannel.Name} download...";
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
                channelRoot,
                _lastCheck.GameRelease,
                _lastCheck.GameAsset,
                progress,
                cts.Token);

            RefreshLocalInstallationState();
            _updateStatus = UpdateStatus.UpToDate;
            _lastOperationFailed = false;
            SetProgressIdle($"Installed {_installedState?.TagName ?? _lastCheck.GameRelease.TagName} ({targetChannel.Name}). Ready to play!", isError: false);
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
            if (ReferenceEquals(_activeCts, cts))
            {
                _activeCts = null;
            }

            cts.Dispose();
            _isDownloadingOrInstalling = false;
            if (!IsDisposed)
            {
                UpdateUiState();
            }
        }
    }

    private async Task RunLauncherSelfUpdateAsync()
    {
        if (IsBusy || _lastCheck?.LauncherAsset == null)
        {
            return;
        }

        string? currentExe = Environment.ProcessPath;
        if (string.IsNullOrWhiteSpace(currentExe) || !File.Exists(currentExe))
        {
            SetProgressIdle("Could not determine the current launcher executable path for self-update.", isError: true);
            return;
        }

        _isDownloadingOrInstalling = true;
        var cts = new CancellationTokenSource();
        _activeCts = cts;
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
                cts.Token);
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
            if (ReferenceEquals(_activeCts, cts))
            {
                _activeCts = null;
            }

            cts.Dispose();
            _isDownloadingOrInstalling = false;
            if (!IsDisposed)
            {
                UpdateUiState();
            }
        }
    }

    private void LaunchInstalledGame()
    {
        RefreshLocalInstallationState();
        if (string.IsNullOrEmpty(_installedExePath) || !File.Exists(_installedExePath))
        {
            SetProgressIdle($"Could not find {LauncherConfig.GameExecutableName} for {_selectedChannel.Name}. Please download the game.", isError: true);
            if (_updateStatus != UpdateStatus.NoBuildsPublished)
            {
                _updateStatus = UpdateStatus.NotInstalled;
            }

            UpdateUiState();
            return;
        }

        try
        {
            string fallbackDir = _installedGameDirectory ?? LauncherConfig.GetChannelGameDirectory(_installRoot, _selectedChannel);
            string workDir = Path.GetDirectoryName(_installedExePath) ?? fallbackDir;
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
        string gameDir = _installedGameDirectory ?? LauncherConfig.GetChannelGameDirectory(_installRoot, _selectedChannel);
        string channelRoot = LauncherConfig.GetChannelRoot(_installRoot, _selectedChannel);
        string target = Directory.Exists(gameDir)
            ? gameDir
            : (Directory.Exists(channelRoot) ? channelRoot : _installRoot);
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
        string channelUpper = _selectedChannel.Name.ToUpperInvariant();

        _installedCaptionLabel.Text = $"INSTALLED VERSION ({channelUpper})";
        _latestCaptionLabel.Text = $"LATEST RELEASE ({channelUpper})";

        _installedVersionValue.Text = hasInstalledGame
            ? (!string.IsNullOrWhiteSpace(_installedState?.TagName) ? _installedState!.TagName : "Installed (unknown version)")
            : "Not installed";

        if (_isChecking)
        {
            _latestVersionValue.Text = "Checking...";
            _latestVersionValue.ForeColor = TextMuted;
        }
        else if (_lastCheck == null)
        {
            _latestVersionValue.Text = "Not checked";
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
        else if (_lastCheck.Succeeded && _lastCheck.GameRelease == null)
        {
            _latestVersionValue.Text = GetNoBuildsMessage(_selectedChannel);
            _latestVersionValue.ForeColor = TextMuted;
        }
        else
        {
            _latestVersionValue.Text = "Unavailable";
            _latestVersionValue.ForeColor = TextMuted;
        }

        _channelComboBox.Enabled = !_isDownloadingOrInstalling;
        _channelComboBox.Invalidate();
        _checkAgainButton.Enabled = !IsBusy;
        _openFolderButton.Enabled = Directory.Exists(_installRoot)
            || (!string.IsNullOrEmpty(_installedGameDirectory) && Directory.Exists(_installedGameDirectory));
        _launcherUpdateButton.Enabled = !IsBusy;
        _cancelButton.Visible = IsBusy;
        _cancelButton.Enabled = IsBusy;

        if (IsBusy)
        {
            _primaryButton.Enabled = false;
            _primaryButton.BackColor = ButtonSecondaryBg;
            _primaryButton.ForeColor = TextMuted;
            _playInstalledButton.Visible = false;
            return;
        }

        if (_lastOperationFailed)
        {
            SetStatusBadge("ERROR", AccentRed, Color.White);
            _primaryButton.Enabled = true;
            _primaryButton.Text = "Retry";
            _primaryButton.BackColor = AccentGold;
            _primaryButton.ForeColor = AccentGoldText;
            _playInstalledButton.Text = "Play Installed";
            _playInstalledButton.Visible = hasInstalledGame;
            _playInstalledButton.Enabled = hasInstalledGame;
            return;
        }

        switch (_updateStatus)
        {
            case UpdateStatus.NotInstalled:
                SetStatusBadge("NOT INSTALLED", AccentGold, AccentGoldText);
                _primaryButton.Enabled = true;
                _primaryButton.Text = _lastCheck?.GameRelease != null
                    ? $"Download {_lastCheck.GameRelease.TagName}"
                    : "Download";
                _primaryButton.BackColor = AccentGold;
                _primaryButton.ForeColor = AccentGoldText;
                _playInstalledButton.Visible = false;
                break;

            case UpdateStatus.UpdateAvailable:
                SetStatusBadge("UPDATE AVAILABLE", AccentGold, AccentGoldText);
                _primaryButton.Enabled = true;
                _primaryButton.Text = _lastCheck?.GameRelease != null
                    ? $"Download Update ({_lastCheck.GameRelease.TagName})"
                    : "Download Update";
                _primaryButton.BackColor = AccentGold;
                _primaryButton.ForeColor = AccentGoldText;
                _playInstalledButton.Text = "Play Installed";
                _playInstalledButton.Visible = hasInstalledGame;
                _playInstalledButton.Enabled = hasInstalledGame;
                break;

            case UpdateStatus.UpToDate:
                SetStatusBadge("READY TO PLAY", AccentGreen, AccentGreenText);
                _primaryButton.Enabled = true;
                _primaryButton.Text = "Play";
                _primaryButton.BackColor = AccentGreen;
                _primaryButton.ForeColor = AccentGreenText;
                _playInstalledButton.Visible = false;
                break;

            case UpdateStatus.NoBuildsPublished:
                SetStatusBadge("NO BUILDS YET", ButtonSecondaryBg, TextMuted);
                _primaryButton.Text = "Download";
                _primaryButton.Enabled = false;
                _primaryButton.BackColor = ButtonSecondaryBg;
                _primaryButton.ForeColor = TextMuted;
                _playInstalledButton.Text = "Play";
                _playInstalledButton.Visible = hasInstalledGame;
                _playInstalledButton.Enabled = hasInstalledGame;
                break;

            case UpdateStatus.CheckFailed:
                _primaryButton.Enabled = true;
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
                _primaryButton.Enabled = true;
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
            UpdateStatus.UpToDate => $"You have the latest {_selectedChannel.Name} build ({_installedState?.TagName}). Click Play to start.",
            UpdateStatus.NoBuildsPublished => !string.IsNullOrEmpty(_installedExePath)
                ? $"{GetNoBuildsMessage(_selectedChannel)} — you can still Play your installed build."
                : $"{GetNoBuildsMessage(_selectedChannel)}.",
            UpdateStatus.NoReleaseAsset => $"Latest {_selectedChannel.Name} GitHub release has no Windows .zip asset attached yet.",
            _ => "Ready.",
        };
    }

    private static string GetNoBuildsMessage(ReleaseChannel channel) =>
        $"No {channel.Name} builds published yet";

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
