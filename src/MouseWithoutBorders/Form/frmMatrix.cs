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
using System.Text.RegularExpressions;
using System.Windows.Forms;

using Microsoft.PowerToys.Settings.UI.Library;
using Microsoft.PowerToys.Telemetry;
using MouseWithoutBorders.Class;
using MouseWithoutBorders.Controls.Fluent;
using MouseWithoutBorders.Core;
using MouseWithoutBorders.Theme;

using Clipboard = MouseWithoutBorders.Core.Clipboard;
using Timer = System.Windows.Forms.Timer;

[module: SuppressMessage("Style", "IDE1006:Naming Styles", Scope = "member", Target = "~M:MouseWithoutBorders.FrmMatrix.M_EnabledChanged(System.Object,System.EventArgs)", Justification = "Dotnet port with style preservation")]

namespace MouseWithoutBorders
{
    internal partial class FrmMatrix : System.Windows.Forms.Form, IDisposable
    {
        private const string DisabledText = "禁用";
        private const string RepoUrl = "https://github.com/imsancn/desk-without-borders";
        private const int SidebarWidth = 210;

        private static readonly string[] HotkeyLetterItems =
        {
            "A", "B", "C", "D", "E", "F", "G", "H", "I", "J", "K", "L", "M",
            "N", "O", "P", "Q", "R", "S", "T", "U", "V", "W", "X", "Y", "Z",
            DisabledText,
        };

        private static readonly string[] EasyMouseItems =
        {
            "启用（直接跨屏）",
            "按住 Ctrl 跨屏",
            "按住 Shift 跨屏",
            "禁用自动跨屏",
        };

        private readonly Machine[] machines = new Machine[MachineStuff.MAX_MACHINE];
        private readonly List<Action<ThemePalette>> _themeBindings = new List<Action<ThemePalette>>();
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
        private FluentButton _sidebarPairButton;
        private Panel _contentHost;
        private Panel _pageDevices;
        private Panel _pageControls;
        private Panel _pageHotkeys;
        private Panel _pageNetwork;
        private Panel _pageAbout;

        // Page 1: Devices & Connection
        private Label _devicesConnPill;
        private FluentButton _buttonPairByIpTop;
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
        private FluentToggleSwitch _toggleRunAsAdmin;
        private FluentSegmentedControl _segThemeMode;
        private Label _lblShareClipboardTitle;
        private Label _lblTransferFileTitle;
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
        private Label _lblSameSubNetTitle;
        private Label _lblReverseLookupTitle;
        private FluentCard _cardName2Ip;
        private Label _lblName2IpTitle;
        private FluentTextBox _textBoxName2Ip;
        private FluentButton _buttonCopyMiniLog;
        private FluentButton _buttonSaveName2Ip;
        private FluentCard _cardName2IpPolicy;
        private FluentTextBox _textBoxName2IpPolicy;

        // Page 5: About
        private Panel _aboutStack;
        private FluentCard _cardAboutHero;
        private FluentCard _cardAboutInfo;

        internal FrmMatrix()
        {
            InitializeComponent();
            _appIcon = DwbIconFactory.CreateAppIcon();
            Icon = _appIcon;

            UpdateWindowTitle();
            BuildShellAndPages();
            CreateMachines();

            ThemeManager.ThemeChanged += OnThemeChanged;
            ApplyTheme(ThemeManager.Current);
            SelectPage(0);
        }

        internal void ShowTip(ToolTipIcon icon, string text, int duration)
        {
            if (IsDisposed || string.IsNullOrEmpty(text))
            {
                return;
            }

            string display = text + "\r\n ";
            int lineCount = display.Split(Separator, StringSplitOptions.None).Length;
            int y = Math.Max(12, Height - (lineCount * 18) - 80);

            toolTipManual.Hide(this);
            toolTipManual.ToolTipIcon = icon;
            toolTipManual.Show(display, this, 24, y, duration);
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
            UpdateElevationStatusUi();
            UpdateConnectionSummaryUi();
        }

        internal static readonly string[] Separator = new string[] { "\r\n" };

        private float DpiScale => DeviceDpi / 96f;

        private int S(int px) => (int)Math.Round(px * DpiScale);

        private void UpdateWindowTitle()
        {
            string privilegeSuffix = Program.IsRunningAsSystem()
                ? " [系统服务]"
                : Program.IsRunningAsAdministrator() ? " [管理员]" : string.Empty;
            Text = "桌无界 (Desk without Borders) v" + Application.ProductVersion + privilegeSuffix;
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

                ApplyDarkScrollBars(p.IsDark);

                if (Setting.Values.Name2IpIsGpoConfigured && _lblName2IpTitle != null)
                {
                    _lblName2IpTitle.ForeColor = p.MutedText;
                }

                SyncThemeModeControl();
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
                _pageAbout = BuildAboutPage();

                _pages.AddRange(new Control[] { _pageDevices, _pageControls, _pageHotkeys, _pageNetwork, _pageAbout });
                foreach (Control page in _pages)
                {
                    page.Dock = DockStyle.Fill;
                    page.Visible = false;
                    page.BackColor = ThemeManager.Current.WindowBg;
                    _contentHost.Controls.Add(page);
                }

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
                Text = "桌无界",
                Font = ThemePalette.CreateUiFont(12.5f, FontStyle.Bold),
                AutoSize = true,
                Location = new Point(S(56), S(14)),
                BackColor = Color.Transparent,
            };
            RegisterThemeBinding(p => lblBrand.ForeColor = p.Text);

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
                string privText = Program.IsRunningAsSystem() ? "系统服务" : "管理员";
                Label privPill = CreatePillLabel(privText, ThemePalette.CreateUiFont(7.25f, FontStyle.Bold));
                privPill.Location = new Point(Math.Max(S(124), lblBrand.Left + lblBrand.PreferredWidth + S(6)), S(18));
                privPill.Size = new Size(S(privText.Length >= 4 ? 56 : 46), S(18));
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
                ("▣", "设备与连接"),
                ("⚙", "操控与剪贴板"),
                ("⌨", "快捷键"),
                ("⇄", "网络与 IP"),
                ("ⓘ", "关于"),
            };

