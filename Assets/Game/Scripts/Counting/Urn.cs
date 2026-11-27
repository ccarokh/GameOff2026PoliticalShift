using System;
using System.Collections.Generic;
using PoliticalShift.BallotMiniGame;

namespace PoliticalShift.Counting
{
    /// <summary>Where a ballot box is during the counting night.</summary>
    public enum UrnPlace
    {
        /// <summary>Just packed, not on a platform yet.</summary>
        VotingRoom,

        Platform,
        Player,
        Table,
        Helper,

        /// <summary>Counted: its votes are in the official result.</summary>
        Counted,
    }

    /**
     * One ballot box of the counting night: the ballots of the day packed into it
     * (CountingBatch - what is still in it and the sorted piles) plus
     * its number, what it held when it was sealed (the honest count) and where it is.
     *
     * Ballots are ballot options cast to Party (option 0 = Red, 1 = Blue) or
     * CountingBatch.Invalid.
     */
    public class Urn : CountingBatch
    {
        public Urn(int id, IEnumerable<int> ballots)
            : base(ballots)
        {
            Id = id;
            foreach (int ballot in RemainingBallots)
            {
                if (ballot == (int)Party.Red)
                {
                    TrueRed++;
                }
                else if (ballot == (int)Party.Blue)
                {
                    TrueBlue++;
                }
                else
                {
                    TrueInvalid++;
                }
            }
        }

        public int Id { get; }

        /// <summary>Red ballots when the box was sealed - what an honest count finds.</summary>
        public int TrueRed { get; }

        public int TrueBlue { get; }

        public int TrueInvalid { get; }

        public UrnPlace Place { get; set; } = UrnPlace.VotingRoom;

        /// <summary>Real time (Time.time) the box was put on a platform - the poll workers wait for it.</summary>
        public float PlacedAt { get; set; }

        /// <summary>A poll worker is on the way to take it.</summary>
        public bool Claimed { get; set; }

        public int TrueCount(Party party) => party == Party.Red ? TrueRed : TrueBlue;

        /// <summary>The player's lead this box brought: own votes gained plus opponent votes lost, against an honest count.</summary>
        public int Swing(Party player)
        {
            Party opponent = player == Party.Red ? Party.Blue : Party.Red;
            return Pile((int)player) - TrueCount(player) + (TrueCount(opponent) - Pile((int)opponent));
        }

        /// <summary>
        /// Anything has been written on the record at all - the box was opened and its ballots
        /// were put on piles. A box nobody has touched has an empty record, which is NOT the
        /// same as a record that says zero (#3543): without this, an untouched box counted as
        /// manipulated, because its empty piles differ from what it holds.
        /// </summary>
        public bool HasRecord => Pile((int)Party.Red) + Pile((int)Party.Blue) + InvalidPile > 0;

        /// <summary>The piles differ from what the box held - a recount finds out. An unopened box is not manipulated.</summary>
        public bool IsManipulated => HasRecord
            && (Pile((int)Party.Red) != TrueRed || Pile((int)Party.Blue) != TrueBlue || InvalidPile != TrueInvalid);
    }

    /// <summary>Packs votes into ballot boxes (pure rules, testable).</summary>
    public static class UrnPacker
    {
        /// <summary>
        /// Shuffles <paramref name="red"/> red, <paramref name="blue"/> blue and
        /// <paramref name="invalid"/> invalid ballots and fills boxes of <paramref name="perUrn"/>;
        /// as few boxes as needed, filled evenly. Numbers start at <paramref name="firstId"/>.
        /// Every red or blue ballot is spoiled (invalid) with the chance
        /// <paramref name="spoiledShare"/> - voters who crossed both, nothing or scribbled.
        /// </summary>
        public static List<Urn> Pack(int red, int blue, int invalid, int perUrn, Random random, int firstId = 1, float spoiledShare = 0f)
        {
            random ??= new Random();
            var ballots = new List<int>();
            for (int i = 0; i < Math.Max(0, red); i++)
            {
                ballots.Add(Spoiled(random, spoiledShare) ? CountingBatch.Invalid : (int)Party.Red);
            }

            for (int i = 0; i < Math.Max(0, blue); i++)
            {
                ballots.Add(Spoiled(random, spoiledShare) ? CountingBatch.Invalid : (int)Party.Blue);
            }

            for (int i = 0; i < Math.Max(0, invalid); i++)
            {
                ballots.Add(CountingBatch.Invalid);
            }

            for (int i = ballots.Count - 1; i > 0; i--)
            {
                int j = random.Next(i + 1);
                (ballots[i], ballots[j]) = (ballots[j], ballots[i]);
            }

            // As few boxes as needed, filled evenly (23 ballots: 8, 8, 7 - not 10, 10, 3).
            var urns = new List<Urn>();
            perUrn = Math.Max(1, perUrn);
            int boxes = (ballots.Count + perUrn - 1) / perUrn;
            int start = 0;
            for (int i = 0; i < boxes; i++)
            {
                int count = ballots.Count / boxes + (i < ballots.Count % boxes ? 1 : 0);
                urns.Add(new Urn(firstId + urns.Count, ballots.GetRange(start, count)));
                start += count;
            }

            return urns;
        }

        private static bool Spoiled(Random random, float share) => share > 0f && random.NextDouble() < share;
    }
}
