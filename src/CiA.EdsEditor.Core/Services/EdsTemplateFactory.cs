using System;
using System.Collections.Generic;
using System.Globalization;
using CiA.EdsEditor.Core.Models;

namespace CiA.EdsEditor.Core.Services;

/// <summary>
/// CiA 301 標準範本與常用通訊物件目錄產生器
/// </summary>
public static class EdsTemplateFactory
{
    public sealed record StandardObjectTemplate(ushort Index, string Name, Func<OdObject> Factory);

    public static IReadOnlyList<StandardObjectTemplate> StandardObjectCatalog { get; } =
    [
        new(0x1003, "Pre-defined Error Field", Create1003),
        new(0x1005, "COB-ID SYNC Message", () => CreateVar(0x1005, "COB-ID SYNC Message", OdDataType.Unsigned32, OdAccessType.Rw, "0x00000080")),
        new(0x1006, "Communication Cycle Period", () => CreateVar(0x1006, "Communication Cycle Period", OdDataType.Unsigned32, OdAccessType.Rw, "0")),
        new(0x1007, "Synchronous Window Length", () => CreateVar(0x1007, "Synchronous Window Length", OdDataType.Unsigned32, OdAccessType.Rw, "0")),
        new(0x1008, "Manufacturer Device Name", () => CreateVar(0x1008, "Manufacturer Device Name", OdDataType.VisibleString, OdAccessType.Const, "CANopen Device")),
        new(0x1009, "Manufacturer Hardware Version", () => CreateVar(0x1009, "Manufacturer Hardware Version", OdDataType.VisibleString, OdAccessType.Const, "1.0")),
        new(0x100A, "Manufacturer Software Version", () => CreateVar(0x100A, "Manufacturer Software Version", OdDataType.VisibleString, OdAccessType.Const, "1.0.0")),
        new(0x1010, "Store Parameters", Create1010),
        new(0x1011, "Restore Default Parameters", Create1011),
        new(0x1014, "COB-ID EMCY", () => CreateVar(0x1014, "COB-ID EMCY", OdDataType.Unsigned32, OdAccessType.Ro, "$NODEID+0x80")),
        new(0x1015, "Inhibit Time EMCY", () => CreateVar(0x1015, "Inhibit Time EMCY", OdDataType.Unsigned16, OdAccessType.Rw, "0")),
        new(0x1016, "Consumer Heartbeat Time", Create1016),
        new(0x1017, "Producer Heartbeat Time", () => CreateVar(0x1017, "Producer Heartbeat Time", OdDataType.Unsigned16, OdAccessType.Rw, "1000")),
        new(0x1029, "Error Behavior", Create1029),
        new(0x1200, "SDO Server Parameter", Create1200)
    ];

    /// <summary>
    /// 建立一份 0 Error 的標準 CiA 301 / 306 EDS 範本
    /// </summary>
    public static EdsDocument CreateMinimalCiA301Template()
    {
        var now = DateTime.Now;
        var doc = new EdsDocument
        {
            FileInfo =
            {
                FileName = "NewDevice.eds",
                FileVersion = "1",
                FileRevision = "0",
                EdsVersion = "4.0",
                Description = "Standard CiA 301 CANopen Device EDS",
                CreationDate = now.ToString("MM-dd-yyyy", CultureInfo.InvariantCulture),
                CreationTime = now.ToString("h:mmtt", CultureInfo.InvariantCulture),
                CreatedBy = "CiA EDS Editor",
                ModificationDate = now.ToString("MM-dd-yyyy", CultureInfo.InvariantCulture),
                ModificationTime = now.ToString("h:mmtt", CultureInfo.InvariantCulture),
                ModifiedBy = "CiA EDS Editor"
            },
            DeviceInfo =
            {
                VendorName = "Generic Vendor",
                VendorNumber = "0x00000001",
                ProductName = "Generic CANopen Node",
                ProductNumber = "0x00000001",
                RevisionNumber = "0x00010000",
                SimpleBootUpSlave = true,
                Granularity = 8,
                NrOfRxPdo = 1,
                NrOfTxPdo = 1
            }
        };

        // Mandatory: 0x1000, 0x1001, 0x1018
        doc.Objects[0x1000] = CreateVar(0x1000, "Device Type", OdDataType.Unsigned32, OdAccessType.Ro, "0x00000000");
        doc.Objects[0x1001] = CreateVar(0x1001, "Error Register", OdDataType.Unsigned8, OdAccessType.Ro, "0x00", pdoMapping: true);
        doc.Objects[0x1018] = Create1018();

        // Optional: 0x1017 Heartbeat + RPDO1 + TPDO1
        doc.Objects[0x1017] = CreateVar(0x1017, "Producer Heartbeat Time", OdDataType.Unsigned16, OdAccessType.Rw, "1000");

        // 預設 RPDO1 (0x1400 / 0x1600)
        doc.Objects[0x1400] = CreatePdoCommObject(0x1400, "RPDO communication parameter", "$NODEID+0x200", 254, isTpdo: false);
        doc.Objects[0x1600] = CreatePdoMapObject(0x1600, "RPDO mapping parameter", []);

        // 預設 TPDO1 (0x1800 / 0x1A00)，預先映射 0x1001:00 Error Register (8 bit)
        doc.Objects[0x1800] = CreatePdoCommObject(0x1800, "TPDO communication parameter", "$NODEID+0x180", 254, isTpdo: true);
        doc.Objects[0x1A00] = CreatePdoMapObject(0x1A00, "TPDO mapping parameter", [0x10010008u]);

        return doc;
    }

