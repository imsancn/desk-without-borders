// Copyright (c) Microsoft Corporation
// The Microsoft Corporation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using System;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

using MouseWithoutBorders.Class;
using MouseWithoutBorders.Controls.Fluent;
using MouseWithoutBorders.Core;
using MouseWithoutBorders.Localization;
using MouseWithoutBorders.Theme;

namespace MouseWithoutBorders
{
    public partial class SetupPage3a : SettingsFormPage
    {
        private static string[] GetFeatureMessages() => new[]
        {
            Loc.T("跨屏幕复制与粘贴", "Copy and paste across screens"),
            Loc.T("跨屏幕拖拽传输文件", "Drag and drop files across screens"),
            Loc.T("跨屏幕共享键盘", "Share your keyboard across screens"),
        };

        private readonly int[] _timing = { 1200, 1200, 2000 };
        private readonly Timer _animationTimer;
        private readonly Timer _pulseTimer;
        private readonly Timer _pollTimer;
        private readonly string _targetHost;

        private int _animationFrame;
        private int _lastElapsedSec;
        private int _pollTicks;
        private bool _transitioned;
        private bool _startedConnect;

        internal override int WizardStepIndex => 2;

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
        public bool ReturnToSettings { get; set; }

        public SetupPage3a()
            : this(null)
        {
        }

        public SetupPage3a(string targetHost)
        {
            _targetHost = targetHost?.Trim();
            InitializeComponent();
            BackButtonVisible = true;

            ApplyLanguage();

            _animationTimer = new Timer { Interval = 1200 };
            _animationTimer.Tick += AnimationTimerTick;

            _pulseTimer = new Timer { Interval = 40 };
            _pulseTimer.Tick += PulseTimerTick;

            _pollTimer = new Timer { Interval = 250 };
            _pollTimer.Tick += PollTimerTick;
        }

        protected override SettingsFormPage CreateBackPage()
        {
            return new SetupPage2ab(Loc.T("已取消连接，请确认服务端信息后重试。", "Connection canceled. Verify the server details and try again."));
        }

        internal override void ApplyLanguage()
        {
            base.ApplyLanguage();
            titleLabel.Text = Loc.T("正在连接服务端", "Connecting to Server");
            TargetLabel.Text = !string.IsNullOrEmpty(_targetHost)
                ? Loc.F("目标服务端：{0}", "Target Server: {0}", _targetHost)
                : Loc.T("正在与服务端建立加密连接", "Establishing an encrypted connection");
            featureCaptionLabel.Text = Loc.T("连接成功后即可使用", "Available once connected");
            labelStatus.Text = FormatConnectingStatus();
            elapsedLabel.Text = Loc.F("已用时 {0}s / 12s", "Elapsed {0}s / 12s", _lastElapsedSec);
            string[] msgs = GetFeatureMessages();
            MessageLabel.Text = Loc.F("连接成功后即可使用：{0}", "Ready when connected: {0}", msgs[featureStrip.ActiveIndex]);
            featureStrip.Invalidate();
        }

        private string FormatConnectingStatus()
        {
            return !string.IsNullOrEmpty(_targetHost)
                ? Loc.F("正在连接服务端「{0}」...", "Connecting to server \"{0}\"...", _targetHost)
                : Loc.T("正在连接服务端...", "Connecting to server...");
        }

        private void ShowStatus(string status)
        {
            labelStatus.Text = status;
            Logger.Log(status);
        }

        public override void OnPageClosing()
        {
            _animationTimer?.Stop();
            _animationTimer?.Dispose();
            _pulseTimer?.Stop();
            _pulseTimer?.Dispose();
            _pollTimer?.Stop();
            _pollTimer?.Dispose();
            base.OnPageClosing();
        }

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);

            UpdateAnimation();
            _animationTimer.Start();
            _pulseTimer.Start();

            ShowStatus(FormatConnectingStatus());
            _lastElapsedSec = 0;
            elapsedLabel.Text = Loc.F("已用时 {0}s / 12s", "Elapsed {0}s / 12s", 0);

