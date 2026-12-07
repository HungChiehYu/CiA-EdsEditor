using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using CiA.EdsEditor.Core.Models;

namespace CiA.EdsEditor.Core.Parsing;

/// <summary>
/// CiA 306 EDS / DCF 標準解析器（嚴格十六進位 SubIndex、保留行註解、支援 CompactSubObj 與 DCF）
/// </summary>
public static class EdsParser
{
    private sealed class ParsedSection
    {
        public string Name { get; }
        public List<string> CommentLines { get; } = new();
        public Dictionary<string, string> KeyValues { get; } = new(StringComparer.OrdinalIgnoreCase);
        public List<KeyValuePair<string, string>> OrderedEntries { get; } = new();

        public ParsedSection(string name)
        {
            Name = name;
        }
    }

    public static EdsDocument ParseFile(string filePath)
    {
        if (!File.Exists(filePath))
            throw new FileNotFoundException($"找不到 EDS/DCF 檔案: {filePath}", filePath);

        bool isDcf = Path.GetExtension(filePath).Equals(".dcf", StringComparison.OrdinalIgnoreCase);
        string[] lines = File.ReadAllLines(filePath, Encoding.UTF8);
        var doc = ParseLines(lines, isDcf);
        doc.FilePath = filePath;
        return doc;
    }

    public static EdsDocument ParseText(string content, bool isDcf = false)
    {
        string[] lines = content.Split(["\r\n", "\r", "\n"], StringSplitOptions.None);
        return ParseLines(lines, isDcf);
    }

    public static EdsDocument ParseLines(IEnumerable<string> lines, bool isDcf = false)
    {
        var doc = new EdsDocument { IsDcf = isDcf };
        var orderedSections = new List<ParsedSection>();
        var sectionLookup = new Dictionary<string, ParsedSection>(StringComparer.OrdinalIgnoreCase);
        ParsedSection? current = null;

        foreach (string raw in lines)
        {
            string line = raw.Trim();
            if (string.IsNullOrEmpty(line)) continue;

            // 整行註解完整保留（如 ;StorageLocation=RAM）
            if (line.StartsWith(';') || line.StartsWith('#'))
            {
                if (current != null)
                    current.CommentLines.Add(line);
                else
                    doc.LeadingComments.Add(line);
                continue;
            }

            if (line.StartsWith('[') && line.EndsWith(']'))
            {
                string secName = line[1..^1].Trim();
                if (!sectionLookup.TryGetValue(secName, out current))
                {
                    current = new ParsedSection(secName);
                    sectionLookup[secName] = current;
                    orderedSections.Add(current);
                }
                continue;
            }

            if (current == null) continue;

            int eqPos = line.IndexOf('=');
            if (eqPos > 0)
            {
                string key = line[..eqPos].Trim();
                string value = line[(eqPos + 1)..].Trim();
                current.KeyValues[key] = value;
                current.OrderedEntries.Add(new KeyValuePair<string, string>(key, value));
            }
        }

        var compactNameSections = new Dictionary<ushort, ParsedSection>();
        var compactValueSections = new Dictionary<ushort, ParsedSection>();
        var compactDenotationSections = new Dictionary<ushort, ParsedSection>();

        foreach (var sec in orderedSections)
        {
            if (sec.Name.Equals("FileInfo", StringComparison.OrdinalIgnoreCase))
            {
                ParseFileInfo(sec, doc.FileInfo);
            }
            else if (sec.Name.Equals("DeviceInfo", StringComparison.OrdinalIgnoreCase))
            {
                ParseDeviceInfo(sec, doc.DeviceInfo);
            }
            else if (sec.Name.Equals("DeviceComissioning", StringComparison.OrdinalIgnoreCase) ||
                     sec.Name.Equals("DeviceCommissioning", StringComparison.OrdinalIgnoreCase))
            {
                doc.IsDcf = true;
                ParseDeviceCommissioning(sec, doc.DeviceCommissioning);
            }
            else if (sec.Name.Equals("DummyUsage", StringComparison.OrdinalIgnoreCase))
            {
                ParseDummyUsage(sec, doc.DummyUsage);
            }
            else if (sec.Name.Equals("Comments", StringComparison.OrdinalIgnoreCase))
            {
                ParseComments(sec, doc.Comments);
            }
            else if (sec.Name.Equals("MandatoryObjects", StringComparison.OrdinalIgnoreCase))
            {
                ParseObjectListSection(sec, doc.OriginalMandatoryIndices);
            }
            else if (sec.Name.Equals("OptionalObjects", StringComparison.OrdinalIgnoreCase))
            {
                ParseObjectListSection(sec, doc.OriginalOptionalIndices);
            }
            else if (sec.Name.Equals("ManufacturerObjects", StringComparison.OrdinalIgnoreCase))
            {
                ParseObjectListSection(sec, doc.OriginalManufacturerIndices);
            }
            else if (TryParseSubObjectSection(sec.Name, out ushort parentIdx, out byte subIdx))
            {
                var parent = GetOrCreateObject(doc, parentIdx);
                var sub = ParseSubObject(sec, subIdx);
                parent.SubObjects[subIdx] = sub;
            }
            else if (TryParseCompactExtensionSection(sec.Name, out ushort compactIdx, out string suffix))
            {
                if (suffix.Equals("Name", StringComparison.OrdinalIgnoreCase))
                    compactNameSections[compactIdx] = sec;
                else if (suffix.Equals("Value", StringComparison.OrdinalIgnoreCase))
                    compactValueSections[compactIdx] = sec;
                else if (suffix.Equals("Denotation", StringComparison.OrdinalIgnoreCase))
                    compactDenotationSections[compactIdx] = sec;
            }
            else if (TryParseHexUShort(sec.Name, out ushort objIdx))
            {
                var obj = GetOrCreateObject(doc, objIdx);
                PopulateMainObject(sec, obj);
            }
            else
            {
                var unknown = new RawSectionData { SectionName = sec.Name };
                unknown.CommentLines.AddRange(sec.CommentLines);
                unknown.OrderedEntries.AddRange(sec.OrderedEntries);
                doc.UnknownSections[sec.Name] = unknown;
            }
        }

        // 展開 CompactSubObj 物件為標準 SubObjects
        ApplyCompactSubObjects(doc, compactNameSections, compactValueSections, compactDenotationSections);

        return doc;
    }

