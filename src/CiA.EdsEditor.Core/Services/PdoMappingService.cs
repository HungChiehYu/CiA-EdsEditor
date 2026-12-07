using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using CiA.EdsEditor.Core.Models;
using CiA.EdsEditor.Core.Parsing;

namespace CiA.EdsEditor.Core.Services;

/// <summary>
/// OD ↔ PDO 雙向同步、候選物件篩選與通道管理工具
/// </summary>
public static class PdoMappingService
{
    public static List<PdoChannelModel> ExtractChannels(EdsDocument doc, byte sampleNodeId = 1)
    {
        var result = new List<PdoChannelModel>();

        var rpdoOffsets = new SortedSet<int>();
        var tpdoOffsets = new SortedSet<int>();

        foreach (ushort idx in doc.Objects.Keys)
        {
            if (idx is >= 0x1400 and <= 0x15FF) rpdoOffsets.Add(idx - 0x1400);
            else if (idx is >= 0x1600 and <= 0x17FF) rpdoOffsets.Add(idx - 0x1600);
            else if (idx is >= 0x1800 and <= 0x19FF) tpdoOffsets.Add(idx - 0x1800);
            else if (idx is >= 0x1A00 and <= 0x1BFF) tpdoOffsets.Add(idx - 0x1A00);
        }

        foreach (int offset in rpdoOffsets)
        {
            result.Add(BuildChannel(doc, PdoDirection.Rpdo, offset, (ushort)(0x1400 + offset), (ushort)(0x1600 + offset), sampleNodeId));
        }

        foreach (int offset in tpdoOffsets)
        {
            result.Add(BuildChannel(doc, PdoDirection.Tpdo, offset, (ushort)(0x1800 + offset), (ushort)(0x1A00 + offset), sampleNodeId));
        }

        return result;
    }

    private static PdoChannelModel BuildChannel(
        EdsDocument doc,
        PdoDirection direction,
        int offset,
        ushort commIndex,
        ushort mapIndex,
        byte sampleNodeId)
    {
        bool hasComm = doc.Objects.TryGetValue(commIndex, out var commObj);
        bool hasMap = doc.Objects.TryGetValue(mapIndex, out var mapObj);

        var model = new PdoChannelModel
        {
            Direction = direction,
            ChannelNumber = offset + 1,
            CommIndex = commIndex,
            MappingIndex = mapIndex,
            HasCommObject = hasComm,
            HasMappingObject = hasMap
        };

        if (commObj != null)
        {
            if (commObj.SubObjects.TryGetValue(1, out var sub1))
                model.CobId = CobIdInfo.Parse(GetEffectiveValue(sub1), sampleNodeId);
            if (commObj.SubObjects.TryGetValue(2, out var sub2) &&
                ValueExpressionParser.TryEvaluateUInt64(GetEffectiveValue(sub2), sampleNodeId, out ulong tt, out _))
                model.TransmissionType = (byte)Math.Min(tt, 255);
            if (commObj.SubObjects.TryGetValue(3, out var sub3) &&
                ValueExpressionParser.TryEvaluateUInt64(GetEffectiveValue(sub3), sampleNodeId, out ulong inh, out _))
                model.InhibitTime = (ushort)Math.Min(inh, ushort.MaxValue);
            if (commObj.SubObjects.TryGetValue(5, out var sub5) &&
                ValueExpressionParser.TryEvaluateUInt64(GetEffectiveValue(sub5), sampleNodeId, out ulong evt, out _))
                model.EventTimer = (ushort)Math.Min(evt, ushort.MaxValue);
            if (commObj.SubObjects.TryGetValue(6, out var sub6) &&
                ValueExpressionParser.TryEvaluateUInt64(GetEffectiveValue(sub6), sampleNodeId, out ulong ssv, out _))
                model.SyncStartValue = (byte)Math.Min(ssv, 255);
        }

        if (mapObj != null)
        {
            int declaredCount = 0;
            if (mapObj.SubObjects.TryGetValue(0, out var sub0) &&
                ValueExpressionParser.TryEvaluateUInt64(GetEffectiveValue(sub0), sampleNodeId, out ulong cnt, out _))
            {
                declaredCount = (int)Math.Min(cnt, 64);
            }

            foreach (var kv in mapObj.SubObjects)
            {
                if (kv.Key == 0) continue;
                if (declaredCount > 0 && kv.Key > declaredCount) continue;

                if (ValueExpressionParser.TryEvaluateUInt64(GetEffectiveValue(kv.Value), sampleNodeId, out ulong rawMap, out _))
                {
                    var entry = PdoMappingEntry.FromRaw(kv.Key, (uint)rawMap);
                    entry.TargetName = ResolveTargetName(doc, entry.TargetIndex, entry.TargetSubIndex);
                    model.Mappings.Add(entry);
                }
            }
        }

        return model;
    }

