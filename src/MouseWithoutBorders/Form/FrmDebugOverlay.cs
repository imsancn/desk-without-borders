// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (c) 2026 imsancn
// Based on Microsoft PowerToys Mouse without Borders (MIT License).

using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Windows.Forms;

using MouseWithoutBorders.Class;
using MouseWithoutBorders.Controls.Fluent;
using MouseWithoutBorders.Core;
using MouseWithoutBorders.Localization;
using MouseWithoutBorders.Theme;

namespace MouseWithoutBorders;

internal sealed class FrmDebugOverlay : System.Windows.Forms.Form, IThemeAware
{
    private const int MinOpacityPercent = 25;
    private const int MaxOpacityPercent = 100;
    private const int DefaultOpacityPercent = 94;
    private const int OpacityWheelStep = 5;
    private const int SaveDebounceMs = 250;

    private static readonly int[] CycleOpacityPresets = { 100, 85, 70, 50, 35 };
    private static readonly int[] MenuOpacityPresets = { 100, 90, 80, 65, 50, 35 };

    private static FrmDebugOverlay _instance;

    private readonly System.Windows.Forms.Timer _refreshTimer;
    private readonly System.Windows.Forms.Timer _saveDebounceTimer;
    private readonly FluentPerfChart _chart;
    private readonly Label _lblTitle;
    private readonly Label _lblClose;
    private readonly OpacityPillControl _opacityPill;
    private readonly PinToggleControl _pinButton;
    private readonly Panel _healthDot;
    private readonly Label[] _rowKeys;
    private readonly Label[] _rowVals;
    private readonly FluentToolTip _toolTip;
    private readonly ContextMenuStrip _contextMenu;
    private readonly FluentToolStripRenderer _menuRenderer = new();
    private readonly Icon _appIcon;

    private ThemePalette _palette = ThemeManager.Current;
    private int _opacityPercent;
    private bool _isTopMost;
    private bool _pendingOpacitySave;
    private bool _dragging;
    private Point _dragStartCursor;
    private Point _dragStartForm;
    private Color _healthColor;
    private bool _isPreview;

