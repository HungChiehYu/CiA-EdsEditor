using System;
using System.Collections.Generic;
using System.Linq;
using CiA.EdsEditor.Core.Models;
using CiA.EdsEditor.Core.Parsing;

namespace CiA.EdsEditor.Core.Services;

/// <summary>
/// CiA 301 v4.2.0 & CiA 306 合規驗證引擎（18 條規格規則）
/// </summary>
public static class CiAValidator
{
    public static List<ValidationIssue> Validate(EdsDocument doc, byte sampleNodeId = 1)
    {
        var issues = new List<ValidationIssue>();

        CheckMandatoryObjects(doc, issues);      // CIA301-001, 002
        CheckObjectsAndValues(doc, sampleNodeId, issues); // CIA301-003 .. 009
        CheckPdoChannels(doc, sampleNodeId, issues);      // CIA301-010 .. 016
        CheckHeaderAndSections(doc, issues);     // CIA306-001, 002

        return issues;
    }

    private static void CheckMandatoryObjects(EdsDocument doc, List<ValidationIssue> issues)
    {
        ushort[] mandatory = [0x1000, 0x1001, 0x1018];
        foreach (ushort idx in mandatory)
        {
            if (!doc.Objects.ContainsKey(idx))
            {
                issues.Add(new ValidationIssue
                {
                    Severity = ValidationSeverity.Error,
                    RuleCode = "CIA301-001",
                    Index = idx,
                    Section = $"0x{idx:X4}",
                    Message = $"缺少 CiA 301 強制必備物件 0x{idx:X4}。",
                    Suggestion = $"請透過 Object Dictionary 新增標準物件 0x{idx:X4}。"
                });
            }
        }

        if (doc.Objects.TryGetValue(0x1018, out var idObj))
        {
            if (!idObj.SubObjects.ContainsKey(0) || !idObj.SubObjects.ContainsKey(1))
            {
                issues.Add(new ValidationIssue
                {
                    Severity = ValidationSeverity.Error,
                    RuleCode = "CIA301-002",
                    Index = 0x1018,
                    Section = "0x1018",
                    Message = "Identity Object (0x1018) 缺少必備子索引 sub0 (Number of Entries) 或 sub1 (Vendor ID)。",
                    Suggestion = "請為 0x1018 補齊 sub0 (UNSIGNED8) 與 sub1 (UNSIGNED32)。"
                });
            }
        }
    }