    private static OdObject GetOrCreateObject(EdsDocument doc, ushort index)
    {
        if (!doc.Objects.TryGetValue(index, out var obj))
        {
            obj = new OdObject { Index = index };
            doc.Objects[index] = obj;
        }
        return obj;
    }

    private static void ParseFileInfo(ParsedSection sec, FileInfoSection target)
    {
        target.CommentLines.AddRange(sec.CommentLines);
        foreach (var kv in sec.OrderedEntries)
        {
            switch (kv.Key.ToLowerInvariant())
            {
                case "filename": target.FileName = kv.Value; break;
                case "fileversion": target.FileVersion = kv.Value; break;
                case "filerevision": target.FileRevision = kv.Value; break;
                case "edsversion": target.EdsVersion = kv.Value; break;
                case "description": target.Description = kv.Value; break;
                case "creationtime": target.CreationTime = kv.Value; break;
                case "creationdate": target.CreationDate = kv.Value; break;
                case "createdby": target.CreatedBy = kv.Value; break;
                case "modificationtime": target.ModificationTime = kv.Value; break;
                case "modificationdate": target.ModificationDate = kv.Value; break;
                case "modifiedby": target.ModifiedBy = kv.Value; break;
                case "lasteds": target.LastEds = kv.Value; break;
                default: target.ExtraKeys[kv.Key] = kv.Value; break;
            }
        }
    }

