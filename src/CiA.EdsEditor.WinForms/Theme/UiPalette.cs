using System;
using System.Drawing;
using System.Windows.Forms;

namespace CiA.EdsEditor.WinForms.Theme;

/// <summary>
/// 全域 Modern Dark Flat 色票與共用 GDI 資源快取（集中管理並顯式回收，零 GDI Handle 洩漏）
/// </summary>
public static class UiPalette
{
    // 側邊導覽列色系
    public static readonly Color SidebarBack = Color.FromArgb(15, 19, 31);
    public static readonly Color SidebarHeaderBack = Color.FromArgb(11, 14, 23);
    public static readonly Color SubMenuBack = Color.FromArgb(24, 30, 48);
    public static readonly Color SidebarHover = Color.FromArgb(35, 44, 69);
    public static readonly Color SidebarActive = Color.FromArgb(31, 42, 68);

    // 主工作區與卡片色系
    public static readonly Color PageBack = Color.FromArgb(20, 24, 36);
    public static readonly Color HeaderBack = Color.FromArgb(24, 29, 44);
    public static readonly Color FooterBack = Color.FromArgb(15, 19, 30);
    public static readonly Color CardBack = Color.FromArgb(27, 33, 50);
    public static readonly Color SubtleCardBack = Color.FromArgb(33, 40, 61);
    public static readonly Color InputBack = Color.FromArgb(18, 22, 34);
    public static readonly Color BorderColor = Color.FromArgb(46, 55, 80);
    public static readonly Color GridLineColor = Color.FromArgb(38, 47, 71);
    public static readonly Color SelectionBack = Color.FromArgb(30, 58, 95);

    // 強調色與診斷狀態色
    public static readonly Color AccentBlue = Color.FromArgb(56, 189, 248);
    public static readonly Color AccentPurple = Color.FromArgb(167, 139, 250);
    public static readonly Color AccentGreen = Color.FromArgb(34, 197, 94);
    public static readonly Color AccentAmber = Color.FromArgb(245, 158, 11);
    public static readonly Color AccentRed = Color.FromArgb(239, 68, 68);

    public static readonly Color ErrorRowBack = Color.FromArgb(56, 24, 32);
    public static readonly Color WarningRowBack = Color.FromArgb(56, 42, 18);
    public static readonly Color InfoRowBack = Color.FromArgb(22, 42, 64);

    // 文字色系
    public static readonly Color TextPrimary = Color.FromArgb(241, 245, 249);
    public static readonly Color TextSecondary = Color.FromArgb(203, 213, 225);
    public static readonly Color TextMuted = Color.FromArgb(136, 150, 174);

    // 共用字型快取（程式結束時顯式釋放）
    public static readonly Font FontBrand = new("Segoe UI", 13F, FontStyle.Bold);
    public static readonly Font FontBrandSub = new("Segoe UI", 8.5F, FontStyle.Bold);
    public static readonly Font FontNavMain = new("Segoe UI", 9.5F, FontStyle.Bold);
    public static readonly Font FontNavSub = new("Segoe UI", 9F, FontStyle.Regular);
    public static readonly Font FontHeaderTitle = new("Segoe UI", 11F, FontStyle.Bold);
    public static readonly Font FontCardTitle = new("Segoe UI", 9.5F, FontStyle.Bold);
    public static readonly Font FontUiRegular = new("Segoe UI", 9F, FontStyle.Regular);
    public static readonly Font FontUiBold = new("Segoe UI", 9F, FontStyle.Bold);
    public static readonly Font FontSmallBold = new("Segoe UI", 8F, FontStyle.Bold);
    public static readonly Font FontMono = new("Consolas", 9F, FontStyle.Regular);

