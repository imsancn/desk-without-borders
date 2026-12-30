// Copyright (c) Microsoft Corporation
// The Microsoft Corporation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Forms;

using Microsoft.PowerToys.Settings.UI.Library;
using Microsoft.PowerToys.Telemetry;
using MouseWithoutBorders.Class;
using MouseWithoutBorders.Controls.Fluent;
using MouseWithoutBorders.Core;
using MouseWithoutBorders.Localization;
using MouseWithoutBorders.Theme;

using Clipboard = MouseWithoutBorders.Core.Clipboard;
using Timer = System.Windows.Forms.Timer;

[module: SuppressMessage("Style", "IDE1006:Naming Styles", Scope = "member", Target = "~M:MouseWithoutBorders.FrmMatrix.M_EnabledChanged(System.Object,System.EventArgs)", Justification = "Dotnet port with style preservation")]

namespace MouseWithoutBorders
{
    internal partial class FrmMatrix : System.Windows.Forms.Form, IDisposable
    {
        private const string RepoUrl = "https://github.com/imsancn/desk-without-borders";
        private const int SidebarWidth = 210;

        private static string DisabledText => Loc.T("禁用", "Disabled");

        private static string[] GetHotkeyLetterItems() => new[]
        {
            "A", "B", "C", "D", "E", "F", "G", "H", "I", "J", "K", "L", "M",
            "N", "O", "P", "Q", "R", "S", "T", "U", "V", "W", "X", "Y", "Z",
            DisabledText,
        };

        private static string[] GetEasyMouseItems() => new[]
        {
            Loc.T("启用（直接跨屏）", "Enabled (direct)"),
            Loc.T("按住 Ctrl 跨屏", "Hold Ctrl"),
            Loc.T("按住 Shift 跨屏", "Hold Shift"),
            Loc.T("禁用自动跨屏", "Disabled"),
        };

        private readonly Machine[] machines = new Machine[MachineStuff.MAX_MACHINE];
        private readonly List<Action<ThemePalette>> _themeBindings = new List<Action<ThemePalette>>();
        private readonly List<Action> _languageBindings = new List<Action>();
        private readonly List<FluentNavButton> _navButtons = new List<FluentNavButton>();
        private readonly List<Control> _pages = new List<Control>();

#pragma warning disable CA2213 // Disposed explicitly in Dispose(bool)
        private Timer helperTimer;
#pragma warning restore CA2213

        private bool loadingUi;
        private bool matrixOneRow;
        private bool _keyCardExpanded;
        private bool _keyVisible;
        private bool _name2IpDirty;
        private bool _showInvalidKeyMessage;
        private int _helperTimerCounter;
        private int _lastConnectedCount = -1;
        private bool _lastInvalidKeyState;
        private List<IPAddress> _cachedLocalIps = new List<IPAddress>();
        private long _lastLocalIpRefreshTick;

        // Drag-and-drop state
        private Machine dragDropMachine;
        private Machine desMachine;
        private Machine desMachineX;
        private Machine desMachineY;
        private Machine oldDesMachine;
        private Point desMachinePos;
        private Point oldDesMachinePos;
        private int startX;
        private int startY;
        private int dragDropMachineOrgX;
        private int dragDropMachineOrgY;
        private long lastMove;

        // Shell layout controls
        private Panel _sidebarPanel;
        private Panel _sidebarFooterPanel;
        private Panel _sidebarStatusDot;
        private Label _sidebarStatusLabel;
        private Panel _contentHost;
        private FluentToast _toast;
        private const int PageIndexDevices = 0;
        private const int PageIndexControls = 1;
        private const int PageIndexHotkeys = 2;
        private const int PageIndexNetwork = 3;
        private const int PageIndexLogs = 4;
        private const int PageIndexDebug = 5;
        private const int PageIndexAbout = 6;

        private Panel _pageDevices;
        private Panel _pageControls;
        private Panel _pageHotkeys;
        private Panel _pageNetwork;
        private Panel _pageLogs;
        private Panel _pageAbout;
        private Panel _pageDebug;
        private int _currentPageIndex;

        // Page 1: Devices & Connection
        private Label _devicesConnPill;
        private FluentCard _privilegeBannerCard;
        private Panel _privilegeIconPanel;
        private Label _privilegeTitleLabel;
        private Label _privilegeSubtitleLabel;
        private FluentButton _buttonRestartAsAdmin;
        private FluentCard _matrixCard;
        private Panel _matrixHostPanel;
        private FluentSegmentedControl _segMatrixLayout;
        private FluentCard _keyCard;
        private Panel _keyHeaderPanel;
        private Label _keyChevronLabel;
        private Label _keyTitleLabel;
        private Label _keyAlgoBadge;
        private Label _keyHintLabel;
        private Panel _keyBodyPanel;
        private FluentTextBox _textBoxEnc;
        private FluentButton _buttonToggleKey;
        private FluentButton _buttonCopyKey;
        private FluentButton _buttonNewKey;
        private Panel _devicesBottomBar;
        private LinkLabel _linkReconfigure;
        private FluentButton _buttonReconnect;
        private FluentButton _buttonOK;

        // Page 2: Controls & Clipboard
        private Panel _controlsStack;
        private FluentCard _cardControlsGroup;
        private FluentCard _cardClipboardGroup;
        private FluentCard _cardSystemGroup;
        private FluentComboBox _comboEasyMouseOption;
        private FluentToggleSwitch _toggleHideMouse;
        private FluentToggleSwitch _toggleMoveRelatively;
        private FluentToggleSwitch _toggleCircle;
        private FluentToggleSwitch _toggleBlockCorners;
        private FluentToggleSwitch _toggleDrawMouse;
        private FluentToggleSwitch _toggleBlockScreenSaver;
        private FluentToggleSwitch _toggleShareClipboard;
        private FluentToggleSwitch _toggleTransferFile;
        private FluentToggleSwitch _toggleClipNetStatus;
        private FluentToggleSwitch _toggleLaunchAtStartup;
        private bool _updatingStartup;
        private FluentToggleSwitch _toggleRunAsAdmin;
        private FluentToggleSwitch _toggleUseService;
        private FluentToggleSwitch _toggleDebugMode;
        private FluentSegmentedControl _segThemeMode;
        private FluentSegmentedControl _segLanguage;
        private Label _lblShareClipboardTitle;
        private Label _lblTransferFileTitle;
        private Label _lblTransferCachePathTitle;
        private Label _lblTransferCachePathSub;
        private FluentTextBox _textBoxTransferCachePath;
        private FluentButton _buttonBrowseCachePath;
        private FluentButton _buttonOpenCachePath;
        private FluentButton _buttonResetCachePath;
        private Panel _panelTransferCachePathRow;
        private Label _lblBlockScreenSaverTitle;

        // Page 3: Hotkeys
        private FluentCard _cardHotkeys;
        private FluentSegmentedControl _segSwitchMachine;
        private FluentComboBox _comboLockMachine;
        private FluentComboBox _comboReconnect;
        private FluentComboBox _comboToggleEasyMouse;
        private FluentComboBox _comboSwitch2AllPC;

        // Page 4: Network & IP
        private Panel _networkStack;
        private FluentCard _cardNetworkOptions;
        private FluentToggleSwitch _toggleSameSubNet;
        private FluentToggleSwitch _toggleReverseLookup;
        private FluentToggleSwitch _toggleAllowTcpPorts;
        private FluentToggleSwitch _toggleAllowIcmpPing;
        private Label _lblSameSubNetTitle;
        private Label _lblReverseLookupTitle;
        private Label _lblAllowTcpPortsTitle;
        private Label _lblAllowIcmpPingTitle;
        private bool _updatingTcpFirewall;
        private bool _updatingIcmpFirewall;
        private FluentCard _cardName2Ip;
        private Label _lblName2IpTitle;
        private FluentTextBox _textBoxName2Ip;
        private FluentButton _buttonCopyMiniLog;
        private FluentButton _buttonSaveName2Ip;
        private FluentCard _cardName2IpPolicy;
        private FluentTextBox _textBoxName2IpPolicy;

        // Page 5: Logs
        private Panel _logsHeaderPanel;
        private FluentButton _buttonLogOpenFolder;
        private FluentButton _buttonLogCopy;
        private FluentButton _buttonLogRefresh;
        private FluentCard _cardLogToolbar;
        private Label _lblLogSource;
        private FluentComboBox _comboLogSource;
        private FluentSegmentedControl _segLogLevel;
        private FluentTextBox _textLogSearch;
        private Label _lblLogAutoRefresh;
        private FluentToggleSwitch _toggleLogAutoRefresh;
        private FluentCard _cardLogViewer;
        private RichTextBox _rtbLogs;
        private Label _lblLogStatus;
        private System.Windows.Forms.Timer _logSearchTimer;
        private IReadOnlyList<LogEntry> _loadedLogs = Array.Empty<LogEntry>();
        private IReadOnlyList<LogEntry> _filteredLogs = Array.Empty<LogEntry>();
        private LogLoadResult _lastLogLoad;
        private string _lastLogSignature;
        private bool _updatingLogSources;

        // Page 6: About
        private Panel _aboutStack;
        private FluentCard _cardAboutHero;
        private FluentCard _cardAboutInfo;
        private FluentButton _buttonCheckUpdate;
        private bool _checkingUpdates;

        // Page 7: Performance Debug (visible only when DebugMode is enabled)
        private Panel _debugStack;
        private Panel _debugHeaderPanel;
        private FluentButton _buttonDebugOverlay;
        private FluentButton _buttonDebugCopy;
        private FluentButton _buttonDebugReset;
        private FluentCard[] _debugKpiCards;
        private Label[] _debugKpiTitles;
        private Label[] _debugKpiValues;
        private Label[] _debugKpiSubs;
        private FluentCard _cardDebugChart;
        private FluentPerfChart _debugChart;
        private FluentPollingRateCard _pollingRateCard;
        private System.Windows.Forms.Timer _pollingUiTimer;
        private FluentCard _cardDebugPeers;
        private Panel _debugPeersBody;
        private IReadOnlyList<PeerMetricSnapshot> _debugPeers;
        private Label _lblDebugSysStrip;

        internal FrmMatrix()
        {
            InitializeComponent();
            _appIcon = DwbIconFactory.CreateAppIcon();
            Icon = _appIcon;

            UpdateWindowTitle();
            BuildShellAndPages();
            CreateMachines();

            ThemeManager.ThemeChanged += OnThemeChanged;
            LanguageManager.LanguageChanged += OnLanguageChanged;
            ApplyTheme(ThemeManager.Current);
            ApplyLanguage();
            SelectPage(0);
        }

        internal void ShowTip(ToolTipIcon icon, string text, int duration)
        {
            if (IsDisposed || string.IsNullOrWhiteSpace(text))
            {
                return;
            }

            _toast ??= new FluentToast(this, _contentHost);
            _toast.ShowMessage(icon, text.Trim(), duration);
        }

        internal void UpdateKeyTextBox()
        {
            _ = Helper.GetUserName();
            if (_textBoxEnc != null)
            {
                _textBoxEnc.Text = Setting.Values.PairingKeyDisplayText;
            }
        }

        internal void RefreshFromSettings()
        {
            if (IsDisposed)
            {
                return;
            }

            matrixOneRow = Setting.Values.MatrixOneRow;
            _name2IpDirty = false;
            if (_textBoxName2Ip != null)
            {
                _textBoxName2Ip.Text = Setting.Values.Name2IP;
            }

            UpdateKeyTextBox();
            LoadSettingsToUI();
            SyncThemeModeControl();
            SyncLanguageControl();
            UpdateElevationStatusUi();
            UpdateConnectionSummaryUi();

            if (_helperTimerCounter % 2 == 0)
            {
                bool debugEnabled = Setting.Values.DebugMode;
                if (_navButtons.Count > PageIndexDebug && _navButtons[PageIndexDebug].Visible != debugEnabled)
                {
                    UpdateDebugModeUi(debugEnabled);
                }

                if (!debugEnabled && FrmDebugOverlay.IsOverlayVisible)
                {
                    FrmDebugOverlay.CloseOverlay();
                }

                if (debugEnabled && _pageDebug != null && _pageDebug.Visible)
                {
                    RefreshDebugPage();
                }
            }
        }

        internal static readonly string[] Separator = new string[] { "\r\n" };

        private float DpiScale => DeviceDpi / 96f;

        private int S(int px) => (int)Math.Round(px * DpiScale);

        private void UpdateWindowTitle()
        {
            string privilegeSuffix = Program.IsRunningAsSystem()
                ? Loc.T(" [系统服务]", " [Service]")
                : Program.IsRunningAsAdministrator() ? Loc.T(" [管理员]", " [Admin]") : string.Empty;
            Text = Loc.AppFullTitle + " v" + Application.ProductVersion + privilegeSuffix;
        }

        private void OnLanguageChanged(object sender, EventArgs e)
        {
            if (IsDisposed)
            {
                return;
            }

            if (InvokeRequired)
            {
                try
                {
                    BeginInvoke(new Action(() =>
                    {
                        if (!IsDisposed)
                        {
                            ApplyLanguage();
                        }
                    }));
                }
                catch (ObjectDisposedException)
                {
                }
                catch (InvalidOperationException)
                {
                }

                return;
            }

            ApplyLanguage();
        }

        private void ApplyLanguage()
        {
            if (IsDisposed)
            {
                return;
            }

            SuspendLayout();
            try
            {
                UpdateWindowTitle();

                foreach (Action binding in _languageBindings)
                {
                    binding();
                }

                SetKeyVisible(_keyVisible);
                UpdateElevationStatusUi();

                _lastConnectedCount = -1;
                UpdateConnectionSummaryUi();

                foreach (Machine m in machines)
                {
                    m?.ApplyLanguage();
                }

                RefreshLocalizedCombos();
                SyncThemeModeControl();
                SyncLanguageControl();

                if (_pageLogs != null && _comboLogSource != null)
                {
                    _comboLogSource.Invalidate();
                    if (_lastLogLoad != null)
                    {
                        ApplyLogFilters(scrollToEnd: false);
                    }
                }

                if (_pageDebug != null && _debugKpiValues != null)
                {
                    RefreshDebugPage();
                }

                LayoutDevicesPage();
                LayoutControlsPage();
                LayoutHotkeysPage();
                LayoutNetworkPage();
                LayoutLogsPage();
                LayoutAboutPage();
                LayoutDebugPage();
            }
            finally
            {
                ResumeLayout(true);
            }

            Invalidate(true);
        }

        private void RegisterLanguageBinding(Action apply)
        {
            _languageBindings.Add(apply);
        }

        private void BindText(Control ctrl, string zh, string en)
        {
            if (ctrl == null)
            {
                return;
            }

            ctrl.Text = Loc.T(zh, en);
            RegisterLanguageBinding(() => ctrl.Text = Loc.T(zh, en));
        }

        private void BindPlaceholder(FluentTextBox tb, string zh, string en)
        {
            if (tb == null)
            {
                return;
            }

            tb.PlaceholderText = Loc.T(zh, en);
            RegisterLanguageBinding(() => tb.PlaceholderText = Loc.T(zh, en));
        }

        private void BindSegmented(FluentSegmentedControl seg, Func<string[]> itemsFactory, Func<string> optionLabelFactory = null)
        {
            if (seg == null)
            {
                return;
            }

            void Apply()
            {
                int prevIdx = seg.SelectedIndex;
                bool prevLoading = loadingUi;
                loadingUi = true;
                try
                {
                    seg.Items = itemsFactory();
                    if (optionLabelFactory != null)
                    {
                        seg.OptionLabel = optionLabelFactory();
                    }

                    if (prevIdx >= 0 && prevIdx < seg.Items.Length)
                    {
                        seg.SelectedIndex = prevIdx;
                    }
                }
                finally
                {
                    loadingUi = prevLoading;
                }
            }

            Apply();
            RegisterLanguageBinding(Apply);
        }

        private void RefreshLocalizedCombos()
        {
            bool prev = loadingUi;
            loadingUi = true;
            try
            {
                if (_comboEasyMouseOption != null)
                {
                    int idx = _comboEasyMouseOption.SelectedIndex;
                    _comboEasyMouseOption.BeginUpdate();
                    _comboEasyMouseOption.Items.Clear();
                    _comboEasyMouseOption.Items.AddRange(GetEasyMouseItems());
                    if (idx >= 0 && idx < _comboEasyMouseOption.Items.Count)
                    {
                        _comboEasyMouseOption.SelectedIndex = idx;
                    }

                    _comboEasyMouseOption.EndUpdate();
                    _comboEasyMouseOption.Invalidate();
                }

                FluentComboBox[] hotkeyCombos = { _comboLockMachine, _comboReconnect, _comboToggleEasyMouse, _comboSwitch2AllPC };
                foreach (FluentComboBox combo in hotkeyCombos)
                {
                    if (combo != null && combo.Items.Count == 27)
                    {
                        int idx = combo.SelectedIndex;
                        combo.Items[26] = DisabledText;
                        if (idx >= 0 && idx < combo.Items.Count)
                        {
                            combo.SelectedIndex = idx;
                        }

                        combo.Invalidate();
                    }
                }
            }
            finally
            {
                loadingUi = prev;
            }
        }

        private void SyncLanguageControl()
        {
            if (_segLanguage == null)
            {
                return;
            }

            int idx = LanguageManager.CurrentMode switch
            {
                AppLanguage.ZhCn => 1,
                AppLanguage.EnUs => 2,
                _ => 0,
            };

            if (_segLanguage.SelectedIndex != idx)
            {
                bool prev = loadingUi;
                loadingUi = true;
                try
                {
                    _segLanguage.SelectedIndex = idx;
                }
                finally
                {
                    loadingUi = prev;
                }
            }
        }

        private void OnThemeChanged(object sender, EventArgs e)
        {
            if (IsDisposed)
            {
                return;
            }

            if (InvokeRequired)
            {
                try
                {
                    BeginInvoke(new Action(() =>
                    {
                        if (!IsDisposed)
                        {
                            ApplyTheme(ThemeManager.Current);
                        }
                    }));
                }
                catch (ObjectDisposedException)
                {
                }

                return;
            }

            ApplyTheme(ThemeManager.Current);
        }

        private void ApplyTheme(ThemePalette palette)
        {
            ThemePalette p = palette ?? ThemeManager.Current;
            SuspendLayout();
            try
            {
                ThemeManager.ApplyFormChrome(this);
                ThemeManager.ApplyThemeRecursive(this, p);

                if (_sidebarPanel != null)
                {
                    _sidebarPanel.BackColor = p.SidebarBg;
                }

                if (_contentHost != null)
                {
                    _contentHost.BackColor = p.WindowBg;
                }

                foreach (Control page in _pages)
                {
                    page.BackColor = p.WindowBg;
                }

                foreach (Action<ThemePalette> binding in _themeBindings)
                {
                    binding(p);
                }

                ApplyPrivilegeBannerTheme(p);
                ApplyConnectionSummaryTheme(p);
                _toast?.ApplyTheme(p);
                if (_pageDebug != null && _debugKpiValues != null)
                {
                    RefreshDebugPage();
                }

                if (_rtbLogs != null)
                {
                    _rtbLogs.BackColor = p.CardBg;
                    _rtbLogs.ForeColor = p.Text;
                    RenderFilteredLogsRtf(p, scrollToEnd: false);
                }

                ApplyDarkScrollBars(p.IsDark);

                if (Setting.Values.Name2IpIsGpoConfigured && _lblName2IpTitle != null)
                {
                    _lblName2IpTitle.ForeColor = p.MutedText;
                }

                SyncThemeModeControl();
                SyncLanguageControl();
            }
            finally
            {
                ResumeLayout(true);
            }

            Invalidate(true);
        }

        private void RegisterThemeBinding(Action<ThemePalette> apply)
        {
            _themeBindings.Add(apply);
        }

        private void SyncThemeModeControl()
        {
            if (_segThemeMode == null)
            {
                return;
            }

            int idx = ThemeManager.CurrentMode switch
            {
                AppThemeMode.Light => 1,
                AppThemeMode.Dark => 2,
                _ => 0,
            };

            if (_segThemeMode.SelectedIndex != idx)
            {
                bool prev = loadingUi;
                loadingUi = true;
                try
                {
                    _segThemeMode.SelectedIndex = idx;
                }
                finally
                {
                    loadingUi = prev;
                }
            }
        }

        private void BuildShellAndPages()
        {
            SuspendLayout();
            try
            {
                _sidebarPanel = new Panel
                {
                    Dock = DockStyle.Left,
                    Width = S(SidebarWidth),
                    BackColor = ThemeManager.Current.SidebarBg,
                };
                _sidebarPanel.Paint += (_, e) =>
                {
                    using var pen = new Pen(ThemeManager.Current.Separator, 1f);
                    e.Graphics.DrawLine(pen, _sidebarPanel.Width - 1, 0, _sidebarPanel.Width - 1, _sidebarPanel.Height);
                };

                BuildSidebarContents();

                _contentHost = new Panel
                {
                    Dock = DockStyle.Fill,
                    BackColor = ThemeManager.Current.WindowBg,
                    Padding = new Padding(S(24), S(18), S(24), S(16)),
                };

                _pageDevices = BuildDevicesPage();
                _pageControls = BuildControlsPage();
                _pageHotkeys = BuildHotkeysPage();
                _pageNetwork = BuildNetworkPage();
                _pageLogs = BuildLogsPage();
                _pageAbout = BuildAboutPage();
                _pageDebug = BuildDebugPage();

                _pages.AddRange(new Control[] { _pageDevices, _pageControls, _pageHotkeys, _pageNetwork, _pageLogs, _pageDebug, _pageAbout });
                foreach (Control page in _pages)
                {
                    page.Dock = DockStyle.Fill;
                    page.Visible = false;
                    page.BackColor = ThemeManager.Current.WindowBg;
                    _contentHost.Controls.Add(page);
                }

                UpdateDebugModeUi(Setting.Values.DebugMode);

                // Order matters: Fill must be added first so Left docks cleanly beside it.
                Controls.Add(_contentHost);
                Controls.Add(_sidebarPanel);
            }
            finally
            {
                ResumeLayout(true);
            }
        }

        private void BuildSidebarContents()
        {
            // Top brand header
            var brandPanel = new Panel
            {
                Dock = DockStyle.Top,
                Height = S(72),
                BackColor = Color.Transparent,
            };

            var tilePanel = new Panel
            {
                Location = new Point(S(16), S(18)),
                Size = new Size(S(32), S(32)),
                BackColor = Color.Transparent,
            };
            tilePanel.Paint += (_, e) =>
            {
                DwbIconFactory.DrawInfinityAppTile(e.Graphics, new RectangleF(0, 0, tilePanel.Width, tilePanel.Height));
            };

            var lblBrand = new Label
            {
                Text = Loc.AppShortName,
                Font = ThemePalette.CreateUiFont(12.5f, FontStyle.Bold),
                AutoSize = true,
                Location = new Point(S(56), S(14)),
                BackColor = Color.Transparent,
            };
            RegisterThemeBinding(p => lblBrand.ForeColor = p.Text);
            RegisterLanguageBinding(() => lblBrand.Text = Loc.AppShortName);

            var lblVer = new Label
            {
                Text = "v" + Application.ProductVersion,
                Font = ThemePalette.CreateUiFont(8f),
                AutoSize = true,
                Location = new Point(S(57), S(37)),
                BackColor = Color.Transparent,
            };
            RegisterThemeBinding(p => lblVer.ForeColor = p.MutedText);

            brandPanel.Controls.Add(tilePanel);
            brandPanel.Controls.Add(lblBrand);
            brandPanel.Controls.Add(lblVer);

            if (Program.HasElevatedInputPrivilege())
            {
                Label privPill = CreatePillLabel(string.Empty, ThemePalette.CreateUiFont(7.25f, FontStyle.Bold));
                void UpdatePrivPill()
                {
                    string privText = Program.IsRunningAsSystem()
                        ? Loc.T("系统服务", "Service")
                        : Loc.T("管理员", "Admin");
                    privPill.Text = privText;
                    Size measured = TextRenderer.MeasureText(privText, privPill.Font, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
                    privPill.Location = new Point(Math.Max(S(112), lblBrand.Left + lblBrand.PreferredWidth + S(6)), S(18));
                    privPill.Size = new Size(Math.Max(S(46), measured.Width + S(12)), S(18));
                }

                UpdatePrivPill();
                RegisterLanguageBinding(UpdatePrivPill);
                RegisterThemeBinding(p =>
                {
                    privPill.BackColor = p.SuccessBg;
                    privPill.ForeColor = p.Success;
                });
                brandPanel.Controls.Add(privPill);
            }

            // Navigation stack
            var navHost = new Panel
            {
                Dock = DockStyle.Fill,
                Width = S(SidebarWidth),
                Padding = new Padding(S(12), S(6), S(12), S(6)),
                BackColor = Color.Transparent,
            };

            var navSpecs = new[]
            {
                ("▣", "设备与连接", "Devices"),
                ("⚙", "操控与剪贴板", "Controls & Clipboard"),
                ("⌨", "快捷键", "Hotkeys"),
                ("⇄", "网络与 IP", "Network & IP"),
                ("≡", "运行日志", "Logs"),
                ("◈", "性能调试", "Performance"),
                ("ⓘ", "关于", "About"),
            };

            for (int i = 0; i < navSpecs.Length; i++)
            {
                int pageIndex = i;
                string zhLabel = navSpecs[i].Item2;
                string enLabel = navSpecs[i].Item3;
                var btn = new FluentNavButton
                {
                    GlyphText = navSpecs[i].Item1,
                    LabelText = Loc.T(zhLabel, enLabel),
                    Location = new Point(S(12), S(4)),
                    Size = new Size(Math.Max(S(100), navHost.ClientSize.Width - S(24)), S(38)),
                    Selected = i == 0,
                    Visible = i != PageIndexDebug || Setting.Values.DebugMode,
                };
                RegisterLanguageBinding(() => btn.LabelText = Loc.T(zhLabel, enLabel));
                btn.Click += (_, _) => SelectPage(pageIndex);
                _navButtons.Add(btn);
                navHost.Controls.Add(btn);
            }

            LayoutNavButtons();

            navHost.Resize += (_, _) =>
            {
                int btnW = Math.Max(S(100), navHost.ClientSize.Width - S(24));
                foreach (FluentNavButton btn in _navButtons)
                {
                    btn.Left = S(12);
                    btn.Width = btnW;
                }
            };

            // Bottom pinned footer
            _sidebarFooterPanel = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = S(44),
                Padding = new Padding(S(14), S(10), S(14), S(10)),
                BackColor = Color.Transparent,
            };
            _sidebarFooterPanel.Paint += (_, e) =>
            {
                using var pen = new Pen(ThemeManager.Current.Separator, 1f);
                e.Graphics.DrawLine(pen, S(14), 0, _sidebarFooterPanel.Width - S(14), 0);
            };

            _sidebarStatusDot = new Panel
            {
                Location = new Point(S(16), S(18)),
                Size = new Size(S(8), S(8)),
                BackColor = Color.Transparent,
            };
            _sidebarStatusDot.Paint += (_, e) =>
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                ThemePalette p = ThemeManager.Current;
                Color dotColor = _lastConnectedCount > 0 ? p.Success : p.MutedText;
                using var brush = new SolidBrush(dotColor);
                e.Graphics.FillEllipse(brush, 0, 0, _sidebarStatusDot.Width - 1, _sidebarStatusDot.Height - 1);
            };

