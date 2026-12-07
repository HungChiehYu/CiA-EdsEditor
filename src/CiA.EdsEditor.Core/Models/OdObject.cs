using System;
using System.Collections.Generic;
using System.Globalization;

namespace CiA.EdsEditor.Core.Models;

/// <summary>
/// Object Dictionary 主物件定義（支援 VAR / ARRAY / RECORD / DOMAIN 等型別與 Round-Trip 元資料保留）
/// </summary>
public sealed class OdObject
{
    public ushort Index { get; set; }
    public string ParameterName { get; set; } = string.Empty;
    public OdObjectType ObjectType { get; set; } = OdObjectType.Var;
    public string? RawObjectType { get; set; }

    public OdDataType DataType { get; set; } = OdDataType.Unknown;
    public ushort RawDataTypeCode { get; set; }

    public OdAccessType AccessType { get; set; } = OdAccessType.Ro;
    public string RawAccessType { get; set; } = "ro";

    public string DefaultValue { get; set; } = string.Empty;
    public string ParameterValue { get; set; } = string.Empty;
    public string LowLimit { get; set; } = string.Empty;
    public string HighLimit { get; set; } = string.Empty;
    public string Denotation { get; set; } = string.Empty;

    public bool PdoMapping { get; set; }
    public uint? ObjFlags { get; set; }
    public int? SubNumber { get; set; }
    public int? CompactSubObj { get; set; }

    public SortedDictionary<byte, OdSubObject> SubObjects { get; } = new();
    public Dictionary<string, string> ExtraKeys { get; } = new(StringComparer.OrdinalIgnoreCase);
    public List<string> CommentLines { get; } = new();

    /// <summary>
    /// 判斷是否為複合結構物件（ARRAY / RECORD）
    /// </summary>
    public bool IsComplex => ObjectType is OdObjectType.Array or OdObjectType.Record || SubObjects.Count > 0;

    /// <summary>
    /// 依目前 SubObjects 自動同步 sub 0x00（最高子索引數，不含 0xFF）與 SubNumber
    /// </summary>
    public void SyncSubIndexCount(bool ensureSub0 = false)
    {
        byte highestSub = 0;
        foreach (byte k in SubObjects.Keys)
        {
            if (k > 0 && k < 255 && k > highestSub)
                highestSub = k;
        }

        if (ensureSub0 && !SubObjects.ContainsKey(0))
        {
            SubObjects[0] = new OdSubObject
            {
                SubIndex = 0,
                ParameterName = "Number of Entries",
                ObjectType = OdObjectType.Var,
                DataType = OdDataType.Unsigned8,
                RawDataTypeCode = (ushort)OdDataType.Unsigned8,
                AccessType = OdAccessType.Ro,
                RawAccessType = "ro",
                DefaultValue = highestSub.ToString(CultureInfo.InvariantCulture)
            };
        }
        else if (SubObjects.TryGetValue(0, out var sub0))
        {
            sub0.DefaultValue = FormatCountPreservingRadix(sub0.DefaultValue, highestSub);
            if (!string.IsNullOrWhiteSpace(sub0.ParameterValue))
            {
                sub0.ParameterValue = FormatCountPreservingRadix(sub0.ParameterValue, highestSub);
            }
        }

        SubNumber = SubObjects.Count;
    }

    private static string FormatCountPreservingRadix(string existing, byte count)
    {
        string trimmed = existing.Trim();
        if (trimmed.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
            return $"0x{count:X2}";
        if (trimmed.StartsWith("$", StringComparison.Ordinal))
            return $"${count:X2}";
        return count.ToString(CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// 複製物件副本
    /// </summary>
    public OdObject Clone()
    {
        var copy = new OdObject
        {
            Index = Index,
            ParameterName = ParameterName,
            ObjectType = ObjectType,
            RawObjectType = RawObjectType,
            DataType = DataType,
            RawDataTypeCode = RawDataTypeCode,
            AccessType = AccessType,
            RawAccessType = RawAccessType,
            DefaultValue = DefaultValue,
            ParameterValue = ParameterValue,
            LowLimit = LowLimit,
            HighLimit = HighLimit,
            Denotation = Denotation,
            PdoMapping = PdoMapping,
            ObjFlags = ObjFlags,
            SubNumber = SubNumber,
            CompactSubObj = CompactSubObj
        };

        foreach (var kv in ExtraKeys) copy.ExtraKeys[kv.Key] = kv.Value;
        copy.CommentLines.AddRange(CommentLines);
        foreach (var sub in SubObjects) copy.SubObjects[sub.Key] = sub.Value.Clone();
        return copy;
    }
}

/// <summary>
/// Object Dictionary 子索引項目（[XXXXsubY]）
/// </summary>
public sealed class OdSubObject
{
    public byte SubIndex { get; set; }
    public string ParameterName { get; set; } = string.Empty;
    public OdObjectType ObjectType { get; set; } = OdObjectType.Var;
    public string? RawObjectType { get; set; }

    public OdDataType DataType { get; set; } = OdDataType.Unsigned8;
    public ushort RawDataTypeCode { get; set; } = (ushort)OdDataType.Unsigned8;

    public OdAccessType AccessType { get; set; } = OdAccessType.Ro;
    public string RawAccessType { get; set; } = "ro";

    public string DefaultValue { get; set; } = string.Empty;
    public string ParameterValue { get; set; } = string.Empty;
    public string LowLimit { get; set; } = string.Empty;
    public string HighLimit { get; set; } = string.Empty;
    public string Denotation { get; set; } = string.Empty;

    public bool PdoMapping { get; set; }
    public uint? ObjFlags { get; set; }

    public Dictionary<string, string> ExtraKeys { get; } = new(StringComparer.OrdinalIgnoreCase);
    public List<string> CommentLines { get; } = new();

    public OdSubObject Clone()
    {
        var copy = new OdSubObject
        {
            SubIndex = SubIndex,
            ParameterName = ParameterName,
            ObjectType = ObjectType,
            RawObjectType = RawObjectType,
            DataType = DataType,
            RawDataTypeCode = RawDataTypeCode,
            AccessType = AccessType,
            RawAccessType = RawAccessType,
            DefaultValue = DefaultValue,
            ParameterValue = ParameterValue,
            LowLimit = LowLimit,
            HighLimit = HighLimit,
            Denotation = Denotation,
            PdoMapping = PdoMapping,
            ObjFlags = ObjFlags
        };
        foreach (var kv in ExtraKeys) copy.ExtraKeys[kv.Key] = kv.Value;
        copy.CommentLines.AddRange(CommentLines);
        return copy;
    }
}
