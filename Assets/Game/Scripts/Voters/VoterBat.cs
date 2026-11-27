using System.Collections.Generic;
using PoliticalShift.Tools;
using UnityEngine;

namespace PoliticalShift.Voters
{
    /**
     * The bat of a defiant voter (type C, #3470): since #3547 the squeaky hammer, like the
     * player's (ToolModels.SqueakyHammer; the code keeps the name bat), held at the right
     * shoulder. VoterNpc adds it when the voter starts to fight and moves it with the fight:
     *
     * - Draw: comes up from the hip into the hand.
     * - WindUp: lifted high over the right shoulder while the hammer turns red - the warning,
     *   the player can step away.
     * - Strike: comes down to the front fast, then back to the hold.
     * - PutAway: gone again (the fight is over).
     *
     * The bat sits under the voter's root, not under the generated look, so the look's
     * scaling doesn't stretch it. No colliders: the player's hammer must not hit the voter's.
     *
     * A humanoid voter (#3496) calls HoldWith: then the grip also moves - in front of the
     * belly to hold, up over the right shoulder to wind up, forward for the strike - from
     * the middle between its real shoulders and never further than both arms reach, and
     * both hands hold it (HumanActions), so the arms swing the bat. Timing and turning
     * stay the same.
     */
    public class VoterBat : MonoBehaviour
    {
        /// <summary>
        /// The hammer is tinted this red while the voter winds up - the warning to step away.
        /// A tint on the model's own colours: the yellow band and the blue handle go red too.
        /// </summary>
        private static readonly Color WarningColor = new(1f, 0.2f, 0.1f);

        private static readonly Quaternion SheathedRotation = Quaternion.Euler(160f, 0f, 0f);
        // Upright, leaning forward and well to the right - the big hammer head beside the face,
        // clear of the body the hands hold it in front of.
        private static readonly Quaternion HoldRotation = Quaternion.Euler(20f, 0f, -50f);
        // Cocked over the right shoulder, slanting back and far out: clear of the head, visible from the front.
        private static readonly Quaternion WindUpRotation = Quaternion.Euler(-60f, 0f, -55f);
        private static readonly Quaternion StrikeRotation = Quaternion.Euler(85f, 0f, 10f);

        // Where the hands hold the grip, from the middle between the shoulders in the voter's
        // space - only with HoldWith (#3496): x m to the right, and (y up, z forward) is the
        // direction in which they go out from the chest, as far as both arms reach (HandsPoint).
        // Always a little forward: round a capsule body two short arms only meet in front of
        // it - the wind-up raises the hands in front of the face, the rotation swings the bat back.
        private static readonly Vector3 SheathedOffset = new(0.08f, -1f, 0.15f);
        private static readonly Vector3 HoldOffset = new(0.05f, -0.55f, 0.85f);
        private static readonly Vector3 WindUpOffset = new(0.08f, 1f, 0.25f);
        private static readonly Vector3 StrikeOffset = new(0f, -0.35f, 1f);

        /// <summary>The hands stay within this share of the arm's length from both shoulders.</summary>
        public const float ReachShare = 0.85f;

        /// <summary>Hands in front stay this far in front of the body's surface (m, the middle of the mittens).</summary>
        public const float HandsClearance = 0.03f;

        /// <summary>Where the top hand holds the grip, along the hammer from the pivot (m).</summary>
        public const float GripHandHeight = 0.2f;

        /// <summary>The hammer's ribbed grip runs from its end (the pivot) up to here (m, hammer.py).</summary>
        public const float GripLength = 0.24f;

        private const float StrikeSeconds = 0.12f;
        private const float RecoverSeconds = 0.3f;
        private const float PutAwaySeconds = 0.25f;

        private readonly List<Material> m_Materials = new();
        private Transform m_Pivot;
        private Transform m_Grip;
        private float m_Warning;
        private float m_WindUpSeconds = 0.45f;

        private Vector3 m_FixedPosition;
        private Vector3 m_Offset;
        private Vector3 m_FromOffset;
        private Vector3 m_ToOffset;
        private Quaternion m_FromRotation;
        private Quaternion m_ToRotation;
        private float m_FromScale;
        private float m_ToScale;
        private float m_Duration;
        private float m_Elapsed;
        private bool m_RecoverAfter;
        private bool m_HideAfter;

        /// <summary>True from Draw until PutAway.</summary>
        public bool IsOut { get; private set; }

        /// <summary>True while lifted back for a strike.</summary>
        public bool IsWindingUp { get; private set; }

        /// <summary>The pivot at the shoulder (the bat points along its up axis), for tests and debugging.</summary>
        public Transform Pivot => m_Pivot;

        /// <summary>
        /// Where the top (right) hand holds the bat - near the upper end of the ribbed grip, the
        /// bat's up axis pointing to the tip (#3496); the other hand holds below it. Null before
        /// the first Draw.
        /// </summary>
        public Transform Grip => m_Grip;

        private Transform m_RightShoulder;
        private Transform m_LeftShoulder;
        private float m_ArmLength;
        private float m_BodyRadius;