    private static void CheckObjectsAndValues(EdsDocument doc, byte sampleNodeId, List<ValidationIssue> issues)
    {
        foreach (var obj in doc.Objects.Values)
        {
            if (!CiA301Helper.IsValidObjectType(obj.ObjectType))
            {
                issues.Add(new ValidationIssue
                {
                    Severity = ValidationSeverity.Error,
                    RuleCode = "CIA301-003",
                    Index = obj.Index,
                    Section = $"[{obj.Index:X4}]",
                    Message = $"物件 0x{obj.Index:X4} ({obj.ParameterName}) 具有無效的 ObjectType ({obj.RawObjectType ?? "Empty"})。",
                    Suggestion = "請將 ObjectType 設為有效的 CiA 301 代碼（VAR=0x7, ARRAY=0x8, RECORD=0x9 等）。"
                });
            }

            if (obj.ObjectType is OdObjectType.Array or OdObjectType.Record)
            {
                // CIA301-006: 必須有 sub0 且為 UNSIGNED8
                if (!obj.SubObjects.TryGetValue(0, out var sub0))
                {
                    issues.Add(new ValidationIssue
                    {
                        Severity = ValidationSeverity.Error,
                        RuleCode = "CIA301-006",
                        Index = obj.Index,
                        SubIndex = 0,
                        Section = $"[{obj.Index:X4}]",
                        Message = $"複合物件 0x{obj.Index:X4} ({obj.ObjectType}) 缺少 sub0 項目計數。",
                        Suggestion = "請新增 SubIndex 0x00（DataType=UNSIGNED8）。"
                    });
                }
                else if (sub0.DataType != OdDataType.Unsigned8)
                {
                    issues.Add(new ValidationIssue
                    {
                        Severity = ValidationSeverity.Error,
                        RuleCode = "CIA301-006",
                        Index = obj.Index,
                        SubIndex = 0,
                        Section = $"[{obj.Index:X4}sub0]",
                        Message = $"複合物件 0x{obj.Index:X4}:00 型別必須為 UNSIGNED8 (0x0005)，目前為 {CiA301Helper.GetDataTypeDisplayName(sub0.DataType)}。",
                        Suggestion = "請將 sub0 的 DataType 修正為 UNSIGNED8 (0x0005)。"
                    });
                }

                // CIA301-007: SubNumber / sub0 值一致性
                if (obj.SubNumber.HasValue && obj.SubNumber.Value != obj.SubObjects.Count)
                {
                    issues.Add(new ValidationIssue
                    {
                        Severity = ValidationSeverity.Warning,
                        RuleCode = "CIA301-007",
                        Index = obj.Index,
                        Section = $"[{obj.Index:X4}]",
                        Message = $"物件 0x{obj.Index:X4} 宣告 SubNumber={obj.SubNumber.Value}，但實際有 {obj.SubObjects.Count} 個子索引。",
                        Suggestion = "存檔時系統將自動更新 SubNumber，或手動檢查是否遺漏子索引。"
                    });
                }

                if (sub0 != null && obj.SubObjects.Count > 1)
                {
                    byte maxNon255Sub = obj.SubObjects.Keys.Where(k => k < 255).DefaultIfEmpty((byte)0).Max();
                    string sub0Val = !string.IsNullOrWhiteSpace(sub0.ParameterValue) ? sub0.ParameterValue : sub0.DefaultValue;
                    if (ValueExpressionParser.TryEvaluateUInt64(sub0Val, sampleNodeId, out ulong declaredMax, out _) &&
                        declaredMax != maxNon255Sub)
                    {
                        issues.Add(new ValidationIssue
                        {
                            Severity = ValidationSeverity.Warning,
                            RuleCode = "CIA301-007",
                            Index = obj.Index,
                            SubIndex = 0,
                            Section = $"[{obj.Index:X4}sub0]",
                            Message = $"物件 0x{obj.Index:X4}:00 值 ({declaredMax}) 與實際最大 SubIndex ({maxNon255Sub}) 不符。",
                            Suggestion = "請確認 sub0 DefaultValue 是否正確反映子索引數量。"
                        });
                    }
                }

                foreach (var sub in obj.SubObjects.Values)
                {
                    ValidateLeafEntry(
                        obj.Index, sub.SubIndex, $"[{obj.Index:X4}sub{sub.SubIndex:X}]",
                        sub.ParameterName, sub.DataType, sub.RawDataTypeCode,
                        sub.AccessType, sub.RawAccessType,
                        sub.DefaultValue, sub.ParameterValue, sub.LowLimit, sub.HighLimit,
                        sampleNodeId, issues);
                }
            }
            else if (obj.ObjectType == OdObjectType.Var)
            {
                ValidateLeafEntry(
                    obj.Index, null, $"[{obj.Index:X4}]",
                    obj.ParameterName, obj.DataType, obj.RawDataTypeCode,
                    obj.AccessType, obj.RawAccessType,
                    obj.DefaultValue, obj.ParameterValue, obj.LowLimit, obj.HighLimit,
                    sampleNodeId, issues);
            }
        }
    }

