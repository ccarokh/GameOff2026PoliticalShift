namespace PoliticalShift.Tools
{
    /**
     * Reloading a magazine (#3550): it takes Seconds, during which the gun can't shoot;
     * at the end the magazine is full again. Putting the gun away cancels it - the
     * magazine stays as it was. Plain C#, testable in EditMode.
     */
    public class WeaponReload
    {
        public WeaponReload(float seconds)
        {
            Seconds = seconds > 0f ? seconds : 0.01f;
        }

        public float Seconds { get; }

        public bool IsRunning { get; private set; }

        public float Elapsed { get; private set; }

        /// <summary>0 at the start of a reload, 1 at its end; 0 while none runs.</summary>
        public float Progress => IsRunning ? System.Math.Min(1f, Elapsed / Seconds) : 0f;

        /// <summary>Starts a reload of <paramref name="ammo"/>; false if one runs already or the magazine is full.</summary>
        public bool TryStart(WeaponAmmo ammo)
        {
            if (IsRunning || ammo == null || ammo.IsFull)
            {
                return false;
            }

            IsRunning = true;
            Elapsed = 0f;
            return true;
        }

        /// <summary>Lets <paramref name="deltaTime"/> pass; true in the step the reload ends - then <paramref name="ammo"/> is full.</summary>
        public bool Tick(float deltaTime, WeaponAmmo ammo)
        {
            if (!IsRunning)
            {
                return false;
            }

            Elapsed += deltaTime > 0f ? deltaTime : 0f;
            if (Elapsed < Seconds)
            {
                return false;
            }

            IsRunning = false;
            Elapsed = 0f;
            ammo?.Refill();
            return true;
        }

        /// <summary>Stops a running reload; the magazine stays as it was.</summary>
        public void Cancel()
        {
            IsRunning = false;
            Elapsed = 0f;
        }
    }
}
