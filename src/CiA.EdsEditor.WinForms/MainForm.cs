using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using CiA.EdsEditor.Core.Models;
using CiA.EdsEditor.Core.Parsing;
using CiA.EdsEditor.Core.Services;
using CiA.EdsEditor.WinForms.Theme;

namespace CiA.EdsEditor.WinForms;

/// <summary>
/// CiA EDS Editor 主視窗控制器（Modern Flat Side-Menu + Drop-down SubMenu + Only-Form Host）
/// </summary>
public partial class MainForm : Form
{
    private const int SidebarExpandedWidth = 240;
    private const int SidebarCollapsedWidth = 56;

    private EdsDocument _document = null!;
    private bool _isDirty;
    private bool _sidebarCollapsed;
    private Button? _activeSubButton;
    private UserControl? _currentView;

    public MainForm()
    {
        InitializeComponent();
        DoubleBuffered = true;
        SetupTooltips();
        WireEvents();
        LoadDocument(EdsTemplateFactory.CreateMinimalCiA301Template(), isDirty: false, statusText: "Loaded standard CiA 301 template.");
        ShowSubMenu(_panelSubOd, _btnMenuOd);
        ActivateOdView("ALL", "Object Dictionary  ›  All Objects", _btnSubOdAll);
    }

    private void SetupTooltips()
    {
        _sidebarToolTip.SetToolTip(_btnMenuFile, "File Operations");
        _sidebarToolTip.SetToolTip(_btnMenuDevice, "Device & File Info");
        _sidebarToolTip.SetToolTip(_btnMenuOd, "Object Dictionary");
        _sidebarToolTip.SetToolTip(_btnMenuPdo, "PDO Mapping");
        _sidebarToolTip.SetToolTip(_btnMenuTools, "Compliance & Raw Preview");
        _sidebarToolTip.SetToolTip(_btnToggleSidebar, "Expand / Collapse Navigation");
    }

    private void WireEvents()
    {
        // 側邊欄摺疊與主選單手風琴展開
        _btnToggleSidebar.Click += (_, _) => ToggleSidebar();
        _btnMenuFile.Click += (_, _) => OnMainMenuClick(_panelSubFile, _btnMenuFile);
        _btnMenuDevice.Click += (_, _) => OnMainMenuClick(_panelSubDevice, _btnMenuDevice);
        _btnMenuOd.Click += (_, _) => OnMainMenuClick(_panelSubOd, _btnMenuOd);
        _btnMenuPdo.Click += (_, _) => OnMainMenuClick(_panelSubPdo, _btnMenuPdo);
        _btnMenuTools.Click += (_, _) => OnMainMenuClick(_panelSubTools, _btnMenuTools);

        // File 子選單
        _btnSubNew.Click += (_, _) => NewTemplateFile();
        _btnSubOpen.Click += (_, _) => OpenFileWithDialog();
        _btnSubSave.Click += (_, _) => SaveFile(saveAs: false, forceDcf: false);
        _btnSubSaveAs.Click += (_, _) => SaveFile(saveAs: true, forceDcf: false);
        _btnSubExportDcf.Click += (_, _) => SaveFile(saveAs: true, forceDcf: true);

        // Device & Info 子選單
        _btnSubDeviceInfo.Click += (_, _) => ActivateDeviceView("FileDevice", "Device & Info  ›  File & Device Info", _btnSubDeviceInfo);
        _btnSubCommissioning.Click += (_, _) => ActivateDeviceView("CommissioningDummy", "Device & Info  ›  Commissioning & Dummy", _btnSubCommissioning);
        _btnSubComments.Click += (_, _) => ActivateDeviceView("Comments", "Device & Info  ›  Comments", _btnSubComments);

        // Object Dictionary 子選單
        _btnSubOdAll.Click += (_, _) => ActivateOdView("ALL", "Object Dictionary  ›  All Objects", _btnSubOdAll);
        _btnSubOdComm.Click += (_, _) => ActivateOdView("COMM", "Object Dictionary  ›  Communication (1000-1FFF)", _btnSubOdComm);
        _btnSubOdMfg.Click += (_, _) => ActivateOdView("MFG", "Object Dictionary  ›  Manufacturer (2000-5FFF)", _btnSubOdMfg);
        _btnSubOdProfile.Click += (_, _) => ActivateOdView("PROFILE", "Object Dictionary  ›  Device Profile (6000-9FFF)", _btnSubOdProfile);

        // PDO Mapping 子選單
        _btnSubRpdo.Click += (_, _) => ActivatePdoView(PdoDirection.Rpdo, "PDO Mapping  ›  RPDO Channels (1400/1600)", _btnSubRpdo);
        _btnSubTpdo.Click += (_, _) => ActivatePdoView(PdoDirection.Tpdo, "PDO Mapping  ›  TPDO Channels (1800/1A00)", _btnSubTpdo);

        // Compliance & Raw 子選單
        _btnSubValidator.Click += (_, _) => ActivateValidatorView();
        _btnSubRawPreview.Click += (_, _) => ActivateRawPreviewView();

        // Header & Footer 快速操作
        _btnQuickSave.Click += (_, _) => SaveFile(saveAs: false, forceDcf: false);
        _btnQuickValidate.Click += (_, _) => RunValidation(switchToReport: true);
        _numSampleNodeId.ValueChanged += (_, _) =>
        {
            _pdoView.LoadDocument(_document, (byte)_numSampleNodeId.Value);
            RunValidation(switchToReport: false);
        };
        _lblErrorBadge.Click += (_, _) => ActivateValidatorView();
        _lblWarningBadge.Click += (_, _) => ActivateValidatorView();

        // 子視圖通知事件
        _deviceInfoView.DocumentModified += (_, _) => OnDocumentModified();
        _odView.DocumentModified += (_, _) => OnDocumentModified();
        _pdoView.DocumentModified += (_, _) => OnDocumentModified();

        _odView.StatusReported += (_, msg) => SetStatus(msg);
        _pdoView.StatusReported += (_, msg) => SetStatus(msg);
        _rawPreviewView.StatusReported += (_, msg) => SetStatus(msg);

        _validationView.RevalidateRequested += (_, _) => RunValidation(switchToReport: false);
        _validationView.NavigateRequested += OnValidationNavigateRequested;

        // 快捷鍵與拖放開檔
        KeyDown += OnMainFormKeyDown;
        DragEnter += (_, e) =>
        {
            if (e.Data?.GetDataPresent(DataFormats.FileDrop) == true) e.Effect = DragDropEffects.Copy;
        };
        DragDrop += OnMainFormDragDrop;
        FormClosing += OnMainFormClosing;
    }

