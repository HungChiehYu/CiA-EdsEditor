namespace CiA.EdsEditor.Core.Models;

/// <summary>
/// 規格合規診斷嚴重程度
/// </summary>
public enum ValidationSeverity
{
    Info,
    Warning,
    Error
}

/// <summary>
/// CiA 301 / 306 合規驗證問題項目
/// </summary>
public sealed class ValidationIssue
{
    public ValidationSeverity Severity { get; set; }
    public string RuleCode { get; set; } = string.Empty;
    public ushort? Index { get; set; }
    public byte? SubIndex { get; set; }
    public string Section { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
    public string? Suggestion { get; set; }

    public string LocationDisplay => Index.HasValue
        ? (SubIndex.HasValue ? $"0x{Index.Value:X4}:{SubIndex.Value:X2}" : $"0x{Index.Value:X4}")
        : Section;
}
