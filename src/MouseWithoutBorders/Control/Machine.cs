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
using MouseWithoutBorders.Localization;
using MouseWithoutBorders.Theme;

namespace MouseWithoutBorders
{
    internal partial class Machine : UserControl, IThemeAware
    {
        private ThemePalette _palette = ThemeManager.Current;
        private SocketStatus _statusClient = SocketStatus.NA;
        private SocketStatus _statusServer = SocketStatus.NA;
        private bool _localhost;
        private bool _machineEnabled;
        private bool _editable;
        private bool _checkAble = true;
        private bool _hovered;
        private bool _closeHovered;
        private bool _editingName;
        private bool _mouseDownLeft;
        private bool _dragStarted;
        private Point _mouseDownLocation;
        private RectangleF _closeRect;
        private RectangleF _nameRect;
        private string _ipAddress = string.Empty;
        private string _allIpAddressesTooltip = string.Empty;
        private string _lastTooltip;

        internal Machine()
        {
            InitializeComponent();
            SetStyle(
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.UserPaint |
                ControlStyles.ResizeRedraw,
                true);
            DoubleBuffered = true;
            ResizeRedraw = true;
            Font = ThemePalette.CreateUiFont(9f);
            textBoxName.Font = ThemePalette.CreateUiFont(9f, FontStyle.Bold);
            Visible = false;
            BuildContextMenu();
            ApplyTheme(_palette);
            MachineEnabled = false;
        }

        internal event EventHandler AddPeerRequested;

        internal event EventHandler RemoveRequested;

        internal event MouseEventHandler DragInitiated;

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        internal string MachineName
        {
            get => textBoxName.Text;
            set
            {
                string next = value ?? string.Empty;
                if (!string.Equals(textBoxName.Text, next, StringComparison.Ordinal))
                {
                    textBoxName.Text = next;
                }

                UpdateCursorAndTooltip();
                Invalidate();
            }
        }

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        internal bool MachineEnabled
        {
            get => _machineEnabled;
            set
            {
                _machineEnabled = value;
                Editable = value;
                if (!value)
                {
                    EndNameEdit(commitEmptyCheck: false);
                }

                UpdateCursorAndTooltip();
                Invalidate();
                OnEnabledChanged(EventArgs.Empty);
            }
        }

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
        internal bool Editable
        {
            set
            {
                _editable = value;
                textBoxName.Enabled = value;
                if (!value && _editingName)
                {
                    EndNameEdit(commitEmptyCheck: false);
                }

                Invalidate();
            }
        }

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
        internal bool CheckAble
        {
            set
            {
                _checkAble = value;
                if (!value)
                {
                    _machineEnabled = true;
                    Editable = false;
                    EndNameEdit(commitEmptyCheck: false);
                }

                UpdateCursorAndTooltip();
                Invalidate();
            }
        }

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
        internal bool LocalHost
        {
            get => _localhost;
            set
            {
                _localhost = value;
                if (_localhost)
                {
                    _statusClient = SocketStatus.NA;
                    _statusServer = SocketStatus.NA;
                    CheckAble = false;
                }
                else
                {
                    _statusClient = SocketStatus.NA;
                    _statusServer = SocketStatus.NA;
                    CheckAble = true;
                }

                UpdateCursorAndTooltip();
                Invalidate();
            }
        }

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        internal string IpAddress
        {
            get => _ipAddress;
            set
            {
                string next = (value ?? string.Empty).Trim();
                if (!string.Equals(_ipAddress, next, StringComparison.Ordinal))
                {
                    _ipAddress = next;
                    UpdateCursorAndTooltip();
                    Invalidate();
                }
            }
        }

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        internal string AllIpAddressesTooltip
        {
            get => _allIpAddressesTooltip;
            set
            {
                string next = (value ?? string.Empty).Trim();
                if (!string.Equals(_allIpAddressesTooltip, next, StringComparison.Ordinal))
                {
                    _allIpAddressesTooltip = next;
                    UpdateCursorAndTooltip();
                }
            }
        }

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        internal SocketStatus StatusClient
        {
            get => _statusClient;
            set
            {
                if (_statusClient == value)
                {
                    return;
                }

                _statusClient = value;
                if (_statusClient is SocketStatus.Connected or SocketStatus.Handshaking)
                {
                    Editable = false;
                }

                UpdateCursorAndTooltip();
                Invalidate();
            }
        }

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        internal SocketStatus StatusServer
        {
            get => _statusServer;
            set
            {
                if (_statusServer == value)
                {
                    return;
                }

                _statusServer = value;
                if (_statusServer is SocketStatus.Connected or SocketStatus.Handshaking)
                {
                    Editable = false;
                }

                UpdateCursorAndTooltip();
                Invalidate();
            }
        }

