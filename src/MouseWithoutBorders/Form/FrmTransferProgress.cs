// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (c) 2026 imsancn
// Based on Microsoft PowerToys Mouse without Borders (MIT License).

using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Windows.Forms;

using MouseWithoutBorders.Controls.Fluent;
using MouseWithoutBorders.Core;
using MouseWithoutBorders.Localization;
using MouseWithoutBorders.Theme;

namespace MouseWithoutBorders;

internal sealed class FrmTransferProgress : System.Windows.Forms.Form, IThemeAware
{
    private const int WsExToolWindow = 0x00000080;
    private const int WsExNoActivate = 0x08000000;
    private const int WmMouseActivate = 0x0021;
    private const int MaNoActivate = 3;

    private const int CompletedAutoDismissMs = 2500;
    private const int ErrorAutoDismissMs = 4000;

    private static readonly LatestUiUpdate<TransferProgressSnapshot> UiUpdater = new(ApplySnapshotOnUiThread);
    private static FrmTransferProgress _instance;
    private static bool _trackerHooked;

    private readonly Panel _statusDot;
    private readonly Label _lblTitle;
    private readonly Label _lblPercent;
    private readonly Label _lblClose;
    private readonly Label _lblFileName;
    private readonly TransferProgressBar _progressBar;
    private readonly Label _lblStats;
    private readonly FluentButton _btnAction;

    private readonly System.Windows.Forms.Timer _indeterminateTimer;
    private readonly System.Windows.Forms.Timer _dismissTimer;

    private ThemePalette _palette = ThemeManager.Current;
    private TransferProgressSnapshot _snapshot;
    private Color _statusColor;
    private bool _hasPositioned;
    private bool _dragging;
    private Point _dragStartCursor;
    private Point _dragStartForm;
    private bool _hovered;
    private int _pendingDismissMs;
    private bool _isClosingByUser;
    private float _scale = 1f;

    private FrmTransferProgress()
    {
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
        Opacity = 0.96;
        Text = Loc.T("桌无界 · 文件传输", "DWB · File Transfer");

        _scale = DeviceDpi / 96f;
        int w = S(352);
        int h = S(118);
        Size = new Size(w, h);

        int padX = S(14);
        int headerY = S(11);

        _statusDot = new Panel
        {
            Size = new Size(S(8), S(8)),
            Location = new Point(padX, headerY + S(5)),
            BackColor = Color.Transparent,
        };
        _statusDot.Paint += (_, e) =>
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using var brush = new SolidBrush(_statusColor);
            e.Graphics.FillEllipse(brush, 0, 0, _statusDot.Width - 1, _statusDot.Height - 1);
        };
        HookDrag(_statusDot);

        _lblClose = new Label
        {
            Text = "×",
            Font = ThemePalette.CreateUiFont(11f, FontStyle.Bold),
            AutoSize = false,
            Size = new Size(S(22), S(20)),
            Location = new Point(w - S(30), S(8)),
            TextAlign = ContentAlignment.MiddleCenter,
            Cursor = Cursors.Hand,
            BackColor = Color.Transparent,
        };
        _lblClose.Click += (_, _) => HideOverlay();
        _lblClose.MouseEnter += (_, _) =>
        {
            _hovered = true;
            PauseDismissTimer();
            _lblClose.ForeColor = _palette.Error;
        };
        _lblClose.MouseLeave += (_, _) =>
        {
            _lblClose.ForeColor = _palette.MutedText;
            ResumeDismissTimerIfLeft();
        };

        _lblPercent = new Label
        {
            Text = string.Empty,
            Font = ThemePalette.CreateMonoFont(8.5f, FontStyle.Bold),
            AutoSize = false,
            Size = new Size(S(46), S(18)),
            Location = new Point(_lblClose.Left - S(48), headerY),
            TextAlign = ContentAlignment.MiddleRight,
            BackColor = Color.Transparent,
        };
        HookDrag(_lblPercent);

