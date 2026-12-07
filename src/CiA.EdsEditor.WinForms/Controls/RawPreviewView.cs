using System;
using System.Drawing;
using System.Windows.Forms;
using CiA.EdsEditor.Core.Models;
using CiA.EdsEditor.Core.Parsing;
using CiA.EdsEditor.WinForms.Theme;

namespace CiA.EdsEditor.WinForms.Controls;

/// <summary>
/// EDS / DCF 即時序列化純文字預覽視圖
/// </summary>
public sealed class RawPreviewView : UserControl
{
    private readonly RadioButton _rbEds;
    private readonly RadioButton _rbDcf;
    private readonly Button _btnRefresh;
    private readonly Button _btnCopy;
    private readonly Label _lblInfo;
    private readonly TextBox _txtRaw;

    private EdsDocument? _document;

    public event EventHandler<string>? StatusReported;

    public RawPreviewView()
    {
        Dock = DockStyle.Fill;
        BackColor = UiPalette.PageBack;
        DoubleBuffered = true;

        var topBar = new Panel
        {
            Dock = DockStyle.Top,
            Height = 46,
            BackColor = UiPalette.CardBack,
            Padding = new Padding(12, 8, 12, 8)
        };

        _rbEds = new RadioButton { Text = "EDS Format", Checked = true, AutoSize = true, Location = new Point(14, 13), ForeColor = UiPalette.TextPrimary, Font = UiPalette.FontUiBold };
        _rbDcf = new RadioButton { Text = "DCF Format (with Commissioning)", AutoSize = true, Location = new Point(125, 13), ForeColor = UiPalette.TextPrimary, Font = UiPalette.FontUiBold };

        _lblInfo = new Label { Text = "", AutoSize = true, Location = new Point(370, 14), ForeColor = UiPalette.TextMuted };

        _btnRefresh = new Button { Text = "Refresh", Size = new Size(90, 30), Anchor = AnchorStyles.Top | AnchorStyles.Right, Location = new Point(topBar.Width - 205, 8) };
        UiPalette.StyleSecondaryButton(_btnRefresh);

        _btnCopy = new Button { Text = "Copy All", Size = new Size(95, 30), Anchor = AnchorStyles.Top | AnchorStyles.Right, Location = new Point(topBar.Width - 108, 8) };
        UiPalette.StylePrimaryButton(_btnCopy);

        topBar.Controls.AddRange([_rbEds, _rbDcf, _lblInfo, _btnRefresh, _btnCopy]);

        _txtRaw = new TextBox
        {
            Dock = DockStyle.Fill,
            Multiline = true,
            ReadOnly = true,
            ScrollBars = ScrollBars.Both,
            WordWrap = false,
            BackColor = UiPalette.InputBack,
            ForeColor = UiPalette.TextSecondary,
            Font = UiPalette.FontMono,
            BorderStyle = BorderStyle.FixedSingle
        };

        var host = new Panel { Dock = DockStyle.Fill, Padding = new Padding(12), BackColor = UiPalette.PageBack };
        host.Controls.Add(_txtRaw);

        Controls.Add(host);
        Controls.Add(topBar);

        _rbEds.CheckedChanged += (_, _) => RefreshPreview();
        _btnRefresh.Click += (_, _) => RefreshPreview();
        _btnCopy.Click += (_, _) =>
        {
            if (!string.IsNullOrEmpty(_txtRaw.Text))
            {
                Clipboard.SetText(_txtRaw.Text);
                StatusReported?.Invoke(this, "Copied serialized EDS/DCF content to clipboard.");
            }
        };
    }

    public void LoadDocument(EdsDocument doc)
    {
        if (InvokeRequired)
        {
            BeginInvoke(() => LoadDocument(doc));
            return;
        }

        _document = doc;
        _rbDcf.Checked = doc.IsDcf;
        _rbEds.Checked = !doc.IsDcf;
        RefreshPreview();
    }

    public void RefreshPreview()
    {
        if (InvokeRequired)
        {
            BeginInvoke(RefreshPreview);
            return;
        }

        if (_document == null) return;
        string text = EdsSerializer.Serialize(_document, asDcfOverride: _rbDcf.Checked, updateModificationTimestamp: false);
        _txtRaw.Text = text;
        _txtRaw.SelectionStart = 0;
        _txtRaw.SelectionLength = 0;
        _lblInfo.Text = $"{_txtRaw.Lines.Length} lines · {text.Length:N0} chars";
    }
}
