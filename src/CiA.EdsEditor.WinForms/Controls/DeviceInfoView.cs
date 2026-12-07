using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Windows.Forms;
using CiA.EdsEditor.Core.Models;
using CiA.EdsEditor.WinForms.Theme;

namespace CiA.EdsEditor.WinForms.Controls;

/// <summary>
/// 設備與檔案中繼資料編輯視圖（管理 [FileInfo]、[DeviceInfo]、[DeviceComissioning]、[DummyUsage]、[Comments]）
/// </summary>
public sealed class DeviceInfoView : UserControl
{
    private readonly FlowLayoutPanel _scrollHost;
    private readonly Panel _cardFile;
    private readonly Panel _cardDevice;
    private readonly Panel _cardCommissioning;
    private readonly Panel _cardDummy;
    private readonly Panel _cardComments;

    // FileInfo
    private TextBox _txtFileName = null!;
    private TextBox _txtFileVersion = null!;
    private TextBox _txtFileRevision = null!;
    private TextBox _txtEdsVersion = null!;
    private TextBox _txtDescription = null!;
    private TextBox _txtCreatedBy = null!;
    private TextBox _txtModifiedBy = null!;
    private TextBox _txtCreationDateTime = null!;
    private TextBox _txtModDateTime = null!;

    // DeviceInfo
    private TextBox _txtVendorName = null!;
    private TextBox _txtVendorNumber = null!;
    private TextBox _txtProductName = null!;
    private TextBox _txtProductNumber = null!;
    private TextBox _txtRevisionNumber = null!;
    private TextBox _txtOrderCode = null!;
    private NumericUpDown _numGranularity = null!;
    private CheckBox _chkBootMaster = null!;
    private CheckBox _chkBootSlave = null!;
    private CheckBox _chkDynamic = null!;
    private CheckBox _chkGroupMsg = null!;
    private CheckBox _chkLss = null!;
    private Label _lblPdoCounts = null!;
    private readonly Dictionary<int, CheckBox> _baudChecks = new();

    // Commissioning (DCF)
    private CheckBox _chkCommPresent = null!;
    private NumericUpDown _numCommNodeId = null!;
    private TextBox _txtCommNodeName = null!;
    private TextBox _txtCommBaud = null!;
    private TextBox _txtCommNetNumber = null!;
    private TextBox _txtCommNetName = null!;
    private CheckBox _chkCanManager = null!;
    private TextBox _txtLssSerial = null!;

    // DummyUsage
    private readonly Dictionary<ushort, CheckBox> _dummyChecks = new();

    // Comments
    private TextBox _txtComments = null!;

    private EdsDocument? _document;
    private bool _isLoading;

    public event EventHandler? DocumentModified;

    public DeviceInfoView()
    {
        Dock = DockStyle.Fill;
        BackColor = UiPalette.PageBack;
        DoubleBuffered = true;

        _scrollHost = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoScroll = true,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = true,
            Padding = new Padding(14),
            BackColor = UiPalette.PageBack
        };

        _cardFile = BuildFileInfoCard();
        _cardDevice = BuildDeviceInfoCard();
        _cardCommissioning = BuildCommissioningCard();
        _cardDummy = BuildDummyCard();
        _cardComments = BuildCommentsCard();

        _scrollHost.Controls.AddRange([_cardFile, _cardDevice, _cardCommissioning, _cardDummy, _cardComments]);
        Controls.Add(_scrollHost);