    private static void ValidateLeafEntry(
        ushort index,
        byte? subIndex,
        string section,
        string name,
        OdDataType dataType,
        ushort rawDataTypeCode,
        OdAccessType accessType,
        string rawAccessType,
        string defaultValue,
        string parameterValue,
        string lowLimit,
        string highLimit,
        byte sampleNodeId,
        List<ValidationIssue> issues)
    {
        // CIA301-004: DataType
        if (!CiA301Helper.IsValidDataType(dataType))
        {
            issues.Add(new ValidationIssue
            {
                Severity = ValidationSeverity.Error,
                RuleCode = "CIA301-004",
                Index = index,
                SubIndex = subIndex,
                Section = section,
                Message = $"{section} ({name}) 缺少或具有無效的 DataType (0x{rawDataTypeCode:X4})。",
                Suggestion = "請於右側屬性欄選擇標準 CiA 301 資料型別。"
            });
        }

        // CIA301-005: AccessType
        if (accessType == OdAccessType.Unknown)
        {
            issues.Add(new ValidationIssue
            {
                Severity = ValidationSeverity.Error,
                RuleCode = "CIA301-005",
                Index = index,
                SubIndex = subIndex,
                Section = section,
                Message = $"{section} ({name}) 具有無效的 AccessType ('{rawAccessType}')。",
                Suggestion = "合法的存取權限為 ro、wo、rw、const、rwr 或 rww。"
            });
        }

        if (!CiA301Helper.IsValidDataType(dataType)) return;

        // CIA301-008: DefaultValue / ParameterValue 格式與型別值域檢查
        if (!string.IsNullOrWhiteSpace(defaultValue) &&
            !ValueExpressionParser.ValidateValueForDataType(defaultValue, dataType, sampleNodeId, out string? defErr))
        {
            issues.Add(new ValidationIssue
            {
                Severity = ValidationSeverity.Error,
                RuleCode = "CIA301-008",
                Index = index,
                SubIndex = subIndex,
                Section = section,
                Message = $"{section} DefaultValue 無效：{defErr}",
                Suggestion = $"請修正為符合 {CiA301Helper.GetDataTypeDisplayName(dataType)} 的合法數值。"
            });
        }

        if (!string.IsNullOrWhiteSpace(parameterValue) &&
            !ValueExpressionParser.ValidateValueForDataType(parameterValue, dataType, sampleNodeId, out string? paramErr))
        {
            issues.Add(new ValidationIssue
            {
                Severity = ValidationSeverity.Error,
                RuleCode = "CIA301-008",
                Index = index,
                SubIndex = subIndex,
                Section = section,
                Message = $"{section} ParameterValue 無效：{paramErr}",
                Suggestion = $"請修正為符合 {CiA301Helper.GetDataTypeDisplayName(dataType)} 的合法數值。"
            });
        }

        // CIA301-009: LowLimit / HighLimit 檢核
        if (!string.IsNullOrWhiteSpace(lowLimit) &&
            !ValueExpressionParser.ValidateValueForDataType(lowLimit, dataType, sampleNodeId, out string? lowErr))
        {
            issues.Add(new ValidationIssue
            {
                Severity = ValidationSeverity.Error,
                RuleCode = "CIA301-009",
                Index = index,
                SubIndex = subIndex,
                Section = section,
                Message = $"{section} LowLimit 無效：{lowErr}"
            });
        }

        if (!string.IsNullOrWhiteSpace(highLimit) &&
            !ValueExpressionParser.ValidateValueForDataType(highLimit, dataType, sampleNodeId, out string? highErr))
        {
            issues.Add(new ValidationIssue
            {
                Severity = ValidationSeverity.Error,
                RuleCode = "CIA301-009",
                Index = index,
                SubIndex = subIndex,
                Section = section,
                Message = $"{section} HighLimit 無效：{highErr}"
            });
        }

        if (!string.IsNullOrWhiteSpace(lowLimit) && !string.IsNullOrWhiteSpace(highLimit) &&
            ValueExpressionParser.TryCompareNumericValues(lowLimit, highLimit, dataType, sampleNodeId, out int lhCmp, out _) &&
            lhCmp > 0)
        {
            issues.Add(new ValidationIssue
            {
                Severity = ValidationSeverity.Error,
                RuleCode = "CIA301-009",
                Index = index,
                SubIndex = subIndex,
                Section = section,
                Message = $"{section} LowLimit ({lowLimit}) 大於 HighLimit ({highLimit})。",
                Suggestion = "請確認上下限順序，確保 LowLimit <= HighLimit。"
            });
        }

        CheckValueAgainstLimits(index, subIndex, section, "DefaultValue", defaultValue, lowLimit, highLimit, dataType, sampleNodeId, issues);
        CheckValueAgainstLimits(index, subIndex, section, "ParameterValue", parameterValue, lowLimit, highLimit, dataType, sampleNodeId, issues);
    }

