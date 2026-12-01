using System;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;

namespace PoliticalShift.Characters
{
    /// <summary>
    /// The NPC review (#3654), for the team, in the scene NpcReview (not in the build): one
    /// figure at a time, built as the game builds it - a voter (CharacterGenome.Generate with
    /// the real catalog: human look, face, body scale), an election helper (HelperShirt) or a
    /// guard (GuardOutfit) - idling on a slowly turning stand.
    /// Left click = ok, right click = rejected, then straight on to the next figure;
    /// Backspace = back to the figure before to correct its verdict, Space = skip,
    /// Tab = the next kind of figure, P = stop or start the turning. Every verdict goes to
    /// <see cref="NpcReviewLog"/> at once (Recordings/npc-review/ratings.jsonl), with the kind;
    /// the evaluation is in the editor menu Tools > Political Shift > NPC Review. The scene
    /// shows what the buttons do and confirms every verdict for a moment (<see cref="NpcReviewOverlay"/>).
    /// </summary>
    public class NpcReviewStage : MonoBehaviour
    {
        [SerializeField]
        private CharacterPartCatalog m_Catalog;

        [Tooltip("Seed of the first figure, e.g. to look at a rated one again. 0 = random.")]
        [SerializeField]
        private int m_FirstSeed;

        [Tooltip("Kind of the first figure; Tab switches.")]
        [SerializeField]
        private NpcReviewKind m_FirstKind = NpcReviewKind.Voter;

        [Tooltip("What the figure stands on and turns with.")]
        [SerializeField]
        private Transform m_Turntable;

        [Tooltip("Degrees per second; 0 = still.")]
        [SerializeField]
        private float m_TurnSpeed = 30f;

        [Tooltip("Shows the face from the front: a child of the stand, put in front of the eyes of every figure.")]
        [SerializeField]
        private Camera m_FaceCamera;

        [Tooltip("How far the face camera stands in front of the eyes.")]
        [SerializeField]
        private float m_FaceDistance = 2.4f;

        [Tooltip("Font of the overlay: one with ✓ and ✗ or a fallback that has them (Barlow Condensed). Empty = Unity's built-in font, without the signs.")]
        [SerializeField]
        private Font m_Font;

        [Header("Election helpers")]
        [Tooltip("The shirts the game's helpers wear; a helper wears the one his seed picks.")]
        [SerializeField]
        private NpcReviewHelperStyle[] m_HelperStyles = new NpcReviewHelperStyle[0];

        [Header("Guards")]
        [SerializeField]
        private GameObject m_GuardCap;

        [SerializeField]
        private GameObject m_GuardBadge;

        [SerializeField]
        private GameObject m_GuardRadio;

        [SerializeField]
        private GameObject m_GuardBelt;

        private NpcReviewLog m_Log;
        private NpcReviewQueue m_Queue;
        private System.Random m_Seeds;
        private string m_Session;
        private int m_FileOk;
        private int m_FileRejected;
        private bool m_Turning = true;
        private string m_Error;

        private GameObject m_Figure;
        private CharacterGenome m_Genome;
        private (int seed, NpcReviewKind kind) m_FigureId;
        private int m_FigureStyle = -1;
        private NpcReviewRecord m_Description;

        // The next new voter, built ahead (inactive), so a verdict shows it without a hitch.
        // Helpers and guards build themselves when they come on screen (their own Awake), as in the game.
        private GameObject m_Ahead;
        private CharacterGenome m_AheadGenome;
        private (int seed, NpcReviewKind kind) m_AheadId;

        // The seed of the next new figure, rolled ahead for m_Ahead; 0 = not rolled yet.
        private int m_PeekedSeed;

        private NpcReviewOverlay m_Overlay;
        private readonly StringBuilder m_Text = new();

        public NpcReviewQueue Queue => m_Queue;

        public NpcReviewLog Log => m_Log;

        public string Session => m_Session;

        /// <summary>The figure on screen.</summary>
        public GameObject Figure => m_Figure;

        public CharacterGenome Genome => m_Genome;

        /// <summary>The last write failed (shown on screen); null when everything was saved.</summary>
        public string Error => m_Error;

        public NpcReviewOverlay Overlay => m_Overlay;

