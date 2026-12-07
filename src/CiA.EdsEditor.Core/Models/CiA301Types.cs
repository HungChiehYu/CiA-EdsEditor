using System;
using System.Collections.Generic;

namespace CiA.EdsEditor.Core.Models;

/// <summary>
/// CiA 301 §7.4.3 Table 42 Object Dictionary 物件類型代碼
/// </summary>
public enum OdObjectType : byte
{
    Null = 0x00,
    Domain = 0x02,
    DefType = 0x05,
    DefStruct = 0x06,
    Var = 0x07,
    Array = 0x08,
    Record = 0x09,
    Unknown = 0xFF
}

/// <summary>
/// CiA 301 §7.4.7.1 Table 44 Object Dictionary 資料型別索引
/// </summary>
public enum OdDataType : ushort
{
    Unknown = 0x0000,
    Boolean = 0x0001,
    Integer8 = 0x0002,
    Integer16 = 0x0003,
    Integer32 = 0x0004,
    Unsigned8 = 0x0005,
    Unsigned16 = 0x0006,
    Unsigned32 = 0x0007,
    Real32 = 0x0008,
    VisibleString = 0x0009,
    OctetString = 0x000A,
    UnicodeString = 0x000B,
    TimeOfDay = 0x000C,
    TimeDifference = 0x000D,
    Domain = 0x000F,
    Integer24 = 0x0010,
    Real64 = 0x0011,
    Integer40 = 0x0012,
    Integer48 = 0x0013,
    Integer56 = 0x0014,
    Integer64 = 0x0015,
    Unsigned24 = 0x0016,
    Unsigned40 = 0x0018,
    Unsigned48 = 0x0019,
    Unsigned56 = 0x001A,
    Unsigned64 = 0x001B,
    PdoCommunicationParameter = 0x0020,
    PdoMapping = 0x0021,
    SdoParameter = 0x0022,
    Identity = 0x0023
}

/// <summary>
/// CiA 301 §7.4.5 Table 43 與 CiA 306 存取權限屬性
/// </summary>
public enum OdAccessType
{
    Ro,
    Wo,
    Rw,
    Const,
    Rwr,
    Rww,
    Unknown
}

/// <summary>
/// CiA 301 / 306 規格常數與型別輔助工具
/// </summary>
public static class CiA301Helper
{
    private static readonly HashSet<ushort> DummyMappableIndices =
    [
        0x0001, 0x0002, 0x0003, 0x0004, 0x0005, 0x0006, 0x0007,
        0x0010,
        0x0012, 0x0013, 0x0014, 0x0015, 0x0016,
        0x0018, 0x0019, 0x001A, 0x001B
    ];

    /// <summary>
    /// 判斷是否為有效之 CiA 301 ObjectType
    /// </summary>
    public static bool IsValidObjectType(OdObjectType objType) => objType is
        OdObjectType.Null or
        OdObjectType.Domain or
        OdObjectType.DefType or
        OdObjectType.DefStruct or
        OdObjectType.Var or
        OdObjectType.Array or
        OdObjectType.Record;

    /// <summary>
    /// 判斷是否為有效之 CiA 301 DataType
    /// </summary>
    public static bool IsValidDataType(OdDataType dataType) =>
        dataType != OdDataType.Unknown && Enum.IsDefined(typeof(OdDataType), dataType);

    /// <summary>
    /// 判斷是否為 CiA 301 §7.4.7.1 允許的 Dummy RPDO 填補資料型別
    /// </summary>
    public static bool IsDummyMappableType(ushort index) => DummyMappableIndices.Contains(index);

    /// <summary>
    /// 依據 CiA 301 Corrigendum 3 與 CiA 306 判斷是否可映射至 TPDO（rwr = Input 可進 TPDO）
    /// </summary>
    public static bool CanMapToTpdo(OdAccessType access) =>
        access is OdAccessType.Ro or OdAccessType.Const or OdAccessType.Rw or OdAccessType.Rwr;

    /// <summary>
    /// 依據 CiA 301 Corrigendum 3 與 CiA 306 判斷是否可映射至 RPDO（rww = Output 可進 RPDO）
    /// </summary>
    public static bool CanMapToRpdo(OdAccessType access) =>
        access is OdAccessType.Wo or OdAccessType.Rw or OdAccessType.Rww;