        Resize += (_, _) => AdjustCardWidths();
    }

    public void LoadDocument(EdsDocument doc)
    {
        if (InvokeRequired)
        {
            BeginInvoke(() => LoadDocument(doc));
            return;
        }

        _isLoading = true;
        _document = doc;
        try
        {
            var f = doc.FileInfo;
            _txtFileName.Text = f.FileName;
            _txtFileVersion.Text = f.FileVersion;
            _txtFileRevision.Text = f.FileRevision;
            _txtEdsVersion.Text = f.EdsVersion;
            _txtDescription.Text = f.Description;
            _txtCreatedBy.Text = f.CreatedBy;
            _txtModifiedBy.Text = f.ModifiedBy;
            _txtCreationDateTime.Text = $"{f.CreationDate} {f.CreationTime}".Trim();
            _txtModDateTime.Text = $"{f.ModificationDate} {f.ModificationTime}".Trim();

            var d = doc.DeviceInfo;
            _txtVendorName.Text = d.VendorName;
            _txtVendorNumber.Text = d.VendorNumber;
            _txtProductName.Text = d.ProductName;
            _txtProductNumber.Text = d.ProductNumber;
            _txtRevisionNumber.Text = d.RevisionNumber;
            _txtOrderCode.Text = d.OrderCode;
            _numGranularity.Value = Math.Clamp(d.Granularity, 1, 64);
            _chkBootMaster.Checked = d.SimpleBootUpMaster;
            _chkBootSlave.Checked = d.SimpleBootUpSlave;
            _chkDynamic.Checked = d.DynamicChannelsSupported;
            _chkGroupMsg.Checked = d.GroupMessaging;
            _chkLss.Checked = d.LssSupported;
            _lblPdoCounts.Text = $"RPDO: {d.NrOfRxPdo}  /  TPDO: {d.NrOfTxPdo}";

            _baudChecks[10].Checked = d.BaudRate10;
            _baudChecks[20].Checked = d.BaudRate20;
            _baudChecks[50].Checked = d.BaudRate50;
            _baudChecks[125].Checked = d.BaudRate125;
            _baudChecks[250].Checked = d.BaudRate250;
            _baudChecks[500].Checked = d.BaudRate500;
            _baudChecks[800].Checked = d.BaudRate800;
            _baudChecks[1000].Checked = d.BaudRate1000;

            var c = doc.DeviceCommissioning;
            _chkCommPresent.Checked = c.IsPresent;
            _numCommNodeId.Value = Math.Clamp(c.NodeId, (byte)0, (byte)127);
            _txtCommNodeName.Text = c.NodeName;
            _txtCommBaud.Text = c.Baudrate.ToString(CultureInfo.InvariantCulture);
            _txtCommNetNumber.Text = c.NetNumber.ToString(CultureInfo.InvariantCulture);
            _txtCommNetName.Text = c.NetworkName;
            _chkCanManager.Checked = c.CanOpenManager;
            _txtLssSerial.Text = c.LssSerialNumber;

            foreach (var kv in _dummyChecks)
            {
                kv.Value.Checked = doc.DummyUsage.Entries.TryGetValue(kv.Key, out bool en) && en;
            }

            _txtComments.Text = string.Join(Environment.NewLine, doc.Comments.Lines);
        }
        finally
        {
            _isLoading = false;
        }
    }

    public void FocusSection(string sectionKey)
    {
        if (InvokeRequired)
        {
            BeginInvoke(() => FocusSection(sectionKey));
            return;
        }

        Control target = sectionKey switch
        {
            "CommissioningDummy" => _cardCommissioning,
            "Comments" => _cardComments,
            _ => _cardFile
        };
        _scrollHost.ScrollControlIntoView(target);
    }

    private void AdjustCardWidths()
    {
        int avail = Math.Max(460, _scrollHost.ClientSize.Width - 42);
        int half = avail >= 980 ? (avail - 16) / 2 : avail;
        _cardFile.Width = half;
        _cardDevice.Width = half;
        _cardCommissioning.Width = half;
        _cardDummy.Width = half;
        _cardComments.Width = avail >= 980 ? avail : half;
    }

    private Panel CreateCard(string title, int width, int height)
    {
        var card = new Panel
        {
            Width = width,
            Height = height,
            BackColor = UiPalette.CardBack,
            Margin = new Padding(0, 0, 12, 12),
            Padding = new Padding(14)
        };

        var header = new Label
        {
            Text = title,
            Dock = DockStyle.Top,
            Height = 28,
            Font = UiPalette.FontCardTitle,
            ForeColor = UiPalette.AccentBlue
        };

        var sep = new Panel
        {
            Dock = DockStyle.Top,
            Height = 1,
            BackColor = UiPalette.BorderColor
        };

        card.Controls.Add(sep);
        card.Controls.Add(header);
        return card;
    }

    private Panel BuildFileInfoCard()
    {
        var card = CreateCard("[FileInfo]", 480, 315);
        int y = 52;
        _txtFileName = AddField(card, "FileName:", ref y);
        _txtDescription = AddField(card, "Description:", ref y);
        _txtFileVersion = AddField(card, "FileVersion:", ref y, width: 120);
        _txtFileRevision = AddField(card, "FileRevision:", ref y, width: 120);
        _txtEdsVersion = AddField(card, "EDSVersion:", ref y, width: 120);
        _txtCreatedBy = AddField(card, "CreatedBy:", ref y);
        _txtModifiedBy = AddField(card, "ModifiedBy:", ref y);
        _txtCreationDateTime = AddField(card, "Creation:", ref y, readOnly: true);
        _txtModDateTime = AddField(card, "Modified:", ref y, readOnly: true);

        WireText(_txtFileName, v => _document!.FileInfo.FileName = v);
        WireText(_txtDescription, v => _document!.FileInfo.Description = v);
        WireText(_txtFileVersion, v => _document!.FileInfo.FileVersion = v);
        WireText(_txtFileRevision, v => _document!.FileInfo.FileRevision = v);
        WireText(_txtEdsVersion, v => _document!.FileInfo.EdsVersion = v);
        WireText(_txtCreatedBy, v => _document!.FileInfo.CreatedBy = v);
        WireText(_txtModifiedBy, v => _document!.FileInfo.ModifiedBy = v);

        return card;
    }

    private Panel BuildDeviceInfoCard()
    {
        var card = CreateCard("[DeviceInfo]", 480, 415);
        int y = 52;
        _txtVendorName = AddField(card, "VendorName:", ref y);
        _txtVendorNumber = AddField(card, "VendorNumber:", ref y, width: 160);
        _txtProductName = AddField(card, "ProductName:", ref y);
        _txtProductNumber = AddField(card, "ProductNumber:", ref y, width: 160);
        _txtRevisionNumber = AddField(card, "RevisionNumber:", ref y, width: 160);
        _txtOrderCode = AddField(card, "OrderCode:", ref y);

        var lblGran = new Label { Text = "Granularity (bits):", Location = new Point(14, y + 3), AutoSize = true, ForeColor = UiPalette.TextSecondary };
        _numGranularity = new NumericUpDown { Location = new Point(145, y), Width = 80, Minimum = 1, Maximum = 64, Value = 8 };
        UiPalette.StyleInput(_numGranularity);
        _lblPdoCounts = new Label { Text = "RPDO: 0 / TPDO: 0", Location = new Point(240, y + 3), AutoSize = true, ForeColor = UiPalette.AccentBlue, Font = UiPalette.FontUiBold };
        card.Controls.AddRange([lblGran, _numGranularity, _lblPdoCounts]);
        y += 32;

        var lblBaud = new Label { Text = "Supported BaudRates (kbps):", Location = new Point(14, y), AutoSize = true, ForeColor = UiPalette.TextSecondary };
        card.Controls.Add(lblBaud);
        y += 22;

        int[] bauds = [10, 20, 50, 125, 250, 500, 800, 1000];
        int bx = 14;
        foreach (int b in bauds)
        {
            var chk = new CheckBox { Text = b.ToString(CultureInfo.InvariantCulture), Location = new Point(bx, y), Width = 54, ForeColor = UiPalette.TextPrimary };
            _baudChecks[b] = chk;
            card.Controls.Add(chk);
            bx += 55;
        }
        y += 30;

        _chkBootSlave = AddCheck(card, "SimpleBootUpSlave", 14, y);
        _chkBootMaster = AddCheck(card, "SimpleBootUpMaster", 185, y);
        y += 26;
        _chkDynamic = AddCheck(card, "DynamicChannels", 14, y);
        _chkGroupMsg = AddCheck(card, "GroupMessaging", 185, y);
        _chkLss = AddCheck(card, "LSS_Supported", 335, y);

        WireText(_txtVendorName, v => _document!.DeviceInfo.VendorName = v);
        WireText(_txtVendorNumber, v => _document!.DeviceInfo.VendorNumber = v);
        WireText(_txtProductName, v => _document!.DeviceInfo.ProductName = v);
        WireText(_txtProductNumber, v => _document!.DeviceInfo.ProductNumber = v);
        WireText(_txtRevisionNumber, v => _document!.DeviceInfo.RevisionNumber = v);
        WireText(_txtOrderCode, v => _document!.DeviceInfo.OrderCode = v);

        _numGranularity.ValueChanged += (_, _) => NotifyIfReady(() => _document!.DeviceInfo.Granularity = (int)_numGranularity.Value);
        _chkBootSlave.CheckedChanged += (_, _) => NotifyIfReady(() => _document!.DeviceInfo.SimpleBootUpSlave = _chkBootSlave.Checked);
        _chkBootMaster.CheckedChanged += (_, _) => NotifyIfReady(() => _document!.DeviceInfo.SimpleBootUpMaster = _chkBootMaster.Checked);
        _chkDynamic.CheckedChanged += (_, _) => NotifyIfReady(() => _document!.DeviceInfo.DynamicChannelsSupported = _chkDynamic.Checked);
        _chkGroupMsg.CheckedChanged += (_, _) => NotifyIfReady(() => _document!.DeviceInfo.GroupMessaging = _chkGroupMsg.Checked);
        _chkLss.CheckedChanged += (_, _) => NotifyIfReady(() => _document!.DeviceInfo.LssSupported = _chkLss.Checked);

        _baudChecks[10].CheckedChanged += (_, _) => NotifyIfReady(() => _document!.DeviceInfo.BaudRate10 = _baudChecks[10].Checked);
        _baudChecks[20].CheckedChanged += (_, _) => NotifyIfReady(() => _document!.DeviceInfo.BaudRate20 = _baudChecks[20].Checked);
        _baudChecks[50].CheckedChanged += (_, _) => NotifyIfReady(() => _document!.DeviceInfo.BaudRate50 = _baudChecks[50].Checked);
        _baudChecks[125].CheckedChanged += (_, _) => NotifyIfReady(() => _document!.DeviceInfo.BaudRate125 = _baudChecks[125].Checked);
        _baudChecks[250].CheckedChanged += (_, _) => NotifyIfReady(() => _document!.DeviceInfo.BaudRate250 = _baudChecks[250].Checked);
        _baudChecks[500].CheckedChanged += (_, _) => NotifyIfReady(() => _document!.DeviceInfo.BaudRate500 = _baudChecks[500].Checked);
        _baudChecks[800].CheckedChanged += (_, _) => NotifyIfReady(() => _document!.DeviceInfo.BaudRate800 = _baudChecks[800].Checked);
        _baudChecks[1000].CheckedChanged += (_, _) => NotifyIfReady(() => _document!.DeviceInfo.BaudRate1000 = _baudChecks[1000].Checked);

        return card;
    }

    private Panel BuildCommissioningCard()
    {
        var card = CreateCard("[DeviceComissioning] (DCF)", 480, 300);
        int y = 50;

        _chkCommPresent = AddCheck(card, "Enable DCF Commissioning Section", 14, y);
        _chkCommPresent.Font = UiPalette.FontUiBold;
        y += 28;

        var lblNode = new Label { Text = "NodeID (1..127):", Location = new Point(14, y + 3), AutoSize = true, ForeColor = UiPalette.TextSecondary };
        _numCommNodeId = new NumericUpDown { Location = new Point(145, y), Width = 80, Minimum = 0, Maximum = 127, Value = 1 };
        UiPalette.StyleInput(_numCommNodeId);
        card.Controls.AddRange([lblNode, _numCommNodeId]);
        y += 28;

        _txtCommNodeName = AddField(card, "NodeName:", ref y);
        _txtCommBaud = AddField(card, "Baudrate (kbps):", ref y, width: 120);
        _txtCommNetNumber = AddField(card, "NetNumber:", ref y, width: 120);
        _txtCommNetName = AddField(card, "NetworkName:", ref y);
        _txtLssSerial = AddField(card, "LSS_SerialNumber:", ref y, width: 180);
        _chkCanManager = AddCheck(card, "CANopenManager", 145, y);

        _chkCommPresent.CheckedChanged += (_, _) => NotifyIfReady(() =>
        {
            _document!.DeviceCommissioning.IsPresent = _chkCommPresent.Checked;
            _document.IsDcf = _chkCommPresent.Checked;
        });
        _numCommNodeId.ValueChanged += (_, _) => NotifyIfReady(() => _document!.DeviceCommissioning.NodeId = (byte)_numCommNodeId.Value);
        WireText(_txtCommNodeName, v => _document!.DeviceCommissioning.NodeName = v);
        WireText(_txtCommBaud, v => { if (int.TryParse(v, out int b)) _document!.DeviceCommissioning.Baudrate = b; });
        WireText(_txtCommNetNumber, v => { if (int.TryParse(v, out int n)) _document!.DeviceCommissioning.NetNumber = n; });
        WireText(_txtCommNetName, v => _document!.DeviceCommissioning.NetworkName = v);
        WireText(_txtLssSerial, v => _document!.DeviceCommissioning.LssSerialNumber = v);
        _chkCanManager.CheckedChanged += (_, _) => NotifyIfReady(() => _document!.DeviceCommissioning.CanOpenManager = _chkCanManager.Checked);

        return card;
    }

    private Panel BuildDummyCard()
    {
        var card = CreateCard("[DummyUsage] (RPDO Padding Types)", 480, 230);
        (ushort Index, string Label)[] items =
        [
            (0x0001, "Dummy0001 (BOOLEAN)"),
            (0x0002, "Dummy0002 (INTEGER8)"),
            (0x0003, "Dummy0003 (INTEGER16)"),
            (0x0004, "Dummy0004 (INTEGER32)"),
            (0x0005, "Dummy0005 (UNSIGNED8)"),
            (0x0006, "Dummy0006 (UNSIGNED16)"),
            (0x0007, "Dummy0007 (UNSIGNED32)")
        ];

        int y = 52;
        for (int i = 0; i < items.Length; i++)
        {
            int col = i % 2;
            int row = i / 2;
            var item = items[i];
            var chk = AddCheck(card, item.Label, col == 0 ? 14 : 240, y + row * 30);
            _dummyChecks[item.Index] = chk;
            chk.CheckedChanged += (_, _) => NotifyIfReady(() => _document!.DummyUsage.Entries[item.Index] = chk.Checked);
        }

        return card;
    }

    private Panel BuildCommentsCard()
    {
        var card = CreateCard("[Comments]", 972, 180);
        _txtComments = new TextBox
        {
            Location = new Point(14, 52),
            Size = new Size(940, 112),
            Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Bottom,
            Multiline = true,
            ScrollBars = ScrollBars.Vertical
        };
        UiPalette.StyleInput(_txtComments);
        _txtComments.Font = UiPalette.FontMono;
        card.Controls.Add(_txtComments);

        _txtComments.TextChanged += (_, _) => NotifyIfReady(() =>
        {
            _document!.Comments.Lines.Clear();
            if (!string.IsNullOrEmpty(_txtComments.Text))
            {
                _document.Comments.Lines.AddRange(_txtComments.Text.Split(["\r\n", "\n"], StringSplitOptions.None));
            }
        });

        return card;
    }

    private TextBox AddField(Panel parent, string label, ref int y, int width = 305, bool readOnly = false)
    {
        var lbl = new Label { Text = label, Location = new Point(14, y + 3), AutoSize = true, ForeColor = UiPalette.TextSecondary };
        var tb = new TextBox
        {
            Location = new Point(145, y),
            Width = width,
            ReadOnly = readOnly,
            Anchor = width > 200 ? AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right : AnchorStyles.Top | AnchorStyles.Left
        };
        UiPalette.StyleInput(tb);
        if (readOnly) tb.ForeColor = UiPalette.TextMuted;
        parent.Controls.AddRange([lbl, tb]);
        y += 28;
        return tb;
    }

    private static CheckBox AddCheck(Panel parent, string text, int x, int y)
    {
        var chk = new CheckBox
        {
            Text = text,
            Location = new Point(x, y),
            AutoSize = true,
            ForeColor = UiPalette.TextPrimary
        };
        parent.Controls.Add(chk);
        return chk;
    }

    private void WireText(TextBox tb, Action<string> setter)
    {
        tb.TextChanged += (_, _) => NotifyIfReady(() => setter(tb.Text.Trim()));
    }

    private void NotifyIfReady(Action updateAction)
    {
        if (_isLoading || _document == null) return;
        updateAction();
        DocumentModified?.Invoke(this, EventArgs.Empty);
    }
}
