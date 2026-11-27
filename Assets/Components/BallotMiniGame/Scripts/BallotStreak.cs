using UnityEngine;

namespace PoliticalShift.BallotMiniGame
{
    /// <summary>
    /// Die Serie in der Wahlkabine: Jede eigene gültige Stimme startet ein Zeitfenster
    /// (Window). Kommt die nächste, bevor es abläuft, wächst die Serie - und mit ihr der
    /// Multiplikator: ×1, dann je Step mehr, höchstens MaxMultiplier. Läuft das Fenster ab
    /// oder kommt eine Stimme für jemand anderen, ist die Serie weg - der höchste erreichte
    /// Multiplikator (BestMultiplier) bleibt aber. Ein ungültiger Zettel ist neutral (#3529):
    /// er trägt die Serie nicht weiter und reißt sie nicht ab, das Fenster läuft einfach weiter
    /// (EffectOf).
    ///
    /// Abgerechnet wird am Ende des Besuchs: Der beste Multiplikator gilt für ALLE eigenen
    /// Stimmen des Besuchs (RewardUnits = OwnVotes × BestMultiplier) - das Spiel macht daraus
    /// Geld.
    ///
    /// Reiner Zustand, Zeit kommt von außen (Tick), testbar im EditMode.
    /// </summary>
    public sealed class BallotStreak
    {
        /// <summary>Was ein eingeworfener Zettel mit der Serie macht.</summary>
        public enum Effect
        {
            /// <summary>Eine eigene gültige Stimme: die Serie wächst (Hit).</summary>
            Hit,

            /// <summary>Eine gültige Stimme für jemand anderen: die Serie ist weg (Break).</summary>
            Break,

            /// <summary>Ein ungültiger Zettel: nichts - das Zeitfenster läuft weiter (#3529).</summary>
            None,
        }

        public const float DefaultWindow = 2.5f;
        public const float DefaultStep = 0.25f;
        public const float DefaultMaxMultiplier = 2f;

        public BallotStreak(float window = DefaultWindow, float step = DefaultStep, float maxMultiplier = DefaultMaxMultiplier)
        {
            Window = Mathf.Max(0.01f, window);
            Step = Mathf.Max(0f, step);
            MaxMultiplier = Mathf.Max(1f, maxMultiplier);
        }

        public float Window { get; set; }

        public float Step { get; set; }

        public float MaxMultiplier { get; set; }

        /// <summary>Eigene gültige Stimmen in Folge (0 = keine Serie).</summary>
        public int Count { get; private set; }

        /// <summary>Der Multiplikator der letzten Stimme der Serie (×1 ohne Serie).</summary>
        public float Multiplier => Count <= 0 ? 1f : MultiplierFor(Count);

        /// <summary>Was die nächste Stimme bekäme, wenn sie rechtzeitig kommt.</summary>
        public float NextMultiplier => MultiplierFor(Count + 1);

        /// <summary>Sekunden, bis die Serie reißt (0 = keine).</summary>
        public float TimeLeft { get; private set; }

        /// <summary>Wie voll das Zeitfenster noch ist (1 = gerade getroffen, 0 = abgelaufen).</summary>
        public float Remaining01 => Count > 0 ? Mathf.Clamp01(TimeLeft / Window) : 0f;

        /// <summary>
        /// Was die eigenen Stimmen dieses Besuchs wert sind: alle mit dem besten Multiplikator,
        /// den die Serie erreicht hat (8 Stimmen × 2 = 16).
        /// </summary>
        public float RewardUnits => OwnVotes * BestMultiplier;

        /// <summary>Eigene gültige Stimmen dieses Besuchs (auch außerhalb einer Serie).</summary>
        public int OwnVotes { get; private set; }

        /// <summary>Die längste Serie dieses Besuchs.</summary>
        public int Best { get; private set; }

        /// <summary>Der höchste Multiplikator dieses Besuchs - er gilt am Ende für alle eigenen Stimmen (×1 ohne Serie).</summary>
        public float BestMultiplier => MultiplierFor(Best);

        /// <summary>Der Multiplikator der n-ten Stimme in Folge.</summary>
        public float MultiplierFor(int count) => Mathf.Min(MaxMultiplier, 1f + Step * Mathf.Max(0, count - 1));

        /// <summary>Eine eigene gültige Stimme: die Serie wächst (oder beginnt neu). Gibt ihren Multiplikator zurück.</summary>
        public float Hit()
        {
            if (TimeLeft <= 0f)
            {
                Count = 0;
            }

            Count++;
            OwnVotes++;
            Best = Mathf.Max(Best, Count);
            TimeLeft = Window;
            return MultiplierFor(Count);
        }

        /// <summary>
        /// Was ein Zettel mit der Serie macht: gültig und für <paramref name="ownOption"/> (oder
        /// ohne eigene Partei, ownOption &lt; 0) trägt er sie weiter, gültig für jemand anderen
        /// reißt er sie ab, ungültig lässt er sie in Ruhe (#3529).
        /// </summary>
        public static Effect EffectOf(bool valid, int option, int ownOption)
        {
            if (!valid)
            {
                return Effect.None;
            }

            return ownOption < 0 || option == ownOption ? Effect.Hit : Effect.Break;
        }

        /// <summary>Eine fremde Stimme (oder das abgelaufene Fenster): die Serie ist weg.</summary>
        public void Break()
        {
            Count = 0;
            TimeLeft = 0f;
        }

        /// <summary>Lässt das Zeitfenster um <paramref name="deltaTime"/> Sekunden ablaufen.</summary>
        public void Tick(float deltaTime)
        {
            if (TimeLeft <= 0f || deltaTime <= 0f)
            {
                return;
            }

            TimeLeft -= deltaTime;
            if (TimeLeft <= 0f)
            {
                Break();
            }
        }

        /// <summary>Ein neuer Besuch: alles auf Anfang.</summary>
        public void Reset()
        {
            Count = 0;
            TimeLeft = 0f;
            OwnVotes = 0;
            Best = 0;
        }
    }
}
