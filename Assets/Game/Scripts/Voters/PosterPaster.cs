using PoliticalShift.Characters;
using UnityEngine;

namespace PoliticalShift.Voters
{
    /**
     * The figure on the ladder at the campaign billboard (#3538): holds the paste brush
     * with both hands (HumanActions.HoldWithBothHands) and works on the poster in a loop -
     * long strokes up and down, then wide strokes to the side to smooth the sheet, then a
     * short pause to look round. The brush moves in the plane of the poster, so its head
     * stays on the sheet and the figure stays where it stands on the rung.
     *
     * Sits next to the Bystander, which sizes the figure like a voter and builds its
     * avatar; the brush is a separate object of the scene that this component takes over
     * at runtime (it must not be static, or batching would freeze it).
     *
     * Shifts (#3566, WorkShift): another person takes over now and then - the brush goes into
     * the new hands (Bystander.Rebuilt) - and while nobody works the brush is gone too
     * (SetPresent). The poster gets further with every shift (SetPastedStrips): a copy of it
     * that shows only the strips pasted so far, from the left; the poster itself is static.
     */
    [RequireComponent(typeof(Bystander))]
    public class PosterPaster : MonoBehaviour
    {
        public enum Phase { Paste, Smooth, Pause }

        /// <summary>How far the middle of the brush head stays off the sheet (m): the bristles stick out that far.</summary>
        public const float BristleClearance = 0.05f;

        [Tooltip("The paste brush. Its handle end is the end nearer to the figure.")]
        [SerializeField]
        private Transform m_Brush;

        [Tooltip("Where along the brush (0 = handle end, 1 = head) the top hand holds it.")]
        [SerializeField, Range(0f, 1f)]
        private float m_Grip = 0.22f;

        [Tooltip("Seconds of pasting (up and down), smoothing (side to side) and pausing.")]
        [SerializeField]
        private Vector3 m_PhaseSeconds = new(6f, 4f, 2.5f);

        [Tooltip("Half the length of a stroke up and down / to the side (m).")]
        [SerializeField]
        private Vector2 m_Stroke = new(0.16f, 0.12f);

        [Tooltip("Strokes per second.")]
        [SerializeField, Min(0.05f)]
        private float m_StrokesPerSecond = 0.9f;

        [Tooltip("How far in front of the shoulders the top hand holds the brush, in arm lengths.")]
        [SerializeField, Range(0.3f, 0.95f)]
        private float m_Reach = 0.7f;

        [Tooltip("The poster on the billboard (#3566): pasted strip by strip over the day. Empty = always all of it.")]
        [SerializeField]
        private MeshRenderer m_Poster;

        [Tooltip("The poster's own mesh: while playing, static batching puts a combined one into its MeshFilter.")]
        [SerializeField]
        private Mesh m_PosterMesh;

        [Tooltip("Strips the poster is pasted in.")]
        [SerializeField, Min(1)]
        private int m_PosterStrips = 6;

        private GameObject m_PastedPoster;
        private Mesh m_PastedMesh;
        private int m_PastedShown = -1;

        private Transform m_GripPoint;
        private Vector3 m_RestPosition;
        private Vector3 m_Handle, m_Head;
        private float m_PosterDistance;
        private HumanActions m_Actions;
        private HumanEmote m_Emote;
        private Phase m_Shown = (Phase)(-1);
        private float m_Started;

        /// <summary>The phase <paramref name="time"/> seconds into the loop of <paramref name="seconds"/> (paste, smooth, pause).</summary>
        public static Phase PhaseAt(float time, Vector3 seconds)
        {
            float paste = Mathf.Max(0.1f, seconds.x), smooth = Mathf.Max(0.1f, seconds.y), pause = Mathf.Max(0.1f, seconds.z);
            float t = Mathf.Repeat(time, paste + smooth + pause);
            return t < paste ? Phase.Paste : t < paste + smooth ? Phase.Smooth : Phase.Pause;
        }