    private FrmDebugOverlay(bool isPreview)
    {
        _isPreview = isPreview;
        _opacityPercent = isPreview
            ? DefaultOpacityPercent
            : Math.Clamp(Setting.Values.DebugOverlayOpacity, MinOpacityPercent, MaxOpacityPercent);
        _isTopMost = isPreview || Setting.Values.DebugOverlayTopMost;

        SuspendLayout();
        SetStyle(
            ControlStyles.OptimizedDoubleBuffer |
            ControlStyles.AllPaintingInWmPaint |
            ControlStyles.UserPaint |
            ControlStyles.ResizeRedraw,
            true);
        DoubleBuffered = true;
        AutoScaleMode = AutoScaleMode.None;
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        ShowInTaskbar = false;
        TopMost = _isTopMost;
        Opacity = _opacityPercent / 100.0;
        Text = Loc.T("桌无界 · 性能监控", "DWB · Performance");
        _appIcon = DwbIconFactory.CreateAppIcon();
        Icon = _appIcon;

        _toolTip = new FluentToolTip
        {
            AutomaticDelay = 300,
            AutoPopDelay = 6000,
        };

        _contextMenu = new ContextMenuStrip
        {
            Renderer = _menuRenderer,
            ShowImageMargin = true,
            Font = ThemePalette.CreateUiFont(9f),
            Padding = new Padding(4),
        };
        _contextMenu.Opening += OnContextMenuOpening;
        ContextMenuStrip = _contextMenu;

        _saveDebounceTimer = new System.Windows.Forms.Timer { Interval = SaveDebounceMs };
        _saveDebounceTimer.Tick += (_, _) => FlushPendingOpacitySave();

        float s = DeviceDpi / 96f;
        Size = new Size((int)Math.Round(356 * s), (int)Math.Round(250 * s));

        if (!isPreview)
        {
            Rectangle wa = Screen.PrimaryScreen?.WorkingArea ?? new Rectangle(0, 0, 1920, 1080);
            int margin = (int)Math.Round(16 * s);
            Location = new Point(wa.Right - Width - margin, wa.Bottom - Height - margin);
        }

        int padX = (int)Math.Round(14 * s);
        int headerY = (int)Math.Round(10 * s);

        var iconBox = new Panel
        {
            Location = new Point(padX, headerY + (int)Math.Round(1 * s)),
            Size = new Size((int)Math.Round(18 * s), (int)Math.Round(18 * s)),
            BackColor = Color.Transparent,
        };
        iconBox.Paint += (_, e) => DwbIconFactory.DrawInfinityAppTile(e.Graphics, new RectangleF(0, 0, iconBox.Width, iconBox.Height));
        HookDrag(iconBox);

        _lblTitle = new Label
        {
            Text = Loc.T("桌无界 · 性能监控", "DWB · Performance"),
            Font = ThemePalette.CreateUiFont(9f, FontStyle.Bold),
            AutoSize = true,
            Location = new Point(padX + (int)Math.Round(24 * s), headerY),
            BackColor = Color.Transparent,
        };
        HookDrag(_lblTitle);

        _lblClose = new Label
        {
            Text = "×",
            Font = ThemePalette.CreateUiFont(11f, FontStyle.Bold),
            AutoSize = false,
            Size = new Size((int)Math.Round(24 * s), (int)Math.Round(22 * s)),
            Location = new Point(Width - (int)Math.Round(28 * s), (int)Math.Round(6 * s)),
            TextAlign = ContentAlignment.MiddleCenter,
            Cursor = Cursors.Hand,
            BackColor = Color.Transparent,
            ContextMenuStrip = _contextMenu,
        };
        _lblClose.Click += (_, _) => Close();
        _lblClose.MouseEnter += (_, _) => _lblClose.ForeColor = _palette.Error;
        _lblClose.MouseLeave += (_, _) => _lblClose.ForeColor = _palette.MutedText;
        _lblClose.MouseWheel += OnOverlayMouseWheel;

        _pinButton = new PinToggleControl
        {
            Size = new Size((int)Math.Round(24 * s), (int)Math.Round(22 * s)),
            Location = new Point(_lblClose.Left - (int)Math.Round(26 * s), (int)Math.Round(6 * s)),
            Pinned = _isTopMost,
            ContextMenuStrip = _contextMenu,
        };
        _pinButton.Click += (_, _) => SetTopMost(!_isTopMost, persist: true);
        _pinButton.MouseWheel += OnOverlayMouseWheel;

        _opacityPill = new OpacityPillControl
        {
            Size = new Size((int)Math.Round(44 * s), (int)Math.Round(20 * s)),
            Location = new Point(_pinButton.Left - (int)Math.Round(50 * s), (int)Math.Round(7 * s)),
            OpacityPercent = _opacityPercent,
            ContextMenuStrip = _contextMenu,
        };
        _opacityPill.Click += (_, _) => CycleOpacityPreset();
        _opacityPill.MouseWheel += OnOverlayMouseWheel;

        _healthDot = new Panel
        {
            Size = new Size((int)Math.Round(8 * s), (int)Math.Round(8 * s)),
            Location = new Point(_opacityPill.Left - (int)Math.Round(14 * s), headerY + (int)Math.Round(6 * s)),
            BackColor = Color.Transparent,
        };
        _healthDot.Paint += (_, e) =>
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using var brush = new SolidBrush(_healthColor);
            e.Graphics.FillEllipse(brush, 0, 0, _healthDot.Width - 1, _healthDot.Height - 1);
        };
        HookDrag(_healthDot);

        string[] keys =
        {
            Loc.T("网络延迟", "RTT"),
            Loc.T("接收堆积", "RX Queue"),
            Loc.T("发送耗时", "TX Latency"),
            Loc.T("收发速率", "Throughput"),
            Loc.T("输入状态", "Input"),
            Loc.T("回报率", "Polling"),
        };
        _rowKeys = new Label[keys.Length];
        _rowVals = new Label[keys.Length];

        int rowY = (int)Math.Round(38 * s);
        int rowStep = (int)Math.Round(22 * s);
        int keyW = (int)Math.Round(74 * s);
        int valX = padX + keyW + (int)Math.Round(6 * s);
        int valW = Math.Max(80, Width - valX - padX);