        public void ApplyTheme(ThemePalette palette)
        {
            _palette = palette ?? ThemeManager.Current;
            Color cardBg = IsEmptySlot ? _palette.CardSubBg : _palette.CardBg;
            BackColor = Parent != null && Parent.BackColor.A == 255 ? Parent.BackColor : _palette.CardBg;
            ForeColor = _palette.Text;
            textBoxName.BackColor = cardBg;
            textBoxName.ForeColor = _palette.Text;
            if (contextMenu != null)
            {
                contextMenu.Renderer = new FluentToolStripRenderer(_palette);
                contextMenu.BackColor = _palette.CardBg;
                contextMenu.ForeColor = _palette.Text;
            }

            Invalidate();
        }

        internal void BeginNameEdit()
        {
            if (_localhost)
            {
                return;
            }

            if (!_machineEnabled)
            {
                MachineEnabled = true;
            }

            if (!_editable)
            {
                return;
            }

            _editingName = true;
            PositionNameTextBox();
            textBoxName.BackColor = _palette.InputBg;
            textBoxName.ForeColor = _palette.Text;
            textBoxName.Visible = true;
            textBoxName.Focus();
            textBoxName.SelectAll();
            Invalidate();
        }

        internal void ApplyLanguage()
        {
            _lastTooltip = string.Empty;
            UpdateCursorAndTooltip();
            Invalidate();
        }

        private bool IsEmptySlot => !_machineEnabled && !_localhost && string.IsNullOrWhiteSpace(textBoxName.Text);

        private bool IsDiscoveredDisabledSlot => !_machineEnabled && !_localhost && !string.IsNullOrWhiteSpace(textBoxName.Text);

        private bool CanRemove => _machineEnabled && !_localhost && _checkAble;

        private bool IsConnected => _statusClient == SocketStatus.Connected || _statusServer == SocketStatus.Connected;

        private void EndNameEdit(bool commitEmptyCheck)
        {
            if (!_editingName)
            {
                return;
            }

            _editingName = false;
            textBoxName.Visible = false;
            if (commitEmptyCheck && string.IsNullOrWhiteSpace(textBoxName.Text) && !_localhost)
            {
                MachineEnabled = false;
            }

            Invalidate();
        }

        private void PositionNameTextBox()
        {
            float s = DeviceDpi / 96f;
            int padX = (int)Math.Round(10f * s);
            int y = _nameRect.Height > 0f
                ? (int)Math.Round(_nameRect.Top)
                : (int)Math.Round(Height * 0.54f);
            textBoxName.Location = new Point(padX, y);
            textBoxName.Size = new Size(Math.Max(20, Width - (padX * 2)), Math.Max(18, (int)Math.Round(20f * s)));
        }