        /// <summary>
        /// How far the brush is off its rest at <paramref name="time"/> in <paramref name="phase"/>:
        /// x = up, y = to the side (m), within <paramref name="stroke"/>. Smooth and continuous.
        /// </summary>
        public static Vector2 StrokeOffset(Phase phase, float time, Vector2 stroke, float strokesPerSecond)
        {
            float a = time * strokesPerSecond * Mathf.PI * 2f;
            switch (phase)
            {
                case Phase.Paste:
                    return new Vector2(stroke.x * Mathf.Sin(a), 0.05f * Mathf.Sin(a * 0.25f));
                case Phase.Smooth:
                    return new Vector2(0.06f * Mathf.Sin(a * 0.5f), stroke.y * Mathf.Sin(a * 0.7f));
                default:
                    return Vector2.zero;
            }
        }

        private void Start()
        {
            if (m_Brush == null || !Ends(m_Brush, transform.position, out m_Handle, out m_Head))
            {
                Debug.LogWarning($"{nameof(PosterPaster)} on {name}: no brush.", this);
                enabled = false;
                return;
            }

            // The sheet lies where the head of the brush touches it, across the figure's view; the
            // bristles stick out beyond the middle of the head, so stop a few centimetres short.
            m_PosterDistance = Vector3.Dot(m_Head - transform.position, transform.forward) - BristleClearance;
            m_Started = Time.time - Mathf.Abs(GetInstanceID() % 7) * 0.9f;

            // Another person on the ladder (#3566): the brush goes into the new hands.
            if (TryGetComponent(out Bystander bystander))
                bystander.Rebuilt += OnRebuilt;
        }

        private void OnDestroy()
        {
            if (TryGetComponent(out Bystander bystander))
                bystander.Rebuilt -= OnRebuilt;
            if (m_PastedMesh != null)
                Destroy(m_PastedMesh);
        }

        /// <summary>Strips the poster is pasted in (#3566).</summary>
        public int PosterStrips => m_PosterStrips;

        /// <summary>Strips shown pasted right now; -1 = the whole poster as placed.</summary>
        public int PastedStrips => m_PastedShown;

        /// <summary>
        /// Puts <paramref name="material"/> on the poster and on its pasted copy (#3512: the
        /// running duel's billboard, DuelBillboard) - a copy made later takes it too.
        /// </summary>
        public void SetPosterMaterial(Material material)
        {
            if (m_Poster != null)
                m_Poster.sharedMaterial = material;
            if (m_PastedPoster != null && m_PastedPoster.TryGetComponent(out MeshRenderer pasted))
                pasted.sharedMaterial = material;
        }

        /// <summary>Somebody works on the ladder (true) or nobody (false, #3566): the brush is there only with him.</summary>
        public void SetPresent(bool present)
        {
            if (m_Brush != null && m_Brush.gameObject.activeSelf != present)
                m_Brush.gameObject.SetActive(present);
        }

        /// <summary>
        /// Shows <paramref name="strips"/> of PosterStrips pasted (#3566), from the left as seen
        /// from the ladder: a copy of the poster cut off there; the rest of the board is bare.
        /// </summary>
        public void SetPastedStrips(int strips)
        {
            strips = Mathf.Clamp(strips, 0, m_PosterStrips);
            if (m_Poster == null || strips == m_PastedShown)
                return;

            MeshFilter filter = m_Poster.GetComponent<MeshFilter>();
            Mesh source = m_PosterMesh != null ? m_PosterMesh : filter != null ? filter.sharedMesh : null;
            if (source == null || !source.isReadable)
                return;

            if (m_PastedPoster == null)
            {
                // The poster is static (batched): its copy, which is not, shows the progress.
                m_PastedPoster = new GameObject(m_Poster.name + " (pasted)") { layer = m_Poster.gameObject.layer };
                m_PastedPoster.transform.SetPositionAndRotation(m_Poster.transform.position, m_Poster.transform.rotation);
                m_PastedPoster.transform.localScale = m_Poster.transform.lossyScale;
                m_PastedMesh = new Mesh { name = source.name + " (pasted)" };
                m_PastedPoster.AddComponent<MeshFilter>().sharedMesh = m_PastedMesh;
                var renderer = m_PastedPoster.AddComponent<MeshRenderer>();
                renderer.sharedMaterials = m_Poster.sharedMaterials;
                renderer.shadowCastingMode = m_Poster.shadowCastingMode;
                renderer.receiveShadows = m_Poster.receiveShadows;
                renderer.renderingLayerMask = m_Poster.renderingLayerMask;
                renderer.lightProbeUsage = m_Poster.lightProbeUsage;
                if (m_Poster.gameObject.scene.IsValid())
                    UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(m_PastedPoster, m_Poster.gameObject.scene);
                m_Poster.enabled = false;
            }

            CutPoster(source, m_PastedMesh, strips / (float)m_PosterStrips);
            m_PastedShown = strips;
        }