    // === Modern Flat Side Menu 手風琴邏輯 (參考 RJ Code Advance JP5rgXO_5Sk) ===

    private void HideSubMenus()
    {
        _panelSubFile.Visible = false;
        _panelSubDevice.Visible = false;
        _panelSubOd.Visible = false;
        _panelSubPdo.Visible = false;
        _panelSubTools.Visible = false;
    }

    private void ShowSubMenu(Panel subMenu, Button ownerBtn)
    {
        if (_sidebarCollapsed) ToggleSidebar();

        if (!subMenu.Visible)
        {
            HideSubMenus();
            subMenu.Visible = true;
        }
        else
        {
            subMenu.Visible = false;
        }
        UpdateActiveStripForMain(ownerBtn);
    }

    private void OnMainMenuClick(Panel subMenu, Button ownerBtn)
    {
        if (_sidebarCollapsed)
        {
            ToggleSidebar();
            HideSubMenus();
            subMenu.Visible = true;
            UpdateActiveStripForMain(ownerBtn);
            return;
        }
        ShowSubMenu(subMenu, ownerBtn);
    }

    private void ToggleSidebar()
    {
        _sidebarCollapsed = !_sidebarCollapsed;
        if (_sidebarCollapsed)
        {
            HideSubMenus();
            _panelSideMenu.Width = SidebarCollapsedWidth;
            _lblBrandTitle.Visible = false;
            _lblBrandSub.Visible = false;
            _btnToggleSidebar.Location = new Point(11, 16);
            _activeStrip.Visible = false;

            SetCollapsedIconOnly(_btnMenuFile, "◈");
            SetCollapsedIconOnly(_btnMenuDevice, "⚙");
            SetCollapsedIconOnly(_btnMenuOd, "☷");
            SetCollapsedIconOnly(_btnMenuPdo, "⇄");
            SetCollapsedIconOnly(_btnMenuTools, "✓");
        }
        else
        {
            _panelSideMenu.Width = SidebarExpandedWidth;
            _lblBrandTitle.Visible = true;
            _lblBrandSub.Visible = true;
            _btnToggleSidebar.Location = new Point(196, 16);

            RestoreMainBtnText(_btnMenuFile);
            RestoreMainBtnText(_btnMenuDevice);
            RestoreMainBtnText(_btnMenuOd);
            RestoreMainBtnText(_btnMenuPdo);
            RestoreMainBtnText(_btnMenuTools);
        }
    }

