using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
using CiA.EdsEditor.Core.Models;
using CiA.EdsEditor.WinForms.Dialogs;
using CiA.EdsEditor.WinForms.Theme;

namespace CiA.EdsEditor.WinForms.Controls;

/// <summary>
/// Object Dictionary 三欄編輯視圖（左側分類樹 + 中央篩選表格 + 右側完整屬性檢視編輯器）
/// </summary>
public sealed class ObjectDictionaryView : UserControl
{
    private readonly TextBox _txtSearch;
    private readonly ComboBox _cboArea;
    private readonly Button _btnAddObj;
    private readonly Button _btnAddSub;
    private readonly Button _btnDelete;

    private readonly TreeView _tree;
    private readonly DataGridView _grid;

    // 右側屬性欄
    private readonly Label _lblPropTitle;
    private readonly TextBox _txtPropName;
    private readonly ComboBox _cboPropObjType;
    private readonly ComboBox _cboPropDataType;
    private readonly ComboBox _cboPropAccess;
    private readonly TextBox _txtPropDefault;
    private readonly TextBox _txtPropParamVal;
    private readonly TextBox _txtPropLow;
    private readonly TextBox _txtPropHigh;
    private readonly TextBox _txtPropFlags;
    private readonly TextBox _txtPropDenotation;
    private readonly CheckBox _chkPropPdoMap;
    private readonly TextBox _txtPropMeta;
    private readonly Button _btnApplyProp;

    private EdsDocument? _document;
    private ushort? _selectedIndex;
    private byte? _selectedSubIndex;
    private bool _isBinding;

    public event EventHandler? DocumentModified;
    public event EventHandler<string>? StatusReported;

    public ObjectDictionaryView()
    {
        Size = new Size(1120, 680);
        Dock = DockStyle.Fill;
        BackColor = UiPalette.PageBack;
        DoubleBuffered = true;

        var topBar = new Panel
        {
            Size = new Size(1120, 46),
            Dock = DockStyle.Top,
            Height = 46,
            BackColor = UiPalette.CardBack,
            Padding = new Padding(12, 8, 12, 8)
        };

        var lblSearch = new Label { Text = "Search:", Location = new Point(12, 14), AutoSize = true, ForeColor = UiPalette.TextSecondary };
        _txtSearch = new TextBox { Location = new Point(66, 10), Width = 200 };
        UiPalette.StyleInput(_txtSearch);

        var lblArea = new Label { Text = "Area:", Location = new Point(280, 14), AutoSize = true, ForeColor = UiPalette.TextSecondary };
        _cboArea = new ComboBox { Location = new Point(320, 10), Width = 210, DropDownStyle = ComboBoxStyle.DropDownList };
        UiPalette.StyleInput(_cboArea);
        _cboArea.Items.AddRange(
        [
            new AreaFilterItem("ALL", "All Objects"),
            new AreaFilterItem("MANDATORY", "Mandatory (1000/1001/1018)"),
            new AreaFilterItem("COMM", "Communication (1000-1FFF)"),
            new AreaFilterItem("MFG", "Manufacturer (2000-5FFF)"),
            new AreaFilterItem("PROFILE", "Device Profile (6000-9FFF)"),
            new AreaFilterItem("OTHER", "Other / Data Types")
        ]);
        _cboArea.SelectedIndex = 0;

        _btnAddObj = new Button { Text = "+ Add Object", Size = new Size(105, 28), Anchor = AnchorStyles.Top | AnchorStyles.Right, Location = new Point(topBar.Width - 335, 9) };
        UiPalette.StylePrimaryButton(_btnAddObj);

        _btnAddSub = new Button { Text = "+ Add SubIndex", Size = new Size(118, 28), Anchor = AnchorStyles.Top | AnchorStyles.Right, Location = new Point(topBar.Width - 222, 9) };
        UiPalette.StyleSecondaryButton(_btnAddSub);

        _btnDelete = new Button { Text = "Delete", Size = new Size(86, 28), Anchor = AnchorStyles.Top | AnchorStyles.Right, Location = new Point(topBar.Width - 96, 9) };
        UiPalette.StyleDangerButton(_btnDelete);

        topBar.Controls.AddRange([lblSearch, _txtSearch, lblArea, _cboArea, _btnAddObj, _btnAddSub, _btnDelete]);

        // 主三欄配置（採用 Panel + Splitter 取代 SplitContainer，徹底杜絕 WinForms SplitContainer RepaintSplitterRect GDI+ 異常）
        var leftPanel = new Panel
        {
            Dock = DockStyle.Left,
            Width = 255,
            Padding = new Padding(10, 10, 0, 10),
            BackColor = UiPalette.PageBack
        };
        _tree = new TreeView { Dock = DockStyle.Fill };
        UiPalette.StyleTreeView(_tree);
        leftPanel.Controls.Add(_tree);

        var splitterLeft = new Splitter
        {
            Dock = DockStyle.Left,
            Width = 5,
            MinSize = 160,
            BackColor = UiPalette.PageBack
        };

        var rightPanel = new Panel
        {
            Dock = DockStyle.Right,
            Width = 335,
            Padding = new Padding(0, 10, 10, 10),
            BackColor = UiPalette.PageBack
        };

        var splitterRight = new Splitter
        {
            Dock = DockStyle.Right,
            Width = 5,
            MinSize = 240,
            BackColor = UiPalette.PageBack
        };

        var centerPanel = new Panel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(0, 10, 0, 10),
            BackColor = UiPalette.PageBack
        };