        /// <summary>
        /// The bat follows these shoulders (a humanoid's upper arms, #3496) and stays where
        /// arms of <paramref name="armLength"/> (m) hold it; null = a fixed place at the side
        /// of the body as before.
        /// </summary>
        public void HoldWith(Transform rightShoulder, Transform leftShoulder, float armLength)
        {
            m_RightShoulder = rightShoulder;
            m_LeftShoulder = leftShoulder;
            m_ArmLength = armLength;
        }

        /// <summary>
        /// Where the middle of both hands goes (voter space) for an <paramref name="offset"/>
        /// (see HoldOffset) between these shoulders: <paramref name="offset"/>.x to the right of
        /// their middle, then out along (y, z) until it is ReachShare of
        /// <paramref name="armLength"/> away from both shoulders. Hands in front never sink into
        /// a body of <paramref name="bodyRadius"/> (m): they stay HandsClearance in front of it,
        /// closer to shoulder height if the arms are short - at worst a little out of reach.
        /// Right and forward follow the line between the shoulders, up stays up.
        /// </summary>
        public static Vector3 HandsPoint(Vector3 rightShoulder, Vector3 leftShoulder, float armLength, float bodyRadius, Vector3 offset)
        {
            Vector3 middle = (rightShoulder + leftShoulder) * 0.5f;
            float half = Vector3.Distance(rightShoulder, leftShoulder) * 0.5f;
            float reach = armLength * ReachShare;

            // Sideways only as far as the other arm still gets there.
            float x = Mathf.Sign(offset.x) * Mathf.Min(Mathf.Abs(offset.x), Mathf.Max(0f, reach - half));
            float side = half + Mathf.Abs(x);
            float room = Mathf.Sqrt(Mathf.Max(0f, reach * reach - side * side));
            Vector2 direction = new Vector2(offset.y, offset.z);
            direction = direction.sqrMagnitude > 1e-6f ? direction.normalized : Vector2.zero;
            float y = direction.x * room;
            float z = direction.y * room;

            // In front of the belly, not in it: out to the body's surface, then only as far up
            // or down as the arms still reach.
            float outside = bodyRadius + HandsClearance;
            if (direction.y > 0f && x * x + z * z < outside * outside)
            {
                z = Mathf.Sqrt(Mathf.Max(0f, outside * outside - x * x));
                // Out there the other arm may no longer get round to the side: towards the middle then.
                x = Mathf.Sign(x) * Mathf.Min(Mathf.Abs(x), Mathf.Max(0f, Mathf.Sqrt(Mathf.Max(0f, reach * reach - z * z)) - half));
                z = Mathf.Sqrt(Mathf.Max(0f, outside * outside - x * x));
                side = half + Mathf.Abs(x);
                y = Mathf.Sign(direction.x) * Mathf.Min(Mathf.Abs(y), Mathf.Sqrt(Mathf.Max(0f, reach * reach - side * side - z * z)));
            }

            // In the chest's own frame: a walk that twists the upper body turns the grip along.
            Vector3 across = Vector3.ProjectOnPlane(rightShoulder - leftShoulder, Vector3.up);
            Quaternion chest = across.sqrMagnitude > 1e-6f
                ? Quaternion.LookRotation(Vector3.Cross(across, Vector3.up), Vector3.up)
                : Quaternion.identity;
            return middle + chest * new Vector3(x, y, z);
        }

        #region Unity Event Functions

        private void Update()
        {
            if (m_Pivot == null)
            {
                return;
            }

            UpdateWarning();
            if (m_Duration <= 0f)
            {
                Place();
                return;
            }

            m_Elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(m_Elapsed / m_Duration);
            float eased = Mathf.SmoothStep(0f, 1f, t);
            m_Pivot.localRotation = Quaternion.Slerp(m_FromRotation, m_ToRotation, eased);
            m_Pivot.localScale = Vector3.one * Mathf.Lerp(m_FromScale, m_ToScale, eased);
            m_Offset = Vector3.Lerp(m_FromOffset, m_ToOffset, eased);
            Place();

            if (t < 1f)
            {
                return;
            }

            m_Duration = 0f;
            if (m_RecoverAfter)
            {
                m_RecoverAfter = false;
                MoveTo(HoldRotation, HoldOffset, 1f, RecoverSeconds);
            }
            else if (m_HideAfter)
            {
                m_HideAfter = false;
                m_Pivot.gameObject.SetActive(false);
            }
        }

        private void OnDestroy()
        {
            foreach (Material material in m_Materials)
            {
                if (material != null)
                {
                    Destroy(material);
                }
            }

            m_Materials.Clear();
            if (m_Pivot != null)
            {
                Destroy(m_Pivot.gameObject);
            }
        }

        #endregion

        #region Public Methods