            // Let the UI paint before reopening sockets.
            BeginInvoke(new MethodInvoker(StartConnectionAttempt));
        }

        private void StartConnectionAttempt()
        {
            if (_transitioned || IsDisposed || _startedConnect)
            {
                return;
            }

            _startedConnect = true;
            Common.GetMachineName();
            SocketStuff.ResetClientDiagnostics();
            MachineStuff.SwitchToMultipleMode(false, false);
            Common.ReopenSockets(true);
            _pollTicks = 0;
            _pollTimer.Start();
        }

        private void PollTimerTick(object sender, EventArgs e)
        {
            if (_transitioned || IsDisposed)
            {
                return;
            }

            var connectedSocket = Common.GetConnectedClientSocket() ?? Common.GetAnyConnectedSocket();
            if (connectedSocket != null)
            {
                _transitioned = true;
                _pollTimer.Stop();
                _animationTimer.Stop();
                _pulseTimer.Stop();

                ShowStatus(Loc.F("已连接：{0}", "Connected: {0}", connectedSocket.MachineName));
                elapsedLabel.Text = Loc.T("加密连接建立成功", "Encrypted connection established");
                InitAndCleanup.UpdateMachineTimeAndID();
                Setting.Values.FirstRun = false;

                SendNextPage(new SetupPage4(isServer: false, peerName: connectedSocket.MachineName));
                return;
            }

            if (SocketStuff.LastClientProtocolMismatch)
            {
                FinishWithError(Loc.T(
                    "协议版本不兼容！请确认服务端与客户端均为同一独立版桌无界（不支持连接旧版 Microsoft Garage 2.2）。",
                    "Incompatible protocol version! Make sure both PCs run the same version of Desk without Borders (legacy Garage 2.2 is not supported)."));
                return;
            }

            if (SocketStuff.InvalidKeyFoundOnClientSocket || SocketStuff.InvalidKeyFound)
            {
                FinishWithError(Loc.T(
                    "安全密钥不匹配！请核对服务端与客户端的密钥是否完全一致（区分大小写），并确认版本一致。",
                    "Security key mismatch! Verify both PCs use the exact same key (case-sensitive) and version."));
                return;
            }

            _pollTicks++;
            int elapsedSec = _pollTicks / 4;
            if (_pollTicks % 4 == 0 && elapsedSec < 12)
            {
                _lastElapsedSec = elapsedSec;
                labelStatus.Text = FormatConnectingStatus();
                elapsedLabel.Text = Loc.F("已用时 {0}s / 12s", "Elapsed {0}s / 12s", elapsedSec);
            }

            progressBar.Progress = Math.Min(1f, _pollTicks / 48f);

            if (_pollTicks >= 48)
            {
                if (!string.IsNullOrEmpty(SocketStuff.LastClientDnsErrorMachine))
                {
                    FinishWithError(Loc.F(
                        "无法解析服务端名称「{0}」。建议改填服务端向导中显示的局域网 IP 地址重试。",
                        "Unable to resolve server name \"{0}\". Try entering the LAN IP shown in the server wizard.",
                        _targetHost));
                }
                else
                {
                    FinishWithError(Loc.F(
                        "连接服务端「{0}」超时。请确认服务端已运行、两台电脑处于同一局域网，且防火墙已放行端口 15100-15101。",
                        "Timed out connecting to server \"{0}\". Verify the server is running, on the same LAN, and ports 15100-15101 are allowed.",
                        _targetHost));
                }
            }
        }

        private void FinishWithError(string message)
        {
            if (_transitioned)
            {
                return;
            }

            _transitioned = true;
            _pollTimer.Stop();
            _animationTimer.Stop();
            _pulseTimer.Stop();
            Logger.Log(message);
            SendNextPage(new SetupPage2ab(message));
        }

        private void AnimationTimerTick(object sender, EventArgs e)
        {
            if (_transitioned || IsDisposed)
            {
                return;
            }

            UpdateAnimation();
        }

        private void PulseTimerTick(object sender, EventArgs e)
        {
            if (_transitioned || IsDisposed)
            {
                return;
            }

            progressBar.Advance();
        }

        private void UpdateAnimation()
        {
            string[] messages = GetFeatureMessages();
            int activeIndex = _animationFrame;
            featureStrip.ActiveIndex = activeIndex;
            MessageLabel.Text = Loc.F("连接成功后即可使用：{0}", "Ready when connected: {0}", messages[activeIndex]);
            _animationTimer.Interval = _timing[activeIndex];
            _animationFrame = (_animationFrame + 1) % messages.Length;
        }

        /// <summary>Sleek Fluent indeterminate connecting indicator with pulsing dots.</summary>
        private sealed class ConnectingProgressIndicator : System.Windows.Forms.Control, IThemeAware
        {
            private ThemePalette _palette = ThemeManager.Current;
            private float _phase;
            private float _progress;

            internal ConnectingProgressIndicator()
            {
                SetStyle(
                    ControlStyles.OptimizedDoubleBuffer |
                    ControlStyles.AllPaintingInWmPaint |
                    ControlStyles.UserPaint |
                    ControlStyles.ResizeRedraw,
                    true);
                TabStop = false;
            }

            [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
            internal float Progress
            {
                get => _progress;
                set
                {
                    float clamped = Math.Clamp(value, 0f, 1f);
                    if (Math.Abs(_progress - clamped) > 0.001f)
                    {
                        _progress = clamped;
                        Invalidate();
                    }
                }
            }

            internal void Advance()
            {
                _phase += 0.024f;
                if (_phase >= 1f)
                {
                    _phase -= 1f;
                }

                Invalidate();
            }

            public void ApplyTheme(ThemePalette palette)
            {
                _palette = palette ?? ThemeManager.Current;
                Invalidate();
            }

            protected override void OnPaintBackground(PaintEventArgs e)
            {
                Color bg = Parent != null && Parent.BackColor.A == 255 ? Parent.BackColor : _palette.CardSubBg;
                e.Graphics.Clear(bg);
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                ThemePalette p = _palette ?? ThemeManager.Current;
                float s = DeviceDpi / 96f;
                SmoothingMode prev = e.Graphics.SmoothingMode;
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                try
                {
                    // Row 1: three pulsing dots centered.
                    int dotCount = 3;
                    float dotSpacing = 18f * s;
                    float centerX = Width / 2f;
                    float dotY = 12f * s;
                    for (int i = 0; i < dotCount; i++)
                    {
                        float wave = 0.5f + (0.5f * (float)Math.Sin(((_phase * Math.PI * 2.0) - (i * 0.85))));
                        float d = (7f + (4f * wave)) * s;
                        int alpha = (int)Math.Round(90 + (165 * wave));
                        Color dotColor = Color.FromArgb(alpha, p.Accent);
                        float x = centerX + ((i - 1) * dotSpacing);
                        using var brush = new SolidBrush(dotColor);
                        e.Graphics.FillEllipse(brush, x - (d / 2f), dotY - (d / 2f), d, d);
                    }

                    // Row 2: sleek rounded progress track with sliding accent pill.
                    float trackH = 6f * s;
                    float trackY = Height - trackH - (6f * s);
                    float trackX = 8f * s;
                    float trackW = Math.Max(0f, Width - (trackX * 2f));
                    if (trackW <= 0f)
                    {
                        return;
                    }

                    var trackRect = new RectangleF(trackX, trackY, trackW, trackH);
                    using (GraphicsPath trackPath = FluentGraphics.CreateRoundedRect(trackRect, trackH / 2f))
                    using (var trackBrush = new SolidBrush(p.Border))
                    {
                        e.Graphics.FillPath(trackBrush, trackPath);

                        if (_progress > 0f)
                        {
                            var elapsedRect = new RectangleF(trackX, trackY, trackW * _progress, trackH);
                            using GraphicsPath elapsedPath = FluentGraphics.CreateRoundedRect(elapsedRect, trackH / 2f);
                            using var softBrush = new SolidBrush(Color.FromArgb(95, p.Accent));
                            e.Graphics.FillPath(softBrush, elapsedPath);
                        }

                        e.Graphics.SetClip(trackPath);
                        float segW = trackW * 0.30f;
                        float segX = trackX - segW + ((trackW + segW) * _phase);
                        var segRect = new RectangleF(segX, trackY, segW, trackH);
                        using GraphicsPath segPath = FluentGraphics.CreateRoundedRect(segRect, trackH / 2f);
                        using var segBrush = new SolidBrush(p.Accent);
                        e.Graphics.FillPath(segBrush, segPath);
                        e.Graphics.ResetClip();
                    }
                }
                finally
                {
                    e.Graphics.SmoothingMode = prev;
                }
            }
        }

        /// <summary>Theme-aware 3-tile vector feature preview strip.</summary>
        private sealed class FeaturePreviewStrip : System.Windows.Forms.Control, IThemeAware
        {
            private static string[] GetTitles() => new[]
            {
                Loc.T("跨屏幕复制与粘贴", "Copy & Paste Across Screens"),
                Loc.T("跨屏幕拖拽传输文件", "Drag & Drop Files"),
                Loc.T("跨屏幕共享键盘", "Shared Keyboard"),
            };

            private ThemePalette _palette = ThemeManager.Current;
            private int _activeIndex;

            internal FeaturePreviewStrip()
            {
                SetStyle(
                    ControlStyles.OptimizedDoubleBuffer |
                    ControlStyles.AllPaintingInWmPaint |
                    ControlStyles.UserPaint |
                    ControlStyles.ResizeRedraw,
                    true);
                TabStop = false;
            }

            [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
            internal int ActiveIndex
            {
                get => _activeIndex;
                set
                {
                    int normalized = Math.Clamp(value, 0, 2);
                    if (_activeIndex != normalized)
                    {
                        _activeIndex = normalized;
                        Invalidate();
                    }
                }
            }

            public void ApplyTheme(ThemePalette palette)
            {
                _palette = palette ?? ThemeManager.Current;
                Invalidate();
            }

            protected override void OnPaintBackground(PaintEventArgs e)
            {
                Color bg = Parent != null && Parent.BackColor.A == 255 ? Parent.BackColor : _palette.CardSubBg;
                e.Graphics.Clear(bg);
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                string[] titles = GetTitles();
                ThemePalette p = _palette ?? ThemeManager.Current;
                Graphics g = e.Graphics;
                float s = DeviceDpi / 96f;
                float gap = 12f * s;
                float tileW = (Width - (gap * (titles.Length - 1))) / titles.Length;
                float tileH = Height - (2f * s);
                if (tileW <= 0f || tileH <= 0f)
                {
                    return;
                }

                SmoothingMode prev = g.SmoothingMode;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                try
                {
                    using Font labelFont = ThemePalette.CreateUiFont(8.5f);
                    using Font activeLabelFont = ThemePalette.CreateUiFont(8.5f, FontStyle.Bold);

                    for (int i = 0; i < titles.Length; i++)
                    {
                        bool active = i == _activeIndex;
                        var tileRect = new RectangleF(i * (tileW + gap), 1f * s, tileW - 1f, tileH - 1f);
                        Color fill = active ? p.AccentSoft : p.CardBg;
                        Color border = active ? p.Accent : p.Border;
                        Color fg = active ? p.Accent : p.MutedText;

                        using (GraphicsPath path = FluentGraphics.CreateRoundedRect(tileRect, 8f * s))
                        {
                            using (var brush = new SolidBrush(fill))
                            {
                                g.FillPath(brush, path);
                            }

                            using (var pen = new Pen(border, active ? 1.5f * s : 1f * s))
                            {
                                g.DrawPath(pen, path);
                            }
                        }

                        var iconBounds = new RectangleF(tileRect.X + ((tileRect.Width - (30f * s)) / 2f), tileRect.Y + (14f * s), 30f * s, 26f * s);
                        DrawTileGlyph(g, iconBounds, i, fg, s);

                        var textRect = new Rectangle(
                            (int)Math.Round(tileRect.X + (6f * s)),
                            (int)Math.Round(tileRect.Y + (44f * s)),
                            Math.Max(0, (int)Math.Round(tileRect.Width - (12f * s))),
                            Math.Max(0, (int)Math.Round(tileRect.Height - (50f * s))));
                        TextRenderer.DrawText(
                            g,
                            titles[i],
                            active ? activeLabelFont : labelFont,
                            textRect,
                            active ? p.Text : p.MutedText,
                            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
                    }
                }
                finally
                {
                    g.SmoothingMode = prev;
                }
            }

            private static void DrawTileGlyph(Graphics g, RectangleF r, int index, Color color, float s)
            {
                using var pen = new Pen(color, Math.Max(1.5f, 1.75f * s))
                {
                    StartCap = LineCap.Round,
                    EndCap = LineCap.Round,
                    LineJoin = LineJoin.Round,
                };

                switch (index)
                {
                    case 0:
                        // Clipboard / copy-paste glyph.
                        using (GraphicsPath body = FluentGraphics.CreateRoundedRect(new RectangleF(r.X + (4f * s), r.Y + (4f * s), r.Width - (8f * s), r.Height - (5f * s)), 3f * s))
                        {
                            g.DrawPath(pen, body);
                        }

                        using (GraphicsPath clip = FluentGraphics.CreateRoundedRect(new RectangleF(r.X + (9f * s), r.Y + (1f * s), r.Width - (18f * s), 6f * s), 2f * s))
                        {
                            g.DrawPath(pen, clip);
                        }

                        g.DrawLine(pen, r.X + (9f * s), r.Y + (13f * s), r.Right - (9f * s), r.Y + (13f * s));
                        g.DrawLine(pen, r.X + (9f * s), r.Y + (18f * s), r.Right - (12f * s), r.Y + (18f * s));
                        break;

                    case 1:
                        // Drag-and-drop transfer arrow between two screens.
                        using (GraphicsPath left = FluentGraphics.CreateRoundedRect(new RectangleF(r.X + (1f * s), r.Y + (5f * s), 10f * s, 16f * s), 2f * s))
                        {
                            g.DrawPath(pen, left);
                        }

                        using (GraphicsPath right = FluentGraphics.CreateRoundedRect(new RectangleF(r.Right - (11f * s), r.Y + (5f * s), 10f * s, 16f * s), 2f * s))
                        {
                            g.DrawPath(pen, right);
                        }

                        float midY = r.Y + (13f * s);
                        g.DrawLine(pen, r.X + (10f * s), midY, r.Right - (10f * s), midY);
                        g.DrawLine(pen, r.Right - (13f * s), midY - (3.5f * s), r.Right - (9.5f * s), midY);
                        g.DrawLine(pen, r.Right - (13f * s), midY + (3.5f * s), r.Right - (9.5f * s), midY);
                        break;

                    default:
                        // Keyboard glyph.
                        using (GraphicsPath board = FluentGraphics.CreateRoundedRect(new RectangleF(r.X + (1f * s), r.Y + (5f * s), r.Width - (2f * s), r.Height - (9f * s)), 3f * s))
                        {
                            g.DrawPath(pen, board);
                        }

                        for (int col = 0; col < 4; col++)
                        {
                            float kx = r.X + (6f * s) + (col * 5.5f * s);
                            g.DrawLine(pen, kx, r.Y + (10.5f * s), kx + (2f * s), r.Y + (10.5f * s));
                        }

                        g.DrawLine(pen, r.X + (8f * s), r.Y + (16f * s), r.Right - (8f * s), r.Y + (16f * s));
                        break;
                }
            }
        }
    }
}