    /// <summary>
    /// 將編輯後的 PDO 通道組態寫回 EdsDocument，並清理多餘舊映射子項與更新 DeviceInfo PDO 計數
    /// </summary>
    public static void ApplyChannelToDocument(EdsDocument doc, PdoChannelModel channel)
    {
        bool isTpdo = channel.Direction == PdoDirection.Tpdo;
        string prefix = isTpdo ? "TPDO" : "RPDO";

        if (!doc.Objects.TryGetValue(channel.CommIndex, out var commObj))
        {
            commObj = EdsTemplateFactory.CreatePdoCommObject(
                channel.CommIndex,
                $"{prefix} communication parameter",
                channel.CobId.FormatEdsValue(),
                channel.TransmissionType,
                isTpdo);
            doc.Objects[channel.CommIndex] = commObj;
        }

        EnsureSub(commObj, 0, "max sub-index", OdDataType.Unsigned8, OdAccessType.Ro)
            .DefaultValue = isTpdo ? (channel.SyncStartValue > 0 ? "6" : "5") : "2";

        EnsureSub(commObj, 1, $"COB-ID used by {prefix}", OdDataType.Unsigned32, OdAccessType.Rw)
            .DefaultValue = channel.CobId.FormatEdsValue();

        EnsureSub(commObj, 2, "transmission type", OdDataType.Unsigned8, OdAccessType.Rw)
            .DefaultValue = channel.TransmissionType.ToString(CultureInfo.InvariantCulture);

        if (isTpdo)
        {
            EnsureSub(commObj, 3, "inhibit time", OdDataType.Unsigned16, OdAccessType.Rw)
                .DefaultValue = channel.InhibitTime.ToString(CultureInfo.InvariantCulture);
            EnsureSub(commObj, 4, "compatibility entry", OdDataType.Unsigned8, OdAccessType.Rw)
                .DefaultValue = "0";
            EnsureSub(commObj, 5, "event timer", OdDataType.Unsigned16, OdAccessType.Rw)
                .DefaultValue = channel.EventTimer.ToString(CultureInfo.InvariantCulture);
            if (channel.SyncStartValue > 0 || commObj.SubObjects.ContainsKey(6))
            {
                EnsureSub(commObj, 6, "SYNC start value", OdDataType.Unsigned8, OdAccessType.Rw)
                    .DefaultValue = channel.SyncStartValue.ToString(CultureInfo.InvariantCulture);
            }
        }

        commObj.SubNumber = commObj.SubObjects.Count;

        if (!doc.Objects.TryGetValue(channel.MappingIndex, out var mapObj))
        {
            mapObj = EdsTemplateFactory.CreatePdoMapObject(channel.MappingIndex, $"{prefix} mapping parameter", []);
            doc.Objects[channel.MappingIndex] = mapObj;
        }

        // 移除大於新數量的舊映射 SubIndex
        int newCount = Math.Min(channel.Mappings.Count, 64);
        var toRemove = mapObj.SubObjects.Keys.Where(k => k > newCount).ToList();
        foreach (byte k in toRemove) mapObj.SubObjects.Remove(k);

        EnsureSub(mapObj, 0, "number of mapped application objects", OdDataType.Unsigned8, OdAccessType.Rw)
            .DefaultValue = newCount.ToString(CultureInfo.InvariantCulture);

        for (int i = 0; i < newCount; i++)
        {
            byte subIdx = (byte)(i + 1);
            var entry = channel.Mappings[i];
            entry.MappingSubIndex = subIdx;

            var sub = EnsureSub(mapObj, subIdx, $"mapping entry {subIdx}", OdDataType.Unsigned32, OdAccessType.Rw);
            sub.DefaultValue = entry.FormatEdsHex();
        }
        mapObj.SubNumber = mapObj.SubObjects.Count;

        SyncDeviceInfoPdoCounts(doc);
    }

