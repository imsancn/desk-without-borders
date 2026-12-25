// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (c) 2026 imsancn
// Based on Microsoft PowerToys Mouse without Borders (MIT License).

using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Windows.Forms;

using MouseWithoutBorders.Controls.Fluent;
using MouseWithoutBorders.Core;
using MouseWithoutBorders.Localization;
using MouseWithoutBorders.Theme;

namespace MouseWithoutBorders;

internal sealed class FrmDebugOverlay : System.Windows.Forms.Form, IThemeAware
{
    private static FrmDebugOverlay _instance;

    private readonly System.Windows.Forms.Timer _refreshTimer;
    private readonly FluentPerfChart _chart;
    private readonly Label _lblTitle;
    private readonly Label _lblClose;
    private readonly Panel _healthDot;
    private readonly Label[] _rowKeys;
    private readonly Label[] _rowVals;
    private readonly Icon _appIcon;

    private ThemePalette _palette = ThemeManager.Current;
    private bool _dragging;
    private Point _dragStartCursor;
    private Point _dragStartForm;
    private Color _healthColor;
    private bool _isPreview;

    private FrmDebugOverlay(bool isPreview)
    {
        _isPreview = isPreview;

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
        TopMost = true;
        Opacity = 0.94;
        Text = Loc.T("桌无界 · 性能监控", "DWB · Performance");
        _appIcon = DwbIconFactory.CreateAppIcon();
        Icon = _appIcon;

        float s = DeviceDpi / 96f;
        Size = new Size((int)Math.Round(356 * s), (int)Math.Round(228 * s));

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
            Location = new Point(Width - (int)Math.Round(28 * s), (int)Math.Round(7 * s)),
            TextAlign = ContentAlignment.MiddleCenter,
            Cursor = Cursors.Hand,
            BackColor = Color.Transparent,
        };
        _lblClose.Click += (_, _) => Close();
        _lblClose.MouseEnter += (_, _) => _lblClose.ForeColor = _palette.Error;
        _lblClose.MouseLeave += (_, _) => _lblClose.ForeColor = _palette.MutedText;

        _healthDot = new Panel
        {
            Size = new Size((int)Math.Round(8 * s), (int)Math.Round(8 * s)),
            Location = new Point(_lblClose.Left - (int)Math.Round(14 * s), headerY + (int)Math.Round(6 * s)),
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
            HookDrag(_rowVals[i]);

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
        Controls.Add(_lblClose);
        Controls.Add(_chart);

        HookDrag(this);

        ThemeManager.ThemeChanged += OnThemeChanged;
        LanguageManager.LanguageChanged += OnLanguageChanged;
        ApplyTheme(_palette);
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
            _rowVals[0].Text = Loc.F("{0:F1}ms  峰值 {1:F1}  抖动 {2:F1}", "{0:F1}ms  pk {1:F1}  jit {2:F1}", snap.CurrentRttMs.Value, snap.MaxRttMs ?? snap.CurrentRttMs.Value, snap.JitterMs ?? 0);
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

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        if (!_isPreview && ReferenceEquals(_instance, this))
        {
            _instance = null;
        }

        base.OnFormClosed(e);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            ThemeManager.ThemeChanged -= OnThemeChanged;
            LanguageManager.LanguageChanged -= OnLanguageChanged;
            _refreshTimer?.Stop();
            _refreshTimer?.Dispose();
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
        RefreshMetrics();
        Invalidate(true);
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
}
