using System.Collections.Generic;
using UnityEngine;

namespace PoliticalShift.Voters
{
    /**
     * Sits on a voter that wears party markers (#3506, VoterPartyMarkers.Dress): owns their
     * meshes, lets the balloon bob on its string and draws the string from the right hand - or
     * from the little arm of a costume without hands to see (#3605, #3643, VoterPartyMarkers.TieOnCostume).
     */
    public class VoterPartyLook : MonoBehaviour
    {
        /// <summary>Points along the balloon's string.</summary>
        public const int StringPoints = 8;

        // Bobbing of the balloon (kit units) and how fast (rad/s).
        private const float BobSide = 0.06f;
        private const float BobUp = 0.05f;
        private const float SideSpeed = 1.3f;
        private const float UpSpeed = 1.9f;

        private readonly List<Mesh> m_Meshes = new();
        private readonly Vector3[] m_String = new Vector3[StringPoints];
        private Transform m_Balloon;
        private LineRenderer m_Line;
        private Transform m_Hand;
        private Vector3 m_BalloonHome;
        private float m_Phase;

        /// <summary>The party the markers show.</summary>
        public Party Party { get; set; }

        /// <summary>Which markers the voter wears.</summary>
        public VoterPartyMarkers.Choice Choice { get; set; }

        /// <summary>The balloon, null if the voter has none.</summary>
        public Transform Balloon => m_Balloon;

        /// <summary>Takes care of <paramref name="mesh"/>: destroyed with the voter.</summary>
        public void Own(Mesh mesh)
        {
            m_Meshes.Add(mesh);
        }

        public void SetBalloon(Transform balloon, LineRenderer line, Transform hand)
        {
            m_Balloon = balloon;
            m_Line = line;
            m_Hand = hand;
            m_BalloonHome = balloon.localPosition;
            m_Phase = Random.value * 10f;
            LateUpdate();
        }

        private void LateUpdate()
        {
            if (m_Balloon == null || m_Line == null)
            {
                return;
            }

            float t = Time.time + m_Phase;
            m_Balloon.localPosition = m_BalloonHome + new Vector3(Mathf.Sin(t * SideSpeed) * BobSide, Mathf.Sin(t * UpSpeed) * BobUp, 0f);
            m_Balloon.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(t * SideSpeed) * 5f);

            // From the knot to the hand (the middle of the mitten) or the tie, sagging a little.
            Vector3 knot = m_Balloon.TransformPoint(new Vector3(0f, -0.43f, 0f));
            Vector3 hand = m_Hand != null ? m_Hand.position : m_Balloon.position + Vector3.down;
            Vector3 sag = Vector3.Cross(knot - hand, Vector3.up).normalized * (0.05f * Vector3.Distance(knot, hand));
            for (int i = 0; i < StringPoints; i++)
            {
                float s = i / (float)(StringPoints - 1);
                m_String[i] = Vector3.Lerp(knot, hand, s) + sag * (4f * s * (1f - s));
            }

            m_Line.SetPositions(m_String);
        }

        private void OnDestroy()
        {
            foreach (Mesh mesh in m_Meshes)
            {
                if (mesh == null)
                {
                    continue;
                }

                if (Application.isPlaying)
                {
                    Destroy(mesh);
                }
                else
                {
                    DestroyImmediate(mesh);
                }
            }

            m_Meshes.Clear();
        }
    }
}