        for (int i = 0; i < keys.Length; i++)
        {
            _rowKeys[i] = new Label
            {
                Text = keys[i],
                Font = ThemePalette.CreateUiFont(8f),
                AutoSize = false,
                Location = new Point(padX, rowY),
                Size = new Size(keyW, rowStep),
                TextAlign = ContentAlignment.MiddleLeft,
                BackColor = Color.Transparent,
            };
            HookDrag(_rowKeys[i]);

            _rowVals[i] = new Label
            {
                Text = "--",
                Font = ThemePalette.CreateMonoFont(8.25f, FontStyle.Bold),
                AutoSize = false,
                Location = new Point(valX, rowY),
                Size = new Size(valW, rowStep),
                TextAlign = ContentAlignment.MiddleRight,
                AutoEllipsis = true,
                BackColor = Color.Transparent,
            };
            if (i == 5)
            {
                _rowVals[i].Cursor = Cursors.Hand;
                _rowVals[i].ContextMenuStrip = _contextMenu;
                _rowVals[i].MouseWheel += OnOverlayMouseWheel;
                _rowVals[i].Click += (_, _) =>
                {
                    if (PollingRateMonitor.IsMeasuring)
                    {
                        PollingRateMonitor.Stop();
                    }
                    else
                    {
                        PollingRateMonitor.Start();
                    }

                    RefreshMetrics();
                };
            }
            else
            {
                HookDrag(_rowVals[i]);
            }

            Controls.Add(_rowKeys[i]);
            Controls.Add(_rowVals[i]);
            rowY += rowStep;
        }

        _chart = new FluentPerfChart
        {
            CompactMode = true,
            Location = new Point(padX, rowY + (int)Math.Round(6 * s)),
            Size = new Size(Width - (padX * 2), Height - rowY - (int)Math.Round(18 * s)),
        };
        HookDrag(_chart);

        Controls.Add(iconBox);
        Controls.Add(_lblTitle);
        Controls.Add(_healthDot);
        Controls.Add(_opacityPill);
        Controls.Add(_pinButton);
        Controls.Add(_lblClose);
        Controls.Add(_chart);

        HookDrag(this);

        ThemeManager.ThemeChanged += OnThemeChanged;
        LanguageManager.LanguageChanged += OnLanguageChanged;
        ApplyTheme(_palette);
        UpdateTooltips();
        RefreshMetrics();

        _refreshTimer = new System.Windows.Forms.Timer { Interval = 500 };
        _refreshTimer.Tick += (_, _) => RefreshMetrics();
        if (!isPreview)
        {
            _refreshTimer.Start();
        }