            _sidebarStatusLabel = new Label
            {
                Text = "AES-256-GCM · 15101",
                Font = ThemePalette.CreateUiFont(7.75f),
                AutoSize = true,
                Location = new Point(S(29), S(14)),
                BackColor = Color.Transparent,
            };
            RegisterThemeBinding(p => _sidebarStatusLabel.ForeColor = p.MutedText);

            _sidebarFooterPanel.Controls.Add(_sidebarStatusDot);
            _sidebarFooterPanel.Controls.Add(_sidebarStatusLabel);

            // Dock order: Fill first, Top/Bottom after
            _sidebarPanel.Controls.Add(navHost);
            _sidebarPanel.Controls.Add(_sidebarFooterPanel);
            _sidebarPanel.Controls.Add(brandPanel);
        }

        internal void SelectLogsPage()
        {
            SelectPage(PageIndexLogs);
        }

        private void SelectPage(int index)
        {
            if (index < 0 || index >= _pages.Count)
            {
                return;
            }

            _currentPageIndex = index;
            for (int i = 0; i < _pages.Count; i++)
            {
                _pages[i].Visible = i == index;
                _navButtons[i].Selected = i == index;
            }

            if (index != PageIndexDebug)
            {
                _pollingUiTimer?.Stop();
            }

            if (index == PageIndexDevices)
            {
                LayoutDevicesPage();
            }
            else if (index == PageIndexControls)
            {
                LayoutControlsPage();
            }
            else if (index == PageIndexHotkeys)
            {
                LayoutHotkeysPage();
            }
            else if (index == PageIndexNetwork)
            {
                LayoutNetworkPage();
                _ = RefreshTcpFirewallToggleAsync();
                _ = RefreshIcmpFirewallToggleAsync();
            }
            else if (index == PageIndexLogs)
            {
                LayoutLogsPage();
                RefreshLogSourcesAndEntries(forceReload: true);
            }
            else if (index == PageIndexAbout)
            {
                LayoutAboutPage();
            }
            else if (index == PageIndexDebug)
            {
                LayoutDebugPage();
                RefreshDebugPage();
            }
        }

        #region Page 1: 设备与连接

        private Panel BuildDevicesPage()
        {
            var page = new Panel { BackColor = ThemeManager.Current.WindowBg };

            // Header row
            var headerPanel = new Panel
            {
                Dock = DockStyle.Top,
                Height = S(58),
                BackColor = Color.Transparent,
            };

            var lblTitle = new Label
            {
                Font = ThemePalette.CreateUiFont(16f, FontStyle.Bold),
                AutoSize = true,
                Location = new Point(0, 0),
                BackColor = Color.Transparent,
            };
            BindText(lblTitle, "设备与连接", "Devices");
            RegisterThemeBinding(p => lblTitle.ForeColor = p.Text);

            var lblSubtitle = new Label
            {
                Font = ThemePalette.CreateUiFont(8.75f),
                AutoSize = true,
                Location = new Point(S(1), S(32)),
                BackColor = Color.Transparent,
            };
            BindText(lblSubtitle, "管理互联电脑的物理摆放顺序、连接状态与安全配对", "Manage screen layout order, connection status, and secure pairing");
            RegisterThemeBinding(p => lblSubtitle.ForeColor = p.MutedText);

            _devicesConnPill = CreatePillLabel(Loc.T("等待连接 · TCP 15100/15101", "Waiting · TCP 15100/15101"), ThemePalette.CreateUiFont(8f, FontStyle.Bold));
            _devicesConnPill.Size = new Size(S(220), S(26));
            _devicesConnPill.Anchor = AnchorStyles.Top | AnchorStyles.Right;

            headerPanel.Controls.Add(lblTitle);
            headerPanel.Controls.Add(lblSubtitle);
            headerPanel.Controls.Add(_devicesConnPill);
            headerPanel.Resize += (_, _) =>
            {
                _devicesConnPill.Location = new Point(headerPanel.ClientSize.Width - _devicesConnPill.Width, S(12));
            };

            // Dynamic privilege banner
            _privilegeBannerCard = new FluentCard
            {
                CornerRadius = 10f,
                Height = S(60),
                BorderThickness = 1f,
            };

            _privilegeIconPanel = new Panel
            {
                Size = new Size(S(24), S(24)),
                Location = new Point(S(16), S(18)),
                BackColor = Color.Transparent,
            };
            _privilegeIconPanel.Paint += (_, e) =>
            {
                ThemePalette p = ThemeManager.Current;
                Color iconColor = Program.HasElevatedInputPrivilege() ? p.Success : p.Warn;
                FluentGraphics.DrawShieldIcon(e.Graphics, new RectangleF(0, 0, _privilegeIconPanel.Width, _privilegeIconPanel.Height), iconColor);
            };

            _privilegeTitleLabel = new Label
            {
                Font = ThemePalette.CreateUiFont(9.5f, FontStyle.Bold),
                AutoSize = true,
                Location = new Point(S(50), S(11)),
                BackColor = Color.Transparent,
            };

            _privilegeSubtitleLabel = new Label
            {
                Font = ThemePalette.CreateUiFont(8.25f),
                AutoSize = true,
                Location = new Point(S(50), S(32)),
                BackColor = Color.Transparent,
            };

            _buttonRestartAsAdmin = new FluentButton
            {
                Variant = FluentButtonVariant.Primary,
                Size = new Size(S(154), S(32)),
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
            };
            BindText(_buttonRestartAsAdmin, "以管理员身份重启", "Restart as Admin");
            _buttonRestartAsAdmin.Click += (_, _) => Program.RestartAsAdministrator();

            _privilegeBannerCard.Controls.Add(_privilegeIconPanel);
            _privilegeBannerCard.Controls.Add(_privilegeTitleLabel);
            _privilegeBannerCard.Controls.Add(_privilegeSubtitleLabel);
            _privilegeBannerCard.Controls.Add(_buttonRestartAsAdmin);
            _privilegeBannerCard.Resize += (_, _) =>
            {
                _buttonRestartAsAdmin.Location = new Point(
                    _privilegeBannerCard.ClientSize.Width - _buttonRestartAsAdmin.Width - S(16),
                    (_privilegeBannerCard.ClientSize.Height - _buttonRestartAsAdmin.Height) / 2);
            };

            UpdateElevationStatusUi();

            // Device Layout Matrix Card
            _matrixCard = new FluentCard
            {
                CornerRadius = 10f,
                Padding = new Padding(S(18), S(14), S(18), S(14)),
            };

            var matrixHeader = new Panel
            {
                Dock = DockStyle.Top,
                Height = S(38),
                BackColor = Color.Transparent,
            };

            var lblMatrixTitle = new Label
            {
                Font = ThemePalette.CreateUiFont(10.25f, FontStyle.Bold),
                AutoSize = true,
                Location = new Point(0, S(2)),
                BackColor = Color.Transparent,
            };
            BindText(lblMatrixTitle, "设备布局矩阵", "Device Matrix");
            RegisterThemeBinding(p => lblMatrixTitle.ForeColor = p.Text);

            var lblMatrixHint = new Label
            {
                Font = ThemePalette.CreateUiFont(8f),
                AutoSize = true,
                Location = new Point(0, S(22)),
                BackColor = Color.Transparent,
            };
            BindText(lblMatrixHint, "拖动卡片匹配屏幕物理摆放位置；点击空槽位可通过 IP 快速配对", "Drag cards to match physical layout; click an empty slot to pair by IP");
            RegisterThemeBinding(p => lblMatrixHint.ForeColor = p.MutedText);

            _segMatrixLayout = new FluentSegmentedControl
            {
                Size = new Size(S(172), S(30)),
                UseCardActiveStyle = true,
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
            };
            BindSegmented(
                _segMatrixLayout,
                () => new[] { Loc.T("单行 1×4", "1×4 Row"), Loc.T("两行 2×2", "2×2 Grid") },
                () => Loc.T("设备布局方式", "Device matrix layout"));
            _segMatrixLayout.SelectedIndexChanged += (_, _) =>
            {
                if (loadingUi)
                {
                    return;
                }

                matrixOneRow = _segMatrixLayout.SelectedIndex == 0;
                ArrangeMachines();
            };

            matrixHeader.Controls.Add(lblMatrixTitle);
            matrixHeader.Controls.Add(lblMatrixHint);
            matrixHeader.Controls.Add(_segMatrixLayout);
            matrixHeader.Resize += (_, _) =>
            {
                _segMatrixLayout.Location = new Point(matrixHeader.ClientSize.Width - _segMatrixLayout.Width, S(2));
            };

            _matrixHostPanel = new Panel
            {
                Dock = DockStyle.Fill,
                AllowDrop = true,
                BackColor = Color.Transparent,
            };
            _matrixHostPanel.DragEnter += Form_DragEnter;
            _matrixHostPanel.DragOver += Form_DragOver;
            _matrixHostPanel.DragDrop += Form_DragDrop;
            _matrixHostPanel.DragLeave += FrmMatrix_DragLeave;
            _matrixHostPanel.Resize += (_, _) => ArrangeMachines();

            _matrixCard.Controls.Add(_matrixHostPanel);
            _matrixCard.Controls.Add(matrixHeader);

            // Collapsible Shared Security Key Card
            _keyCard = new FluentCard
            {
                CornerRadius = 10f,
            };

            _keyHeaderPanel = new Panel
            {
                Dock = DockStyle.Top,
                Height = S(44),
                Cursor = Cursors.Hand,
                BackColor = Color.Transparent,
            };
            _keyHeaderPanel.Click += (_, _) => ToggleKeyCardExpanded();

            _keyChevronLabel = new Label
            {
                Text = "▸",
                Font = ThemePalette.CreateUiFont(10f, FontStyle.Bold),
                AutoSize = false,
                Size = new Size(S(18), S(24)),
                Location = new Point(S(14), S(10)),
                TextAlign = ContentAlignment.MiddleCenter,
                Cursor = Cursors.Hand,
                BackColor = Color.Transparent,
            };
            _keyChevronLabel.Click += (_, _) => ToggleKeyCardExpanded();
            RegisterThemeBinding(p => _keyChevronLabel.ForeColor = p.MutedText);

            _keyTitleLabel = new Label
            {
                Font = ThemePalette.CreateUiFont(9.5f, FontStyle.Bold),
                AutoSize = true,
                Location = new Point(S(34), S(12)),
                Cursor = Cursors.Hand,
                BackColor = Color.Transparent,
            };
            BindText(_keyTitleLabel, "共享安全密钥（手动兼容）", "Shared Security Key (Manual)");
            _keyTitleLabel.Click += (_, _) => ToggleKeyCardExpanded();
            RegisterThemeBinding(p => _keyTitleLabel.ForeColor = p.Text);

            _keyAlgoBadge = CreatePillLabel("AES-256-GCM", ThemePalette.CreateUiFont(7.25f, FontStyle.Bold));
            _keyAlgoBadge.Size = new Size(S(86), S(20));
            void PositionKeyAlgoBadge()
            {
                _keyAlgoBadge.Location = new Point(_keyTitleLabel.Left + _keyTitleLabel.PreferredWidth + S(8), S(12));
            }

            PositionKeyAlgoBadge();
            RegisterLanguageBinding(PositionKeyAlgoBadge);
            _keyAlgoBadge.Cursor = Cursors.Hand;
            _keyAlgoBadge.Click += (_, _) => ToggleKeyCardExpanded();
            RegisterThemeBinding(p =>
            {
                _keyAlgoBadge.BackColor = p.AccentSoft;
                _keyAlgoBadge.ForeColor = p.Accent;
            });

            _keyHintLabel = new Label
            {
                Font = ThemePalette.CreateUiFont(8f),
                AutoSize = true,
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
                Cursor = Cursors.Hand,
                BackColor = Color.Transparent,
            };
            BindText(_keyHintLabel, "IP 配对时自动同步", "Auto-synced on IP pairing");
            RegisterLanguageBinding(() =>
            {
                if (_keyHeaderPanel != null)
                {
                    _keyHintLabel.Location = new Point(_keyHeaderPanel.ClientSize.Width - _keyHintLabel.Width - S(16), S(14));
                }
            });
            _keyHintLabel.Click += (_, _) => ToggleKeyCardExpanded();
            RegisterThemeBinding(p => _keyHintLabel.ForeColor = p.MutedText);

            _keyHeaderPanel.Controls.Add(_keyChevronLabel);
            _keyHeaderPanel.Controls.Add(_keyTitleLabel);
            _keyHeaderPanel.Controls.Add(_keyAlgoBadge);
            _keyHeaderPanel.Controls.Add(_keyHintLabel);
            _keyHeaderPanel.Resize += (_, _) =>
            {
                _keyHintLabel.Location = new Point(_keyHeaderPanel.ClientSize.Width - _keyHintLabel.Width - S(16), S(14));
            };

            _keyBodyPanel = new Panel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(S(16), S(2), S(16), S(12)),
                Visible = false,
                BackColor = Color.Transparent,
            };
            _keyBodyPanel.Paint += (_, e) =>
            {
                using var pen = new Pen(ThemeManager.Current.Separator, 1f);
                e.Graphics.DrawLine(pen, S(16), 0, _keyBodyPanel.Width - S(16), 0);
            };

            _textBoxEnc = new FluentTextBox
            {
                PasswordChar = '*',
                MaxLength = 64,
                Font = ThemePalette.CreateMonoFont(10.5f, FontStyle.Bold),
                Size = new Size(S(280), S(34)),
                Location = new Point(S(16), S(12)),
            };
            BindPlaceholder(_textBoxEnc, "至少 16 位安全密钥", "At least 16 characters");

            _buttonToggleKey = new FluentButton
            {
                Variant = FluentButtonVariant.Secondary,
                Size = new Size(S(64), S(34)),
            };
            BindText(_buttonToggleKey, "显示", "Show");
            _buttonToggleKey.Click += (_, _) => SetKeyVisible(!_keyVisible);

            _buttonCopyKey = new FluentButton
            {
                Variant = FluentButtonVariant.Secondary,
                Size = new Size(S(86), S(34)),
            };
            BindText(_buttonCopyKey, "复制密钥", "Copy Key");
            _buttonCopyKey.Click += (_, _) =>
            {
                if (!string.IsNullOrEmpty(_textBoxEnc.Text))
                {
                    Clipboard.SetText(_textBoxEnc.Text);
                    Common.ShowToolTip(Loc.T("安全密钥已复制到剪贴板。", "Security key copied to clipboard."), 4000, ToolTipIcon.Info, false);
                }
            };

            _buttonNewKey = new FluentButton
            {
                Variant = FluentButtonVariant.Secondary,
                Size = new Size(S(102), S(34)),
            };
            BindText(_buttonNewKey, "生成新密钥", "New Key");
            _buttonNewKey.Click += ButtonNewKey_Click;

            var lblKeyNote = new Label
            {
                Font = ThemePalette.CreateUiFont(7.75f),
                AutoSize = true,
                Location = new Point(S(16), S(52)),
                BackColor = Color.Transparent,
            };
            BindText(lblKeyNote, "区分大小写，至少 16 位；若使用「通过 IP 配对」，双方会自动完成安全密钥交换。", "Case-sensitive, minimum 16 chars. Keys sync automatically when using Pair by IP.");
            RegisterThemeBinding(p => lblKeyNote.ForeColor = p.MutedText);

            _keyBodyPanel.Controls.Add(_textBoxEnc);
            _keyBodyPanel.Controls.Add(_buttonToggleKey);
            _keyBodyPanel.Controls.Add(_buttonCopyKey);
            _keyBodyPanel.Controls.Add(_buttonNewKey);
            _keyBodyPanel.Controls.Add(lblKeyNote);
            _keyBodyPanel.Resize += (_, _) =>
            {
                int right = _keyBodyPanel.ClientSize.Width - S(16);
                _buttonNewKey.Location = new Point(right - _buttonNewKey.Width, S(12));
                _buttonCopyKey.Location = new Point(_buttonNewKey.Left - _buttonCopyKey.Width - S(8), S(12));
                _buttonToggleKey.Location = new Point(_buttonCopyKey.Left - _buttonToggleKey.Width - S(8), S(12));
                _textBoxEnc.Location = new Point(S(16), S(12));
                _textBoxEnc.Width = Math.Max(S(140), _buttonToggleKey.Left - S(16) - S(8));
            };

            _keyCard.Controls.Add(_keyBodyPanel);
            _keyCard.Controls.Add(_keyHeaderPanel);

