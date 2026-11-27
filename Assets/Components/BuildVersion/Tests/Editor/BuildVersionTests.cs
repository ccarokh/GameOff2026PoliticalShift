using System;
using NUnit.Framework;
using Versioning;

/**
 * The version line in the main menu (#3533): hash, "dirty" and build time as in the
 * build folder name, "Editor" in the editor, nothing for missing or broken data.
 */
public class BuildVersionTests
{
    private static readonly DateTime Time = new(2026, 11, 17, 20, 30, 0);

    [Test]
    public void Format_Clean_ShowsHashAndTime()
    {
        Assert.AreEqual("8aff733 · 17.11. 20:30", BuildVersion.Format("8aff733", false, Time));
    }

    [Test]
    public void Format_Dirty_SaysSoAfterTheHash()
    {
        Assert.AreEqual("8aff733 dirty · 17.11. 20:30", BuildVersion.Format("8aff733", true, Time));
    }

    [Test]
    public void Format_PadsDayMonthHourAndMinute()
    {
        Assert.AreEqual("abc1234 · 03.01. 07:05", BuildVersion.Format("abc1234", false, new DateTime(2027, 1, 3, 7, 5, 0)));
    }

    [Test]
    public void Describe_InTheEditor_IsEditor()
    {
        Assert.AreEqual("Editor", BuildVersion.Describe(true, BuildVersion.ToJson("8aff733", false, Time)));
        Assert.AreEqual("Editor", BuildVersion.Describe(true, null));
    }

    [Test]
    public void Describe_WrittenData_RoundTrips()
    {
        Assert.AreEqual("8aff733 dirty · 17.11. 20:30", BuildVersion.Describe(false, BuildVersion.ToJson("8aff733", true, Time)));
    }

    [Test]
    public void ToJson_StampMatchesTheBuildFolderName()
    {
        // CommitBuild / PlatformBuild name the folder {time:yyyyMMdd-HHmm}_{commit}.
        StringAssert.Contains("\"Stamp\":\"20261117-2030\"", BuildVersion.ToJson("8aff733", false, Time));
        Assert.AreEqual($"{Time:yyyyMMdd-HHmm}", Time.ToString(BuildVersion.StampFormat));
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("not json")]
    [TestCase("{\"Commit\":\"\",\"Dirty\":false,\"Stamp\":\"20261117-2030\"}")]
    [TestCase("{\"Commit\":\"8aff733\",\"Dirty\":false,\"Stamp\":\"yesterday\"}")]
    public void Describe_MissingOrBrokenData_IsEmpty(string json)
    {
        Assert.AreEqual(string.Empty, BuildVersion.Describe(false, json));
    }
}