        _grid = new DataGridView
        {
            Dock = DockStyle.Fill,
            ReadOnly = true,
            MultiSelect = false,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill
        };
        UiPalette.StyleGrid(_grid);
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Index", HeaderText = "Index", FillWeight = 11 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Sub", HeaderText = "Sub", FillWeight = 7 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Name", HeaderText = "ParameterName", FillWeight = 29 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "ObjType", HeaderText = "ObjType", FillWeight = 10 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "DataType", HeaderText = "DataType", FillWeight = 17 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Access", HeaderText = "Access", FillWeight = 8 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Default", HeaderText = "DefaultValue", FillWeight = 12 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "PdoMap", HeaderText = "PDO", FillWeight = 6 });
        centerPanel.Controls.Add(_grid);

        // 右側屬性面板
        var propCard = new Panel
        {
            Size = new Size(325, 620),
            Dock = DockStyle.Fill,
            BackColor = UiPalette.CardBack,
            AutoScroll = true,
            Padding = new Padding(12)
        };
        rightPanel.Controls.Add(propCard);

        _lblPropTitle = new Label
        {
            Text = "Select an entry",
            Location = new Point(12, 10),
            Size = new Size(300, 24),
            Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
            Font = UiPalette.FontCardTitle,
            ForeColor = UiPalette.AccentBlue
        };
        propCard.Controls.Add(_lblPropTitle);

        int py = 42;
        _txtPropName = AddPropTextBox(propCard, "ParameterName", ref py);

        _cboPropObjType = AddPropCombo(propCard, "ObjectType", ref py);
        _cboPropObjType.Items.AddRange([OdObjectType.Var, OdObjectType.Array, OdObjectType.Record, OdObjectType.Domain, OdObjectType.Null, OdObjectType.DefType, OdObjectType.DefStruct]);

        _cboPropDataType = AddPropCombo(propCard, "DataType", ref py);
        foreach (OdDataType dt in Enum.GetValues<OdDataType>())
        {
            _cboPropDataType.Items.Add(new DataTypeChoice(dt, CiA301Helper.GetDataTypeDisplayName(dt)));
        }

        _cboPropAccess = AddPropCombo(propCard, "AccessType", ref py);
        _cboPropAccess.Items.AddRange(["ro", "rw", "wo", "const", "rwr", "rww"]);

        _txtPropDefault = AddPropTextBox(propCard, "DefaultValue", ref py);
        _txtPropParamVal = AddPropTextBox(propCard, "ParameterValue (DCF)", ref py);
        _txtPropLow = AddPropTextBox(propCard, "LowLimit", ref py);
        _txtPropHigh = AddPropTextBox(propCard, "HighLimit", ref py);
        _txtPropFlags = AddPropTextBox(propCard, "ObjFlags (Hex)", ref py);
        _txtPropDenotation = AddPropTextBox(propCard, "Denotation", ref py);

        _chkPropPdoMap = new CheckBox
        {
            Text = "PDOMapping (Allow mapping to PDO)",
            Location = new Point(12, py + 4),
            AutoSize = true,
            ForeColor = UiPalette.TextPrimary
        };
        propCard.Controls.Add(_chkPropPdoMap);
        py += 30;

