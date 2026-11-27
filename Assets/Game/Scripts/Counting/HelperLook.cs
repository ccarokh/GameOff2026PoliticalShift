using PoliticalShift.Characters;
using PoliticalShift.Voters;
using UnityEngine;

namespace PoliticalShift.Counting
{
    /**
     * What tells the poll workers of #3543 apart in the room - the cheapest means the project
     * already has, nothing new was drawn for either of them.
     *
     * A bought poll worker wears the party markers of the voters (VoterPartyMarkers.Dress,
     * #3506) in the player's colour: the sash across the chest and the pin on it. One call,
     * already shadow- and CCTV-correct, and it reads at a glance from the door - which is the
     * point: the player paid for these people and has to be able to see which of the figures
     * in the room are his.
     *
     * The forger wears nothing. He is given away by the pen in his hand while he counts (the
     * others put theirs down and only sort), a 2 cm cylinder on the right hand bone. That is
     * on purpose the weaker tell of the two: it is meant to be noticed by somebody who walks
     * past his table and looks, not to shout across the room.
     *
     * Both fall back to a plain primitive on the figure itself when it has no humanoid capsule
     * look to hang off (a test scene, a placeholder body): an upgrade that is paid for must
     * never be invisible, and a tell nobody can see would make reporting the forger impossible.
     */
    public static class HelperLook
    {
        // The pen, in kit units: a cylinder primitive is 2 units tall and 1 unit wide, so these
        // make a pen of about 2 cm by 15 cm.
        private const float PenHalfLength = 0.075f;
        private const float PenWidth = 0.02f;

        private static Material s_PenMaterial;

        /// <summary>
        /// The figure is ready to be marked: either its capsule look is built (the bones are
        /// there) or it has no capsule look at all and never will have one.
        /// </summary>
        public static bool IsBuilt(CountingHelper helper)
        {
            if (helper == null)
            {
                return false;
            }

            return !helper.TryGetComponent(out CharacterAppearance appearance)
                   || (appearance.Bones != null && appearance.Bones.Count >= HumanRig.BoneCount);
        }

        /// <summary>
        /// Puts the player's party markers on <paramref name="helper"/> - the sash and the pin
        /// of the voters (#3506). Returns false when the figure has no humanoid look; a plain
        /// badge is put on instead, so a bought poll worker is never indistinguishable.
        /// </summary>
        public static bool ShowBought(CountingHelper helper, Party party)
        {
            if (helper == null)
            {
                return false;
            }

            var choice = new VoterPartyMarkers.Choice
            {
                Far = VoterPartyMarkers.FarMarker.Sash,
                Near = VoterPartyMarkers.NearMarker.Pin,
            };
            if (helper.TryGetComponent(out CharacterAppearance appearance)
                && VoterPartyMarkers.Dress(appearance, party, choice) != null)
            {
                return true;
            }

            Badge(helper, GameManager.PartyColorOf(party));
            return false;
        }

        /// <summary>
        /// The forger's pen, hidden to start with: switch it on while he counts
        /// (CountingHelper). Never null - without a hand bone it hangs on the figure itself at
        /// about the height of a hand on the desk, because a tell nobody can see would make
        /// reporting him impossible.
        /// </summary>
        public static GameObject MakePen(CountingHelper helper)
        {
            GameObject pen = Primitive(PrimitiveType.Cylinder, "Forger Pen", helper);
            Transform hand = RightHand(helper);
            if (hand != null)
            {
                // The bones are built without rotation and the mitten sits MittenOffset along
                // the hand bone's x axis (+ on the right hand): the pen lies in the fist.
                pen.transform.SetParent(hand, false);
                pen.transform.localPosition = new Vector3(HumanRig.MittenOffset, 0f, 0.05f);
            }
            else
            {
                pen.transform.SetParent(helper.transform, false);
                pen.transform.localPosition = new Vector3(0.22f, 1f, 0.26f);
            }

            // Tipped forward, so the nib points at the record on the table in front of him.
            pen.transform.localRotation = Quaternion.Euler(72f, 0f, 0f);
            pen.transform.localScale = new Vector3(PenWidth, PenHalfLength, PenWidth);
            pen.GetComponent<Renderer>().sharedMaterial = PenMaterial;
            pen.SetActive(false);
            return pen;
        }

        /// <summary>The hand bone of a humanoid look, null without one.</summary>
        private static Transform RightHand(CountingHelper helper)
        {
            if (helper == null || !helper.TryGetComponent(out CharacterAppearance appearance)
                || appearance.Bones == null || appearance.Bones.Count < HumanRig.BoneCount)
            {
                return null;
            }

            return appearance.Bones[HumanRig.RightHand];
        }

        /// <summary>The fallback marker of a bought poll worker: a coloured plate on the chest.</summary>
        private static void Badge(CountingHelper helper, Color color)
        {
            GameObject badge = Primitive(PrimitiveType.Cube, "Bought Badge", helper);
            badge.transform.SetParent(helper.transform, false);

            // Chest height of the kit capsule, just in front of the body - the figure faces +Z.
            badge.transform.localPosition = new Vector3(-0.17f, 1.1f, 0.3f);
            badge.transform.localScale = new Vector3(0.16f, 0.16f, 0.02f);
            badge.GetComponent<Renderer>().sharedMaterial = Paint(color);
        }

        private static GameObject Primitive(PrimitiveType type, string name, CountingHelper helper)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.layer = helper.gameObject.layer;

            // A marker must never block a bat swing or the interaction ray (like the voters' markers).
            Object.Destroy(go.GetComponent<Collider>());
            return go;
        }

        private static Material PenMaterial => s_PenMaterial != null ? s_PenMaterial : s_PenMaterial = Paint(new Color(0.07f, 0.08f, 0.12f));

        private static Material Paint(Color color)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var material = new Material(shader) { color = color, hideFlags = HideFlags.DontSave };
            return material;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            s_PenMaterial = null;
        }
    }
}