        private void BuildContextMenu()
        {
            contextMenu = new ContextMenuStrip
            {
                ShowImageMargin = false,
                Renderer = new FluentToolStripRenderer(_palette),
            };

            contextMenu.Opening += (_, _) =>
            {
                contextMenu.Items.Clear();
                contextMenu.Renderer = new FluentToolStripRenderer(_palette);

                if (_localhost)
                {
                    var localItem = new ToolStripMenuItem(Loc.T("本机（拖动可调整位置）", "This PC (drag to reorder)")) { Enabled = false };
                    contextMenu.Items.Add(localItem);
                    if (!string.IsNullOrWhiteSpace(_ipAddress))
                    {
                        var copyIpItem = new ToolStripMenuItem(Loc.F("复制 IP 地址（{0}）", "Copy IP Address ({0})", _ipAddress));
                        copyIpItem.Click += (_, _) => CopyIpToClipboard();
                        contextMenu.Items.Add(copyIpItem);
                    }

                    return;
                }

                if (IsEmptySlot)
                {
                    var pairItem = new ToolStripMenuItem(Loc.T("通过 IP 配对电脑...", "Pair PC by IP..."));
                    pairItem.Click += (_, _) => AddPeerRequested?.Invoke(this, EventArgs.Empty);
                    contextMenu.Items.Add(pairItem);

                    var manualItem = new ToolStripMenuItem(Loc.T("手动输入电脑名", "Enter PC Name Manually"));
                    manualItem.Click += (_, _) => BeginNameEdit();
                    contextMenu.Items.Add(manualItem);
                }
                else if (IsDiscoveredDisabledSlot)
                {
                    var enableItem = new ToolStripMenuItem(Loc.T("启用此电脑", "Enable This PC"));
                    enableItem.Click += (_, _) => MachineEnabled = true;
                    contextMenu.Items.Add(enableItem);

                    var pairItem = new ToolStripMenuItem(Loc.T("通过 IP 配对...", "Pair by IP..."));
                    pairItem.Click += (_, _) => AddPeerRequested?.Invoke(this, EventArgs.Empty);
                    contextMenu.Items.Add(pairItem);

                    var clearItem = new ToolStripMenuItem(Loc.T("清空槽位", "Clear Slot"));
                    clearItem.Click += (_, _) =>
                    {
                        textBoxName.Text = string.Empty;
                        MachineEnabled = false;
                        RemoveRequested?.Invoke(this, EventArgs.Empty);
                    };
                    contextMenu.Items.Add(clearItem);
                }
                else
                {
                    if (_editable)
                    {
                        var editItem = new ToolStripMenuItem(Loc.T("编辑电脑名称", "Edit PC Name"));
                        editItem.Click += (_, _) => BeginNameEdit();
                        contextMenu.Items.Add(editItem);
                    }

                    var pairItem = new ToolStripMenuItem(Loc.T("重新通过 IP 配对...", "Re-pair by IP..."));
                    pairItem.Click += (_, _) => AddPeerRequested?.Invoke(this, EventArgs.Empty);
                    contextMenu.Items.Add(pairItem);

                    if (!string.IsNullOrWhiteSpace(_ipAddress))
                    {
                        var copyIpItem = new ToolStripMenuItem(Loc.F("复制 IP 地址（{0}）", "Copy IP Address ({0})", _ipAddress));
                        copyIpItem.Click += (_, _) => CopyIpToClipboard();
                        contextMenu.Items.Add(copyIpItem);
                    }

                    if (CanRemove)
                    {
                        contextMenu.Items.Add(new ToolStripSeparator());
                        var removeItem = new ToolStripMenuItem(Loc.T("移除此电脑", "Remove This PC"));
                        removeItem.Click += (_, _) => RemoveSlot();
                        contextMenu.Items.Add(removeItem);
                    }
                }
            };

            ContextMenuStrip = contextMenu;
        }

        private void CopyIpToClipboard()
        {
            if (string.IsNullOrWhiteSpace(_ipAddress))
            {
                return;
            }

            try
            {
                System.Windows.Forms.Clipboard.SetText(_ipAddress);
            }
            catch
            {
                // Ignore clipboard lock errors.
            }
        }

        private void RemoveSlot()
        {
            if (!CanRemove)
            {
                return;
            }

            EndNameEdit(commitEmptyCheck: false);
            textBoxName.Text = string.Empty;
            MachineEnabled = false;
            RemoveRequested?.Invoke(this, EventArgs.Empty);
        }

