using NUnit.Framework;

/**
 * Catalog requests of a WebGL build get the build's version (#3544), so the browser
 * cannot hand an old catalog to a new build. Bundles keep their URL - their name
 * already holds their hash, and the Unity cache finds them under that URL.
 */
public class AddressablesCacheBustingTests
{
    private const string Root = "https://games.example/PS/StreamingAssets/aa";

    [TestCase("settings.json")]
    [TestCase("catalog.bin")]
    [TestCase("catalog.hash")]
    [TestCase("catalog.json")]
    public void WithVersion_FileWithoutHash_GetsVersion(string file)
    {
        Assert.AreEqual($"{Root}/{file}?v=abc123", AddressablesCacheBusting.WithVersion($"{Root}/{file}", "abc123"));
    }

    [Test]
    public void WithVersion_Bundle_StaysAsItIs()
    {
        string url = $"{Root}/WebGL/localization-string-tables-german_assets_all_adacc411498870a329805ad5f782a384.bundle";

        Assert.AreEqual(url, AddressablesCacheBusting.WithVersion(url, "abc123"));
    }

    [Test]
    public void WithVersion_BundleWithQuery_StaysAsItIs()
    {
        string url = $"{Root}/WebGL/monoscripts.BUNDLE?x=1";

        Assert.AreEqual(url, AddressablesCacheBusting.WithVersion(url, "abc123"));
    }

    [Test]
    public void WithVersion_ExistingQuery_AppendsWithAmpersand()
    {
        Assert.AreEqual($"{Root}/catalog.bin?x=1&v=abc123", AddressablesCacheBusting.WithVersion($"{Root}/catalog.bin?x=1", "abc123"));
    }

    [Test]
    public void WithVersion_Fragment_StaysAtTheEnd()
    {
        Assert.AreEqual($"{Root}/catalog.bin?v=abc123#top", AddressablesCacheBusting.WithVersion($"{Root}/catalog.bin#top", "abc123"));
    }

    [Test]
    public void WithVersion_VersionIsEscaped()
    {
        Assert.AreEqual($"{Root}/catalog.bin?v=a%20b%26c", AddressablesCacheBusting.WithVersion($"{Root}/catalog.bin", "a b&c"));
    }

    [TestCase(null)]
    [TestCase("")]
    public void WithVersion_NoVersion_LeavesUrl(string version)
    {
        Assert.AreEqual($"{Root}/catalog.bin", AddressablesCacheBusting.WithVersion($"{Root}/catalog.bin", version));
    }

    [TestCase(null)]
    [TestCase("")]
    public void WithVersion_NoUrl_GivesItBack(string url)
    {
        Assert.AreEqual(url, AddressablesCacheBusting.WithVersion(url, "abc123"));
    }
}