    private static void SetCollapsedIconOnly(Button btn, string icon)
    {
        btn.Text = icon;
        btn.TextAlign = ContentAlignment.MiddleCenter;
        btn.Padding = new Padding(0);
    }

    private static void RestoreMainBtnText(Button btn)
    {
        btn.Text = btn.Tag?.ToString() ?? btn.Text;
        btn.TextAlign = ContentAlignment.MiddleLeft;
        btn.Padding = new Padding(14, 0, 10, 0);
    }

    private void HighlightSubButton(Button subBtn, Panel parentSubPanel)
    {
        if (_activeSubButton != null)
        {
            _activeSubButton.BackColor = UiPalette.SubMenuBack;
            _activeSubButton.ForeColor = UiPalette.TextSecondary;
            _activeSubButton.Font = UiPalette.FontNavSub;
        }

        _activeSubButton = subBtn;
        subBtn.BackColor = UiPalette.SidebarActive;
        subBtn.ForeColor = UiPalette.AccentBlue;
        subBtn.Font = UiPalette.FontUiBold;

        if (!_sidebarCollapsed && parentSubPanel.Visible)
        {
            int topY = parentSubPanel.Top + subBtn.Top;
            _activeStrip.Location = new Point(0, topY);
            _activeStrip.Height = subBtn.Height;
            _activeStrip.Visible = true;
            _activeStrip.BringToFront();
        }
    }

    private void UpdateActiveStripForMain(Button mainBtn)
    {
        if (_sidebarCollapsed) return;
        if (_activeSubButton != null && _activeSubButton.Parent is Panel p && p.Visible)
        {
            _activeStrip.Location = new Point(0, p.Top + _activeSubButton.Top);
            _activeStrip.Height = _activeSubButton.Height;
            _activeStrip.Visible = true;
        }
        else
        {
            _activeStrip.Location = new Point(0, mainBtn.Top);
            _activeStrip.Height = mainBtn.Height;
            _activeStrip.Visible = true;
        }
        _activeStrip.BringToFront();
    }

    // === Only-Form 視圖切換 ===

    private void ShowChildView(UserControl view, string breadcrumb)
    {
        if (_currentView != view)
        {
            foreach (Control c in _panelChildHost.Controls)
            {
                c.Visible = ReferenceEquals(c, view);
            }
            view.BringToFront();
            _currentView = view;
        }
        _lblBreadcrumb.Text = breadcrumb;
        _lblFileBadge.Left = _lblBreadcrumb.Right + 14;
    }

    private void ActivateDeviceView(string sectionKey, string breadcrumb, Button subBtn)
    {
        ShowChildView(_deviceInfoView, breadcrumb);
        _deviceInfoView.FocusSection(sectionKey);
        HighlightSubButton(subBtn, _panelSubDevice);
    }

    private void ActivateOdView(string areaKey, string breadcrumb, Button subBtn)
    {
        ShowChildView(_odView, breadcrumb);
        _odView.SetAreaFilter(areaKey);
        HighlightSubButton(subBtn, _panelSubOd);
    }

    private void ActivatePdoView(PdoDirection dir, string breadcrumb, Button subBtn)
    {
        ShowChildView(_pdoView, breadcrumb);
        _pdoView.FocusDirection(dir);
        HighlightSubButton(subBtn, _panelSubPdo);
    }

    private void ActivateValidatorView()
    {
        if (!_panelSubTools.Visible && !_sidebarCollapsed) ShowSubMenu(_panelSubTools, _btnMenuTools);
        RunValidation(switchToReport: false);
        ShowChildView(_validationView, "Compliance & Raw  ›  CiA 301/306 Validator");
        HighlightSubButton(_btnSubValidator, _panelSubTools);
    }

    private void ActivateRawPreviewView()
    {
        if (!_panelSubTools.Visible && !_sidebarCollapsed) ShowSubMenu(_panelSubTools, _btnMenuTools);
        _rawPreviewView.RefreshPreview();
        ShowChildView(_rawPreviewView, "Compliance & Raw  ›  Raw EDS / DCF Preview");
        HighlightSubButton(_btnSubRawPreview, _panelSubTools);
    }

    // === 文件生命週期與驗證同步 ===

