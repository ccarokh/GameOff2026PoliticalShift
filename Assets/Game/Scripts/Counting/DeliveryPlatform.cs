using System.Collections.Generic;
using Player;
using UnityEngine;

namespace PoliticalShift.Counting
{
    /**
     * A delivery platform at the door of the counting room: when the night begins the centre
     * puts its share of all ballot boxes here (PlatformLayout: side by side, then stacked).
     * E takes the top box, or puts a carried box (not yet signed)
     * back. A box waiting too long is taken by an honest poll worker; a ring over the top box
     * (BoxWaitFraction) runs down from green over orange to red while it waits.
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
        private LineRenderer m_Ring;
        private Material m_RingMaterial;

        public int Count => m_Stack.Count;

        public Urn Top => m_Stack.Count > 0 ? m_Stack[m_Stack.Count - 1] : null;

        public Transform StandPoint => m_StandPoint != null ? m_StandPoint : transform;

        /// <summary>0 to 1: how much of the poll workers' patience the top box has used up.</summary>
        public float BoxWaitFraction
        {
            get
            {
                Urn top = Top;
                if (top == null || Centre == null)
                {
                    return 0f;
                }

                return top.Claimed ? 1f : Mathf.Clamp01((Time.time - top.PlacedAt) / Centre.Settings.HelperPatience);
            }
        }

        private void LateUpdate()
        {
            UpdateRing();
        }

        private void OnDestroy()
        {
            if (m_RingMaterial != null)
            {
                Destroy(m_RingMaterial);
            }
        }

        /// <summary>
        /// The waiting ring over the top box: it runs down from green over orange to red while
        /// the box waits; then a poll worker comes for it (full red).
        /// </summary>
        private void UpdateRing()
        {
            Urn top = Top;
            bool show = top != null && Centre != null && Centre.IsNight;
            if (!show)
            {
                if (m_Ring != null)
                {
                    m_Ring.enabled = false;
                }

                return;
            }

            if (m_Ring == null)
            {
                var go = new GameObject("Waiting Ring");
                go.transform.SetParent(transform, false);
                m_Ring = go.AddComponent<LineRenderer>();
                m_Ring.useWorldSpace = true;
                m_Ring.widthMultiplier = 0.045f;
                m_Ring.numCapVertices = 2;
                m_Ring.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                m_Ring.receiveShadows = false;
                m_RingMaterial = new Material(Shader.Find("Sprites/Default"));
                m_Ring.sharedMaterial = m_RingMaterial;
            }

            float left = top.Claimed ? 1f : 1f - BoxWaitFraction;
            Color color = top.Claimed ? new Color(1f, 0.3f, 0.25f) : left > 0.5f ? new Color(0.43f, 0.9f, 0.63f) : left > 0.25f ? new Color(1f, 0.69f, 0.13f) : new Color(1f, 0.45f, 0.4f);
            m_Ring.enabled = true;
            m_Ring.startColor = m_Ring.endColor = color;
            GameObject view = Centre.ViewOf(top);
            Vector3 center = view.transform.position + Vector3.up * 0.42f;
            const int segments = 40;
            int count = Mathf.Max(2, Mathf.CeilToInt(segments * left) + 1);
            m_Ring.positionCount = count;
            for (int i = 0; i < count; i++)
            {
                float a = Mathf.PI * 0.5f - Mathf.PI * 2f * left * i / (count - 1);
                m_Ring.SetPosition(i, center + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 0.32f);
            }
        }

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

            return Top != null ? T("prompt_urn_take", Top.Id, m_Stack.Count) : string.Empty;
        }

        protected override string ReasonText(UrnCarrier carrier)
        {
            if (carrier != null && !carrier.HandsFree && m_Stack.Count > 0)
            {
                return T("hands_full");
            }

            return m_Stack.Count == 0 && (carrier == null || carrier.HandsFree) ? T("platform_empty") : string.Empty;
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
