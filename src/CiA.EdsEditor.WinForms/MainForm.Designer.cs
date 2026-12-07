#nullable enable
using System.Drawing;
using System.Windows.Forms;
using CiA.EdsEditor.WinForms.Controls;
using CiA.EdsEditor.WinForms.Theme;

namespace CiA.EdsEditor.WinForms;

partial class MainForm : Form
{
    private System.ComponentModel.IContainer? components = null;

    // 左側導覽側邊欄 (Modern Flat Side Menu + Drop-down SubMenu)
    private Panel _panelSideMenu = null!;
    private Panel _panelBrand = null!;
    private Label _lblBrandTitle = null!;
    private Label _lblBrandSub = null!;
    private Button _btnToggleSidebar = null!;
    private Panel _panelMenuScroll = null!;
    private Panel _activeStrip = null!;

    // 5 組主選單與子選單面板
    private Button _btnMenuFile = null!;
    private Panel _panelSubFile = null!;
    private Button _btnSubNew = null!;
    private Button _btnSubOpen = null!;
    private Button _btnSubSave = null!;
    private Button _btnSubSaveAs = null!;
    private Button _btnSubExportDcf = null!;

    private Button _btnMenuDevice = null!;
    private Panel _panelSubDevice = null!;
    private Button _btnSubDeviceInfo = null!;
    private Button _btnSubCommissioning = null!;
    private Button _btnSubComments = null!;

    private Button _btnMenuOd = null!;
    private Panel _panelSubOd = null!;
    private Button _btnSubOdAll = null!;
    private Button _btnSubOdComm = null!;
    private Button _btnSubOdMfg = null!;
    private Button _btnSubOdProfile = null!;

    private Button _btnMenuPdo = null!;
    private Panel _panelSubPdo = null!;
    private Button _btnSubRpdo = null!;
    private Button _btnSubTpdo = null!;

    private Button _btnMenuTools = null!;
    private Panel _panelSubTools = null!;
    private Button _btnSubValidator = null!;
    private Button _btnSubRawPreview = null!;

    // 右側工作區 (Header + Only-Form Child Host + Footer)
    private Panel _panelWorkspace = null!;
    private Panel _panelHeader = null!;
    private Label _lblBreadcrumb = null!;
    private Label _lblFileBadge = null!;
    private FlowLayoutPanel _panelHeaderRight = null!;
    private Label _lblNodeId = null!;
    private NumericUpDown _numSampleNodeId = null!;
    private Button _btnQuickValidate = null!;
    private Button _btnQuickSave = null!;

    private Panel _panelChildHost = null!;
    private DeviceInfoView _deviceInfoView = null!;
    private ObjectDictionaryView _odView = null!;
    private PdoMappingView _pdoView = null!;
    private ValidationReportView _validationView = null!;
    private RawPreviewView _rawPreviewView = null!;

    private Panel _panelFooter = null!;
    private Label _lblStatusMessage = null!;
    private FlowLayoutPanel _panelFooterRight = null!;
    private Label _lblCounts = null!;
    private Label _lblWarningBadge = null!;
    private Label _lblErrorBadge = null!;

