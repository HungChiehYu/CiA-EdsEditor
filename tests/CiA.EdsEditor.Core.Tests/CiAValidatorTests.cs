using System.Linq;
using CiA.EdsEditor.Core.Models;
using CiA.EdsEditor.Core.Parsing;
using CiA.EdsEditor.Core.Services;

namespace CiA.EdsEditor.Core.Tests;

public sealed class CiAValidatorTests
{
    [Fact]
    public void Validate_StandardTemplate_HasZeroErrorsAndZeroWarnings()
    {
        var doc = EdsTemplateFactory.CreateMinimalCiA301Template();
        var issues = CiAValidator.Validate(doc);
        Assert.DoesNotContain(issues, i => i.Severity is ValidationSeverity.Error or ValidationSeverity.Warning);
    }

    [Fact]
    public void Validate_MissingMandatoryObjects_ReportsCia301_001And002()
    {
        var doc = EdsTemplateFactory.CreateMinimalCiA301Template();
        doc.Objects.Remove(0x1000);
        doc.Objects[0x1018].SubObjects.Remove(1);

        var issues = CiAValidator.Validate(doc);
        Assert.Contains(issues, i => i.RuleCode == "CIA301-001" && i.Index == 0x1000);
        Assert.Contains(issues, i => i.RuleCode == "CIA301-002" && i.Index == 0x1018);
    }

    [Fact]
    public void Validate_ObjectTypesAccessTypesAndValueBounds_ReportsExpectedRules()
    {
        var doc = EdsTemplateFactory.CreateMinimalCiA301Template();

        // CIA301-003, 004, 005
        doc.Objects[0x2000] = new OdObject
        {
            Index = 0x2000,
            ParameterName = "InvalidObj",
            ObjectType = OdObjectType.Unknown,
            RawObjectType = "0x99"
        };
        doc.Objects[0x2001] = new OdObject
        {
            Index = 0x2001,
            ParameterName = "InvalidVar",
            ObjectType = OdObjectType.Var,
            DataType = OdDataType.Unknown,
            RawDataTypeCode = 0x9999,
            AccessType = OdAccessType.Unknown,
            RawAccessType = "UNKNOWN"
        };

        // CIA301-006, 007: Record missing sub0 / wrong sub0 type / mismatch SubNumber
        var rec = new OdObject { Index = 0x2002, ParameterName = "BadRecord", ObjectType = OdObjectType.Record, SubNumber = 5 };
        rec.SubObjects[0] = new OdSubObject
        {
            SubIndex = 0,
            ParameterName = "Count",
            DataType = OdDataType.Unsigned16, // 應為 Unsigned8
            RawDataTypeCode = (ushort)OdDataType.Unsigned16,
            AccessType = OdAccessType.Ro,
            RawAccessType = "ro",
            DefaultValue = "9"
        };
        rec.SubObjects[1] = new OdSubObject
        {
            SubIndex = 1,
            ParameterName = "Item",
            DataType = OdDataType.Unsigned8,
            RawDataTypeCode = (ushort)OdDataType.Unsigned8,
            AccessType = OdAccessType.Rw,
            RawAccessType = "rw",
            DefaultValue = "300", // CIA301-008: 超出 Unsigned8 255
            LowLimit = "100",
            HighLimit = "50"      // CIA301-009: LowLimit > HighLimit
        };
        doc.Objects[0x2002] = rec;

        // 24-bit bounds check
        doc.Objects[0x2003] = new OdObject
        {
            Index = 0x2003,
            ParameterName = "Signed24OutOfRange",
            ObjectType = OdObjectType.Var,
            DataType = OdDataType.Integer24,
            RawDataTypeCode = (ushort)OdDataType.Integer24,
            AccessType = OdAccessType.Rw,
            RawAccessType = "rw",
            DefaultValue = "9000000"
        };

        var issues = CiAValidator.Validate(doc);
        Assert.Contains(issues, i => i.RuleCode == "CIA301-003" && i.Index == 0x2000);
        Assert.Contains(issues, i => i.RuleCode == "CIA301-004" && i.Index == 0x2001);
        Assert.Contains(issues, i => i.RuleCode == "CIA301-005" && i.Index == 0x2001);
        Assert.Contains(issues, i => i.RuleCode == "CIA301-006" && i.Index == 0x2002);
        Assert.Contains(issues, i => i.RuleCode == "CIA301-007" && i.Index == 0x2002);
        Assert.Contains(issues, i => i.RuleCode == "CIA301-008" && i.Index == 0x2002);
        Assert.Contains(issues, i => i.RuleCode == "CIA301-009" && i.Index == 0x2002);
        Assert.Contains(issues, i => i.RuleCode == "CIA301-008" && i.Index == 0x2003);
    }