    // 共用畫刷與畫筆快取（嚴禁於 OnPaint 內 new）
    public static readonly SolidBrush BrushPageBack = new(PageBack);
    public static readonly SolidBrush BrushInputBack = new(InputBack);
    public static readonly SolidBrush BrushCardBack = new(CardBack);
    public static readonly SolidBrush BrushSubtleBack = new(SubtleCardBack);
    public static readonly SolidBrush BrushAccentBlue = new(AccentBlue);
    public static readonly SolidBrush BrushAccentRed = new(AccentRed);
    public static readonly SolidBrush BrushTextPrimary = new(TextPrimary);
    public static readonly SolidBrush BrushTextMuted = new(TextMuted);
    public static readonly Pen PenBorder = new(BorderColor, 1F);
    public static readonly Pen PenAccentBlue = new(AccentBlue, 1.5F);
    public static readonly Pen PenAccentRed = new(AccentRed, 1.5F);

    // 8 色 PDO 視覺化區塊快取畫刷
    public static readonly SolidBrush[] PdoSegmentBrushes =
    [
        new(Color.FromArgb(2, 132, 199)),
        new(Color.FromArgb(124, 58, 237)),
        new(Color.FromArgb(16, 185, 129)),
        new(Color.FromArgb(245, 158, 11)),
        new(Color.FromArgb(236, 72, 153)),
        new(Color.FromArgb(14, 165, 233)),
        new(Color.FromArgb(139, 92, 246)),
        new(Color.FromArgb(20, 184, 166))
    ];

    public static void StyleGrid(DataGridView grid)
    {
        grid.BackgroundColor = CardBack;
        grid.BorderStyle = BorderStyle.FixedSingle;
        grid.GridColor = GridLineColor;
        grid.RowHeadersVisible = false;
        grid.EnableHeadersVisualStyles = false;
        grid.AllowUserToAddRows = false;
        grid.AllowUserToDeleteRows = false;
        grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        grid.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.Single;
        grid.ColumnHeadersDefaultCellStyle.BackColor = SubtleCardBack;
        grid.ColumnHeadersDefaultCellStyle.ForeColor = TextPrimary;
        grid.ColumnHeadersDefaultCellStyle.SelectionBackColor = SubtleCardBack;
        grid.ColumnHeadersDefaultCellStyle.SelectionForeColor = TextPrimary;
        grid.ColumnHeadersDefaultCellStyle.Font = FontUiBold;
        grid.ColumnHeadersDefaultCellStyle.WrapMode = DataGridViewTriState.False;
        grid.ColumnHeadersDefaultCellStyle.Padding = new Padding(6, 6, 6, 6);
        grid.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize;
        grid.DefaultCellStyle.BackColor = CardBack;
        grid.DefaultCellStyle.ForeColor = TextPrimary;
        grid.DefaultCellStyle.Font = FontUiRegular;
        grid.DefaultCellStyle.SelectionBackColor = SelectionBack;
        grid.DefaultCellStyle.SelectionForeColor = TextPrimary;
        grid.AlternatingRowsDefaultCellStyle.BackColor = Color.FromArgb(24, 30, 46);
        grid.AlternatingRowsDefaultCellStyle.ForeColor = TextPrimary;
        grid.AlternatingRowsDefaultCellStyle.SelectionBackColor = SelectionBack;
        grid.AlternatingRowsDefaultCellStyle.SelectionForeColor = TextPrimary;
        grid.RowTemplate.Height = 26;
    }

    public static void StyleTreeView(TreeView tree)
    {
        tree.BackColor = CardBack;
        tree.ForeColor = TextPrimary;
        tree.LineColor = BorderColor;
        tree.BorderStyle = BorderStyle.FixedSingle;
        tree.Font = FontUiRegular;
        tree.HideSelection = false;
        tree.FullRowSelect = true;
    }

    public static void StyleInput(Control ctrl)
    {
        ctrl.BackColor = InputBack;
        ctrl.ForeColor = TextPrimary;
        ctrl.Font = FontUiRegular;
        if (ctrl is TextBox tb) tb.BorderStyle = BorderStyle.FixedSingle;
        if (ctrl is ComboBox cb) cb.FlatStyle = FlatStyle.Flat;
    }

