using System.Collections.Generic;
using Player;
using UnityEngine;

namespace PoliticalShift.Counting
{
    /**
     * A delivery platform at the door of the counting room: when the night begins the centre
     * puts its share of all ballot boxes here (PlatformLayout: side by side, then stacked).
     * E takes the top box, or puts a carried box (not yet signed)
     * back. A box waiting too long is taken by an honest poll worker. (The ring that counted
     * down the poll workers' patience over the top box is gone, #3691.)
     *
     * While the player has empty hands and no box on his table, a yellow arrow hangs over every
     * platform that has a box to take (#3691, CountingStation.ShowsArrow).
     */
    public class DeliveryPlatform : CountingStation
    {
        [Tooltip("Where the bottom box stands (its foot).")]
        [SerializeField]
        private Transform m_SpawnPoint;

        [Tooltip("Where a poll worker or the supervisor stands to reach the platform.")]
        [SerializeField]
        private Transform m_StandPoint;

        [SerializeField]
        private float m_StackHeight = 0.36f;

        [Tooltip("Boxes side by side in a row.")]
        [Min(1)]
        [SerializeField]
        private int m_Columns = 2;

        [Tooltip("Rows of the floor plan; more rows are added when the boxes would stack higher than Max Layers.")]
        [Min(1)]
        [SerializeField]
        private int m_Rows = 3;

        [Tooltip("Layers of boxes before the platform grows by another row.")]
        [Min(1)]
        [SerializeField]
        private int m_MaxLayers = 3;

        [SerializeField]
        private float m_ColumnSpacing = 0.5f;

        [SerializeField]
        private float m_RowSpacing = 0.42f;

        private readonly List<Urn> m_Stack = new();
        private int m_Peak;

        public int Count => m_Stack.Count;

        public Urn Top => m_Stack.Count > 0 ? m_Stack[m_Stack.Count - 1] : null;

        public Transform StandPoint => m_StandPoint != null ? m_StandPoint : transform;

        public void Put(Urn urn)
        {
            urn.Place = UrnPlace.Platform;
            urn.PlacedAt = Time.time;
            urn.Claimed = false;
            m_Stack.Add(urn);
            m_Peak = Mathf.Max(m_Peak, m_Stack.Count);
            Restack();
        }

        /// <summary>Takes <paramref name="urn"/> off the platform (a poll worker); false if it isn't here any more.</summary>
        public bool TryRemove(Urn urn)
        {
            if (!m_Stack.Remove(urn))
            {
                return false;
            }

            Restack();
            return true;
        }

        protected override bool CanUse(UrnCarrier carrier)
        {
            if (carrier == null)
            {
                return false;
            }

            if (carrier.HandsFree)
            {
                return m_Stack.Count > 0;
            }

            return carrier.Urn != null && !carrier.Urn.IsClosed;
        }

        protected override string ActionText(UrnCarrier carrier)
        {
            if (carrier != null && carrier.Urn != null)
            {
                return T("prompt_urn_put");
            }

            return Top != null ? T("prompt_urn_take", m_Stack.Count) : string.Empty;
        }

        protected override string ReasonText(UrnCarrier carrier)
        {
            if (carrier != null && !carrier.HandsFree && m_Stack.Count > 0)
            {
                return T("hands_full");
            }

            return m_Stack.Count == 0 && (carrier == null || carrier.HandsFree) ? T("platform_empty") : string.Empty;
        }

        /// <summary>Where to go for the next box (#3691): empty hands, nothing on the table, and a box here.</summary>
        protected override bool ShowsArrow(UrnCarrier carrier)
        {
            CountingTable table = Centre != null ? Centre.Table : null;
            return CountingArrows.AtPlatform(carrier != null && carrier.HandsFree, table != null && table.CurrentUrn != null, m_Stack.Count);
        }

        protected override void OnInteractionStarted(PlayerController player)
        {
            UrnCarrier carrier = CarrierOf(player);
            if (carrier.Urn != null)
            {
                Urn urn = carrier.Release();
                Put(urn);
                return;
            }

            Urn top = Top;
            if (top == null)
            {
                return;
            }

            m_Stack.RemoveAt(m_Stack.Count - 1);
            // A poll worker on the way to it goes back empty-handed.
            top.Claimed = false;
            carrier.Take(top, Centre.ViewOf(top));
            Restack();
        }

        /// <summary>The boxes stand side by side, layer on layer - the newest (Top) last. The floor plan only ever grows, so boxes taken away do not shuffle the rest.</summary>
        private void Restack()
        {
            Transform spot = m_SpawnPoint != null ? m_SpawnPoint : transform;
            int rows = PlatformLayout.Rows(m_Peak, m_Columns, m_Rows, m_MaxLayers);
            for (int i = 0; i < m_Stack.Count; i++)
            {
                Place(Centre.ViewOf(m_Stack[i]), spot, PlatformLayout.Position(i, m_Columns, rows, m_ColumnSpacing, m_RowSpacing, m_StackHeight));
            }
        }
    }
}