    private void LoadDocument(EdsDocument doc, bool isDirty, string statusText)
    {
        _document = doc;
        _isDirty = isDirty;

        byte nodeId = doc.DeviceCommissioning.IsPresent && doc.DeviceCommissioning.NodeId is >= 1 and <= 127
            ? doc.DeviceCommissioning.NodeId
            : (byte)_numSampleNodeId.Value;
        _numSampleNodeId.Value = nodeId;

        _deviceInfoView.LoadDocument(_document);
        _odView.LoadDocument(_document);
        _pdoView.LoadDocument(_document, (byte)_numSampleNodeId.Value);
        _rawPreviewView.LoadDocument(_document);

        RunValidation(switchToReport: false);
        UpdateTitleAndCounters();
        SetStatus(statusText);
    }

    private void OnDocumentModified()
    {
        _isDirty = true;
        _pdoView.LoadDocument(_document, (byte)_numSampleNodeId.Value);
        if (_currentView == _rawPreviewView) _rawPreviewView.RefreshPreview();
        RunValidation(switchToReport: false);
        UpdateTitleAndCounters();
    }

    private void RunValidation(bool switchToReport)
    {
        var issues = CiAValidator.Validate(_document, (byte)_numSampleNodeId.Value);
        _validationView.LoadIssues(issues);

        int errors = issues.Count(i => i.Severity == ValidationSeverity.Error);
        int warnings = issues.Count(i => i.Severity == ValidationSeverity.Warning);

        _lblErrorBadge.Text = $"Errors: {errors}";
        _lblErrorBadge.ForeColor = errors > 0 ? UiPalette.AccentRed : UiPalette.AccentGreen;

        _lblWarningBadge.Text = $"Warnings: {warnings}";
        _lblWarningBadge.ForeColor = warnings > 0 ? UiPalette.AccentAmber : UiPalette.TextMuted;

        _btnSubValidator.Text = errors > 0 ? $"CiA 301/306 Validator ({errors})" : "CiA 301/306 Validator";

        if (switchToReport)
        {
            ActivateValidatorView();
            SetStatus($"Validation completed: {errors} error(s), {warnings} warning(s).");
        }
    }

    private void UpdateTitleAndCounters()
    {
        string fileName = !string.IsNullOrEmpty(_document.FilePath)
            ? Path.GetFileName(_document.FilePath)
            : _document.FileInfo.FileName;
        string dirtyMark = _isDirty ? " *" : string.Empty;
        string modeTag = _document.IsDcf ? "DCF" : "EDS";

        Text = $"{fileName}{dirtyMark} - CiA EDS Editor";
        _lblFileBadge.Text = $"[{modeTag}] {fileName}{dirtyMark}";
        _lblFileBadge.ForeColor = _isDirty ? UiPalette.AccentAmber : UiPalette.TextMuted;

        int rxCount = _document.Objects.Keys.Count(k => k is >= 0x1400 and <= 0x15FF);
        int txCount = _document.Objects.Keys.Count(k => k is >= 0x1800 and <= 0x19FF);
        _lblCounts.Text = $"Objects: {_document.Objects.Count} · RPDO: {rxCount} · TPDO: {txCount}";
    }

    private void SetStatus(string text)
    {
        if (InvokeRequired)
        {
            BeginInvoke(() => SetStatus(text));
            return;
        }
        _lblStatusMessage.Text = text;
    }

    private void OnValidationNavigateRequested(object? sender, ValidationIssue issue)
    {
        if (issue.Index.HasValue)
        {
            ushort idx = issue.Index.Value;
            if (idx is (>= 0x1400 and <= 0x1BFF))
            {
                ShowSubMenu(_panelSubPdo, _btnMenuPdo);
                PdoDirection dir = idx < 0x1800 ? PdoDirection.Rpdo : PdoDirection.Tpdo;
                ActivatePdoView(dir, "PDO Mapping", dir == PdoDirection.Rpdo ? _btnSubRpdo : _btnSubTpdo);
                _pdoView.SelectPdoChannel(idx);
                return;
            }

            ShowSubMenu(_panelSubOd, _btnMenuOd);
            ActivateOdView("ALL", "Object Dictionary  ›  All Objects", _btnSubOdAll);
            _odView.SelectEntry(idx, issue.SubIndex);
            return;
        }

        ShowSubMenu(_panelSubDevice, _btnMenuDevice);
        ActivateDeviceView("FileDevice", "Device & Info  ›  File & Device Info", _btnSubDeviceInfo);
    }

    // === 檔案作業 ===

