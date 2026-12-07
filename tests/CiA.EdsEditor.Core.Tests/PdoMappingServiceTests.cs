using System.Linq;
using CiA.EdsEditor.Core.Models;
using CiA.EdsEditor.Core.Services;

namespace CiA.EdsEditor.Core.Tests;

public sealed class PdoMappingServiceTests
{
    [Fact]
    public void MappingEntry_EncodeDecode32Bit_RoundTrips()
    {
        var entry = PdoMappingEntry.FromRaw(1, 0x20000110u);
        Assert.Equal((ushort)0x2000, entry.TargetIndex);
        Assert.Equal((byte)0x01, entry.TargetSubIndex);
        Assert.Equal((byte)16, entry.BitLength);
        Assert.Equal(0x20000110u, entry.RawMappingValue);
    }

    [Fact]
    public void GetMappableCandidates_EnforcesCorrigendum3DirectionRules()
    {
        var doc = EdsTemplateFactory.CreateMinimalCiA301Template();
        doc.Objects[0x2000] = EdsTemplateFactory.CreateVar(0x2000, "RoInput", OdDataType.Unsigned16, OdAccessType.Ro, "0", pdoMapping: true);
        doc.Objects[0x2001] = EdsTemplateFactory.CreateVar(0x2001, "WoOutput", OdDataType.Unsigned16, OdAccessType.Wo, "0", pdoMapping: true);
        doc.Objects[0x2002] = EdsTemplateFactory.CreateVar(0x2002, "RwrInput", OdDataType.Unsigned16, OdAccessType.Rwr, "0", pdoMapping: true);
        doc.Objects[0x2003] = EdsTemplateFactory.CreateVar(0x2003, "RwwOutput", OdDataType.Unsigned16, OdAccessType.Rww, "0", pdoMapping: true);
        doc.Objects[0x2004] = EdsTemplateFactory.CreateVar(0x2004, "RwBoth", OdDataType.Unsigned16, OdAccessType.Rw, "0", pdoMapping: true);
        doc.Objects[0x2005] = EdsTemplateFactory.CreateVar(0x2005, "NotMappable", OdDataType.Unsigned16, OdAccessType.Rw, "0", pdoMapping: false);

        var tpdoCands = PdoMappingService.GetMappableCandidates(doc, PdoDirection.Tpdo);
        var rpdoCands = PdoMappingService.GetMappableCandidates(doc, PdoDirection.Rpdo);

        Assert.Contains(tpdoCands, c => c.Index == 0x2000); // ro
        Assert.Contains(tpdoCands, c => c.Index == 0x2002); // rwr
        Assert.Contains(tpdoCands, c => c.Index == 0x2004); // rw
        Assert.DoesNotContain(tpdoCands, c => c.Index == 0x2001); // wo not allowed in TPDO
        Assert.DoesNotContain(tpdoCands, c => c.Index == 0x2003); // rww not allowed in TPDO
        Assert.DoesNotContain(tpdoCands, c => c.Index == 0x2005); // PDOMapping=0

        Assert.Contains(rpdoCands, c => c.Index == 0x2001); // wo
        Assert.Contains(rpdoCands, c => c.Index == 0x2003); // rww
        Assert.Contains(rpdoCands, c => c.Index == 0x2004); // rw
        Assert.Contains(rpdoCands, c => c.IsDummy && c.Index == 0x0005); // Dummy UNSIGNED8
        Assert.DoesNotContain(rpdoCands, c => c.Index == 0x2000); // ro not allowed in RPDO
        Assert.DoesNotContain(rpdoCands, c => c.Index == 0x2002); // rwr not allowed in RPDO
    }

    [Fact]
    public void ApplyAndDeleteChannel_UpdatesSubObjectsAndDeviceInfoCounts()
    {
        var doc = EdsTemplateFactory.CreateMinimalCiA301Template();
        doc.Objects[0x2000] = EdsTemplateFactory.CreateVar(0x2000, "Voltage", OdDataType.Unsigned16, OdAccessType.Ro, "0", pdoMapping: true);
        doc.Objects[0x2001] = EdsTemplateFactory.CreateVar(0x2001, "Current", OdDataType.Integer16, OdAccessType.Ro, "0", pdoMapping: true);

        var tpdo2 = PdoMappingService.AddPdoChannel(doc, PdoDirection.Tpdo);
        Assert.Equal(2, tpdo2.ChannelNumber);
        Assert.Equal((ushort)0x1801, tpdo2.CommIndex);
        Assert.Equal((ushort)0x1A01, tpdo2.MappingIndex);
        Assert.Equal(0x280u, tpdo2.CobId.BaseCobId);

        tpdo2.Mappings.Add(new PdoMappingEntry { TargetIndex = 0x2000, TargetSubIndex = 0, BitLength = 16 });
        tpdo2.Mappings.Add(new PdoMappingEntry { TargetIndex = 0x2001, TargetSubIndex = 0, BitLength = 16 });
        PdoMappingService.ApplyChannelToDocument(doc, tpdo2);

        Assert.Equal("2", doc.Objects[0x1A01].SubObjects[0].DefaultValue);
        Assert.Equal("0x20000010", doc.Objects[0x1A01].SubObjects[1].DefaultValue);
        Assert.Equal("0x20010010", doc.Objects[0x1A01].SubObjects[2].DefaultValue);
        Assert.Equal(2, doc.DeviceInfo.NrOfTxPdo);

        // 縮減映射後應移除多餘 sub2
        tpdo2.Mappings.RemoveAt(1);
        PdoMappingService.ApplyChannelToDocument(doc, tpdo2);
        Assert.Equal("1", doc.Objects[0x1A01].SubObjects[0].DefaultValue);
        Assert.False(doc.Objects[0x1A01].SubObjects.ContainsKey(2));

        PdoMappingService.DeletePdoChannel(doc, PdoDirection.Tpdo, 2);
        Assert.False(doc.Objects.ContainsKey(0x1801));
        Assert.False(doc.Objects.ContainsKey(0x1A01));
        Assert.Equal(1, doc.DeviceInfo.NrOfTxPdo);
    }
}
