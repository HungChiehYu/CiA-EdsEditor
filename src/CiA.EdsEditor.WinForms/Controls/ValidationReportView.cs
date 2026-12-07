using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using CiA.EdsEditor.Core.Models;
using CiA.EdsEditor.WinForms.Theme;

namespace CiA.EdsEditor.WinForms.Controls;

/// <summary>
/// CiA 301 / 306 合規驗證報告視圖（支援嚴重度篩選與雙擊跳轉定位）
/// </summary>
public sealed class ValidationReportView : UserControl
{
    private readonly CheckBox _chkErrors;
    private readonly CheckBox _chkWarnings;
    private readonly CheckBox _chkInfo;
    private readonly Label _lblSummary;
    private readonly Button _btnRevalidate;
    private readonly DataGridView _grid;

    private List<ValidationIssue> _allIssues = [];

    public event EventHandler? RevalidateRequested;
    public event EventHandler<ValidationIssue>? NavigateRequested;

    public ValidationReportView()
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

        _chkErrors = new CheckBox { Text = "Errors (0)", Checked = true, AutoSize = true, Location = new Point(14, 13), ForeColor = UiPalette.AccentRed, Font = UiPalette.FontUiBold };
        _chkWarnings = new CheckBox { Text = "Warnings (0)", Checked = true, AutoSize = true, Location = new Point(125, 13), ForeColor = UiPalette.AccentAmber, Font = UiPalette.FontUiBold };
        _chkInfo = new CheckBox { Text = "Info (0)", Checked = true, AutoSize = true, Location = new Point(255, 13), ForeColor = UiPalette.AccentBlue, Font = UiPalette.FontUiBold };

        _lblSummary = new Label
        {
            Text = "Double-click any row to jump directly to the entry.",
            AutoSize = true,
            Location = new Point(365, 14),
            ForeColor = UiPalette.TextMuted
        };

        _btnRevalidate = new Button { Text = "Re-Validate (F5)", Size = new Size(135, 30), Anchor = AnchorStyles.Top | AnchorStyles.Right, Location = new Point(topBar.Width - 150, 8) };
        UiPalette.StylePrimaryButton(_btnRevalidate);

        topBar.Controls.AddRange([_chkErrors, _chkWarnings, _chkInfo, _lblSummary, _btnRevalidate]);

        _grid = new DataGridView
        {
            Dock = DockStyle.Fill,
            ReadOnly = true,
            MultiSelect = false,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill
        };
        UiPalette.StyleGrid(_grid);

        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Severity", HeaderText = "Severity", FillWeight = 10 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "RuleCode", HeaderText = "Rule", FillWeight = 12 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Location", HeaderText = "Location", FillWeight = 13 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Message", HeaderText = "Description", FillWeight = 38 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Suggestion", HeaderText = "Recommended Fix", FillWeight = 27 });

        var host = new Panel { Dock = DockStyle.Fill, Padding = new Padding(12), BackColor = UiPalette.PageBack };
        host.Controls.Add(_grid);

        Controls.Add(host);
        Controls.Add(topBar);

        _chkErrors.CheckedChanged += (_, _) => BindFilteredRows();
        _chkWarnings.CheckedChanged += (_, _) => BindFilteredRows();
        _chkInfo.CheckedChanged += (_, _) => BindFilteredRows();
        _btnRevalidate.Click += (_, _) => RevalidateRequested?.Invoke(this, EventArgs.Empty);
        _grid.CellFormatting += OnGridCellFormatting;
        _grid.CellDoubleClick += OnGridDoubleClick;
    }

    public void LoadIssues(IReadOnlyList<ValidationIssue> issues)
    {
        if (InvokeRequired)
        {
            BeginInvoke(() => LoadIssues(issues));
            return;
        }

        _allIssues = [.. issues];
        int errCount = _allIssues.Count(i => i.Severity == ValidationSeverity.Error);
        int warnCount = _allIssues.Count(i => i.Severity == ValidationSeverity.Warning);
        int infoCount = _allIssues.Count(i => i.Severity == ValidationSeverity.Info);

        _chkErrors.Text = $"Errors ({errCount})";
        _chkWarnings.Text = $"Warnings ({warnCount})";
        _chkInfo.Text = $"Info ({infoCount})";

        _lblSummary.Text = errCount == 0 && warnCount == 0
            ? "All CiA 301 / 306 compliance checks passed."
            : "Double-click any row to jump directly to the corresponding object or PDO.";
        _lblSummary.ForeColor = errCount == 0 && warnCount == 0 ? UiPalette.AccentGreen : UiPalette.TextMuted;

        BindFilteredRows();
    }

    private void BindFilteredRows()
    {
        _grid.SuspendLayout();
        _grid.Rows.Clear();

        foreach (var issue in _allIssues)
        {
            bool visible = issue.Severity switch
            {
                ValidationSeverity.Error => _chkErrors.Checked,
                ValidationSeverity.Warning => _chkWarnings.Checked,
                ValidationSeverity.Info => _chkInfo.Checked,
                _ => true
            };
            if (!visible) continue;

            int rowIdx = _grid.Rows.Add(
                issue.Severity.ToString().ToUpperInvariant(),
                issue.RuleCode,
                issue.LocationDisplay,
                issue.Message,
                issue.Suggestion ?? string.Empty);
            _grid.Rows[rowIdx].Tag = issue;
        }

        _grid.ResumeLayout();
    }

    private void OnGridCellFormatting(object? sender, DataGridViewCellFormattingEventArgs e)
    {
        if (e.RowIndex < 0 || e.RowIndex >= _grid.Rows.Count) return;
        if (_grid.Rows[e.RowIndex].Tag is not ValidationIssue issue) return;

        // 僅引用 UiPalette 預先配置之顏色與字型，嚴禁 new Font / new Brush
        if (e.ColumnIndex == 0)
        {
            e.CellStyle!.Font = UiPalette.FontUiBold;
            switch (issue.Severity)
            {
                case ValidationSeverity.Error:
                    e.CellStyle.BackColor = UiPalette.ErrorRowBack;
                    e.CellStyle.ForeColor = UiPalette.AccentRed;
                    break;
                case ValidationSeverity.Warning:
                    e.CellStyle.BackColor = UiPalette.WarningRowBack;
                    e.CellStyle.ForeColor = UiPalette.AccentAmber;
                    break;
                default:
                    e.CellStyle.BackColor = UiPalette.InfoRowBack;
                    e.CellStyle.ForeColor = UiPalette.AccentBlue;
                    break;
            }
        }
    }

    private void OnGridDoubleClick(object? sender, DataGridViewCellEventArgs e)
    {
        if (e.RowIndex < 0 || e.RowIndex >= _grid.Rows.Count) return;
        if (_grid.Rows[e.RowIndex].Tag is ValidationIssue issue)
        {
            NavigateRequested?.Invoke(this, issue);
        }
    }
}