    private static void CheckValueAgainstLimits(
        ushort index,
        byte? subIndex,
        string section,
        string fieldName,
        string value,
        string lowLimit,
        string highLimit,
        OdDataType dataType,
        byte sampleNodeId,
        List<ValidationIssue> issues)
    {
        if (string.IsNullOrWhiteSpace(value)) return;

        if (!string.IsNullOrWhiteSpace(lowLimit) &&
            ValueExpressionParser.TryCompareNumericValues(value, lowLimit, dataType, sampleNodeId, out int lowCmp, out _) &&
            lowCmp < 0)
        {
            issues.Add(new ValidationIssue
            {
                Severity = ValidationSeverity.Error,
                RuleCode = "CIA301-009",
                Index = index,
                SubIndex = subIndex,
                Section = section,
                Message = $"{section} {fieldName} ({value}) 低於 LowLimit ({lowLimit})。"
            });
        }

        if (!string.IsNullOrWhiteSpace(highLimit) &&
            ValueExpressionParser.TryCompareNumericValues(value, highLimit, dataType, sampleNodeId, out int highCmp, out _) &&
            highCmp > 0)
        {
            issues.Add(new ValidationIssue
            {
                Severity = ValidationSeverity.Error,
                RuleCode = "CIA301-009",
                Index = index,
                SubIndex = subIndex,
                Section = section,
                Message = $"{section} {fieldName} ({value}) 高於 HighLimit ({highLimit})。"
            });
        }
    }