    public static PdoChannelModel AddPdoChannel(EdsDocument doc, PdoDirection direction)
    {
        ushort commBase = direction == PdoDirection.Rpdo ? (ushort)0x1400 : (ushort)0x1800;
        ushort mapBase = direction == PdoDirection.Rpdo ? (ushort)0x1600 : (ushort)0x1A00;

        int freeOffset = -1;
        for (int offset = 0; offset < 512; offset++)
        {
            if (!doc.Objects.ContainsKey((ushort)(commBase + offset)) &&
                !doc.Objects.ContainsKey((ushort)(mapBase + offset)))
            {
                freeOffset = offset;
                break;
            }
        }

        if (freeOffset < 0)
            throw new InvalidOperationException("已達 CiA 301 最大 512 組 PDO 通道上限。");

        ushort commIdx = (ushort)(commBase + freeOffset);
        ushort mapIdx = (ushort)(mapBase + freeOffset);

        var cob = new CobIdInfo();
        if (freeOffset < 4)
        {
            // CiA 301 §7.3.3 Table 38/39 Pre-defined connection set
            uint baseCan = direction == PdoDirection.Rpdo
                ? (uint)(0x200 + freeOffset * 0x100)
                : (uint)(0x180 + freeOffset * 0x100);
            cob.UseNodeIdOffset = true;
            cob.BaseCobId = baseCan;
            cob.IsInvalid = false;
        }
        else
        {
            cob.UseNodeIdOffset = false;
            cob.BaseCobId = 0;
            cob.IsInvalid = true;
        }

        var channel = new PdoChannelModel
        {
            Direction = direction,
            ChannelNumber = freeOffset + 1,
            CommIndex = commIdx,
            MappingIndex = mapIdx,
            HasCommObject = true,
            HasMappingObject = true,
            CobId = cob,
            TransmissionType = 254
        };

        ApplyChannelToDocument(doc, channel);
        return channel;
    }

    public static void DeletePdoChannel(EdsDocument doc, PdoDirection direction, int channelNumber)
    {
        int offset = channelNumber - 1;
        if (offset < 0 || offset >= 512) return;

        ushort commIdx = (ushort)((direction == PdoDirection.Rpdo ? 0x1400 : 0x1800) + offset);
        ushort mapIdx = (ushort)((direction == PdoDirection.Rpdo ? 0x1600 : 0x1A00) + offset);

        doc.Objects.Remove(commIdx);
        doc.Objects.Remove(mapIdx);
        SyncDeviceInfoPdoCounts(doc);
    }

