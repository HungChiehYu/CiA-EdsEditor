using System;
using System.IO;
using CiA.EdsEditor.Core.Models;
using CiA.EdsEditor.Core.Parsing;
using CiA.EdsEditor.Core.Services;

namespace CiA.EdsEditor.Core.Tests;

public sealed class EdsRoundTripTests
{
    [Fact]
    public void RoundTrip_StandardTemplate_PreservesStructureAndZeroErrors()
    {
        var original = EdsTemplateFactory.CreateMinimalCiA301Template();
        string serialized = EdsSerializer.Serialize(original);
        var reparsed = EdsParser.ParseText(serialized);

        Assert.Equal(original.DeviceInfo.VendorName, reparsed.DeviceInfo.VendorName);
        Assert.Equal(original.Objects.Count, reparsed.Objects.Count);
        Assert.Equal(original.Objects[0x1A00].SubObjects[1].DefaultValue, reparsed.Objects[0x1A00].SubObjects[1].DefaultValue);

        var issues = CiAValidator.Validate(reparsed);
        Assert.DoesNotContain(issues, i => i.Severity == ValidationSeverity.Error);
    }

    [Fact]
    public void RoundTrip_DefaultBmsEds_PreservesCommentsAndObjectsAfterEdit()
    {
        const string bmsEdsPath = @"D:\myGit\WinForms-UI\CanMaster\release-portable\Resources\DefaultBms.eds";
        var doc = EdsParser.ParseFile(bmsEdsPath);
        int originalObjCount = doc.Objects.Count;

        doc.FileInfo.ModifiedBy = "CiA.EdsEditor.Tests";
        string serialized = EdsSerializer.Serialize(doc, updateModificationTimestamp: false);
        var reparsed = EdsParser.ParseText(serialized);

        Assert.Equal(originalObjCount, reparsed.Objects.Count);
        Assert.Equal("CiA.EdsEditor.Tests", reparsed.FileInfo.ModifiedBy);
        Assert.Contains(";StorageLocation=RAM", reparsed.Objects[0x1000].CommentLines);
        Assert.Equal("UNKNOWN", reparsed.Objects[0x1400].SubObjects[0].RawAccessType);
    }

    [Fact]
    public void SaveToFileAtomic_WritesTargetWithoutLeavingTempFiles()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), $"eds_test_{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);

        try
        {
            string targetFile = Path.Combine(tempDir, "atomic_test.eds");
            var doc = EdsTemplateFactory.CreateMinimalCiA301Template();
            doc.DeviceInfo.ProductName = "AtomicSaveNode";

            EdsSerializer.SaveToFileAtomic(doc, targetFile);

            Assert.True(File.Exists(targetFile));
            Assert.Empty(Directory.GetFiles(tempDir, "*.tmp"));

            var loaded = EdsParser.ParseFile(targetFile);
            Assert.Equal("AtomicSaveNode", loaded.DeviceInfo.ProductName);
        }
        finally
        {
            if (Directory.Exists(tempDir)) Directory.Delete(tempDir, recursive: true);
        }
    }
}