    public static OdObject CreateVar(
        ushort index,
        string name,
        OdDataType dataType,
        OdAccessType access,
        string defaultValue,
        bool pdoMapping = false)
    {
        return new OdObject
        {
            Index = index,
            ParameterName = name,
            ObjectType = OdObjectType.Var,
            DataType = dataType,
            RawDataTypeCode = (ushort)dataType,
            AccessType = access,
            RawAccessType = CiA301Helper.ToEdsString(access),
            DefaultValue = defaultValue,
            PdoMapping = pdoMapping
        };
    }

    public static OdObject CreatePdoCommObject(ushort index, string name, string cobId, byte transType, bool isTpdo)
    {
        var obj = new OdObject
        {
            Index = index,
            ParameterName = name,
            ObjectType = OdObjectType.Record,
            SubNumber = isTpdo ? 6 : 3
        };

        obj.SubObjects[0] = CreateSub(0, "max sub-index", OdDataType.Unsigned8, OdAccessType.Ro, isTpdo ? "5" : "2");
        obj.SubObjects[1] = CreateSub(1, isTpdo ? "COB-ID used by TPDO" : "COB-ID used by RPDO", OdDataType.Unsigned32, OdAccessType.Rw, cobId);
        obj.SubObjects[2] = CreateSub(2, "transmission type", OdDataType.Unsigned8, OdAccessType.Rw, transType.ToString(CultureInfo.InvariantCulture));
        if (isTpdo)
        {
            obj.SubObjects[3] = CreateSub(3, "inhibit time", OdDataType.Unsigned16, OdAccessType.Rw, "0");
            obj.SubObjects[4] = CreateSub(4, "compatibility entry", OdDataType.Unsigned8, OdAccessType.Rw, "0");
            obj.SubObjects[5] = CreateSub(5, "event timer", OdDataType.Unsigned16, OdAccessType.Rw, "0");
        }

        return obj;
    }

    public static OdObject CreatePdoMapObject(ushort index, string name, IReadOnlyList<uint> mappings)
    {
        var obj = new OdObject
        {
            Index = index,
            ParameterName = name,
            ObjectType = OdObjectType.Record,
            SubNumber = mappings.Count + 1
        };

        obj.SubObjects[0] = CreateSub(0, "number of mapped application objects", OdDataType.Unsigned8, OdAccessType.Rw, mappings.Count.ToString(CultureInfo.InvariantCulture));
        for (int i = 0; i < mappings.Count && i < 64; i++)
        {
            byte subIdx = (byte)(i + 1);
            obj.SubObjects[subIdx] = CreateSub(subIdx, $"mapping entry {subIdx}", OdDataType.Unsigned32, OdAccessType.Rw, $"0x{mappings[i]:X8}");
        }
        return obj;
    }