    private static void ParseDeviceInfo(ParsedSection sec, DeviceInfoSection target)
    {
        target.CommentLines.AddRange(sec.CommentLines);
        foreach (var kv in sec.OrderedEntries)
        {
            switch (kv.Key.ToLowerInvariant())
            {
                case "vendorname": target.VendorName = kv.Value; break;
                case "vendornumber": target.VendorNumber = kv.Value; break;
                case "productname": target.ProductName = kv.Value; break;
                case "productnumber": target.ProductNumber = kv.Value; break;
                case "revisionnumber": target.RevisionNumber = kv.Value; break;
                case "ordercode": target.OrderCode = kv.Value; break;
                case "baudrate_10": target.BaudRate10 = ParseBool(kv.Value); break;
                case "baudrate_20": target.BaudRate20 = ParseBool(kv.Value); break;
                case "baudrate_50": target.BaudRate50 = ParseBool(kv.Value); break;
                case "baudrate_125": target.BaudRate125 = ParseBool(kv.Value); break;
                case "baudrate_250": target.BaudRate250 = ParseBool(kv.Value); break;
                case "baudrate_500": target.BaudRate500 = ParseBool(kv.Value); break;
                case "baudrate_800": target.BaudRate800 = ParseBool(kv.Value); break;
                case "baudrate_1000": target.BaudRate1000 = ParseBool(kv.Value); break;
                case "simplebootupmaster": target.SimpleBootUpMaster = ParseBool(kv.Value); break;
                case "simplebootupslave": target.SimpleBootUpSlave = ParseBool(kv.Value); break;
                case "granularity": target.Granularity = ParseInt(kv.Value, 8); break;
                case "dynamicchannelssupported": target.DynamicChannelsSupported = ParseBool(kv.Value); break;
                case "groupmessaging": target.GroupMessaging = ParseBool(kv.Value); break;
                case "nrofRxpdo":
                case "nrofrxpdo": target.NrOfRxPdo = ParseInt(kv.Value, 0); break;
                case "nroftxpdo": target.NrOfTxPdo = ParseInt(kv.Value, 0); break;
                case "lss_supported": target.LssSupported = ParseBool(kv.Value); break;
                case "compactpdo": target.CompactPdo = ParseInt(kv.Value, 0); break;
                default: target.ExtraKeys[kv.Key] = kv.Value; break;
            }
        }
    }

    private static void ParseDeviceCommissioning(ParsedSection sec, DeviceCommissioningSection target)
    {
        target.IsPresent = true;
        target.CommentLines.AddRange(sec.CommentLines);
        foreach (var kv in sec.OrderedEntries)
        {
            switch (kv.Key.ToLowerInvariant())
            {
                case "nodeid": target.NodeId = (byte)Math.Clamp(ParseInt(kv.Value, 1), 0, 127); break;
                case "nodename": target.NodeName = kv.Value; break;
                case "baudrate": target.Baudrate = ParseInt(kv.Value, 500); break;
                case "netnumber": target.NetNumber = ParseInt(kv.Value, 0); break;
                case "networkname": target.NetworkName = kv.Value; break;
                case "canopenmanager": target.CanOpenManager = ParseBool(kv.Value); break;
                case "lss_serialnumber": target.LssSerialNumber = kv.Value; break;
                default: target.ExtraKeys[kv.Key] = kv.Value; break;
            }
        }
    }

    private static void ParseDummyUsage(ParsedSection sec, DummyUsageSection target)
    {
        target.CommentLines.AddRange(sec.CommentLines);
        target.Entries.Clear();
        foreach (var kv in sec.OrderedEntries)
        {
            if (kv.Key.StartsWith("Dummy", StringComparison.OrdinalIgnoreCase) &&
                TryParseHexUShort(kv.Key[5..], out ushort dummyIdx))
            {
                target.Entries[dummyIdx] = ParseBool(kv.Value);
            }
            else
            {
                target.ExtraKeys[kv.Key] = kv.Value;
            }
        }
    }

    private static void ParseComments(ParsedSection sec, CommentsSection target)
    {
        target.CommentLines.AddRange(sec.CommentLines);
        int lineCount = sec.KeyValues.TryGetValue("Lines", out var linesStr) ? ParseInt(linesStr, 0) : 0;

        var indexedLines = new SortedDictionary<int, string>();
        foreach (var kv in sec.OrderedEntries)
        {
            if (kv.Key.StartsWith("Line", StringComparison.OrdinalIgnoreCase) &&
                int.TryParse(kv.Key[4..], NumberStyles.Integer, CultureInfo.InvariantCulture, out int lineNo))
            {
                indexedLines[lineNo] = kv.Value;
            }
        }

        if (indexedLines.Count > 0)
        {
            foreach (var item in indexedLines) target.Lines.Add(item.Value);
        }
        else if (lineCount > 0)
        {
            for (int i = 1; i <= lineCount; i++) target.Lines.Add(string.Empty);
        }
    }

