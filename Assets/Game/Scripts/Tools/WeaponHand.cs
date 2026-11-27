using System.Collections.Generic;
using PoliticalShift.Characters;
using UnityEngine;

namespace PoliticalShift.Tools
{
    /**
     * The player's hand on a weapon in the first-person view (#3579): a ball hand like the
     * fists' (PlayerFistBody) round the grip, a cuff and the arm in the sleeve colour - the
     * forearm to an elbow, the upper arm from there to the shoulder below the view
     * (PlayerFistBody.ShoulderAnchor) - so the hammer, the water pistol and the dart blaster
     * no longer float. The elbow is where an arm of UpperArmLength and ForearmLength bends
     * for the hand to reach the grip (HumanActions.SolveArm), out to the side and down.
     *
     * The parts hang from the weapon's pivot (they show and hide with it) on the first-person
     * layer of the model: the mirror doesn't show them - the figure in the mirror holds the
     * weapon with its own hand (MirrorFigureWeapons). Laid every frame after the pivot moved
     * (Lay); the colours follow the look the player wears (PlayerFists.LookSeed), anew after
     * every change of clothes.
     */
    public class WeaponHand
    {
        /// <summary>World length (m) of the upper arm and of the forearm: together they reach the grips of all weapons.</summary>
        public const float UpperArmLength = 0.34f;
        public const float ForearmLength = 0.34f;

        /// <summary>Where the elbow bends, in camera space: out to the right, down and a little back.</summary>
        public static readonly Vector3 ElbowHint = new(1f, -1f, -0.3f);

        private readonly Transform m_Camera;
        private readonly Transform m_Pivot;
        private readonly Vector3 m_Grip;
        private readonly int m_Layer;
        private readonly List<Mesh> m_Meshes = new();
        private Transform m_Ball, m_Cuff, m_Forearm, m_ElbowBall, m_UpperArm;
        private DisguiseState m_Disguise;
        private bool m_Dirty = true;

        /// <param name="grip">Where the hand holds the weapon, in the space of <paramref name="pivot"/> (the ball's middle).</param>
        public WeaponHand(Transform camera, Transform pivot, Vector3 grip, int layer)
        {
            m_Camera = camera;
            m_Pivot = pivot;
            m_Grip = grip;
            m_Layer = layer;
            GameManager manager = GameManager.Instance;
            m_Disguise = manager != null ? manager.Disguise : null;
            if (m_Disguise != null)
                m_Disguise.Changed += MarkDirty;
        }

        /// <summary>The ball hand, null until the first Lay.</summary>
        public Transform Ball => m_Ball;

        /// <summary>Where the hand holds the weapon, in the pivot's space.</summary>
        public Vector3 Grip => m_Grip;

        /// <summary>
        /// The arm of a hand at <paramref name="grip"/> from <paramref name="shoulder"/> (all in
        /// one space): the wrist half a ball short of the grip, towards the shoulder, and the
        /// elbow bent towards <paramref name="hint"/>. Out of reach the arm points straight at it.
        /// </summary>
        public static void ArmOf(Vector3 shoulder, Vector3 grip, Vector3 hint, out Vector3 wrist, out Vector3 elbow)
        {
            Vector3 toGrip = grip - shoulder;
            Vector3 direction = toGrip.sqrMagnitude > 1e-8f ? toGrip.normalized : Vector3.forward;
            wrist = grip - direction * (PlayerFistBody.FistDiameter * 0.5f);
            HumanActions.SolveArm(shoulder, shoulder + direction * UpperArmLength, shoulder + direction * (UpperArmLength + ForearmLength),
                wrist, hint, out elbow, out Vector3 reached);
            wrist = reached;
        }

        /// <summary>The colours are to be taken anew (another costume, another day's clothes).</summary>
        public void MarkDirty()
        {
            m_Dirty = true;
        }

