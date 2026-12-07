using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
using CiA.EdsEditor.Core.Models;
using CiA.EdsEditor.Core.Services;
using CiA.EdsEditor.WinForms.Theme;

namespace CiA.EdsEditor.WinForms.Controls;

/// <summary>
/// 視覺化 PDO Mapping 編輯視圖（RPDO/TPDO 通道管理、Comm 參數、64-bit Payload 條與雙欄映射操作）
/// </summary>
public sealed class PdoMappingView : UserControl
{
    private readonly ListBox _lstChannels;
    private readonly Button _btnAddRpdo;
    private readonly Button _btnAddTpdo;
    private readonly Button _btnDelPdo;

    // Communication 參數
    private readonly Label _lblChannelHeader;
    private readonly TextBox _txtCobId;
    private readonly CheckBox _chkNodeIdOffset;
    private readonly CheckBox _chkEnabled;
    private readonly CheckBox _chkAllowRtr;
    private readonly ComboBox _cboTransType;
    private readonly NumericUpDown _numInhibitTime;
    private readonly NumericUpDown _numEventTimer;
    private readonly NumericUpDown _numSyncStart;
    private readonly Button _btnApplyComm;

    // 64-bit Visual Bar
    private readonly PdoBitBarControl _bitBar;

    // 雙欄映射區
    private readonly TextBox _txtCandidateFilter;
    private readonly DataGridView _gridCandidates;
    private readonly DataGridView _gridMapped;
    private readonly Button _btnAddMap;
    private readonly Button _btnRemoveMap;
    private readonly Button _btnMoveUp;
    private readonly Button _btnMoveDown;

    private EdsDocument? _document;
    private byte _sampleNodeId = 1;
    private List<PdoChannelModel> _channels = [];
    private PdoChannelModel? _selectedChannel;
    private bool _isBinding;

    public event EventHandler? DocumentModified;
    public event EventHandler<string>? StatusReported;

    public PdoMappingView()
    {
        Size = new Size(1120, 680);
        Dock = DockStyle.Fill;
        BackColor = UiPalette.PageBack;
        DoubleBuffered = true;

        // 左側通道清單卡片（採用 Panel + Splitter 取代 SplitContainer 避免 GDI+ RepaintSplitterRect 異常）
        var leftContainer = new Panel
        {
            Dock = DockStyle.Left,
            Width = 268,
            Padding = new Padding(12, 12, 0, 12),
            BackColor = UiPalette.PageBack
        };

        var splitterLeft = new Splitter
        {
            Dock = DockStyle.Left,
            Width = 5,
            MinSize = 180,
            BackColor = UiPalette.PageBack
        };

        var leftCard = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = UiPalette.CardBack,
            Padding = new Padding(10)
        };
        var lblLeftTitle = new Label
        {
            Text = "PDO Channels",
            Dock = DockStyle.Top,
            Height = 26,
            Font = UiPalette.FontCardTitle,
            ForeColor = UiPalette.AccentBlue
        };

        var leftBtnPanel = new FlowLayoutPanel
        {
            Dock = DockStyle.Bottom,
            Height = 72,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = true,
            Padding = new Padding(0, 6, 0, 0)
        };
        _btnAddRpdo = new Button { Text = "+ RPDO", Size = new Size(76, 28) };
        _btnAddTpdo = new Button { Text = "+ TPDO", Size = new Size(76, 28) };
        _btnDelPdo = new Button { Text = "Delete", Size = new Size(76, 28) };
        UiPalette.StylePrimaryButton(_btnAddRpdo);
        UiPalette.StylePrimaryButton(_btnAddTpdo);
        UiPalette.StyleDangerButton(_btnDelPdo);
        leftBtnPanel.Controls.AddRange([_btnAddRpdo, _btnAddTpdo, _btnDelPdo]);

        _lstChannels = new ListBox
        {
            Dock = DockStyle.Fill,
            BackColor = UiPalette.InputBack,
            ForeColor = UiPalette.TextPrimary,
            BorderStyle = BorderStyle.FixedSingle,
            Font = UiPalette.FontUiRegular,
            ItemHeight = 24
        };

        leftCard.Controls.Add(_lstChannels);
        leftCard.Controls.Add(leftBtnPanel);
        leftCard.Controls.Add(lblLeftTitle);
        leftContainer.Controls.Add(leftCard);

        // 右側容器：Comm 參數 + 64-bit Bar + 雙欄映射
        var rightHost = new Panel { Dock = DockStyle.Fill, Padding = new Padding(4, 12, 12, 12), BackColor = UiPalette.PageBack };

