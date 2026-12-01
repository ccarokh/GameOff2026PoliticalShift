using System;
using UnityEngine;

namespace PoliticalShift.Counting
{
    /**
     * Papers that lie on a counting desk only while a ballot box stands on it (#3668). The box
     * stands on the desk while its view hangs under the desk's box spot (CountingStation.Place);
     * without a box only the papers not listed here stay, so an empty desk isn't full.
     */
    public class DeskClutter : MonoBehaviour
    {
        [SerializeField]
        [Tooltip("Where the box stands on this desk (a helper's DeskSpot, the table's BoxSpot).")]
        private Transform m_Spot;

        [SerializeField]
        [Tooltip("Shown only while a box stands on the desk.")]
        private GameObject[] m_WithBox = Array.Empty<GameObject>();

        private bool m_Applied;
        private bool m_Shown;

        /// <summary>Whether a box stands on the spot: its view hangs under it.</summary>
        public static bool HasBox(Transform spot) => spot != null && spot.childCount > 0;

        private void LateUpdate()
        {
            bool show = HasBox(m_Spot);
            if (m_Applied && show == m_Shown)
            {
                return;
            }

            m_Applied = true;
            m_Shown = show;
            foreach (GameObject paper in m_WithBox)
            {
                if (paper != null)
                {
                    paper.SetActive(show);
                }
            }
        }
    }
}