        /// <summary>
        /// <paramref name="target"/> = <paramref name="poster"/> cut off after <paramref name="fraction"/>
        /// of its width, along its longest horizontal axis, starting at the end that lies to the
        /// left of a reader standing in front (the end with the smaller u: where the image starts).
        /// A flat poster whose u runs along that axis is cut cleanly, its picture not squeezed.
        /// </summary>
        public static void CutPoster(Mesh poster, Mesh target, float fraction)
        {
            Vector3[] vertices = poster.vertices;
            Vector2[] uvs = poster.uv;
            Bounds bounds = poster.bounds;
            int axis = bounds.size.x >= bounds.size.z ? 0 : 2;
            float min = bounds.min[axis], max = bounds.max[axis];

            // u at both ends of the axis (the first vertex found there).
            float uMin = 0f, uMax = 1f;
            for (int i = 0; i < vertices.Length; i++)
            {
                if (Mathf.Abs(vertices[i][axis] - min) < 1e-4f) uMin = uvs[i].x;
                if (Mathf.Abs(vertices[i][axis] - max) < 1e-4f) uMax = uvs[i].x;
            }

            bool fromMin = uMin <= uMax;
            float start = fromMin ? min : max, end = fromMin ? max : min;
            float uStart = fromMin ? uMin : uMax, uEnd = fromMin ? uMax : uMin;
            float f = Mathf.Clamp01(fraction);
            float cut = Mathf.Lerp(start, end, f);
            float uCut = Mathf.Lerp(uStart, uEnd, f);

            var cutVertices = (Vector3[])vertices.Clone();
            var cutUvs = (Vector2[])uvs.Clone();
            for (int i = 0; i < cutVertices.Length; i++)
            {
                float t = Mathf.Abs(end - start) > 1e-6f ? (cutVertices[i][axis] - start) / (end - start) : 0f;
                if (t > f)
                {
                    cutVertices[i][axis] = cut;
                    cutUvs[i].x = uCut;
                }
            }

            target.Clear();
            target.vertices = cutVertices;
            target.uv = cutUvs;
            target.normals = poster.normals;
            target.triangles = poster.triangles;
            target.RecalculateBounds();
        }

        /// <summary>The figure was built anew (#3566): the brush goes into the new hands.</summary>
        private void OnRebuilt()
        {
            m_Shown = (Phase)(-1);
            if (m_GripPoint != null)
                TakeBrush();
        }

        private void Update()
        {
            if (m_Brush == null)
                return;

            if (m_GripPoint == null && !TakeBrush())
                return;

            float time = Time.time - m_Started;
            Phase phase = PhaseAt(time, m_PhaseSeconds);
            Vector2 offset = StrokeOffset(phase, time, m_Stroke, m_StrokesPerSecond);

            // Up and sideways in the plane of the poster (the figure faces it): the head stays on the sheet.
            m_GripPoint.position = m_RestPosition + Vector3.up * offset.x + transform.right * offset.y;

            if (phase != m_Shown && m_Emote != null)
            {
                m_Shown = phase;
                // The hands stay on the brush; only the body and the head take part.
                m_Emote.Show(HandPose.Relaxed, phase == Phase.Pause ? BodyMotion.Tilt : phase == Phase.Smooth ? BodyMotion.Lean : BodyMotion.Breathe);
            }
        }