        _lblTitle = new Label
        {
            Text = string.Empty,
            Font = ThemePalette.CreateUiFont(9f, FontStyle.Bold),
            AutoSize = false,
            Location = new Point(padX + S(14), headerY),
            Size = new Size(Math.Max(80, _lblPercent.Left - (padX + S(18))), S(18)),
            TextAlign = ContentAlignment.MiddleLeft,
            AutoEllipsis = true,
            BackColor = Color.Transparent,
        };
        HookDrag(_lblTitle);

        _lblFileName = new Label
        {
            Text = string.Empty,
            Font = ThemePalette.CreateUiFont(8.25f),
            AutoSize = false,
            Location = new Point(padX, S(34)),
            Size = new Size(w - (padX * 2), S(18)),
            TextAlign = ContentAlignment.MiddleLeft,
            AutoEllipsis = true,
            BackColor = Color.Transparent,
        };
        HookDrag(_lblFileName);

        _progressBar = new TransferProgressBar
        {
            Location = new Point(padX, S(59)),
            Size = new Size(w - (padX * 2), S(6)),
        };
        HookDrag(_progressBar);

        _btnAction = new FluentButton
        {
            Variant = FluentButtonVariant.Secondary,
            Size = new Size(S(74), S(26)),
            Location = new Point(w - padX - S(74), S(78)),
            Font = ThemePalette.CreateUiFont(8f),
            CornerRadius = 5f,
            Visible = false,
        };
        _btnAction.Click += OnActionButtonClick;

        _lblStats = new Label
        {
            Text = string.Empty,
            Font = ThemePalette.CreateUiFont(7.75f),
            AutoSize = false,
            Location = new Point(padX, S(81)),
            Size = new Size(w - (padX * 2), S(20)),
            TextAlign = ContentAlignment.MiddleLeft,
            AutoEllipsis = true,
            BackColor = Color.Transparent,
        };
        HookDrag(_lblStats);

        Controls.Add(_statusDot);
        Controls.Add(_lblTitle);
        Controls.Add(_lblPercent);
        Controls.Add(_lblClose);
        Controls.Add(_lblFileName);
        Controls.Add(_progressBar);
        Controls.Add(_lblStats);
        Controls.Add(_btnAction);

        HookDrag(this);
        HookHover(this);
        foreach (Control child in Controls)
        {
            if (child != _lblClose)
            {
                HookHover(child);
            }
        }

        _indeterminateTimer = new System.Windows.Forms.Timer { Interval = 30 };
        _indeterminateTimer.Tick += (_, _) => _progressBar.AdvanceMarquee();

        _dismissTimer = new System.Windows.Forms.Timer();
        _dismissTimer.Tick += (_, _) =>
        {
            _dismissTimer.Stop();
            _pendingDismissMs = 0;
            HideOverlay();
        };

        ThemeManager.ThemeChanged += OnThemeChanged;
        LanguageManager.LanguageChanged += OnLanguageChanged;
        ApplyTheme(_palette);

