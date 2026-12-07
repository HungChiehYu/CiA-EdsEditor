using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using CiA.EdsEditor.Core.Models;
using CiA.EdsEditor.WinForms.Theme;

namespace CiA.EdsEditor.WinForms.Controls;

/// <summary>
/// 雙緩衝 64-bit PDO Payload 視覺化配置條（嚴格使用 UiPalette 快取 GDI 資源，零洩漏）
/// </summary>
public sealed class PdoBitBarControl : Control
{
    private IReadOnlyList<PdoMappingEntry> _entries = [];
    private int _totalBits;

    public PdoBitBarControl()
    {
        SetStyle(
            ControlStyles.AllPaintingInWmPaint |
            ControlStyles.UserPaint |
            ControlStyles.OptimizedDoubleBuffer |
            ControlStyles.ResizeRedraw,
            true);
        Height = 56;
        BackColor = UiPalette.CardBack;
    }

    public void SetMappings(IReadOnlyList<PdoMappingEntry> entries)
    {
        if (InvokeRequired)
        {
            BeginInvoke(() => SetMappings(entries));
            return;
        }

        _entries = entries;
        int sum = 0;
        for (int i = 0; i < entries.Count; i++) sum += entries[i].BitLength;
        _totalBits = sum;
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var g = e.Graphics;

        g.FillRectangle(UiPalette.BrushCardBack, ClientRectangle);

        string headerText = _totalBits > 64
            ? $"Payload Allocation: {_totalBits} / 64 bits (EXCEEDS CAN FRAME LIMIT)"
            : $"Payload Allocation: {_totalBits} / 64 bits ({_totalBits / 8.0:0.##} bytes)";

        var headerBrush = _totalBits > 64 ? UiPalette.BrushAccentRed : UiPalette.BrushTextPrimary;
        g.DrawString(headerText, UiPalette.FontUiBold, headerBrush, 2, 2);

        int barX = 2;
        int barY = 24;
        int barW = Math.Max(64, Width - 6);
        int barH = Math.Max(20, Height - 28);

        var barRect = new Rectangle(barX, barY, barW, barH);
        g.FillRectangle(UiPalette.BrushInputBack, barRect);

        // 繪製各已映射區塊
        int currentBit = 0;
        for (int i = 0; i < _entries.Count; i++)
        {
            var entry = _entries[i];
            if (entry.BitLength <= 0) continue;

            float startRatio = Math.Min(currentBit, 64) / 64F;
            float endRatio = Math.Min(currentBit + entry.BitLength, 64) / 64F;
            currentBit += entry.BitLength;

            if (endRatio <= startRatio) continue;

            int x = barX + (int)(startRatio * barW);
            int w = Math.Max(2, (int)((endRatio - startRatio) * barW));
            var segRect = new Rectangle(x, barY + 1, w, barH - 2);

            var brush = _totalBits > 64
                ? UiPalette.BrushAccentRed
                : UiPalette.PdoSegmentBrushes[i % UiPalette.PdoSegmentBrushes.Length];
            g.FillRectangle(brush, segRect);

            if (w >= 46)
            {
                string label = $"0x{entry.TargetIndex:X4}:{entry.TargetSubIndex:X2} ({entry.BitLength}b)";
                TextRenderer.DrawText(
                    g,
                    label,
                    UiPalette.FontSmallBold,
                    segRect,
                    Color.White,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            }
        }

        // 繪製 8 個 Byte 分隔刻度
        for (int b = 1; b < 8; b++)
        {
            int bx = barX + (barW * b) / 8;
            g.DrawLine(UiPalette.PenBorder, bx, barY, bx, barY + barH);
        }

        g.DrawRectangle(_totalBits > 64 ? UiPalette.PenAccentRed : UiPalette.PenBorder, barRect);
    }
}