    private static void CheckPdoChannels(EdsDocument doc, byte sampleNodeId, List<ValidationIssue> issues)
    {
        var channels = PdoMappingService.ExtractChannels(doc, sampleNodeId);
        var activeCobIds = new Dictionary<uint, PdoChannelModel>();

        foreach (var ch in channels)
        {
            // CIA301-015: Comm 與 Mapping 成對檢查
            if (ch.HasCommObject != ch.HasMappingObject)
            {
                ushort missingIdx = ch.HasCommObject ? ch.MappingIndex : ch.CommIndex;
                ushort existingIdx = ch.HasCommObject ? ch.CommIndex : ch.MappingIndex;
                issues.Add(new ValidationIssue
                {
                    Severity = ValidationSeverity.Warning,
                    RuleCode = "CIA301-015",
                    Index = existingIdx,
                    Section = ch.DisplayTitle,
                    Message = $"{ch.DisplayTitle} 未成對配置（缺少 0x{missingIdx:X4}）。",
                    Suggestion = "每個 PDO 通道應同時具備 Communication 與 Mapping 物件。"
                });
            }

            // CIA301-016: 有效 COB-ID 衝突與 11-bit 上限檢查
            if (ch.HasCommObject && !ch.CobId.IsInvalid)
            {
                uint canId = ch.CobId.EffectiveCanId(sampleNodeId);
                if (!ch.CobId.IsExtended29Bit && canId > 0x7FF)
                {
                    issues.Add(new ValidationIssue
                    {
                        Severity = ValidationSeverity.Warning,
                        RuleCode = "CIA301-016",
                        Index = ch.CommIndex,
                        SubIndex = 1,
                        Section = ch.DisplayTitle,
                        Message = $"{ch.DisplayTitle} 在 11-bit 標準幀模式下 COB-ID (0x{canId:X}) 超出 0x7FF。",
                        Suggestion = "請調整 COB-ID 至 0x001..0x7FF，或設定 Extended ID 位元。"
                    });
                }

                if (activeCobIds.TryGetValue(canId, out var prev))
                {
                    issues.Add(new ValidationIssue
                    {
                        Severity = ValidationSeverity.Warning,
                        RuleCode = "CIA301-016",
                        Index = ch.CommIndex,
                        SubIndex = 1,
                        Section = ch.DisplayTitle,
                        Message = $"{ch.DisplayTitle} 的有效 COB-ID (0x{canId:X3}) 與 {prev.DisplayTitle} 衝突。",
                        Suggestion = "請為各啟用中的 PDO 分配唯一 COB-ID。"
                    });
                }
                else
                {
                    activeCobIds[canId] = ch;
                }
            }

            // CIA301-010: 64-bit 長度限制
            if (ch.TotalBits > 64)
            {
                issues.Add(new ValidationIssue
                {
                    Severity = ValidationSeverity.Error,
                    RuleCode = "CIA301-010",
                    Index = ch.MappingIndex,
                    Section = ch.DisplayTitle,
                    Message = $"{ch.DisplayTitle} 映射總長度為 {ch.TotalBits} bits，超出 CAN 單幀 64 bits 上限。",
                    Suggestion = "請於 PDO Mapping 移除多餘項目，使總長度 <= 64 bits。"
                });
            }

            // 檢查個別映射項目（CIA301-011, 012, 013, 014）
            foreach (var m in ch.Mappings)
            {
                if (CiA301Helper.IsDummyMappableType(m.TargetIndex) && m.TargetSubIndex == 0)
                {
                    bool dummyEnabled = doc.DummyUsage.Entries.TryGetValue(m.TargetIndex, out bool enabled) && enabled;
                    if (!dummyEnabled)
                    {
                        issues.Add(new ValidationIssue
                        {
                            Severity = ValidationSeverity.Error,
                            RuleCode = "CIA301-011",
                            Index = ch.MappingIndex,
                            SubIndex = m.MappingSubIndex,
                            Section = ch.DisplayTitle,
                            Message = $"{ch.DisplayTitle} 映射使用 Dummy 0x{m.TargetIndex:X4}，但 [DummyUsage] 未啟用該項。",
                            Suggestion = $"請於 Device Info 啟用 Dummy{m.TargetIndex:X4}=1。"
                        });
                    }
                    else if (ch.Direction == PdoDirection.Tpdo)
                    {
                        issues.Add(new ValidationIssue
                        {
                            Severity = ValidationSeverity.Error,
                            RuleCode = "CIA301-013",
                            Index = ch.MappingIndex,
                            SubIndex = m.MappingSubIndex,
                            Section = ch.DisplayTitle,
                            Message = $"{ch.DisplayTitle} 為 TPDO，不可映射 Dummy 佔位型別 0x{m.TargetIndex:X4}（CiA 301 §7.4.7.1 僅限 RPDO）。"
                        });
                    }
                    continue;
                }

                if (!doc.TryGetEntry(m.TargetIndex, m.TargetSubIndex, out var parent, out var sub))
                {
                    issues.Add(new ValidationIssue
                    {
                        Severity = ValidationSeverity.Error,
                        RuleCode = "CIA301-011",
                        Index = ch.MappingIndex,
                        SubIndex = m.MappingSubIndex,
                        Section = ch.DisplayTitle,
                        Message = $"{ch.DisplayTitle} sub{m.MappingSubIndex:X} 映射目標 0x{m.TargetIndex:X4}:{m.TargetSubIndex:X2} 不存在於 Object Dictionary。",
                        Suggestion = "請移除失效映射項目，或先建立該目標物件。"
                    });
                    continue;
                }

                bool pdoMappable = sub != null ? sub.PdoMapping : parent!.PdoMapping;
                OdAccessType targetAccess = sub != null ? sub.AccessType : parent!.AccessType;
                OdDataType targetType = sub != null ? sub.DataType : parent!.DataType;

                if (!pdoMappable)
                {
                    issues.Add(new ValidationIssue
                    {
                        Severity = ValidationSeverity.Error,
                        RuleCode = "CIA301-012",
                        Index = ch.MappingIndex,
                        SubIndex = m.MappingSubIndex,
                        Section = ch.DisplayTitle,
                        Message = $"{ch.DisplayTitle} 映射目標 0x{m.TargetIndex:X4}:{m.TargetSubIndex:X2} 未允許 PDO Mapping (PDOMapping=0)。",
                        Suggestion = "若此參數允許即時傳輸，請將目標物件 PDOMapping 設為 1。"
                    });
                }

                bool directionOk = ch.Direction == PdoDirection.Rpdo
                    ? CiA301Helper.CanMapToRpdo(targetAccess)
                    : CiA301Helper.CanMapToTpdo(targetAccess);

                if (targetAccess != OdAccessType.Unknown && !directionOk)
                {
                    issues.Add(new ValidationIssue
                    {
                        Severity = ValidationSeverity.Error,
                        RuleCode = "CIA301-013",
                        Index = ch.MappingIndex,
                        SubIndex = m.MappingSubIndex,
                        Section = ch.DisplayTitle,
                        Message = $"{ch.DisplayTitle} 映射目標 0x{m.TargetIndex:X4}:{m.TargetSubIndex:X2} 權限為 '{targetAccess}'，違反 CiA 301 Corrigendum 3 PDO 方向規範。",
                        Suggestion = ch.Direction == PdoDirection.Tpdo
                            ? "TPDO 僅可映射 ro / const / rw / rwr 物件。"
                            : "RPDO 僅可映射 wo / rw / rww 物件。"
                    });
                }

                if (CiA301Helper.IsValidDataType(targetType) && !CiA301Helper.IsCompatiblePdoBitLength(targetType, m.BitLength))
                {
                    issues.Add(new ValidationIssue
                    {
                        Severity = ValidationSeverity.Warning,
                        RuleCode = "CIA301-014",
                        Index = ch.MappingIndex,
                        SubIndex = m.MappingSubIndex,
                        Section = ch.DisplayTitle,
                        Message = $"{ch.DisplayTitle} 映射長度 {m.BitLength} bits 與目標 {CiA301Helper.GetDataTypeDisplayName(targetType)} 寬度不符。",
                        Suggestion = $"建議調整映射長度為 {CiA301Helper.GetBitLength(targetType)} bits。"
                    });
                }
            }
        }
    }

