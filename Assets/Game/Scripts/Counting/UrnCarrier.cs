using Player;
using PoliticalShift.Tools;
using UnityEngine;

namespace PoliticalShift.Counting
{
    /**
     * What the player carries in the counting night: one ballot box (Urn) at a time, held
     * in front of the camera. While the hands are full the tool in hand is put away and the
     * slots are locked.
     *
     * Added to the player by the counting stations when they need it (For).
     */
    [RequireComponent(typeof(PlayerController))]
    public class UrnCarrier : MonoBehaviour
    {
        private static readonly Vector3 HoldPosition = new(0.32f, -0.42f, 0.85f);

        private PlayerController m_Player;
        private PlayerTools m_Tools;
        private GameObject m_Visual;

        public Urn Urn { get; private set; }

        public bool HandsFree => Urn == null;

        /// <summary>The carrier of <paramref name="player"/>, added if it has none yet.</summary>
        public static UrnCarrier For(PlayerController player)
        {
            if (player == null)
            {
                return null;
            }

            return player.TryGetComponent(out UrnCarrier carrier) ? carrier : player.gameObject.AddComponent<UrnCarrier>();
        }

        private void Awake()
        {
            m_Player = GetComponent<PlayerController>();
            m_Tools = GetComponent<PlayerTools>();
        }

        /// <summary>Takes <paramref name="urn"/> into the hands; <paramref name="view"/> is its visible box.</summary>
        public bool Take(Urn urn, GameObject view)
        {
            if (!HandsFree || urn == null)
            {
                return false;
            }

            Urn = urn;
            urn.Place = UrnPlace.Player;
            m_Visual = view;
            Attach(view, 0.75f);
            LockTools(true);
            return true;
        }

        /// <summary>Lets go of the box (the caller puts its view somewhere else).</summary>
        public Urn Release()
        {
            Urn urn = Urn;
            Urn = null;
            m_Visual = null;
            LockTools(false);
            return urn;
        }

        private void Attach(GameObject view, float scale)
        {
            if (view == null || m_Player == null || m_Player.Camera == null)
            {
                return;
            }

            Transform parent = m_Player.Camera.ViewCamera.transform;
            view.transform.SetParent(parent, false);
            view.transform.localPosition = HoldPosition;
            view.transform.localRotation = Quaternion.Euler(8f, -12f, 0f);
            view.transform.localScale = Vector3.one * scale;
            foreach (Renderer r in view.GetComponentsInChildren<Renderer>())
            {
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }

        private void LockTools(bool locked)
        {
            if (m_Tools == null)
            {
                m_Tools = GetComponent<PlayerTools>();
            }

            if (m_Tools == null)
            {
                return;
            }

            if (locked)
            {
                m_Tools.Slots.PutAway();
            }

            m_Tools.Slots.Locked = locked;
        }
    }
}