        var commCard = new Panel
        {
            Size = new Size(830, 148),
            Dock = DockStyle.Top,
            Height = 148,
            BackColor = UiPalette.CardBack,
            Padding = new Padding(12)
        };

        _lblChannelHeader = new Label
        {
            Text = "Select a PDO Channel",
            Location = new Point(12, 8),
            AutoSize = true,
            Font = UiPalette.FontCardTitle,
            ForeColor = UiPalette.AccentBlue
        };

        var lblCob = new Label { Text = "COB-ID (Hex):", Location = new Point(12, 40), AutoSize = true, ForeColor = UiPalette.TextSecondary };
        _txtCobId = new TextBox { Location = new Point(110, 36), Width = 110, Text = "0x180" };
        UiPalette.StyleInput(_txtCobId);

        _chkNodeIdOffset = new CheckBox { Text = "+ $NODEID", Location = new Point(230, 39), AutoSize = true, ForeColor = UiPalette.TextPrimary };
        _chkEnabled = new CheckBox { Text = "PDO Enabled", Location = new Point(335, 39), AutoSize = true, ForeColor = UiPalette.AccentGreen, Checked = true };
        _chkAllowRtr = new CheckBox { Text = "Allow RTR", Location = new Point(450, 39), AutoSize = true, ForeColor = UiPalette.TextPrimary };

        var lblTrans = new Label { Text = "Transmission Type:", Location = new Point(12, 76), AutoSize = true, ForeColor = UiPalette.TextSecondary };
        _cboTransType = new ComboBox { Location = new Point(140, 72), Width = 290, DropDownStyle = ComboBoxStyle.DropDownList };
        UiPalette.StyleInput(_cboTransType);
        _cboTransType.Items.AddRange(
        [
            new TransOption(0, "0 - Acyclic Synchronous (SYNC on event)"),
            new TransOption(1, "1 - Cyclic Synchronous (Every 1 SYNC)"),
            new TransOption(2, "2 - Cyclic Synchronous (Every 2 SYNCs)"),
            new TransOption(252, "252 - RTR-only Synchronous"),
            new TransOption(253, "253 - RTR-only Asynchronous"),
            new TransOption(254, "254 - Event-Driven (Manufacturer Specific)"),
            new TransOption(255, "255 - Event-Driven (Device Profile Specific)")
        ]);

        var lblInh = new Label { Text = "Inhibit (×100µs):", Location = new Point(12, 112), AutoSize = true, ForeColor = UiPalette.TextSecondary };
        _numInhibitTime = new NumericUpDown { Location = new Point(122, 108), Width = 80, Maximum = 65535 };
        UiPalette.StyleInput(_numInhibitTime);

        var lblEvt = new Label { Text = "Event Timer (ms):", Location = new Point(220, 112), AutoSize = true, ForeColor = UiPalette.TextSecondary };
        _numEventTimer = new NumericUpDown { Location = new Point(335, 108), Width = 80, Maximum = 65535 };
        UiPalette.StyleInput(_numEventTimer);

        var lblSyncStart = new Label { Text = "SYNC Start:", Location = new Point(432, 112), AutoSize = true, ForeColor = UiPalette.TextSecondary };
        _numSyncStart = new NumericUpDown { Location = new Point(512, 108), Width = 60, Maximum = 240 };
        UiPalette.StyleInput(_numSyncStart);

        _btnApplyComm = new Button { Text = "Apply Comm", Size = new Size(110, 30), Anchor = AnchorStyles.Top | AnchorStyles.Right, Location = new Point(commCard.Width - 125, 34) };
        UiPalette.StylePrimaryButton(_btnApplyComm);

        commCard.Controls.AddRange(
        [
            _lblChannelHeader,
            lblCob, _txtCobId, _chkNodeIdOffset, _chkEnabled, _chkAllowRtr,
            lblTrans, _cboTransType,
            lblInh, _numInhibitTime, lblEvt, _numEventTimer, lblSyncStart, _numSyncStart,
            _btnApplyComm
        ]);

        // 64-bit Visual Bar Card
        var barCard = new Panel
        {
            Dock = DockStyle.Top,
            Height = 70,
            BackColor = UiPalette.CardBack,
            Padding = new Padding(12, 6, 12, 6)
        };
        _bitBar = new PdoBitBarControl { Dock = DockStyle.Fill };
        barCard.Controls.Add(_bitBar);