        /// <summary>
        /// Once the Bystander built the avatar: puts the brush into the figure's hands - the grip
        /// in front of the chest within reach, the head on the sheet - and lets both hands hold it.
        /// </summary>
        private bool TakeBrush()
        {
            Transform visual = transform.Find("Visual");
            if (visual == null || !visual.TryGetComponent(out m_Actions) || !visual.TryGetComponent(out Animator animator) || animator.avatar == null)
                return false;
            visual.TryGetComponent(out m_Emote);

            Transform right = animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
            Transform left = animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
            if (right == null || left == null)
                return false;

            Vector3 forward = transform.forward, side = transform.right;
            float reach = m_Actions.ArmLength;
            Vector3 shoulders = (right.position + left.position) * 0.5f;
            Vector3 grip = shoulders + forward * (reach * m_Reach) - Vector3.up * (reach * 0.25f) + side * (reach * 0.1f);

            // The brush keeps its length from the grip to the head; the head rests on the sheet,
            // a little to the left of the grip and as high as the length allows.
            Vector3 handleToHead = m_Head - m_Handle;
            float length = handleToHead.magnitude * (1f - m_Grip);
            float toSheet = Mathf.Max(0.05f, m_PosterDistance - Vector3.Dot(grip - transform.position, forward));
            float across = -0.12f;
            float upwards = Mathf.Sqrt(Mathf.Max(0.01f, length * length - toSheet * toSheet - across * across));
            Vector3 head = grip + forward * toSheet + side * across + Vector3.up * upwards;

            if (m_GripPoint == null)
            {
                m_GripPoint = new GameObject("Brush Grip").transform;
                m_GripPoint.SetParent(m_Brush.parent, false);
                Vector3 oldGrip = Vector3.Lerp(m_Handle, m_Head, m_Grip);
                m_GripPoint.SetPositionAndRotation(oldGrip, Quaternion.LookRotation(Vector3.Cross(handleToHead, side), handleToHead));
                m_Brush.SetParent(m_GripPoint, true);
            }

            // Turn the grip (and the brush with it) so the brush points from the new grip to the new head.
            m_GripPoint.SetPositionAndRotation(grip, Quaternion.LookRotation(Vector3.Cross(head - grip, side), head - grip));
            m_RestPosition = grip;
            m_Actions.HoldWithBothHands(m_GripPoint);
            return true;
        }

        /// <summary>The two ends of the brush's mesh (world): the one nearer to <paramref name="figure"/> is the handle.</summary>
        private static bool Ends(Transform brush, Vector3 figure, out Vector3 handle, out Vector3 head)
        {
            handle = head = Vector3.zero;
            MeshFilter filter = brush.GetComponent<MeshFilter>();
            if (filter == null || filter.sharedMesh == null)
                return false;

            // The brush is long and thin: its ends lie along the longest axis of its bounds.
            Bounds bounds = filter.sharedMesh.bounds;
            Vector3 size = bounds.size;
            Vector3 axis = size.x >= size.y && size.x >= size.z ? Vector3.right : size.y >= size.z ? Vector3.up : Vector3.forward;
            float low = float.MaxValue, high = float.MinValue;
            Vector3 lowSum = Vector3.zero, highSum = Vector3.zero;
            int lowCount = 0, highCount = 0;
            Vector3[] vertices = filter.sharedMesh.vertices;
            foreach (Vector3 v in vertices)
            {
                float d = Vector3.Dot(v, axis);
                low = Mathf.Min(low, d);
                high = Mathf.Max(high, d);
            }

            float cut = (high - low) * 0.15f;
            foreach (Vector3 v in vertices)
            {
                float d = Vector3.Dot(v, axis);
                if (d <= low + cut) { lowSum += v; lowCount++; }
                else if (d >= high - cut) { highSum += v; highCount++; }
            }

            if (lowCount == 0 || highCount == 0)
                return false;

            Vector3 a = brush.TransformPoint(lowSum / lowCount), b = brush.TransformPoint(highSum / highCount);
            bool aNearer = (a - figure).sqrMagnitude < (b - figure).sqrMagnitude;
            handle = aNearer ? a : b;
            head = aNearer ? b : a;
            return true;
        }
    }
}
