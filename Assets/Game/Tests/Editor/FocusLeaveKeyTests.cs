using NUnit.Framework;
using PoliticalShift.BallotMiniGame;
using PoliticalShift.Shop;
using UnityEngine.InputSystem;

/**
 * Leaving the focus moments with Space (#3491): the shop at the upgrade computer and
 * the counting table. Esc is no leave key anywhere - in the editor and the browser it
 * frees the cursor, and the game did not capture it again afterwards.
 */
public class FocusLeaveKeyTests
{
    [Test]
    public void Shop_ClosesWithSpace_NotEsc_NorTheSubmitKey()
    {
        Assert.AreEqual(Key.Space, ShopScreen.CloseKey);
        Assert.AreNotEqual(Key.Escape, ShopScreen.CloseKey);
        Assert.AreNotEqual(Key.Enter, ShopScreen.CloseKey);
    }

    [Test]
    public void CountingTable_LeavesWithSpace_NotEsc()
    {
        Assert.AreEqual(Key.Space, CountingMiniGameController.LeaveKey);
        Assert.AreNotEqual(Key.Escape, CountingMiniGameController.LeaveKey);
    }
}