            // Bottom action row
            _devicesBottomBar = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = S(42),
                BackColor = Color.Transparent,
            };

            _linkReconfigure = new LinkLabel
            {
                Font = ThemePalette.CreateUiFont(8.5f),
                AutoSize = true,
                LinkBehavior = LinkBehavior.HoverUnderline,
                Location = new Point(0, S(14)),
                BackColor = Color.Transparent,
            };
            BindText(_linkReconfigure, "清空矩阵并重置向导", "Reset matrix & wizard");
            _linkReconfigure.LinkClicked += LinkLabelReConfigure_LinkClicked;
            RegisterThemeBinding(p =>
            {
                _linkReconfigure.LinkColor = p.MutedText;
                _linkReconfigure.ActiveLinkColor = p.Error;
                _linkReconfigure.VisitedLinkColor = p.MutedText;
            });

            _buttonOK = new FluentButton
            {
                Variant = FluentButtonVariant.Primary,
                Size = new Size(S(102), S(34)),
                Anchor = AnchorStyles.Bottom | AnchorStyles.Right,
            };
            BindText(_buttonOK, "应用更改", "Apply");
            _buttonOK.Click += ButtonOK_Click;

            _buttonReconnect = new FluentButton
            {
                Variant = FluentButtonVariant.Secondary,
                Size = new Size(S(96), S(34)),
                Anchor = AnchorStyles.Bottom | AnchorStyles.Right,
            };
            BindText(_buttonReconnect, "重新连接", "Reconnect");
            _buttonReconnect.Click += ButtonReconnect_Click;

            _devicesBottomBar.Controls.Add(_linkReconfigure);
            _devicesBottomBar.Controls.Add(_buttonReconnect);
            _devicesBottomBar.Controls.Add(_buttonOK);
            _devicesBottomBar.Resize += (_, _) =>
            {
                _buttonOK.Location = new Point(_devicesBottomBar.ClientSize.Width - _buttonOK.Width, S(6));
                _buttonReconnect.Location = new Point(_buttonOK.Left - _buttonReconnect.Width - S(10), S(6));
            };

            page.Controls.Add(_matrixCard);
            page.Controls.Add(_keyCard);
            page.Controls.Add(_privilegeBannerCard);
            page.Controls.Add(_devicesBottomBar);
            page.Controls.Add(headerPanel);
            page.Resize += (_, _) => LayoutDevicesPage();

            return page;
        }

        private void LayoutDevicesPage()
        {
            if (_pageDevices == null || _matrixCard == null || _keyCard == null || _privilegeBannerCard == null)
            {
                return;
            }

            int w = _pageDevices.ClientSize.Width;
            int headerBottom = S(66);
            int gap = S(12);

            int matrixTop;
            if (_privilegeBannerCard.Visible)
            {
                _privilegeBannerCard.Location = new Point(0, headerBottom);
                _privilegeBannerCard.Size = new Size(w, S(60));
                matrixTop = _privilegeBannerCard.Bottom + gap;
            }
            else
            {
                matrixTop = headerBottom;
            }

            int keyH = _keyCardExpanded ? S(118) : S(44);
            int bottomBarTop = _pageDevices.ClientSize.Height - S(42);
            int keyTop = bottomBarTop - S(10) - keyH;
            _keyCard.Location = new Point(0, keyTop);
            _keyCard.Size = new Size(w, keyH);
            _keyBodyPanel.Visible = _keyCardExpanded;
            _keyChevronLabel.Text = _keyCardExpanded ? "▾" : "▸";

            int matrixH = Math.Max(S(180), keyTop - gap - matrixTop);
            _matrixCard.Location = new Point(0, matrixTop);
            _matrixCard.Size = new Size(w, matrixH);

            ArrangeMachines();
        }

        private void SetKeyCardExpanded(bool expanded)
        {
            if (_keyCardExpanded == expanded)
            {
                return;
            }

            _keyCardExpanded = expanded;
            LayoutDevicesPage();
        }

        private void ToggleKeyCardExpanded()
        {
            SetKeyCardExpanded(!_keyCardExpanded);
        }

        private void SetKeyVisible(bool visible)
        {
            _keyVisible = visible;
            _textBoxEnc.PasswordChar = visible ? (char)0 : '*';
            _buttonToggleKey.Text = visible ? Loc.T("隐藏", "Hide") : Loc.T("显示", "Show");
        }

        private void UpdateElevationStatusUi()
        {
            if (_privilegeBannerCard == null)
            {
                return;
            }

            bool elevated = Program.HasElevatedInputPrivilege();
            _privilegeBannerCard.Visible = !elevated;

            if (!elevated)
            {
                _privilegeTitleLabel.Text = Loc.T("当前为普通权限运行", "Running with standard privileges");
                _privilegeSubtitleLabel.Text = Loc.T("在客户端打开游戏、任务管理器等高权限窗口时可能无法点击操作", "Elevated windows (games, Task Manager) may block remote clicks or keys");
                _buttonRestartAsAdmin.Visible = true;
            }

            ApplyPrivilegeBannerTheme(ThemeManager.Current);
            _privilegeIconPanel.Invalidate();
            if (_pageDevices != null)
            {
                LayoutDevicesPage();
            }
        }

        private void ApplyPrivilegeBannerTheme(ThemePalette p)
        {
            if (_privilegeBannerCard == null)
            {
                return;
            }

            if (Program.HasElevatedInputPrivilege())
            {
                _privilegeBannerCard.CustomBackColor = p.SuccessBg;
                _privilegeBannerCard.CustomBorderColor = Color.FromArgb(p.IsDark ? 120 : 90, p.Success);
                _privilegeTitleLabel.ForeColor = p.Success;
                _privilegeSubtitleLabel.ForeColor = p.IsDark ? p.Text : p.MutedText;
            }
            else
            {
                _privilegeBannerCard.CustomBackColor = p.WarnBg;
                _privilegeBannerCard.CustomBorderColor = p.WarnBorder;
                _privilegeTitleLabel.ForeColor = p.Warn;
                _privilegeSubtitleLabel.ForeColor = p.IsDark ? p.Text : p.MutedText;
            }
        }

        private void UpdateConnectionSummaryUi()
        {
            int connected = 0;
            foreach (Machine m in machines)
            {
                if (m != null && !m.LocalHost && m.MachineEnabled &&
                    (m.StatusClient == SocketStatus.Connected || m.StatusServer == SocketStatus.Connected))
                {
                    connected++;
                }
            }

            bool invalidKey = SocketStuff.InvalidKeyFound;
            if (connected == _lastConnectedCount && invalidKey == _lastInvalidKeyState)
            {
                return;
            }

            _lastConnectedCount = connected;
            _lastInvalidKeyState = invalidKey;

            if (_devicesConnPill != null)
            {
                if (invalidKey)
                {
                    _devicesConnPill.Text = Loc.T("密钥不匹配 · 请核对密钥", "Key mismatch · Check key");
                }
                else if (connected > 0)
                {
                    _devicesConnPill.Text = Loc.F("已连接 {0} 台 · TCP 15100/15101", "{0} connected · TCP 15100/15101", connected);
                }
                else
                {
                    _devicesConnPill.Text = Loc.T("等待连接 · TCP 15100/15101", "Waiting · TCP 15100/15101");
                }

                ApplyConnectionSummaryTheme(ThemeManager.Current);
            }

            _sidebarStatusDot?.Invalidate();
        }

        private void ApplyConnectionSummaryTheme(ThemePalette p)
        {
            if (_devicesConnPill == null)
            {
                return;
            }

            if (_lastInvalidKeyState)
            {
                _devicesConnPill.BackColor = p.ErrorBg;
                _devicesConnPill.ForeColor = p.Error;
            }
            else if (_lastConnectedCount > 0)
            {
                _devicesConnPill.BackColor = p.SuccessBg;
                _devicesConnPill.ForeColor = p.Success;
            }
            else
            {
                _devicesConnPill.BackColor = p.CardBg;
                _devicesConnPill.ForeColor = p.MutedText;
            }
        }

        #endregion

        #region Page 2: 操控与剪贴板

        private Panel BuildControlsPage()
        {
            var page = new Panel
            {
                AutoScroll = true,
                BackColor = ThemeManager.Current.WindowBg,
            };
            page.HandleCreated += (_, _) => DwmHelper.ApplyDarkScrollBar(page.Handle, ThemeManager.Current.IsDark);

            _controlsStack = new Panel
            {
                Location = new Point(0, 0),
                BackColor = Color.Transparent,
            };

            var lblTitle = new Label
            {
                Font = ThemePalette.CreateUiFont(16f, FontStyle.Bold),
                AutoSize = true,
                Location = new Point(0, 0),
                BackColor = Color.Transparent,
            };
            BindText(lblTitle, "操控与剪贴板", "Controls & Clipboard");
            RegisterThemeBinding(p => lblTitle.ForeColor = p.Text);

            var lblSub = new Label
            {
                Font = ThemePalette.CreateUiFont(8.75f),
                AutoSize = true,
                Location = new Point(S(1), S(32)),
                BackColor = Color.Transparent,
            };
            BindText(lblSub, "调整鼠标跨屏行为、剪贴板与文件传输以及外观主题", "Configure mouse switching, clipboard/file sharing, appearance, and language");
            RegisterThemeBinding(p => lblSub.ForeColor = p.MutedText);

            // Group 1: Controls
            _cardControlsGroup = new FluentCard { CornerRadius = 10f };
            _comboEasyMouseOption = new FluentComboBox
            {
                Name = "comboBoxEasyMouseOption",
                Size = new Size(S(162), S(30)),
            };
            _comboEasyMouseOption.Items.AddRange(GetEasyMouseItems());
            _comboEasyMouseOption.SelectedIndexChanged += ComboBoxEasyMouseOption_SelectedIndexChanged;

            _toggleHideMouse = CreateToggle("切换后隐藏鼠标指针", "Hide cursor on switch", (_, _) =>
            {
                if (!loadingUi)
                {
                    Setting.Values.HideMouse = _toggleHideMouse.Checked;
                }
            });
            _toggleMoveRelatively = CreateToggle("相对移动鼠标", "Relative mouse movement", (_, _) =>
            {
                if (!loadingUi)
                {
                    Setting.Values.MoveMouseRelatively = _toggleMoveRelatively.Checked;
                }
            });
            _toggleCircle = CreateToggle("鼠标环绕", "Wrap mouse", (_, _) =>
            {
                if (!loadingUi && Setting.Values.MatrixCircle != _toggleCircle.Checked)
                {
                    Setting.Values.MatrixCircle = _toggleCircle.Checked;
                    MachineStuff.SendMachineMatrix();
                }
            });
            _toggleBlockCorners = CreateToggle("在屏幕角落阻止跨屏", "Block at screen corners", (_, _) =>
            {
                if (!loadingUi)
                {
                    Setting.Values.BlockMouseAtCorners = _toggleBlockCorners.Checked;
                }
            });
            _toggleDrawMouse = CreateToggle("绘制远程鼠标指针", "Draw remote cursor", (_, _) =>
            {
                if (!loadingUi)
                {
                    if (!(Setting.Values.DrawMouse = _toggleDrawMouse.Checked))
                    {
                        CustomCursor.ShowFakeMouseCursor(int.MinValue, int.MinValue);
                    }
                }
            });
            _toggleBlockScreenSaver = CreateToggle("阻止其他电脑启动屏保", "Block remote screen saver", (_, _) =>
            {
                if (!loadingUi)
                {
                    Setting.Values.BlockScreenSaver = _toggleBlockScreenSaver.Checked;
                }
            });

            PopulateSettingsCard(_cardControlsGroup, ("操控", "Mouse & Control"), new ((string, string), (string, string), Control, Action<Label>)[]
            {
                (("轻松鼠标跨屏方式", "Easy Mouse mode"), ("控制鼠标移出屏幕边缘时是否自动切换到另一台电脑", "Choose when moving past a screen edge switches PCs"), _comboEasyMouseOption, null),
                (("切换后隐藏鼠标指针", "Hide cursor on switch"), ("基于 Raw Input：切换后在移出位置隐藏或停留在边缘，不会拉回屏幕顶部", "Uses Raw Input to hide or park cursor at edge instead of jumping to top"), _toggleHideMouse, null),
                (("相对移动鼠标", "Relative mouse movement"), ("发送相对位移而非绝对坐标，适用于游戏视角或高 DPI 缩放差异环境", "Send deltas instead of absolute coordinates for games and mixed DPI"), _toggleMoveRelatively, null),
                (("鼠标环绕", "Wrap mouse"), ("从最右侧移出后回到最左侧屏幕", "Moving off the rightmost screen wraps back to the leftmost"), _toggleCircle, null),
                (("在屏幕角落阻止跨屏", "Block at screen corners"), ("防止操作窗口右上角关闭按钮时误切屏幕", "Avoid accidental switches near window close buttons"), _toggleBlockCorners, null),
                (("绘制远程鼠标指针", "Draw remote cursor"), ("控制无物理鼠标的副机时显示指针", "Show a cursor on PCs without a physical mouse attached"), _toggleDrawMouse, null),
                (("阻止其他电脑启动屏保", "Block remote screen saver"), ("保持已连接设备常亮待命", "Keep connected PCs awake"), _toggleBlockScreenSaver, lbl => _lblBlockScreenSaverTitle = lbl),
            });

            // Group 2: Clipboard & Files
            _cardClipboardGroup = new FluentCard { CornerRadius = 10f };
            _toggleShareClipboard = CreateToggle("共享剪贴板", "Share clipboard", (_, _) =>
            {
                if (loadingUi)
                {
                    return;
                }

                Setting.Values.ShareClipboard = _toggleShareClipboard.Checked;
                bool allowTransfer = Setting.Values.ShareClipboard && !Setting.Values.TransferFileIsGpoConfigured && !Setting.Values.ShareClipboardIsGpoConfigured;
                _toggleTransferFile.Enabled = allowTransfer;
                if (!Setting.Values.ShareClipboard)
                {
                    loadingUi = true;
                    _toggleTransferFile.Checked = false;
                    loadingUi = false;
                    Setting.Values.TransferFile = false;
                }
            });
            _toggleTransferFile = CreateToggle("传输文件（<100 MB）", "Transfer files (<100 MB)", (_, _) =>
            {
                if (loadingUi)
                {
                    return;
                }

                Setting.Values.TransferFile = _toggleTransferFile.Checked;
                Clipboard.HasSwitchedMachineSinceLastCopy = true;
            });
            _toggleClipNetStatus = CreateToggle("显示剪贴板与网络状态气泡提示", "Show clipboard & network tips", (_, _) =>
            {
                if (!loadingUi)
                {
                    Setting.Values.ShowClipNetStatus = _toggleClipNetStatus.Checked;
                }
            });

            PopulateSettingsCard(_cardClipboardGroup, ("剪贴板与文件", "Clipboard & Files"), new ((string, string), (string, string), Control, Action<Label>)[]
            {
                (("共享剪贴板", "Share clipboard"), ("跨电脑复制粘贴文本与截图；若共享失效，可点击「重新连接」", "Copy/paste text and images across PCs; click Reconnect if sync stalls"), _toggleShareClipboard, lbl => _lblShareClipboardTitle = lbl),
                (("传输文件（<100 MB）", "Transfer files (<100 MB)"), ("支持跨屏幕复制粘贴文件与拖拽传输（默认保存至 桌面\\DWB\\）", "Copy/paste or drag files across screens (saved to Desktop\\DWB\\)"), _toggleTransferFile, lbl => _lblTransferFileTitle = lbl),
                (("显示剪贴板与网络状态气泡提示", "Show clipboard & network tips"), ("在托盘区显示剪贴板同步与网络状态通知", "Show tray notifications for clipboard sync and network status"), _toggleClipNetStatus, null),
            });

            // Custom file transfer cache path row inside Clipboard & Files card.
            int cacheSepY = _cardClipboardGroup.Height - S(8);
            var cacheSep = new Panel
            {
                Location = new Point(S(18), cacheSepY),
                Size = new Size(S(600), 1),
            };
            RegisterThemeBinding(p => cacheSep.BackColor = p.Separator);

            _panelTransferCachePathRow = new Panel
            {
                Location = new Point(S(18), cacheSepY + 1),
                Size = new Size(S(600), S(90)),
                BackColor = Color.Transparent,
            };

            _lblTransferCachePathTitle = new Label
            {
                Font = ThemePalette.CreateUiFont(9.25f, FontStyle.Regular),
                AutoSize = true,
                Location = new Point(0, S(10)),
                BackColor = Color.Transparent,
            };
            BindText(_lblTransferCachePathTitle, "文件传输缓存路径", "File transfer cache path");
            RegisterThemeBinding(p => _lblTransferCachePathTitle.ForeColor = _lblTransferCachePathTitle.Enabled ? p.Text : p.DisabledText);

            _lblTransferCachePathSub = new Label
            {
                Font = ThemePalette.CreateUiFont(7.75f),
                AutoSize = false,
                Size = new Size(S(560), S(18)),
                Location = new Point(0, S(31)),
                AutoEllipsis = true,
                BackColor = Color.Transparent,
            };
            BindText(
                _lblTransferCachePathSub,
                "拖拽文件直接保存至此目录，剪贴板文件缓存于 ClipboardCache 子目录（留空使用默认 桌面\\DWB\\）",
                "Dragged files save here; clipboard file cache uses ClipboardCache subfolder (empty = Desktop\\DWB\\)");
            RegisterThemeBinding(p => _lblTransferCachePathSub.ForeColor = p.MutedText);

            _textBoxTransferCachePath = new FluentTextBox
            {
                Location = new Point(0, S(54)),
                Size = new Size(S(320), S(32)),
                Font = ThemePalette.CreateUiFont(8.75f),
            };
            BindPlaceholder(_textBoxTransferCachePath, "默认：桌面\\DWB\\", "Default: Desktop\\DWB\\");
            _textBoxTransferCachePath.InnerTextBox.Leave += (_, _) =>
            {
                if (!loadingUi)
                {
                    CommitTransferCachePathFromInput();
                }
            };
            _textBoxTransferCachePath.KeyDown += (_, e) =>
            {
                if (e.KeyCode == Keys.Enter)
                {
                    e.SuppressKeyPress = true;
                    CommitTransferCachePathFromInput();
                }
            };

            _buttonBrowseCachePath = new FluentButton
            {
                Variant = FluentButtonVariant.Secondary,
                Size = new Size(S(78), S(32)),
            };
            BindText(_buttonBrowseCachePath, "浏览...", "Browse...");
            _buttonBrowseCachePath.Click += (_, _) => BrowseTransferCachePath();

            _buttonOpenCachePath = new FluentButton
            {
                Variant = FluentButtonVariant.Subtle,
                Size = new Size(S(64), S(32)),
            };
            BindText(_buttonOpenCachePath, "打开", "Open");
            _buttonOpenCachePath.Click += (_, _) => OpenTransferCachePath();

            _buttonResetCachePath = new FluentButton
            {
                Variant = FluentButtonVariant.Subtle,
                Size = new Size(S(64), S(32)),
            };
            BindText(_buttonResetCachePath, "默认", "Reset");
            _buttonResetCachePath.Click += (_, _) => ResetTransferCachePath();

            _panelTransferCachePathRow.Controls.Add(_lblTransferCachePathTitle);
            _panelTransferCachePathRow.Controls.Add(_lblTransferCachePathSub);
            _panelTransferCachePathRow.Controls.Add(_textBoxTransferCachePath);
            _panelTransferCachePathRow.Controls.Add(_buttonBrowseCachePath);
            _panelTransferCachePathRow.Controls.Add(_buttonOpenCachePath);
            _panelTransferCachePathRow.Controls.Add(_buttonResetCachePath);

            _cardClipboardGroup.Controls.Add(cacheSep);
            _cardClipboardGroup.Controls.Add(_panelTransferCachePathRow);
            _cardClipboardGroup.Height = _panelTransferCachePathRow.Bottom + S(10);
            _cardClipboardGroup.Resize += (_, _) =>
            {
                int innerW = Math.Max(S(240), _cardClipboardGroup.ClientSize.Width - S(36));
                cacheSep.Width = innerW;
                _panelTransferCachePathRow.Width = innerW;
                _lblTransferCachePathSub.Width = innerW;

                int gap = S(6);
                _buttonResetCachePath.Location = new Point(innerW - _buttonResetCachePath.Width, S(54));
                _buttonOpenCachePath.Location = new Point(_buttonResetCachePath.Left - gap - _buttonOpenCachePath.Width, S(54));
                _buttonBrowseCachePath.Location = new Point(_buttonOpenCachePath.Left - gap - _buttonBrowseCachePath.Width, S(54));
                _textBoxTransferCachePath.Width = Math.Max(S(120), _buttonBrowseCachePath.Left - S(8));
            };

            // Group 3: System & Appearance
            _cardSystemGroup = new FluentCard { CornerRadius = 10f };
            _toggleLaunchAtStartup = CreateToggle("开机自动启动", "Launch at Windows startup", CheckBoxLaunchAtStartup_CheckedChanged);
            _toggleRunAsAdmin = CreateToggle("启动时自动以管理员身份运行", "Run as administrator on startup", CheckBoxRunAsAdmin_CheckedChanged);
            _toggleUseService = CreateToggle("服务模式（支持 UAC 弹窗与锁屏控制）", "Service mode (UAC & Lock Screen)", CheckBoxUseService_CheckedChanged);
            _toggleUseService.Enabled = !Setting.Values.AllowServiceModeIsGpoConfigured;
            _toggleDebugMode = CreateToggle("调试模式（性能监控）", "Debug mode (performance monitor)", (_, _) =>
            {
                if (loadingUi)
                {
                    return;
                }

                bool enabled = _toggleDebugMode.Checked;
                Setting.Values.DebugMode = enabled;
                UpdateDebugModeUi(enabled);
                if (!enabled)
                {
                    FrmDebugOverlay.CloseOverlay();
                }
            });
            _segThemeMode = new FluentSegmentedControl
            {
                Size = new Size(S(216), S(30)),
                UseCardActiveStyle = true,
            };
            BindSegmented(
                _segThemeMode,
                () => new[] { Loc.T("跟随系统", "System"), Loc.T("浅色", "Light"), Loc.T("深色", "Dark") },
                () => Loc.T("界面主题", "Theme"));
            _segThemeMode.SelectedIndexChanged += (_, _) =>
            {
                if (loadingUi)
                {
                    return;
                }

                AppThemeMode mode = _segThemeMode.SelectedIndex switch
                {
                    1 => AppThemeMode.Light,
                    2 => AppThemeMode.Dark,
                    _ => AppThemeMode.System,
                };
                ThemeManager.SetMode(mode, persist: true);
            };

            _segLanguage = new FluentSegmentedControl
            {
                Size = new Size(S(216), S(30)),
                UseCardActiveStyle = true,
            };
            BindSegmented(
                _segLanguage,
                () => new[] { Loc.T("跟随系统", "System"), "中文", "English" },
                () => Loc.T("界面语言", "Language"));
            _segLanguage.SelectedIndexChanged += (_, _) =>
            {
                if (loadingUi)
                {
                    return;
                }

                AppLanguage lang = _segLanguage.SelectedIndex switch
                {
                    1 => AppLanguage.ZhCn,
                    2 => AppLanguage.EnUs,
                    _ => AppLanguage.System,
                };
                LanguageManager.SetLanguage(lang, persist: true);
            };

            PopulateSettingsCard(_cardSystemGroup, ("系统与外观", "System & Appearance"), new ((string, string), (string, string), Control, Action<Label>)[]
            {
                (("开机自动启动", "Launch at Windows startup"), ("登录 Windows 时自动启动；管理员或服务模式下自动免 UAC 静默启动", "Start automatically with Windows; elevates silently in Admin or Service mode"), _toggleLaunchAtStartup, null),
                (("启动时自动以管理员身份运行", "Run as administrator on startup"), ("确保游戏、任务管理器等高权限窗口可跨屏正常操作", "Allows controlling elevated windows such as games and Task Manager"), _toggleRunAsAdmin, null),
                (("服务模式（支持 UAC 弹窗与锁屏控制）", "Service mode (UAC & Lock Screen)"), ("以 SYSTEM 系统服务运行，可跨屏点击 UAC 弹窗与锁屏界面（自动保留配对密钥）", "Run as SYSTEM via Windows service to click UAC prompts and Lock Screen (keeps pairing key)"), _toggleUseService, null),
                (("调试模式（性能监控）", "Debug mode (performance monitor)"), ("启用网络延迟 RTT、接收堆积与吞吐率实时诊断（关闭时零开销）", "Monitor live RTT, RX backlog, and throughput (zero overhead when off)"), _toggleDebugMode, null),
                (("界面主题", "Theme"), ("立即切换桌无界窗口、向导与菜单的浅色/深色外观", "Switch light/dark appearance across windows, wizard, and menus"), _segThemeMode, null),
                (("界面语言", "Language"), ("立即切换简体中文与英文界面", "Switch immediately between Chinese and English"), _segLanguage, null),
            });

            _controlsStack.Controls.Add(lblTitle);
            _controlsStack.Controls.Add(lblSub);
            _controlsStack.Controls.Add(_cardControlsGroup);
            _controlsStack.Controls.Add(_cardClipboardGroup);
            _controlsStack.Controls.Add(_cardSystemGroup);
            page.Controls.Add(_controlsStack);
            page.Resize += (_, _) => LayoutControlsPage();

            return page;
        }

        private void LayoutControlsPage()
        {
            if (_pageControls == null || _controlsStack == null)
            {
                return;
            }

            int scrollReserve = _pageControls.VerticalScroll.Visible ? SystemInformation.VerticalScrollBarWidth + S(8) : S(8);
            int w = Math.Max(S(460), _pageControls.ClientSize.Width - scrollReserve);
            int y = S(64);
            int gap = S(14);

            _cardControlsGroup.Location = new Point(0, y);
            _cardControlsGroup.Width = w;
            y = _cardControlsGroup.Bottom + gap;

            _cardClipboardGroup.Location = new Point(0, y);
            _cardClipboardGroup.Width = w;
            y = _cardClipboardGroup.Bottom + gap;

            _cardSystemGroup.Location = new Point(0, y);
            _cardSystemGroup.Width = w;
            y = _cardSystemGroup.Bottom + S(18);

            _controlsStack.Size = new Size(w, y);
        }

        #endregion

        #region Page 3: 快捷键

        private Panel BuildHotkeysPage()
        {
            var page = new Panel { BackColor = ThemeManager.Current.WindowBg };

            var lblTitle = new Label
            {
                Font = ThemePalette.CreateUiFont(16f, FontStyle.Bold),
                AutoSize = true,
                Location = new Point(0, 0),
                BackColor = Color.Transparent,
            };
            BindText(lblTitle, "快捷键", "Hotkeys");
            RegisterThemeBinding(p => lblTitle.ForeColor = p.Text);

            var lblSub = new Label
            {
                Font = ThemePalette.CreateUiFont(8.75f),
                AutoSize = true,
                Location = new Point(S(1), S(32)),
                BackColor = Color.Transparent,
            };
            BindText(lblSub, "配置用于快速切换设备、锁定电脑与重连的全局快捷键", "Configure global shortcuts to switch PCs, lock, and reconnect");
            RegisterThemeBinding(p => lblSub.ForeColor = p.MutedText);

            _cardHotkeys = new FluentCard
            {
                CornerRadius = 10f,
                Location = new Point(0, S(66)),
            };

            _segSwitchMachine = new FluentSegmentedControl
            {
                Size = new Size(S(336), S(30)),
                UseCardActiveStyle = true,
            };
            BindSegmented(
                _segSwitchMachine,
                () => new[] { "Ctrl+Alt+F1~F4", "1~4", DisabledText },
                () => Loc.T("切换目标电脑快捷键", "Switch PC hotkey"));
            _segSwitchMachine.SelectedIndexChanged += (_, _) =>
            {
                if (loadingUi)
                {
                    return;
                }

                Setting.Values.HotKeySwitchMachine = _segSwitchMachine.SelectedIndex switch
                {
                    0 => (int)VK.F1,
                    1 => '1',
                    _ => 0,
                };
            };

            _comboLockMachine = CreateHotkeyCombo("comboBoxLockMachine", (_, _) =>
            {
                if (!loadingUi)
                {
                    Setting.Values.HotKeyLockMachine = ComboTextToHotkey(_comboLockMachine.Text, Setting.Values.HotKeyLockMachine);
                    Setting.Values.SaveSettings();
                }
            });
            _comboReconnect = CreateHotkeyCombo("comboBoxReconnect", (_, _) =>
            {
                if (!loadingUi)
                {
                    Setting.Values.HotKeyReconnect = ComboTextToHotkey(_comboReconnect.Text, Setting.Values.HotKeyReconnect);
                    Setting.Values.SaveSettings();
                }
            });
            _comboToggleEasyMouse = CreateHotkeyCombo("comboBoxEasyMouse", (_, _) =>
            {
                if (!loadingUi)
                {
                    Setting.Values.HotKeyToggleEasyMouse = ComboTextToHotkey(_comboToggleEasyMouse.Text, Setting.Values.HotKeyToggleEasyMouse);
                    Setting.Values.SaveSettings();
                }
            });
            _comboSwitch2AllPC = CreateHotkeyCombo("comboBoxSwitchToAllPC", (_, _) =>
            {
                if (!loadingUi)
                {
                    Setting.Values.HotKeySwitch2AllPC = ComboTextToHotkey(_comboSwitch2AllPC.Text, Setting.Values.HotKeySwitch2AllPC);
                    Setting.Values.SaveSettings();
                }
            });

            PopulateSettingsCard(_cardHotkeys, ("全局快捷键", "Global Hotkeys"), new ((string, string), (string, string), Control, Action<Label>)[]
            {
                (("切换目标电脑", "Switch target PC"), ("按快捷键直接将光标与键盘焦点跳转至指定电脑", "Jump cursor and keyboard focus directly to a PC"), _segSwitchMachine, null),
                (("锁定所有电脑（双击）", "Lock all PCs (double-press)"), ("连续按两次此快捷键可同时锁定所有已连接电脑", "Press twice quickly to lock all connected computers"), WrapHotkeyPrefix(_comboLockMachine), null),
                (("重新连接其他电脑", "Reconnect peers"), ("当连接意外断开时，快速尝试重新建立连接", "Quickly retry connections after a drop"), WrapHotkeyPrefix(_comboReconnect), null),
                (("切换轻松鼠标", "Toggle Easy Mouse"), ("快速在启用与禁用轻松鼠标自动跨屏之间切换", "Toggle automatic edge switching on or off"), WrapHotkeyPrefix(_comboToggleEasyMouse), null),
                (("切换多播模式（同步控制全部电脑）", "Toggle broadcast mode (all PCs)"), ("开启后键鼠输入将同时发送到所有已连接电脑", "Send input to all connected computers at once"), WrapHotkeyPrefix(_comboSwitch2AllPC), null),
            });

            var lblNote = new Label
            {
                Font = ThemePalette.CreateUiFont(8f),
                AutoSize = true,
                BackColor = Color.Transparent,
            };
            BindText(lblNote, "提示：若与其他软件热键冲突，可选择「禁用」或更换为不冲突的字母键。", "Tip: Choose \"Disabled\" or another letter if a hotkey conflicts with another app.");
            RegisterThemeBinding(p => lblNote.ForeColor = p.MutedText);

            page.Controls.Add(lblTitle);
            page.Controls.Add(lblSub);
            page.Controls.Add(_cardHotkeys);
            page.Controls.Add(lblNote);
            page.Resize += (_, _) => LayoutHotkeysPage();
            page.Tag = lblNote;

            return page;
        }

        private void LayoutHotkeysPage()
        {
            if (_pageHotkeys == null || _cardHotkeys == null)
            {
                return;
            }

            _cardHotkeys.Width = _pageHotkeys.ClientSize.Width;
            if (_pageHotkeys.Tag is Label lblNote)
            {
                lblNote.Location = new Point(S(2), _cardHotkeys.Bottom + S(12));
            }
        }

        private Control WrapHotkeyPrefix(FluentComboBox combo)
        {
            var host = new Panel
            {
                Size = new Size(S(176), S(30)),
                BackColor = Color.Transparent,
            };
            var lblPrefix = new Label
            {
                Text = "Ctrl + Alt +",
                Font = ThemePalette.CreateMonoFont(8.5f),
                AutoSize = false,
                Size = new Size(S(82), S(30)),
                Location = new Point(0, 0),
                TextAlign = ContentAlignment.MiddleRight,
                BackColor = Color.Transparent,
            };
            RegisterThemeBinding(p => lblPrefix.ForeColor = p.MutedText);
            combo.Location = new Point(S(88), 0);
            combo.Size = new Size(S(88), S(30));
            host.Controls.Add(lblPrefix);
            host.Controls.Add(combo);
            return host;
        }

        #endregion

        #region Page 4: 网络与 IP

        private Panel BuildNetworkPage()
        {
            var page = new Panel
            {
                AutoScroll = true,
                BackColor = ThemeManager.Current.WindowBg,
            };
            page.HandleCreated += (_, _) => DwmHelper.ApplyDarkScrollBar(page.Handle, ThemeManager.Current.IsDark);

            _networkStack = new Panel
            {
                Location = new Point(0, 0),
                BackColor = Color.Transparent,
            };

            var lblTitle = new Label
            {
                Font = ThemePalette.CreateUiFont(16f, FontStyle.Bold),
                AutoSize = true,
                Location = new Point(0, 0),
                BackColor = Color.Transparent,
            };
            BindText(lblTitle, "网络与 IP", "Network & IP");
            RegisterThemeBinding(p => lblTitle.ForeColor = p.Text);

            var lblSub = new Label
            {
                Font = ThemePalette.CreateUiFont(8.75f),
                AutoSize = true,
                Location = new Point(S(1), S(32)),
                BackColor = Color.Transparent,
            };
            BindText(lblSub, "配置子网限制、远程 IP 验证与静态主机名映射规则", "Configure subnet rules, IP validation, and static hostname mappings");
            RegisterThemeBinding(p => lblSub.ForeColor = p.MutedText);

            // Group 1: Network policies
            _cardNetworkOptions = new FluentCard { CornerRadius = 10f };
            _toggleSameSubNet = CreateToggle("仅限同一子网", "Same subnet only", (_, _) =>
            {
                if (!loadingUi)
                {
                    Setting.Values.SameSubNetOnly = _toggleSameSubNet.Checked;
                }
            });
            _toggleReverseLookup = CreateToggle("验证远程计算机 IP 地址", "Validate remote PC IP", (_, _) =>
            {
                if (!loadingUi)
                {
                    Setting.Values.ReverseLookup = _toggleReverseLookup.Checked;
                }
            });
            _toggleAllowTcpPorts = CreateToggle("放行核心通信端口（TCP 15100/15101）", "Allow core ports in Firewall (TCP 15100/15101)", (_, _) =>
            {
                if (!loadingUi && !_updatingTcpFirewall)
                {
                    _ = ApplyTcpFirewallToggleAsync(_toggleAllowTcpPorts.Checked);
                }
            });
            _toggleAllowIcmpPing = CreateToggle("允许局域网 Ping 检测（ICMP）", "Allow LAN ping probes (ICMP)", (_, _) =>
            {
                if (!loadingUi && !_updatingIcmpFirewall)
                {
                    _ = ApplyIcmpFirewallToggleAsync(_toggleAllowIcmpPing.Checked);
                }
            });

            PopulateSettingsCard(_cardNetworkOptions, ("网络安全", "Network Security"), new ((string, string), (string, string), Control, Action<Label>)[]
            {
                (("仅限同一子网", "Same subnet only"), ("拒绝来自不同局域网子网的连接请求（跨网段或 VPN 使用时请关闭）", "Reject connections from other subnets (disable for VPN or routed LANs)"), _toggleSameSubNet, lbl => _lblSameSubNetTitle = lbl),
                (("验证远程计算机 IP 地址", "Validate remote PC IP"), ("通过反向解析校验远程计算机身份是否与 IP 匹配", "Verify remote machine identity against reverse DNS lookup"), _toggleReverseLookup, lbl => _lblReverseLookupTitle = lbl),
                (("放行核心通信端口（TCP 15100/15101）", "Allow core ports in Firewall (TCP 15100/15101)"), ("在 Windows 防火墙放行桌无界默认通信端口（解决公用网络或误拒弹窗导致连不上的问题，需管理员权限）", "Allow Desk without Borders inbound TCP ports in Windows Firewall to fix blocked connections (requires admin)"), _toggleAllowTcpPorts, lbl => _lblAllowTcpPortsTitle = lbl),
                (("允许局域网 Ping 检测（ICMP）", "Allow LAN ping probes (ICMP)"), ("放行本机 Windows 防火墙 ICMPv4 / ICMPv6 入站回显，供对端检测网络延迟（两端均需开启，需管理员权限）", "Allow inbound ICMPv4 / ICMPv6 echo in Windows Firewall for RTT monitoring (enable on both PCs; requires admin)"), _toggleAllowIcmpPing, lbl => _lblAllowIcmpPingTitle = lbl),
            });

            // Group 2: Name2IP mapping
            _cardName2Ip = new FluentCard
            {
                CornerRadius = 10f,
                Height = S(246),
            };

            _lblName2IpTitle = new Label
            {
                Font = ThemePalette.CreateUiFont(10f, FontStyle.Bold),
                AutoSize = true,
                Location = new Point(S(18), S(14)),
                BackColor = Color.Transparent,
            };
            BindText(_lblName2IpTitle, "计算机名 → IP 映射表", "Hostname → IP Mappings");
            RegisterThemeBinding(p => _lblName2IpTitle.ForeColor = Setting.Values.Name2IpIsGpoConfigured ? p.MutedText : p.Text);

            var lblFormat = new Label
            {
                Font = ThemePalette.CreateUiFont(8f),
                AutoSize = true,
                Location = new Point(S(18), S(36)),
                BackColor = Color.Transparent,
            };
            BindText(lblFormat, "格式：主机名 空格 IP（每行一条，例如：DESKTOP-PC 192.168.1.25）", "Format: HOSTNAME <space> IP (one per line, e.g., DESKTOP-PC 192.168.1.25)");
            RegisterThemeBinding(p => lblFormat.ForeColor = p.MutedText);

            _textBoxName2Ip = new FluentTextBox
            {
                Multiline = true,
                ScrollBars = ScrollBars.Vertical,
                Font = ThemePalette.CreateMonoFont(9.25f),
                Location = new Point(S(18), S(60)),
                Size = new Size(S(500), S(124)),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
            };
            BindPlaceholder(_textBoxName2Ip, "示例：\r\nOFFICE-PC 192.168.1.10\r\nLAPTOP-DEV 192.168.1.24", "Example:\r\nOFFICE-PC 192.168.1.10\r\nLAPTOP-DEV 192.168.1.24");
            _textBoxName2Ip.TextChanged += (_, _) =>
            {
                if (!loadingUi)
                {
                    _name2IpDirty = true;
                }
            };

            _buttonCopyMiniLog = new FluentButton
            {
                Variant = FluentButtonVariant.Secondary,
                Size = new Size(S(142), S(32)),
                Location = new Point(S(18), S(198)),
            };
            BindText(_buttonCopyMiniLog, "复制精简诊断日志", "Copy Diagnostics");
            _buttonCopyMiniLog.Click += ButtonCopyMiniLog_Click;

            _buttonSaveName2Ip = new FluentButton
            {
                Variant = FluentButtonVariant.Primary,
                Size = new Size(S(102), S(32)),
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
            };
            BindText(_buttonSaveName2Ip, "保存映射", "Save");
            _buttonSaveName2Ip.Click += ButtonSaveName2Ip_Click;

            _cardName2Ip.Controls.Add(_lblName2IpTitle);
            _cardName2Ip.Controls.Add(lblFormat);
            _cardName2Ip.Controls.Add(_textBoxName2Ip);
            _cardName2Ip.Controls.Add(_buttonCopyMiniLog);
            _cardName2Ip.Controls.Add(_buttonSaveName2Ip);
            _cardName2Ip.Resize += (_, _) =>
            {
                int innerW = Math.Max(S(200), _cardName2Ip.ClientSize.Width - S(36));
                _textBoxName2Ip.Width = innerW;
                _buttonSaveName2Ip.Location = new Point(_cardName2Ip.ClientSize.Width - S(18) - _buttonSaveName2Ip.Width, S(198));
            };

            // Optional GPO Policy Card
            _cardName2IpPolicy = new FluentCard
            {
                CornerRadius = 10f,
                Height = S(156),
                Visible = false,
            };

            var lblPolicyTitle = new Label
            {
                Font = ThemePalette.CreateUiFont(9.5f, FontStyle.Bold),
                AutoSize = true,
                Location = new Point(S(18), S(14)),
                BackColor = Color.Transparent,
            };
            BindText(lblPolicyTitle, "策略定义的计算机名与 IP 映射 [Managed]", "Policy-defined Hostname → IP Mappings [Managed]");
            RegisterThemeBinding(p => lblPolicyTitle.ForeColor = p.MutedText);

            _textBoxName2IpPolicy = new FluentTextBox
            {
                Multiline = true,
                ReadOnly = true,
                ScrollBars = ScrollBars.Vertical,
                Font = ThemePalette.CreateMonoFont(9f),
                Location = new Point(S(18), S(40)),
                Size = new Size(S(500), S(98)),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
            };

            _cardName2IpPolicy.Controls.Add(lblPolicyTitle);
            _cardName2IpPolicy.Controls.Add(_textBoxName2IpPolicy);
            _cardName2IpPolicy.Resize += (_, _) =>
            {
                _textBoxName2IpPolicy.Width = Math.Max(S(200), _cardName2IpPolicy.ClientSize.Width - S(36));
            };

            _networkStack.Controls.Add(lblTitle);
            _networkStack.Controls.Add(lblSub);
            _networkStack.Controls.Add(_cardNetworkOptions);
            _networkStack.Controls.Add(_cardName2Ip);
            _networkStack.Controls.Add(_cardName2IpPolicy);
            page.Controls.Add(_networkStack);
            page.Resize += (_, _) => LayoutNetworkPage();

            return page;
        }

        private void LayoutNetworkPage()
        {
            if (_pageNetwork == null || _networkStack == null)
            {
                return;
            }

            int scrollReserve = _pageNetwork.VerticalScroll.Visible ? SystemInformation.VerticalScrollBarWidth + S(8) : S(8);
            int w = Math.Max(S(460), _pageNetwork.ClientSize.Width - scrollReserve);
            int y = S(64);
            int gap = S(14);

            _cardNetworkOptions.Location = new Point(0, y);
            _cardNetworkOptions.Width = w;
            y = _cardNetworkOptions.Bottom + gap;

            _cardName2Ip.Location = new Point(0, y);
            _cardName2Ip.Width = w;
            y = _cardName2Ip.Bottom + gap;

            if (_cardName2IpPolicy.Visible)
            {
                _cardName2IpPolicy.Location = new Point(0, y);
                _cardName2IpPolicy.Width = w;
                y = _cardName2IpPolicy.Bottom + S(18);
            }
            else
            {
                y += S(10);
            }

            _networkStack.Size = new Size(w, y);
        }

        private async Task RefreshTcpFirewallToggleAsync()
        {
            if (_toggleAllowTcpPorts == null || IsDisposed || _updatingTcpFirewall)
            {
                return;
            }

            int basePort = Setting.Values.TcpPort;
            bool? state = await Task.Run(() =>
                FirewallHelper.TryGetDwbTcpInboundEnabled(basePort, out bool enabled, out _) ? (bool?)enabled : null);

            if (IsDisposed || _toggleAllowTcpPorts == null || _updatingTcpFirewall || !state.HasValue)
            {
                return;
            }

            _updatingTcpFirewall = true;
            try
            {
                _toggleAllowTcpPorts.Checked = state.Value;
            }
            finally
            {
                _updatingTcpFirewall = false;
            }
        }

        private async Task ApplyTcpFirewallToggleAsync(bool desired)
        {
            if (_toggleAllowTcpPorts == null || IsDisposed)
            {
                return;
            }

            _updatingTcpFirewall = true;
            _toggleAllowTcpPorts.Enabled = false;
            int basePort = Setting.Values.TcpPort;
            try
            {
                FirewallOperationResult res = await Task.Run(() => FirewallHelper.SetDwbTcpInboundEnabled(desired, basePort));
                bool? actual = await Task.Run(() =>
                    FirewallHelper.TryGetDwbTcpInboundEnabled(basePort, out bool cur, out _) ? (bool?)cur : null);

                if (IsDisposed || _toggleAllowTcpPorts == null)
                {
                    return;
                }

                _toggleAllowTcpPorts.Checked = actual ?? (res.Status == FirewallApplyStatus.Succeeded ? desired : !desired);

                switch (res.Status)
                {
                    case FirewallApplyStatus.Succeeded:
                        ShowTip(
                            ToolTipIcon.Info,
                            desired
                                ? Loc.F("已放行 Windows 防火墙核心通信端口（TCP {0}/{1}）。", "Allowed Windows Firewall inbound TCP ports ({0}/{1}).", basePort, basePort + 1)
                                : Loc.F("已禁用桌无界 Windows 防火墙 TCP {0}/{1} 入站规则。", "Disabled Windows Firewall inbound TCP rule ({0}/{1}).", basePort, basePort + 1),
                            4000);
                        break;

                    case FirewallApplyStatus.Canceled:
                        ShowTip(
                            ToolTipIcon.Info,
                            Loc.T("已取消管理员授权，防火墙规则未更改。", "Administrator prompt canceled. Firewall rule unchanged."),
                            3500);
                        break;

                    default:
                        ShowTip(
                            ToolTipIcon.Error,
                            string.IsNullOrWhiteSpace(res.ErrorMessage)
                                ? Loc.T("更新 Windows 防火墙 TCP 端口规则失败。", "Failed to update Windows Firewall TCP port rule.")
                                : res.ErrorMessage,
                            5000);
                        break;
                }
            }
            finally
            {
                if (!IsDisposed && _toggleAllowTcpPorts != null)
                {
                    _toggleAllowTcpPorts.Enabled = true;
                }

                _updatingTcpFirewall = false;
            }
        }

        private async Task RefreshIcmpFirewallToggleAsync()
        {
            if (_toggleAllowIcmpPing == null || IsDisposed || _updatingIcmpFirewall)
            {
                return;
            }

            bool? state = await Task.Run(() =>
                FirewallHelper.TryGetIcmpEchoInboundEnabled(out bool enabled, out _) ? (bool?)enabled : null);

            if (IsDisposed || _toggleAllowIcmpPing == null || _updatingIcmpFirewall || !state.HasValue)
            {
                return;
            }

            _updatingIcmpFirewall = true;
            try
            {
                _toggleAllowIcmpPing.Checked = state.Value;
            }
            finally
            {
                _updatingIcmpFirewall = false;
            }
        }

        private async Task ApplyIcmpFirewallToggleAsync(bool desired)
        {
            if (_toggleAllowIcmpPing == null || IsDisposed)
            {
                return;
            }

            _updatingIcmpFirewall = true;
            _toggleAllowIcmpPing.Enabled = false;
            try
            {
                FirewallOperationResult res = await Task.Run(() => FirewallHelper.SetIcmpEchoInboundEnabled(desired));
                bool? actual = await Task.Run(() =>
                    FirewallHelper.TryGetIcmpEchoInboundEnabled(out bool cur, out _) ? (bool?)cur : null);

                if (IsDisposed || _toggleAllowIcmpPing == null)
                {
                    return;
                }

                _toggleAllowIcmpPing.Checked = actual ?? (res.Status == FirewallApplyStatus.Succeeded ? desired : !desired);

                switch (res.Status)
                {
                    case FirewallApplyStatus.Succeeded:
                        ShowTip(
                            ToolTipIcon.Info,
                            desired
                                ? Loc.T("已启用 Windows 防火墙 ICMPv4 / ICMPv6 回显规则（请确认对端电脑也已开启）。", "Windows Firewall ICMPv4 / ICMPv6 echo rules enabled (ensure they are also enabled on remote PCs).")
                                : Loc.T("已关闭 Windows 防火墙 ICMPv4 / ICMPv6 回显规则。", "Windows Firewall ICMPv4 / ICMPv6 echo rules disabled."),
                            4000);
                        break;

                    case FirewallApplyStatus.Canceled:
                        ShowTip(
                            ToolTipIcon.Info,
                            Loc.T("已取消管理员授权，防火墙规则未更改。", "Administrator prompt canceled. Firewall rule unchanged."),
                            3500);
                        break;

                    default:
                        ShowTip(
                            ToolTipIcon.Error,
                            string.IsNullOrWhiteSpace(res.ErrorMessage)
                                ? Loc.T("更新 Windows 防火墙 ICMPv4 回显规则失败。", "Failed to update Windows Firewall ICMPv4 echo rule.")
                                : res.ErrorMessage,
                            5000);
                        break;
                }
            }
            finally
            {
                if (!IsDisposed && _toggleAllowIcmpPing != null)
                {
                    _toggleAllowIcmpPing.Enabled = true;
                }

                _updatingIcmpFirewall = false;
            }
        }

        #endregion

        #region Page 5: 关于

        private Panel BuildAboutPage()
        {
            var page = new Panel
            {
                AutoScroll = true,
                BackColor = ThemeManager.Current.WindowBg,
            };
            page.HandleCreated += (_, _) => DwmHelper.ApplyDarkScrollBar(page.Handle, ThemeManager.Current.IsDark);

            _aboutStack = new Panel
            {
                Location = new Point(0, 0),
                BackColor = Color.Transparent,
            };

            var lblTitle = new Label
            {
                Font = ThemePalette.CreateUiFont(16f, FontStyle.Bold),
                AutoSize = true,
                Location = new Point(0, 0),
                BackColor = Color.Transparent,
            };
            BindText(lblTitle, "关于", "About");
            RegisterThemeBinding(p => lblTitle.ForeColor = p.Text);

            // Hero Card
            _cardAboutHero = new FluentCard
            {
                CornerRadius = 10f,
                Height = S(138),
            };

            var heroTile = new Panel
            {
                Location = new Point(S(22), S(24)),
                Size = new Size(S(56), S(56)),
                BackColor = Color.Transparent,
            };
            heroTile.Paint += (_, e) =>
            {
                DwbIconFactory.DrawInfinityAppTile(e.Graphics, new RectangleF(0, 0, heroTile.Width, heroTile.Height));
            };

            var lblAppName = new Label
            {
                Font = ThemePalette.CreateUiFont(14f, FontStyle.Bold),
                AutoSize = true,
                Location = new Point(S(94), S(20)),
                BackColor = Color.Transparent,
            };
            BindText(lblAppName, "桌无界 (Desk without Borders)", "Desk without Borders");
            RegisterThemeBinding(p => lblAppName.ForeColor = p.Text);

            var lblAppMeta = new Label
            {
                Font = ThemePalette.CreateUiFont(9f),
                AutoSize = true,
                Location = new Point(S(95), S(48)),
                BackColor = Color.Transparent,
            };
            BindText(
                lblAppMeta,
                $"版本 v{Application.ProductVersion} · 作者 / 维护者：imsancn",
                $"Version v{Application.ProductVersion} · Maintainer: imsancn");
            RegisterThemeBinding(p => lblAppMeta.ForeColor = p.MutedText);

            var linkRepo = new LinkLabel
            {
                Text = RepoUrl,
                Font = ThemePalette.CreateUiFont(8.75f),
                AutoSize = true,
                LinkBehavior = LinkBehavior.HoverUnderline,
                Location = new Point(S(95), S(70)),
                BackColor = Color.Transparent,
            };
            linkRepo.LinkClicked += (_, _) =>
            {
                try
                {
                    Process.Start(new ProcessStartInfo(RepoUrl) { UseShellExecute = true });
                }
                catch (Exception ex)
                {
                    Logger.Log(ex);
                }
            };
            RegisterThemeBinding(p =>
            {
                linkRepo.LinkColor = p.Accent;
                linkRepo.ActiveLinkColor = p.AccentHover;
                linkRepo.VisitedLinkColor = p.Accent;
            });

            var badges = new[] { "ECDH P-256 + HKDF", "AES-256-GCM", "PBKDF2-SHA512 (100k)", "GPL-3.0 License" };
            int bx = S(95);
            foreach (string badgeText in badges)
            {
                Label badge = CreatePillLabel(badgeText, ThemePalette.CreateUiFont(7.25f, FontStyle.Bold));
                Size measured = TextRenderer.MeasureText(badgeText, badge.Font, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
                badge.Size = new Size(measured.Width + S(16), S(22));
                badge.Location = new Point(bx, S(98));
                bool isLicense = badgeText == "GPL-3.0 License";
                RegisterThemeBinding(p =>
                {
                    badge.BackColor = isLicense ? p.SuccessBg : p.AccentSoft;
                    badge.ForeColor = isLicense ? p.Success : p.Accent;
                });
                _cardAboutHero.Controls.Add(badge);
                bx += badge.Width + S(8);
            }

            _cardAboutHero.Controls.Add(heroTile);
            _cardAboutHero.Controls.Add(lblAppName);
            _cardAboutHero.Controls.Add(lblAppMeta);
            _cardAboutHero.Controls.Add(linkRepo);

            // System & Attribution Info Card
            _cardAboutInfo = new FluentCard
            {
                CornerRadius = 10f,
                Height = S(238),
            };

            string settingsPath = Path.Combine(
                Microsoft.PowerToys.Settings.UI.Library.Utilities.Helper.LocalApplicationDataFolder(),
                "DWB",
                "settings.json");

            var infoRows = new[]
            {
                (("配置文件", "Config File"), (settingsPath, settingsPath)),
                (("通信端口", "Ports"), ("TCP 15100（剪贴板 / 文件） · TCP 15101（键鼠控制 / IP 配对）", "TCP 15100 (Clipboard / Files) · TCP 15101 (Input / IP Pairing)")),
                (("运行组件", "Components"), ("DWB.exe / DWBHelper.exe / DWBService.exe", "DWB.exe / DWBHelper.exe / DWBService.exe")),
                (("维护脚本", "Scripts"), ("install-service.ps1 / uninstall.ps1", "install-service.ps1 / uninstall.ps1")),
                (("上游致谢", "Credits"), ("Truong Do 及 Microsoft PowerToys Mouse Without Borders (9c158304)", "Truong Do & Microsoft PowerToys Mouse Without Borders (9c158304)")),
            };

            int ry = S(16);
            var infoValLabels = new List<Label>();
            for (int i = 0; i < infoRows.Length; i++)
            {
                var lblKey = new Label
                {
                    Font = ThemePalette.CreateUiFont(8.75f, FontStyle.Bold),
                    AutoSize = false,
                    Size = new Size(S(88), S(24)),
                    Location = new Point(S(20), ry),
                    TextAlign = ContentAlignment.MiddleLeft,
                    BackColor = Color.Transparent,
                };
                BindText(lblKey, infoRows[i].Item1.Item1, infoRows[i].Item1.Item2);
                RegisterThemeBinding(p => lblKey.ForeColor = p.MutedText);

                var lblVal = new Label
                {
                    Font = i == 0 || i == 2 || i == 3 ? ThemePalette.CreateMonoFont(8.5f) : ThemePalette.CreateUiFont(8.75f),
                    AutoSize = false,
                    Size = new Size(S(460), S(24)),
                    Location = new Point(S(114), ry),
                    TextAlign = ContentAlignment.MiddleLeft,
                    AutoEllipsis = true,
                    Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
                    BackColor = Color.Transparent,
                };
                BindText(lblVal, infoRows[i].Item2.Item1, infoRows[i].Item2.Item2);
                RegisterThemeBinding(p => lblVal.ForeColor = p.Text);
                infoValLabels.Add(lblVal);

                _cardAboutInfo.Controls.Add(lblKey);
                _cardAboutInfo.Controls.Add(lblVal);

                if (i < infoRows.Length - 1)
                {
                    int lineY = ry + S(30);
                    var sep = new Panel
                    {
                        Location = new Point(S(20), lineY),
                        Size = new Size(S(540), 1),
                        Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
                    };
                    RegisterThemeBinding(p => sep.BackColor = p.Separator);
                    _cardAboutInfo.Controls.Add(sep);
                }

                ry += S(38);
            }

            var btnAboutDetails = new FluentButton
            {
                Variant = FluentButtonVariant.Secondary,
                Size = new Size(S(184), S(32)),
                Location = new Point(S(20), ry + S(6)),
            };
            BindText(btnAboutDetails, "查看贡献者与协议详情", "Contributors & License");
            btnAboutDetails.Click += (_, _) =>
            {
                using var dlg = new FrmAbout();
                dlg.ShowDialog(this);
            };
            _buttonCheckUpdate = new FluentButton
            {
                Variant = FluentButtonVariant.Primary,
                Size = new Size(S(136), S(32)),
                Location = new Point(btnAboutDetails.Right + S(10), ry + S(6)),
            };
            RegisterLanguageBinding(() =>
            {
                if (!_checkingUpdates)
                {
                    _buttonCheckUpdate.Text = Loc.T("检查更新", "Check for Updates");
                }
            });
            _buttonCheckUpdate.Text = Loc.T("检查更新", "Check for Updates");
            _buttonCheckUpdate.Click += async (_, _) => await CheckForUpdatesAsync();

            _cardAboutInfo.Controls.Add(btnAboutDetails);
            _cardAboutInfo.Controls.Add(_buttonCheckUpdate);
            _cardAboutInfo.Height = ry + S(52);
            _cardAboutInfo.Resize += (_, _) =>
            {
                int valW = Math.Max(S(180), _cardAboutInfo.ClientSize.Width - S(130));
                foreach (Label lbl in infoValLabels)
                {
                    lbl.Width = valW;
                }
            };

            _aboutStack.Controls.Add(lblTitle);
            _aboutStack.Controls.Add(_cardAboutHero);
            _aboutStack.Controls.Add(_cardAboutInfo);
            page.Controls.Add(_aboutStack);
            page.Resize += (_, _) => LayoutAboutPage();

            return page;
        }

        private void LayoutAboutPage()
        {
            if (_pageAbout == null || _aboutStack == null)
            {
                return;
            }

            int scrollReserve = _pageAbout.VerticalScroll.Visible ? SystemInformation.VerticalScrollBarWidth + S(8) : S(8);
            int w = Math.Max(S(460), _pageAbout.ClientSize.Width - scrollReserve);
            int y = S(46);

            _cardAboutHero.Location = new Point(0, y);
            _cardAboutHero.Width = w;
            y = _cardAboutHero.Bottom + S(14);

            _cardAboutInfo.Location = new Point(0, y);
            _cardAboutInfo.Width = w;
            y = _cardAboutInfo.Bottom + S(18);

            _aboutStack.Size = new Size(w, y);
        }

        private async Task CheckForUpdatesAsync()
        {
            if (_checkingUpdates || _buttonCheckUpdate == null || IsDisposed)
            {
                return;
            }

            _checkingUpdates = true;
            _buttonCheckUpdate.Enabled = false;
            _buttonCheckUpdate.Text = Loc.T("正在检查...", "Checking...");
            try
            {
                UpdateCheckResult res = await UpdateChecker.CheckLatestReleaseAsync(Application.ProductVersion);
                if (IsDisposed)
                {
                    return;
                }

                switch (res.Status)
                {
                    case UpdateCheckStatus.UpToDate:
                        ShowTip(
                            ToolTipIcon.Info,
                            Loc.F("当前已是最新版本（v{0}）。", "You are already on the latest version (v{0}).", res.CurrentVersion),
                            4000);
                        break;

                    case UpdateCheckStatus.UpdateAvailable:
                    {
                        string msg = string.IsNullOrWhiteSpace(res.ReleaseNotesSnippet)
                            ? Loc.F("发现新版本 v{0}（当前 v{1}）。\r\n是否打开 GitHub 发布页面下载？", "New version v{0} is available (current v{1}).\r\nOpen the GitHub release page to download?", res.LatestVersion, res.CurrentVersion)
                            : Loc.F("发现新版本 v{0}（当前 v{1}）。\r\n\r\n{2}\r\n\r\n是否打开 GitHub 发布页面下载？", "New version v{0} is available (current v{1}).\r\n\r\n{2}\r\n\r\nOpen the GitHub release page to download?", res.LatestVersion, res.CurrentVersion, res.ReleaseNotesSnippet);
                        if (MessageBox.Show(msg, Loc.AppName, MessageBoxButtons.YesNo, MessageBoxIcon.Information) == DialogResult.Yes)
                        {
                            try
                            {
                                Process.Start(new ProcessStartInfo(res.ReleaseUrl) { UseShellExecute = true });
                            }
                            catch (Exception ex)
                            {
                                Logger.Log(ex);
                            }
                        }

                        break;
                    }

                    default:
                        ShowTip(
                            ToolTipIcon.Warning,
                            Loc.F("检查更新失败：{0}", "Update check failed: {0}", res.ErrorMessage ?? "Network error"),
                            5000);
                        break;
                }
            }
            finally
            {
                _checkingUpdates = false;
                if (!IsDisposed && _buttonCheckUpdate != null)
                {
                    _buttonCheckUpdate.Enabled = true;
                    _buttonCheckUpdate.Text = Loc.T("检查更新", "Check for Updates");
                }
            }
        }

        #endregion

        #region Fluent UI Building Helpers

        private FluentToggleSwitch CreateToggle(string zhLabel, string enLabel, EventHandler changed)
        {
            var toggle = new FluentToggleSwitch
            {
                OptionLabel = Loc.T(zhLabel, enLabel),
                Size = new Size(S(46), S(24)),
            };
            RegisterLanguageBinding(() => toggle.OptionLabel = Loc.T(zhLabel, enLabel));
            if (changed != null)
            {
                toggle.CheckedChanged += changed;
            }

            return toggle;
        }

        private void ApplyDarkScrollBars(bool dark)
        {
            if (_pageControls != null && _pageControls.IsHandleCreated)
            {
                DwmHelper.ApplyDarkScrollBar(_pageControls.Handle, dark);
            }

            if (_pageNetwork != null && _pageNetwork.IsHandleCreated)
            {
                DwmHelper.ApplyDarkScrollBar(_pageNetwork.Handle, dark);
            }

            if (_pageAbout != null && _pageAbout.IsHandleCreated)
            {
                DwmHelper.ApplyDarkScrollBar(_pageAbout.Handle, dark);
            }

            if (_pageDebug != null && _pageDebug.IsHandleCreated)
            {
                DwmHelper.ApplyDarkScrollBar(_pageDebug.Handle, dark);
            }

            if (_rtbLogs != null && _rtbLogs.IsHandleCreated)
            {
                DwmHelper.ApplyDarkScrollBar(_rtbLogs.Handle, dark);
            }
        }

        #region Page 5: 运行日志

        private Panel BuildLogsPage()
        {
            var page = new Panel
            {
                BackColor = ThemeManager.Current.WindowBg,
            };

            _logsHeaderPanel = new Panel
            {
                Location = new Point(0, 0),
                Height = S(58),
                BackColor = Color.Transparent,
            };

            var lblTitle = new Label
            {
                Font = ThemePalette.CreateUiFont(16f, FontStyle.Bold),
                AutoSize = true,
                Location = new Point(0, 0),
                BackColor = Color.Transparent,
            };
            BindText(lblTitle, "运行日志", "Logs");
            RegisterThemeBinding(p => lblTitle.ForeColor = p.Text);

            var lblSub = new Label
            {
                Font = ThemePalette.CreateUiFont(8.75f),
                AutoSize = true,
                Location = new Point(S(1), S(32)),
                BackColor = Color.Transparent,
            };
            BindText(lblSub, "查看本机运行日志与异常记录（支持筛选、搜索与实时刷新）", "View local logs and exceptions with filtering, search, and auto-refresh");
            RegisterThemeBinding(p => lblSub.ForeColor = p.MutedText);

            _buttonLogOpenFolder = new FluentButton
            {
                Variant = FluentButtonVariant.Subtle,
                Size = new Size(S(96), S(32)),
            };
            BindText(_buttonLogOpenFolder, "打开目录", "Open Folder");
            _buttonLogOpenFolder.Click += (_, _) =>
            {
                try
                {
                    string dir = LogViewerService.GetLogDirectory();
                    if (!string.IsNullOrEmpty(dir))
                    {
                        Directory.CreateDirectory(dir);
                        Process.Start(new ProcessStartInfo("explorer.exe", $"\"{dir}\"") { UseShellExecute = true });
                    }
                }
                catch (Exception ex)
                {
                    Logger.Log(ex);
                    Common.ShowToolTip(Loc.F("无法打开日志目录：{0}", "Unable to open log folder: {0}", ex.Message), 4000, ToolTipIcon.Warning, false);
                }
            };

            _buttonLogCopy = new FluentButton
            {
                Variant = FluentButtonVariant.Secondary,
                Size = new Size(S(90), S(32)),
            };
            BindText(_buttonLogCopy, "复制日志", "Copy Logs");
            _buttonLogCopy.Click += (_, _) =>
            {
                string text = LogViewerService.FormatPlainText(_filteredLogs);
                if (string.IsNullOrEmpty(text))
                {
                    Common.ShowToolTip(Loc.T("当前没有可复制的日志记录。", "No log entries to copy."), 2500, ToolTipIcon.Info, false);
                    return;
                }

                try
                {
                    Clipboard.SetText(text);
                    Common.ShowToolTip(Loc.F("已复制 {0} 条日志到剪贴板。", "Copied {0} log entries to clipboard.", _filteredLogs.Count), 3000, ToolTipIcon.Info, false);
                }
                catch (Exception ex)
                {
                    Logger.Log(ex);
                }
            };

            _buttonLogRefresh = new FluentButton
            {
                Variant = FluentButtonVariant.Primary,
                Size = new Size(S(76), S(32)),
            };
            BindText(_buttonLogRefresh, "刷新", "Refresh");
            _buttonLogRefresh.Click += (_, _) => RefreshLogSourcesAndEntries(forceReload: true);

            _logsHeaderPanel.Controls.Add(lblTitle);
            _logsHeaderPanel.Controls.Add(lblSub);
            _logsHeaderPanel.Controls.Add(_buttonLogOpenFolder);
            _logsHeaderPanel.Controls.Add(_buttonLogCopy);
            _logsHeaderPanel.Controls.Add(_buttonLogRefresh);
            _logsHeaderPanel.Resize += (_, _) =>
            {
                int right = _logsHeaderPanel.ClientSize.Width;
                _buttonLogRefresh.Location = new Point(right - _buttonLogRefresh.Width, S(8));
                _buttonLogCopy.Location = new Point(_buttonLogRefresh.Left - _buttonLogCopy.Width - S(8), S(8));
                _buttonLogOpenFolder.Location = new Point(_buttonLogCopy.Left - _buttonLogOpenFolder.Width - S(8), S(8));
            };

            // Filter toolbar card
            _cardLogToolbar = new FluentCard
            {
                CornerRadius = 10f,
                Height = S(86),
            };

            _lblLogSource = new Label
            {
                Font = ThemePalette.CreateUiFont(8.5f, FontStyle.Bold),
                AutoSize = false,
                Size = new Size(S(56), S(28)),
                Location = new Point(S(14), S(11)),
                TextAlign = ContentAlignment.MiddleLeft,
                BackColor = Color.Transparent,
            };
            BindText(_lblLogSource, "日志源", "Source");
            RegisterThemeBinding(p => _lblLogSource.ForeColor = p.MutedText);

            _comboLogSource = new FluentComboBox
            {
                Location = new Point(S(72), S(11)),
                Size = new Size(S(260), S(30)),
            };
            _comboLogSource.SelectedIndexChanged += (_, _) =>
            {
                if (!_updatingLogSources)
                {
                    LoadSelectedLogSource(forceReload: true);
                }
            };

            _segLogLevel = new FluentSegmentedControl
            {
                Size = new Size(S(228), S(30)),
                SelectedIndex = 0,
            };
            BindSegmented(_segLogLevel, () => new[] { Loc.T("全部", "All"), Loc.T("错误", "Error"), Loc.T("警告", "Warn"), Loc.T("信息", "Info") });
            _segLogLevel.SelectedIndexChanged += (_, _) => ApplyLogFilters(scrollToEnd: true);

            _textLogSearch = new FluentTextBox
            {
                Location = new Point(S(14), S(46)),
                Size = new Size(S(420), S(30)),
            };
            BindPlaceholder(_textLogSearch, "搜索关键词、IP、异常堆栈...", "Search keywords, IP, stack trace...");

            _logSearchTimer = new System.Windows.Forms.Timer { Interval = 180 };
            _logSearchTimer.Tick += (_, _) =>
            {
                _logSearchTimer.Stop();
                ApplyLogFilters(scrollToEnd: true);
            };
            _textLogSearch.TextChanged += (_, _) =>
            {
                _logSearchTimer.Stop();
                _logSearchTimer.Start();
            };

            _lblLogAutoRefresh = new Label
            {
                Font = ThemePalette.CreateUiFont(8.5f),
                AutoSize = false,
                Size = new Size(S(84), S(26)),
                TextAlign = ContentAlignment.MiddleRight,
                BackColor = Color.Transparent,
            };
            BindText(_lblLogAutoRefresh, "自动刷新", "Auto-refresh");
            RegisterThemeBinding(p => _lblLogAutoRefresh.ForeColor = p.MutedText);

            _toggleLogAutoRefresh = CreateToggle("自动刷新日志", "Auto-refresh logs", null);
            _toggleLogAutoRefresh.Checked = true;

            _cardLogToolbar.Controls.Add(_lblLogSource);
            _cardLogToolbar.Controls.Add(_comboLogSource);
            _cardLogToolbar.Controls.Add(_segLogLevel);
            _cardLogToolbar.Controls.Add(_textLogSearch);
            _cardLogToolbar.Controls.Add(_lblLogAutoRefresh);
            _cardLogToolbar.Controls.Add(_toggleLogAutoRefresh);
            _cardLogToolbar.Resize += (_, _) => LayoutLogToolbar();

            // Log viewer card
            _cardLogViewer = new FluentCard
            {
                CornerRadius = 10f,
                Padding = new Padding(S(10), S(8), S(10), S(8)),
            };

            _rtbLogs = new RichTextBox
            {
                Dock = DockStyle.Fill,
                ReadOnly = true,
                BorderStyle = BorderStyle.None,
                WordWrap = false,
                DetectUrls = false,
                ScrollBars = RichTextBoxScrollBars.Both,
                HideSelection = false,
                BackColor = ThemeManager.Current.CardBg,
                ForeColor = ThemeManager.Current.Text,
            };
            _rtbLogs.HandleCreated += (_, _) => DwmHelper.ApplyDarkScrollBar(_rtbLogs.Handle, ThemeManager.Current.IsDark);
            _cardLogViewer.Controls.Add(_rtbLogs);

            _lblLogStatus = new Label
            {
                Text = Loc.T("来源: --", "Source: --"),
                Font = ThemePalette.CreateMonoFont(7.75f),
                AutoSize = false,
                Height = S(20),
                TextAlign = ContentAlignment.MiddleLeft,
                AutoEllipsis = true,
                BackColor = Color.Transparent,
            };
            RegisterThemeBinding(p => _lblLogStatus.ForeColor = p.MutedText);

            page.Controls.Add(_logsHeaderPanel);
            page.Controls.Add(_cardLogToolbar);
            page.Controls.Add(_cardLogViewer);
            page.Controls.Add(_lblLogStatus);
            page.Resize += (_, _) => LayoutLogsPage();

            return page;
        }

        private void LayoutLogToolbar()
        {
            if (_cardLogToolbar == null)
            {
                return;
            }

            int cw = _cardLogToolbar.ClientSize.Width;
            int pad = S(14);
            int row1Y = S(10);
            int row2Y = S(46);

            _segLogLevel.Location = new Point(Math.Max(pad, cw - pad - _segLogLevel.Width), row1Y);
            int row1CenterY = row1Y + (_segLogLevel.Height / 2);
            _lblLogSource.Location = new Point(pad, row1CenterY - (_lblLogSource.Height / 2));
            int comboLeft = _lblLogSource.Right + S(4);
            int comboW = Math.Max(S(140), _segLogLevel.Left - comboLeft - S(12));
            _comboLogSource.Location = new Point(comboLeft, row1CenterY - (_comboLogSource.Height / 2));
            _comboLogSource.Width = comboW;

            int row2CenterY = row2Y + (_textLogSearch.Height / 2);
            _toggleLogAutoRefresh.Location = new Point(Math.Max(pad, cw - pad - _toggleLogAutoRefresh.Width), row2CenterY - (_toggleLogAutoRefresh.Height / 2));
            _lblLogAutoRefresh.Location = new Point(_toggleLogAutoRefresh.Left - _lblLogAutoRefresh.Width - S(6), row2CenterY - (_lblLogAutoRefresh.Height / 2));
            int searchW = Math.Max(S(160), _lblLogAutoRefresh.Left - pad - S(12));
            _textLogSearch.Location = new Point(pad, row2Y);
            _textLogSearch.Width = searchW;
        }

        private void LayoutLogsPage()
        {
            if (_pageLogs == null || _logsHeaderPanel == null || _cardLogToolbar == null || _cardLogViewer == null || _lblLogStatus == null)
            {
                return;
            }

            int w = Math.Max(S(500), _pageLogs.ClientSize.Width);
            int h = Math.Max(S(320), _pageLogs.ClientSize.Height);
            int gap = S(10);

            _logsHeaderPanel.Location = new Point(0, 0);
            _logsHeaderPanel.Width = w;

            int y = S(64);
            _cardLogToolbar.Location = new Point(0, y);
            _cardLogToolbar.Size = new Size(w, S(86));
            LayoutLogToolbar();

            y += _cardLogToolbar.Height + gap;
            int statusH = S(20);
            int viewerH = Math.Max(S(140), h - y - statusH - S(6));
            _cardLogViewer.Location = new Point(0, y);
            _cardLogViewer.Size = new Size(w, viewerH);

            _lblLogStatus.Location = new Point(S(2), _cardLogViewer.Bottom + S(4));
            _lblLogStatus.Size = new Size(w - S(4), statusH);
        }

        private void RefreshLogSourcesAndEntries(bool forceReload)
        {
            if (_comboLogSource == null || IsDisposed)
            {
                return;
            }

            string prevFilePath = (_comboLogSource.SelectedItem as LogSourceItem)?.FilePath;
            bool prevWasMemory = (_comboLogSource.SelectedItem as LogSourceItem)?.IsMemory ?? false;
            bool hadSelection = _comboLogSource.SelectedItem != null;

            IReadOnlyList<LogSourceItem> sources = LogViewerService.ListSources();
            _updatingLogSources = true;
            try
            {
                _comboLogSource.BeginUpdate();
                _comboLogSource.Items.Clear();
                int targetIndex = 0;
                for (int i = 0; i < sources.Count; i++)
                {
                    _comboLogSource.Items.Add(sources[i]);
                    if (hadSelection)
                    {
                        if (prevWasMemory && sources[i].IsMemory)
                        {
                            targetIndex = i;
                        }
                        else if (!prevWasMemory && !sources[i].IsMemory && string.Equals(prevFilePath, sources[i].FilePath, StringComparison.OrdinalIgnoreCase))
                        {
                            targetIndex = i;
                        }
                    }
                }

                if (_comboLogSource.Items.Count > 0)
                {
                    _comboLogSource.SelectedIndex = targetIndex;
                }
            }
            finally
            {
                _comboLogSource.EndUpdate();
                _updatingLogSources = false;
            }

            LoadSelectedLogSource(forceReload);
        }

        private void RefreshLogsIfChanged()
        {
            if (_comboLogSource == null || _comboLogSource.SelectedItem is not LogSourceItem source || IsDisposed)
            {
                return;
            }

            string sig = LogViewerService.GetSourceSignature(source);
            if (!string.Equals(sig, _lastLogSignature, StringComparison.Ordinal))
            {
                LoadSelectedLogSource(forceReload: true);
            }
        }

        private void LoadSelectedLogSource(bool forceReload)
        {
            if (_comboLogSource == null || _rtbLogs == null || IsDisposed)
            {
                return;
            }

            LogSourceItem source = _comboLogSource.SelectedItem as LogSourceItem;
            string sig = LogViewerService.GetSourceSignature(source);
            if (!forceReload && string.Equals(sig, _lastLogSignature, StringComparison.Ordinal))
            {
                return;
            }

            _lastLogSignature = sig;
            _lastLogLoad = LogViewerService.LoadEntries(source);
            _loadedLogs = _lastLogLoad.Entries;
            ApplyLogFilters(scrollToEnd: true);
        }

        private void ApplyLogFilters(bool scrollToEnd)
        {
            if (_rtbLogs == null || IsDisposed)
            {
                return;
            }

            int levelIdx = _segLogLevel?.SelectedIndex ?? 0;
            string keyword = _textLogSearch?.Text;
            _filteredLogs = LogViewerService.FilterEntries(_loadedLogs, levelIdx, keyword);

            RenderFilteredLogsRtf(ThemeManager.Current, scrollToEnd);

            if (_lblLogStatus != null)
            {
                string src = (_comboLogSource?.SelectedItem as LogSourceItem)?.IsMemory == true
                    ? LogViewerService.MemorySourceDisplayName
                    : (_lastLogLoad?.SourceLabel ?? "--");
                int total = _lastLogLoad?.TotalCount ?? 0;
                int errs = _lastLogLoad?.ErrorCount ?? 0;
                int warns = _lastLogLoad?.WarningCount ?? 0;
                int shown = Math.Min(_filteredLogs.Count, 500);
                string tailHint = (_lastLogLoad?.TailTruncated ?? false) ? Loc.T(" (仅尾部 512KB)", " (last 512KB)") : string.Empty;
                string capHint = _filteredLogs.Count > 500 ? Loc.F(" (渲染最新 {0})", " (showing latest {0})", shown) : string.Empty;
                _lblLogStatus.Text = Loc.F(
                    "来源: {0}{1}  ·  共 {2} 条 (错 {3} / 警 {4})  ·  匹配 {5} 条{6}",
                    "Source: {0}{1}  ·  Total {2} (Err {3} / Warn {4})  ·  Match {5}{6}",
                    src,
                    tailHint,
                    total,
                    errs,
                    warns,
                    _filteredLogs.Count,
                    capHint);
            }
        }

        private void RenderFilteredLogsRtf(ThemePalette palette, bool scrollToEnd)
        {
            if (_rtbLogs == null || IsDisposed)
            {
                return;
            }

            string rtf = LogViewerService.BuildRtfDocument(_filteredLogs, palette, fontSizePt: 8.5f, maxDisplayEntries: 500);
            _rtbLogs.SuspendLayout();
            try
            {
                _rtbLogs.BackColor = palette.CardBg;
                _rtbLogs.ForeColor = palette.Text;
                _rtbLogs.Rtf = rtf;
                if (scrollToEnd && _rtbLogs.TextLength > 0)
                {
                    _rtbLogs.SelectionStart = _rtbLogs.TextLength;
                    _rtbLogs.ScrollToCaret();
                }
            }
            finally
            {
                _rtbLogs.ResumeLayout(false);
            }
        }

        #endregion

        #region Page 6: 性能调试

        private sealed class DebugPeersPanel : Panel
        {
            internal DebugPeersPanel()
            {
                DoubleBuffered = true;
                ResizeRedraw = true;
            }
        }

        private Panel BuildDebugPage()
        {
            var page = new Panel
            {
                AutoScroll = true,
                BackColor = ThemeManager.Current.WindowBg,
            };
            page.HandleCreated += (_, _) => DwmHelper.ApplyDarkScrollBar(page.Handle, ThemeManager.Current.IsDark);

            _debugStack = new Panel
            {
                Location = new Point(0, 0),
                BackColor = Color.Transparent,
            };

            _debugHeaderPanel = new Panel
            {
                Location = new Point(0, 0),
                Height = S(58),
                BackColor = Color.Transparent,
            };

            var lblTitle = new Label
            {
                Font = ThemePalette.CreateUiFont(16f, FontStyle.Bold),
                AutoSize = true,
                Location = new Point(0, 0),
                BackColor = Color.Transparent,
            };
            BindText(lblTitle, "性能调试", "Performance");
            RegisterThemeBinding(p => lblTitle.ForeColor = p.Text);

            var lblSub = new Label
            {
                Font = ThemePalette.CreateUiFont(8.75f),
                AutoSize = true,
                Location = new Point(S(1), S(34)),
                BackColor = Color.Transparent,
            };
            BindText(lblSub, "实时监控网络延迟、接收堆积、发送耗时、吞吐率与鼠标回报率", "Monitor live RTT, RX backlog, send latency, throughput, and mouse polling rate");
            RegisterThemeBinding(p => lblSub.ForeColor = p.MutedText);

            _buttonDebugReset = new FluentButton
            {
                Variant = FluentButtonVariant.Subtle,
                Size = new Size(S(96), S(32)),
            };
            BindText(_buttonDebugReset, "重置峰值", "Reset Peaks");
            _buttonDebugReset.Click += (_, _) =>
            {
                PerformanceDiagnostics.ResetPeaks();
                RefreshDebugPage();
                Common.ShowToolTip(Loc.T("已重置性能峰值与趋势缓冲。", "Performance peaks and trend history reset."), 2500, ToolTipIcon.Info, false);
            };

            _buttonDebugCopy = new FluentButton
            {
                Variant = FluentButtonVariant.Secondary,
                Size = new Size(S(116), S(32)),
            };
            BindText(_buttonDebugCopy, "复制快照", "Copy Snapshot");
            _buttonDebugCopy.Click += (_, _) =>
            {
                string report = PerformanceDiagnostics.GetSnapshot().FormatDiagnosticReport();
                Clipboard.SetText(report);
                Common.ShowToolTip(Loc.T("性能诊断快照已复制到剪贴板。", "Performance snapshot copied to clipboard."), 4000, ToolTipIcon.Info, false);
            };

            _buttonDebugOverlay = new FluentButton
            {
                Text = Loc.T("置顶浮窗", "Overlay"),
                Variant = FluentButtonVariant.Primary,
                Size = new Size(S(98), S(32)),
            };
            _buttonDebugOverlay.Click += (_, _) =>
            {
                if (FrmDebugOverlay.IsOverlayVisible)
                {
                    FrmDebugOverlay.CloseOverlay();
                    _buttonDebugOverlay.Text = Loc.T("置顶浮窗", "Overlay");
                }
                else
                {
                    FrmDebugOverlay.ShowOverlay();
                    _buttonDebugOverlay.Text = Loc.T("关闭浮窗", "Close Overlay");
                }
            };

            _debugHeaderPanel.Controls.Add(lblTitle);
            _debugHeaderPanel.Controls.Add(lblSub);
            _debugHeaderPanel.Controls.Add(_buttonDebugReset);
            _debugHeaderPanel.Controls.Add(_buttonDebugCopy);
            _debugHeaderPanel.Controls.Add(_buttonDebugOverlay);
            _debugHeaderPanel.Resize += (_, _) =>
            {
                int right = _debugHeaderPanel.ClientSize.Width;
                _buttonDebugOverlay.Location = new Point(right - _buttonDebugOverlay.Width, S(0));
                _buttonDebugCopy.Location = new Point(_buttonDebugOverlay.Left - _buttonDebugCopy.Width - S(8), S(0));
                _buttonDebugReset.Location = new Point(_buttonDebugCopy.Left - _buttonDebugReset.Width - S(8), S(0));
            };

            // 4 KPI Cards
            var kpiLabels = new (string zh, string en)[]
            {
                ("网络延迟 (RTT)", "Latency (RTT)"),
                ("接收堆积 (RX)", "RX Backlog"),
                ("本次发送峰值", "TX Peak (sample)"),
                ("收发速率 (TX/RX)", "Throughput (TX/RX)"),
            };
            _debugKpiCards = new FluentCard[4];
            _debugKpiTitles = new Label[4];
            _debugKpiValues = new Label[4];
            _debugKpiSubs = new Label[4];

            for (int i = 0; i < 4; i++)
            {
                var card = new FluentCard { CornerRadius = 10f, Height = S(84) };
                var title = new Label
                {
                    Font = ThemePalette.CreateUiFont(7.75f, FontStyle.Bold),
                    AutoSize = true,
                    Location = new Point(S(14), S(11)),
                    BackColor = Color.Transparent,
                };
                BindText(title, kpiLabels[i].zh, kpiLabels[i].en);
                RegisterThemeBinding(p => title.ForeColor = p.MutedText);

                var val = new Label
                {
                    Text = "--",
                    Font = ThemePalette.CreateMonoFont(13f, FontStyle.Bold),
                    AutoSize = false,
                    Location = new Point(S(14), S(31)),
                    Size = new Size(S(120), S(26)),
                    TextAlign = ContentAlignment.MiddleLeft,
                    AutoEllipsis = true,
                    BackColor = Color.Transparent,
                };

                var sub = new Label
                {
                    Text = "--",
                    Font = ThemePalette.CreateMonoFont(7.25f),
                    AutoSize = false,
                    Location = new Point(S(14), S(59)),
                    Size = new Size(S(120), S(16)),
                    TextAlign = ContentAlignment.MiddleLeft,
                    AutoEllipsis = true,
                    BackColor = Color.Transparent,
                };
                RegisterThemeBinding(p => sub.ForeColor = p.MutedText);

                card.Controls.Add(title);
                card.Controls.Add(val);
                card.Controls.Add(sub);
                card.Resize += (_, _) =>
                {
                    int iw = Math.Max(S(60), card.ClientSize.Width - S(28));
                    val.Width = iw;
                    sub.Width = iw;
                };

                _debugKpiCards[i] = card;
                _debugKpiTitles[i] = title;
                _debugKpiValues[i] = val;
                _debugKpiSubs[i] = sub;
                _debugStack.Controls.Add(card);
            }

            // Trend Chart Card
            _cardDebugChart = new FluentCard
            {
                CornerRadius = 10f,
                Height = S(164),
                Padding = new Padding(S(8), S(8), S(8), S(8)),
            };
            _debugChart = new FluentPerfChart
            {
                Dock = DockStyle.Fill,
            };
            _cardDebugChart.Controls.Add(_debugChart);

            // Polling Rate Card
            _pollingRateCard = new FluentPollingRateCard();
            _pollingRateCard.ToggleRequested += (_, _) => TogglePollingRateMeasurement();
            _pollingUiTimer = new System.Windows.Forms.Timer { Interval = 100 };
            _pollingUiTimer.Tick += (_, _) => RefreshPollingRateCard();

            // Per-Peer Table Card
            _cardDebugPeers = new FluentCard
            {
                CornerRadius = 10f,
                Height = S(148),
            };
            var lblPeersTitle = new Label
            {
                Font = ThemePalette.CreateUiFont(9.5f, FontStyle.Bold),
                AutoSize = true,
                Location = new Point(S(16), S(12)),
                BackColor = Color.Transparent,
            };
            BindText(lblPeersTitle, "连接设备性能明细", "Connected Peer Metrics");
            RegisterThemeBinding(p => lblPeersTitle.ForeColor = p.Text);

            _debugPeers = Array.Empty<PeerMetricSnapshot>();
            _debugPeersBody = new DebugPeersPanel
            {
                Location = new Point(S(16), S(38)),
                Size = new Size(S(580), S(96)),
                BackColor = ThemeManager.Current.CardBg,
            };
            RegisterThemeBinding(p => _debugPeersBody.BackColor = p.CardBg);
            _debugPeersBody.Paint += PaintDebugPeersTable;

            _cardDebugPeers.Controls.Add(lblPeersTitle);
            _cardDebugPeers.Controls.Add(_debugPeersBody);
            _cardDebugPeers.Resize += (_, _) =>
            {
                _debugPeersBody.Width = Math.Max(S(240), _cardDebugPeers.ClientSize.Width - S(32));
                _debugPeersBody.Invalidate();
            };

            // System Strip
            _lblDebugSysStrip = new Label
            {
                Text = Loc.T("输入模式: --   |   内存: -- MB   |   GC: --   |   发送错误: 0", "Input: --   |   Mem: -- MB   |   GC: --   |   TX Errors: 0"),
                Font = ThemePalette.CreateMonoFont(7.75f),
                AutoSize = false,
                Height = S(20),
                TextAlign = ContentAlignment.MiddleLeft,
                BackColor = Color.Transparent,
            };
            RegisterThemeBinding(p => _lblDebugSysStrip.ForeColor = p.MutedText);

            _debugStack.Controls.Add(_debugHeaderPanel);
            _debugStack.Controls.Add(_cardDebugChart);
            _debugStack.Controls.Add(_pollingRateCard);
            _debugStack.Controls.Add(_cardDebugPeers);
            _debugStack.Controls.Add(_lblDebugSysStrip);
            page.Controls.Add(_debugStack);
            page.Resize += (_, _) => LayoutDebugPage();

            return page;
        }

        private void LayoutDebugPage()
        {
            if (_pageDebug == null || _debugStack == null || _debugKpiCards == null)
            {
                return;
            }

            int scrollReserve = _pageDebug.VerticalScroll.Visible ? SystemInformation.VerticalScrollBarWidth + S(8) : S(8);
            int w = Math.Max(S(500), _pageDebug.ClientSize.Width - scrollReserve);
            int gap = S(10);

            _debugHeaderPanel.Location = new Point(0, 0);
            _debugHeaderPanel.Width = w;

            int y = S(64);
            int kpiGap = S(10);
            int kpiW = Math.Max(S(110), (w - (kpiGap * 3)) / 4);
            int kpiH = S(84);
            for (int i = 0; i < 4; i++)
            {
                _debugKpiCards[i].Location = new Point(i * (kpiW + kpiGap), y);
                _debugKpiCards[i].Size = new Size(i == 3 ? w - (3 * (kpiW + kpiGap)) : kpiW, kpiH);
            }

            y += kpiH + gap;
            _cardDebugChart.Location = new Point(0, y);
            _cardDebugChart.Size = new Size(w, S(162));

            y += _cardDebugChart.Height + gap;
            if (_pollingRateCard != null)
            {
                _pollingRateCard.Location = new Point(0, y);
                _pollingRateCard.Size = new Size(w, S(264));
                y += _pollingRateCard.Height + gap;
            }

            int peerCount = Math.Max(1, _debugPeers.Count);
            int tableBodyH = S(26) + (peerCount * S(26)) + S(6);
            int cardPeersH = Math.Max(S(102), S(38) + tableBodyH + S(10));
            _cardDebugPeers.Location = new Point(0, y);
            _cardDebugPeers.Size = new Size(w, cardPeersH);
            _debugPeersBody.Size = new Size(Math.Max(S(240), w - S(32)), tableBodyH);

            y += cardPeersH + S(8);
            _lblDebugSysStrip.Location = new Point(S(2), y);
            _lblDebugSysStrip.Size = new Size(w - S(4), S(20));

            _debugStack.Size = new Size(w, y + S(28));
        }

        private void LayoutNavButtons()
        {
            int y = S(4);
            foreach (FluentNavButton btn in _navButtons)
            {
                if (!btn.Visible)
                {
                    continue;
                }

                btn.Left = S(12);
                btn.Top = y;
                y += S(43);
            }
        }

        private void UpdateDebugModeUi(bool enabled)
        {
            if (_navButtons.Count > PageIndexDebug)
            {
                _navButtons[PageIndexDebug].Visible = enabled;
                LayoutNavButtons();
            }

            if (!enabled && _currentPageIndex == PageIndexDebug)
            {
                _pollingUiTimer?.Stop();
                SelectPage(PageIndexDevices);
            }
            else if (enabled && _currentPageIndex == PageIndexDebug)
            {
                RefreshDebugPage();
            }
        }

        private void TogglePollingRateMeasurement()
        {
            if (PollingRateMonitor.IsMeasuring)
            {
                PollingRateMonitor.Stop();
            }
            else
            {
                PollingRateMonitor.Start();
            }

            RefreshPollingRateCard();
            FrmDebugOverlay.RefreshIfVisible();
        }

        private void RefreshPollingRateCard()
        {
            if (_pollingRateCard == null || IsDisposed)
            {
                return;
            }

            PollingRateSnapshot snap = PollingRateMonitor.GetSnapshot();
            _pollingRateCard.SetSnapshot(snap);

            if (_pollingUiTimer != null)
            {
                bool shouldTick = snap.IsMeasuring && _pageDebug != null && _pageDebug.Visible && Visible;
                if (shouldTick && !_pollingUiTimer.Enabled)
                {
                    _pollingUiTimer.Start();
                }
                else if (!shouldTick && _pollingUiTimer.Enabled)
                {
                    _pollingUiTimer.Stop();
                }
            }
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == Keys.Escape && _pageDebug != null && _pageDebug.Visible && PollingRateMonitor.IsMeasuring)
            {
                PollingRateMonitor.Stop();
                RefreshPollingRateCard();
                FrmDebugOverlay.RefreshIfVisible();
                return true;
            }

            return base.ProcessCmdKey(ref msg, keyData);
        }

        private void RefreshDebugPage()
        {
            if (_pageDebug == null || _debugKpiValues == null || IsDisposed)
            {
                return;
            }

            PerformanceSnapshot snap = PerformanceDiagnostics.GetSnapshot();
            ThemePalette p = ThemeManager.Current;

            if (_buttonDebugOverlay != null)
            {
                _buttonDebugOverlay.Text = FrmDebugOverlay.IsOverlayVisible
                    ? Loc.T("关闭浮窗", "Close Overlay")
                    : Loc.T("置顶浮窗", "Overlay");
            }

            // KPI 0: RTT
            if (snap.CurrentRttMs.HasValue)
            {
                _debugKpiValues[0].Text = string.Create(CultureInfo.InvariantCulture, $"{snap.CurrentRttMs.Value:F1} ms");
                _debugKpiValues[0].ForeColor = snap.CurrentRttMs.Value >= 40 ? p.Error : (snap.CurrentRttMs.Value >= 15 ? p.Warn : p.Success);
                _debugKpiSubs[0].Text = snap.UsingTcpRttFallback
                    ? Loc.F("TCP · 峰 {0:F1} · 抖动 {1:F1}", "TCP · peak {0:F1} · jitter {1:F1}", snap.MaxRttMs ?? snap.CurrentRttMs.Value, snap.JitterMs ?? 0)
                    : Loc.F("峰 {0:F1} · 抖动 {1:F1}", "peak {0:F1} · jitter {1:F1}", snap.MaxRttMs ?? snap.CurrentRttMs.Value, snap.JitterMs ?? 0);
            }
            else
            {
                _debugKpiValues[0].Text = snap.Peers.Count == 0 ? Loc.T("离线", "Offline") : Loc.T("受限", "Limited");
                _debugKpiValues[0].ForeColor = p.MutedText;
                _debugKpiSubs[0].Text = snap.RttStatusText;
            }

            // KPI 1: RX Backlog
            _debugKpiValues[1].Text = Loc.F("{0} 帧", "{0} fr", snap.RxBacklogFrames);
            _debugKpiValues[1].ForeColor = snap.RxBacklogFrames >= 100 ? p.Error : (snap.RxBacklogFrames >= 20 ? p.Warn : p.Text);
            _debugKpiSubs[1].Text = Loc.F("{0} B · 峰 {1} 帧", "{0} B · peak {1} fr", snap.RxBacklogBytes, snap.MaxRxBacklogFrames);

            // KPI 2: Keep the all-time peak separate from this interval.
            _debugKpiValues[2].Text = string.Create(CultureInfo.InvariantCulture, $"{snap.IntervalSendMaxMs:F2} ms");
            _debugKpiValues[2].ForeColor = snap.IntervalSendMaxMs >= 20 ? p.Error : (snap.IntervalSendMaxMs >= 5 ? p.Warn : p.Accent);
            _debugKpiSubs[2].Text = Loc.F("历史峰值 {0:F2} ms", "Max {0:F2} ms", snap.SendMaxMs);

            // KPI 3: Throughput
            _debugKpiValues[3].Text = string.Create(CultureInfo.InvariantCulture, $"{snap.TxTotalPerSec}/{snap.RxTotalPerSec}/s");
            _debugKpiValues[3].ForeColor = p.Text;
            _debugKpiSubs[3].Text = Loc.F("鼠 {0}/{1} · 去重 {2}/s", "mouse {0}/{1} · dup {2}/s", snap.TxMousePerSec, snap.RxMousePerSec, snap.DupSkippedPerSec);

            _debugChart.SetHistory(snap.History);
            RefreshPollingRateCard();
            _debugPeers = snap.Peers;

            _lblDebugSysStrip.Text = Loc.F(
                "输入: {0}  ·  钩子峰 {1:F2}ms  ·  排队峰值 {2:F2}ms  ·  内存 {3:F1} MB  ·  GC {4}/{5}/{6}  ·  错误 {7}",
                "Input: {0}  ·  Hook peak {1:F2}ms  ·  Queue peak {2:F2}ms  ·  Mem {3:F1} MB  ·  GC {4}/{5}/{6}  ·  Err {7}",
                snap.UsingHookFallback ? Loc.T("钩子回退", "Hook Fallback") : "Raw Input",
                snap.HookMaxMs,
                snap.SendQueueWaitMaxMs,
                snap.WorkingSetMb,
                snap.GcGen0,
                snap.GcGen1,
                snap.GcGen2,
                snap.SendErrors);

            LayoutDebugPage();
            _debugPeersBody.Invalidate();
        }

        private void PaintDebugPeersTable(object sender, PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            ThemePalette p = ThemeManager.Current;
            int w = _debugPeersBody.Width;
            IReadOnlyList<PeerMetricSnapshot> peers = _debugPeers;

            float[] ratios = { 0.21f, 0.19f, 0.13f, 0.18f, 0.15f, 0.14f };
            string[] headers =
            {
                Loc.T("设备", "Device"),
                Loc.T("IP 地址", "IP Address"),
                Loc.T("通道", "Channel"),
                Loc.T("RTT (当前/峰)", "RTT (Cur/Peak)"),
                Loc.T("RX 堆积", "RX Queue"),
                Loc.T("发送峰值", "TX Peak"),
            };

            int headerH = S(24);
            using var headerFont = ThemePalette.CreateUiFont(7.75f, FontStyle.Bold);
            using var cellFont = ThemePalette.CreateMonoFont(7.75f);
            using var sepPen = new Pen(p.Separator, 1f);

            int cx = 0;
            for (int c = 0; c < headers.Length; c++)
            {
                int cw = c == headers.Length - 1 ? w - cx : (int)Math.Round(w * ratios[c]);
                TextRenderer.DrawText(
                    g,
                    headers[c],
                    headerFont,
                    new Rectangle(cx, 0, cw, headerH),
                    p.MutedText,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
                cx += cw;
            }

            g.DrawLine(sepPen, 0, headerH, w, headerH);

            if (peers.Count == 0)
            {
                using var emptyFont = ThemePalette.CreateUiFont(8.5f);
                TextRenderer.DrawText(
                    g,
                    Loc.T("当前暂无已连接的远端设备", "No remote peers connected"),
                    emptyFont,
                    new Rectangle(0, headerH + S(4), w, S(28)),
                    p.MutedText,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
                return;
            }

            int rowH = S(26);
            int y = headerH + S(2);
            for (int r = 0; r < peers.Count; r++)
            {
                PeerMetricSnapshot peer = peers[r];
                string rttText = peer.LastRttMs.HasValue
                    ? (peer.UsingTcpRttFallback
                        ? string.Create(CultureInfo.InvariantCulture, $"{peer.LastRttMs.Value:F1}/{peer.MaxRttMs ?? peer.LastRttMs.Value:F1}ms (TCP)")
                        : string.Create(CultureInfo.InvariantCulture, $"{peer.LastRttMs.Value:F1}/{peer.MaxRttMs ?? peer.LastRttMs.Value:F1}ms"))
                    : peer.PingStatus;
                string rxText = Loc.F("{0}帧 ({1}B)", "{0}fr ({1}B)", peer.RxBacklogFrames, peer.RxBacklogBytes);
                string sendText = string.Create(CultureInfo.InvariantCulture, $"{peer.SendMaxMs:F2}ms");

                string[] cols =
                {
                    peer.MachineName,
                    string.IsNullOrWhiteSpace(peer.IpAddress) ? "--" : peer.IpAddress,
                    peer.ChannelSummary,
                    rttText,
                    rxText,
                    sendText,
                };

                cx = 0;
                for (int c = 0; c < cols.Length; c++)
                {
                    int cw = c == cols.Length - 1 ? w - cx : (int)Math.Round(w * ratios[c]);
                    Color fg = p.Text;
                    if (c == 3 && peer.LastRttMs.HasValue)
                    {
                        fg = peer.LastRttMs.Value >= 40 ? p.Error : (peer.LastRttMs.Value >= 15 ? p.Warn : p.Success);
                    }
                    else if (c == 4 && peer.RxBacklogFrames >= 20)
                    {
                        fg = peer.RxBacklogFrames >= 100 ? p.Error : p.Warn;
                    }
                    else if (c == 5 && peer.SendMaxMs >= 5)
                    {
                        fg = peer.SendMaxMs >= 20 ? p.Error : p.Warn;
                    }
                    else if (c == 1 || c == 2)
                    {
                        fg = p.MutedText;
                    }

                    TextRenderer.DrawText(
                        g,
                        cols[c],
                        c == 0 ? headerFont : cellFont,
                        new Rectangle(cx, y, cw, rowH),
                        fg,
                        TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
                    cx += cw;
                }

                if (r < peers.Count - 1)
                {
                    g.DrawLine(sepPen, 0, y + rowH, w, y + rowH);
                }

                y += rowH;
            }
        }

        #endregion

        private FluentComboBox CreateHotkeyCombo(string name, EventHandler selectedIndexChanged)
        {
            var combo = new FluentComboBox
            {
                Name = name,
                Size = new Size(S(88), S(30)),
            };
            combo.Items.AddRange(GetHotkeyLetterItems());
            combo.SelectedIndexChanged += selectedIndexChanged;
            return combo;
        }

        private static Label CreatePillLabel(string text, Font font)
        {
            var pill = new PillLabel
            {
                Text = text,
                Font = font,
                TextAlign = ContentAlignment.MiddleCenter,
                AutoSize = false,
            };
            return pill;
        }

        private void PopulateSettingsCard(
            FluentCard card,
            (string zh, string en) groupHeader,
            ((string zh, string en) title, (string zh, string en) subtitle, Control control, Action<Label> captureTitle)[] rows)
        {
            int y = S(12);
            if (!string.IsNullOrEmpty(groupHeader.zh) || !string.IsNullOrEmpty(groupHeader.en))
            {
                var lblGroup = new Label
                {
                    Font = ThemePalette.CreateUiFont(10f, FontStyle.Bold),
                    AutoSize = true,
                    Location = new Point(S(18), y),
                    BackColor = Color.Transparent,
                };
                BindText(lblGroup, groupHeader.zh, groupHeader.en);
                RegisterThemeBinding(p => lblGroup.ForeColor = p.Text);
                card.Controls.Add(lblGroup);
                y += S(28);
            }

            var rowPanels = new List<(Panel row, Control ctrl, Label title, Label sub)>();

            for (int i = 0; i < rows.Length; i++)
            {
                var (titlePair, subtitlePair, ctrl, captureTitle) = rows[i];
                bool hasSubtitle = !string.IsNullOrEmpty(subtitlePair.zh) || !string.IsNullOrEmpty(subtitlePair.en);
                int rowH = hasSubtitle ? S(52) : S(42);

                var row = new Panel
                {
                    Location = new Point(S(18), y),
                    Size = new Size(S(600), rowH),
                    BackColor = Color.Transparent,
                };

                var lblRowTitle = new Label
                {
                    Font = ThemePalette.CreateUiFont(9.25f, FontStyle.Regular),
                    AutoSize = true,
                    Location = new Point(0, hasSubtitle ? S(7) : S(12)),
                    BackColor = Color.Transparent,
                };
                BindText(lblRowTitle, titlePair.zh, titlePair.en);
                RegisterThemeBinding(p => lblRowTitle.ForeColor = lblRowTitle.Enabled ? p.Text : p.DisabledText);
                captureTitle?.Invoke(lblRowTitle);

                Label lblRowSub = null;
                if (hasSubtitle)
                {
                    lblRowSub = new Label
                    {
                        Font = ThemePalette.CreateUiFont(7.75f),
                        AutoSize = false,
                        Size = new Size(S(380), S(18)),
                        Location = new Point(0, S(28)),
                        AutoEllipsis = true,
                        BackColor = Color.Transparent,
                    };
                    BindText(lblRowSub, subtitlePair.zh, subtitlePair.en);
                    RegisterThemeBinding(p => lblRowSub.ForeColor = p.MutedText);
                    row.Controls.Add(lblRowSub);
                }

                row.Controls.Add(lblRowTitle);
                row.Controls.Add(ctrl);
                card.Controls.Add(row);
                rowPanels.Add((row, ctrl, lblRowTitle, lblRowSub));

                y += rowH;
                if (i < rows.Length - 1)
                {
                    var sep = new Panel
                    {
                        Location = new Point(S(18), y),
                        Size = new Size(S(600), 1),
                    };
                    RegisterThemeBinding(p => sep.BackColor = p.Separator);
                    card.Controls.Add(sep);
                    y += 1;
                }
            }

            card.Height = y + S(8);
            card.Resize += (_, _) =>
            {
                int innerW = Math.Max(S(240), card.ClientSize.Width - S(36));
                foreach (Control child in card.Controls)
                {
                    if (child is Panel p && p.Height == 1)
                    {
                        p.Width = innerW;
                    }
                }

                foreach (var (row, ctrl, _, sub) in rowPanels)
                {
                    row.Width = innerW;
                    ctrl.Location = new Point(innerW - ctrl.Width, (row.Height - ctrl.Height) / 2);
                    if (sub != null)
                    {
                        sub.Width = Math.Max(S(120), ctrl.Left - S(16));
                    }
                }
            };
        }

        #endregion

        #region Settings, Hotkeys & Core Logic

        private static string HotkeyToComboText(HotkeySettings hotkey)
        {
            if (hotkey == null || hotkey.Code == 0)
            {
                return DisabledText;
            }

            if (hotkey.Code is >= 'A' and <= 'Z')
            {
                return ((char)hotkey.Code).ToString();
            }

            return DisabledText;
        }

        private static HotkeySettings ComboTextToHotkey(string text, HotkeySettings existing)
        {
            _ = existing;
            string trimmed = text?.Trim() ?? string.Empty;
            if (trimmed.Length != 1)
            {
                return new HotkeySettings(false, false, false, false, 0);
            }

            char ch = char.ToUpperInvariant(trimmed[0]);
            if (ch is < 'A' or > 'Z')
            {
                return new HotkeySettings(false, false, false, false, 0);
            }

            return new HotkeySettings(false, true, true, false, ch);
        }

        private static int EasyMouseToSelectedIndex(int value)
        {
            return (EasyMouseOption)value switch
            {
                EasyMouseOption.Enable => 0,
                EasyMouseOption.Ctrl => 1,
                EasyMouseOption.Shift => 2,
                EasyMouseOption.Disable => 3,
                _ => 0,
            };
        }

        private static EasyMouseOption SelectedIndexToEasyMouse(int index)
        {
            return index switch
            {
                0 => EasyMouseOption.Enable,
                1 => EasyMouseOption.Ctrl,
                2 => EasyMouseOption.Shift,
                3 => EasyMouseOption.Disable,
                _ => EasyMouseOption.Enable,
            };
        }

        private static void SetComboText(FluentComboBox combo, string text)
        {
            int idx = combo.FindStringExact(text);
            combo.SelectedIndex = idx >= 0 ? idx : combo.Items.Count - 1;
        }

        private void InitAll()
        {
            matrixOneRow = Setting.Values.MatrixOneRow;
            _name2IpDirty = false;
            _textBoxName2Ip.Text = Setting.Values.Name2IP;
            LoadSettingsToUI();
            UpdateKeyTextBox();
            SyncThemeModeControl();
            SyncLanguageControl();
            UpdateElevationStatusUi();
            UpdateConnectionSummaryUi();

            if (_helperTimerCounter % 2 == 0)
            {
                bool debugEnabled = Setting.Values.DebugMode;
                if (_navButtons.Count > PageIndexDebug && _navButtons[PageIndexDebug].Visible != debugEnabled)
                {
                    UpdateDebugModeUi(debugEnabled);
                }

                if (!debugEnabled && FrmDebugOverlay.IsOverlayVisible)
                {
                    FrmDebugOverlay.CloseOverlay();
                }

                if (debugEnabled && _pageDebug != null && _pageDebug.Visible)
                {
                    RefreshDebugPage();
                }
            }
        }

        private void LoadMachines()
        {
            bool meAdded = false;

            if (MachineStuff.MachineMatrix != null && MachineStuff.MachineMatrix.Length == MachineStuff.MAX_MACHINE)
            {
                Logger.LogDebug("LoadMachines: Machine Matrix: " + string.Join(",", (Setting.Values.MachineMatrixString ?? string.Empty).Split(',').Select(Logger.MaskName)));

                for (int i = 0; i < MachineStuff.MAX_MACHINE; i++)
                {
                    string machineName = MachineStuff.MachineMatrix[i].Trim();
                    machines[i].MachineName = machineName;

                    if (string.IsNullOrEmpty(machineName))
                    {
                        machines[i].CheckAble = true;
                    }
                    else
                    {
                        machines[i].MachineEnabled = true;
                    }

                    bool found = MachineStuff.MachinePool.TryFindMachineByName(machineName, out MachineInf machineInfo);
                    if (found && machineInfo.Id == Common.MachineID)
                    {
                        machines[i].LocalHost = true;
                        meAdded = true;
                    }
                }
            }

            if (!meAdded)
            {
                foreach (Machine m in machines)
                {
                    if (string.IsNullOrEmpty(m.MachineName))
                    {
                        m.MachineName = Common.MachineName.Trim();
                        m.LocalHost = true;
                        break;
                    }
                }
            }

            RefreshLocalIpCache(force: true);
            UpdateMachineIpAddresses();
        }

        private void RefreshLocalIpCache(bool force = false)
        {
            long now = Environment.TickCount64;
            if (!force && _lastLocalIpRefreshTick != 0 && now - _lastLocalIpRefreshTick < 5000)
            {
                return;
            }

            _cachedLocalIps = SocketStuff.GetLocalIPv4Addresses();
            _lastLocalIpRefreshTick = now;
        }

        private static string ResolveConfiguredPeerIp(string machineName)
        {
            if (string.IsNullOrWhiteSpace(machineName))
            {
                return null;
            }

            string trimmed = machineName.Trim();
            foreach (string line in SocketStuff.GetName2IpMappingLines(Setting.Values.Name2IpPolicyList, Setting.Values.Name2IP))
            {
                string[] parts = line.Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length >= 2 &&
                    parts[0].Equals(trimmed, StringComparison.OrdinalIgnoreCase) &&
                    IPAddress.TryParse(parts[1], out IPAddress mappedIp))
                {
                    IPAddress normalized = SocketStuff.NormalizePeerAddress(mappedIp);
                    if (normalized != null)
                    {
                        return normalized.ToString();
                    }
                }
            }

            if (IPAddress.TryParse(trimmed, out IPAddress directIp))
            {
                IPAddress normalized = SocketStuff.NormalizePeerAddress(directIp);
                if (normalized != null)
                {
                    return normalized.ToString();
                }
            }

            return null;
        }

        private void UpdateMachineIpAddresses(Dictionary<string, IPAddress> socketAddresses = null)
        {
            RefreshLocalIpCache();

            foreach (Machine m in machines)
            {
                if (m == null)
                {
                    continue;
                }

                if (m.LocalHost)
                {
                    m.IpAddress = _cachedLocalIps.Count > 0 ? _cachedLocalIps[0].ToString() : string.Empty;
                    m.AllIpAddressesTooltip = _cachedLocalIps.Count > 1
                        ? string.Join(" / ", _cachedLocalIps.Select(ip => ip.ToString()))
                        : m.IpAddress;
                }
                else if (!m.MachineEnabled || string.IsNullOrWhiteSpace(m.MachineName))
                {
                    m.IpAddress = string.Empty;
                    m.AllIpAddressesTooltip = string.Empty;
                }
                else
                {
                    string name = m.MachineName.Trim();
                    string resolved = null;

                    if (socketAddresses != null && socketAddresses.TryGetValue(name, out IPAddress liveIp) && liveIp != null)
                    {
                        resolved = liveIp.ToString();
                    }
                    else if (SocketStuff.TryGetKnownPeerAddress(name, out IPAddress knownIp) && knownIp != null)
                    {
                        resolved = knownIp.ToString();
                    }
                    else
                    {
                        resolved = ResolveConfiguredPeerIp(name);
                    }

                    m.IpAddress = resolved ?? string.Empty;
                    m.AllIpAddressesTooltip = m.IpAddress;
                }
            }
        }

        private void LoadSettingsToUI()
        {
            bool prevLoading = loadingUi;
            loadingUi = true;
            try
            {
                _segMatrixLayout.SelectedIndex = matrixOneRow ? 0 : 1;
                _toggleCircle.Checked = Setting.Values.MatrixCircle;
                _toggleBlockCorners.Checked = Setting.Values.BlockMouseAtCorners;
                _toggleDrawMouse.Checked = Setting.Values.DrawMouse;
                _toggleReverseLookup.Checked = Setting.Values.ReverseLookup;
                _toggleSameSubNet.Checked = Setting.Values.SameSubNetOnly;

                _toggleShareClipboard.Checked = Setting.Values.ShareClipboard;
                if (!Setting.Values.ShareClipboard)
                {
                    _toggleTransferFile.Checked = false;
                    _toggleTransferFile.Enabled = false;
                }
                else
                {
                    _toggleTransferFile.Checked = Setting.Values.TransferFile;
                    _toggleTransferFile.Enabled = !Setting.Values.TransferFileIsGpoConfigured && !Setting.Values.ShareClipboardIsGpoConfigured;
                }

                if (_textBoxTransferCachePath != null)
                {
                    _textBoxTransferCachePath.Text = Setting.Values.FileTransferCachePath;
                }

                _toggleHideMouse.Checked = Setting.Values.HideMouse;
                _toggleBlockScreenSaver.Checked = Setting.Values.BlockScreenSaver;
                _toggleMoveRelatively.Checked = Setting.Values.MoveMouseRelatively;
                _toggleClipNetStatus.Checked = Setting.Values.ShowClipNetStatus;
                _toggleLaunchAtStartup.Checked = Setting.Values.LaunchAtStartup;
                _toggleRunAsAdmin.Checked = Setting.Values.RunAsAdministrator;
                _ = RefreshStartupToggleFromOsAsync();
                _toggleUseService.Checked = Setting.Values.UseService || Program.IsRunningAsSystem();
                _toggleUseService.Enabled = !Setting.Values.AllowServiceModeIsGpoConfigured;
                _toggleDebugMode.Checked = Setting.Values.DebugMode;
                UpdateDebugModeUi(Setting.Values.DebugMode);

                _segSwitchMachine.SelectedIndex = Setting.Values.HotKeySwitchMachine == (int)VK.F1
                    ? 0
                    : Setting.Values.HotKeySwitchMachine == '1' ? 1 : 2;

                SetComboText(_comboLockMachine, HotkeyToComboText(Setting.Values.HotKeyLockMachine));
                SetComboText(_comboReconnect, HotkeyToComboText(Setting.Values.HotKeyReconnect));
                SetComboText(_comboSwitch2AllPC, HotkeyToComboText(Setting.Values.HotKeySwitch2AllPC));
                SetComboText(_comboToggleEasyMouse, HotkeyToComboText(Setting.Values.HotKeyToggleEasyMouse));
                _comboEasyMouseOption.SelectedIndex = EasyMouseToSelectedIndex(Setting.Values.EasyMouse);

                foreach (Machine m in machines)
                {
                    if (m != null)
                    {
                        m.MachineName = string.Empty;
                        m.MachineEnabled = false;
                        m.LocalHost = false;
                    }
                }

                LoadMachines();
                ArrangeMachines();
            }
            finally
            {
                loadingUi = prevLoading;
            }
        }

        private void ApplyGpoLocks()
        {
            ThemePalette p = ThemeManager.Current;

            if (Setting.Values.ShareClipboardIsGpoConfigured)
            {
                _toggleShareClipboard.Enabled = false;
                _lblShareClipboardTitle.ForeColor = p.MutedText;
                AppendManagedSuffix(_lblShareClipboardTitle);
                _toggleTransferFile.Enabled = false;
                _lblTransferFileTitle.ForeColor = p.MutedText;
                SetTransferCachePathControlsEnabled(false, p);
            }

            if (Setting.Values.TransferFileIsGpoConfigured)
            {
                _toggleTransferFile.Enabled = false;
                _lblTransferFileTitle.ForeColor = p.MutedText;
                AppendManagedSuffix(_lblTransferFileTitle);
                SetTransferCachePathControlsEnabled(false, p);
            }

            if (Setting.Values.BlockScreenSaverIsGpoConfigured)
            {
                _toggleBlockScreenSaver.Enabled = false;
                _lblBlockScreenSaverTitle.ForeColor = p.MutedText;
                AppendManagedSuffix(_lblBlockScreenSaverTitle);
            }

            if (Setting.Values.SameSubNetOnlyIsGpoConfigured)
            {
                _toggleSameSubNet.Enabled = false;
                _lblSameSubNetTitle.ForeColor = p.MutedText;
                AppendManagedSuffix(_lblSameSubNetTitle);
            }

            if (Setting.Values.ReverseLookupIsGpoConfigured)
            {
                _toggleReverseLookup.Enabled = false;
                _lblReverseLookupTitle.ForeColor = p.MutedText;
                AppendManagedSuffix(_lblReverseLookupTitle);
            }

            if (Setting.Values.Name2IpIsGpoConfigured)
            {
                _textBoxName2Ip.Enabled = false;
                _buttonSaveName2Ip.Enabled = false;
                _lblName2IpTitle.ForeColor = p.MutedText;
                AppendManagedSuffix(_lblName2IpTitle);
            }

            if (Setting.Values.Name2IpPolicyListIsGpoConfigured)
            {
                _cardName2IpPolicy.Visible = true;
                _textBoxName2IpPolicy.Text = Setting.Values.Name2IpPolicyList;
                LayoutNetworkPage();
            }
        }

        private void SetTransferCachePathControlsEnabled(bool enabled, ThemePalette palette)
        {
            if (_textBoxTransferCachePath != null)
            {
                _textBoxTransferCachePath.Enabled = enabled;
            }

            if (_buttonBrowseCachePath != null)
            {
                _buttonBrowseCachePath.Enabled = enabled;
            }

            if (_buttonResetCachePath != null)
            {
                _buttonResetCachePath.Enabled = enabled;
            }

            if (_lblTransferCachePathTitle != null)
            {
                _lblTransferCachePathTitle.Enabled = enabled;
                _lblTransferCachePathTitle.ForeColor = enabled ? palette.Text : palette.MutedText;
            }
        }

        private void CommitTransferCachePathFromInput()
        {
            if (_textBoxTransferCachePath == null)
            {
                return;
            }

            string raw = _textBoxTransferCachePath.Text;
            if (!FileTransferPathHelper.TryValidateCustomPath(raw, out string normalized, out string error))
            {
                bool prevLoading = loadingUi;
                loadingUi = true;
                try
                {
                    _textBoxTransferCachePath.Text = Setting.Values.FileTransferCachePath;
                }
                finally
                {
                    loadingUi = prevLoading;
                }

                Common.ShowToolTip(error, 4000, ToolTipIcon.Warning, showBalloonTip: false);
                return;
            }

            string current = Setting.Values.FileTransferCachePath;
            bool changed = !string.Equals(current, normalized, StringComparison.OrdinalIgnoreCase);

            bool prev = loadingUi;
            loadingUi = true;
            try
            {
                _textBoxTransferCachePath.Text = normalized;
            }
            finally
            {
                loadingUi = prev;
            }

            if (changed)
            {
                Setting.Values.FileTransferCachePath = normalized;
                string message = string.IsNullOrEmpty(normalized)
                    ? Loc.T("已恢复默认文件传输缓存路径（桌面\\DWB\\）。", "File transfer cache path reset to default (Desktop\\DWB\\).")
                    : Loc.F("文件传输缓存路径已更新：{0}", "File transfer cache path updated: {0}", normalized);
                Common.ShowToolTip(message, 3000, ToolTipIcon.Info, showBalloonTip: false);
            }
        }

        private void BrowseTransferCachePath()
        {
            string current = Setting.Values.FileTransferCachePath;
            string initialDir = !string.IsNullOrEmpty(current) && Directory.Exists(current)
                ? current
                : Environment.GetFolderPath(Environment.SpecialFolder.Desktop);

            using var dialog = new FolderBrowserDialog
            {
                Description = Loc.T("选择文件传输缓存目录", "Select file transfer cache folder"),
                UseDescriptionForTitle = true,
                ShowNewFolderButton = true,
                InitialDirectory = initialDir,
            };

            if (dialog.ShowDialog(this) != DialogResult.OK)
            {
                return;
            }

            if (!FileTransferPathHelper.TryValidateCustomPath(dialog.SelectedPath, out string normalized, out string error))
            {
                Common.ShowToolTip(error, 4000, ToolTipIcon.Warning, showBalloonTip: false);
                return;
            }

            bool prev = loadingUi;
            loadingUi = true;
            try
            {
                _textBoxTransferCachePath.Text = normalized;
            }
            finally
            {
                loadingUi = prev;
            }

            if (!string.Equals(current, normalized, StringComparison.OrdinalIgnoreCase))
            {
                Setting.Values.FileTransferCachePath = normalized;
                Common.ShowToolTip(
                    Loc.F("文件传输缓存路径已更新：{0}", "File transfer cache path updated: {0}", normalized),
                    3000,
                    ToolTipIcon.Info,
                    showBalloonTip: false);
            }
        }

        private void OpenTransferCachePath()
        {
            try
            {
                string dir = FileTransferPathHelper.ResolveDragDropDirectory(Setting.Values.FileTransferCachePath);
                bool opened = Launch.ImpersonateLoggedOnUserAndDoSomething(() =>
                {
                    _ = Directory.CreateDirectory(dir);
                    Process.Start(new ProcessStartInfo("explorer.exe", $"\"{dir}\"") { UseShellExecute = true });
                });
                if (!opened)
                {
                    Common.ShowToolTip(
                        Loc.F("无法打开目录：{0}", "Unable to open folder: {0}", dir),
                        4000,
                        ToolTipIcon.Warning,
                        showBalloonTip: false);
                }
            }
            catch (Exception ex)
            {
                Logger.Log(ex);
                Common.ShowToolTip(
                    Loc.F("无法打开目录：{0}", "Unable to open folder: {0}", ex.Message),
                    4000,
                    ToolTipIcon.Warning,
                    showBalloonTip: false);
            }
        }

        private void ResetTransferCachePath()
        {
            string current = Setting.Values.FileTransferCachePath;
            bool prev = loadingUi;
            loadingUi = true;
            try
            {
                _textBoxTransferCachePath.Text = string.Empty;
            }
            finally
            {
                loadingUi = prev;
            }

            if (!string.IsNullOrEmpty(current))
            {
                Setting.Values.FileTransferCachePath = string.Empty;
            }

            Common.ShowToolTip(
                Loc.T("已恢复默认文件传输缓存路径（桌面\\DWB\\）。", "File transfer cache path reset to default (Desktop\\DWB\\)."),
                3000,
                ToolTipIcon.Info,
                showBalloonTip: false);
        }

        private static void AppendManagedSuffix(Label label)
        {
            if (label != null && !label.Text.EndsWith(" [Managed]", StringComparison.Ordinal))
            {
                label.Text += " [Managed]";
            }
        }

        private void FrmMatrix_Load(object sender, EventArgs e)
        {
            InitAll();
            ApplyGpoLocks();
        }

        private void FrmMatrix_Shown(object sender, EventArgs e)
        {
            if (Setting.Values.FirstRun)
            {
                Setting.Values.FirstRun = false;
                Common.ReopenSockets(false);
            }

            if (Setting.Values.IsMyKeyRandom)
            {
                Setting.Values.IsMyKeyRandom = false;
                SetKeyCardExpanded(true);
                SetKeyVisible(true);
            }
            else if (SocketStuff.InvalidKeyFound)
            {
                SetKeyCardExpanded(true);
            }

            if (helperTimer == null)
            {
                helperTimer = new Timer
                {
                    Interval = 200,
                };
                helperTimer.Tick += HelperTimer_Tick;
                helperTimer.Start();
            }

            LayoutDevicesPage();
            _ = RefreshTcpFirewallToggleAsync();
            _ = RefreshIcmpFirewallToggleAsync();
        }

        private void FrmMatrix_FormClosed(object sender, FormClosedEventArgs e)
        {
            if (helperTimer != null)
            {
                helperTimer.Stop();
                helperTimer.Dispose();
                helperTimer = null;
            }

            _pollingUiTimer?.Stop();
            if (!FrmDebugOverlay.IsOverlayVisible)
            {
                PollingRateMonitor.Stop();
            }

            Common.MatrixForm = null;
        }

        private void FrmMatrix_Resize(object sender, EventArgs e)
        {
            if (WindowState == FormWindowState.Minimized)
            {
                return;
            }

            LayoutDevicesPage();
            LayoutControlsPage();
            LayoutHotkeysPage();
            LayoutNetworkPage();
            LayoutAboutPage();
        }

        private void ButtonReconnect_Click(object sender, EventArgs e)
        {
            _buttonReconnect.Enabled = false;
            try
            {
                SocketStuff.ResetClientDiagnostics();
                _showInvalidKeyMessage = false;
                InitAndCleanup.ReopenSocketDueToReadError = true;
                Common.ReopenSockets(true);
                MachineStuff.SendMachineMatrix();
                Common.ShowToolTip(Loc.T("正在重新连接所有已配置电脑...", "Reconnecting to all configured PCs..."), 3000, ToolTipIcon.Info, false);
            }
            finally
            {
                _buttonReconnect.Enabled = true;
            }
        }

        private void ButtonOK_Click(object sender, EventArgs e)
        {
            _buttonOK.Enabled = false;

            Setting.Values.PauseInstantSaving = true;
            try
            {
                if (!UpdateKey(Regex.Replace(_textBoxEnc.Text, @"\s+", string.Empty)))
                {
                    _buttonOK.Enabled = true;
                    return;
                }

                string[] st = new string[MachineStuff.MAX_MACHINE];
                for (int i = 0; i < MachineStuff.MAX_MACHINE; i++)
                {
                    if (machines[i].MachineEnabled)
                    {
                        for (int j = 0; j < i; j++)
                        {
                            if (st[j].Equals(machines[i].MachineName, StringComparison.OrdinalIgnoreCase))
                            {
                                machines[i].MachineName = string.Empty;
                                machines[i].MachineEnabled = false;
                            }
                        }

                        st[i] = machines[i].MachineName;
                    }
                    else
                    {
                        st[i] = string.Empty;
                    }
                }

                matrixOneRow = _segMatrixLayout.SelectedIndex == 0;
                MachineStuff.SetMachineMatrix(st, matrixOneRow);
            }
            finally
            {
                Setting.Values.PauseInstantSaving = false;
            }

            Setting.Values.SaveSettings(synchronous: true);

            if (!WinAPI.IsCurrentSessionAllowed())
            {
                Program.StartService();
                Common.ShowToolTip(Loc.T("新设置已应用到物理控制台会话！", "Settings applied to the physical console session!"), 3000, ToolTipIcon.Warning, false);
            }
            else
            {
                SocketStuff.ResetClientDiagnostics();
                _showInvalidKeyMessage = false;
                InitAndCleanup.ReopenSocketDueToReadError = true;
                Common.ReopenSockets(true);

                for (int i = 0; i < 10; i++)
                {
                    if (Common.AtLeastOneSocketConnected())
                    {
                        Common.MMSleep(0.5);
                        break;
                    }

                    Common.MMSleep(0.2);
                }

                MachineStuff.SendMachineMatrix();
            }

            _buttonOK.Enabled = true;
            Common.ShowToolTip(Loc.T("设置已保存并应用。", "Settings saved and applied."), 2500, ToolTipIcon.Info, false);
        }

        private void ButtonNewKey_Click(object sender, EventArgs e)
        {
            string message = Loc.T(
                "确定要生成新的安全密钥吗？\r\n（生成后需要在其他所有电脑上重新输入此密钥以恢复连接。）",
                "Generate a new security key?\r\n(You will need to re-enter this key on all other PCs to reconnect.)");

            if (MessageBox.Show(message, Loc.AppName, MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) == DialogResult.Yes)
            {
                string key = Encryption.CreateRandomKey();
                Setting.Values.PauseInstantSaving = true;
                try
                {
                    Setting.Values.MyKey = key;
                    Encryption.MyKey = key;
                    Encryption.MagicNumber = Encryption.Get24BitHash(key);
                    _textBoxEnc.Text = Encryption.MyKey;
                    SetKeyCardExpanded(true);
                    SetKeyVisible(true);
                    Encryption.GeneratedKey = true;
                }
                finally
                {
                    Setting.Values.PauseInstantSaving = false;
                }

                ButtonOK_Click(null, null);
                Common.ShowToolTip(Loc.T("已生成新的安全密钥，请同步更新其他电脑上的密钥。", "New security key generated. Update the key on all other PCs."), 10000, ToolTipIcon.Info, false);
            }
        }

        private void ShowKeyErrorMsg(string msg)
        {
            SelectPage(0);
            SetKeyCardExpanded(true);
            Common.ShowToolTip(msg, 10000, ToolTipIcon.Error, false);
            _ = _textBoxEnc.Focus();
            _textBoxEnc.SelectAll();
        }

        private bool UpdateKey(string newKey)
        {
            if (!Encryption.IsKeyValid(newKey, out string rv))
            {
                ShowKeyErrorMsg(rv);
                return false;
            }

            if (!string.Equals(newKey, Encryption.MyKey, StringComparison.Ordinal) ||
                !string.Equals(newKey, Setting.Values.PairingKeyDisplayText, StringComparison.Ordinal))
            {
                Setting.Values.MyKey = newKey;
                Encryption.MyKey = newKey;
                Encryption.GeneratedKey = true;
            }

            Encryption.MagicNumber = Encryption.Get24BitHash(Encryption.MyKey);
            return true;
        }

        private void ComboBoxEasyMouseOption_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (loadingUi || _comboEasyMouseOption.SelectedIndex < 0)
            {
                return;
            }

            Setting.Values.EasyMouse = (int)SelectedIndexToEasyMouse(_comboEasyMouseOption.SelectedIndex);
        }

        private async Task RefreshStartupToggleFromOsAsync()
        {
            if (_toggleLaunchAtStartup == null || IsDisposed)
            {
                return;
            }

            StartupMode active = await Task.Run(() => StartupManager.DetectCurrentStartupMode(Program.IsRunningAsSystem()));
            if (IsDisposed || _toggleLaunchAtStartup == null || _updatingStartup)
            {
                return;
            }

            bool isEnabled = active != StartupMode.None;
            if (_toggleLaunchAtStartup.Checked == isEnabled)
            {
                return;
            }

            _updatingStartup = true;
            try
            {
                _toggleLaunchAtStartup.Checked = isEnabled;
            }
            finally
            {
                _updatingStartup = false;
            }
        }

        private void CheckBoxLaunchAtStartup_CheckedChanged(object sender, EventArgs e)
        {
            if (loadingUi || _updatingStartup)
            {
                return;
            }

            _ = ApplyStartupToggleAsync(_toggleLaunchAtStartup.Checked);
        }

        private async Task ApplyStartupToggleAsync(bool desired, bool suppressDisabledToast = false)
        {
            if (_toggleLaunchAtStartup == null || IsDisposed)
            {
                return;
            }

            _updatingStartup = true;
            _toggleLaunchAtStartup.Enabled = false;
            bool useService = Setting.Values.UseService || Program.IsRunningAsSystem();
            bool runAsAdmin = Setting.Values.RunAsAdministrator;
            try
            {
                StartupOperationResult res = await Task.Run(() =>
                    StartupManager.ApplyStartup(desired, useService, runAsAdmin));

                if (IsDisposed || _toggleLaunchAtStartup == null)
                {
                    return;
                }

                if (res.Status == StartupApplyStatus.Succeeded)
                {
                    Setting.Values.LaunchAtStartup = desired;
                    _toggleLaunchAtStartup.Checked = desired;
                    if (!suppressDisabledToast)
                    {
                        string msg = desired
                            ? res.ActiveMode switch
                            {
                                StartupMode.WindowsService => Loc.T("已开启开机自动启动（系统服务自启，支持锁屏界面）。", "Startup enabled (Windows Service auto-start, works on Lock Screen)."),
                                StartupMode.ScheduledTask => Loc.T("已开启开机自动启动（计划任务，管理员免 UAC 静默启动）。", "Startup enabled (Scheduled Task, silent admin elevation)."),
                                _ => Loc.T("已开启开机自动启动（注册表启动项）。", "Startup enabled (Registry Run entry)."),
                            }
                            : Loc.T("已关闭开机自动启动。", "Startup disabled.");
                        ShowTip(ToolTipIcon.Info, msg, 4000);
                    }
                }
                else if (res.Status == StartupApplyStatus.Canceled)
                {
                    _toggleLaunchAtStartup.Checked = !desired;
                    ShowTip(
                        ToolTipIcon.Info,
                        Loc.T("已取消管理员授权，开机启动设置未更改。", "Administrator prompt canceled. Startup setting unchanged."),
                        3500);
                }
                else
                {
                    _toggleLaunchAtStartup.Checked = !desired;
                    ShowTip(
                        ToolTipIcon.Error,
                        string.IsNullOrWhiteSpace(res.ErrorMessage)
                            ? Loc.T("更新开机启动设置失败。", "Failed to update startup setting.")
                            : Loc.F("更新开机启动设置失败：{0}", "Failed to update startup setting: {0}", res.ErrorMessage),
                        5000);
                }
            }
            finally
            {
                if (!IsDisposed && _toggleLaunchAtStartup != null)
                {
                    _toggleLaunchAtStartup.Enabled = true;
                }

                _updatingStartup = false;
            }
        }

        private void CheckBoxRunAsAdmin_CheckedChanged(object sender, EventArgs e)
        {
            if (loadingUi)
            {
                return;
            }

            Setting.Values.RunAsAdministrator = _toggleRunAsAdmin.Checked;
            Setting.Values.SaveSettings();

            if (Setting.Values.LaunchAtStartup && !Setting.Values.UseService && !Program.IsRunningAsSystem())
            {
                _ = ApplyStartupToggleAsync(true, suppressDisabledToast: false);
            }

            if (_toggleRunAsAdmin.Checked && !Program.HasElevatedInputPrivilege())
            {
                if (MessageBox.Show(
                    Loc.T(
                        "已开启「以管理员身份运行」。\r\n是否立即以管理员身份重新启动，使游戏、任务管理器等高权限窗口控制立即生效？",
                        "\"Run as administrator\" is now enabled.\r\nRestart as administrator now so elevated windows can be controlled immediately?"),
                    Loc.AppName,
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Question) == DialogResult.Yes)
                {
                    _ = Program.RestartAsAdministrator();
                }
            }
        }

        private void CheckBoxUseService_CheckedChanged(object sender, EventArgs e)
        {
            if (loadingUi)
            {
                return;
            }

            if (_toggleUseService.Checked)
            {
                if (!Program.IsRunningAsSystem())
                {
                    if (MessageBox.Show(
                        Loc.T(
                            "启用服务模式将安装/更新 DWB.Service，并以 SYSTEM 权限重启桌无界，以便跨屏点击 UAC 弹窗与锁屏界面。\r\n\r\n现有配对密钥与设备列表将自动保留。是否立即切换？",
                            "Enabling service mode installs/updates DWB.Service and restarts Desk without Borders as SYSTEM so you can click UAC prompts and the Lock Screen.\r\n\r\nYour pairing key and devices will be preserved. Switch now?"),
                        Loc.AppName,
                        MessageBoxButtons.YesNo,
                        MessageBoxIcon.Question) == DialogResult.Yes)
                    {
                        if (!ServiceModeManager.SwitchToServiceMode(saveSetting: true, exitCurrentOnSuccess: true))
                        {
                            loadingUi = true;
                            _toggleUseService.Checked = false;
                            loadingUi = false;
                        }
                    }
                    else
                    {
                        loadingUi = true;
                        _toggleUseService.Checked = false;
                        loadingUi = false;
                    }
                }
            }
            else
            {
                if (Program.IsRunningAsSystem())
                {
                    if (MessageBox.Show(
                        Loc.T(
                            "退出服务模式将停止并卸载 DWB.Service，并以当前用户身份重新启动桌无界。\r\n\r\n现有配对密钥与设备列表将自动保留。是否立即退出服务模式？",
                            "Exiting service mode stops and uninstalls DWB.Service and restarts Desk without Borders as the current user.\r\n\r\nYour pairing key and devices will be preserved. Exit service mode now?"),
                        Loc.AppName,
                        MessageBoxButtons.YesNo,
                        MessageBoxIcon.Question) == DialogResult.Yes)
                    {
                        ServiceModeManager.SwitchToUserMode(uninstallService: true);
                    }
                    else
                    {
                        loadingUi = true;
                        _toggleUseService.Checked = true;
                        loadingUi = false;
                    }
                }
                else
                {
                    Setting.Values.UseService = false;
                    Setting.Values.SaveSettings(synchronous: true);
                    if (Program.IsRunningAsAdministrator() && ServiceModeManager.IsServiceInstalled())
                    {
                        _ = ServiceModeManager.UninstallService(out _);
                    }
                }
            }
        }

        private void ButtonSaveName2Ip_Click(object sender, EventArgs e)
        {
            Setting.Values.Name2IP = _textBoxName2Ip.Text;
            Setting.Values.SaveSettings(synchronous: true);
            _name2IpDirty = false;
            Common.ShowToolTip(Loc.T("计算机名 → IP 映射已保存。", "Hostname → IP mappings saved."), 3000, ToolTipIcon.Info, false);
        }

        private void ButtonCopyMiniLog_Click(object sender, EventArgs e)
        {
            string miniLog = Helper.GetMiniLog(new[]
            {
                _cardControlsGroup.Controls,
                _cardClipboardGroup.Controls,
                _cardSystemGroup.Controls,
                _cardHotkeys.Controls,
                _cardNetworkOptions.Controls,
            });

            Clipboard.SetText(miniLog);
            Common.ShowToolTip(Loc.T("精简诊断日志已复制到剪贴板。", "Compact diagnostics copied to clipboard."), 6000, ToolTipIcon.Info, false);
        }

        private void LinkLabelReConfigure_LinkClicked(object sender, LinkLabelLinkClickedEventArgs e)
        {
            string message = Loc.T(
                "警告：此操作将清空计算机矩阵，并重新运行首次安装配置向导。\r\n请在需要互联的电脑上分别打开向导：第一台或任意一台电脑都可直接输入对方局域网 IP 发起配对并确认，也可选择手动密钥配对。\r\n\r\n确定要继续吗？",
                "Warning: This will clear the computer matrix and relaunch the setup wizard.\r\nOpen the wizard on both PCs to pair by LAN IP or manual key.\r\n\r\nContinue?");

            if (MessageBox.Show(message, Loc.AppName, MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) == DialogResult.Yes)
            {
                PowerToysTelemetry.Log.WriteEvent(new MouseWithoutBorders.Telemetry.MouseWithoutBordersOldUIReconfigureEvent());
                Close();
                Common.MatrixForm = null;
                Setting.Values.PauseInstantSaving = true;
                try
                {
                    Setting.Values.FirstRun = true;
                    Setting.Values.EasyMouse = (int)EasyMouseOption.Enable;
                    MachineStuff.ClearComputerMatrix();
                }
                finally
                {
                    Setting.Values.PauseInstantSaving = false;
                }

                Setting.Values.SaveSettings(synchronous: true);
                MachineStuff.ShowSetupForm(reopenSockets: true, clearMatrix: true);
            }
        }

        private void AddNewMachine()
        {
            foreach (MachineInf inf in MachineStuff.MachinePool.ListAllMachines())
            {
                bool found = false;
                Machine unUsedMachine = null;
                string newMachine = inf.Name.Trim();
                foreach (Machine m in machines)
                {
                    if (m.MachineName.Equals(newMachine, StringComparison.OrdinalIgnoreCase))
                    {
                        found = true;
                    }
                    else if (unUsedMachine == null && string.IsNullOrEmpty(m.MachineName.Trim()))
                    {
                        unUsedMachine = m;
                    }
                }

                if (!found && unUsedMachine != null)
                {
                    unUsedMachine.MachineName = newMachine;
                }
            }
        }

        private void HelperTimer_Tick(object sender, EventArgs e)
        {
            string keyNotMatchedMachines = string.Empty;

            if (Setting.Values.Changed)
            {
                Setting.Values.Changed = false;
                matrixOneRow = Setting.Values.MatrixOneRow;
                if (!_name2IpDirty)
                {
                    _textBoxName2Ip.Text = Setting.Values.Name2IP;
                }

                UpdateKeyTextBox();
                LoadSettingsToUI();
                SyncThemeModeControl();
                SyncLanguageControl();
            }

            _helperTimerCounter++;

            // Every 1 second
            if (_helperTimerCounter % 5 == 0)
            {
                int targetEasyMouseIdx = EasyMouseToSelectedIndex(Setting.Values.EasyMouse);
                if (_comboEasyMouseOption.SelectedIndex != targetEasyMouseIdx)
                {
                    bool prev = loadingUi;
                    loadingUi = true;
                    try
                    {
                        _comboEasyMouseOption.SelectedIndex = targetEasyMouseIdx;
                    }
                    finally
                    {
                        loadingUi = prev;
                    }
                }

                if (_helperTimerCounter < 15)
                {
                    Common.SendHello();
                }

                AddNewMachine();
            }

            foreach (Machine m in machines)
            {
                if (m.StatusClient != SocketStatus.NA)
                {
                    m.StatusClient = SocketStatus.NA;
                }

                if (m.StatusServer != SocketStatus.NA)
                {
                    m.StatusServer = SocketStatus.NA;
                }
            }

            Dictionary<string, IPAddress> socketAddresses = null;
            SocketStuff sk = Common.Sk;
            if (sk != null)
            {
                lock (sk.TcpSocketsLock)
                {
                    if (sk.TcpSockets != null)
                    {
                        socketAddresses = new Dictionary<string, IPAddress>(StringComparer.OrdinalIgnoreCase);
                        foreach (TcpSk t in sk.TcpSockets)
                        {
                            if (t.Status == SocketStatus.InvalidKey)
                            {
                                keyNotMatchedMachines += string.Format(CultureInfo.CurrentCulture, "[{0}]", t.MachineName);
                            }

                            if (!string.IsNullOrWhiteSpace(t.MachineName))
                            {
                                IPAddress peerIp = t.Address;
                                if (peerIp == null)
                                {
                                    try
                                    {
                                        peerIp = (t.BackingSocket?.RemoteEndPoint as IPEndPoint)?.Address;
                                    }
                                    catch
                                    {
                                        // Socket may be closing concurrently.
                                    }
                                }

                                peerIp = SocketStuff.NormalizePeerAddress(peerIp);
                                if (peerIp != null &&
                                    (t.Status == SocketStatus.Connected || !socketAddresses.ContainsKey(t.MachineName.Trim())))
                                {
                                    socketAddresses[t.MachineName.Trim()] = peerIp;
                                }
                            }

                            foreach (Machine m in machines)
                            {
                                if (m.MachineEnabled && m.MachineName.Equals(t.MachineName, StringComparison.OrdinalIgnoreCase))
                                {
                                    if (t.IsClient)
                                    {
                                        if (t.Status > m.StatusClient)
                                        {
                                            m.StatusClient = t.Status;
                                        }
                                    }
                                    else
                                    {
                                        if (t.Status > m.StatusServer)
                                        {
                                            m.StatusServer = t.Status;
                                        }
                                    }
                                }
                            }
                        }
                    }
                }
            }

            UpdateMachineIpAddresses(socketAddresses);

            if (SocketStuff.InvalidKeyFound)
            {
                if (!_showInvalidKeyMessage)
                {
                    _showInvalidKeyMessage = true;
                    if (!_keyCardExpanded)
                    {
                        SetKeyCardExpanded(true);
                    }

                    Common.ShowToolTip(
                        Loc.F(
                            "安全密钥不匹配。\r\n请确认所有电脑输入了完全相同的密钥，\r\n并且运行的是同一版本的桌无界。\r\n{0}\r\n当前版本：v{1}",
                            "Security key mismatch.\r\nMake sure every PC uses the exact same key\r\nand the same version of Desk without Borders.\r\n{0}\r\nCurrent version: v{1}",
                            keyNotMatchedMachines,
                            Application.ProductVersion),
                        20000,
                        ToolTipIcon.Warning,
                        Setting.Values.ShowClipNetStatus);
                }
            }
            else
            {
                _showInvalidKeyMessage = false;
            }

            UpdateConnectionSummaryUi();

            if (_helperTimerCounter % 4 == 0 && _pageLogs != null && _pageLogs.Visible && _toggleLogAutoRefresh != null && _toggleLogAutoRefresh.Checked)
            {
                RefreshLogsIfChanged();
            }

            if (_helperTimerCounter % 2 == 0)
            {
                bool debugEnabled = Setting.Values.DebugMode;
                if (_navButtons.Count > PageIndexDebug && _navButtons[PageIndexDebug].Visible != debugEnabled)
                {
                    UpdateDebugModeUi(debugEnabled);
                }

                if (!debugEnabled && FrmDebugOverlay.IsOverlayVisible)
                {
                    FrmDebugOverlay.CloseOverlay();
                }

                if (debugEnabled && _pageDebug != null && _pageDebug.Visible)
                {
                    RefreshDebugPage();
                }
            }
        }

        #endregion

        #region Machine Matrix & Drag-and-Drop

        private void CreateMachines()
        {
            for (int i = 0; i < MachineStuff.MAX_MACHINE; i++)
            {
                var m = new Machine();
                m.DragInitiated += Machine_DragInitiated;
                m.AddPeerRequested += (_, _) => PairingManager.ShowIpPairingDialog();
                m.EnabledChanged += M_EnabledChanged;
                m.Parent = _matrixHostPanel;
                m.MachineEnabled = false;
                machines[i] = m;
            }

            ArrangeMachines();
        }

        private void ArrangeMachines()
        {
            if (_matrixHostPanel == null || machines[0] == null)
            {
                return;
            }

            int hostW = _matrixHostPanel.ClientSize.Width;
            int hostH = _matrixHostPanel.ClientSize.Height;
            if (hostW <= 0 || hostH <= 0)
            {
                return;
            }

            int gap = S(14);
            if (matrixOneRow)
            {
                int cardW = Math.Clamp((hostW - (gap * 3) - S(8)) / 4, S(122), S(168));
                int cardH = Math.Clamp(Math.Min(hostH - S(16), (int)(cardW * 0.94)), S(118), S(162));
                int totalW = (cardW * 4) + (gap * 3);
                int startLeft = Math.Max(0, (hostW - totalW) / 2);
                int startTop = Math.Max(S(6), (hostH - cardH) / 2);

                for (int i = 0; i < MachineStuff.MAX_MACHINE; i++)
                {
                    machines[i].Size = new Size(cardW, cardH);
                    machines[i].Location = new Point(startLeft + (i * (cardW + gap)), startTop);
                    machines[i].Visible = true;
                }
            }
            else
            {
                int cardW = Math.Clamp((hostW - gap - S(16)) / 2, S(136), S(186));
                int cardH = Math.Clamp((hostH - gap - S(16)) / 2, S(104), S(142));
                int totalW = (cardW * 2) + gap;
                int totalH = (cardH * 2) + gap;
                int startLeft = Math.Max(0, (hostW - totalW) / 2);
                int startTop = Math.Max(S(4), (hostH - totalH) / 2);

                for (int i = 0; i < MachineStuff.MAX_MACHINE; i++)
                {
                    int col = i % 2;
                    int row = i / 2;
                    machines[i].Size = new Size(cardW, cardH);
                    machines[i].Location = new Point(startLeft + (col * (cardW + gap)), startTop + (row * (cardH + gap)));
                    machines[i].Visible = true;
                }
            }
        }

        private void M_EnabledChanged(object sender, EventArgs e)
        {
            if (sender is not Machine m)
            {
                return;
            }

            if (!m.MachineEnabled)
            {
                Common.Sk?.DisconnectMachine(m.MachineName.Trim());
            }
        }

        private void Machine_DragInitiated(object sender, MouseEventArgs e)
        {
            oldDesMachine = desMachine = dragDropMachine = sender as Machine;
            if (dragDropMachine == null)
            {
                return;
            }

            desMachinePos = desMachine.Location;
            oldDesMachinePos = oldDesMachine.Location;
            dragDropMachineOrgX = dragDropMachine.Left;
            dragDropMachineOrgY = dragDropMachine.Top;
            Point mouseScreen = Control.MousePosition;
            startX = mouseScreen.X;
            startY = mouseScreen.Y;
            dragDropMachine.BringToFront();
            _ = DoDragDrop(dragDropMachine, DragDropEffects.Move);
        }

        private void Form_DragEnter(object sender, DragEventArgs e)
        {
            e.Effect = dragDropMachine != null ? DragDropEffects.Move : DragDropEffects.None;
        }

        private bool IsOnSameRow(Machine m1, Machine m2)
        {
            return matrixOneRow || (m1 == dragDropMachine ? desMachinePos.Y : m1.Top) == m2.Top;
        }

        private bool IsOnSameCol(Machine m1, Machine m2)
        {
            return !matrixOneRow && (m1 == dragDropMachine ? desMachinePos.X : m1.Left) == m2.Left;
        }

        private void Form_DragOver(object sender, DragEventArgs e)
        {
            if (dragDropMachine == null)
            {
                return;
            }

            e.Effect = DragDropEffects.Move;

            int newLeft = dragDropMachineOrgX + (e.X - startX);
            int newTop = dragDropMachineOrgY + (e.Y - startY);
            dragDropMachine.Left = Math.Clamp(newLeft, 0, Math.Max(0, _matrixHostPanel.ClientSize.Width - dragDropMachine.Width));
            dragDropMachine.Top = Math.Clamp(newTop, 0, Math.Max(0, _matrixHostPanel.ClientSize.Height - dragDropMachine.Height));

            if (!matrixOneRow && Common.GetTick() - lastMove < 250)
            {
                return;
            }

            int minX = Math.Abs(dragDropMachine.Left - desMachinePos.X);
            int minY = Math.Abs(dragDropMachine.Top - desMachinePos.Y);

            desMachineX = desMachineY = desMachine;

            for (int i = 0; i < MachineStuff.MAX_MACHINE; i++)
            {
                if (machines[i] == dragDropMachine)
                {
                    continue;
                }

                if (IsOnSameRow(oldDesMachine, machines[i]))
                {
                    int distX = Math.Abs(dragDropMachine.Left - machines[i].Left);
                    if (minX > distX)
                    {
                        minX = distX;
                        desMachineX = machines[i];
                    }
                }

                if (IsOnSameCol(oldDesMachine, machines[i]))
                {
                    int distY = Math.Abs(dragDropMachine.Top - machines[i].Top);
                    if (minY > distY)
                    {
                        minY = distY;
                        desMachineY = machines[i];
                    }
                }
            }

            oldDesMachine = desMachine;
            desMachine = desMachineY == oldDesMachine ? desMachineX : desMachineX == oldDesMachine ? desMachineY : minX < minY ? desMachineX : desMachineY;

            if (desMachine != oldDesMachine)
            {
                oldDesMachinePos = desMachinePos;
                desMachinePos = desMachine.Location;
                desMachine.Location = oldDesMachinePos;
                desMachine = dragDropMachine;
                lastMove = Common.GetTick();
            }
        }

        private void Form_DragDrop(object sender, DragEventArgs e)
        {
            if (dragDropMachine != null && desMachine != null)
            {
                dragDropMachine.Location = desMachinePos;

                for (int i = 0; i < MachineStuff.MAX_MACHINE - 1; i++)
                {
                    for (int j = 0; j < MachineStuff.MAX_MACHINE - 1 - i; j++)
                    {
                        if (machines[j + 1].Top < machines[j].Top ||
                            (machines[j + 1].Top == machines[j].Top && machines[j + 1].Left < machines[j].Left))
                        {
                            Machine tmp = machines[j];
                            machines[j] = machines[j + 1];
                            machines[j + 1] = tmp;
                        }
                    }
                }
            }

            dragDropMachine = null;
            desMachine = null;
            ArrangeMachines();
        }

        private void FrmMatrix_DragLeave(object sender, EventArgs e)
        {
            if (dragDropMachine == null)
            {
                return;
            }

            if (_matrixHostPanel != null && _matrixHostPanel.ClientRectangle.Contains(_matrixHostPanel.PointToClient(Control.MousePosition)))
            {
                return;
            }

            Form_DragDrop(sender, null);
            InputSimulation.MouseUp();
        }

        #endregion

        private sealed class PillLabel : Label
        {
            internal PillLabel()
            {
                DoubleBuffered = true;
                SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
            }

            protected override void OnPaintBackground(PaintEventArgs pevent)
            {
                Color outside = ThemeManager.Current.WindowBg;
                for (Control cur = Parent; cur != null; cur = cur.Parent)
                {
                    if (cur.BackColor.A == 255)
                    {
                        outside = cur.BackColor;
                        break;
                    }
                }

                pevent.Graphics.Clear(outside);
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                var rect = new RectangleF(0.5f, 0.5f, Math.Max(0f, Width - 2f), Math.Max(0f, Height - 2f));
                using (GraphicsPath path = FluentGraphics.CreateRoundedRect(rect, rect.Height / 2f))
                using (var brush = new SolidBrush(BackColor))
                {
                    e.Graphics.FillPath(brush, path);
                }

                TextRenderer.DrawText(
                    e.Graphics,
                    Text,
                    Font,
                    ClientRectangle,
                    ForeColor,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            }
        }
    }
}