    [Fact]
    public void Validate_PdoOverflowDirectionMismatchBitMismatchCobIdConflict_ReportsAll()
    {
        var doc = EdsTemplateFactory.CreateMinimalCiA301Template();

        // 可映射目標物件
        doc.Objects[0x2010] = EdsTemplateFactory.CreateVar(0x2010, "U32_Val", OdDataType.Unsigned32, OdAccessType.Rw, "0", pdoMapping: true);
        doc.Objects[0x2011] = EdsTemplateFactory.CreateVar(0x2011, "Wo_Val", OdDataType.Unsigned32, OdAccessType.Wo, "0", pdoMapping: true);
        doc.Objects[0x2012] = EdsTemplateFactory.CreateVar(0x2012, "NoMap_Val", OdDataType.Unsigned16, OdAccessType.Rw, "0", pdoMapping: false);
        doc.Objects[0x2013] = EdsTemplateFactory.CreateVar(0x2013, "Ro_Val", OdDataType.Unsigned16, OdAccessType.Ro, "0", pdoMapping: true);

        // TPDO1 (0x1800 / 0x1A00) 映射總長 > 64 bits，含方向錯誤 (wo->TPDO)、未允許 PDOMapping、不匹配長度、缺失目標
        doc.Objects[0x1A00] = EdsTemplateFactory.CreatePdoMapObject(0x1A00, "TPDO1 map",
        [
            0x20100020u, // 32 bit
            0x20110010u, // wo->TPDO (CIA301-013) 且 16 != 32 (CIA301-014)
            0x20120010u, // PDOMapping=0 (CIA301-012)
            0x29990010u  // 不存在 (CIA301-011) -> 合計 80 bits > 64 (CIA301-010)
        ]);

        // RPDO1 嘗試映射 ro (CIA301-013)，且 COB-ID 故意設為與 TPDO1 相同的 $NODEID+0x180 (CIA301-016)
        doc.Objects[0x1400].SubObjects[1].DefaultValue = "$NODEID+0x180";
        doc.Objects[0x1600] = EdsTemplateFactory.CreatePdoMapObject(0x1600, "RPDO1 map", [0x20130010u]);

        // 孤立 RPDO2 Comm 無 Mapping (CIA301-015)
        doc.Objects[0x1401] = EdsTemplateFactory.CreatePdoCommObject(0x1401, "Orphan RPDO2", "0x80000300", 254, isTpdo: false);

        var issues = CiAValidator.Validate(doc);
        Assert.Contains(issues, i => i.RuleCode == "CIA301-010");
        Assert.Contains(issues, i => i.RuleCode == "CIA301-011");
        Assert.Contains(issues, i => i.RuleCode == "CIA301-012");
        Assert.Contains(issues, i => i.RuleCode == "CIA301-013" && i.Index == 0x1A00);
        Assert.Contains(issues, i => i.RuleCode == "CIA301-013" && i.Index == 0x1600);
        Assert.Contains(issues, i => i.RuleCode == "CIA301-014");
        Assert.Contains(issues, i => i.RuleCode == "CIA301-015" && i.Index == 0x1401);
        Assert.Contains(issues, i => i.RuleCode == "CIA301-016");
    }

    [Fact]
    public void Validate_DefaultBmsEds_DetectsUnknownAccessTypes()
    {
        const string bmsEdsPath = @"D:\myGit\WinForms-UI\CanMaster\release-portable\Resources\DefaultBms.eds";
        var doc = EdsParser.ParseFile(bmsEdsPath);
        var issues = CiAValidator.Validate(doc);

        Assert.Contains(issues, i => i.RuleCode == "CIA301-005" && i.Severity == ValidationSeverity.Error);
    }

