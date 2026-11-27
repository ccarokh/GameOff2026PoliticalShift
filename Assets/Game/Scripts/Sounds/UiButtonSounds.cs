using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace PoliticalShift.Sounds
{
    /**
     * Puts a UiButtonSound on every uGUI Button (#3594): the menus are built in scenes and in
     * code (the shop, the end screen), so it looks again after every scene load and every
     * ScanSeconds (unscaled, the pause included). Lives across scenes; plays the click of the
     * frame at its end.
     */
    public class UiButtonSounds : MonoBehaviour
    {
        /// <summary>Seconds (unscaled) between two looks for new buttons.</summary>
        public const float ScanSeconds = 0.25f;

        private static UiButtonSounds s_Instance;
        private static bool s_ClickPending;

        private readonly List<Button> m_Found = new();
        private float m_NextScan;

        /// <summary>A button was pressed: one click at the end of this frame, unless a till or a "nope" came first.</summary>
        public static void ClickAtEndOfFrame()
        {
            s_ClickPending = true;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void CreateInstance()
        {
            if (s_Instance != null)
            {
                return;
            }

            var holder = new GameObject("Button Sounds");
            DontDestroyOnLoad(holder);
            s_Instance = holder.AddComponent<UiButtonSounds>();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            s_Instance = null;
            s_ClickPending = false;
        }

        private void OnEnable()
        {
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        private void OnDisable()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            Scan();
        }

        private void Update()
        {
            if (Time.unscaledTime >= m_NextScan)
            {
                m_NextScan = Time.unscaledTime + ScanSeconds;
                Scan();
            }
        }

        private void LateUpdate()
        {
            if (s_ClickPending)
            {
                s_ClickPending = false;
                Sfx.PlayUi(SfxSound.UiClick);
            }
        }

        /// <summary>A UiButtonSound on every button that has none yet, the hidden ones included.</summary>
        public void Scan()
        {
            m_Found.Clear();
            m_Found.AddRange(FindObjectsByType<Button>(FindObjectsInactive.Include, FindObjectsSortMode.None));
            foreach (Button button in m_Found)
            {
                if (button != null && !button.TryGetComponent<UiButtonSound>(out _))
                {
                    button.gameObject.AddComponent<UiButtonSound>();
                }
            }
        }
    }
}
