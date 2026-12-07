using System;
using System.Collections.Generic;

namespace CiA.EdsEditor.Core.Models;

/// <summary>
/// CiA 306 EDS / DCF 文件根模型
/// </summary>
public sealed class EdsDocument
{
    public bool IsDcf { get; set; }
    public string? FilePath { get; set; }
    public List<string> LeadingComments { get; } = new();

    public FileInfoSection FileInfo { get; set; } = new();
    public DeviceInfoSection DeviceInfo { get; set; } = new();
    public DeviceCommissioningSection DeviceCommissioning { get; set; } = new();
    public DummyUsageSection DummyUsage { get; set; } = new();
    public CommentsSection Comments { get; set; } = new();

    public SortedDictionary<ushort, OdObject> Objects { get; } = new();

    /// <summary>
    /// 原始檔案中 [MandatoryObjects] / [OptionalObjects] / [ManufacturerObjects] 所列索引（供合規稽核比較）
    /// </summary>
    public List<ushort> OriginalMandatoryIndices { get; } = new();
    public List<ushort> OriginalOptionalIndices { get; } = new();
    public List<ushort> OriginalManufacturerIndices { get; } = new();

    /// <summary>
    /// 保留非標準或延伸區段內容以維持 Round-Trip 無損輸出
    /// </summary>
    public Dictionary<string, RawSectionData> UnknownSections { get; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// 依 Index 與 SubIndex 查詢主物件與子物件（若主物件為單值 VAR 且 subIndex == 0，sub 回傳 null）
    /// </summary>
    public bool TryGetEntry(ushort index, byte subIndex, out OdObject? parent, out OdSubObject? sub)
    {
        sub = null;
        if (!Objects.TryGetValue(index, out parent))
        {
            return false;
        }

        if (parent.SubObjects.Count > 0)
        {
            return parent.SubObjects.TryGetValue(subIndex, out sub);
        }

        return subIndex == 0;
    }
}