    /// <summary>
    /// 取得資料型別的標準位元寬度（變長型別如字串、DOMAIN 回傳 0）
    /// </summary>
    public static int GetBitLength(OdDataType dataType) => dataType switch
    {
        OdDataType.Boolean => 8,
        OdDataType.Integer8 or OdDataType.Unsigned8 => 8,
        OdDataType.Integer16 or OdDataType.Unsigned16 => 16,
        OdDataType.Integer24 or OdDataType.Unsigned24 => 24,
        OdDataType.Integer32 or OdDataType.Unsigned32 or OdDataType.Real32 => 32,
        OdDataType.Integer40 or OdDataType.Unsigned40 => 40,
        OdDataType.Integer48 or OdDataType.Unsigned48 or OdDataType.TimeOfDay or OdDataType.TimeDifference => 48,
        OdDataType.Integer56 or OdDataType.Unsigned56 => 56,
        OdDataType.Integer64 or OdDataType.Unsigned64 or OdDataType.Real64 => 64,
        _ => 0
    };

    /// <summary>
    /// 檢核 PDO Mapping 位元長度是否與目標資料型別相容（Boolean 允許 1 或 8 bit）
    /// </summary>
    public static bool IsCompatiblePdoBitLength(OdDataType dataType, int bitLength)
    {
        if (bitLength <= 0 || bitLength > 64) return false;
        if (dataType == OdDataType.Boolean) return bitLength is 1 or 8;

        int expected = GetBitLength(dataType);
        if (expected == 0)
        {
            // 變長型別以 byte 為單位不超過 64 bits
            return bitLength % 8 == 0;
        }
        return expected == bitLength;
    }

    /// <summary>
    /// 依據 CiA 301 §7.4.1 Table 41 回傳 Index 所屬功能分區名稱
    /// </summary>
    public static string GetAreaName(ushort index) => index switch
    {
        <= 0x0FFF => "Data Types (0001-0FFF)",
        <= 0x1FFF => "Communication (1000-1FFF)",
        <= 0x5FFF => "Manufacturer (2000-5FFF)",
        <= 0x9FFF => "Device Profile (6000-9FFF)",
        <= 0xBFFF => "Network/System (A000-BFFF)",
        _ => "Reserved (C000-FFFF)"
    };

    /// <summary>
    /// 判斷是否為標準強制物件（0x1000, 0x1001, 0x1018）
    /// </summary>
    public static bool IsMandatoryObject(ushort index) => index is 0x1000 or 0x1001 or 0x1018;

    /// <summary>
    /// 轉換 AccessType 為標準 EDS 小寫字串
    /// </summary>
    public static string ToEdsString(OdAccessType access, string? rawFallback = null) => access switch
    {
        OdAccessType.Ro => "ro",
        OdAccessType.Wo => "wo",
        OdAccessType.Rw => "rw",
        OdAccessType.Const => "const",
        OdAccessType.Rwr => "rwr",
        OdAccessType.Rww => "rww",
        _ => string.IsNullOrWhiteSpace(rawFallback) ? "ro" : rawFallback.Trim()
    };

    /// <summary>
    /// 解析 EDS AccessType 字串，未知字串回傳 OdAccessType.Unknown
    /// </summary>
    public static OdAccessType ParseAccessType(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return OdAccessType.Unknown;
        return raw.Trim().ToLowerInvariant() switch
        {
            "ro" => OdAccessType.Ro,
            "wo" => OdAccessType.Wo,
            "rw" => OdAccessType.Rw,
            "const" => OdAccessType.Const,
            "rwr" => OdAccessType.Rwr,
            "rww" => OdAccessType.Rww,
            _ => OdAccessType.Unknown
        };
    }

    /// <summary>
    /// 判斷資料型別是否為有號整數
    /// </summary>
    public static bool IsSignedInteger(OdDataType dataType) => dataType is
        OdDataType.Integer8 or OdDataType.Integer16 or OdDataType.Integer24 or
        OdDataType.Integer32 or OdDataType.Integer40 or OdDataType.Integer48 or
        OdDataType.Integer56 or OdDataType.Integer64;

    /// <summary>
    /// 判斷資料型別是否為無號整數
    /// </summary>
    public static bool IsUnsignedInteger(OdDataType dataType) => dataType is
        OdDataType.Unsigned8 or OdDataType.Unsigned16 or OdDataType.Unsigned24 or
        OdDataType.Unsigned32 or OdDataType.Unsigned40 or OdDataType.Unsigned48 or
        OdDataType.Unsigned56 or OdDataType.Unsigned64;