    private static void CheckHeaderAndSections(EdsDocument doc, List<ValidationIssue> issues)
    {
        if (string.IsNullOrWhiteSpace(doc.FileInfo.EdsVersion))
        {
            issues.Add(new ValidationIssue
            {
                Severity = ValidationSeverity.Warning,
                RuleCode = "CIA306-001",
                Section = "[FileInfo]",
                Message = "[FileInfo] 缺少 EDSVersion 欄位（標準值通常為 4.0）。"
            });
        }

        if (string.IsNullOrWhiteSpace(doc.DeviceInfo.VendorName) || string.IsNullOrWhiteSpace(doc.DeviceInfo.ProductName))
        {
            issues.Add(new ValidationIssue
            {
                Severity = ValidationSeverity.Warning,
                RuleCode = "CIA306-001",
                Section = "[DeviceInfo]",
                Message = "[DeviceInfo] 缺少 VendorName 或 ProductName。",
                Suggestion = "請於 Device & File Info 補齊製造商與產品名稱。"
            });
        }

        int actualRx = doc.Objects.Keys.Count(k => k is >= 0x1400 and <= 0x15FF);
        int actualTx = doc.Objects.Keys.Count(k => k is >= 0x1800 and <= 0x19FF);
        if (doc.DeviceInfo.NrOfRxPdo != actualRx || doc.DeviceInfo.NrOfTxPdo != actualTx)
        {
            issues.Add(new ValidationIssue
            {
                Severity = ValidationSeverity.Warning,
                RuleCode = "CIA306-001",
                Section = "[DeviceInfo]",
                Message = $"[DeviceInfo] 宣告 NrOfRXPDO={doc.DeviceInfo.NrOfRxPdo}/NrOfTXPDO={doc.DeviceInfo.NrOfTxPdo}，與實際通道數 ({actualRx}/{actualTx}) 不符。",
                Suggestion = "存檔時將自動同步正確的 PDO 通道數。"
            });
        }

        if (doc.OriginalMandatoryIndices.Count > 0 || doc.OriginalOptionalIndices.Count > 0 || doc.OriginalManufacturerIndices.Count > 0)
        {
            var listed = new HashSet<ushort>(doc.OriginalMandatoryIndices);
            listed.UnionWith(doc.OriginalOptionalIndices);
            listed.UnionWith(doc.OriginalManufacturerIndices);

            var actual = new HashSet<ushort>(doc.Objects.Keys);
            if (!listed.SetEquals(actual))
            {
                issues.Add(new ValidationIssue
                {
                    Severity = ValidationSeverity.Info,
                    RuleCode = "CIA306-002",
                    Section = "[ObjectLists]",
                    Message = "原始檔案中 [MandatoryObjects]/[OptionalObjects]/[ManufacturerObjects] 清單與實際物件區段存在差異，存檔時將自動正規化。"
                });
            }
        }
    }
}