    private bool ConfirmDiscardIfDirty()
    {
        if (!_isDirty) return true;
        var res = MessageBox.Show(
            "目前檔案尚有未儲存的變更，是否要先儲存？",
            "Unsaved Changes",
            MessageBoxButtons.YesNoCancel,
            MessageBoxIcon.Question);

        if (res == DialogResult.Cancel) return false;
        if (res == DialogResult.Yes) return SaveFile(saveAs: false, forceDcf: false);
        return true;
    }

    private void NewTemplateFile()
    {
        if (!ConfirmDiscardIfDirty()) return;
        LoadDocument(EdsTemplateFactory.CreateMinimalCiA301Template(), isDirty: false, statusText: "Created new standard CiA 301 EDS template.");
    }

    private void OpenFileWithDialog()
    {
        if (!ConfirmDiscardIfDirty()) return;
        using var ofd = new OpenFileDialog
        {
            Filter = "CANopen EDS/DCF (*.eds;*.dcf)|*.eds;*.dcf|All Files (*.*)|*.*",
            Title = "Open EDS / DCF File"
        };
        if (ofd.ShowDialog(this) != DialogResult.OK) return;
        OpenFilePath(ofd.FileName);
    }

    private void OpenFilePath(string path)
    {
        try
        {
            var doc = EdsParser.ParseFile(path);
            LoadDocument(doc, isDirty: false, statusText: $"Opened: {path}");
        }
        catch (Exception ex)
        {
            MessageBox.Show($"無法開啟檔案：\r\n{ex.Message}", "Open Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private bool SaveFile(bool saveAs, bool forceDcf)
    {
        string? targetPath = _document.FilePath;
        bool asDcf = forceDcf || _document.IsDcf;

        if (saveAs || string.IsNullOrEmpty(targetPath))
        {
            using var sfd = new SaveFileDialog
            {
                Filter = asDcf
                    ? "CANopen DCF (*.dcf)|*.dcf|CANopen EDS (*.eds)|*.eds"
                    : "CANopen EDS (*.eds)|*.eds|CANopen DCF (*.dcf)|*.dcf",
                FileName = Path.GetFileName(string.IsNullOrEmpty(targetPath) ? _document.FileInfo.FileName : targetPath),
                DefaultExt = asDcf ? "dcf" : "eds",
                Title = asDcf ? "Export DCF File" : "Save EDS File"
            };
            if (sfd.ShowDialog(this) != DialogResult.OK) return false;
            targetPath = sfd.FileName;
        }

        if (Path.GetExtension(targetPath).Equals(".dcf", StringComparison.OrdinalIgnoreCase))
        {
            asDcf = true;
            _document.DeviceCommissioning.IsPresent = true;
            _document.IsDcf = true;
        }
        else if (forceDcf)
        {
            _document.DeviceCommissioning.IsPresent = true;
            _document.IsDcf = true;
        }

        try
        {
            _document.FileInfo.FileName = Path.GetFileName(targetPath);
            EdsSerializer.SaveToFileAtomic(_document, targetPath, asDcfOverride: asDcf, updateModificationTimestamp: true);
            _isDirty = false;
            _deviceInfoView.LoadDocument(_document);
            if (_currentView == _rawPreviewView) _rawPreviewView.RefreshPreview();
            UpdateTitleAndCounters();
            SetStatus($"Saved successfully: {targetPath}");
            return true;
        }
        catch (Exception ex)
        {
            MessageBox.Show($"存檔失敗：\r\n{ex.Message}", "Save Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return false;
        }
    }

    private void OnMainFormKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Control && e.KeyCode == Keys.S)
        {
            e.SuppressKeyPress = true;
            SaveFile(saveAs: false, forceDcf: false);
        }
        else if (e.Control && e.KeyCode == Keys.O)
        {
            e.SuppressKeyPress = true;
            OpenFileWithDialog();
        }
        else if (e.Control && e.KeyCode == Keys.N)
        {
            e.SuppressKeyPress = true;
            NewTemplateFile();
        }
        else if (e.KeyCode == Keys.F5)
        {
            e.SuppressKeyPress = true;
            RunValidation(switchToReport: true);
        }
    }

    private void OnMainFormDragDrop(object? sender, DragEventArgs e)
    {
        if (e.Data?.GetData(DataFormats.FileDrop) is string[] files && files.Length > 0)
        {
            string file = files[0];
            if (File.Exists(file) && ConfirmDiscardIfDirty())
            {
                OpenFilePath(file);
            }
        }
    }

    private void OnMainFormClosing(object? sender, FormClosingEventArgs e)
    {
        if (!ConfirmDiscardIfDirty())
        {
            e.Cancel = true;
        }
    }
}