    [Fact]
    public void SyncSubIndexCount_OnAddAndDeleteSubObjects_KeepsSub0AndValidatorInSync()
    {
        var doc = EdsTemplateFactory.CreateMinimalCiA301Template();
        var rec = new OdObject
        {
            Index = 0x2100,
            ParameterName = "CellModule",
            ObjectType = OdObjectType.Record
        };
        rec.SubObjects[0] = new OdSubObject
        {
            SubIndex = 0,
            ParameterName = "Number of Entries",
            DataType = OdDataType.Unsigned8,
            RawDataTypeCode = (ushort)OdDataType.Unsigned8,
            AccessType = OdAccessType.Ro,
            RawAccessType = "ro",
            DefaultValue = "0x01",
            ParameterValue = "0x01"
        };
        rec.SubObjects[1] = new OdSubObject
        {
            SubIndex = 1,
            ParameterName = "Cell1",
            DataType = OdDataType.Unsigned16,
            RawDataTypeCode = (ushort)OdDataType.Unsigned16,
            AccessType = OdAccessType.Ro,
            RawAccessType = "ro",
            DefaultValue = "3300"
        };
        // 加入 0xFF 保留子索引不應計入最高子索引
        rec.SubObjects[255] = new OdSubObject
        {
            SubIndex = 255,
            ParameterName = "StructureInfo",
            DataType = OdDataType.Unsigned32,
            RawDataTypeCode = (ushort)OdDataType.Unsigned32,
            AccessType = OdAccessType.Const,
            RawAccessType = "const",
            DefaultValue = "0"
        };
        doc.Objects[0x2100] = rec;

        // 模擬新增 sub2 與 sub3 後自動同步
        rec.SubObjects[2] = new OdSubObject
        {
            SubIndex = 2,
            ParameterName = "Cell2",
            DataType = OdDataType.Unsigned16,
            RawDataTypeCode = (ushort)OdDataType.Unsigned16,
            AccessType = OdAccessType.Ro,
            RawAccessType = "ro",
            DefaultValue = "3310"
        };
        rec.SyncSubIndexCount(ensureSub0: true);

        Assert.Equal("0x02", rec.SubObjects[0].DefaultValue);
        Assert.Equal("0x02", rec.SubObjects[0].ParameterValue);
        Assert.Equal(4, rec.SubNumber);
        Assert.DoesNotContain(CiAValidator.Validate(doc), i => i.RuleCode == "CIA301-007" && i.Index == 0x2100);

        // 模擬刪除 sub2 後自動遞減
        rec.SubObjects.Remove(2);
        rec.SyncSubIndexCount(ensureSub0: false);

        Assert.Equal("0x01", rec.SubObjects[0].DefaultValue);
        Assert.Equal("0x01", rec.SubObjects[0].ParameterValue);
        Assert.Equal(3, rec.SubNumber);
        Assert.DoesNotContain(CiAValidator.Validate(doc), i => i.RuleCode == "CIA301-007" && i.Index == 0x2100);
    }

    [Fact]
    public void SyncSubIndexCount_WhenSub0Missing_CreatesDecimalSub0()
    {
        var rec = new OdObject
        {
            Index = 0x2200,
            ParameterName = "NoSub0Yet",
            ObjectType = OdObjectType.Array
        };
        rec.SubObjects[1] = new OdSubObject { SubIndex = 1, ParameterName = "Item1" };
        rec.SubObjects[2] = new OdSubObject { SubIndex = 2, ParameterName = "Item2" };

        rec.SyncSubIndexCount(ensureSub0: true);

        Assert.True(rec.SubObjects.ContainsKey(0));
        Assert.Equal(OdDataType.Unsigned8, rec.SubObjects[0].DataType);
        Assert.Equal("2", rec.SubObjects[0].DefaultValue);
        Assert.Equal(3, rec.SubNumber);
    }
}
