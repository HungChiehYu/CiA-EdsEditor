using System.IO;
using CiA.EdsEditor.Core.Models;
using CiA.EdsEditor.Core.Parsing;

namespace CiA.EdsEditor.Core.Tests;

public sealed class EdsParserTests
{
    [Fact]
    public void Parse_HexSubIndices_DoesNotCollideSubAAndSub10()
    {
        const string eds = """
            [FileInfo]
            FileName=test.eds
            EDSVersion=4.0

            [DeviceInfo]
            VendorName=Test
            ProductName=Node

            [MandatoryObjects]
            SupportedObjects=1
            1=0x2000

            [2000]
            ParameterName=ArrayTest
            ObjectType=0x8
            SubNumber=0x3

            [2000sub0]
            ParameterName=Count
            ObjectType=0x7
            DataType=0x0005
            AccessType=ro
            DefaultValue=16

            [2000subA]
            ParameterName=Entry_Hex_A
            ObjectType=0x7
            DataType=0x0006
            AccessType=rw
            DefaultValue=10

            [2000sub10]
            ParameterName=Entry_Hex_10
            ObjectType=0x7
            DataType=0x0006
            AccessType=rw
            DefaultValue=16
            """;

        var doc = EdsParser.ParseText(eds);
        Assert.True(doc.Objects.TryGetValue(0x2000, out var obj));
        Assert.Equal(3, obj!.SubObjects.Count);
        Assert.Equal("Entry_Hex_A", obj.SubObjects[0x0A].ParameterName);
        Assert.Equal("Entry_Hex_10", obj.SubObjects[0x10].ParameterName);
    }

    [Fact]
    public void Parse_NodeIdExpressionAndCobIdFlags_ParsesCorrectly()
    {
        var cob1 = CobIdInfo.Parse("$NODEID+0x180", sampleNodeId: 5);
        Assert.True(cob1.UseNodeIdOffset);
        Assert.Equal(0x180u, cob1.BaseCobId);
        Assert.Equal(0x185u, cob1.EffectiveCanId(5));
        Assert.False(cob1.IsInvalid);

        var cob2 = CobIdInfo.Parse("0x80000205", sampleNodeId: 5);
        Assert.False(cob2.UseNodeIdOffset);
        Assert.True(cob2.IsInvalid);
        Assert.Equal(0x205u, cob2.EffectiveCanId(5));

        Assert.True(ValueExpressionParser.TryEvaluateUInt64("0x200+$NODEID", 7, out ulong val, out _));
        Assert.Equal(0x207UL, val);
    }

    [Fact]
    public void Parse_CompactSubObj_ExpandsSubObjects()
    {
        const string eds = """
            [FileInfo]
            EDSVersion=4.0

            [2100]
            ParameterName=CellVoltages
            ObjectType=0x8
            DataType=0x0006
            AccessType=ro
            DefaultValue=3300
            PDOMapping=1
            CompactSubObj=3

            [2100Name]
            1=Cell1
            2=Cell2
            3=Cell3

            [2100Value]
            1=3310
            2=3320
            """;

        var doc = EdsParser.ParseText(eds);
        var obj = doc.Objects[0x2100];
        Assert.Equal(4, obj.SubObjects.Count);
        Assert.Equal("3", obj.SubObjects[0].DefaultValue);
        Assert.Equal("Cell1", obj.SubObjects[1].ParameterName);
        Assert.Equal("3310", obj.SubObjects[1].ParameterValue);
        Assert.Equal("Cell3", obj.SubObjects[3].ParameterName);
        Assert.Equal("3300", obj.SubObjects[3].DefaultValue);
        Assert.True(obj.SubObjects[2].PdoMapping);
    }

    [Fact]
    public void Parse_DcfCommissioningSpellings_BothSupported()
    {
        const string dcf = """
            [FileInfo]
            EDSVersion=4.0

            [DeviceCommissioning]
            NodeID=12
            NodeName=BatteryPack1
            Baudrate=500
            CANopenManager=1
            """;

        var doc = EdsParser.ParseText(dcf, isDcf: true);
        Assert.True(doc.IsDcf);
        Assert.True(doc.DeviceCommissioning.IsPresent);
        Assert.Equal((byte)12, doc.DeviceCommissioning.NodeId);
        Assert.Equal("BatteryPack1", doc.DeviceCommissioning.NodeName);
        Assert.Equal(500, doc.DeviceCommissioning.Baudrate);
        Assert.True(doc.DeviceCommissioning.CanOpenManager);
    }

    [Fact]
    public void Parse_RealDefaultBmsEds_PreservesCommentsAndUnknownAccessType()
    {
        const string bmsEdsPath = @"D:\myGit\WinForms-UI\CanMaster\release-portable\Resources\DefaultBms.eds";
        Assert.True(File.Exists(bmsEdsPath), $"測試檔案不存在: {bmsEdsPath}");

        var doc = EdsParser.ParseFile(bmsEdsPath);
        Assert.Equal("DEMO", doc.DeviceInfo.VendorName);
        Assert.Equal("L496", doc.DeviceInfo.ProductName);
        Assert.True(doc.Objects.ContainsKey(0x1000));
        Assert.True(doc.Objects.ContainsKey(0x1018));

        // 驗證 ;StorageLocation=RAM 註解有保留
        Assert.Contains(";StorageLocation=RAM", doc.Objects[0x1000].CommentLines);
        Assert.Equal(5, doc.Objects[0x1018].SubNumber);

        // 驗證 AccessType=UNKNOWN 保留原文供驗證器揪出
        var rpdoSub0 = doc.Objects[0x1400].SubObjects[0];
        Assert.Equal(OdAccessType.Unknown, rpdoSub0.AccessType);
        Assert.Equal("UNKNOWN", rpdoSub0.RawAccessType);
    }
}
