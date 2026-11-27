using System.Linq;
using NUnit.Framework;

/**
 * Which build folders CommitBuild cleans up. Only the selection is tested - nothing
 * on the disk is touched.
 */
public class CommitBuildTests
{
    [Test]
    public void KeepsTheNewestFive()
    {
        string[] folders =
        {
            "20261110-0900_aaaaaaa",
            "20261113-1606_a76c073",
            "20261111-1200_bbbbbbb",
            "20261112-0800_ccccccc",
            "20261109-2300_ddddddd",
            "20261112-1700_eeeeeee",
            "20261108-1000_fffffff",
        };

        string[] removed = CommitBuild.SelectBuildsToRemove(folders, 5).ToArray();

        CollectionAssert.AreEquivalent(new[] { "20261109-2300_ddddddd", "20261108-1000_fffffff" }, removed);
    }

    [Test]
    public void FiveOrFewer_RemovesNothing()
    {
        string[] folders = { "20261113-1606_a76c073", "20261112-0800_ccccccc" };

        CollectionAssert.IsEmpty(CommitBuild.SelectBuildsToRemove(folders, 5));
    }

    [Test]
    public void NeverPicksForeignFolders()
    {
        string[] folders =
        {
            "KeepMe",
            "last-build",
            "20261113-1606",
            "20261113_a76c073",
            "2026-11-13-1606_a76c073",
            "20261113-1606_A76C073",
            "20261113-1606_a76c073_old",
            "20200101-0000_aaaaaaa",
        };

        string[] removed = CommitBuild.SelectBuildsToRemove(folders, 0).ToArray();

        CollectionAssert.AreEqual(new[] { "20200101-0000_aaaaaaa" }, removed);
    }

    [Test]
    public void SecondBuildInTheSameMinute_CountsAsNewer()
    {
        string[] folders = { "20261113-1606_a76c073", "20261113-1606_a76c073-2" };

        CollectionAssert.AreEqual(new[] { "20261113-1606_a76c073" }, CommitBuild.SelectBuildsToRemove(folders, 1).ToArray());
    }
}
