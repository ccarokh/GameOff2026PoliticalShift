using UnityEngine;

namespace PoliticalShift.Sounds
{
    /**
     * The floors of the building (#3595): on the parent of the rooms' floors (Shell). Whoever
     * stands above one of them is indoors - the street outside (StreetAmbience) is heard through the
     * walls then. The courtyard has no roof and no such floor: there it is outside.
     */
    public class IndoorFloors : MonoBehaviour
    {
        /// <summary>How far down (m) from the ear a floor still counts - the ear is at eye height.</summary>
        public const float Reach = 4f;

        private static readonly RaycastHit[] s_Hits = new RaycastHit[16];

        /// <summary>Whether a floor of the building lies under <paramref name="point"/> (a table or a rug in between doesn't matter).</summary>
        public static bool Below(Vector3 point)
        {
            int hits = Physics.RaycastNonAlloc(point + Vector3.up * 0.05f, Vector3.down, s_Hits, Reach, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < hits; i++)
            {
                if (s_Hits[i].collider.GetComponentInParent<IndoorFloors>() != null)
                {
                    return true;
                }
            }

            return false;
        }
    }
}