    /// <summary>
    /// 取得有號整數型別之合法上下限（精確涵蓋 24/40/48/56/64-bit）
    /// </summary>
    public static (long Min, long Max) GetSignedBounds(OdDataType dataType) => dataType switch
    {
        OdDataType.Integer8 => (sbyte.MinValue, sbyte.MaxValue),
        OdDataType.Integer16 => (short.MinValue, short.MaxValue),
        OdDataType.Integer24 => (-(1L << 23), (1L << 23) - 1),
        OdDataType.Integer32 => (int.MinValue, int.MaxValue),
        OdDataType.Integer40 => (-(1L << 39), (1L << 39) - 1),
        OdDataType.Integer48 => (-(1L << 47), (1L << 47) - 1),
        OdDataType.Integer56 => (-(1L << 55), (1L << 55) - 1),
        OdDataType.Integer64 => (long.MinValue, long.MaxValue),
        _ => throw new ArgumentOutOfRangeException(nameof(dataType), dataType, "非有號整數資料型別")
    };

    /// <summary>
    /// 取得無號整數型別之合法上下限（精確涵蓋 24/40/48/56/64-bit）
    /// </summary>
    public static (ulong Min, ulong Max) GetUnsignedBounds(OdDataType dataType) => dataType switch
    {
        OdDataType.Unsigned8 => (0UL, byte.MaxValue),
        OdDataType.Unsigned16 => (0UL, ushort.MaxValue),
        OdDataType.Unsigned24 => (0UL, (1UL << 24) - 1),
        OdDataType.Unsigned32 => (0UL, uint.MaxValue),
        OdDataType.Unsigned40 => (0UL, (1UL << 40) - 1),
        OdDataType.Unsigned48 => (0UL, (1UL << 48) - 1),
        OdDataType.Unsigned56 => (0UL, (1UL << 56) - 1),
        OdDataType.Unsigned64 => (0UL, ulong.MaxValue),
        _ => throw new ArgumentOutOfRangeException(nameof(dataType), dataType, "非無號整數資料型別")
    };

    /// <summary>
    /// 取得 DataType 友善顯示名稱
    /// </summary>
    public static string GetDataTypeDisplayName(OdDataType dataType) => dataType switch
    {
        OdDataType.Boolean => "BOOLEAN (0x0001)",
        OdDataType.Integer8 => "INTEGER8 (0x0002)",
        OdDataType.Integer16 => "INTEGER16 (0x0003)",
        OdDataType.Integer32 => "INTEGER32 (0x0004)",
        OdDataType.Unsigned8 => "UNSIGNED8 (0x0005)",
        OdDataType.Unsigned16 => "UNSIGNED16 (0x0006)",
        OdDataType.Unsigned32 => "UNSIGNED32 (0x0007)",
        OdDataType.Real32 => "REAL32 (0x0008)",
        OdDataType.VisibleString => "VISIBLE_STRING (0x0009)",
        OdDataType.OctetString => "OCTET_STRING (0x000A)",
        OdDataType.UnicodeString => "UNICODE_STRING (0x000B)",
        OdDataType.TimeOfDay => "TIME_OF_DAY (0x000C)",
        OdDataType.TimeDifference => "TIME_DIFFERENCE (0x000D)",
        OdDataType.Domain => "DOMAIN (0x000F)",
        OdDataType.Integer24 => "INTEGER24 (0x0010)",
        OdDataType.Real64 => "REAL64 (0x0011)",
        OdDataType.Integer40 => "INTEGER40 (0x0012)",
        OdDataType.Integer48 => "INTEGER48 (0x0013)",
        OdDataType.Integer56 => "INTEGER56 (0x0014)",
        OdDataType.Integer64 => "INTEGER64 (0x0015)",
        OdDataType.Unsigned24 => "UNSIGNED24 (0x0016)",
        OdDataType.Unsigned40 => "UNSIGNED40 (0x0018)",
        OdDataType.Unsigned48 => "UNSIGNED48 (0x0019)",
        OdDataType.Unsigned56 => "UNSIGNED56 (0x001A)",
        OdDataType.Unsigned64 => "UNSIGNED64 (0x001B)",
        OdDataType.PdoCommunicationParameter => "PDO_COMM_PARAM (0x0020)",
        OdDataType.PdoMapping => "PDO_MAPPING (0x0021)",
        OdDataType.SdoParameter => "SDO_PARAMETER (0x0022)",
        OdDataType.Identity => "IDENTITY (0x0023)",
        _ => $"UNKNOWN (0x{(ushort)dataType:X4})"
    };
}