        /// <summary>Puts hand and arm on the grip where the pivot is now (call after it moved).</summary>
        public void Lay()
        {
            if (m_Pivot == null || m_Camera == null)
                return;
            if (m_Dirty || m_Ball == null)
                Build();
            if (m_Ball == null)
                return;

            Vector3 grip = m_Pivot.TransformPoint(m_Grip);
            Vector3 shoulder = m_Camera.TransformPoint(PlayerFistBody.ShoulderAnchor);
            ArmOf(shoulder, grip, m_Camera.TransformDirection(ElbowHint), out Vector3 wrist, out Vector3 elbow);

            float scale = m_Camera.lossyScale.x;
            float parent = Mathf.Max(1e-4f, m_Pivot.lossyScale.x);
            m_Ball.position = grip;
            m_Cuff.position = wrist;
            m_Cuff.rotation = Quaternion.FromToRotation(Vector3.forward, grip - wrist);
            SleeveParts.Lay(m_Forearm, wrist, elbow, PlayerFistBody.ForearmDiameter * scale, parent);
            SleeveParts.Lay(m_UpperArm, elbow, shoulder, PlayerFistBody.UpperArmDiameter * scale, parent);
            m_ElbowBall.position = elbow;
            m_ElbowBall.localScale = Vector3.one * (Mathf.Lerp(PlayerFistBody.ForearmDiameter, PlayerFistBody.UpperArmDiameter, 0.5f) * scale / parent);
        }

        public void Destroy()
        {
            if (m_Disguise != null)
                m_Disguise.Changed -= MarkDirty;
            m_Disguise = null;
            Clear();
        }

        /// <summary>The parts in the colours of the look the player wears right now.</summary>
        private void Build()
        {
            m_Dirty = false;
            Clear();
            ToolModels models = ToolModels.Instance;
            CharacterPartCatalog catalog = models != null ? models.PlayerCatalog : null;
            if (catalog == null || catalog.PaletteMaterial == null)
                return;

            CharacterGenome genome = CharacterGenome.Generate(catalog, PlayerFists.LookSeed(catalog));
            (PaletteColor sleeve, PaletteColor hand) = SleeveParts.ColoursOf(genome, catalog);
            Material material = catalog.PaletteMaterial;
            m_Ball = SleeveParts.AddPart(m_Pivot, "Hand", PrimitiveType.Sphere, hand, Vector3.one * PlayerFistBody.FistDiameter, material, m_Meshes);
            m_Cuff = SleeveParts.AddPart(m_Pivot, "Cuff", PrimitiveType.Sphere, sleeve, new Vector3(1f, 1f, 1.25f) * PlayerFistBody.CuffDiameter, material, m_Meshes);
            m_Forearm = SleeveParts.AddPart(m_Pivot, "Forearm", PrimitiveType.Cylinder, sleeve, Vector3.one, material, m_Meshes);
            m_ElbowBall = SleeveParts.AddPart(m_Pivot, "Elbow", PrimitiveType.Sphere, sleeve, Vector3.one, material, m_Meshes);
            m_UpperArm = SleeveParts.AddPart(m_Pivot, "Upper Arm", PrimitiveType.Cylinder, sleeve, Vector3.one, material, m_Meshes);
            foreach (Transform part in new[] { m_Ball, m_Cuff, m_Forearm, m_ElbowBall, m_UpperArm })
                part.gameObject.layer = m_Layer;
        }

        private void Clear()
        {
            foreach (Transform part in new[] { m_Ball, m_Cuff, m_Forearm, m_ElbowBall, m_UpperArm })
            {
                if (part != null)
                    Object.Destroy(part.gameObject);
            }

            m_Ball = m_Cuff = m_Forearm = m_ElbowBall = m_UpperArm = null;
            foreach (Mesh mesh in m_Meshes)
            {
                if (mesh != null)
                    Object.Destroy(mesh);
            }

            m_Meshes.Clear();
        }
    }
}