            int y = S(4);
            for (int i = 0; i < navSpecs.Length; i++)
            {
                int pageIndex = i;
                var btn = new FluentNavButton
                {
                    GlyphText = navSpecs[i].Item1,
                    LabelText = navSpecs[i].Item2,
                    Location = new Point(S(12), y),
                    Size = new Size(Math.Max(S(100), navHost.ClientSize.Width - S(24)), S(38)),
                    Selected = i == 0,
                };
                btn.Click += (_, _) => SelectPage(pageIndex);
                _navButtons.Add(btn);
                navHost.Controls.Add(btn);
                y += S(43);
            }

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
                Height = S(92),
                Padding = new Padding(S(14), S(10), S(14), S(14)),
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

            _sidebarPairButton = new FluentButton
            {
                Text = "+ 通过 IP 配对电脑",
                Variant = FluentButtonVariant.Subtle,
                Dock = DockStyle.Bottom,
                Height = S(34),
                CornerRadius = 7f,
            };
            _sidebarPairButton.Click += ButtonPairByIp_Click;

            _sidebarFooterPanel.Controls.Add(_sidebarStatusDot);
            _sidebarFooterPanel.Controls.Add(_sidebarStatusLabel);
            _sidebarFooterPanel.Controls.Add(_sidebarPairButton);