        private void Start()
        {
            m_Overlay = new NpcReviewOverlay(transform, m_Font);
            if (m_Catalog == null)
            {
                m_Error = "No character catalog on the NpcReviewStage.";
                Debug.LogError(m_Error, this);
                m_Overlay.Info = OverlayText;
                enabled = false;
                return;
            }

            if (m_Turntable == null)
                m_Turntable = transform;

            m_Log = new NpcReviewLog(NpcReviewLog.DefaultPath);
            m_Session = DateTime.UtcNow.ToString("yyyyMMdd-HHmmss") + "-" + Guid.NewGuid().ToString("N").Substring(0, 4);
            foreach (NpcReviewRecord verdict in NpcReviewLog.ReadEffective(m_Log.Path))
            {
                if (verdict.IsOk)
                    m_FileOk++;
                else
                    m_FileRejected++;
            }

            m_Seeds = new System.Random(Environment.TickCount);
            m_Queue = new NpcReviewQueue(NextSeed, m_FirstSeed, m_FirstKind);
            ShowCurrent();
        }

        private void Update()
        {
            if (m_Queue == null)
                return;

            m_Overlay.Tick(Time.unscaledTime);
            if (m_Turning && m_TurnSpeed != 0f)
                m_Turntable.Rotate(0f, m_TurnSpeed * Time.deltaTime, 0f, Space.World);

            Mouse mouse = Mouse.current;
            Keyboard keyboard = Keyboard.current;
            if (mouse != null && mouse.leftButton.wasPressedThisFrame)
                Rate(true);
            else if (mouse != null && mouse.rightButton.wasPressedThisFrame)
                Rate(false);
            else if (keyboard != null && keyboard.backspaceKey.wasPressedThisFrame)
                Back();
            else if (keyboard != null && keyboard.spaceKey.wasPressedThisFrame)
                Skip();
            else if (keyboard != null && keyboard.tabKey.wasPressedThisFrame)
                SwitchKind();
            else if (keyboard != null && keyboard.pKey.wasPressedThisFrame)
                m_Turning = !m_Turning;

            // One voter ahead: built the frame after a new figure came on screen.
            if (m_Ahead == null && !m_Queue.IsRevisit && m_Queue.Kind == NpcReviewKind.Voter)
                BuildAhead();
        }

        /// <summary>
        /// The verdict on the figure on screen: written to the file first, then the next
        /// figure. If it could not be written the figure stays and the error shows.
        /// </summary>
        public bool Rate(bool ok)
        {
            if (m_Queue == null || m_Genome == null)
                return false;

            bool correction = m_Queue.Verdict != null;
            NpcReviewKind kind = m_Queue.FigureKind;
            string styleName = kind == NpcReviewKind.Helper && m_FigureStyle >= 0 ? m_HelperStyles[m_FigureStyle].Name : null;
            NpcReviewRecord record = NpcReviewRecord.Create(m_Catalog, m_Genome, ok, m_Session, m_Queue.Index,
                correction, DateTime.UtcNow, kind, m_FigureStyle, styleName);
            try
            {
                m_Log.Append(record);
                m_Error = null;
            }
            catch (Exception exception)
            {
                m_Error = $"NICHT GESPEICHERT: {exception.Message}";
                Debug.LogError($"[{nameof(NpcReviewStage)}] The verdict on seed {record.seed} could not be saved to {m_Log.Path}: {exception}", this);
                m_Overlay.ShowNotSaved(Time.unscaledTime);
                m_Overlay.Info = OverlayText;
                return false;
            }

            m_Queue.Rate(ok);
            ShowCurrent();
            m_Overlay.ShowVerdict(ok, correction, Time.unscaledTime);
            return true;
        }

        public void Skip()
        {
            m_Queue?.Skip();
            ShowCurrent();
        }

        public void Back()
        {
            if (m_Queue != null && m_Queue.Back())
                ShowCurrent();
        }

        /// <summary>The next kind of figure (voter → helper → guard → voter), from the newest figure on.</summary>
        public void SwitchKind()
        {
            if (m_Queue != null)
                SetKind(NpcReviewKinds.Next(m_Queue.Kind));
        }

