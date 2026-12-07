using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
using CiA.EdsEditor.Core.Models;
using CiA.EdsEditor.Core.Services;
using CiA.EdsEditor.WinForms.Theme;

namespace CiA.EdsEditor.WinForms.Dialogs;

/// <summary>
/// 新增 Object Dictionary 主物件對話框（支援自訂 Index 或從 CiA 301 標準目錄快速插入）
/// </summary>
public sealed class AddObjectDialog : Form
{
    private readonly IReadOnlySet<ushort> _existingIndices;
    private readonly RadioButton _rbCustom;
    private readonly RadioButton _rbTemplate;
    private readonly TextBox _txtIndex;
    private readonly TextBox _txtName;
    private readonly ComboBox _cboObjectType;
    private readonly ComboBox _cboDataType;
    private readonly ComboBox _cboAccess;
    private readonly ComboBox _cboTemplates;
    private readonly Label _lblError;
    private readonly Button _btnOk;
    private readonly Button _btnCancel;

    public OdObject? CreatedObject { get; private set; }

    public AddObjectDialog(IReadOnlySet<ushort> existingIndices)
    {
        _existingIndices = existingIndices;

        Text = "Add Object Dictionary Entry";
        Size = new Size(490, 390);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterParent;
        BackColor = UiPalette.PageBack;
        ForeColor = UiPalette.TextPrimary;
        Font = UiPalette.FontUiRegular;

        _rbCustom = new RadioButton
        {
            Text = "Custom Object",
            Location = new Point(20, 18),
            AutoSize = true,
            Checked = true,
            ForeColor = UiPalette.TextPrimary,
            Font = UiPalette.FontUiBold
        };
        _rbTemplate = new RadioButton
        {
            Text = "CiA 301 Standard Template",
            Location = new Point(175, 18),
            AutoSize = true,
            ForeColor = UiPalette.TextPrimary,
            Font = UiPalette.FontUiBold
        };

        var lblTpl = CreateLabel("Template:", 20, 56);
        _cboTemplates = new ComboBox
        {
            Location = new Point(140, 52),
            Width = 315,
            DropDownStyle = ComboBoxStyle.DropDownList
        };
        UiPalette.StyleInput(_cboTemplates);
        foreach (var tpl in EdsTemplateFactory.StandardObjectCatalog)
        {
            bool exists = _existingIndices.Contains(tpl.Index);
            string suffix = exists ? " [Exists]" : string.Empty;
            _cboTemplates.Items.Add(new TemplateOption(tpl, $"0x{tpl.Index:X4} - {tpl.Name}{suffix}"));
        }
        if (_cboTemplates.Items.Count > 0) _cboTemplates.SelectedIndex = 0;

        var lblIdx = CreateLabel("Index (Hex):", 20, 96);
        _txtIndex = new TextBox { Location = new Point(140, 92), Width = 140, Text = SuggestNextManufacturerIndex() };
        UiPalette.StyleInput(_txtIndex);

        var lblName = CreateLabel("ParameterName:", 20, 134);
        _txtName = new TextBox { Location = new Point(140, 130), Width = 315, Text = "New Parameter" };
        UiPalette.StyleInput(_txtName);

        var lblObjType = CreateLabel("ObjectType:", 20, 172);
        _cboObjectType = new ComboBox { Location = new Point(140, 168), Width = 190, DropDownStyle = ComboBoxStyle.DropDownList };
        UiPalette.StyleInput(_cboObjectType);
        _cboObjectType.Items.AddRange([OdObjectType.Var, OdObjectType.Array, OdObjectType.Record, OdObjectType.Domain]);
        _cboObjectType.SelectedItem = OdObjectType.Var;

        var lblDataType = CreateLabel("DataType:", 20, 210);
        _cboDataType = new ComboBox { Location = new Point(140, 206), Width = 260, DropDownStyle = ComboBoxStyle.DropDownList };
        UiPalette.StyleInput(_cboDataType);
        foreach (OdDataType dt in Enum.GetValues<OdDataType>())
        {
            if (dt == OdDataType.Unknown) continue;
            _cboDataType.Items.Add(new DataTypeOption(dt, CiA301Helper.GetDataTypeDisplayName(dt)));
        }
        _cboDataType.SelectedItem = _cboDataType.Items.Cast<DataTypeOption>().FirstOrDefault(x => x.DataType == OdDataType.Unsigned32);

        var lblAccess = CreateLabel("AccessType:", 20, 248);
        _cboAccess = new ComboBox { Location = new Point(140, 244), Width = 140, DropDownStyle = ComboBoxStyle.DropDownList };
        UiPalette.StyleInput(_cboAccess);
        _cboAccess.Items.AddRange(["ro", "rw", "wo", "const", "rwr", "rww"]);
        _cboAccess.SelectedItem = "rw";

        _lblError = new Label
        {
            Location = new Point(20, 282),
            Size = new Size(435, 22),
            ForeColor = UiPalette.AccentRed,
            Font = UiPalette.FontUiRegular
        };

        _btnOk = new Button { Text = "Create Object", Size = new Size(120, 32), Location = new Point(225, 312) };
        UiPalette.StylePrimaryButton(_btnOk);
        _btnCancel = new Button { Text = "Cancel", Size = new Size(100, 32), Location = new Point(355, 312), DialogResult = DialogResult.Cancel };
        UiPalette.StyleSecondaryButton(_btnCancel);

        Controls.AddRange(
        [
            _rbCustom, _rbTemplate,
            lblTpl, _cboTemplates,
            lblIdx, _txtIndex,
            lblName, _txtName,
            lblObjType, _cboObjectType,
            lblDataType, _cboDataType,
            lblAccess, _cboAccess,
            _lblError, _btnOk, _btnCancel
        ]);

        AcceptButton = _btnOk;
        CancelButton = _btnCancel;

        _rbCustom.CheckedChanged += (_, _) => UpdateModeControls();
        _rbTemplate.CheckedChanged += (_, _) => UpdateModeControls();
        _cboObjectType.SelectedIndexChanged += (_, _) => UpdateModeControls();
        _btnOk.Click += OnConfirmClick;

        UpdateModeControls();
    }