    private static OdObject Create1018()
    {
        var obj = new OdObject
        {
            Index = 0x1018,
            ParameterName = "Identity Object",
            ObjectType = OdObjectType.Record,
            SubNumber = 5
        };
        obj.SubObjects[0] = CreateSub(0, "Number of Entries", OdDataType.Unsigned8, OdAccessType.Ro, "4");
        obj.SubObjects[1] = CreateSub(1, "Vendor ID", OdDataType.Unsigned32, OdAccessType.Ro, "0x00000001");
        obj.SubObjects[2] = CreateSub(2, "Product Code", OdDataType.Unsigned32, OdAccessType.Ro, "0x00000001");
        obj.SubObjects[3] = CreateSub(3, "Revision Number", OdDataType.Unsigned32, OdAccessType.Ro, "0x00010000");
        obj.SubObjects[4] = CreateSub(4, "Serial Number", OdDataType.Unsigned32, OdAccessType.Ro, "0x00000001");
        return obj;
    }

    private static OdObject Create1003()
    {
        var obj = new OdObject { Index = 0x1003, ParameterName = "Pre-defined Error Field", ObjectType = OdObjectType.Array, SubNumber = 2 };
        obj.SubObjects[0] = CreateSub(0, "Number of Errors", OdDataType.Unsigned8, OdAccessType.Rw, "0");
        obj.SubObjects[1] = CreateSub(1, "Standard Error Field", OdDataType.Unsigned32, OdAccessType.Ro, "0");
        return obj;
    }

    private static OdObject Create1010()
    {
        var obj = new OdObject { Index = 0x1010, ParameterName = "Store Parameters", ObjectType = OdObjectType.Array, SubNumber = 2 };
        obj.SubObjects[0] = CreateSub(0, "largest sub-index supported", OdDataType.Unsigned8, OdAccessType.Ro, "1");
        obj.SubObjects[1] = CreateSub(1, "Save all parameters", OdDataType.Unsigned32, OdAccessType.Rw, "1");
        return obj;
    }

    private static OdObject Create1011()
    {
        var obj = new OdObject { Index = 0x1011, ParameterName = "Restore Default Parameters", ObjectType = OdObjectType.Array, SubNumber = 2 };
        obj.SubObjects[0] = CreateSub(0, "largest sub-index supported", OdDataType.Unsigned8, OdAccessType.Ro, "1");
        obj.SubObjects[1] = CreateSub(1, "Restore all default parameters", OdDataType.Unsigned32, OdAccessType.Rw, "1");
        return obj;
    }

    private static OdObject Create1016()
    {
        var obj = new OdObject { Index = 0x1016, ParameterName = "Consumer Heartbeat Time", ObjectType = OdObjectType.Array, SubNumber = 2 };
        obj.SubObjects[0] = CreateSub(0, "Number of Entries", OdDataType.Unsigned8, OdAccessType.Ro, "1");
        obj.SubObjects[1] = CreateSub(1, "Consumer Heartbeat Time", OdDataType.Unsigned32, OdAccessType.Rw, "0");
        return obj;
    }

    private static OdObject Create1029()
    {
        var obj = new OdObject { Index = 0x1029, ParameterName = "Error Behavior", ObjectType = OdObjectType.Array, SubNumber = 2 };
        obj.SubObjects[0] = CreateSub(0, "Number of Error Classes", OdDataType.Unsigned8, OdAccessType.Ro, "1");
        obj.SubObjects[1] = CreateSub(1, "Communication Error", OdDataType.Unsigned8, OdAccessType.Rw, "0");
        return obj;
    }

    private static OdObject Create1200()
    {
        var obj = new OdObject { Index = 0x1200, ParameterName = "SDO Server Parameter", ObjectType = OdObjectType.Record, SubNumber = 3 };
        obj.SubObjects[0] = CreateSub(0, "Number of Entries", OdDataType.Unsigned8, OdAccessType.Ro, "2");
        obj.SubObjects[1] = CreateSub(1, "COB-ID Client to Server (rx)", OdDataType.Unsigned32, OdAccessType.Ro, "$NODEID+0x600");
        obj.SubObjects[2] = CreateSub(2, "COB-ID Server to Client (tx)", OdDataType.Unsigned32, OdAccessType.Ro, "$NODEID+0x580");
        return obj;
    }

    private static OdSubObject CreateSub(byte subIndex, string name, OdDataType dt, OdAccessType access, string defVal)
    {
        return new OdSubObject
        {
            SubIndex = subIndex,
            ParameterName = name,
            ObjectType = OdObjectType.Var,
            DataType = dt,
            RawDataTypeCode = (ushort)dt,
            AccessType = access,
            RawAccessType = CiA301Helper.ToEdsString(access),
            DefaultValue = defVal
        };
    }
}