            // Dock order: Fill first, Top/Bottom after
            _sidebarPanel.Controls.Add(navHost);
            _sidebarPanel.Controls.Add(_sidebarFooterPanel);
            _sidebarPanel.Controls.Add(brandPanel);
        }

        private void SelectPage(int index)
        {
            if (index < 0 || index >= _pages.Count)
            {
                return;
            }

            for (int i = 0; i < _pages.Count; i++)
            {
                _pages[i].Visible = i == index;
                _navButtons[i].Selected = i == index;
            }

            if (index == 0)
            {
                LayoutDevicesPage();
            }
            else if (index == 1)
            {
                LayoutControlsPage();
            }
            else if (index == 2)
            {
                LayoutHotkeysPage();
            }
            else if (index == 3)
            {
                LayoutNetworkPage();
            }
            else if (index == 4)
            {
                LayoutAboutPage();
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
                Text = "设备与连接",
                Font = ThemePalette.CreateUiFont(16f, FontStyle.Bold),
                AutoSize = true,
                Location = new Point(0, 0),
                BackColor = Color.Transparent,
            };
            RegisterThemeBinding(p => lblTitle.ForeColor = p.Text);

            var lblSubtitle = new Label
            {
                Text = "管理互联电脑的物理摆放顺序、连接状态与安全配对",
                Font = ThemePalette.CreateUiFont(8.75f),
                AutoSize = true,
                Location = new Point(S(1), S(32)),
                BackColor = Color.Transparent,
            };
            RegisterThemeBinding(p => lblSubtitle.ForeColor = p.MutedText);

            _buttonPairByIpTop = new FluentButton
            {
                Text = "+ 通过 IP 配对",
                Variant = FluentButtonVariant.Primary,
                Size = new Size(S(126), S(34)),
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
            };
            _buttonPairByIpTop.Click += ButtonPairByIp_Click;

            _devicesConnPill = CreatePillLabel("等待连接 · TCP 15100/15101", ThemePalette.CreateUiFont(8f, FontStyle.Bold));
            _devicesConnPill.Size = new Size(S(186), S(26));
            _devicesConnPill.Anchor = AnchorStyles.Top | AnchorStyles.Right;

            headerPanel.Controls.Add(lblTitle);
            headerPanel.Controls.Add(lblSubtitle);
            headerPanel.Controls.Add(_devicesConnPill);
            headerPanel.Controls.Add(_buttonPairByIpTop);
            headerPanel.Resize += (_, _) =>
            {
                _buttonPairByIpTop.Location = new Point(headerPanel.ClientSize.Width - _buttonPairByIpTop.Width, S(8));
                _devicesConnPill.Location = new Point(_buttonPairByIpTop.Left - _devicesConnPill.Width - S(10), S(12));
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
                Text = "以管理员身份重启",
                Variant = FluentButtonVariant.Primary,
                Size = new Size(S(142), S(32)),
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
            };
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
                Text = "设备布局矩阵",
                Font = ThemePalette.CreateUiFont(10.25f, FontStyle.Bold),
                AutoSize = true,
                Location = new Point(0, S(2)),
                BackColor = Color.Transparent,
            };
            RegisterThemeBinding(p => lblMatrixTitle.ForeColor = p.Text);

            var lblMatrixHint = new Label
            {
                Text = "拖动卡片匹配屏幕物理摆放位置；点击空槽位可通过 IP 快速配对",
                Font = ThemePalette.CreateUiFont(8f),
                AutoSize = true,
                Location = new Point(0, S(22)),
                BackColor = Color.Transparent,
            };
            RegisterThemeBinding(p => lblMatrixHint.ForeColor = p.MutedText);

            _segMatrixLayout = new FluentSegmentedControl
            {
                Items = new[] { "单行 1×4", "两行 2×2" },
                OptionLabel = "设备布局方式",
                Size = new Size(S(172), S(30)),
                UseCardActiveStyle = true,
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
            };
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
                Text = "共享安全密钥（手动兼容）",
                Font = ThemePalette.CreateUiFont(9.5f, FontStyle.Bold),
                AutoSize = true,
                Location = new Point(S(34), S(12)),
                Cursor = Cursors.Hand,
                BackColor = Color.Transparent,
            };
            _keyTitleLabel.Click += (_, _) => ToggleKeyCardExpanded();
            RegisterThemeBinding(p => _keyTitleLabel.ForeColor = p.Text);

            _keyAlgoBadge = CreatePillLabel("AES-256-GCM", ThemePalette.CreateUiFont(7.25f, FontStyle.Bold));
            _keyAlgoBadge.Size = new Size(S(86), S(20));
            _keyAlgoBadge.Location = new Point(S(212), S(12));
            _keyAlgoBadge.Cursor = Cursors.Hand;
            _keyAlgoBadge.Click += (_, _) => ToggleKeyCardExpanded();
            RegisterThemeBinding(p =>
            {
                _keyAlgoBadge.BackColor = p.AccentSoft;
                _keyAlgoBadge.ForeColor = p.Accent;
            });

            _keyHintLabel = new Label
            {
                Text = "IP 配对时自动同步",
                Font = ThemePalette.CreateUiFont(8f),
                AutoSize = true,
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
                Cursor = Cursors.Hand,
                BackColor = Color.Transparent,
            };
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
                PlaceholderText = "至少 16 位安全密钥",
            };

            _buttonToggleKey = new FluentButton
            {
                Text = "显示",
                Variant = FluentButtonVariant.Secondary,
                Size = new Size(S(64), S(34)),
            };
            _buttonToggleKey.Click += (_, _) => SetKeyVisible(!_keyVisible);

            _buttonCopyKey = new FluentButton
            {
                Text = "复制密钥",
                Variant = FluentButtonVariant.Secondary,
                Size = new Size(S(82), S(34)),
            };
            _buttonCopyKey.Click += (_, _) =>
            {
                if (!string.IsNullOrEmpty(_textBoxEnc.Text))
                {
                    Clipboard.SetText(_textBoxEnc.Text);
                    Common.ShowToolTip("安全密钥已复制到剪贴板。", 4000, ToolTipIcon.Info, false);
                }
            };

            _buttonNewKey = new FluentButton
            {
                Text = "生成新密钥",
                Variant = FluentButtonVariant.Secondary,
                Size = new Size(S(96), S(34)),
            };
            _buttonNewKey.Click += ButtonNewKey_Click;

            var lblKeyNote = new Label
            {
                Text = "区分大小写，至少 16 位；若使用「通过 IP 配对」，双方会自动完成安全密钥交换。",
                Font = ThemePalette.CreateUiFont(7.75f),
                AutoSize = true,
                Location = new Point(S(16), S(52)),
                BackColor = Color.Transparent,
            };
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
                Text = "清空矩阵并重置向导",
                Font = ThemePalette.CreateUiFont(8.5f),
                AutoSize = true,
                LinkBehavior = LinkBehavior.HoverUnderline,
                Location = new Point(0, S(14)),
                BackColor = Color.Transparent,
            };
            _linkReconfigure.LinkClicked += LinkLabelReConfigure_LinkClicked;
            RegisterThemeBinding(p =>
            {
                _linkReconfigure.LinkColor = p.MutedText;
                _linkReconfigure.ActiveLinkColor = p.Error;
                _linkReconfigure.VisitedLinkColor = p.MutedText;
            });

            _buttonOK = new FluentButton
            {
                Text = "应用更改",
                Variant = FluentButtonVariant.Primary,
                Size = new Size(S(102), S(34)),
                Anchor = AnchorStyles.Bottom | AnchorStyles.Right,
            };
            _buttonOK.Click += ButtonOK_Click;

            _buttonReconnect = new FluentButton
            {
                Text = "重新连接",
                Variant = FluentButtonVariant.Secondary,
                Size = new Size(S(92), S(34)),
                Anchor = AnchorStyles.Bottom | AnchorStyles.Right,
            };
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

            _privilegeBannerCard.Location = new Point(0, headerBottom);
            _privilegeBannerCard.Size = new Size(w, S(60));

            int keyH = _keyCardExpanded ? S(118) : S(44);
            int bottomBarTop = _pageDevices.ClientSize.Height - S(42);
            int keyTop = bottomBarTop - S(10) - keyH;
            _keyCard.Location = new Point(0, keyTop);
            _keyCard.Size = new Size(w, keyH);
            _keyBodyPanel.Visible = _keyCardExpanded;
            _keyChevronLabel.Text = _keyCardExpanded ? "▾" : "▸";

            int matrixTop = _privilegeBannerCard.Bottom + gap;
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
            _buttonToggleKey.Text = visible ? "隐藏" : "显示";
        }

        private void UpdateElevationStatusUi()
        {
            if (_privilegeBannerCard == null)
            {
                return;
            }

            if (Program.HasElevatedInputPrivilege())
            {
                _privilegeTitleLabel.Text = Program.IsRunningAsSystem()
                    ? "当前已以系统服务权限运行"
                    : "当前已以管理员身份运行";
                _privilegeSubtitleLabel.Text = "支持跨屏操作游戏、任务管理器等高权限窗口";
                _buttonRestartAsAdmin.Visible = false;
            }
            else
            {
                _privilegeTitleLabel.Text = "当前为普通权限运行";
                _privilegeSubtitleLabel.Text = "在客户端打开游戏、任务管理器等高权限窗口时可能无法点击操作";
                _buttonRestartAsAdmin.Visible = true;
            }

            ApplyPrivilegeBannerTheme(ThemeManager.Current);
            _privilegeIconPanel.Invalidate();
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
                    _devicesConnPill.Text = "密钥不匹配 · 请核对密钥";
                }
                else if (connected > 0)
                {
                    _devicesConnPill.Text = $"已连接 {connected} 台 · TCP 15100/15101";
                }
                else
                {
                    _devicesConnPill.Text = "等待连接 · TCP 15100/15101";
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
                Text = "操控与剪贴板",
                Font = ThemePalette.CreateUiFont(16f, FontStyle.Bold),
                AutoSize = true,
                Location = new Point(0, 0),
                BackColor = Color.Transparent,
            };
            RegisterThemeBinding(p => lblTitle.ForeColor = p.Text);

            var lblSub = new Label
            {
                Text = "调整鼠标跨屏行为、剪贴板与文件传输以及外观主题",
                Font = ThemePalette.CreateUiFont(8.75f),
                AutoSize = true,
                Location = new Point(S(1), S(32)),
                BackColor = Color.Transparent,
            };
            RegisterThemeBinding(p => lblSub.ForeColor = p.MutedText);

            // Group 1: Controls
            _cardControlsGroup = new FluentCard { CornerRadius = 10f };
            _comboEasyMouseOption = new FluentComboBox
            {
                Name = "comboBoxEasyMouseOption",
                Size = new Size(S(154), S(30)),
            };
            _comboEasyMouseOption.Items.AddRange(EasyMouseItems);
            _comboEasyMouseOption.SelectedIndexChanged += ComboBoxEasyMouseOption_SelectedIndexChanged;

            _toggleHideMouse = CreateToggle("切换后隐藏鼠标指针", (_, _) =>
            {
                if (!loadingUi)
                {
                    Setting.Values.HideMouse = _toggleHideMouse.Checked;
                }
            });
            _toggleMoveRelatively = CreateToggle("相对移动鼠标", (_, _) =>
            {
                if (!loadingUi)
                {
                    Setting.Values.MoveMouseRelatively = _toggleMoveRelatively.Checked;
                }
            });
            _toggleCircle = CreateToggle("鼠标环绕", (_, _) =>
            {
                if (!loadingUi && Setting.Values.MatrixCircle != _toggleCircle.Checked)
                {
                    Setting.Values.MatrixCircle = _toggleCircle.Checked;
                    MachineStuff.SendMachineMatrix();
                }
            });
            _toggleBlockCorners = CreateToggle("在屏幕角落阻止跨屏", (_, _) =>
            {
                if (!loadingUi)
                {
                    Setting.Values.BlockMouseAtCorners = _toggleBlockCorners.Checked;
                }
            });
            _toggleDrawMouse = CreateToggle("绘制远程鼠标指针", (_, _) =>
            {
                if (!loadingUi)
                {
                    if (!(Setting.Values.DrawMouse = _toggleDrawMouse.Checked))
                    {
                        CustomCursor.ShowFakeMouseCursor(int.MinValue, int.MinValue);
                    }
                }
            });
            _toggleBlockScreenSaver = CreateToggle("阻止其他电脑启动屏保", (_, _) =>
            {
                if (!loadingUi)
                {
                    Setting.Values.BlockScreenSaver = _toggleBlockScreenSaver.Checked;
                }
            });

            PopulateSettingsCard(_cardControlsGroup, "操控", new (string, string, Control, Action<Label>)[]
            {
                ("轻松鼠标跨屏方式", "控制鼠标移出屏幕边缘时是否自动切换到另一台电脑", _comboEasyMouseOption, null),
                ("切换后隐藏鼠标指针", "基于 Raw Input：切换后在移出位置隐藏或停留在边缘，不会拉回屏幕顶部", _toggleHideMouse, null),
                ("相对移动鼠标", "发送相对位移而非绝对坐标，适用于游戏视角或高 DPI 缩放差异环境", _toggleMoveRelatively, null),
                ("鼠标环绕", "从最右侧移出后回到最左侧屏幕", _toggleCircle, null),
                ("在屏幕角落阻止跨屏", "防止操作窗口右上角关闭按钮时误切屏幕", _toggleBlockCorners, null),
                ("绘制远程鼠标指针", "控制无物理鼠标的副机时显示指针", _toggleDrawMouse, null),
                ("阻止其他电脑启动屏保", "保持已连接设备常亮待命", _toggleBlockScreenSaver, lbl => _lblBlockScreenSaverTitle = lbl),
            });

            // Group 2: Clipboard & Files
            _cardClipboardGroup = new FluentCard { CornerRadius = 10f };
            _toggleShareClipboard = CreateToggle("共享剪贴板", (_, _) =>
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
            _toggleTransferFile = CreateToggle("传输文件（<100 MB）", (_, _) =>
            {
                if (loadingUi)
                {
                    return;
                }

                Setting.Values.TransferFile = _toggleTransferFile.Checked;
                Clipboard.HasSwitchedMachineSinceLastCopy = true;
            });
            _toggleClipNetStatus = CreateToggle("显示剪贴板与网络状态气泡提示", (_, _) =>
            {
                if (!loadingUi)
                {
                    Setting.Values.ShowClipNetStatus = _toggleClipNetStatus.Checked;
                }
            });

            PopulateSettingsCard(_cardClipboardGroup, "剪贴板与文件", new (string, string, Control, Action<Label>)[]
            {
                ("共享剪贴板", "跨电脑复制粘贴文本与截图；若共享失效，可点击「重新连接」", _toggleShareClipboard, lbl => _lblShareClipboardTitle = lbl),
                ("传输文件（<100 MB）", "支持跨屏幕复制粘贴文件与拖拽传输（默认保存至 桌面\\DWB\\）", _toggleTransferFile, lbl => _lblTransferFileTitle = lbl),
                ("显示剪贴板与网络状态气泡提示", "在托盘区显示剪贴板同步与网络状态通知", _toggleClipNetStatus, null),
            });

            // Group 3: System & Appearance
            _cardSystemGroup = new FluentCard { CornerRadius = 10f };
            _toggleRunAsAdmin = CreateToggle("启动时自动以管理员身份运行", CheckBoxRunAsAdmin_CheckedChanged);
            _segThemeMode = new FluentSegmentedControl
            {
                Items = new[] { "跟随系统", "浅色", "深色" },
                OptionLabel = "界面主题",
                Size = new Size(S(216), S(30)),
                UseCardActiveStyle = true,
            };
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

            PopulateSettingsCard(_cardSystemGroup, "系统与外观", new (string, string, Control, Action<Label>)[]
            {
                ("启动时自动以管理员身份运行", "确保游戏、任务管理器等高权限窗口可跨屏正常操作", _toggleRunAsAdmin, null),
                ("界面主题", "立即切换桌无界窗口、向导与菜单的浅色/深色外观", _segThemeMode, null),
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
                Text = "快捷键",
                Font = ThemePalette.CreateUiFont(16f, FontStyle.Bold),
                AutoSize = true,
                Location = new Point(0, 0),
                BackColor = Color.Transparent,
            };
            RegisterThemeBinding(p => lblTitle.ForeColor = p.Text);

            var lblSub = new Label
            {
                Text = "配置用于快速切换设备、锁定电脑与重连的全局快捷键",
                Font = ThemePalette.CreateUiFont(8.75f),
                AutoSize = true,
                Location = new Point(S(1), S(32)),
                BackColor = Color.Transparent,
            };
            RegisterThemeBinding(p => lblSub.ForeColor = p.MutedText);

            _cardHotkeys = new FluentCard
            {
                CornerRadius = 10f,
                Location = new Point(0, S(66)),
            };

            _segSwitchMachine = new FluentSegmentedControl
            {
                OptionLabel = "切换目标电脑快捷键",
                Items = new[] { "Ctrl+Alt+F1~F4", "1~4", "禁用" },
                Size = new Size(S(336), S(30)),
                UseCardActiveStyle = true,
            };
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

            PopulateSettingsCard(_cardHotkeys, "全局快捷键", new (string, string, Control, Action<Label>)[]
            {
                ("切换目标电脑", "按快捷键直接将光标与键盘焦点跳转至指定电脑", _segSwitchMachine, null),
                ("锁定所有电脑（双击）", "连续按两次此快捷键可同时锁定所有已连接电脑", WrapHotkeyPrefix(_comboLockMachine), null),
                ("重新连接其他电脑", "当连接意外断开时，快速尝试重新建立连接", WrapHotkeyPrefix(_comboReconnect), null),
                ("切换轻松鼠标", "快速在启用与禁用轻松鼠标自动跨屏之间切换", WrapHotkeyPrefix(_comboToggleEasyMouse), null),
                ("切换多播模式（同步控制全部电脑）", "开启后键鼠输入将同时发送到所有已连接电脑", WrapHotkeyPrefix(_comboSwitch2AllPC), null),
            });

            var lblNote = new Label
            {
                Text = "提示：若与其他软件热键冲突，可选择「禁用」或更换为不冲突的字母键。",
                Font = ThemePalette.CreateUiFont(8f),
                AutoSize = true,
                BackColor = Color.Transparent,
            };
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
                Text = "网络与 IP",
                Font = ThemePalette.CreateUiFont(16f, FontStyle.Bold),
                AutoSize = true,
                Location = new Point(0, 0),
                BackColor = Color.Transparent,
            };
            RegisterThemeBinding(p => lblTitle.ForeColor = p.Text);

            var lblSub = new Label
            {
                Text = "配置子网限制、远程 IP 验证与静态主机名映射规则",
                Font = ThemePalette.CreateUiFont(8.75f),
                AutoSize = true,
                Location = new Point(S(1), S(32)),
                BackColor = Color.Transparent,
            };
            RegisterThemeBinding(p => lblSub.ForeColor = p.MutedText);

            // Group 1: Network policies
            _cardNetworkOptions = new FluentCard { CornerRadius = 10f };
            _toggleSameSubNet = CreateToggle("仅限同一子网", (_, _) =>
            {
                if (!loadingUi)
                {
                    Setting.Values.SameSubNetOnly = _toggleSameSubNet.Checked;
                }
            });
            _toggleReverseLookup = CreateToggle("验证远程计算机 IP 地址", (_, _) =>
            {
                if (!loadingUi)
                {
                    Setting.Values.ReverseLookup = _toggleReverseLookup.Checked;
                }
            });

            PopulateSettingsCard(_cardNetworkOptions, "网络安全", new (string, string, Control, Action<Label>)[]
            {
                ("仅限同一子网", "拒绝来自不同局域网子网的连接请求（跨网段或 VPN 使用时请关闭）", _toggleSameSubNet, lbl => _lblSameSubNetTitle = lbl),
                ("验证远程计算机 IP 地址", "通过反向解析校验远程计算机身份是否与 IP 匹配", _toggleReverseLookup, lbl => _lblReverseLookupTitle = lbl),
            });

            // Group 2: Name2IP mapping
            _cardName2Ip = new FluentCard
            {
                CornerRadius = 10f,
                Height = S(246),
            };

            _lblName2IpTitle = new Label
            {
                Text = "计算机名 → IP 映射表",
                Font = ThemePalette.CreateUiFont(10f, FontStyle.Bold),
                AutoSize = true,
                Location = new Point(S(18), S(14)),
                BackColor = Color.Transparent,
            };
            RegisterThemeBinding(p => _lblName2IpTitle.ForeColor = Setting.Values.Name2IpIsGpoConfigured ? p.MutedText : p.Text);

            var lblFormat = new Label
            {
                Text = "格式：主机名 空格 IP（每行一条，例如：DESKTOP-PC 192.168.1.25）",
                Font = ThemePalette.CreateUiFont(8f),
                AutoSize = true,
                Location = new Point(S(18), S(36)),
                BackColor = Color.Transparent,
            };
            RegisterThemeBinding(p => lblFormat.ForeColor = p.MutedText);

            _textBoxName2Ip = new FluentTextBox
            {
                Multiline = true,
                ScrollBars = ScrollBars.Vertical,
                Font = ThemePalette.CreateMonoFont(9.25f),
                Location = new Point(S(18), S(60)),
                Size = new Size(S(500), S(124)),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
                PlaceholderText = "示例：\r\nOFFICE-PC 192.168.1.10\r\nLAPTOP-DEV 192.168.1.24",
            };
            _textBoxName2Ip.TextChanged += (_, _) =>
            {
                if (!loadingUi)
                {
                    _name2IpDirty = true;
                }
            };

            _buttonCopyMiniLog = new FluentButton
            {
                Text = "复制精简诊断日志",
                Variant = FluentButtonVariant.Secondary,
                Size = new Size(S(136), S(32)),
                Location = new Point(S(18), S(198)),
            };
            _buttonCopyMiniLog.Click += ButtonCopyMiniLog_Click;

            _buttonSaveName2Ip = new FluentButton
            {
                Text = "保存映射",
                Variant = FluentButtonVariant.Primary,
                Size = new Size(S(96), S(32)),
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
            };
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
                Text = "策略定义的计算机名与 IP 映射 [Managed]",
                Font = ThemePalette.CreateUiFont(9.5f, FontStyle.Bold),
                AutoSize = true,
                Location = new Point(S(18), S(14)),
                BackColor = Color.Transparent,
            };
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
                Text = "关于",
                Font = ThemePalette.CreateUiFont(16f, FontStyle.Bold),
                AutoSize = true,
                Location = new Point(0, 0),
                BackColor = Color.Transparent,
            };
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
                Text = "桌无界 (Desk without Borders)",
                Font = ThemePalette.CreateUiFont(14f, FontStyle.Bold),
                AutoSize = true,
                Location = new Point(S(94), S(20)),
                BackColor = Color.Transparent,
            };
            RegisterThemeBinding(p => lblAppName.ForeColor = p.Text);

            var lblAppMeta = new Label
            {
                Text = $"版本 v{Application.ProductVersion} · 作者 / 维护者：imsancn",
                Font = ThemePalette.CreateUiFont(9f),
                AutoSize = true,
                Location = new Point(S(95), S(48)),
                BackColor = Color.Transparent,
            };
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

            var badges = new[] { "ECDH P-256 + HKDF", "AES-256-GCM", "PBKDF2-SHA512 (100k)", "MIT License" };
            int bx = S(95);
            foreach (string badgeText in badges)
            {
                Label badge = CreatePillLabel(badgeText, ThemePalette.CreateUiFont(7.25f, FontStyle.Bold));
                Size measured = TextRenderer.MeasureText(badgeText, badge.Font, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
                badge.Size = new Size(measured.Width + S(16), S(22));
                badge.Location = new Point(bx, S(98));
                bool isLicense = badgeText == "MIT License";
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
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "DWB",
                "settings.json");

            var infoRows = new[]
            {
                ("配置文件", settingsPath),
                ("通信端口", "TCP 15100（控制 / 输入） · TCP 15101（安全配对 / 加密）"),
                ("运行组件", "DWB.exe / DWBHelper.exe / DWBService.exe"),
                ("维护脚本", "install-service.ps1 / uninstall.ps1"),
                ("上游致谢", "Truong Do 及 Microsoft PowerToys Mouse Without Borders (9c158304)"),
            };

            int ry = S(16);
            var infoValLabels = new List<Label>();
            for (int i = 0; i < infoRows.Length; i++)
            {
                var lblKey = new Label
                {
                    Text = infoRows[i].Item1,
                    Font = ThemePalette.CreateUiFont(8.75f, FontStyle.Bold),
                    AutoSize = false,
                    Size = new Size(S(84), S(24)),
                    Location = new Point(S(20), ry),
                    TextAlign = ContentAlignment.MiddleLeft,
                    BackColor = Color.Transparent,
                };
                RegisterThemeBinding(p => lblKey.ForeColor = p.MutedText);

                var lblVal = new Label
                {
                    Text = infoRows[i].Item2,
                    Font = i == 0 || i == 2 || i == 3 ? ThemePalette.CreateMonoFont(8.5f) : ThemePalette.CreateUiFont(8.75f),
                    AutoSize = false,
                    Size = new Size(S(460), S(24)),
                    Location = new Point(S(110), ry),
                    TextAlign = ContentAlignment.MiddleLeft,
                    AutoEllipsis = true,
                    Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
                    BackColor = Color.Transparent,
                };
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
                Text = "查看贡献者与协议详情",
                Variant = FluentButtonVariant.Secondary,
                Size = new Size(S(172), S(32)),
                Location = new Point(S(20), ry + S(6)),
            };
            btnAboutDetails.Click += (_, _) =>
            {
                using var dlg = new FrmAbout();
                dlg.ShowDialog(this);
            };
            _cardAboutInfo.Controls.Add(btnAboutDetails);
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

        #endregion

        #region Fluent UI Building Helpers

        private FluentToggleSwitch CreateToggle(string optionLabel, EventHandler changed)
        {
            var toggle = new FluentToggleSwitch
            {
                OptionLabel = optionLabel,
                Size = new Size(S(46), S(24)),
            };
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
        }

        private FluentComboBox CreateHotkeyCombo(string name, EventHandler selectedIndexChanged)
        {
            var combo = new FluentComboBox
            {
                Name = name,
                Size = new Size(S(88), S(30)),
            };
            combo.Items.AddRange(HotkeyLetterItems);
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
            string groupHeader,
            (string title, string subtitle, Control control, Action<Label> captureTitle)[] rows)
        {
            int y = S(12);
            if (!string.IsNullOrEmpty(groupHeader))
            {
                var lblGroup = new Label
                {
                    Text = groupHeader,
                    Font = ThemePalette.CreateUiFont(10f, FontStyle.Bold),
                    AutoSize = true,
                    Location = new Point(S(18), y),
                    BackColor = Color.Transparent,
                };
                RegisterThemeBinding(p => lblGroup.ForeColor = p.Text);
                card.Controls.Add(lblGroup);
                y += S(28);
            }

            var rowPanels = new List<(Panel row, Control ctrl, Label title, Label sub)>();

            for (int i = 0; i < rows.Length; i++)
            {
                var (titleText, subtitleText, ctrl, captureTitle) = rows[i];
                bool hasSubtitle = !string.IsNullOrEmpty(subtitleText);
                int rowH = hasSubtitle ? S(52) : S(42);

                var row = new Panel
                {
                    Location = new Point(S(18), y),
                    Size = new Size(S(600), rowH),
                    BackColor = Color.Transparent,
                };

                var lblRowTitle = new Label
                {
                    Text = titleText,
                    Font = ThemePalette.CreateUiFont(9.25f, FontStyle.Regular),
                    AutoSize = true,
                    Location = new Point(0, hasSubtitle ? S(7) : S(12)),
                    BackColor = Color.Transparent,
                };
                RegisterThemeBinding(p => lblRowTitle.ForeColor = lblRowTitle.Enabled ? p.Text : p.DisabledText);
                captureTitle?.Invoke(lblRowTitle);

                Label lblRowSub = null;
                if (hasSubtitle)
                {
                    lblRowSub = new Label
                    {
                        Text = subtitleText,
                        Font = ThemePalette.CreateUiFont(7.75f),
                        AutoSize = false,
                        Size = new Size(S(380), S(18)),
                        Location = new Point(0, S(28)),
                        AutoEllipsis = true,
                        BackColor = Color.Transparent,
                    };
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
            if (string.IsNullOrWhiteSpace(text) || text.Equals(DisabledText, StringComparison.OrdinalIgnoreCase))
            {
                return new HotkeySettings(false, false, false, false, 0);
            }

            char ch = char.ToUpperInvariant(text.Trim()[0]);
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
            UpdateElevationStatusUi();
            UpdateConnectionSummaryUi();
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

                _toggleHideMouse.Checked = Setting.Values.HideMouse;
                _toggleBlockScreenSaver.Checked = Setting.Values.BlockScreenSaver;
                _toggleMoveRelatively.Checked = Setting.Values.MoveMouseRelatively;
                _toggleClipNetStatus.Checked = Setting.Values.ShowClipNetStatus;
                _toggleRunAsAdmin.Checked = Setting.Values.RunAsAdministrator;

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
            }

            if (Setting.Values.TransferFileIsGpoConfigured)
            {
                _toggleTransferFile.Enabled = false;
                _lblTransferFileTitle.ForeColor = p.MutedText;
                AppendManagedSuffix(_lblTransferFileTitle);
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
        }

        private void FrmMatrix_FormClosed(object sender, FormClosedEventArgs e)
        {
            if (helperTimer != null)
            {
                helperTimer.Stop();
                helperTimer.Dispose();
                helperTimer = null;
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

        private void ButtonPairByIp_Click(object sender, EventArgs e)
        {
            PairingManager.ShowIpPairingDialog();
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
                Common.ShowToolTip("正在重新连接所有已配置电脑...", 3000, ToolTipIcon.Info, false);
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

                MachineStuff.MachineMatrix = st;
                Setting.Values.MatrixOneRow = matrixOneRow = _segMatrixLayout.SelectedIndex == 0;
            }
            finally
            {
                Setting.Values.PauseInstantSaving = false;
            }

            Setting.Values.SaveSettings(synchronous: true);

            if (!WinAPI.IsCurrentSessionAllowed())
            {
                Program.StartService();
                Common.ShowToolTip("新设置已应用到物理控制台会话！", 3000, ToolTipIcon.Warning, false);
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
            Common.ShowToolTip("设置已保存并应用。", 2500, ToolTipIcon.Info, false);
        }

        private void ButtonNewKey_Click(object sender, EventArgs e)
        {
            string message = "确定要生成新的安全密钥吗？\r\n" +
                "（生成后需要在其他所有电脑上重新输入此密钥以恢复连接。）";

            if (MessageBox.Show(message, "桌无界", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) == DialogResult.Yes)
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
                Common.ShowToolTip("已生成新的安全密钥，请同步更新其他电脑上的密钥。", 10000, ToolTipIcon.Info, false);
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

        private void CheckBoxRunAsAdmin_CheckedChanged(object sender, EventArgs e)
        {
            if (loadingUi)
            {
                return;
            }

            Setting.Values.RunAsAdministrator = _toggleRunAsAdmin.Checked;
            Setting.Values.SaveSettings();

            if (_toggleRunAsAdmin.Checked && !Program.HasElevatedInputPrivilege())
            {
                if (MessageBox.Show(
                    "已开启「以管理员身份运行」。\r\n是否立即以管理员身份重新启动，使游戏、任务管理器等高权限窗口控制立即生效？",
                    "桌无界",
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Question) == DialogResult.Yes)
                {
                    _ = Program.RestartAsAdministrator();
                }
            }
        }

        private void ButtonSaveName2Ip_Click(object sender, EventArgs e)
        {
            Setting.Values.Name2IP = _textBoxName2Ip.Text;
            Setting.Values.SaveSettings(synchronous: true);
            _name2IpDirty = false;
            Common.ShowToolTip("计算机名 → IP 映射已保存。", 3000, ToolTipIcon.Info, false);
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
            Common.ShowToolTip("精简诊断日志已复制到剪贴板。", 6000, ToolTipIcon.Info, false);
        }

        private void LinkLabelReConfigure_LinkClicked(object sender, LinkLabelLinkClickedEventArgs e)
        {
            string message = "警告：此操作将清空计算机矩阵，并重新运行首次安装配置向导。\r\n" +
                "请在需要互联的电脑上分别打开向导：第一台或任意一台电脑都可直接输入对方局域网 IP 发起配对并确认，也可选择手动密钥配对。\r\n\r\n" +
                "确定要继续吗？";

            if (MessageBox.Show(message, "桌无界", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) == DialogResult.Yes)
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

            SocketStuff sk = Common.Sk;
            if (sk != null)
            {
                lock (sk.TcpSocketsLock)
                {
                    if (sk.TcpSockets != null)
                    {
                        foreach (TcpSk t in sk.TcpSockets)
                        {
                            if (t.Status == SocketStatus.InvalidKey)
                            {
                                keyNotMatchedMachines += string.Format(CultureInfo.CurrentCulture, "[{0}]", t.MachineName);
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
                        "安全密钥不匹配。\r\n请确认所有电脑输入了完全相同的密钥，\r\n并且运行的是同一版本的桌无界。\r\n" + keyNotMatchedMachines + "\r\n当前版本：v" + Application.ProductVersion,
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
                int cardH = Math.Clamp(Math.Min(hostH - S(16), (int)(cardW * 0.88)), S(112), S(156));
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
                int cardH = Math.Clamp((hostH - gap - S(16)) / 2, S(98), S(136));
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

            SocketStuff sk = Common.Sk;
            if (!m.MachineEnabled && sk != null)
            {
                lock (sk.TcpSocketsLock)
                {
                    if (sk.TcpSockets != null)
                    {
                        foreach (TcpSk t in sk.TcpSockets)
                        {
                            if (t.MachineName != null && t.MachineName.Equals(m.MachineName.Trim(), StringComparison.OrdinalIgnoreCase))
                            {
                                t.Status = SocketStatus.NA;
                            }
                        }
                    }
                }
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