        public void SetKind(NpcReviewKind kind)
        {
            if (m_Queue == null)
                return;

            m_Queue.SetKind(kind);
            ShowCurrent();
        }

        private void ShowCurrent()
        {
            (int seed, NpcReviewKind kind) id = (m_Queue.Seed, m_Queue.FigureKind);
            if (m_Figure != null && m_FigureId == id)
            {
                m_Overlay.ShowKind(NpcReviewKinds.Label(m_Queue.Kind));
                return;
            }

            if (m_Figure != null)
                Destroy(m_Figure);

            if (m_Ahead != null && m_AheadId == id)
            {
                m_Figure = m_Ahead;
                m_Genome = m_AheadGenome;
                m_Ahead = null;
                m_AheadGenome = null;
            }
            else
            {
                m_Figure = Build(id.seed, id.kind, out m_Genome);
            }

            // A voter built ahead whose seed went to a figure of another kind (Tab): never to be shown.
            if (m_Ahead != null && m_AheadId.seed != m_PeekedSeed)
            {
                Destroy(m_Ahead);
                m_Ahead = null;
                m_AheadGenome = null;
            }

            m_FigureId = id;
            m_FigureStyle = id.kind == NpcReviewKind.Helper ? NpcReviewKinds.StyleFor(id.seed, m_HelperStyles.Length) : -1;
            m_Figure.SetActive(true);
            if (id.kind != NpcReviewKind.Voter)
            {
                // Helpers and guards dressed themselves on Awake just now (HelperShirt, GuardOutfit), as in the game.
                var appearance = m_Figure.GetComponent<CharacterAppearance>();
                if (id.kind == NpcReviewKind.Helper)
                    appearance.BuildAvatar(); // as CountingHelper gives his helper one (the guard builds his own)
                m_Genome = appearance.Genome;
            }

            m_Description = NpcReviewRecord.Describe(m_Catalog, m_Genome);
            FrameFace();
            m_Overlay.Info = OverlayText;
            m_Overlay.ShowCorrection(m_Queue.Verdict);
            m_Overlay.ShowKind(NpcReviewKinds.Label(m_Queue.Kind));
        }

        /// <summary>Builds the next new voter now: its seed is rolled ahead and handed to the queue when it asks (NextSeed).</summary>
        private void BuildAhead()
        {
            if (m_PeekedSeed == 0)
                m_PeekedSeed = m_Seeds.Next(1, int.MaxValue);
            m_Ahead = Build(m_PeekedSeed, NpcReviewKind.Voter, out m_AheadGenome);
            m_AheadId = (m_PeekedSeed, NpcReviewKind.Voter);
        }

        /// <summary>The seed of every new figure (the queue asks): the one rolled ahead, if there is one.</summary>
        private int NextSeed()
        {
            int seed = m_PeekedSeed != 0 ? m_PeekedSeed : m_Seeds.Next(1, int.MaxValue);
            m_PeekedSeed = 0;
            return seed;
        }

        /// <summary>The face camera in front of the eyes of the figure on screen - the figures differ in height, hats on top.</summary>
        private void FrameFace()
        {
            if (m_FaceCamera == null)
                return;

            var appearance = m_Figure.GetComponent<CharacterAppearance>();
            Transform head = appearance.Bones != null ? appearance.Bones[HumanRig.Head] : null;
            Transform eyes = head != null ? head.Find("Eyes") : null;
            Vector3 face;
            if (eyes != null)
            {
                face = eyes.position;
            }
            else
            {
                // A kit body: the eyes' height of the genome on the stand.
                float y = (m_Genome.Human.EyesBottom + m_Genome.Human.EyesTop) * 0.5f * m_Genome.BodyScale.y;
                face = m_Figure.transform.TransformPoint(new Vector3(0f, y, 0f));
            }

            Transform stand = m_FaceCamera.transform.parent != null ? m_FaceCamera.transform.parent : m_Turntable;
            Vector3 local = stand.InverseTransformPoint(face);
            m_FaceCamera.transform.localPosition = new Vector3(0f, local.y, m_FaceDistance);
            m_FaceCamera.transform.LookAt(stand.TransformPoint(new Vector3(0f, local.y, 0f)));
        }