    private static void ParseObjectListSection(ParsedSection sec, List<ushort> target)
    {
        var numbered = new SortedDictionary<int, ushort>();
        foreach (var kv in sec.OrderedEntries)
        {
            if (int.TryParse(kv.Key, NumberStyles.Integer, CultureInfo.InvariantCulture, out int order) &&
                TryParseHexUShort(kv.Value, out ushort index))
            {
                numbered[order] = index;
            }
        }
        foreach (var item in numbered) target.Add(item.Value);
    }

    private static void PopulateMainObject(ParsedSection sec, OdObject obj)
    {
        obj.CommentLines.AddRange(sec.CommentLines);
        foreach (var kv in sec.OrderedEntries)
        {
            switch (kv.Key.ToLowerInvariant())
            {
                case "parametername": obj.ParameterName = kv.Value; break;
                case "objecttype":
                    obj.RawObjectType = kv.Value;
                    obj.ObjectType = ParseObjectType(kv.Value);
                    break;
                case "datatype":
                    ushort dtCode = (ushort)ParseUInt(kv.Value);
                    obj.RawDataTypeCode = dtCode;
                    obj.DataType = Enum.IsDefined(typeof(OdDataType), dtCode) ? (OdDataType)dtCode : OdDataType.Unknown;
                    break;
                case "accesstype":
                    obj.RawAccessType = kv.Value;
                    obj.AccessType = CiA301Helper.ParseAccessType(kv.Value);
                    break;
                case "defaultvalue": obj.DefaultValue = kv.Value; break;
                case "parametervalue": obj.ParameterValue = kv.Value; break;
                case "lowlimit": obj.LowLimit = kv.Value; break;
                case "highlimit": obj.HighLimit = kv.Value; break;
                case "denotation": obj.Denotation = kv.Value; break;
                case "pdomapping": obj.PdoMapping = ParseBool(kv.Value); break;
                case "objflags": obj.ObjFlags = ParseUInt(kv.Value); break;
                case "subnumber": obj.SubNumber = (int)ParseUInt(kv.Value); break;
                case "compactsubobj": obj.CompactSubObj = (int)ParseUInt(kv.Value); break;
                default: obj.ExtraKeys[kv.Key] = kv.Value; break;
            }
        }
    }

    private static OdSubObject ParseSubObject(ParsedSection sec, byte subIndex)
    {
        var sub = new OdSubObject { SubIndex = subIndex };
        sub.CommentLines.AddRange(sec.CommentLines);
        foreach (var kv in sec.OrderedEntries)
        {
            switch (kv.Key.ToLowerInvariant())
            {
                case "parametername": sub.ParameterName = kv.Value; break;
                case "objecttype":
                    sub.RawObjectType = kv.Value;
                    sub.ObjectType = ParseObjectType(kv.Value);
                    break;
                case "datatype":
                    ushort dtCode = (ushort)ParseUInt(kv.Value);
                    sub.RawDataTypeCode = dtCode;
                    sub.DataType = Enum.IsDefined(typeof(OdDataType), dtCode) ? (OdDataType)dtCode : OdDataType.Unknown;
                    break;
                case "accesstype":
                    sub.RawAccessType = kv.Value;
                    sub.AccessType = CiA301Helper.ParseAccessType(kv.Value);
                    break;
                case "defaultvalue": sub.DefaultValue = kv.Value; break;
                case "parametervalue": sub.ParameterValue = kv.Value; break;
                case "lowlimit": sub.LowLimit = kv.Value; break;
                case "highlimit": sub.HighLimit = kv.Value; break;
                case "denotation": sub.Denotation = kv.Value; break;
                case "pdomapping": sub.PdoMapping = ParseBool(kv.Value); break;
                case "objflags": sub.ObjFlags = ParseUInt(kv.Value); break;
                default: sub.ExtraKeys[kv.Key] = kv.Value; break;
            }
        }
        return sub;
    }

