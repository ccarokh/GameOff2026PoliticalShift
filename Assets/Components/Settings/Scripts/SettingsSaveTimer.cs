namespace Settings
{
    /**
     * When a change that comes in many small steps (a volume slider being dragged) gets
     * saved: a moment after the last step, not with every one (#3500). Plain C#, so it
     * can be tested in EditMode; SettingsManager drives it with the unscaled time, so it
     * works in the pause menu as well.
     *
     * A browser does not quit an app - reloading or closing the tab just ends it - so in
     * WebGL nothing that waits for OnApplicationQuit is ever saved.
     */
    public class SettingsSaveTimer
    {
        public const float DefaultDelay = 1f;

        public SettingsSaveTimer(float delay = DefaultDelay)
        {
            Delay = delay < 0f ? 0f : delay;
        }

        /// <summary>Seconds after the last change until it is saved.</summary>
        public float Delay { get; }

        /// <summary>A change waits to be saved.</summary>
        public bool IsPending { get; private set; }

        /// <summary>When the last change came (the time passed to Changed).</summary>
        public float LastChange { get; private set; }

        /// <summary>Something changed at <paramref name="now"/>: the save moves to Delay after it.</summary>
        public void Changed(float now)
        {
            IsPending = true;
            LastChange = now;
        }

        /// <summary>Whether the pending change should be saved at <paramref name="now"/>.</summary>
        public bool IsDue(float now)
        {
            return IsPending && now - LastChange >= Delay;
        }

        /// <summary>Saved (or saved anyway, e.g. when the menu closed): nothing pending any more.</summary>
        public void Saved()
        {
            IsPending = false;
        }
    }
}