        private void UpdateCursorAndTooltip()
        {
            string tip;
            string nameText = textBoxName.Text.Trim();
            string ipDisplay = _localhost && !string.IsNullOrWhiteSpace(_allIpAddressesTooltip)
                ? _allIpAddressesTooltip
                : _ipAddress;
            string ipSuffix = !string.IsNullOrWhiteSpace(ipDisplay) ? $" ({ipDisplay})" : string.Empty;

            if (_localhost)
            {
                tip = Loc.F("{0}{1} — 本机，拖动卡片可调整与其他电脑的物理摆放顺序。", "{0}{1} — This PC. Drag to match physical screen layout.", nameText, ipSuffix);
            }
            else if (IsEmptySlot)
            {
                tip = Loc.T("点击通过 IP 快速配对电脑（右键可手动输入电脑名）", "Click to pair a PC by IP (right-click to enter name manually)");
            }
            else if (IsDiscoveredDisabledSlot)
            {
                tip = Loc.F("已发现设备 {0}{1}，点击可启用并加入矩阵。", "Discovered {0}{1}. Click to enable and add to matrix.", nameText, ipSuffix);
            }
            else if (IsConnected)
            {
                tip = Loc.F("{0}{1} — 已连接，拖动卡片可调整物理摆放顺序。", "{0}{1} — Connected. Drag to reorder.", nameText, ipSuffix);
            }
            else
            {
                tip = Loc.F("{0}{1} — 拖动可调整位置；右上角 × 可移除此槽位。", "{0}{1} — Drag to reorder; click × to remove.", nameText, ipSuffix);
            }

            if (!string.Equals(_lastTooltip, tip, StringComparison.Ordinal))
            {
                _lastTooltip = tip;
                toolTipHelp.SetToolTip(this, tip);
            }

            if (_closeHovered && CanRemove)
            {
                Cursor = Cursors.Hand;
            }
            else if (IsEmptySlot || IsDiscoveredDisabledSlot)
            {
                Cursor = Cursors.Hand;
            }
            else if (_editable && _nameRect.Contains(PointToClient(MousePosition)))
            {
                Cursor = Cursors.IBeam;
            }
            else
            {
                Cursor = Cursors.SizeAll;
            }
        }

        private (string text, Color bg, Color fg, Color monitorColor) ResolveStatusVisual(ThemePalette p)
        {
            if (_localhost)
            {
                return (Loc.T("本机", "This PC"), p.AccentSoft, p.Accent, p.Accent);
            }

            if (IsDiscoveredDisabledSlot)
            {
                return (Loc.T("点击启用", "Click to enable"), p.DisabledBg, p.MutedText, p.MutedText);
            }

            bool clientConnected = _statusClient == SocketStatus.Connected;
            bool serverConnected = _statusServer == SocketStatus.Connected;

            if (clientConnected && serverConnected)
            {
                return (Loc.T("已连接 ↔", "Connected ↔"), p.SuccessBg, p.Success, p.Success);
            }

            if (clientConnected)
            {
                return (Loc.T("已连接 →", "Connected →"), p.SuccessBg, p.Success, p.Success);
            }

            if (serverConnected)
            {
                return (Loc.T("已连接 ←", "Connected ←"), p.SuccessBg, p.Success, p.Success);
            }

            SocketStatus dominant = _statusClient >= _statusServer ? _statusClient : _statusServer;
            return dominant switch
            {
                SocketStatus.InvalidKey => (Loc.T("密钥不匹配", "Key mismatch"), p.ErrorBg, p.Error, p.Error),
                SocketStatus.Timeout => (Loc.T("连接超时", "Timed out"), p.ErrorBg, p.Error, p.Error),
                SocketStatus.Error or SocketStatus.SendError => (Loc.T("连接错误", "Error"), p.ErrorBg, p.Error, p.Error),
                SocketStatus.Connecting => (Loc.T("连接中...", "Connecting..."), p.WarnBg, p.Warn, p.Warn),
                SocketStatus.Handshaking => (Loc.T("握手中...", "Handshaking..."), p.WarnBg, p.Warn, p.Warn),
                SocketStatus.Resolving => (Loc.T("解析中...", "Resolving..."), p.WarnBg, p.Warn, p.Warn),
                SocketStatus.ForceClosed => (Loc.T("已断开", "Disconnected"), p.DisabledBg, p.MutedText, p.MutedText),
                _ => (Loc.T("等待连接", "Waiting"), p.DisabledBg, p.MutedText, p.MutedText),
            };
        }