        _btnApplyProp = new Button
        {
            Text = "Apply Changes",
            Location = new Point(12, py),
            Size = new Size(140, 30)
        };
        UiPalette.StylePrimaryButton(_btnApplyProp);
        propCard.Controls.Add(_btnApplyProp);
        py += 40;

        var lblMeta = new Label { Text = "Preserved Comments / Extra Keys:", Location = new Point(12, py), AutoSize = true, ForeColor = UiPalette.TextMuted };
        propCard.Controls.Add(lblMeta);
        py += 20;

        _txtPropMeta = new TextBox
        {
            Location = new Point(12, py),
            Size = new Size(propCard.ClientSize.Width - 26, 95),
            Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
            Multiline = true,
            ReadOnly = true,
            ScrollBars = ScrollBars.Vertical
        };
        UiPalette.StyleInput(_txtPropMeta);
        _txtPropMeta.Font = UiPalette.FontMono;
        _txtPropMeta.ForeColor = UiPalette.TextMuted;
        propCard.Controls.Add(_txtPropMeta);

        Controls.Add(centerPanel);
        Controls.Add(splitterLeft);
        Controls.Add(leftPanel);
        Controls.Add(splitterRight);
        Controls.Add(rightPanel);
        Controls.Add(topBar);

        // 事件繫結
        _txtSearch.TextChanged += (_, _) => RebuildGridAndTree();
        _cboArea.SelectedIndexChanged += (_, _) => RebuildGridAndTree();
        _tree.AfterSelect += OnTreeAfterSelect;
        _grid.SelectionChanged += OnGridSelectionChanged;
        _btnAddObj.Click += OnAddObjectClick;
        _btnAddSub.Click += OnAddSubObjectClick;
        _btnDelete.Click += OnDeleteClick;
        _btnApplyProp.Click += (_, _) => ApplyPropertyEdits();
    }

    public void LoadDocument(EdsDocument doc)
    {
        if (InvokeRequired)
        {
            BeginInvoke(() => LoadDocument(doc));
            return;
        }

        _document = doc;
        _selectedIndex = null;
        _selectedSubIndex = null;
        RebuildGridAndTree();
    }

    public void SetAreaFilter(string areaKey)
    {
        if (InvokeRequired)
        {
            BeginInvoke(() => SetAreaFilter(areaKey));
            return;
        }

        for (int i = 0; i < _cboArea.Items.Count; i++)
        {
            if (_cboArea.Items[i] is AreaFilterItem item &&
                item.Key.Equals(areaKey, StringComparison.OrdinalIgnoreCase))
            {
                _cboArea.SelectedIndex = i;
                break;
            }
        }
    }

    public void SelectEntry(ushort index, byte? subIndex)
    {
        if (InvokeRequired)
        {
            BeginInvoke(() => SelectEntry(index, subIndex));
            return;
        }

        SetAreaFilter("ALL");
        _txtSearch.Text = string.Empty;

        _selectedIndex = index;
        _selectedSubIndex = subIndex;

        foreach (DataGridViewRow row in _grid.Rows)
        {
            if (row.Tag is EntryRef er && er.Index == index &&
                (!subIndex.HasValue || er.SubIndex == subIndex))
            {
                row.Selected = true;
                _grid.CurrentCell = row.Cells[0];
                _grid.FirstDisplayedScrollingRowIndex = Math.Max(0, row.Index - 2);
                BindPropertyPanel(er);
                break;
            }
        }
    }

    private void RebuildGridAndTree()
    {
        if (_document == null) return;

        string keyword = _txtSearch.Text.Trim();
        string areaKey = (_cboArea.SelectedItem as AreaFilterItem)?.Key ?? "ALL";

        var filteredObjs = _document.Objects.Values
            .Where(o => MatchesArea(o.Index, areaKey) && MatchesKeyword(o, keyword))
            .ToList();

        // 1. 重建 TreeView
        _tree.BeginUpdate();
        _tree.Nodes.Clear();

        var groups = new Dictionary<string, TreeNode>(StringComparer.Ordinal);
        foreach (var obj in filteredObjs)
        {
            string area = CiA301Helper.GetAreaName(obj.Index);
            if (!groups.TryGetValue(area, out var groupNode))
            {
                groupNode = new TreeNode(area);
                groups[area] = groupNode;
                _tree.Nodes.Add(groupNode);
            }

            var objNode = new TreeNode($"0x{obj.Index:X4}  {obj.ParameterName}")
            {
                Tag = new EntryRef(obj.Index, null)
            };
            foreach (var sub in obj.SubObjects.Values)
            {
                objNode.Nodes.Add(new TreeNode($"sub{sub.SubIndex:X2}  {sub.ParameterName}")
                {
                    Tag = new EntryRef(obj.Index, sub.SubIndex)
                });
            }
            groupNode.Nodes.Add(objNode);
        }
        if (filteredObjs.Count <= 80) _tree.ExpandAll();
        else foreach (TreeNode n in _tree.Nodes) n.Expand();
        _tree.EndUpdate();

        // 2. 重建 DataGridView
        _grid.SuspendLayout();
        _grid.Rows.Clear();

        foreach (var obj in filteredObjs)
        {
            int mainRow = _grid.Rows.Add(
                $"0x{obj.Index:X4}",
                obj.SubObjects.Count > 0 ? $"[{obj.SubObjects.Count}]" : "00",
                obj.ParameterName,
                obj.ObjectType.ToString().ToUpperInvariant(),
                obj.IsComplex ? "-" : CiA301Helper.GetDataTypeDisplayName(obj.DataType),
                obj.IsComplex ? "-" : CiA301Helper.ToEdsString(obj.AccessType, obj.RawAccessType),
                obj.IsComplex ? string.Empty : obj.DefaultValue,
                obj.IsComplex ? string.Empty : (obj.PdoMapping ? "Yes" : "No"));
            _grid.Rows[mainRow].Tag = new EntryRef(obj.Index, null);
            if (obj.IsComplex)
            {
                _grid.Rows[mainRow].DefaultCellStyle.Font = UiPalette.FontUiBold;
                _grid.Rows[mainRow].DefaultCellStyle.ForeColor = UiPalette.AccentBlue;
            }

            foreach (var sub in obj.SubObjects.Values)
            {
                int subRow = _grid.Rows.Add(
                    $"  0x{obj.Index:X4}",
                    $"{sub.SubIndex:X2}",
                    $"    └ {sub.ParameterName}",
                    sub.ObjectType.ToString().ToUpperInvariant(),
                    CiA301Helper.GetDataTypeDisplayName(sub.DataType),
                    CiA301Helper.ToEdsString(sub.AccessType, sub.RawAccessType),
                    sub.DefaultValue,
                    sub.PdoMapping ? "Yes" : "No");
                _grid.Rows[subRow].Tag = new EntryRef(obj.Index, sub.SubIndex);
            }
        }
        _grid.ResumeLayout();

        if (_selectedIndex.HasValue)
        {
            var match = _grid.Rows.Cast<DataGridViewRow>()
                .FirstOrDefault(r => r.Tag is EntryRef er && er.Index == _selectedIndex && er.SubIndex == _selectedSubIndex);
            if (match != null)
            {
                match.Selected = true;
                BindPropertyPanel((EntryRef)match.Tag!);
                return;
            }
        }

        if (_grid.Rows.Count > 0 && _grid.Rows[0].Tag is EntryRef first)
        {
            _grid.Rows[0].Selected = true;
            BindPropertyPanel(first);
        }
        else
        {
            ClearPropertyPanel();
        }
    }

    private void OnTreeAfterSelect(object? sender, TreeViewEventArgs e)
    {
        if (e.Node?.Tag is not EntryRef target) return;
        foreach (DataGridViewRow row in _grid.Rows)
        {
            if (row.Tag is EntryRef er && er.Index == target.Index && er.SubIndex == target.SubIndex)
            {
                row.Selected = true;
                _grid.CurrentCell = row.Cells[0];
                _grid.FirstDisplayedScrollingRowIndex = Math.Max(0, row.Index - 2);
                break;
            }
        }
    }

    private void OnGridSelectionChanged(object? sender, EventArgs e)
    {
        if (_grid.SelectedRows.Count == 0) return;
        if (_grid.SelectedRows[0].Tag is EntryRef er)
        {
            _selectedIndex = er.Index;
            _selectedSubIndex = er.SubIndex;
            BindPropertyPanel(er);
        }
    }

    private void BindPropertyPanel(EntryRef er)
    {
        if (_document == null || !_document.Objects.TryGetValue(er.Index, out var obj))
        {
            ClearPropertyPanel();
            return;
        }

        _isBinding = true;
        try
        {
            if (er.SubIndex.HasValue && obj.SubObjects.TryGetValue(er.SubIndex.Value, out var sub))
            {
                _lblPropTitle.Text = $"0x{obj.Index:X4}:{sub.SubIndex:X2} (SubObject)";
                _txtPropName.Text = sub.ParameterName;
                _cboPropObjType.SelectedItem = sub.ObjectType;
                _cboPropObjType.Enabled = true;
                SelectDataTypeChoice(sub.DataType);
                _cboPropDataType.Enabled = true;
                _cboPropAccess.Text = CiA301Helper.ToEdsString(sub.AccessType, sub.RawAccessType);
                _cboPropAccess.Enabled = true;
                _txtPropDefault.Text = sub.DefaultValue;
                _txtPropDefault.Enabled = true;
                _txtPropParamVal.Text = sub.ParameterValue;
                _txtPropParamVal.Enabled = true;
                _txtPropLow.Text = sub.LowLimit;
                _txtPropLow.Enabled = true;
                _txtPropHigh.Text = sub.HighLimit;
                _txtPropHigh.Enabled = true;
                _txtPropFlags.Text = sub.ObjFlags.HasValue ? $"0x{sub.ObjFlags.Value:X}" : string.Empty;
                _txtPropDenotation.Text = sub.Denotation;
                _txtPropDenotation.Enabled = true;
                _chkPropPdoMap.Checked = sub.PdoMapping;
                _chkPropPdoMap.Enabled = true;
                _txtPropMeta.Text = FormatMeta(sub.CommentLines, sub.ExtraKeys);
                _btnAddSub.Enabled = true;
            }
            else
            {
                bool complex = obj.IsComplex;
                _lblPropTitle.Text = $"0x{obj.Index:X4} ({obj.ObjectType})";
                _txtPropName.Text = obj.ParameterName;
                _cboPropObjType.SelectedItem = obj.ObjectType;
                _cboPropObjType.Enabled = true;
                SelectDataTypeChoice(obj.DataType);
                _cboPropDataType.Enabled = !complex;
                _cboPropAccess.Text = CiA301Helper.ToEdsString(obj.AccessType, obj.RawAccessType);
                _cboPropAccess.Enabled = !complex;
                _txtPropDefault.Text = obj.DefaultValue;
                _txtPropDefault.Enabled = !complex;
                _txtPropParamVal.Text = obj.ParameterValue;
                _txtPropParamVal.Enabled = !complex;
                _txtPropLow.Text = obj.LowLimit;
                _txtPropLow.Enabled = !complex;
                _txtPropHigh.Text = obj.HighLimit;
                _txtPropHigh.Enabled = !complex;
                _txtPropFlags.Text = obj.ObjFlags.HasValue ? $"0x{obj.ObjFlags.Value:X}" : string.Empty;
                _txtPropDenotation.Text = obj.Denotation;
                _txtPropDenotation.Enabled = !complex;
                _chkPropPdoMap.Checked = obj.PdoMapping;
                _chkPropPdoMap.Enabled = !complex;
                _txtPropMeta.Text = FormatMeta(obj.CommentLines, obj.ExtraKeys);
                _btnAddSub.Enabled = complex;
            }
            _btnApplyProp.Enabled = true;
            _btnDelete.Enabled = true;
        }
        finally
        {
            _isBinding = false;
        }
    }

    private void ClearPropertyPanel()
    {
        _isBinding = true;
        try
        {
            _lblPropTitle.Text = "No entry selected";
            _txtPropName.Text = string.Empty;
            _txtPropDefault.Text = string.Empty;
            _txtPropParamVal.Text = string.Empty;
            _txtPropLow.Text = string.Empty;
            _txtPropHigh.Text = string.Empty;
            _txtPropFlags.Text = string.Empty;
            _txtPropDenotation.Text = string.Empty;
            _txtPropMeta.Text = string.Empty;
            _chkPropPdoMap.Checked = false;
            _btnApplyProp.Enabled = false;
            _btnAddSub.Enabled = false;
            _btnDelete.Enabled = false;
        }
        finally
        {
            _isBinding = false;
        }
    }

    private void ApplyPropertyEdits()
    {
        if (_isBinding || _document == null || !_selectedIndex.HasValue) return;
        if (!_document.Objects.TryGetValue(_selectedIndex.Value, out var obj)) return;

        var dt = (_cboPropDataType.SelectedItem as DataTypeChoice)?.DataType ?? OdDataType.Unknown;
        string accessRaw = _cboPropAccess.Text.Trim();
        var access = CiA301Helper.ParseAccessType(accessRaw);
        uint? flags = ParseNullableHex(_txtPropFlags.Text);

        if (_selectedSubIndex.HasValue && obj.SubObjects.TryGetValue(_selectedSubIndex.Value, out var sub))
        {
            sub.ParameterName = _txtPropName.Text.Trim();
            if (_cboPropObjType.SelectedItem is OdObjectType subOt) sub.ObjectType = subOt;
            sub.DataType = dt;
            sub.RawDataTypeCode = (ushort)dt;
            sub.AccessType = access;
            sub.RawAccessType = access == OdAccessType.Unknown ? accessRaw : CiA301Helper.ToEdsString(access);
            sub.DefaultValue = _txtPropDefault.Text.Trim();
            sub.ParameterValue = _txtPropParamVal.Text.Trim();
            sub.LowLimit = _txtPropLow.Text.Trim();
            sub.HighLimit = _txtPropHigh.Text.Trim();
            sub.ObjFlags = flags;
            sub.Denotation = _txtPropDenotation.Text.Trim();
            sub.PdoMapping = _chkPropPdoMap.Checked;
        }
        else
        {
            obj.ParameterName = _txtPropName.Text.Trim();
            if (_cboPropObjType.SelectedItem is OdObjectType ot) obj.ObjectType = ot;
            obj.ObjFlags = flags;
            if (!obj.IsComplex)
            {
                obj.DataType = dt;
                obj.RawDataTypeCode = (ushort)dt;
                obj.AccessType = access;
                obj.RawAccessType = access == OdAccessType.Unknown ? accessRaw : CiA301Helper.ToEdsString(access);
                obj.DefaultValue = _txtPropDefault.Text.Trim();
                obj.ParameterValue = _txtPropParamVal.Text.Trim();
                obj.LowLimit = _txtPropLow.Text.Trim();
                obj.HighLimit = _txtPropHigh.Text.Trim();
                obj.Denotation = _txtPropDenotation.Text.Trim();
                obj.PdoMapping = _chkPropPdoMap.Checked;
            }
        }

        StatusReported?.Invoke(this, $"Updated {_lblPropTitle.Text}.");
        DocumentModified?.Invoke(this, EventArgs.Empty);
        RebuildGridAndTree();
    }

    private void OnAddObjectClick(object? sender, EventArgs e)
    {
        if (_document == null) return;
        var existing = new HashSet<ushort>(_document.Objects.Keys);
        using var dlg = new AddObjectDialog(existing);
        if (dlg.ShowDialog(this) != DialogResult.OK || dlg.CreatedObject == null) return;

        var obj = dlg.CreatedObject;
        _document.Objects[obj.Index] = obj;
        _selectedIndex = obj.Index;
        _selectedSubIndex = null;

        DocumentModified?.Invoke(this, EventArgs.Empty);
        RebuildGridAndTree();
        StatusReported?.Invoke(this, $"Added object 0x{obj.Index:X4} ({obj.ParameterName}).");
    }

    private void OnAddSubObjectClick(object? sender, EventArgs e)
    {
        if (_document == null || !_selectedIndex.HasValue) return;
        if (!_document.Objects.TryGetValue(_selectedIndex.Value, out var parent)) return;

        using var dlg = new AddSubObjectDialog(parent);
        if (dlg.ShowDialog(this) != DialogResult.OK || dlg.CreatedSubObject == null) return;

        var sub = dlg.CreatedSubObject;
        parent.SubObjects[sub.SubIndex] = sub;
        parent.SubNumber = parent.SubObjects.Count;
        _selectedIndex = parent.Index;
        _selectedSubIndex = sub.SubIndex;

        DocumentModified?.Invoke(this, EventArgs.Empty);
        RebuildGridAndTree();
        StatusReported?.Invoke(this, $"Added 0x{parent.Index:X4}:{sub.SubIndex:X2}.");
    }

    private void OnDeleteClick(object? sender, EventArgs e)
    {
        if (_document == null || !_selectedIndex.HasValue) return;
        if (!_document.Objects.TryGetValue(_selectedIndex.Value, out var obj)) return;

        if (_selectedSubIndex.HasValue)
        {
            byte subIdx = _selectedSubIndex.Value;
            if (MessageBox.Show($"確定要刪除 0x{obj.Index:X4}:{subIdx:X2} 嗎？", "Confirm Delete", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                return;
            obj.SubObjects.Remove(subIdx);
            obj.SubNumber = obj.SubObjects.Count;
            _selectedSubIndex = null;
        }
        else
        {
            if (MessageBox.Show($"確定要刪除整個物件 0x{obj.Index:X4} ({obj.ParameterName}) 嗎？", "Confirm Delete", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
                return;
            _document.Objects.Remove(obj.Index);
            _selectedIndex = null;
        }

        DocumentModified?.Invoke(this, EventArgs.Empty);
        RebuildGridAndTree();
    }

    private void SelectDataTypeChoice(OdDataType dt)
    {
        for (int i = 0; i < _cboPropDataType.Items.Count; i++)
        {
            if (_cboPropDataType.Items[i] is DataTypeChoice c && c.DataType == dt)
            {
                _cboPropDataType.SelectedIndex = i;
                return;
            }
        }
        if (_cboPropDataType.Items.Count > 0) _cboPropDataType.SelectedIndex = 0;
    }

    private static bool MatchesArea(ushort index, string areaKey) => areaKey switch
    {
        "MANDATORY" => CiA301Helper.IsMandatoryObject(index),
        "COMM" => index is >= 0x1000 and <= 0x1FFF,
        "MFG" => index is >= 0x2000 and <= 0x5FFF,
        "PROFILE" => index is >= 0x6000 and <= 0x9FFF,
        "OTHER" => index < 0x1000 || index > 0x9FFF,
        _ => true
    };

    private static bool MatchesKeyword(OdObject obj, string keyword)
    {
        if (string.IsNullOrEmpty(keyword)) return true;
        if ($"0x{obj.Index:X4}".Contains(keyword, StringComparison.OrdinalIgnoreCase)) return true;
        if (obj.ParameterName.Contains(keyword, StringComparison.OrdinalIgnoreCase)) return true;
        return obj.SubObjects.Values.Any(s => s.ParameterName.Contains(keyword, StringComparison.OrdinalIgnoreCase));
    }

    private static uint? ParseNullableHex(string text)
    {
        string s = text.Trim();
        if (string.IsNullOrEmpty(s)) return null;
        if (s.StartsWith("0x", StringComparison.OrdinalIgnoreCase)) s = s[2..];
        return uint.TryParse(s, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out uint v) ? v : null;
    }

    private static string FormatMeta(List<string> comments, Dictionary<string, string> extras)
    {
        var lines = new List<string>(comments);
        foreach (var kv in extras) lines.Add($"{kv.Key}={kv.Value}");
        return lines.Count == 0 ? "(None)" : string.Join(Environment.NewLine, lines);
    }

    private TextBox AddPropTextBox(Panel parent, string label, ref int y)
    {
        var lbl = new Label { Text = label, Location = new Point(12, y), AutoSize = true, ForeColor = UiPalette.TextSecondary };
        y += 18;
        var tb = new TextBox
        {
            Location = new Point(12, y),
            Width = parent.ClientSize.Width - 26,
            Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right
        };
        UiPalette.StyleInput(tb);
        parent.Controls.AddRange([lbl, tb]);
        y += 28;
        return tb;
    }

    private ComboBox AddPropCombo(Panel parent, string label, ref int y)
    {
        var lbl = new Label { Text = label, Location = new Point(12, y), AutoSize = true, ForeColor = UiPalette.TextSecondary };
        y += 18;
        var cb = new ComboBox
        {
            Location = new Point(12, y),
            Width = parent.ClientSize.Width - 26,
            Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
            DropDownStyle = ComboBoxStyle.DropDownList
        };
        UiPalette.StyleInput(cb);
        parent.Controls.AddRange([lbl, cb]);
        y += 29;
        return cb;
    }

    private sealed record EntryRef(ushort Index, byte? SubIndex);
    private sealed record AreaFilterItem(string Key, string Display)
    {
        public override string ToString() => Display;
    }
    private sealed record DataTypeChoice(OdDataType DataType, string Display)
    {
        public override string ToString() => Display;
    }
}
