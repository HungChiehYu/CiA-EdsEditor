using System;
using System.Collections.Generic;

namespace CiA.EdsEditor.Core.Models;

/// <summary>
/// CiA 306 [FileInfo] 區段模型
/// </summary>
public sealed class FileInfoSection
{
    public string FileName { get; set; } = "NewDevice.eds";
    public string FileVersion { get; set; } = "1";
    public string FileRevision { get; set; } = "0";
    public string EdsVersion { get; set; } = "4.0";
    public string Description { get; set; } = "CANopen Electronic Data Sheet";
    public string CreationTime { get; set; } = string.Empty;
    public string CreationDate { get; set; } = string.Empty;
    public string CreatedBy { get; set; } = string.Empty;
    public string ModificationTime { get; set; } = string.Empty;
    public string ModificationDate { get; set; } = string.Empty;
    public string ModifiedBy { get; set; } = string.Empty;
    public string LastEds { get; set; } = string.Empty;
    public Dictionary<string, string> ExtraKeys { get; } = new(StringComparer.OrdinalIgnoreCase);
    public List<string> CommentLines { get; } = new();
}

/// <summary>
/// CiA 306 [DeviceInfo] 區段模型
/// </summary>
public sealed class DeviceInfoSection
{
    public string VendorName { get; set; } = string.Empty;
    public string VendorNumber { get; set; } = "0x00000000";
    public string ProductName { get; set; } = string.Empty;
    public string ProductNumber { get; set; } = "0x00000000";
    public string RevisionNumber { get; set; } = "0x00000000";
    public string OrderCode { get; set; } = string.Empty;

    public bool BaudRate10 { get; set; } = true;
    public bool BaudRate20 { get; set; } = true;
    public bool BaudRate50 { get; set; } = true;
    public bool BaudRate125 { get; set; } = true;
    public bool BaudRate250 { get; set; } = true;
    public bool BaudRate500 { get; set; } = true;
    public bool BaudRate800 { get; set; } = true;
    public bool BaudRate1000 { get; set; } = true;

    public bool SimpleBootUpMaster { get; set; }
    public bool SimpleBootUpSlave { get; set; } = true;
    public int Granularity { get; set; } = 8;
    public bool DynamicChannelsSupported { get; set; }
    public bool GroupMessaging { get; set; }
    public int NrOfRxPdo { get; set; }
    public int NrOfTxPdo { get; set; }
    public bool LssSupported { get; set; }
    public int? CompactPdo { get; set; }

    public Dictionary<string, string> ExtraKeys { get; } = new(StringComparer.OrdinalIgnoreCase);
    public List<string> CommentLines { get; } = new();
}

/// <summary>
/// CiA 306 DCF [DeviceComissioning] 區段模型（同時相容 Commissioning 拼法）
/// </summary>
public sealed class DeviceCommissioningSection
{
    public bool IsPresent { get; set; }
    public byte NodeId { get; set; } = 1;
    public string NodeName { get; set; } = string.Empty;
    public int Baudrate { get; set; } = 500;
    public int NetNumber { get; set; }
    public string NetworkName { get; set; } = string.Empty;
    public bool CanOpenManager { get; set; }
    public string LssSerialNumber { get; set; } = string.Empty;

    public Dictionary<string, string> ExtraKeys { get; } = new(StringComparer.OrdinalIgnoreCase);
    public List<string> CommentLines { get; } = new();
}

/// <summary>
/// CiA 306 [DummyUsage] 區段模型
/// </summary>
public sealed class DummyUsageSection
{
    public SortedDictionary<ushort, bool> Entries { get; } = new()
    {
        [0x0001] = false,
        [0x0002] = true,
        [0x0003] = true,
        [0x0004] = true,
        [0x0005] = true,
        [0x0006] = true,
        [0x0007] = true
    };

    public Dictionary<string, string> ExtraKeys { get; } = new(StringComparer.OrdinalIgnoreCase);
    public List<string> CommentLines { get; } = new();
}

/// <summary>
/// CiA 306 [Comments] 區段模型
/// </summary>
public sealed class CommentsSection
{
    public List<string> Lines { get; } = new();
    public List<string> CommentLines { get; } = new();
}

/// <summary>
/// 未定義或自訂延伸區段原始保存結構（確保 Round-Trip 無損輸出）
/// </summary>
public sealed class RawSectionData
{
    public string SectionName { get; set; } = string.Empty;
    public List<string> CommentLines { get; } = new();
    public List<KeyValuePair<string, string>> OrderedEntries { get; } = new();
}
