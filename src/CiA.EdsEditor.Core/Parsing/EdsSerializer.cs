using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using CiA.EdsEditor.Core.Models;

namespace CiA.EdsEditor.Core.Parsing;

/// <summary>
/// CiA 306 EDS / DCF 標準序列化器（支援 Round-Trip 元資料保留與原子寫入）
/// </summary>
public static class EdsSerializer
{
    public static string Serialize(EdsDocument doc, bool? asDcfOverride = null, bool updateModificationTimestamp = false)
    {
        bool asDcf = asDcfOverride ?? doc.IsDcf;
        if (updateModificationTimestamp)
        {
            var now = DateTime.Now;
            doc.FileInfo.ModificationDate = now.ToString("MM-dd-yyyy", CultureInfo.InvariantCulture);
            doc.FileInfo.ModificationTime = now.ToString("h:mmtt", CultureInfo.InvariantCulture);
        }

        // 同步 PDO 通道計數
        int rxCount = doc.Objects.Keys.Count(k => k is >= 0x1400 and <= 0x15FF);
        int txCount = doc.Objects.Keys.Count(k => k is >= 0x1800 and <= 0x19FF);
        doc.DeviceInfo.NrOfRxPdo = rxCount;
        doc.DeviceInfo.NrOfTxPdo = txCount;

        var sb = new StringBuilder(16384);
        foreach (string c in doc.LeadingComments) sb.AppendLine(c);

        WriteFileInfo(sb, doc.FileInfo);
        WriteDeviceInfo(sb, doc.DeviceInfo);

        if (asDcf || doc.DeviceCommissioning.IsPresent)
        {
            WriteDeviceCommissioning(sb, doc.DeviceCommissioning);
        }

        WriteDummyUsage(sb, doc.DummyUsage);
        WriteComments(sb, doc.Comments);

        var mandatory = new List<OdObject>();
        var optional = new List<OdObject>();
        var manufacturer = new List<OdObject>();

        foreach (var obj in doc.Objects.Values)
        {
            if (CiA301Helper.IsMandatoryObject(obj.Index))
                mandatory.Add(obj);
            else if (obj.Index is >= 0x2000 and <= 0x5FFF)
                manufacturer.Add(obj);
            else
                optional.Add(obj);
        }

        WriteObjectGroup(sb, "MandatoryObjects", mandatory, asDcf);
        WriteObjectGroup(sb, "OptionalObjects", optional, asDcf);
        WriteObjectGroup(sb, "ManufacturerObjects", manufacturer, asDcf);

        foreach (var unknown in doc.UnknownSections.Values)
        {
            sb.AppendLine($"[{unknown.SectionName}]");
            foreach (string c in unknown.CommentLines) sb.AppendLine(c);
            foreach (var kv in unknown.OrderedEntries) sb.AppendLine($"{kv.Key}={kv.Value}");
            sb.AppendLine();
        }

        return sb.ToString();
    }