    private static void ApplyCompactSubObjects(
        EdsDocument doc,
        Dictionary<ushort, ParsedSection> names,
        Dictionary<ushort, ParsedSection> values,
        Dictionary<ushort, ParsedSection> denotations)
    {
        foreach (var obj in doc.Objects.Values)
        {
            if (obj.CompactSubObj is not > 0) continue;

            int count = obj.CompactSubObj.Value;
            if (!obj.SubObjects.ContainsKey(0))
            {
                obj.SubObjects[0] = new OdSubObject
                {
                    SubIndex = 0,
                    ParameterName = "NrOfEntries",
                    ObjectType = OdObjectType.Var,
                    DataType = OdDataType.Unsigned8,
                    RawDataTypeCode = (ushort)OdDataType.Unsigned8,
                    AccessType = OdAccessType.Ro,
                    RawAccessType = "ro",
                    DefaultValue = count.ToString(CultureInfo.InvariantCulture)
                };
            }

            names.TryGetValue(obj.Index, out var nameSec);
            values.TryGetValue(obj.Index, out var valueSec);
            denotations.TryGetValue(obj.Index, out var denSec);

            for (int i = 1; i <= count && i <= 255; i++)
            {
                byte subIdx = (byte)i;
                string key = i.ToString(CultureInfo.InvariantCulture);

                if (!obj.SubObjects.TryGetValue(subIdx, out var sub))
                {
                    sub = new OdSubObject
                    {
                        SubIndex = subIdx,
                        ObjectType = OdObjectType.Var,
                        DataType = obj.DataType,
                        RawDataTypeCode = obj.RawDataTypeCode,
                        AccessType = obj.AccessType,
                        RawAccessType = obj.RawAccessType,
                        DefaultValue = obj.DefaultValue,
                        LowLimit = obj.LowLimit,
                        HighLimit = obj.HighLimit,
                        PdoMapping = obj.PdoMapping,
                        ObjFlags = obj.ObjFlags,
                        ParameterName = $"{obj.ParameterName}_{i}"
                    };
                    obj.SubObjects[subIdx] = sub;
                }

                if (nameSec != null && nameSec.KeyValues.TryGetValue(key, out string? customName))
                    sub.ParameterName = customName;
                if (valueSec != null && valueSec.KeyValues.TryGetValue(key, out string? customVal))
                    sub.ParameterValue = customVal;
                if (denSec != null && denSec.KeyValues.TryGetValue(key, out string? customDen))
                    sub.Denotation = customDen;
            }
        }
    }

    private static bool TryParseSubObjectSection(string section, out ushort index, out byte subIndex)
    {
        index = 0;
        subIndex = 0;
        int subPos = section.IndexOf("sub", StringComparison.OrdinalIgnoreCase);
        if (subPos <= 0) return false;

        string idxPart = section[..subPos];
        string subPart = section[(subPos + 3)..];
        if (!TryParseHexUShort(idxPart, out index)) return false;

        // CiA 306 強制十六進位 SubIndex（例如 subA = 10, sub10 = 16）
        return byte.TryParse(subPart, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out subIndex);
    }

    private static bool TryParseCompactExtensionSection(string section, out ushort index, out string suffix)
    {
        index = 0;
        suffix = string.Empty;
        string[] suffixes = ["Name", "Value", "Denotation"];
        foreach (string s in suffixes)
        {
            if (section.Length > s.Length && section.EndsWith(s, StringComparison.OrdinalIgnoreCase))
            {
                string idxPart = section[..^s.Length];
                if (TryParseHexUShort(idxPart, out index))
                {
                    suffix = s;
                    return true;
                }
            }
        }
        return false;
    }

    private static bool TryParseHexUShort(string text, out ushort val)
    {
        val = 0;
        string s = text.Trim();
        if (s.StartsWith("0x", StringComparison.OrdinalIgnoreCase)) s = s[2..];
        else if (s.StartsWith("$", StringComparison.Ordinal)) s = s[1..];
        return s.Length > 0 && s.Length <= 4 && ushort.TryParse(s, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out val);
    }

    private static uint ParseUInt(string text)
    {
        return ValueExpressionParser.TryEvaluateUInt64(text, 0, out ulong val, out _) && val <= uint.MaxValue
            ? (uint)val
            : 0u;
    }

    private static int ParseInt(string text, int fallback)
    {
        return ValueExpressionParser.TryEvaluateInt64(text, 0, out long val, out _)
            ? (int)Math.Clamp(val, int.MinValue, int.MaxValue)
            : fallback;
    }

    private static bool ParseBool(string text)
    {
        string s = text.Trim();
        return s == "1" || s.Equals("true", StringComparison.OrdinalIgnoreCase);
    }

    private static OdObjectType ParseObjectType(string text)
    {
        uint code = ParseUInt(text);
        return code is 0 or 2 or 5 or 6 or 7 or 8 or 9
            ? (OdObjectType)(byte)code
            : OdObjectType.Unknown;
    }
}