        // 雙欄 Mapping 面板
        var mappingPanel = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 3,
            RowCount = 1,
            BackColor = UiPalette.PageBack
        };
        mappingPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 46F));
        mappingPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 105F));
        mappingPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 54F));

        // 左欄：候選物件
        var candCard = new Panel { Dock = DockStyle.Fill, BackColor = UiPalette.CardBack, Padding = new Padding(8) };
        var candTop = new Panel { Dock = DockStyle.Top, Height = 56, BackColor = UiPalette.CardBack };
        var lblCand = new Label { Text = "Available Mappable Objects", Location = new Point(2, 2), AutoSize = true, Font = UiPalette.FontCardTitle, ForeColor = UiPalette.AccentBlue };
        _txtCandidateFilter = new TextBox { Location = new Point(2, 26), Width = 240, Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right, PlaceholderText = "Filter candidates..." };
        UiPalette.StyleInput(_txtCandidateFilter);
        candTop.Controls.AddRange([lblCand, _txtCandidateFilter]);

        _gridCandidates = new DataGridView { Dock = DockStyle.Fill, ReadOnly = true, MultiSelect = false, AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill };
        UiPalette.StyleGrid(_gridCandidates);
        _gridCandidates.Columns.Add(new DataGridViewTextBoxColumn { Name = "Loc", HeaderText = "Index:Sub", FillWeight = 26 });
        _gridCandidates.Columns.Add(new DataGridViewTextBoxColumn { Name = "Name", HeaderText = "Name", FillWeight = 46 });
        _gridCandidates.Columns.Add(new DataGridViewTextBoxColumn { Name = "Access", HeaderText = "Acc", FillWeight = 13 });
        _gridCandidates.Columns.Add(new DataGridViewTextBoxColumn { Name = "Bits", HeaderText = "Bits", FillWeight = 15 });

        candCard.Controls.Add(_gridCandidates);
        candCard.Controls.Add(candTop);

        // 中欄：操作按鈕
        var midPanel = new Panel { Dock = DockStyle.Fill, BackColor = UiPalette.PageBack };
        _btnAddMap = new Button { Text = "Map  ▶", Size = new Size(88, 32), Location = new Point(8, 60) };
        _btnRemoveMap = new Button { Text = "◀ Remove", Size = new Size(88, 32), Location = new Point(8, 102) };
        _btnMoveUp = new Button { Text = "▲ Up", Size = new Size(88, 30), Location = new Point(8, 154) };
        _btnMoveDown = new Button { Text = "▼ Down", Size = new Size(88, 30), Location = new Point(8, 192) };
        UiPalette.StylePrimaryButton(_btnAddMap);
        UiPalette.StyleDangerButton(_btnRemoveMap);
        UiPalette.StyleSecondaryButton(_btnMoveUp);
        UiPalette.StyleSecondaryButton(_btnMoveDown);
        midPanel.Controls.AddRange([_btnAddMap, _btnRemoveMap, _btnMoveUp, _btnMoveDown]);

        // 右欄：已映射項目
        var mappedCard = new Panel { Dock = DockStyle.Fill, BackColor = UiPalette.CardBack, Padding = new Padding(8) };
        var lblMapped = new Label { Text = "Mapped PDO Payload Sequence", Dock = DockStyle.Top, Height = 26, Font = UiPalette.FontCardTitle, ForeColor = UiPalette.AccentBlue };
        _gridMapped = new DataGridView { Dock = DockStyle.Fill, ReadOnly = true, MultiSelect = false, AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill };
        UiPalette.StyleGrid(_gridMapped);
        _gridMapped.Columns.Add(new DataGridViewTextBoxColumn { Name = "Order", HeaderText = "#", FillWeight = 8 });
        _gridMapped.Columns.Add(new DataGridViewTextBoxColumn { Name = "Target", HeaderText = "Target", FillWeight = 22 });
        _gridMapped.Columns.Add(new DataGridViewTextBoxColumn { Name = "Name", HeaderText = "ParameterName", FillWeight = 38 });
        _gridMapped.Columns.Add(new DataGridViewTextBoxColumn { Name = "Bits", HeaderText = "Bits", FillWeight = 11 });
        _gridMapped.Columns.Add(new DataGridViewTextBoxColumn { Name = "RawHex", HeaderText = "32-bit Entry", FillWeight = 21 });

        mappedCard.Controls.Add(_gridMapped);
        mappedCard.Controls.Add(lblMapped);

        mappingPanel.Controls.Add(candCard, 0, 0);
        mappingPanel.Controls.Add(midPanel, 1, 0);
        mappingPanel.Controls.Add(mappedCard, 2, 0);

        var spacer1 = new Panel { Dock = DockStyle.Top, Height = 8, BackColor = UiPalette.PageBack };
        var spacer2 = new Panel { Dock = DockStyle.Top, Height = 8, BackColor = UiPalette.PageBack };

        rightHost.Controls.Add(mappingPanel);
        rightHost.Controls.Add(spacer2);
        rightHost.Controls.Add(barCard);
        rightHost.Controls.Add(spacer1);
        rightHost.Controls.Add(commCard);

        Controls.Add(rightHost);
        Controls.Add(splitterLeft);
        Controls.Add(leftContainer);

        // 事件繫結
        _lstChannels.SelectedIndexChanged += OnChannelSelected;
        _btnAddRpdo.Click += (_, _) => AddChannel(PdoDirection.Rpdo);
        _btnAddTpdo.Click += (_, _) => AddChannel(PdoDirection.Tpdo);
        _btnDelPdo.Click += (_, _) => DeleteSelectedChannel();
        _btnApplyComm.Click += (_, _) => ApplyCommChanges();
        _txtCandidateFilter.TextChanged += (_, _) => RefreshCandidateGrid();
        _btnAddMap.Click += (_, _) => MapSelectedCandidate();
        _btnRemoveMap.Click += (_, _) => RemoveSelectedMapping();
        _btnMoveUp.Click += (_, _) => MoveSelectedMapping(-1);
        _btnMoveDown.Click += (_, _) => MoveSelectedMapping(1);
        _gridCandidates.CellDoubleClick += (_, _) => MapSelectedCandidate();
    }

    public void LoadDocument(EdsDocument doc, byte sampleNodeId = 1)
    {
        if (InvokeRequired)
        {
            BeginInvoke(() => LoadDocument(doc, sampleNodeId));
            return;
        }

        _document = doc;
        _sampleNodeId = sampleNodeId;
        RefreshChannels(preserveSelection: true);
    }

    public void FocusDirection(PdoDirection direction)
    {
        if (InvokeRequired)
        {
            BeginInvoke(() => FocusDirection(direction));
            return;
        }

        for (int i = 0; i < _lstChannels.Items.Count; i++)
        {
            if (_lstChannels.Items[i] is ChannelListItem item && item.Channel.Direction == direction)
            {
                _lstChannels.SelectedIndex = i;
                return;
            }
        }
    }

    public void SelectPdoChannel(ushort index)
    {
        if (InvokeRequired)
        {
            BeginInvoke(() => SelectPdoChannel(index));
            return;
        }

        for (int i = 0; i < _lstChannels.Items.Count; i++)
        {
            if (_lstChannels.Items[i] is ChannelListItem item &&
                (item.Channel.CommIndex == index || item.Channel.MappingIndex == index))
            {
                _lstChannels.SelectedIndex = i;
                return;
            }
        }
    }

    private void RefreshChannels(bool preserveSelection)
    {
        if (_document == null) return;
        ushort? prevComm = preserveSelection ? _selectedChannel?.CommIndex : null;

        _channels = PdoMappingService.ExtractChannels(_document, _sampleNodeId);
        _lstChannels.BeginUpdate();
        _lstChannels.Items.Clear();
        int targetIdx = 0;
        for (int i = 0; i < _channels.Count; i++)
        {
            var ch = _channels[i];
            if (prevComm.HasValue && ch.CommIndex == prevComm.Value) targetIdx = i;
            _lstChannels.Items.Add(new ChannelListItem(ch, _sampleNodeId));
        }
        _lstChannels.EndUpdate();

        if (_lstChannels.Items.Count > 0)
        {
            _lstChannels.SelectedIndex = targetIdx;
        }
        else
        {
            _selectedChannel = null;
            _bitBar.SetMappings([]);
            _gridCandidates.Rows.Clear();
            _gridMapped.Rows.Clear();
        }
    }

    private void OnChannelSelected(object? sender, EventArgs e)
    {
        if (_lstChannels.SelectedItem is not ChannelListItem item) return;
        _selectedChannel = item.Channel;
        BindSelectedChannel();
    }

    private void BindSelectedChannel()
    {
        if (_selectedChannel == null) return;
        _isBinding = true;
        try
        {
            var ch = _selectedChannel;
            _lblChannelHeader.Text = $"{ch.DisplayTitle}  —  {ch.CobId.FormatDisplay(_sampleNodeId)}";
            _txtCobId.Text = $"0x{ch.CobId.BaseCobId:X}";
            _chkNodeIdOffset.Checked = ch.CobId.UseNodeIdOffset;
            _chkEnabled.Checked = !ch.CobId.IsInvalid;
            _chkAllowRtr.Checked = !ch.CobId.NoRtr;

            SelectTransmissionType(ch.TransmissionType);

            bool isTpdo = ch.Direction == PdoDirection.Tpdo;
            _numInhibitTime.Enabled = isTpdo;
            _numEventTimer.Enabled = isTpdo;
            _numSyncStart.Enabled = isTpdo;
            _numInhibitTime.Value = ch.InhibitTime;
            _numEventTimer.Value = ch.EventTimer;
            _numSyncStart.Value = Math.Clamp(ch.SyncStartValue, (byte)0, (byte)240);

            _bitBar.SetMappings(ch.Mappings);
            RefreshCandidateGrid();
            RefreshMappedGrid();
        }
        finally
        {
            _isBinding = false;
        }
    }

    private void SelectTransmissionType(byte transType)
    {
        for (int i = 0; i < _cboTransType.Items.Count; i++)
        {
            if (_cboTransType.Items[i] is TransOption opt && opt.Code == transType)
            {
                _cboTransType.SelectedIndex = i;
                return;
            }
        }
        if (_cboTransType.Items.Count > 0) _cboTransType.SelectedIndex = _cboTransType.Items.Count - 2;
    }

    private void RefreshCandidateGrid()
    {
        if (_document == null || _selectedChannel == null) return;

        string filter = _txtCandidateFilter.Text.Trim();
        var candidates = PdoMappingService.GetMappableCandidates(_document, _selectedChannel.Direction);

        _gridCandidates.SuspendLayout();
        _gridCandidates.Rows.Clear();
        foreach (var c in candidates)
        {
            if (!string.IsNullOrEmpty(filter) &&
                !c.LocationText.Contains(filter, StringComparison.OrdinalIgnoreCase) &&
                !c.Name.Contains(filter, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            int r = _gridCandidates.Rows.Add(
                c.LocationText,
                c.Name,
                CiA301Helper.ToEdsString(c.AccessType),
                c.DefaultBitLength);
            _gridCandidates.Rows[r].Tag = c;
        }
        _gridCandidates.ResumeLayout();
    }

    private void RefreshMappedGrid()
    {
        if (_selectedChannel == null) return;
        _gridMapped.SuspendLayout();
        _gridMapped.Rows.Clear();
        for (int i = 0; i < _selectedChannel.Mappings.Count; i++)
        {
            var m = _selectedChannel.Mappings[i];
            int r = _gridMapped.Rows.Add(
                i + 1,
                $"0x{m.TargetIndex:X4}:{m.TargetSubIndex:X2}",
                m.TargetName,
                m.BitLength,
                m.FormatEdsHex());
            _gridMapped.Rows[r].Tag = m;
        }
        _gridMapped.ResumeLayout();
    }

    private void ApplyCommChanges()
    {
        if (_isBinding || _document == null || _selectedChannel == null) return;

        string raw = _txtCobId.Text.Trim();
        if (raw.StartsWith("0x", StringComparison.OrdinalIgnoreCase)) raw = raw[2..];
        if (!uint.TryParse(raw, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out uint baseId))
        {
            MessageBox.Show("COB-ID 格式錯誤，請輸入十六進位數（例如 0x180）。", "Invalid COB-ID", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        _selectedChannel.CobId.BaseCobId = baseId & 0x1FFFFFFFu;
        _selectedChannel.CobId.UseNodeIdOffset = _chkNodeIdOffset.Checked;
        _selectedChannel.CobId.IsInvalid = !_chkEnabled.Checked;
        _selectedChannel.CobId.NoRtr = !_chkAllowRtr.Checked;
        if (_cboTransType.SelectedItem is TransOption opt)
            _selectedChannel.TransmissionType = opt.Code;

        _selectedChannel.InhibitTime = (ushort)_numInhibitTime.Value;
        _selectedChannel.EventTimer = (ushort)_numEventTimer.Value;
        _selectedChannel.SyncStartValue = (byte)_numSyncStart.Value;

        SaveChannelAndNotify($"Updated communication parameters for {_selectedChannel.DisplayTitle}.");
    }

    private void MapSelectedCandidate()
    {
        if (_document == null || _selectedChannel == null) return;
        if (_gridCandidates.SelectedRows.Count == 0) return;
        if (_gridCandidates.SelectedRows[0].Tag is not PdoCandidateItem cand) return;

        if (_selectedChannel.TotalBits + cand.DefaultBitLength > 64)
        {
            MessageBox.Show(
                $"加入 {cand.Name} ({cand.DefaultBitLength} bits) 將使 PDO 總長度達到 {_selectedChannel.TotalBits + cand.DefaultBitLength} bits，超過 CAN 單幀 64-bit 上限。",
                "PDO Capacity Exceeded",
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning);
            return;
        }

        _selectedChannel.Mappings.Add(new PdoMappingEntry
        {
            MappingSubIndex = (byte)(_selectedChannel.Mappings.Count + 1),
            TargetIndex = cand.Index,
            TargetSubIndex = cand.SubIndex,
            BitLength = cand.DefaultBitLength,
            TargetName = cand.Name,
            IsDummy = cand.IsDummy
        });

        SaveChannelAndNotify($"Mapped {cand.LocationText} into {_selectedChannel.DisplayTitle}.");
    }

    private void RemoveSelectedMapping()
    {
        if (_document == null || _selectedChannel == null) return;
        if (_gridMapped.SelectedRows.Count == 0) return;
        int idx = _gridMapped.SelectedRows[0].Index;
        if (idx < 0 || idx >= _selectedChannel.Mappings.Count) return;

        _selectedChannel.Mappings.RemoveAt(idx);
        SaveChannelAndNotify($"Removed mapping entry from {_selectedChannel.DisplayTitle}.");
    }

    private void MoveSelectedMapping(int delta)
    {
        if (_document == null || _selectedChannel == null) return;
        if (_gridMapped.SelectedRows.Count == 0) return;
        int idx = _gridMapped.SelectedRows[0].Index;
        int target = idx + delta;
        if (target < 0 || target >= _selectedChannel.Mappings.Count) return;

        (_selectedChannel.Mappings[idx], _selectedChannel.Mappings[target]) =
            (_selectedChannel.Mappings[target], _selectedChannel.Mappings[idx]);

        SaveChannelAndNotify($"Reordered mapping in {_selectedChannel.DisplayTitle}.");
        if (target < _gridMapped.Rows.Count) _gridMapped.Rows[target].Selected = true;
    }

    private void SaveChannelAndNotify(string statusMsg)
    {
        if (_document == null || _selectedChannel == null) return;
        PdoMappingService.ApplyChannelToDocument(_document, _selectedChannel);
        _bitBar.SetMappings(_selectedChannel.Mappings);
        RefreshMappedGrid();
        RefreshChannels(preserveSelection: true);
        StatusReported?.Invoke(this, statusMsg);
        DocumentModified?.Invoke(this, EventArgs.Empty);
    }

    private void AddChannel(PdoDirection dir)
    {
        if (_document == null) return;
        var created = PdoMappingService.AddPdoChannel(_document, dir);
        _selectedChannel = created;
        RefreshChannels(preserveSelection: true);
        StatusReported?.Invoke(this, $"Created {created.DisplayTitle}.");
        DocumentModified?.Invoke(this, EventArgs.Empty);
    }

    private void DeleteSelectedChannel()
    {
        if (_document == null || _selectedChannel == null) return;
        if (MessageBox.Show($"確定要刪除 {_selectedChannel.DisplayTitle}（含 Communication 與 Mapping 物件）嗎？", "Confirm Delete PDO", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
            return;

        string title = _selectedChannel.DisplayTitle;
        PdoMappingService.DeletePdoChannel(_document, _selectedChannel.Direction, _selectedChannel.ChannelNumber);
        _selectedChannel = null;
        RefreshChannels(preserveSelection: false);
        StatusReported?.Invoke(this, $"Deleted {title}.");
        DocumentModified?.Invoke(this, EventArgs.Empty);
    }

    private sealed class ChannelListItem(PdoChannelModel channel, byte sampleNodeId)
    {
        public PdoChannelModel Channel { get; } = channel;
        public override string ToString()
        {
            string state = Channel.CobId.IsInvalid ? "OFF" : $"0x{Channel.CobId.EffectiveCanId(sampleNodeId):X3}";
            return $"{Channel.DisplayTitle} [{state}, {Channel.TotalBits}b]";
        }
    }

    private sealed record TransOption(byte Code, string Display)
    {
        public override string ToString() => Display;
    }
}