    /// <summary>
    /// 原子存檔：先寫入同目錄暫存檔並 Flush，成功後覆蓋目標檔避免中途異常造成損毀
    /// </summary>
    public static void SaveToFileAtomic(EdsDocument doc, string filePath, bool? asDcfOverride = null, bool updateModificationTimestamp = true)
    {
        string? dir = Path.GetDirectoryName(filePath);
        if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
            Directory.CreateDirectory(dir);

        string content = Serialize(doc, asDcfOverride, updateModificationTimestamp);
        string tempPath = Path.Combine(dir ?? ".", $".{Path.GetFileName(filePath)}.{Guid.NewGuid():N}.tmp");

        try
        {
            using (var fs = new FileStream(tempPath, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            using (var writer = new StreamWriter(fs, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false)))
            {
                writer.Write(content);
                writer.Flush();
                fs.Flush(flushToDisk: true);
            }

            File.Move(tempPath, filePath, overwrite: true);
            doc.FilePath = filePath;
        }
        finally
        {
            if (File.Exists(tempPath))
            {
                try { File.Delete(tempPath); } catch { /* 清理暫存檔失敗可忽略 */ }
            }
        }
    }

    private static void WriteFileInfo(StringBuilder sb, FileInfoSection f)
    {
        sb.AppendLine("[FileInfo]");
        foreach (string c in f.CommentLines) sb.AppendLine(c);
        sb.AppendLine($"FileName={f.FileName}");
        sb.AppendLine($"FileVersion={f.FileVersion}");
        sb.AppendLine($"FileRevision={f.FileRevision}");
        if (!string.IsNullOrEmpty(f.LastEds)) sb.AppendLine($"LastEDS={f.LastEds}");
        sb.AppendLine($"EDSVersion={f.EdsVersion}");
        sb.AppendLine($"Description={f.Description}");
        sb.AppendLine($"CreationTime={f.CreationTime}");
        sb.AppendLine($"CreationDate={f.CreationDate}");
        sb.AppendLine($"CreatedBy={f.CreatedBy}");
        sb.AppendLine($"ModificationTime={f.ModificationTime}");
        sb.AppendLine($"ModificationDate={f.ModificationDate}");
        sb.AppendLine($"ModifiedBy={f.ModifiedBy}");
        foreach (var kv in f.ExtraKeys) sb.AppendLine($"{kv.Key}={kv.Value}");
        sb.AppendLine();
    }

    private static void WriteDeviceInfo(StringBuilder sb, DeviceInfoSection d)
    {
        sb.AppendLine("[DeviceInfo]");
        foreach (string c in d.CommentLines) sb.AppendLine(c);
        sb.AppendLine($"VendorName={d.VendorName}");
        sb.AppendLine($"VendorNumber={d.VendorNumber}");
        sb.AppendLine($"ProductName={d.ProductName}");
        sb.AppendLine($"ProductNumber={d.ProductNumber}");
        sb.AppendLine($"RevisionNumber={d.RevisionNumber}");
        if (!string.IsNullOrEmpty(d.OrderCode)) sb.AppendLine($"OrderCode={d.OrderCode}");
        sb.AppendLine($"BaudRate_10={(d.BaudRate10 ? 1 : 0)}");
        sb.AppendLine($"BaudRate_20={(d.BaudRate20 ? 1 : 0)}");
        sb.AppendLine($"BaudRate_50={(d.BaudRate50 ? 1 : 0)}");
        sb.AppendLine($"BaudRate_125={(d.BaudRate125 ? 1 : 0)}");
        sb.AppendLine($"BaudRate_250={(d.BaudRate250 ? 1 : 0)}");
        sb.AppendLine($"BaudRate_500={(d.BaudRate500 ? 1 : 0)}");
        sb.AppendLine($"BaudRate_800={(d.BaudRate800 ? 1 : 0)}");
        sb.AppendLine($"BaudRate_1000={(d.BaudRate1000 ? 1 : 0)}");
        sb.AppendLine($"SimpleBootUpMaster={(d.SimpleBootUpMaster ? 1 : 0)}");
        sb.AppendLine($"SimpleBootUpSlave={(d.SimpleBootUpSlave ? 1 : 0)}");
        sb.AppendLine($"Granularity={d.Granularity}");
        sb.AppendLine($"DynamicChannelsSupported={(d.DynamicChannelsSupported ? 1 : 0)}");
        if (d.CompactPdo.HasValue) sb.AppendLine($"CompactPDO={d.CompactPdo.Value}");
        sb.AppendLine($"GroupMessaging={(d.GroupMessaging ? 1 : 0)}");
        sb.AppendLine($"NrOfRXPDO={d.NrOfRxPdo}");
        sb.AppendLine($"NrOfTXPDO={d.NrOfTxPdo}");
        sb.AppendLine($"LSS_Supported={(d.LssSupported ? 1 : 0)}");
        foreach (var kv in d.ExtraKeys) sb.AppendLine($"{kv.Key}={kv.Value}");
        sb.AppendLine();
    }

    private static void WriteDeviceCommissioning(StringBuilder sb, DeviceCommissioningSection c)
    {
        sb.AppendLine("[DeviceComissioning]");
        foreach (string line in c.CommentLines) sb.AppendLine(line);
        sb.AppendLine($"NodeID={c.NodeId}");
        sb.AppendLine($"NodeName={c.NodeName}");
        sb.AppendLine($"Baudrate={c.Baudrate}");
        sb.AppendLine($"NetNumber={c.NetNumber}");
        sb.AppendLine($"NetworkName={c.NetworkName}");
        sb.AppendLine($"CANopenManager={(c.CanOpenManager ? 1 : 0)}");
        if (!string.IsNullOrEmpty(c.LssSerialNumber)) sb.AppendLine($"LSS_SerialNumber={c.LssSerialNumber}");
        foreach (var kv in c.ExtraKeys) sb.AppendLine($"{kv.Key}={kv.Value}");
        sb.AppendLine();
    }

    private static void WriteDummyUsage(StringBuilder sb, DummyUsageSection dummy)
    {
        sb.AppendLine("[DummyUsage]");
        foreach (string c in dummy.CommentLines) sb.AppendLine(c);
        foreach (var kv in dummy.Entries)
        {
            sb.AppendLine($"Dummy{kv.Key:X4}={(kv.Value ? 1 : 0)}");
        }
        foreach (var kv in dummy.ExtraKeys) sb.AppendLine($"{kv.Key}={kv.Value}");
        sb.AppendLine();
    }

    private static void WriteComments(StringBuilder sb, CommentsSection comments)
    {
        sb.AppendLine("[Comments]");
        foreach (string c in comments.CommentLines) sb.AppendLine(c);
        sb.AppendLine($"Lines={comments.Lines.Count}");
        for (int i = 0; i < comments.Lines.Count; i++)
        {
            sb.AppendLine($"Line{i + 1}={comments.Lines[i]}");
        }
        sb.AppendLine();
    }

    private static void WriteObjectGroup(StringBuilder sb, string sectionName, List<OdObject> objects, bool asDcf)
    {
        sb.AppendLine($"[{sectionName}]");
        sb.AppendLine($"SupportedObjects={objects.Count}");
        for (int i = 0; i < objects.Count; i++)
        {
            sb.AppendLine($"{i + 1}=0x{objects[i].Index:X4}");
        }
        sb.AppendLine();

        foreach (var obj in objects)
        {
            WriteMainObject(sb, obj, asDcf);
            foreach (var sub in obj.SubObjects.Values)
            {
                WriteSubObject(sb, obj.Index, sub, asDcf);
            }
        }
    }

    private static void WriteMainObject(StringBuilder sb, OdObject obj, bool asDcf)
    {
        sb.AppendLine($"[{obj.Index:X4}]");
        foreach (string c in obj.CommentLines) sb.AppendLine(c);
        sb.AppendLine($"ParameterName={obj.ParameterName}");

        string objTypeStr = obj.ObjectType != OdObjectType.Unknown
            ? $"0x{(byte)obj.ObjectType:X}"
            : (string.IsNullOrWhiteSpace(obj.RawObjectType) ? "0x7" : obj.RawObjectType);
        sb.AppendLine($"ObjectType={objTypeStr}");

        if (obj.SubObjects.Count > 0 || obj.ObjectType is OdObjectType.Array or OdObjectType.Record)
        {
            int subCount = obj.SubObjects.Count > 0 ? obj.SubObjects.Count : (obj.SubNumber ?? 0);
            sb.AppendLine($"SubNumber=0x{subCount:X}");
        }
        else
        {
            ushort dtCode = obj.DataType != OdDataType.Unknown ? (ushort)obj.DataType : obj.RawDataTypeCode;
            sb.AppendLine($"DataType=0x{dtCode:X4}");
            sb.AppendLine($"AccessType={CiA301Helper.ToEdsString(obj.AccessType, obj.RawAccessType)}");
            if (!string.IsNullOrEmpty(obj.DefaultValue)) sb.AppendLine($"DefaultValue={obj.DefaultValue}");
            if (asDcf && !string.IsNullOrEmpty(obj.ParameterValue)) sb.AppendLine($"ParameterValue={obj.ParameterValue}");
            else if (!asDcf && !string.IsNullOrEmpty(obj.ParameterValue)) sb.AppendLine($"ParameterValue={obj.ParameterValue}");
            if (!string.IsNullOrEmpty(obj.LowLimit)) sb.AppendLine($"LowLimit={obj.LowLimit}");
            if (!string.IsNullOrEmpty(obj.HighLimit)) sb.AppendLine($"HighLimit={obj.HighLimit}");
            if (!string.IsNullOrEmpty(obj.Denotation)) sb.AppendLine($"Denotation={obj.Denotation}");
            sb.AppendLine($"PDOMapping={(obj.PdoMapping ? 1 : 0)}");
        }

        if (obj.ObjFlags.HasValue) sb.AppendLine($"ObjFlags=0x{obj.ObjFlags.Value:X}");
        foreach (var kv in obj.ExtraKeys) sb.AppendLine($"{kv.Key}={kv.Value}");
        sb.AppendLine();
    }

    private static void WriteSubObject(StringBuilder sb, ushort parentIndex, OdSubObject sub, bool asDcf)
    {
        sb.AppendLine($"[{parentIndex:X4}sub{sub.SubIndex:X}]");
        foreach (string c in sub.CommentLines) sb.AppendLine(c);
        sb.AppendLine($"ParameterName={sub.ParameterName}");

        string objTypeStr = sub.ObjectType != OdObjectType.Unknown
            ? $"0x{(byte)sub.ObjectType:X}"
            : (string.IsNullOrWhiteSpace(sub.RawObjectType) ? "0x7" : sub.RawObjectType);
        sb.AppendLine($"ObjectType={objTypeStr}");

        ushort dtCode = sub.DataType != OdDataType.Unknown ? (ushort)sub.DataType : sub.RawDataTypeCode;
        sb.AppendLine($"DataType=0x{dtCode:X4}");
        sb.AppendLine($"AccessType={CiA301Helper.ToEdsString(sub.AccessType, sub.RawAccessType)}");
        if (!string.IsNullOrEmpty(sub.DefaultValue)) sb.AppendLine($"DefaultValue={sub.DefaultValue}");
        if (!string.IsNullOrEmpty(sub.ParameterValue)) sb.AppendLine($"ParameterValue={sub.ParameterValue}");
        if (!string.IsNullOrEmpty(sub.LowLimit)) sb.AppendLine($"LowLimit={sub.LowLimit}");
        if (!string.IsNullOrEmpty(sub.HighLimit)) sb.AppendLine($"HighLimit={sub.HighLimit}");
        if (!string.IsNullOrEmpty(sub.Denotation)) sb.AppendLine($"Denotation={sub.Denotation}");
        sb.AppendLine($"PDOMapping={(sub.PdoMapping ? 1 : 0)}");
        if (sub.ObjFlags.HasValue) sb.AppendLine($"ObjFlags=0x{sub.ObjFlags.Value:X}");
        foreach (var kv in sub.ExtraKeys) sb.AppendLine($"{kv.Key}={kv.Value}");
        sb.AppendLine();
    }
}