        protected override void OnParentBackColorChanged(EventArgs e)
        {
            base.OnParentBackColorChanged(e);
            if (Parent != null && Parent.BackColor.A == 255)
            {
                BackColor = Parent.BackColor;
            }

            Invalidate();
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if (_editingName)
            {
                PositionNameTextBox();
            }

            Invalidate();
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            base.OnMouseEnter(e);
            _hovered = true;
            UpdateCursorAndTooltip();
            Invalidate();
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            _hovered = false;
            _closeHovered = false;
            Invalidate();
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);

            bool prevClose = _closeHovered;
            _closeHovered = CanRemove && _closeRect.Contains(e.Location);

            if (prevClose != _closeHovered)
            {
                Invalidate();
            }

            UpdateCursorAndTooltip();

            if (_mouseDownLeft && !_dragStarted && !IsEmptySlot && !_closeHovered)
            {
                Size dragSize = SystemInformation.DragSize;
                int dx = Math.Abs(e.X - _mouseDownLocation.X);
                int dy = Math.Abs(e.Y - _mouseDownLocation.Y);
                if (dx >= Math.Max(4, dragSize.Width / 2) || dy >= Math.Max(4, dragSize.Height / 2))
                {
                    _dragStarted = true;
                    _mouseDownLeft = false;
                    var dragArgs = new MouseEventArgs(MouseButtons.Left, 1, _mouseDownLocation.X, _mouseDownLocation.Y, 0);
                    DragInitiated?.Invoke(this, dragArgs);
                    _dragStarted = false;
                }
            }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left && !_dragStarted)
            {
                _mouseDownLeft = true;
                _mouseDownLocation = e.Location;
            }

