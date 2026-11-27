using UnityEngine;

namespace PoliticalShift.Guard
{
    /**
     * The values of the distractions (#3567). For now one: the egg in the microwave of the guard
     * room - how long it cooks before it pops, how long cleaning it up keeps the election
     * supervisor busy, what being seen at it costs.
     *
     * Assigned on the Microwave; without an asset the built-in defaults are used (CreateDefault).
     */
    [CreateAssetMenu(fileName = "DistractionSettings", menuName = "Political Shift/Distraction Settings")]
    public class DistractionSettings : ScriptableObject
    {
        [Header("Egg in the microwave")]
        [Tooltip("Real seconds the egg cooks before it pops: the player's time to get out of the guard room.")]
        [Min(0.5f)]
        [SerializeField]
        private float m_EggCountdownSeconds = 6f;

        [Tooltip("Game minutes the election supervisor is busy at the microwave once he got there (about 15 s real time at 2 game minutes a second).")]
        [Min(0f)]
        [SerializeField]
        private float m_EggBusyGameMinutes = 30f;

        [Tooltip("Suspicion for being seen putting an egg in, or in the guard room while he cleans up. 0 = what any catch costs (CountingSettings.SuspicionPerCatch).")]
        [Min(0)]
        [SerializeField]
        private int m_SeenSuspicion;

        [Tooltip("How close (m) to the microwave the player counts as in the guard room while the supervisor deals with it.")]
        [Min(0.5f)]
        [SerializeField]
        private float m_GuardRoomRadius = 5f;

        public float EggCountdownSeconds => m_EggCountdownSeconds;
        public float EggBusyGameMinutes => m_EggBusyGameMinutes;
        public int SeenSuspicion => m_SeenSuspicion;
        public float GuardRoomRadius => m_GuardRoomRadius;

        public static DistractionSettings CreateDefault()
        {
            var settings = CreateInstance<DistractionSettings>();
            settings.name = "DistractionSettings (default)";
            return settings;
        }
    }
}
