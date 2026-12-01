using System;
using UnityEngine;
using UnityEngine.SceneManagement;

/**
 * A level that is already loaded - or loading - in the background (#3636): the live backdrop
 * of the main menu loads the game scene behind the menu. When the menu then starts that
 * level, GameManager.LoadScene hands it over here instead of loading it again: the
 * preloaded level becomes the running one and the manager sets it up as it sets up every
 * freshly loaded level (SetUpScene), before the scene's own Start.
 *
 * There is at most one; whoever holds it registers it (Offer) and takes it back when it is
 * gone (Withdraw).
 */
public static class PreloadedLevel
{
    /// <summary>A level waiting in the background.</summary>
    public interface ILevel
    {
        /// <summary>The name of its scene.</summary>
        string SceneName { get; }

        /// <summary>
        /// Makes it the running level: <paramref name="setUp"/> is called with its scene once it
        /// is loaded and the active scene, before its objects start; then the scene that
        /// offered it goes. May happen frames later, when the level is still loading.
        /// </summary>
        void Enter(Action<Scene> setUp);
    }

    private static ILevel s_Offered;

    /// <summary>The level on offer, or null.</summary>
    public static ILevel Offered => s_Offered;

    /// <summary>Offers <paramref name="level"/> to the next LoadScene of its scene.</summary>
    public static void Offer(ILevel level)
    {
        s_Offered = level;
    }

    /// <summary>Takes the offer back - only if <paramref name="level"/> is still the one on offer.</summary>
    public static void Withdraw(ILevel level)
    {
        if (ReferenceEquals(s_Offered, level))
        {
            s_Offered = null;
        }
    }

    /// <summary>
    /// Enters the level on offer if it is the scene <paramref name="sceneName"/>: true then,
    /// and the offer is used up. False - nothing happens - for another scene or no offer.
    /// </summary>
    public static bool TryEnter(string sceneName, Action<Scene> setUp)
    {
        ILevel level = s_Offered;
        if (level is UnityEngine.Object holder && holder == null)
        {
            // Its holder was destroyed without taking the offer back.
            s_Offered = level = null;
        }

        if (level == null || string.IsNullOrEmpty(sceneName) || level.SceneName != sceneName)
        {
            return false;
        }

        s_Offered = null;
        level.Enter(setUp);
        return true;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        s_Offered = null;
    }
}