            base.OnMouseDown(e);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);

            if (e.Button != MouseButtons.Left)
            {
                return;
            }

            bool wasDrag = _dragStarted;
            bool wasDown = _mouseDownLeft;
            _mouseDownLeft = false;
            _dragStarted = false;

            if (!wasDown || wasDrag)
            {
                return;
            }

            if (CanRemove && _closeRect.Contains(e.Location))
            {
                RemoveSlot();
                return;
            }

            if (IsEmptySlot)
            {
                AddPeerRequested?.Invoke(this, EventArgs.Empty);
                return;
            }

            if (IsDiscoveredDisabledSlot)
            {
                MachineEnabled = true;
                return;
            }

            if (_editable && _nameRect.Contains(e.Location))
            {
                BeginNameEdit();
            }
        }

        protected override void OnDoubleClick(EventArgs e)
        {
            base.OnDoubleClick(e);
            if (!_localhost && _machineEnabled && _editable)
            {
                BeginNameEdit();
            }
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            ThemePalette p = _palette ?? ThemeManager.Current;
            Color outside = Parent != null && Parent.BackColor.A == 255 ? Parent.BackColor : p.CardBg;
            e.Graphics.Clear(outside);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            ThemePalette p = _palette ?? ThemeManager.Current;
            Graphics g = e.Graphics;
            SmoothingMode prevSmooth = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            try
            {
                float s = DeviceDpi / 96f;
                float borderW = Math.Max(1f, s);
                float inset = borderW;
                var cardRect = new RectangleF(inset, inset, Width - 1f - (inset * 2f), Height - 1f - (inset * 2f));
                if (cardRect.Width <= 4f || cardRect.Height <= 4f)
                {
                    return;
                }

                float radius = 10f * s;

                if (IsEmptySlot)
                {
                    PaintEmptySlot(g, p, cardRect, radius, s);
                    return;
                }

                PaintOccupiedSlot(g, p, cardRect, radius, s);
            }
            finally
            {
                g.SmoothingMode = prevSmooth;
            }
        }

        private void PaintEmptySlot(Graphics g, ThemePalette p, RectangleF cardRect, float radius, float s)
        {
            Color fill = _hovered ? p.HoverBg : p.CardSubBg;
            Color border = _hovered ? p.Accent : p.Border;

            using (GraphicsPath path = FluentGraphics.CreateRoundedRect(cardRect, radius))
            using (var fillBrush = new SolidBrush(fill))
            using (var pen = new Pen(border, Math.Max(1f, 1.2f * s)))
            {
                pen.DashStyle = DashStyle.Custom;
                pen.DashPattern = new[] { 4f, 3f };
                g.FillPath(fillBrush, path);
                g.DrawPath(pen, path);
            }

            // Plus circle + single centered label scaled proportionally so compact 2x2 cards never clip.
            bool compact = cardRect.Height < 120f * s;
            float cx = cardRect.X + (cardRect.Width / 2f);
            float circleSize = compact ? 28f * s : 32f * s;
            float gap = compact ? 6f * s : 8f * s;
            float titleH = compact ? 18f * s : 21f * s;
            float groupH = circleSize + gap + titleH;
            float groupTop = cardRect.Top + ((cardRect.Height - groupH) / 2f);

            var circleRect = new RectangleF(cx - (circleSize / 2f), groupTop, circleSize, circleSize);
            float cy = circleRect.Y + (circleSize / 2f);
            using (var cBrush = new SolidBrush(_hovered ? p.AccentSoft : p.CardBg))
            using (var cPen = new Pen(_hovered ? p.Accent : p.Border, Math.Max(1f, s)))
            {
                g.FillEllipse(cBrush, circleRect);
                g.DrawEllipse(cPen, circleRect);
            }

            float arm = Math.Max(4f * s, circleSize * 0.19f);
            using (var plusPen = new Pen(_hovered ? p.Accent : p.MutedText, Math.Max(1.5f, 1.7f * s))
            {
                StartCap = LineCap.Round,
                EndCap = LineCap.Round,
            })
            {
                g.DrawLine(plusPen, cx - arm, cy, cx + arm, cy);
                g.DrawLine(plusPen, cx, cy - arm, cx, cy + arm);
            }

            var labelRect = new Rectangle(
                (int)Math.Round(cardRect.X + (6f * s)),
                (int)Math.Round(circleRect.Bottom + gap),
                Math.Max(1, (int)Math.Round(cardRect.Width - (12f * s))),
                (int)Math.Round(titleH));

            using var titleFont = ThemePalette.CreateUiFont(compact ? 8.25f : 8.75f, FontStyle.Bold);
            TextRenderer.DrawText(
                g,
                Loc.T("通过 IP 配对", "Pair by IP"),
                titleFont,
                labelRect,
                _hovered ? p.Accent : p.Text,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
        }

        private void PaintOccupiedSlot(Graphics g, ThemePalette p, RectangleF cardRect, float radius, float s)
        {
            var (statusText, badgeBg, badgeFg, monitorColor) = ResolveStatusVisual(p);

            Color fill = IsDiscoveredDisabledSlot ? p.CardSubBg : p.CardBg;
            Color border;
            float borderThickness = Math.Max(1f, s);

            if (_localhost)
            {
                border = p.Accent;
                borderThickness = Math.Max(1.5f, 1.5f * s);
            }
            else if (IsConnected)
            {
                border = _hovered ? p.Success : Color.FromArgb(140, p.Success);
                borderThickness = Math.Max(1.25f, 1.25f * s);
            }
            else if (_hovered)
            {
                border = p.Accent;
            }
            else
            {
                border = p.Border;
            }

            using (GraphicsPath path = FluentGraphics.CreateRoundedRect(cardRect, radius))
            using (var fillBrush = new SolidBrush(fill))
            using (var borderPen = new Pen(border, borderThickness))
            {
                if (IsDiscoveredDisabledSlot)
                {
                    borderPen.DashStyle = DashStyle.Custom;
                    borderPen.DashPattern = new[] { 4f, 3f };
                }

                g.FillPath(fillBrush, path);
                g.DrawPath(borderPen, path);
            }

            // Optional top-right close/remove button for removable remote slots
            if (CanRemove)
            {
                float btnSize = 20f * s;
                _closeRect = new RectangleF(cardRect.Right - btnSize - (6f * s), cardRect.Y + (6f * s), btnSize, btnSize);
                if (_hovered || _closeHovered)
                {
                    using (var btnBrush = new SolidBrush(_closeHovered ? p.ErrorBg : p.HoverBg))
                    {
                        g.FillEllipse(btnBrush, _closeRect);
                    }

                    float xcx = _closeRect.X + (_closeRect.Width / 2f);
                    float xcy = _closeRect.Y + (_closeRect.Height / 2f);
                    float xarm = 3.6f * s;
                    using var xPen = new Pen(_closeHovered ? p.Error : p.MutedText, Math.Max(1.2f, 1.35f * s))
                    {
                        StartCap = LineCap.Round,
                        EndCap = LineCap.Round,
                    };
                    g.DrawLine(xPen, xcx - xarm, xcy - xarm, xcx + xarm, xcy + xarm);
                    g.DrawLine(xPen, xcx + xarm, xcy - xarm, xcx - xarm, xcy + xarm);
                }
            }
            else
            {
                _closeRect = RectangleF.Empty;
            }

            // Compute non-overlapping vertical bands bottom-up so monitor, name, IP, and status pill never collide even at compact heights.
            bool compact = cardRect.Height < 126f * s;
            bool hasIp = !string.IsNullOrWhiteSpace(_ipAddress);
            float cx = cardRect.X + (cardRect.Width / 2f);

            using var pillFont = ThemePalette.CreateUiFont(compact ? 7.25f : 7.75f, FontStyle.Bold);
            Size textSize = TextRenderer.MeasureText(statusText, pillFont, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
            float pillW = Math.Min(cardRect.Width - (16f * s), textSize.Width + (14f * s));
            float pillH = Math.Max(compact ? 18f * s : 20f * s, textSize.Height + (compact ? 4f * s : 6f * s));
            float bottomPad = compact ? 6f * s : 10f * s;
            float pillTop = cardRect.Bottom - pillH - bottomPad;

            RectangleF ipRect = RectangleF.Empty;
            float nameBottom;
            if (hasIp)
            {
                float ipH = compact ? 14f * s : 16f * s;
                float ipToPillGap = compact ? 3f * s : 5f * s;
                ipRect = new RectangleF(cardRect.X + (6f * s), pillTop - ipToPillGap - ipH, Math.Max(10f, cardRect.Width - (12f * s)), ipH);
                nameBottom = ipRect.Top - (compact ? 1f * s : 2f * s);
            }
            else
            {
                nameBottom = pillTop - (compact ? 3f * s : 5f * s);
            }

            float nameH = compact ? 17f * s : 20f * s;
            _nameRect = new RectangleF(cardRect.X + (8f * s), nameBottom - nameH, Math.Max(10f, cardRect.Width - (16f * s)), nameH);

            // Clamp pill strictly below name/IP rects under all circumstances.
            float minPillTop = hasIp ? ipRect.Bottom + (2f * s) : _nameRect.Bottom + (2f * s);
            if (pillTop < minPillTop)
            {
                pillTop = minPillTop;
            }

            var pillRect = new RectangleF(cx - (pillW / 2f), pillTop, pillW, pillH);

            // Vector monitor glyph centered in remaining top band above computer name.
            float topPad = compact ? 6f * s : 10f * s;
            float monToNameGap = compact ? 3f * s : 5f * s;
            float neckLen = compact ? 4f * s : 5f * s;
            float maxMonAreaH = Math.Max(14f * s, _nameRect.Top - monToNameGap - (cardRect.Top + topPad));
            float monH = Math.Clamp(maxMonAreaH - neckLen, 14f * s, 28f * s);
            float monW = Math.Min(cardRect.Width * 0.42f, monH * 1.52f);
            float totalMonH = monH + neckLen;
            float monTop = cardRect.Top + topPad + Math.Max(0f, (maxMonAreaH - totalMonH) / 2f);
            var monRect = new RectangleF(cx - (monW / 2f), monTop, monW, monH);
            Color screenTint = Color.FromArgb(p.IsDark ? 48 : 28, monitorColor);

            using (GraphicsPath monPath = FluentGraphics.CreateRoundedRect(monRect, (compact ? 3.5f : 4.5f) * s))
            using (var screenBrush = new SolidBrush(screenTint))
            using (var monPen = new Pen(monitorColor, Math.Max(1.5f, (compact ? 1.6f : 1.8f) * s)))
            {
                g.FillPath(screenBrush, monPath);
                g.DrawPath(monPen, monPath);
            }

            // Monitor stand neck + base
            float neckTop = monRect.Bottom;
            float neckBottom = neckTop + neckLen;
            float baseHalfW = Math.Max(6f * s, monW * 0.22f);
            using (var standPen = new Pen(monitorColor, Math.Max(1.5f, (compact ? 1.6f : 1.8f) * s))
            {
                StartCap = LineCap.Round,
                EndCap = LineCap.Round,
            })
            {
                g.DrawLine(standPen, cx, neckTop + (0.5f * s), cx, neckBottom);
                g.DrawLine(standPen, cx - baseHalfW, neckBottom, cx + baseHalfW, neckBottom);
            }

            // Subtle inner glow dot / indicator in monitor when connected or localhost
            if (_localhost || IsConnected)
            {
                float dot = Math.Clamp(monH * 0.19f, 4f * s, 5.5f * s);
                using var dotBrush = new SolidBrush(monitorColor);
                g.FillEllipse(dotBrush, monRect.Right - dot - (3.5f * s), monRect.Top + (3.5f * s), dot, dot);
            }

            // Computer name
            if (!_editingName)
            {
                string displayName = string.IsNullOrWhiteSpace(textBoxName.Text)
                    ? (_editable ? Loc.T("点击输入名称", "Click to name") : Loc.T("未命名", "Unnamed"))
                    : textBoxName.Text.Trim();
                Color nameColor = string.IsNullOrWhiteSpace(textBoxName.Text) ? p.MutedText : p.Text;
                using var nameFont = ThemePalette.CreateUiFont(compact ? 8.5f : 9f, FontStyle.Bold);
                TextRenderer.DrawText(
                    g,
                    displayName,
                    nameFont,
                    Rectangle.Round(_nameRect),
                    nameColor,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            }

            // IP address line
            if (hasIp)
            {
                using var ipFont = ThemePalette.CreateMonoFont(compact ? 7.25f : 7.75f);
                TextRenderer.DrawText(
                    g,
                    _ipAddress,
                    ipFont,
                    Rectangle.Round(ipRect),
                    p.MutedText,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            }

            // Bottom status pill badge
            using (GraphicsPath pillPath = FluentGraphics.CreateRoundedRect(pillRect, pillH / 2f))
            using (var pillBrush = new SolidBrush(badgeBg))
            {
                g.FillPath(pillBrush, pillPath);
            }

            TextRenderer.DrawText(
                g,
                statusText,
                pillFont,
                Rectangle.Round(pillRect),
                badgeFg,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        }

        private void TextBoxName_TextChanged(object sender, EventArgs e)
        {
            UpdateCursorAndTooltip();
            Invalidate();
        }

        private void TextBoxName_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter)
            {
                e.SuppressKeyPress = true;
                EndNameEdit(commitEmptyCheck: true);
            }
            else if (e.KeyCode == Keys.Escape)
            {
                e.SuppressKeyPress = true;
                EndNameEdit(commitEmptyCheck: true);
            }
        }

        private void TextBoxName_Leave(object sender, EventArgs e)
        {
            EndNameEdit(commitEmptyCheck: true);
        }
    }
}