        /// <summary>
        /// Draws the bat at the right shoulder of a body <paramref name="bodySize"/> (width,
        /// height in m) over <paramref name="seconds"/>.
        /// </summary>
        public void Draw(Vector2 bodySize, float seconds)
        {
            if (m_Pivot == null)
            {
                Build(bodySize);
            }

            IsOut = true;
            IsWindingUp = false;
            m_HideAfter = false;
            m_RecoverAfter = false;
            m_Pivot.gameObject.SetActive(true);
            m_Pivot.localRotation = SheathedRotation;
            m_Pivot.localScale = Vector3.one * 0.3f;
            m_Offset = SheathedOffset;
            MoveTo(HoldRotation, HoldOffset, 1f, seconds);
        }

        /// <summary>Lifts the bat far back over <paramref name="seconds"/> - the strike follows.</summary>
        public void WindUp(float seconds)
        {
            if (!IsOut)
            {
                return;
            }

            IsWindingUp = true;
            m_RecoverAfter = false;
            m_WindUpSeconds = Mathf.Max(0.05f, seconds);
            MoveTo(WindUpRotation, WindUpOffset, 1f, seconds);
        }

        /// <summary>Brings the bat down to the front, then back to the hold.</summary>
        public void Strike()
        {
            if (!IsOut)
            {
                return;
            }

            IsWindingUp = false;
            MoveTo(StrikeRotation, StrikeOffset, 1f, StrikeSeconds);
            m_RecoverAfter = true;
        }

        /// <summary>The fight is over: the bat goes away.</summary>
        public void PutAway()
        {
            if (!IsOut || m_Pivot == null)
            {
                return;
            }

            IsOut = false;
            IsWindingUp = false;
            m_RecoverAfter = false;
            MoveTo(SheathedRotation, SheathedOffset, 0.3f, PutAwaySeconds);
            m_HideAfter = true;
        }

        /// <summary>Gone at once (knocked out: the voter drops it).</summary>
        public void Drop()
        {
            IsOut = false;
            IsWindingUp = false;
            m_RecoverAfter = false;
            m_HideAfter = false;
            m_Duration = 0f;
            if (m_Pivot != null)
            {
                m_Pivot.gameObject.SetActive(false);
            }
        }

        #endregion

        #region Private Methods

        /// <summary>Reddens the hammer over the wind-up, back to its colours quickly after the strike.</summary>
        private void UpdateWarning()
        {
            float target = IsWindingUp ? 1f : 0f;
            float speed = IsWindingUp ? 1f / m_WindUpSeconds : 1f / 0.2f;
            float warning = Mathf.MoveTowards(m_Warning, target, speed * Time.deltaTime);
            if (Mathf.Approximately(warning, m_Warning))
            {
                return;
            }

            m_Warning = warning;
            Color color = Color.Lerp(Color.white, WarningColor, m_Warning);
            foreach (Material material in m_Materials)
            {
                if (material != null)
                {
                    material.color = color;
                }
            }
        }

        /// <summary>
        /// Puts the pivot so that the grip's middle sits where the hands hold it (humanoid,
        /// HandsPoint) or at the fixed place at the side of the body.
        /// </summary>
        private void Place()
        {
            if (m_RightShoulder == null || m_LeftShoulder == null)
            {
                m_Pivot.localPosition = m_FixedPosition;
                return;
            }

            Vector3 hands = HandsPoint(transform.InverseTransformPoint(m_RightShoulder.position),
                transform.InverseTransformPoint(m_LeftShoulder.position), m_ArmLength, m_BodyRadius, m_Offset);
            float gripMiddle = (GripHandHeight - PoliticalShift.Characters.HumanActions.SecondHandOffset * 0.5f) * m_Pivot.localScale.y;
            m_Pivot.localPosition = hands - m_Pivot.localRotation * Vector3.up * gripMiddle;
        }

        private void MoveTo(Quaternion rotation, Vector3 offset, float scale, float seconds)
        {
            m_FromOffset = m_Offset;
            m_ToOffset = offset;
            m_FromRotation = m_Pivot.localRotation;
            m_FromScale = m_Pivot.localScale.x;
            m_ToRotation = rotation;
            m_ToScale = scale;
            m_Elapsed = 0f;
            m_Duration = Mathf.Max(0.01f, seconds);
        }

        private void Build(Vector2 bodySize)
        {
            m_Pivot = new GameObject("Voter Bat").transform;
            m_Pivot.SetParent(transform, false);
            // Right shoulder, a little in front of the body.
            m_FixedPosition = new Vector3(bodySize.x * 0.5f + 0.06f, bodySize.y * 0.72f, 0.12f);
            m_BodyRadius = bodySize.x * 0.5f;
            m_Pivot.localPosition = m_FixedPosition;

            // The squeaky hammer with its own materials (tinted for the warning). Its ribbed grip
            // runs from 0 to GripLength: the top hand at GripHandHeight, the other one
            // HumanActions.SecondHandOffset below it, both on the grip.
            ToolModels models = ToolModels.Instance;
            ToolModels.CreateHeld(models != null ? models.SqueakyHammer : null, m_Pivot, true, m_Materials);

            m_Grip = new GameObject("Hands").transform;
            m_Grip.SetParent(m_Pivot, false);
            m_Grip.localPosition = new Vector3(0f, GripHandHeight, 0f);
        }

        #endregion
    }
}
