using UnityEngine;

namespace PoliticalShift.Printing
{
    /**
     * The player's ready-made ballots (#3631): what lies in the tray of the ballot printer and
     * what he carries in his pockets. Both last beyond the day - the GameManager keeps one stock
     * for the whole campaign, the savegame writes it, a restarted day goes back to how the day
     * started (like money and purchases).
     *
     * The printer adds sheets to the tray while the game clock runs (Print), the player empties
     * the tray into his pockets (Take), and the booth and the counting table spend from the
     * pockets (TakeFromPocket / Return). A full tray stops the printer: what it was halfway
     * through is lost, the next sheet starts from nothing once there is room again.
     *
     * Plain C#, tested in PaperStockTests.
     */
    public sealed class PaperStock
    {
        /// <summary>How close to a whole sheet counts as one (float sums of many small steps fall just short).</summary>
        private const float ProgressSlack = 1e-4f;

        /// <summary>Sheets lying in the printer's tray.</summary>
        public int Tray { get; private set; }

        /// <summary>Sheets the player carries.</summary>
        public int Pocket { get; private set; }

        /// <summary>How far the next sheet is (0..1).</summary>
        public float Progress { get; private set; }

        /// <summary>Sets both piles (a loaded savegame, a restarted day); the sheet in the works starts over.</summary>
        public void Restore(int tray, int pocket)
        {
            Tray = Mathf.Max(0, tray);
            Pocket = Mathf.Max(0, pocket);
            Progress = 0f;
        }

        /// <summary>A new campaign: nothing printed, nothing carried.</summary>
        public void Reset()
        {
            Restore(0, 0);
        }

        /// <summary>The tray holds <paramref name="capacity"/> sheets or more - the printer stands still.</summary>
        public bool IsTrayFull(int capacity)
        {
            return Tray >= Mathf.Max(0, capacity);
        }

        /// <summary>
        /// Prints for <paramref name="gameHours"/> of running game time at <paramref name="perHour"/>
        /// sheets an hour into a tray of <paramref name="capacity"/>. Returns how many sheets came
        /// out. Into a full tray nothing is printed and nothing is carried over.
        /// </summary>
        public int Print(float gameHours, float perHour, int capacity)
        {
            if (gameHours <= 0f || perHour <= 0f || IsTrayFull(capacity))
            {
                if (IsTrayFull(capacity))
                {
                    Progress = 0f;
                }

                return 0;
            }

            Progress += gameHours * perHour;
            int printed = 0;

            // A hint of slack: an hour in many frames adds up to 0.99999 sheets, not 1.
            while (Progress >= 1f - ProgressSlack && Tray < capacity)
            {
                Progress = Mathf.Max(0f, Progress - 1f);
                Tray++;
                printed++;
            }

            if (IsTrayFull(capacity))
            {
                Progress = 0f;
            }

            return printed;
        }

        /// <summary>How many sheets one press at the printer would take into pockets of <paramref name="pocketCapacity"/>.</summary>
        public int Takeable(int pocketCapacity)
        {
            return Mathf.Max(0, Mathf.Min(Tray, pocketCapacity - Pocket));
        }

        /// <summary>Empties the tray into the pockets, as far as they hold. Returns how many were taken.</summary>
        public int Take(int pocketCapacity)
        {
            int taken = Takeable(pocketCapacity);
            Tray -= taken;
            Pocket += taken;
            return taken;
        }

        /// <summary>Takes up to <paramref name="count"/> sheets out of the pockets (laid on a table). Returns how many.</summary>
        public int TakeFromPocket(int count)
        {
            int taken = Mathf.Clamp(count, 0, Pocket);
            Pocket -= taken;
            return taken;
        }

        /// <summary>Puts <paramref name="count"/> unused sheets back into the pockets.</summary>
        public void Return(int count)
        {
            Pocket += Mathf.Max(0, count);
        }
    }
}