    private ToolTip _sidebarToolTip = null!;

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            components?.Dispose();
        }
        base.Dispose(disposing);
    }

    private void InitializeComponent()
    {
        components = new System.ComponentModel.Container();
        _sidebarToolTip = new ToolTip(components);

        _panelSideMenu = new Panel();
        _panelBrand = new Panel();
        _lblBrandTitle = new Label();
        _lblBrandSub = new Label();
        _btnToggleSidebar = new Button();
        _panelMenuScroll = new Panel();
        _activeStrip = new Panel();

        _btnMenuFile = new Button();
        _panelSubFile = new Panel();
        _btnSubNew = new Button();
        _btnSubOpen = new Button();
        _btnSubSave = new Button();
        _btnSubSaveAs = new Button();
        _btnSubExportDcf = new Button();

        _btnMenuDevice = new Button();
        _panelSubDevice = new Panel();
        _btnSubDeviceInfo = new Button();
        _btnSubCommissioning = new Button();
        _btnSubComments = new Button();

        _btnMenuOd = new Button();
        _panelSubOd = new Panel();
        _btnSubOdAll = new Button();
        _btnSubOdComm = new Button();
        _btnSubOdMfg = new Button();
        _btnSubOdProfile = new Button();

        _btnMenuPdo = new Button();
        _panelSubPdo = new Panel();
        _btnSubRpdo = new Button();
        _btnSubTpdo = new Button();

        _btnMenuTools = new Button();
        _panelSubTools = new Panel();
        _btnSubValidator = new Button();
        _btnSubRawPreview = new Button();

        _panelWorkspace = new Panel();
        _panelHeader = new Panel();
        _lblBreadcrumb = new Label();
        _lblFileBadge = new Label();
        _panelHeaderRight = new FlowLayoutPanel();
        _lblNodeId = new Label();
        _numSampleNodeId = new NumericUpDown();
        _btnQuickValidate = new Button();
        _btnQuickSave = new Button();

        _panelChildHost = new Panel();
        _deviceInfoView = new DeviceInfoView();
        _odView = new ObjectDictionaryView();
        _pdoView = new PdoMappingView();
        _validationView = new ValidationReportView();
        _rawPreviewView = new RawPreviewView();

        _panelFooter = new Panel();
        _lblStatusMessage = new Label();
        _panelFooterRight = new FlowLayoutPanel();
        _lblCounts = new Label();
        _lblWarningBadge = new Label();
        _lblErrorBadge = new Label();

        SuspendLayout();

        // 表單本體設定
        Text = "CiA EDS Editor";
        Size = new Size(1440, 880);
        MinimumSize = new Size(1060, 680);
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = UiPalette.PageBack;
        ForeColor = UiPalette.TextPrimary;
        Font = UiPalette.FontUiRegular;
        KeyPreview = true;
        AllowDrop = true;

        // === 左側 Modern Flat 導覽列 ===
        _panelSideMenu.Dock = DockStyle.Left;
        _panelSideMenu.Width = 240;
        _panelSideMenu.BackColor = UiPalette.SidebarBack;

        // 頂部純文字品牌區（無 PowerTankLogo）
        _panelBrand.Dock = DockStyle.Top;
        _panelBrand.Height = 68;
        _panelBrand.BackColor = UiPalette.SidebarHeaderBack;
        _panelBrand.Padding = new Padding(14, 12, 8, 8);

        _lblBrandTitle.Text = "CiA EDS";
        _lblBrandTitle.Font = UiPalette.FontBrand;
        _lblBrandTitle.ForeColor = UiPalette.TextPrimary;
        _lblBrandTitle.Location = new Point(14, 12);
        _lblBrandTitle.AutoSize = true;

        _lblBrandSub.Text = "CANopen 301 · 306";
        _lblBrandSub.Font = UiPalette.FontBrandSub;
        _lblBrandSub.ForeColor = UiPalette.AccentBlue;
        _lblBrandSub.Location = new Point(15, 39);
        _lblBrandSub.AutoSize = true;

        _btnToggleSidebar.Text = "☰";
        _btnToggleSidebar.Size = new Size(34, 34);
        _btnToggleSidebar.Location = new Point(196, 16);
        _btnToggleSidebar.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        _btnToggleSidebar.FlatStyle = FlatStyle.Flat;
        _btnToggleSidebar.FlatAppearance.BorderSize = 0;
        _btnToggleSidebar.FlatAppearance.MouseOverBackColor = UiPalette.SidebarHover;
        _btnToggleSidebar.BackColor = UiPalette.SidebarHeaderBack;
        _btnToggleSidebar.ForeColor = UiPalette.TextSecondary;
        _btnToggleSidebar.Font = UiPalette.FontHeaderTitle;
        _btnToggleSidebar.Cursor = Cursors.Hand;

        _panelBrand.Controls.AddRange([_lblBrandTitle, _lblBrandSub, _btnToggleSidebar]);

        var brandBorder = new Panel { Dock = DockStyle.Top, Height = 1, BackColor = UiPalette.BorderColor };

        // 選單捲動容器
        _panelMenuScroll.Dock = DockStyle.Fill;
        _panelMenuScroll.AutoScroll = true;
        _panelMenuScroll.BackColor = UiPalette.SidebarBack;

        // 5 組主按鈕與子選單建立
        ConfigureMainMenuBtn(_btnMenuFile, "◈   File");
        ConfigureSubMenuPanel(_panelSubFile,
        [
            ConfigureSubBtn(_btnSubNew, "New Standard EDS"),
            ConfigureSubBtn(_btnSubOpen, "Open EDS / DCF..."),
            ConfigureSubBtn(_btnSubSave, "Save  (Ctrl+S)"),
            ConfigureSubBtn(_btnSubSaveAs, "Save As..."),
            ConfigureSubBtn(_btnSubExportDcf, "Export DCF...")
        ]);

        ConfigureMainMenuBtn(_btnMenuDevice, "⚙   Device & Info");
        ConfigureSubMenuPanel(_panelSubDevice,
        [
            ConfigureSubBtn(_btnSubDeviceInfo, "File & Device Info"),
            ConfigureSubBtn(_btnSubCommissioning, "Commissioning & Dummy"),
            ConfigureSubBtn(_btnSubComments, "Comments")
        ]);

        ConfigureMainMenuBtn(_btnMenuOd, "☷   Object Dictionary");
        ConfigureSubMenuPanel(_panelSubOd,
        [
            ConfigureSubBtn(_btnSubOdAll, "All Objects"),
            ConfigureSubBtn(_btnSubOdComm, "Communication (1000-1FFF)"),
            ConfigureSubBtn(_btnSubOdMfg, "Manufacturer (2000-5FFF)"),
            ConfigureSubBtn(_btnSubOdProfile, "Device Profile (6000-9FFF)")
        ]);

        ConfigureMainMenuBtn(_btnMenuPdo, "⇄   PDO Mapping");
        ConfigureSubMenuPanel(_panelSubPdo,
        [
            ConfigureSubBtn(_btnSubRpdo, "RPDO Channels (1400/1600)"),
            ConfigureSubBtn(_btnSubTpdo, "TPDO Channels (1800/1A00)")
        ]);

        ConfigureMainMenuBtn(_btnMenuTools, "✓   Compliance & Raw");
        ConfigureSubMenuPanel(_panelSubTools,
        [
            ConfigureSubBtn(_btnSubValidator, "CiA 301/306 Validator"),
            ConfigureSubBtn(_btnSubRawPreview, "Raw EDS / DCF Preview")
        ]);

        // 逆序加入 Dock=Top 確保從上到下排列正確
        _panelMenuScroll.Controls.Add(_panelSubTools);
        _panelMenuScroll.Controls.Add(_btnMenuTools);
        _panelMenuScroll.Controls.Add(_panelSubPdo);
        _panelMenuScroll.Controls.Add(_btnMenuPdo);
        _panelMenuScroll.Controls.Add(_panelSubOd);
        _panelMenuScroll.Controls.Add(_btnMenuOd);
        _panelMenuScroll.Controls.Add(_panelSubDevice);
        _panelMenuScroll.Controls.Add(_btnMenuDevice);
        _panelMenuScroll.Controls.Add(_panelSubFile);
        _panelMenuScroll.Controls.Add(_btnMenuFile);

        _activeStrip.Size = new Size(4, 34);
        _activeStrip.BackColor = UiPalette.AccentBlue;
        _activeStrip.Visible = false;
        _panelMenuScroll.Controls.Add(_activeStrip);
        _activeStrip.BringToFront();

        _panelSideMenu.Controls.Add(_panelMenuScroll);
        _panelSideMenu.Controls.Add(brandBorder);
        _panelSideMenu.Controls.Add(_panelBrand);

        // === 右側主工作區 ===
        _panelWorkspace.Dock = DockStyle.Fill;
        _panelWorkspace.BackColor = UiPalette.PageBack;

        // 頂部頁首列
        _panelHeader.Dock = DockStyle.Top;
        _panelHeader.Height = 52;
        _panelHeader.BackColor = UiPalette.HeaderBack;
        _panelHeader.Padding = new Padding(16, 8, 14, 8);

        _lblBreadcrumb.Text = "Object Dictionary  ›  All Objects";
        _lblBreadcrumb.Font = UiPalette.FontHeaderTitle;
        _lblBreadcrumb.ForeColor = UiPalette.TextPrimary;
        _lblBreadcrumb.Location = new Point(16, 14);
        _lblBreadcrumb.AutoSize = true;

        _lblFileBadge.Text = "NewDevice.eds";
        _lblFileBadge.Font = UiPalette.FontUiRegular;
        _lblFileBadge.ForeColor = UiPalette.TextMuted;
        _lblFileBadge.Location = new Point(360, 17);
        _lblFileBadge.AutoSize = true;

        _panelHeaderRight.Dock = DockStyle.Right;
        _panelHeaderRight.Width = 350;
        _panelHeaderRight.FlowDirection = FlowDirection.RightToLeft;
        _panelHeaderRight.WrapContents = false;
        _panelHeaderRight.Padding = new Padding(0, 3, 0, 0);

        _btnQuickSave.Text = "Save";
        _btnQuickSave.Size = new Size(82, 30);
        _btnQuickSave.Margin = new Padding(8, 0, 0, 0);
        UiPalette.StylePrimaryButton(_btnQuickSave);

        _btnQuickValidate.Text = "Validate";
        _btnQuickValidate.Size = new Size(92, 30);
        _btnQuickValidate.Margin = new Padding(8, 0, 0, 0);
        UiPalette.StyleSecondaryButton(_btnQuickValidate);

        _numSampleNodeId.Width = 56;
        _numSampleNodeId.Minimum = 1;
        _numSampleNodeId.Maximum = 127;
        _numSampleNodeId.Value = 1;
        _numSampleNodeId.Margin = new Padding(6, 4, 0, 0);
        UiPalette.StyleInput(_numSampleNodeId);

        _lblNodeId.Text = "Node-ID:";
        _lblNodeId.AutoSize = true;
        _lblNodeId.ForeColor = UiPalette.TextSecondary;
        _lblNodeId.Margin = new Padding(0, 7, 0, 0);

        _panelHeaderRight.Controls.AddRange([_btnQuickSave, _btnQuickValidate, _numSampleNodeId, _lblNodeId]);
        _panelHeader.Controls.AddRange([_lblBreadcrumb, _lblFileBadge, _panelHeaderRight]);

        var headerBorder = new Panel { Dock = DockStyle.Top, Height = 1, BackColor = UiPalette.BorderColor };

        // 底部扁平狀態列
        _panelFooter.Dock = DockStyle.Bottom;
        _panelFooter.Height = 30;
        _panelFooter.BackColor = UiPalette.FooterBack;
        _panelFooter.Padding = new Padding(14, 5, 14, 5);

        _lblStatusMessage.Text = "Ready.";
        _lblStatusMessage.Dock = DockStyle.Fill;
        _lblStatusMessage.ForeColor = UiPalette.TextMuted;
        _lblStatusMessage.TextAlign = ContentAlignment.MiddleLeft;

        _panelFooterRight.Dock = DockStyle.Right;
        _panelFooterRight.Width = 420;
        _panelFooterRight.FlowDirection = FlowDirection.RightToLeft;
        _panelFooterRight.WrapContents = false;

        _lblErrorBadge.Text = "Errors: 0";
        _lblErrorBadge.AutoSize = true;
        _lblErrorBadge.Font = UiPalette.FontUiBold;
        _lblErrorBadge.ForeColor = UiPalette.AccentGreen;
        _lblErrorBadge.Margin = new Padding(12, 2, 0, 0);
        _lblErrorBadge.Cursor = Cursors.Hand;

        _lblWarningBadge.Text = "Warnings: 0";
        _lblWarningBadge.AutoSize = true;
        _lblWarningBadge.Font = UiPalette.FontUiBold;
        _lblWarningBadge.ForeColor = UiPalette.TextMuted;
        _lblWarningBadge.Margin = new Padding(12, 2, 0, 0);
        _lblWarningBadge.Cursor = Cursors.Hand;

        _lblCounts.Text = "Objects: 0 · RPDO: 0 · TPDO: 0";
        _lblCounts.AutoSize = true;
        _lblCounts.ForeColor = UiPalette.TextMuted;
        _lblCounts.Margin = new Padding(0, 2, 0, 0);

        _panelFooterRight.Controls.AddRange([_lblErrorBadge, _lblWarningBadge, _lblCounts]);
        _panelFooter.Controls.Add(_lblStatusMessage);
        _panelFooter.Controls.Add(_panelFooterRight);

        var footerBorder = new Panel { Dock = DockStyle.Bottom, Height = 1, BackColor = UiPalette.BorderColor };

        // 主內容子視圖容器
        _panelChildHost.Dock = DockStyle.Fill;
        _panelChildHost.BackColor = UiPalette.PageBack;

        _deviceInfoView.Visible = false;
        _odView.Visible = false;
        _pdoView.Visible = false;
        _validationView.Visible = false;
        _rawPreviewView.Visible = false;

        _panelChildHost.Controls.AddRange([_deviceInfoView, _odView, _pdoView, _validationView, _rawPreviewView]);

        _panelWorkspace.Controls.Add(_panelChildHost);
        _panelWorkspace.Controls.Add(footerBorder);
        _panelWorkspace.Controls.Add(_panelFooter);
        _panelWorkspace.Controls.Add(headerBorder);
        _panelWorkspace.Controls.Add(_panelHeader);

        // Side Menu 分隔線
        var sideBorder = new Panel { Dock = DockStyle.Left, Width = 1, BackColor = UiPalette.BorderColor };

        Controls.Add(_panelWorkspace);
        Controls.Add(sideBorder);
        Controls.Add(_panelSideMenu);

        ResumeLayout(false);
    }

    private static void ConfigureMainMenuBtn(Button btn, string text)
    {
        btn.Dock = DockStyle.Top;
        btn.Height = 44;
        btn.Text = text;
        btn.Tag = text;
        UiPalette.StyleSidebarMainButton(btn);
    }

    private static Button ConfigureSubBtn(Button btn, string text)
    {
        btn.Dock = DockStyle.Top;
        btn.Height = 34;
        btn.Text = text;
        UiPalette.StyleSidebarSubButton(btn);
        return btn;
    }

    private static void ConfigureSubMenuPanel(Panel panel, Button[] subButtons)
    {
        panel.Dock = DockStyle.Top;
        panel.BackColor = UiPalette.SubMenuBack;
        panel.Height = subButtons.Length * 34;
        panel.Visible = false;

        // 逆序加入 Dock=Top
        for (int i = subButtons.Length - 1; i >= 0; i--)
        {
            panel.Controls.Add(subButtons[i]);
        }
    }
}