    /// <summary>
    /// 依據方向與 PDOMapping 屬性取得合法候選項目（包含啟用中的 Dummy 填補項目）
    /// </summary>
    public static List<PdoCandidateItem> GetMappableCandidates(EdsDocument doc, PdoDirection direction)
    {
        var list = new List<PdoCandidateItem>();

        foreach (var obj in doc.Objects.Values)
        {
            // 排除 PDO Comm/Mapping 本身與通訊保留區
            if (obj.Index is >= 0x1400 and <= 0x1BFF) continue;

            if (obj.SubObjects.Count > 0)
            {
                foreach (var sub in obj.SubObjects.Values)
                {
                    if (!sub.PdoMapping) continue;
                    if (!IsAccessCompatible(sub.AccessType, direction)) continue;

                    int bits = CiA301Helper.GetBitLength(sub.DataType);
                    if (bits <= 0) bits = 8;

                    list.Add(new PdoCandidateItem
                    {
                        Index = obj.Index,
                        SubIndex = sub.SubIndex,
                        Name = $"{obj.ParameterName} / {sub.ParameterName}",
                        DataType = sub.DataType,
                        AccessType = sub.AccessType,
                        DefaultBitLength = (byte)Math.Min(bits, 64),
                        IsDummy = false
                    });
                }
            }
            else if (obj.ObjectType == OdObjectType.Var && obj.PdoMapping && IsAccessCompatible(obj.AccessType, direction))
            {
                int bits = CiA301Helper.GetBitLength(obj.DataType);
                if (bits <= 0) bits = 8;

                list.Add(new PdoCandidateItem
                {
                    Index = obj.Index,
                    SubIndex = 0,
                    Name = obj.ParameterName,
                    DataType = obj.DataType,
                    AccessType = obj.AccessType,
                    DefaultBitLength = (byte)Math.Min(bits, 64),
                    IsDummy = false
                });
            }
        }

        // RPDO 允許使用 DummyUsage 填補未使用的 bit/byte
        if (direction == PdoDirection.Rpdo)
        {
            foreach (var dummy in doc.DummyUsage.Entries)
            {
                if (!dummy.Value || !CiA301Helper.IsDummyMappableType(dummy.Key)) continue;
                var dt = (OdDataType)dummy.Key;
                int bits = CiA301Helper.GetBitLength(dt);
                if (bits <= 0) bits = 8;

                list.Add(new PdoCandidateItem
                {
                    Index = dummy.Key,
                    SubIndex = 0,
                    Name = $"Dummy {CiA301Helper.GetDataTypeDisplayName(dt)}",
                    DataType = dt,
                    AccessType = OdAccessType.Wo,
                    DefaultBitLength = (byte)bits,
                    IsDummy = true
                });
            }
        }

        return list;
    }

    public static void SyncDeviceInfoPdoCounts(EdsDocument doc)
    {
        doc.DeviceInfo.NrOfRxPdo = doc.Objects.Keys.Count(k => k is >= 0x1400 and <= 0x15FF);
        doc.DeviceInfo.NrOfTxPdo = doc.Objects.Keys.Count(k => k is >= 0x1800 and <= 0x19FF);
    }

    private static bool IsAccessCompatible(OdAccessType access, PdoDirection direction) => direction == PdoDirection.Rpdo
        ? CiA301Helper.CanMapToRpdo(access)
        : CiA301Helper.CanMapToTpdo(access);

    private static string ResolveTargetName(EdsDocument doc, ushort index, byte subIndex)
    {
        if (CiA301Helper.IsDummyMappableType(index) && subIndex == 0)
            return $"Dummy {CiA301Helper.GetDataTypeDisplayName((OdDataType)index)}";

        if (!doc.TryGetEntry(index, subIndex, out var parent, out var sub))
            return "(Missing Object)";

        return sub != null ? $"{parent!.ParameterName} / {sub.ParameterName}" : parent!.ParameterName;
    }

    private static string GetEffectiveValue(OdSubObject sub) =>
        !string.IsNullOrWhiteSpace(sub.ParameterValue) ? sub.ParameterValue : sub.DefaultValue;

    private static OdSubObject EnsureSub(OdObject parent, byte subIndex, string defaultName, OdDataType dt, OdAccessType access)
    {
        if (!parent.SubObjects.TryGetValue(subIndex, out var sub))
        {
            sub = new OdSubObject
            {
                SubIndex = subIndex,
                ParameterName = defaultName,
                ObjectType = OdObjectType.Var,
                DataType = dt,
                RawDataTypeCode = (ushort)dt,
                AccessType = access,
                RawAccessType = CiA301Helper.ToEdsString(access)
            };
            parent.SubObjects[subIndex] = sub;
        }
        else
        {
            sub.DataType = dt;
            sub.RawDataTypeCode = (ushort)dt;
            if (sub.AccessType == OdAccessType.Unknown)
            {
                sub.AccessType = access;
                sub.RawAccessType = CiA301Helper.ToEdsString(access);
            }
        }
        return sub;
    }
}