    private string SuggestNextManufacturerIndex()
    {
        for (ushort idx = 0x2000; idx <= 0x5FFF; idx++)
        {
            if (!_existingIndices.Contains(idx)) return $"0x{idx:X4}";
        }
        return "0x2000";
    }

    private Label CreateLabel(string text, int x, int y) => new()
    {
        Text = text,
        Location = new Point(x, y),
        AutoSize = true,
        ForeColor = UiPalette.TextSecondary
    };

    private void UpdateModeControls()
    {
        bool custom = _rbCustom.Checked;
        _cboTemplates.Enabled = !custom;
        _txtIndex.Enabled = custom;
        _txtName.Enabled = custom;
        _cboObjectType.Enabled = custom;

        bool isVarOrDomain = _cboObjectType.SelectedItem is OdObjectType.Var or OdObjectType.Domain;
        _cboDataType.Enabled = custom && isVarOrDomain;
        _cboAccess.Enabled = custom && isVarOrDomain;
        _lblError.Text = string.Empty;
    }

    private void OnConfirmClick(object? sender, EventArgs e)
    {
        if (_rbTemplate.Checked)
        {
            if (_cboTemplates.SelectedItem is not TemplateOption opt)
            {
                _lblError.Text = "請選擇一個標準範本。";
                return;
            }
            if (_existingIndices.Contains(opt.Template.Index))
            {
                _lblError.Text = $"物件 0x{opt.Template.Index:X4} 已存在於 Object Dictionary 中。";
                return;
            }
            CreatedObject = opt.Template.Factory();
            DialogResult = DialogResult.OK;
            Close();
            return;
        }

        string rawIdx = _txtIndex.Text.Trim();
        if (rawIdx.StartsWith("0x", StringComparison.OrdinalIgnoreCase)) rawIdx = rawIdx[2..];
        if (!ushort.TryParse(rawIdx, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out ushort index))
        {
            _lblError.Text = "Index 格式錯誤，請輸入 4 位十六進位數（例如 0x2000）。";
            return;
        }

        if (_existingIndices.Contains(index))
        {
            _lblError.Text = $"物件 0x{index:X4} 已存在。";
            return;
        }

        string name = _txtName.Text.Trim();
        if (string.IsNullOrEmpty(name))
        {
            _lblError.Text = "ParameterName 不可為空。";
            return;
        }

        var objType = _cboObjectType.SelectedItem is OdObjectType ot ? ot : OdObjectType.Var;
        var dt = (_cboDataType.SelectedItem as DataTypeOption)?.DataType ?? OdDataType.Unsigned32;
        string accessStr = _cboAccess.SelectedItem?.ToString() ?? "rw";
        var access = CiA301Helper.ParseAccessType(accessStr);

        var obj = new OdObject
        {
            Index = index,
            ParameterName = name,
            ObjectType = objType
        };

        if (objType is OdObjectType.Array or OdObjectType.Record)
        {
            obj.SubNumber = 2;
            obj.SubObjects[0] = new OdSubObject
            {
                SubIndex = 0,
                ParameterName = "Number of Entries",
                ObjectType = OdObjectType.Var,
                DataType = OdDataType.Unsigned8,
                RawDataTypeCode = (ushort)OdDataType.Unsigned8,
                AccessType = OdAccessType.Ro,
                RawAccessType = "ro",
                DefaultValue = "1"
            };
            obj.SubObjects[1] = new OdSubObject
            {
                SubIndex = 1,
                ParameterName = "Entry 1",
                ObjectType = OdObjectType.Var,
                DataType = OdDataType.Unsigned32,
                RawDataTypeCode = (ushort)OdDataType.Unsigned32,
                AccessType = OdAccessType.Rw,
                RawAccessType = "rw",
                DefaultValue = "0"
            };
        }
        else
        {
            obj.DataType = objType == OdObjectType.Domain ? OdDataType.Domain : dt;
            obj.RawDataTypeCode = (ushort)obj.DataType;
            obj.AccessType = access;
            obj.RawAccessType = accessStr;
            obj.DefaultValue = obj.DataType is OdDataType.VisibleString or OdDataType.UnicodeString or OdDataType.Domain ? string.Empty : "0";
        }

        CreatedObject = obj;
        DialogResult = DialogResult.OK;
        Close();
    }

    private sealed record TemplateOption(EdsTemplateFactory.StandardObjectTemplate Template, string Display)
    {
        public override string ToString() => Display;
    }

    private sealed record DataTypeOption(OdDataType DataType, string Display)
    {
        public override string ToString() => Display;
    }
}
