using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;

namespace PoliticalShift.Menus
{
    /**
     * Puts a scene loaded behind the main menu to sleep and wakes it when its level starts
     * (#3636, LiveBackdrop). Asleep, the scene is only a set to be filmed: its rooms, lights,
     * figures and what merely moves (wind turbines, clouds, cars, people standing about) -
     * no game. Sleep switches off, right after the scene has loaded and before anything in
     * it starts:
     *
     * - the game's own scripts (the clock's windows, voters, guards, doors, boards, the
     *   counting ...) - they start when the level starts, after GameManager has set it up,
     *   as in a level loaded the usual way. Only the few that merely dress the set keep
     *   running (KeepsRunning);
     * - every sound (AudioSource), camera, audio listener and event system, the raycasters of
     *   its UI and every canvas drawn over the screen instead of into the world.
     *
     * Wake switches on exactly what Sleep switched off.
     */
    public sealed class SceneDormancy
    {
        /// <summary>
        /// The game's scripts that run in a sleeping scene: they only dress the set, without
        /// the game's state, without sound.
        /// </summary>
        public static IReadOnlyCollection<Type> KeepsRunning => s_KeepsRunning;

        private static readonly HashSet<Type> s_KeepsRunning = new()
        {
            typeof(PoliticalShift.Characters.CharacterAppearance),
            typeof(PoliticalShift.Characters.HelperShirt),
            typeof(PoliticalShift.Characters.GuardOutfit),
            typeof(PoliticalShift.Voters.Bystander),
            typeof(PoliticalShift.Voters.PlaygroundSwings),
            typeof(Ambience.PathMover),
            typeof(Ambience.SimpleMotion),
            typeof(SecurityCameras.BlinkingLight),
            typeof(TimeSystem.SkyDisc),
            typeof(LocalizedLabels),
        };

        private static readonly System.Reflection.Assembly s_GameAssembly = typeof(SceneDormancy).Assembly;

        private readonly List<Behaviour> m_Asleep = new();

        /// <summary>How many components Sleep switched off.</summary>
        public int Count => m_Asleep.Count;

        /// <summary>Whether <paramref name="behaviour"/> goes to sleep with its scene.</summary>
        public static bool Sleeps(Behaviour behaviour)
        {
            switch (behaviour)
            {
                case null:
                    return false;
                case AudioSource:
                case AudioListener:
                case Camera:
                case EventSystem:
                case BaseInputModule:
                case BaseRaycaster:
                    return true;
                case Canvas canvas:
                    return canvas.isRootCanvas && canvas.renderMode != RenderMode.WorldSpace;
                case MonoBehaviour:
                    Type type = behaviour.GetType();
                    return type.Assembly == s_GameAssembly && !s_KeepsRunning.Contains(type);
                default:
                    return false;
            }
        }

        /// <summary>Switches off what sleeps in <paramref name="scene"/> - inactive objects included.</summary>
        public void Sleep(Scene scene)
        {
            if (!scene.IsValid() || !scene.isLoaded)
            {
                return;
            }

            var found = new List<Behaviour>();
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                root.GetComponentsInChildren(true, found);
                foreach (Behaviour behaviour in found)
                {
                    if (behaviour.enabled && Sleeps(behaviour))
                    {
                        behaviour.enabled = false;
                        m_Asleep.Add(behaviour);
                    }
                }
            }
        }

        /// <summary>Switches on again what Sleep switched off (and what still exists).</summary>
        public void Wake()
        {
            foreach (Behaviour behaviour in m_Asleep)
            {
                if (behaviour != null)
                {
                    behaviour.enabled = true;
                }
            }

            m_Asleep.Clear();
        }
    }
}