        /// <summary>
        /// A figure of <paramref name="kind"/> from <paramref name="seed"/>, inactive, on the stand.
        /// A voter is built here (as VoterNpc rolls one); a helper or a guard is set up and builds
        /// itself on activation - <paramref name="genome"/> is then null until it did.
        /// </summary>
        private GameObject Build(int seed, NpcReviewKind kind, out CharacterGenome genome)
        {
            var figure = new GameObject($"{NpcReviewKinds.Label(kind)} {seed}");
            figure.SetActive(false);
            figure.transform.SetParent(m_Turntable, false);
            var appearance = figure.AddComponent<CharacterAppearance>();
            appearance.Initialize(m_Catalog, seed);
            genome = null;
            switch (kind)
            {
                case NpcReviewKind.Helper:
                    int style = NpcReviewKinds.StyleFor(seed, m_HelperStyles.Length);
                    NpcReviewHelperStyle shirt = style >= 0 ? m_HelperStyles[style] : new NpcReviewHelperStyle();
                    figure.AddComponent<HelperShirt>().Initialize(shirt.Colour, shirt.LongSleeves, shirt.Lettering);
                    break;
                case NpcReviewKind.Guard:
                    figure.AddComponent<GuardOutfit>().Initialize(m_Catalog, seed, m_GuardCap, m_GuardBadge, m_GuardRadio, m_GuardBelt);
                    break;
                default:
                    genome = CharacterGenome.Generate(m_Catalog, seed);
                    appearance.Apply(genome);

                    // The idle of the locomotion: the figure turns with the stand, but stays in place.
                    appearance.BuildAvatar();
                    break;
            }

            return figure;
        }

        /// <summary>What the overlay shows top left (rich text, German): seed, counts, parts per slot, the look and the file.</summary>
        public string OverlayText
        {
            get
            {
                m_Text.Clear();
                if (m_Error != null)
                    m_Text.AppendLine($"<color=#ff6060>{m_Error}</color>");

                if (m_Queue == null || m_Description == null)
                    return m_Text.ToString().TrimEnd();

                m_Text.Append($"{NpcReviewKinds.Label(m_Queue.FigureKind)}   ·   Seed {m_Queue.Seed}   ·   Figur {m_Queue.Index + 1}");
                if (m_Queue.Verdict != null)
                    m_Text.Append("   <color=#ffd54a>(Korrektur)</color>");
                m_Text.AppendLine();
                m_Text.AppendLine($"Diese Sitzung: {m_Queue.OkCount} OK, {m_Queue.RejectedCount} abgelehnt   ·   " +
                                  $"In der Datei: {m_FileOk + m_Queue.OkCount} OK, {m_FileRejected + m_Queue.RejectedCount} abgelehnt");
                m_Text.AppendLine();
                foreach (NpcReviewPart part in m_Description.parts)
                {
                    string colour = part.recolored ? $"  ({part.color.name})" : string.Empty;
                    m_Text.AppendLine($"{part.slot}: {(part.IsEmpty ? "–" : part.part)}{colour}");
                }

                NpcReviewLook look = m_Description.look;
                if (look.human)
                {
                    string outfit = look.outfit != "None" ? $"Outfit {look.outfit}, " : string.Empty;
                    m_Text.AppendLine($"{outfit}Haare {look.hair} ({look.hairColor.name}), Haut {look.skin.name}");
                    m_Text.AppendLine($"Augen {look.eyes}, Brauen {look.brows}, Mund {look.mouth}, Nase {look.nose}");
                    if (look.outfit == "None")
                        m_Text.AppendLine($"Shirt {look.shirt.name}, Hose {look.pants.name}, Schuhe {look.shoes.name}");
                }

                if (m_Queue.FigureKind == NpcReviewKind.Helper && m_FigureStyle >= 0)
                    m_Text.AppendLine($"Schriftzug {m_HelperStyles[m_FigureStyle].Name}");

                m_Text.AppendLine();
                m_Text.Append($"<size=16>Datei: {m_Log.Path}</size>");
                return m_Text.ToString();
            }
        }

        private void OnDestroy()
        {
            if (m_Ahead != null)
                Destroy(m_Ahead);
        }
    }
}
