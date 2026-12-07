using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using CiA.EdsEditor.Core.Parsing;

namespace CiA.EdsEditor.Core.Models;

/// <summary>
/// PDO 傳輸方向（從 CANopen 設備視角）
/// </summary>
public enum PdoDirection
{
    Rpdo,
    Tpdo
}

/// <summary>
/// PDO Communication Parameter sub1 COB-ID 模型（支援 $NODEID+offset 與 Bit 31/30/29 旗標）
/// </summary>
public sealed class CobIdInfo
{
    public const uint ValidBitMask = 0x80000000u;      // bit 31 = 1 表示無效/停用
    public const uint NoRtrBitMask = 0x40000000u;      // bit 30 = 1 表示不允許 RTR
    public const uint ExtendedIdBitMask = 0x20000000u; // bit 29 = 1 表示 29-bit 擴展幀

    public bool UseNodeIdOffset { get; set; }
    public uint BaseCobId { get; set; }
    public bool IsInvalid { get; set; }
    public bool NoRtr { get; set; }
    public bool IsExtended29Bit { get; set; }

    /// <summary>
    /// 計算套用指定 Node-ID 後的實際 CAN-ID（不含高 3 位控制旗標）
    /// </summary>
    public uint EffectiveCanId(byte sampleNodeId = 1)
    {
        uint baseId = BaseCobId & 0x1FFFFFFFu;
        return UseNodeIdOffset ? baseId + sampleNodeId : baseId;
    }

    /// <summary>
    /// 解析 EDS/DCF COB-ID 字串（如 "$NODEID+0x180"、"0x80000201"）
    /// </summary>
    public static CobIdInfo Parse(string? rawValue, byte sampleNodeId = 0)
    {
        var info = new CobIdInfo();
        if (string.IsNullOrWhiteSpace(rawValue)) return info;

        string trimmed = rawValue.Trim();
        bool hasNodeId = trimmed.Contains("$NODEID", StringComparison.OrdinalIgnoreCase);

        if (ValueExpressionParser.TryEvaluateUInt64(trimmed, sampleNodeId: 0, out ulong rawZero, out _))
        {
            info.UseNodeIdOffset = hasNodeId;
            info.IsInvalid = (rawZero & ValidBitMask) != 0;
            info.NoRtr = (rawZero & NoRtrBitMask) != 0;
            info.IsExtended29Bit = (rawZero & ExtendedIdBitMask) != 0;
            info.BaseCobId = (uint)(rawZero & 0x1FFFFFFFu);
            return info;
        }

        if (sampleNodeId > 0 && ValueExpressionParser.TryEvaluateUInt64(trimmed, sampleNodeId, out ulong withNode, out _))
        {
            info.UseNodeIdOffset = hasNodeId;
            info.IsInvalid = (withNode & ValidBitMask) != 0;
            info.NoRtr = (withNode & NoRtrBitMask) != 0;
            info.IsExtended29Bit = (withNode & ExtendedIdBitMask) != 0;
            info.BaseCobId = (uint)(withNode & 0x1FFFFFFFu);
        }

        return info;
    }

    /// <summary>
    /// 格式化為標準 EDS/DCF 字串
    /// </summary>
    public string FormatEdsValue()
    {
        uint flags = (IsInvalid ? ValidBitMask : 0u)
                   | (NoRtr ? NoRtrBitMask : 0u)
                   | (IsExtended29Bit ? ExtendedIdBitMask : 0u);
        uint combined = flags | (BaseCobId & 0x1FFFFFFFu);

        if (UseNodeIdOffset)
        {
            return $"$NODEID+0x{combined:X}";
        }
        return $"0x{combined:X8}";
    }

    /// <summary>
    /// 顯示給人類閱讀的 COB-ID（帶入 sampleNodeId）
    /// </summary>
    public string FormatDisplay(byte sampleNodeId)
    {
        uint canId = EffectiveCanId(sampleNodeId);
        string prefix = UseNodeIdOffset ? $"$NODEID+0x{BaseCobId:X3} (=0x{canId:X3})" : $"0x{canId:X3}";
        return IsInvalid ? $"{prefix} [Disabled]" : prefix;
    }
}

/// <summary>
/// CiA 301 §7.5.2.36/38 32-bit PDO Mapping Entry
/// </summary>
public sealed class PdoMappingEntry
{
    public byte MappingSubIndex { get; set; }
    public ushort TargetIndex { get; set; }
    public byte TargetSubIndex { get; set; }
    public byte BitLength { get; set; }
    public string TargetName { get; set; } = string.Empty;
    public bool IsDummy { get; set; }

    public uint RawMappingValue => ((uint)TargetIndex << 16) | ((uint)TargetSubIndex << 8) | BitLength;

    public string FormatEdsHex() => $"0x{RawMappingValue:X8}";

    public static PdoMappingEntry FromRaw(byte mappingSubIndex, uint rawValue)
    {
        ushort targetIndex = (ushort)((rawValue >> 16) & 0xFFFF);
        byte targetSub = (byte)((rawValue >> 8) & 0xFF);
        byte bitLen = (byte)(rawValue & 0xFF);
        return new PdoMappingEntry
        {
            MappingSubIndex = mappingSubIndex,
            TargetIndex = targetIndex,
            TargetSubIndex = targetSub,
            BitLength = bitLen,
            IsDummy = CiA301Helper.IsDummyMappableType(targetIndex)
        };
    }
}

/// <summary>
/// 單一 PDO 通道完整組態（配對 Communication + Mapping 物件）
/// </summary>
public sealed class PdoChannelModel
{
    public PdoDirection Direction { get; set; }
    public int ChannelNumber { get; set; }
    public ushort CommIndex { get; set; }
    public ushort MappingIndex { get; set; }
    public bool HasCommObject { get; set; }
    public bool HasMappingObject { get; set; }

    public CobIdInfo CobId { get; set; } = new();
    public byte TransmissionType { get; set; } = 254;
    public ushort InhibitTime { get; set; }
    public ushort EventTimer { get; set; }
    public byte SyncStartValue { get; set; }

    public List<PdoMappingEntry> Mappings { get; } = new();

    public int TotalBits => Mappings.Sum(m => m.BitLength);

    public string DisplayTitle =>
        $"{(Direction == PdoDirection.Rpdo ? "RPDO" : "TPDO")}{ChannelNumber} (0x{CommIndex:X4}/0x{MappingIndex:X4})";
}

/// <summary>
/// 可映射候選物件項目（供 PDO Mapping UI 候選清單使用）
/// </summary>
public sealed class PdoCandidateItem
{
    public ushort Index { get; set; }
    public byte SubIndex { get; set; }
    public string Name { get; set; } = string.Empty;
    public OdDataType DataType { get; set; }
    public OdAccessType AccessType { get; set; }
    public byte DefaultBitLength { get; set; }
    public bool IsDummy { get; set; }

    public string LocationText => IsDummy ? $"DUMMY 0x{Index:X4}" : $"0x{Index:X4}:{SubIndex:X2}";
}