        ResumeLayout(true);
    }

    protected override bool ShowWithoutActivation => true;

    protected override CreateParams CreateParams
    {
        get
        {
            CreateParams cp = base.CreateParams;
            cp.ExStyle |= WsExToolWindow | WsExNoActivate;
            return cp;
        }
    }

    internal static void BindToTracker()
    {
        if (Common.RunOnLogonDesktop || Common.RunOnScrSaverDesktop || _trackerHooked)
        {
            return;
        }

        _trackerHooked = true;
        TransferProgressTracker.Updated += OnTrackerUpdated;
    }

    internal static void CloseOverlay()
    {
        if (_trackerHooked)
        {
            TransferProgressTracker.Updated -= OnTrackerUpdated;
            _trackerHooked = false;
        }

        FrmTransferProgress form = _instance;
        _instance = null;
        if (form != null && !form.IsDisposed)
        {
            form._indeterminateTimer.Stop();
            form._dismissTimer.Stop();
            form._isClosingByUser = true;
            form.Close();
            form.Dispose();
        }
    }

    private static void OnTrackerUpdated(TransferProgressSnapshot snapshot)
    {
        if (Common.RunOnLogonDesktop || Common.RunOnScrSaverDesktop)
        {
            return;
        }

        Control owner = Common.MainForm;
        if (owner == null || owner.IsDisposed || !owner.IsHandleCreated)
        {
            return;
        }

        UiUpdater.Post(owner, snapshot);
    }

    private static void ApplySnapshotOnUiThread(TransferProgressSnapshot snapshot)
    {
        if (Common.RunOnLogonDesktop || Common.RunOnScrSaverDesktop)
        {
            return;
        }

        if (_instance == null || _instance.IsDisposed)
        {
            _instance = new FrmTransferProgress();
        }

        _instance.UpdateSnapshot(snapshot);
    }

    public void ApplyTheme(ThemePalette palette)
    {
        _palette = palette ?? ThemeManager.Current;
        BackColor = _palette.CardBg;
        ForeColor = _palette.Text;
        _lblTitle.ForeColor = _palette.Text;
        _lblPercent.ForeColor = _palette.Text;
        _lblClose.ForeColor = _palette.MutedText;
        _lblFileName.ForeColor = _palette.Text;
        _lblStats.ForeColor = _palette.MutedText;
        _progressBar.ApplyTheme(_palette);
        _btnAction.ApplyTheme(_palette);

        if (IsHandleCreated)
        {
            DwmHelper.ApplyRoundedCorners(Handle, small: false);
            DwmHelper.ApplyDarkTitleBar(Handle, _palette.IsDark);
        }

        RenderSnapshot();
        Invalidate(true);
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        DwmHelper.ApplyRoundedCorners(Handle, small: false);
        DwmHelper.ApplyDarkTitleBar(Handle, _palette.IsDark);
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == WmMouseActivate)
        {
            m.Result = (IntPtr)MaNoActivate;
            return;
        }

        base.WndProc(ref m);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        using var borderPen = new Pen(_palette.Border, 1f);
        e.Graphics.DrawRectangle(borderPen, 0, 0, Width - 1, Height - 1);
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (!_isClosingByUser && e.CloseReason == CloseReason.UserClosing)
        {
            e.Cancel = true;
            HideOverlay();
            return;
        }

        base.OnFormClosing(e);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            ThemeManager.ThemeChanged -= OnThemeChanged;
            LanguageManager.LanguageChanged -= OnLanguageChanged;
            _indeterminateTimer.Stop();
            _indeterminateTimer.Dispose();
            _dismissTimer.Stop();
            _dismissTimer.Dispose();
        }

        base.Dispose(disposing);
    }

    private void UpdateSnapshot(TransferProgressSnapshot snapshot)
    {
        _snapshot = snapshot;
        _pendingDismissMs = 0;
        _dismissTimer.Stop();

        if (!_hasPositioned)
        {
            PositionNearCursorScreen();
            _hasPositioned = true;
        }

        RenderSnapshot();

        if (!Visible)
        {
            Show();
        }

        if (snapshot.Phase == TransferPhase.Connecting)
        {
            if (!_indeterminateTimer.Enabled)
            {
                _indeterminateTimer.Start();
            }
        }
        else
        {
            _indeterminateTimer.Stop();
        }

        int dismissDelay = snapshot.Phase switch
        {
            TransferPhase.Completed => CompletedAutoDismissMs,
            TransferPhase.Failed => ErrorAutoDismissMs,
            TransferPhase.Canceled => ErrorAutoDismissMs,
            _ => 0,
        };

        if (dismissDelay > 0)
        {
            _pendingDismissMs = dismissDelay;
            if (!_hovered)
            {
                _dismissTimer.Interval = dismissDelay;
                _dismissTimer.Start();
            }
        }
    }

    private void RenderSnapshot()
    {
        TransferProgressSnapshot s = _snapshot;
        ThemePalette p = _palette ?? ThemeManager.Current;

        if (s.TransferId == 0)
        {
            return;
        }

        string remote = string.IsNullOrWhiteSpace(s.RemoteMachine) ? "--" : s.RemoteMachine;
        switch (s.Phase)
        {
            case TransferPhase.Connecting:
                _statusColor = p.Accent;
                _lblTitle.Text = Loc.F("正在连接 {0}...", "Connecting to {0}...", remote);
                _lblPercent.Text = string.Empty;
                _progressBar.SetState(indeterminate: true, ratio: 0f, fillColor: p.Accent);
                _lblFileName.Text = string.IsNullOrEmpty(s.FileName)
                    ? Loc.T("正在准备文件传输...", "Preparing file transfer...")
                    : s.FileName;
                _lblStats.Text = Loc.T("正在建立安全传输通道", "Establishing secure transfer channel");
                break;

            case TransferPhase.Transferring:
                _statusColor = p.Accent;
                _lblTitle.Text = s.Direction == TransferDirection.Receiving
                    ? Loc.F("正在从 {0} 接收", "Receiving from {0}", remote)
                    : Loc.F("正在发送至 {0}", "Sending to {0}", remote);
                if (s.ProgressRatio >= 0)
                {
                    int pct = (int)Math.Clamp(Math.Round(s.ProgressRatio * 100.0), 0, 100);
                    _lblPercent.Text = string.Create(CultureInfo.InvariantCulture, $"{pct}%");
                    _progressBar.SetState(indeterminate: false, ratio: (float)s.ProgressRatio, fillColor: p.Accent);
                }
                else
                {
                    _lblPercent.Text = string.Empty;
                    _progressBar.SetState(indeterminate: true, ratio: 0f, fillColor: p.Accent);
                }

                _lblFileName.Text = string.IsNullOrEmpty(s.FileName) ? "--" : s.FileName;
                string sizeProgress = s.TotalBytes > 0
                    ? $"{TransferProgressTracker.FormatBytes(s.BytesTransferred)} / {TransferProgressTracker.FormatBytes(s.TotalBytes)}"
                    : TransferProgressTracker.FormatBytes(s.BytesTransferred);
                string speedText = TransferProgressTracker.FormatSpeed(s.BytesPerSecond);
                string etaText = TransferProgressTracker.FormatEta(s.EstimatedRemaining);
                _lblStats.Text = string.IsNullOrEmpty(etaText)
                    ? $"{sizeProgress} · {speedText}"
                    : $"{sizeProgress} · {speedText} · {etaText}";
                break;

            case TransferPhase.Completed:
                _statusColor = p.Success;
                _lblTitle.Text = s.Direction == TransferDirection.Receiving
                    ? Loc.T("接收完成", "Receive complete")
                    : Loc.T("发送完成", "Send complete");
                _lblPercent.Text = "100%";
                _progressBar.SetState(indeterminate: false, ratio: 1f, fillColor: p.Success);
                _lblFileName.Text = string.IsNullOrEmpty(s.FileName) ? "--" : s.FileName;
                string avgSpeed = TransferProgressTracker.FormatSpeed(s.BytesPerSecond);
                _lblStats.Text = s.BytesPerSecond > 0
                    ? $"{TransferProgressTracker.FormatBytes(s.TotalBytes)} · {avgSpeed}"
                    : TransferProgressTracker.FormatBytes(s.TotalBytes);
                break;

            case TransferPhase.Failed:
                _statusColor = p.Error;
                _lblTitle.Text = Loc.T("传输失败", "Transfer failed");
                _lblPercent.Text = string.Empty;
                _progressBar.SetState(indeterminate: false, ratio: Math.Max(0f, (float)s.ProgressRatio), fillColor: p.Error);
                _lblFileName.Text = string.IsNullOrEmpty(s.FileName) ? remote : s.FileName;
                _lblStats.Text = string.IsNullOrWhiteSpace(s.StatusMessage)
                    ? Loc.T("未能完成文件传输。", "Unable to complete file transfer.")
                    : s.StatusMessage;
                break;

            case TransferPhase.Canceled:
                _statusColor = p.MutedText;
                _lblTitle.Text = Loc.T("已取消传输", "Transfer canceled");
                _lblPercent.Text = string.Empty;
                _progressBar.SetState(indeterminate: false, ratio: Math.Max(0f, (float)s.ProgressRatio), fillColor: p.MutedText);
                _lblFileName.Text = string.IsNullOrEmpty(s.FileName) ? remote : s.FileName;
                _lblStats.Text = Loc.T("文件传输已被取消。", "The file transfer was canceled.");
                break;
        }

        _statusDot.Invalidate();

        bool showCancel = (s.Phase is TransferPhase.Connecting or TransferPhase.Transferring) && s.CanCancel;
        bool showOpenFolder = s.Phase == TransferPhase.Completed
            && s.Direction == TransferDirection.Receiving
            && !string.IsNullOrWhiteSpace(s.DestinationFolder);

        if (showCancel)
        {
            _btnAction.Text = Loc.T("取消", "Cancel");
            _btnAction.Variant = FluentButtonVariant.Secondary;
            _btnAction.Visible = true;
        }
        else if (showOpenFolder)
        {
            _btnAction.Text = Loc.T("打开目录", "Open");
            _btnAction.Variant = FluentButtonVariant.Secondary;
            _btnAction.Visible = true;
        }
        else
        {
            _btnAction.Visible = false;
        }

        int padX = S(14);
        _lblStats.Width = _btnAction.Visible
            ? Math.Max(S(100), _btnAction.Left - padX - S(8))
            : Width - (padX * 2);
    }

    private void OnActionButtonClick(object sender, EventArgs e)
    {
        TransferProgressSnapshot s = _snapshot;
        if (s.Phase is TransferPhase.Connecting or TransferPhase.Transferring)
        {
            if (s.CanCancel)
            {
                _ = TransferProgressTracker.RequestCancel(s.TransferId);
            }
        }
        else if (s.Phase == TransferPhase.Completed && !string.IsNullOrWhiteSpace(s.DestinationFolder))
        {
            try
            {
                string folder = s.DestinationFolder;
                _ = Core.Launch.ImpersonateLoggedOnUserAndDoSomething(() =>
                {
                    _ = Process.Start(new ProcessStartInfo
                    {
                        UseShellExecute = true,
                        WorkingDirectory = folder,
                        FileName = folder,
                        Verb = "open",
                    });
                });
            }
            catch (Exception ex)
            {
                Logger.Log(ex);
            }
        }
    }

    private void HideOverlay()
    {
        _indeterminateTimer.Stop();
        _dismissTimer.Stop();
        _pendingDismissMs = 0;
        _hasPositioned = false;
        Hide();
    }

    private void PositionNearCursorScreen()
    {
        Rectangle wa = Screen.FromPoint(Cursor.Position).WorkingArea;
        if (wa.IsEmpty)
        {
            wa = Screen.PrimaryScreen?.WorkingArea ?? new Rectangle(0, 0, 1920, 1080);
        }

        int margin = S(16);
        Location = new Point(wa.Right - Width - margin, wa.Bottom - Height - margin);
    }

    private void HookDrag(Control ctrl)
    {
        ctrl.MouseDown += (_, e) =>
        {
            if (e.Button == MouseButtons.Left)
            {
                _dragging = true;
                _dragStartCursor = Cursor.Position;
                _dragStartForm = Location;
            }
        };
        ctrl.MouseMove += (_, _) =>
        {
            if (_dragging)
            {
                Point cur = Cursor.Position;
                Location = new Point(
                    _dragStartForm.X + (cur.X - _dragStartCursor.X),
                    _dragStartForm.Y + (cur.Y - _dragStartCursor.Y));
            }
        };
        ctrl.MouseUp += (_, _) => _dragging = false;
    }

    private void HookHover(Control ctrl)
    {
        ctrl.MouseEnter += (_, _) =>
        {
            _hovered = true;
            PauseDismissTimer();
        };
        ctrl.MouseLeave += (_, _) => ResumeDismissTimerIfLeft();
    }

    private void PauseDismissTimer()
    {
        if (_dismissTimer.Enabled)
        {
            _dismissTimer.Stop();
        }
    }

    private void ResumeDismissTimerIfLeft()
    {
        if (!Bounds.Contains(Cursor.Position))
        {
            _hovered = false;
            if (_pendingDismissMs > 0 && Visible)
            {
                _dismissTimer.Interval = _pendingDismissMs;
                _dismissTimer.Start();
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
                BeginInvoke(new MethodInvoker(() =>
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
            catch (InvalidOperationException)
            {
            }
        }
        else
        {
            ApplyTheme(ThemeManager.Current);
        }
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
                BeginInvoke(new MethodInvoker(() =>
                {
                    Text = Loc.T("桌无界 · 文件传输", "DWB · File Transfer");
                    RenderSnapshot();
                }));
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
            Text = Loc.T("桌无界 · 文件传输", "DWB · File Transfer");
            RenderSnapshot();
        }
    }

    private int S(int px) => (int)Math.Round(px * _scale);

    private sealed class TransferProgressBar : Control
    {
        private ThemePalette _palette = ThemeManager.Current;
        private bool _indeterminate;
        private float _ratio;
        private Color _fillColor;
        private float _marqueePhase;

        internal TransferProgressBar()
        {
            SetStyle(
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.UserPaint |
                ControlStyles.ResizeRedraw,
                true);
            DoubleBuffered = true;
            _fillColor = _palette.Accent;
        }

        internal void ApplyTheme(ThemePalette palette)
        {
            _palette = palette ?? ThemeManager.Current;
            Invalidate();
        }

        internal void SetState(bool indeterminate, float ratio, Color fillColor)
        {
            _indeterminate = indeterminate;
            _ratio = Math.Clamp(ratio, 0f, 1f);
            _fillColor = fillColor;
            Invalidate();
        }

        internal void AdvanceMarquee()
        {
            _marqueePhase += 0.035f;
            if (_marqueePhase > 1.4f)
            {
                _marqueePhase = -0.35f;
            }

            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(_palette.CardBg);

            float w = Width;
            float h = Height;
            if (w <= 0 || h <= 0)
            {
                return;
            }

            float radius = h / 2f;
            var trackRect = new RectangleF(0, 0, w, h);
            using (var trackPath = FluentGraphics.CreateRoundedRect(trackRect, radius))
            using (var trackBrush = new SolidBrush(_palette.Separator))
            {
                g.FillPath(trackBrush, trackPath);
            }

            if (_indeterminate)
            {
                float pillW = w * 0.30f;
                float startX = w * _marqueePhase;
                float left = Math.Max(0f, startX);
                float right = Math.Min(w, startX + pillW);
                if (right > left + 1f)
                {
                    var pillRect = new RectangleF(left, 0, right - left, h);
                    using var pillPath = FluentGraphics.CreateRoundedRect(pillRect, Math.Min(radius, pillRect.Width / 2f));
                    using var pillBrush = new SolidBrush(_fillColor);
                    g.FillPath(pillBrush, pillPath);
                }
            }
            else if (_ratio > 0f)
            {
                float fillW = Math.Max(h * _ratio, w * _ratio);
                fillW = Math.Min(w, fillW);
                if (fillW > 0.5f)
                {
                    var fillRect = new RectangleF(0, 0, fillW, h);
                    using var fillPath = FluentGraphics.CreateRoundedRect(fillRect, Math.Min(radius, fillW / 2f));
                    using var fillBrush = new SolidBrush(_fillColor);
                    g.FillPath(fillBrush, fillPath);
                }
            }
        }
    }
}