    public static void StylePrimaryButton(Button btn)
    {
        btn.FlatStyle = FlatStyle.Flat;
        btn.FlatAppearance.BorderSize = 0;
        btn.FlatAppearance.MouseOverBackColor = Color.FromArgb(14, 165, 233);
        btn.BackColor = Color.FromArgb(2, 132, 199);
        btn.ForeColor = Color.White;
        btn.Font = FontUiBold;
        btn.Cursor = Cursors.Hand;
    }

    public static void StyleSecondaryButton(Button btn)
    {
        btn.FlatStyle = FlatStyle.Flat;
        btn.FlatAppearance.BorderSize = 1;
        btn.FlatAppearance.BorderColor = BorderColor;
        btn.FlatAppearance.MouseOverBackColor = SidebarHover;
        btn.BackColor = SubtleCardBack;
        btn.ForeColor = TextPrimary;
        btn.Font = FontUiRegular;
        btn.Cursor = Cursors.Hand;
    }

    public static void StyleDangerButton(Button btn)
    {
        btn.FlatStyle = FlatStyle.Flat;
        btn.FlatAppearance.BorderSize = 1;
        btn.FlatAppearance.BorderColor = Color.FromArgb(153, 27, 27);
        btn.FlatAppearance.MouseOverBackColor = Color.FromArgb(185, 28, 28);
        btn.BackColor = Color.FromArgb(127, 29, 29);
        btn.ForeColor = TextPrimary;
        btn.Font = FontUiBold;
        btn.Cursor = Cursors.Hand;
    }

    public static void StyleSidebarMainButton(Button btn)
    {
        btn.FlatStyle = FlatStyle.Flat;
        btn.FlatAppearance.BorderSize = 0;
        btn.FlatAppearance.MouseOverBackColor = SidebarHover;
        btn.FlatAppearance.MouseDownBackColor = SidebarActive;
        btn.BackColor = SidebarBack;
        btn.ForeColor = TextPrimary;
        btn.Font = FontNavMain;
        btn.TextAlign = ContentAlignment.MiddleLeft;
        btn.Padding = new Padding(14, 0, 10, 0);
        btn.Cursor = Cursors.Hand;
    }

    public static void StyleSidebarSubButton(Button btn)
    {
        btn.FlatStyle = FlatStyle.Flat;
        btn.FlatAppearance.BorderSize = 0;
        btn.FlatAppearance.MouseOverBackColor = SidebarHover;
        btn.FlatAppearance.MouseDownBackColor = SidebarActive;
        btn.BackColor = SubMenuBack;
        btn.ForeColor = TextSecondary;
        btn.Font = FontNavSub;
        btn.TextAlign = ContentAlignment.MiddleLeft;
        btn.Padding = new Padding(32, 0, 10, 0);
        btn.Cursor = Cursors.Hand;
    }

    public static void DisposeSharedResources()
    {
        FontBrand.Dispose();
        FontBrandSub.Dispose();
        FontNavMain.Dispose();
        FontNavSub.Dispose();
        FontHeaderTitle.Dispose();
        FontCardTitle.Dispose();
        FontUiRegular.Dispose();
        FontUiBold.Dispose();
        FontSmallBold.Dispose();
        FontMono.Dispose();

        BrushPageBack.Dispose();
        BrushInputBack.Dispose();
        BrushCardBack.Dispose();
        BrushSubtleBack.Dispose();
        BrushAccentBlue.Dispose();
        BrushAccentRed.Dispose();
        BrushTextPrimary.Dispose();
        BrushTextMuted.Dispose();

        PenBorder.Dispose();
        PenAccentBlue.Dispose();
        PenAccentRed.Dispose();

        foreach (var b in PdoSegmentBrushes) b.Dispose();
    }
}
