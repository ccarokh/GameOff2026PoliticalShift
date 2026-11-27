using UnityEngine;

namespace PoliticalShift.BallotMiniGame
{
    /// <summary>
    /// Der Stapel eines Besuchs: So viele Zettel gibt die Kabine überhaupt heraus (Size).
    /// Vorbereitete Zettel (Prepared, aus der Tasche des Spielers) gehören dazu, sie kommen
    /// nicht obendrauf. Jeder Zettel in der Urne zählt (Used); liegt der letzte drin, ist der
    /// Stapel leer (IsEmpty) und der Besuch vorbei.
    ///
    /// Size 0 heißt unbegrenzt (Test-Szene des Minigames): es wird immer nachgelegt.
    ///
    /// Reiner Zustand, testbar im EditMode.
    /// </summary>
    public sealed class BallotStack
    {
        /// <summary>So viele Zettel gibt eine Kabine ohne Upgrades heraus.</summary>
        public const int DefaultSize = 5;

        /// <param name="size">Zettel des Besuchs; 0 oder weniger = unbegrenzt.</param>
        /// <param name="prepared">Davon schon fertig angekreuzt und gefaltet (höchstens size).</param>
        public BallotStack(int size, int prepared = 0)
        {
            Size = Mathf.Max(0, size);
            Prepared = IsLimited ? Mathf.Clamp(prepared, 0, Size) : Mathf.Max(0, prepared);
            // Die vorbereiteten Zettel liegen von Anfang an draußen.
            Out = Prepared;
        }

        /// <summary>Zettel dieses Besuchs insgesamt; 0 = unbegrenzt.</summary>
        public int Size { get; }

        /// <summary>Der Stapel ist begrenzt (im Spiel immer, in der Test-Szene nicht).</summary>
        public bool IsLimited => Size > 0;

        /// <summary>Vorbereitete Zettel, die zu Beginn auf dem Tisch liegen.</summary>
        public int Prepared { get; }

        /// <summary>Zettel, die in der Urne sind.</summary>
        public int Used { get; private set; }

        /// <summary>Herausgegebene Zettel, die noch nicht in der Urne sind.</summary>
        public int Out { get; private set; }

        /// <summary>So viele Zettel kann der Besuch noch in die Urne bringen (unbegrenzt: int.MaxValue).</summary>
        public int Left => IsLimited ? Mathf.Max(0, Size - Used) : int.MaxValue;

        /// <summary>
        /// Zettel, die noch auf dem Stapel liegen - also weder in der Hand noch in der Urne.
        /// Der sichtbare Stapel der Kabine ist genau so hoch (unbegrenzt: int.MaxValue).
        /// </summary>
        public int OnStack => IsLimited ? Mathf.Max(0, Size - Used - Out) : int.MaxValue;

        /// <summary>Es darf noch ein Zettel vom Stapel kommen.</summary>
        public bool CanHandOut => !IsLimited || Used + Out < Size;

        /// <summary>Der letzte Zettel des Stapels liegt in der Urne.</summary>
        public bool IsEmpty => IsLimited && Used >= Size;

        /// <summary>Gibt einen Zettel heraus; false, wenn der Stapel keinen mehr hergibt.</summary>
        public bool HandOut()
        {
            if (!CanHandOut)
            {
                return false;
            }

            Out++;
            return true;
        }

        /// <summary>Ein Zettel ist in der Urne.</summary>
        public void Use()
        {
            Used++;
            Out = Mathf.Max(0, Out - 1);
        }
    }
}