        ResumeLayout(true);
    }

    internal static bool IsOverlayVisible => _instance != null && !_instance.IsDisposed && _instance.Visible;

    internal static void ShowOverlay()
    {
        if (_instance != null && !_instance.IsDisposed)
        {
            _instance.Show();
            _instance.BringToFront();
            _instance.RefreshMetrics();
            return;
        }

        _instance = new FrmDebugOverlay(isPreview: false);
        _instance.Show();
    }

    internal static void CloseOverlay()
    {
        if (_instance != null && !_instance.IsDisposed)
        {
            FrmDebugOverlay form = _instance;
            _instance = null;
            form.Close();
            form.Dispose();
        }
    }

    internal static void RefreshIfVisible()
    {
        if (_instance != null && !_instance.IsDisposed && _instance.Visible)
        {
            if (_instance.InvokeRequired)
            {
                try
                {
                    _instance.BeginInvoke(new MethodInvoker(_instance.RefreshMetrics));
                }
                catch (ObjectDisposedException)
                {
                }
                catch (InvalidOperationException)
                {
                }
            }
            else
            {
                _instance.RefreshMetrics();
            }
        }
    }

    internal static void ApplySettingsIfVisible()
    {
        FrmDebugOverlay inst = _instance;
        if (inst == null || inst.IsDisposed || !inst.Visible)
        {
            return;
        }

        void Apply()
        {
            if (!inst.IsDisposed)
            {
                inst.SetOpacityPercent(Setting.Values.DebugOverlayOpacity, persist: false, debounceSave: false);
                inst.SetTopMost(Setting.Values.DebugOverlayTopMost, persist: false);
            }
        }

        if (inst.InvokeRequired)
        {
            try
            {
                inst.BeginInvoke(new MethodInvoker(Apply));
            }
            catch (ObjectDisposedException)
            {
            }
            catch (InvalidOperationException)
            {
            }
        }
        else
        {
            Apply();
        }
    }

    internal static FrmDebugOverlay CreatePreviewForm()
    {
        var form = new FrmDebugOverlay(isPreview: true);
        form.RefreshMetrics();
        return form;
    }

    public void ApplyTheme(ThemePalette palette)
    {
        _palette = palette ?? ThemeManager.Current;
        BackColor = _palette.CardBg;
        ForeColor = _palette.Text;
        _lblTitle.ForeColor = _palette.Text;
        _lblClose.ForeColor = _palette.MutedText;

        foreach (Label lbl in _rowKeys)
        {
            lbl.ForeColor = _palette.MutedText;
        }

        _menuRenderer.ApplyTheme(_palette);
        _contextMenu.BackColor = _palette.CardBg;
        _contextMenu.ForeColor = _palette.Text;
        _opacityPill.ApplyTheme(_palette);
        _pinButton.ApplyTheme(_palette);
        _chart.ApplyTheme(_palette);

        if (IsHandleCreated)
        {
            DwmHelper.ApplyRoundedCorners(Handle, small: false);
            DwmHelper.ApplyDarkTitleBar(Handle, _palette.IsDark);
        }

        RefreshMetrics();
        Invalidate(true);
    }

    internal void RefreshMetrics()
    {
        if (IsDisposed)
        {
            return;
        }

        PerformanceSnapshot snap = PerformanceDiagnostics.GetSnapshot();
        ThemePalette p = _palette ?? ThemeManager.Current;

        // Health indicator.
        if (snap.SendErrors > 0 || (snap.CurrentRttMs.HasValue && snap.CurrentRttMs.Value >= 40) || snap.RxBacklogFrames >= 100)
        {
            _healthColor = p.Error;
        }
        else if ((snap.CurrentRttMs.HasValue && snap.CurrentRttMs.Value >= 15) || snap.RxBacklogFrames >= 20 || snap.IntervalSendMaxMs >= 10 || snap.UsingHookFallback)
        {
            _healthColor = p.Warn;
        }
        else if (snap.Peers.Count > 0)
        {
            _healthColor = p.Success;
        }
        else
        {
            _healthColor = p.MutedText;
        }

        _healthDot.Invalidate();

        // Row 0: RTT
        if (snap.CurrentRttMs.HasValue)
        {
            _rowVals[0].Text = snap.UsingTcpRttFallback
                ? Loc.F("{0:F1}ms(TCP) 峰 {1:F1} 抖 {2:F1}", "{0:F1}ms(TCP) pk {1:F1} j {2:F1}", snap.CurrentRttMs.Value, snap.MaxRttMs ?? snap.CurrentRttMs.Value, snap.JitterMs ?? 0)
                : Loc.F("{0:F1}ms  峰值 {1:F1}  抖动 {2:F1}", "{0:F1}ms  pk {1:F1}  jit {2:F1}", snap.CurrentRttMs.Value, snap.MaxRttMs ?? snap.CurrentRttMs.Value, snap.JitterMs ?? 0);
            _rowVals[0].ForeColor = snap.CurrentRttMs.Value >= 40 ? p.Error : (snap.CurrentRttMs.Value >= 15 ? p.Warn : p.Success);
        }
        else
        {
            _rowVals[0].Text = snap.RttStatusText;
            _rowVals[0].ForeColor = p.MutedText;
        }

        // Row 1: RX backlog
        _rowVals[1].Text = Loc.F("{0}帧 ({1}B)  峰值 {2}帧", "{0}fr ({1}B)  pk {2}fr", snap.RxBacklogFrames, snap.RxBacklogBytes, snap.MaxRxBacklogFrames);
        _rowVals[1].ForeColor = snap.RxBacklogFrames >= 100 ? p.Error : (snap.RxBacklogFrames >= 20 ? p.Warn : p.Text);

        // Row 2: Send latency
        _rowVals[2].Text = Loc.F("本次峰 {0:F2}ms  历史峰 {1:F2}", "peak {0:F2}ms  max {1:F2}", snap.IntervalSendMaxMs, snap.SendMaxMs);
        _rowVals[2].ForeColor = snap.IntervalSendMaxMs >= 20 ? p.Error : (snap.IntervalSendMaxMs >= 5 ? p.Warn : p.Text);

        // Row 3: Throughput
        _rowVals[3].Text = Loc.F("TX {0}/s  RX {1}/s  去重 {2}/s", "TX {0}/s  RX {1}/s  dup {2}/s", snap.TxTotalPerSec, snap.RxTotalPerSec, snap.DupSkippedPerSec);
        _rowVals[3].ForeColor = p.Text;

        // Row 4: Hook / Input status
        _rowVals[4].Text = Loc.F("钩子 {0:F2}ms  {1}", "hook {0:F2}ms  {1}", snap.HookMaxMs, snap.UsingHookFallback ? Loc.T("回退模式", "Fallback") : "Raw Input");
        _rowVals[4].ForeColor = snap.UsingHookFallback ? p.Warn : p.Accent;

        // Row 5: Polling rate
        PollingRateSnapshot pr = PollingRateMonitor.GetSnapshot();
        if (_refreshTimer != null && !_isPreview)
        {
            int targetInterval = pr.IsMeasuring ? 150 : 500;
            if (_refreshTimer.Interval != targetInterval)
            {
                _refreshTimer.Interval = targetInterval;
            }
        }

        Color pollingAccent = FluentPollingRateCard.GetAccentColor(p);
        if (pr.IsMeasuring)
        {
            if (pr.NominalTierHz.HasValue && pr.CurrentHz.HasValue)
            {
                _rowVals[5].Text = Loc.F("{0:F0} Hz · {1}档 · {2:F0}%", "{0:F0} Hz · {1}Hz · {2:F0}%", pr.CurrentHz.Value, pr.NominalTierHz.Value, pr.WithinTenPercentRatio * 100.0);
            }
            else
            {
                _rowVals[5].Text = Loc.T("测量中 · 移动鼠标", "Measuring · Move");
            }

            _rowVals[5].ForeColor = pollingAccent;
        }
        else if (pr.ReadingCount > 0 && pr.NominalTierHz.HasValue)
        {
            _rowVals[5].Text = Loc.F("{0}Hz档 · ±10%内 {1:F0}%", "{0}Hz · ±10% {1:F0}%", pr.NominalTierHz.Value, pr.WithinTenPercentRatio * 100.0);
            _rowVals[5].ForeColor = p.Text;
        }
        else
        {
            _rowVals[5].Text = Loc.T("点击开始测量", "Click to measure");
            _rowVals[5].ForeColor = p.MutedText;
        }

        _chart.SetHistory(snap.History);
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        DwmHelper.ApplyRoundedCorners(Handle, small: false);
        DwmHelper.ApplyDarkTitleBar(Handle, _palette.IsDark);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        float s = DeviceDpi / 96f;
        using var borderPen = new Pen(_palette.Border, Math.Max(1f, s));
        var rect = new RectangleF(0.5f, 0.5f, Width - 2f, Height - 2f);
        using GraphicsPath path = FluentGraphics.CreateRoundedRect(rect, 8f * s);
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        e.Graphics.DrawPath(borderPen, path);

        using var sepPen = new Pen(_palette.Separator, 1f);
        int sepY = (int)Math.Round(33 * s);
        e.Graphics.DrawLine(sepPen, (int)Math.Round(12 * s), sepY, Width - (int)Math.Round(12 * s), sepY);
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == Keys.Escape && PollingRateMonitor.IsMeasuring)
        {
            PollingRateMonitor.Stop();
            RefreshMetrics();
            return true;
        }

        if (keyData is Keys.Oemplus or Keys.Add)
        {
            SetOpacityPercent(_opacityPercent + OpacityWheelStep, persist: true, debounceSave: true);
            return true;
        }

        if (keyData is Keys.OemMinus or Keys.Subtract)
        {
            SetOpacityPercent(_opacityPercent - OpacityWheelStep, persist: true, debounceSave: true);
            return true;
        }

        return base.ProcessCmdKey(ref msg, keyData);
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        FlushPendingOpacitySave();
        base.OnFormClosing(e);
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        if (!_isPreview && ReferenceEquals(_instance, this))
        {
            _instance = null;
        }

        if (!_isPreview && (Common.MatrixForm == null || Common.MatrixForm.IsDisposed || !Common.MatrixForm.Visible))
        {
            PollingRateMonitor.Stop();
        }

        base.OnFormClosed(e);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            ThemeManager.ThemeChanged -= OnThemeChanged;
            LanguageManager.LanguageChanged -= OnLanguageChanged;
            _saveDebounceTimer?.Stop();
            _saveDebounceTimer?.Dispose();
            _refreshTimer?.Stop();
            _refreshTimer?.Dispose();
            _contextMenu?.Dispose();
            _toolTip?.Dispose();
            _appIcon?.Dispose();
        }

        base.Dispose(disposing);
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
                BeginInvoke(new MethodInvoker(ApplyLanguage));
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

        Text = Loc.T("桌无界 · 性能监控", "DWB · Performance");
        _lblTitle.Text = Loc.T("桌无界 · 性能监控", "DWB · Performance");
        _rowKeys[0].Text = Loc.T("网络延迟", "RTT");
        _rowKeys[1].Text = Loc.T("接收堆积", "RX Queue");
        _rowKeys[2].Text = Loc.T("发送耗时", "TX Latency");
        _rowKeys[3].Text = Loc.T("收发速率", "Throughput");
        _rowKeys[4].Text = Loc.T("输入状态", "Input");
        _rowKeys[5].Text = Loc.T("回报率", "Polling");
        UpdateTooltips();
        RefreshMetrics();
        Invalidate(true);
    }

    private void UpdateTooltips()
    {
        if (_toolTip == null || IsDisposed)
        {
            return;
        }

        _toolTip.SetToolTip(
            _opacityPill,
            Loc.T(
                "左键点击切换预设 · 滚轮微调透明度 · 右键打开菜单",
                "Click to cycle preset · Scroll to adjust · Right-click for menu"));
        _toolTip.SetToolTip(
            _pinButton,
            _isTopMost
                ? Loc.T("已置顶（点击取消置顶）", "Pinned on top (click to unpin)")
                : Loc.T("未置顶（点击置顶窗口）", "Not pinned (click to pin on top)"));
        _toolTip.SetToolTip(_lblClose, Loc.T("关闭", "Close"));
    }

    private void CycleOpacityPreset()
    {
        int next = CycleOpacityPresets[0];
        foreach (int preset in CycleOpacityPresets)
        {
            if (preset < _opacityPercent)
            {
                next = preset;
                break;
            }
        }

        SetOpacityPercent(next, persist: true, debounceSave: false);
    }

    private void SetOpacityPercent(int percent, bool persist, bool debounceSave)
    {
        int clamped = Math.Clamp(percent, MinOpacityPercent, MaxOpacityPercent);
        if (clamped == _opacityPercent)
        {
            return;
        }

        _opacityPercent = clamped;
        Opacity = clamped / 100.0;
        _opacityPill.OpacityPercent = clamped;

        if (persist && !_isPreview)
        {
            if (debounceSave)
            {
                _pendingOpacitySave = true;
                _saveDebounceTimer.Stop();
                _saveDebounceTimer.Start();
            }
            else
            {
                _pendingOpacitySave = false;
                _saveDebounceTimer.Stop();
                Setting.Values.DebugOverlayOpacity = clamped;
            }
        }
    }

    private void FlushPendingOpacitySave()
    {
        _saveDebounceTimer?.Stop();
        if (_pendingOpacitySave && !_isPreview)
        {
            _pendingOpacitySave = false;
            Setting.Values.DebugOverlayOpacity = _opacityPercent;
        }
    }

    private void SetTopMost(bool topMost, bool persist)
    {
        _isTopMost = topMost;
        TopMost = topMost;
        _pinButton.Pinned = topMost;
        UpdateTooltips();

        if (persist && !_isPreview)
        {
            Setting.Values.DebugOverlayTopMost = topMost;
        }
    }

    private void OnOverlayMouseWheel(object sender, MouseEventArgs e)
    {
        if (e is HandledMouseEventArgs hme)
        {
            if (hme.Handled)
            {
                return;
            }

            hme.Handled = true;
        }

        int step = Math.Sign(e.Delta) * OpacityWheelStep;
        if (step == 0)
        {
            return;
        }

        SetOpacityPercent(_opacityPercent + step, persist: true, debounceSave: true);
    }

    private void OnContextMenuOpening(object sender, System.ComponentModel.CancelEventArgs e)
    {
        ThemePalette p = _palette ?? ThemeManager.Current;
        _menuRenderer.ApplyTheme(p);
        _contextMenu.BackColor = p.CardBg;
        _contextMenu.ForeColor = p.Text;
        _contextMenu.Items.Clear();

        var header = new ToolStripMenuItem(Loc.F("窗口透明度 ({0}%)", "Overlay Opacity ({0}%)", _opacityPercent))
        {
            Enabled = false,
            ForeColor = p.MutedText,
        };
        _contextMenu.Items.Add(header);
        _contextMenu.Items.Add(new ToolStripSeparator());

        foreach (int preset in MenuOpacityPresets)
        {
            int target = preset;
            var item = new ToolStripMenuItem($"{target}%")
            {
                Checked = _opacityPercent == target,
                ForeColor = p.Text,
            };
            item.Click += (_, _) => SetOpacityPercent(target, persist: true, debounceSave: false);
            _contextMenu.Items.Add(item);
        }

        var resetItem = new ToolStripMenuItem(Loc.F("恢复默认 ({0}%)", "Reset Default ({0}%)", DefaultOpacityPercent))
        {
            ForeColor = p.Text,
        };
        resetItem.Click += (_, _) => SetOpacityPercent(DefaultOpacityPercent, persist: true, debounceSave: false);
        _contextMenu.Items.Add(resetItem);

        _contextMenu.Items.Add(new ToolStripSeparator());

        var topMostItem = new ToolStripMenuItem(Loc.T("窗口置顶", "Always on Top"))
        {
            Checked = _isTopMost,
            ForeColor = p.Text,
        };
        topMostItem.Click += (_, _) => SetTopMost(!_isTopMost, persist: true);
        _contextMenu.Items.Add(topMostItem);

        if (_contextMenu.IsHandleCreated)
        {
            DwmHelper.ApplyRoundedCorners(_contextMenu.Handle, small: true);
            DwmHelper.ApplyDarkTitleBar(_contextMenu.Handle, p.IsDark);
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

    private void HookDrag(Control control)
    {
        control.ContextMenuStrip = _contextMenu;
        control.MouseWheel += OnOverlayMouseWheel;
        control.MouseDown += (_, e) =>
        {
            if (e.Button == MouseButtons.Left)
            {
                _dragging = true;
                _dragStartCursor = Cursor.Position;
                _dragStartForm = Location;
            }
        };
        control.MouseMove += (_, _) =>
        {
            if (_dragging)
            {
                Point cur = Cursor.Position;
                Location = new Point(_dragStartForm.X + (cur.X - _dragStartCursor.X), _dragStartForm.Y + (cur.Y - _dragStartCursor.Y));
            }
        };
        control.MouseUp += (_, _) => _dragging = false;
    }

    private sealed class OpacityPillControl : Control, IThemeAware
    {
        private ThemePalette _palette = ThemeManager.Current;
        private Font _font;
        private int _opacityPercent = DefaultOpacityPercent;
        private bool _hovered;
        private bool _pressed;

        internal OpacityPillControl()
        {
            SetStyle(
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.UserPaint |
                ControlStyles.ResizeRedraw,
                true);
            DoubleBuffered = true;
            Cursor = Cursors.Hand;
            TabStop = false;
            _font = ThemePalette.CreateMonoFont(7.5f, FontStyle.Bold);
        }

        [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
        internal int OpacityPercent
        {
            get => _opacityPercent;
            set
            {
                if (_opacityPercent != value)
                {
                    _opacityPercent = value;
                    Invalidate();
                }
            }
        }

        public void ApplyTheme(ThemePalette palette)
        {
            _palette = palette ?? ThemeManager.Current;
            Invalidate();
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            base.OnMouseEnter(e);
            _hovered = true;
            Invalidate();
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            _hovered = false;
            _pressed = false;
            Invalidate();
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button == MouseButtons.Left)
            {
                _pressed = true;
                Invalidate();
            }
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (_pressed)
            {
                _pressed = false;
                Invalidate();
            }
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            Color bg = Parent != null && Parent.BackColor.A == 255 ? Parent.BackColor : _palette.CardBg;
            e.Graphics.Clear(bg);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            ThemePalette p = _palette ?? ThemeManager.Current;
            float s = DeviceDpi / 96f;
            float penWidth = Math.Max(1f, s);
            float inset = penWidth / 2f;
            var rect = new RectangleF(inset, inset, Width - 1f - (inset * 2f), Height - 1f - (inset * 2f));
            if (rect.Width <= 0f || rect.Height <= 0f)
            {
                return;
            }

            Color fill = _pressed ? p.PressedBg : (_hovered ? p.HoverBg : p.CardSubBg);
            Color border = _hovered || _pressed ? p.Accent : p.Border;
            Color text = _hovered || _pressed ? p.Text : p.MutedText;

            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using (GraphicsPath path = FluentGraphics.CreateRoundedRect(rect, rect.Height / 2f))
            using (var fillBrush = new SolidBrush(fill))
            using (var borderPen = new Pen(border, penWidth))
            {
                e.Graphics.FillPath(fillBrush, path);
                e.Graphics.DrawPath(borderPen, path);
            }

            TextRenderer.DrawText(
                e.Graphics,
                string.Create(CultureInfo.InvariantCulture, $"{_opacityPercent}%"),
                _font,
                ClientRectangle,
                text,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _font?.Dispose();
                _font = null;
            }

            base.Dispose(disposing);
        }
    }

    private sealed class PinToggleControl : Control, IThemeAware
    {
        private ThemePalette _palette = ThemeManager.Current;
        private bool _pinned = true;
        private bool _hovered;
        private bool _pressed;

        internal PinToggleControl()
        {
            SetStyle(
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.UserPaint |
                ControlStyles.ResizeRedraw,
                true);
            DoubleBuffered = true;
            Cursor = Cursors.Hand;
            TabStop = false;
        }

        [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
        internal bool Pinned
        {
            get => _pinned;
            set
            {
                if (_pinned != value)
                {
                    _pinned = value;
                    Invalidate();
                }
            }
        }

        public void ApplyTheme(ThemePalette palette)
        {
            _palette = palette ?? ThemeManager.Current;
            Invalidate();
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            base.OnMouseEnter(e);
            _hovered = true;
            Invalidate();
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            _hovered = false;
            _pressed = false;
            Invalidate();
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button == MouseButtons.Left)
            {
                _pressed = true;
                Invalidate();
            }
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (_pressed)
            {
                _pressed = false;
                Invalidate();
            }
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            Color bg = Parent != null && Parent.BackColor.A == 255 ? Parent.BackColor : _palette.CardBg;
            e.Graphics.Clear(bg);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            ThemePalette p = _palette ?? ThemeManager.Current;
            Graphics g = e.Graphics;
            float s = DeviceDpi / 96f;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            float inset = 0.5f * s;
            var bgRect = new RectangleF(inset, inset, Width - 1f - (inset * 2f), Height - 1f - (inset * 2f));
            if (bgRect.Width > 0f && bgRect.Height > 0f && (_pinned || _hovered || _pressed))
            {
                Color fill = _pinned
                    ? (_pressed ? p.PressedBg : p.AccentSoft)
                    : (_pressed ? p.PressedBg : p.HoverBg);
                using GraphicsPath path = FluentGraphics.CreateRoundedRect(bgRect, 5f * s);
                using var fillBrush = new SolidBrush(fill);
                g.FillPath(fillBrush, path);

                if (_pinned && _hovered)
                {
                    using var borderPen = new Pen(p.Accent, Math.Max(1f, s));
                    g.DrawPath(borderPen, path);
                }
            }

            Color fg = _pinned ? p.Accent : (_hovered || _pressed ? p.Text : p.MutedText);
            float cx = Width / 2f;
            float cy = Height / 2f;

            GraphicsState state = g.Save();
            try
            {
                g.TranslateTransform(cx, cy);
                if (!_pinned)
                {
                    g.RotateTransform(45f);
                }

                float stroke = Math.Max(1.25f, 1.35f * s);
                using var pen = new Pen(fg, stroke)
                {
                    StartCap = LineCap.Round,
                    EndCap = LineCap.Round,
                    LineJoin = LineJoin.Round,
                };
                using var fillBrush = new SolidBrush(fg);

                // Pushpin cap & flared base (centered around origin).
                float capHalfW = 2.6f * s;
                float capY = -5.2f * s;
                float bodyY = -0.2f * s;
                float baseHalfW = 4.2f * s;
                float baseY = 1.6f * s;
                float needleTipY = 5.6f * s;

                using (var head = new GraphicsPath())
                {
                    head.AddLine(-capHalfW, capY, capHalfW, capY);
                    head.AddLine(capHalfW, capY, capHalfW - (0.3f * s), bodyY);
                    head.AddLine(capHalfW - (0.3f * s), bodyY, baseHalfW, baseY);
                    head.AddLine(baseHalfW, baseY, -baseHalfW, baseY);
                    head.AddLine(-baseHalfW, baseY, -(capHalfW - (0.3f * s)), bodyY);
                    head.CloseFigure();

                    if (_pinned)
                    {
                        g.FillPath(fillBrush, head);
                    }
                    else
                    {
                        g.DrawPath(pen, head);
                    }
                }

                // Needle
                g.DrawLine(pen, 0f, baseY, 0f, needleTipY);
            }
            finally
            {
                g.Restore(state);
            }
        }
    }
}
