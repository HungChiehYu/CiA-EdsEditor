using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
using CiA.EdsEditor.Core.Models;
using CiA.EdsEditor.WinForms.Theme;

namespace CiA.EdsEditor.WinForms.Dialogs;

/// <summary>
/// 新增 SubIndex 子物件對話框（自動推薦下一個十六進位 SubIndex）
/// </summary>
public sealed class AddSubObjectDialog : Form
{
    private readonly OdObject _parent;
    private readonly TextBox _txtSubIndex;
    private readonly TextBox _txtName;
    private readonly ComboBox _cboDataType;
    private readonly ComboBox _cboAccess;
    private readonly TextBox _txtDefault;
    private readonly CheckBox _chkPdoMap;
    private readonly Label _lblError;

    public OdSubObject? CreatedSubObject { get; private set; }

    public AddSubObjectDialog(OdObject parent)
    {
        _parent = parent;
        Text = $"Add SubIndex to 0x{parent.Index:X4}";
        Size = new Size(440, 320);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterParent;
        BackColor = UiPalette.PageBack;
        ForeColor = UiPalette.TextPrimary;
        Font = UiPalette.FontUiRegular;

        byte nextSub = FindNextSubIndex(parent);

        var lblSub = CreateLabel("SubIndex (Hex):", 20, 22);
        _txtSubIndex = new TextBox { Location = new Point(145, 18), Width = 110, Text = $"0x{nextSub:X2}" };
        UiPalette.StyleInput(_txtSubIndex);

        var lblName = CreateLabel("ParameterName:", 20, 58);
        _txtName = new TextBox { Location = new Point(145, 54), Width = 260, Text = nextSub == 0 ? "Number of Entries" : $"SubEntry_{nextSub:X2}" };
        UiPalette.StyleInput(_txtName);

        var lblDt = CreateLabel("DataType:", 20, 94);
        _cboDataType = new ComboBox { Location = new Point(145, 90), Width = 260, DropDownStyle = ComboBoxStyle.DropDownList };
        UiPalette.StyleInput(_cboDataType);
        foreach (OdDataType dt in Enum.GetValues<OdDataType>())
        {
            if (dt == OdDataType.Unknown) continue;
            _cboDataType.Items.Add(new DataTypeOption(dt, CiA301Helper.GetDataTypeDisplayName(dt)));
        }
        var defaultDt = nextSub == 0 ? OdDataType.Unsigned8 : OdDataType.Unsigned32;
        _cboDataType.SelectedItem = _cboDataType.Items.Cast<DataTypeOption>().FirstOrDefault(x => x.DataType == defaultDt);

        var lblAcc = CreateLabel("AccessType:", 20, 130);
        _cboAccess = new ComboBox { Location = new Point(145, 126), Width = 120, DropDownStyle = ComboBoxStyle.DropDownList };
        UiPalette.StyleInput(_cboAccess);
        _cboAccess.Items.AddRange(["ro", "rw", "wo", "const", "rwr", "rww"]);
        _cboAccess.SelectedItem = nextSub == 0 ? "ro" : "rw";

        var lblDef = CreateLabel("DefaultValue:", 20, 166);
        _txtDefault = new TextBox { Location = new Point(145, 162), Width = 180, Text = "0" };
        UiPalette.StyleInput(_txtDefault);

        _chkPdoMap = new CheckBox
        {
            Text = "Allow PDO Mapping (PDOMapping=1)",
            Location = new Point(145, 198),
            AutoSize = true,
            ForeColor = UiPalette.TextPrimary
        };

        _lblError = new Label { Location = new Point(20, 224), Size = new Size(385, 20), ForeColor = UiPalette.AccentRed };

        var btnOk = new Button { Text = "Create", Size = new Size(100, 30), Location = new Point(195, 248) };
        UiPalette.StylePrimaryButton(btnOk);
        var btnCancel = new Button { Text = "Cancel", Size = new Size(100, 30), Location = new Point(305, 248), DialogResult = DialogResult.Cancel };
        UiPalette.StyleSecondaryButton(btnCancel);

        Controls.AddRange([lblSub, _txtSubIndex, lblName, _txtName, lblDt, _cboDataType, lblAcc, _cboAccess, lblDef, _txtDefault, _chkPdoMap, _lblError, btnOk, btnCancel]);
        AcceptButton = btnOk;
        CancelButton = btnCancel;
        btnOk.Click += OnConfirm;
    }

    private static byte FindNextSubIndex(OdObject parent)
    {
        for (int i = 0; i <= 255; i++)
        {
            if (!parent.SubObjects.ContainsKey((byte)i)) return (byte)i;
        }
        return 1;
    }

    private Label CreateLabel(string text, int x, int y) => new()
    {
        Text = text,
        Location = new Point(x, y),
        AutoSize = true,
        ForeColor = UiPalette.TextSecondary
    };

    private void OnConfirm(object? sender, EventArgs e)
    {
        string raw = _txtSubIndex.Text.Trim();
        if (raw.StartsWith("0x", StringComparison.OrdinalIgnoreCase)) raw = raw[2..];
        if (!byte.TryParse(raw, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out byte subIdx))
        {
            _lblError.Text = "SubIndex 格式錯誤，請輸入 00..FF 十六進位數。";
            return;
        }
        if (_parent.SubObjects.ContainsKey(subIdx))
        {
            _lblError.Text = $"SubIndex 0x{subIdx:X2} 已存在。";
            return;
        }

        string name = _txtName.Text.Trim();
        if (string.IsNullOrEmpty(name))
        {
            _lblError.Text = "ParameterName 不可為空。";
            return;
        }

        var dt = (_cboDataType.SelectedItem as DataTypeOption)?.DataType ?? OdDataType.Unsigned32;
        string accessStr = _cboAccess.SelectedItem?.ToString() ?? "rw";

        CreatedSubObject = new OdSubObject
        {
            SubIndex = subIdx,
            ParameterName = name,
            ObjectType = OdObjectType.Var,
            DataType = dt,
            RawDataTypeCode = (ushort)dt,
            AccessType = CiA301Helper.ParseAccessType(accessStr),
            RawAccessType = accessStr,
            DefaultValue = _txtDefault.Text.Trim(),
            PdoMapping = _chkPdoMap.Checked
        };

        DialogResult = DialogResult.OK;
        Close();
    }

    private sealed record DataTypeOption(OdDataType DataType, string Display)
    {
        public override string ToString() => Display;
    }
}
