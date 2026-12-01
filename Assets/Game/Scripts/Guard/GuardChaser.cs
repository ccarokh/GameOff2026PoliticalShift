using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace PoliticalShift.Guard
{
    /**
     * Runs a guard's chase of the player in the scene (#3539, rules in GuardChase): he calls
     * out (the red "!" of his GuardSight stays up for the whole chase), turns to the player,
     * then runs after them along the NavMesh. His figure jogs by itself - the walk blends by
     * the speed it actually moves (HumanLocomotion). Out of his sight he runs to where he saw
     * them last and looks round there: he doesn't know where they went, so hiding works.
     *
     * What he sees is the free line from his eye to the player's head (GuardSight.HasLineToPlayer,
     * the same line that hides a crouched player behind a counter, #3570); a player in a booth
     * cannot be grabbed and counts as out of sight. The guard script that owns him decides
     * what a catch costs and where he goes afterwards: the post guard walks back to his post
     * (ReturnHome), the supervisor takes up his patrol again.
     *
     * Added by the guard scripts themselves (Apply); one per guard.
     */
    public class GuardChaser : MonoBehaviour
    {
        /// <summary>How often (s) the way to the player is found again: they keep moving.</summary>
        private const float RepathSeconds = 0.3f;

        /// <summary>How fast (degrees per second) he turns towards the player or along his way.</summary>
        private const float TurnSpeed = 540f;

        /// <summary>The "!" stays this long after each frame of the chase: it goes a beat after the chase.</summary>
        private const float AlarmHold = 0.5f;

        /// <summary>How fast (degrees per second) he turns round where he lost the player.</summary>
        private const float LookRoundSpeed = 120f;

        private static readonly List<GuardChaser> s_Chasing = new();

        private readonly List<Vector3> m_Path = new();

        /// <summary>The way found reaches its target; else it only comes near (#3687).</summary>
        private bool m_PathReaches;

        /// <summary>Seconds without any way to walk (#3687).</summary>
        private float m_Stuck;
        private GuardChaseSettings m_Settings;
        private GuardSight m_Sight;
        private GuardChase m_Chase;
        private int m_StartOutfit;
        private Action m_OnCaught;
        private Action<ChaseEnd> m_OnGaveUp;
        private float m_RepathIn;
        private Vector3 m_PathTarget;
        private Vector3 m_LastSeen;

        private bool m_Returning;
        private Vector3 m_Home;
        private Quaternion m_HomeFacing;
        private float m_ReturnSpeed;
        private Action m_OnHome;

        /// <summary>How many guards are after the player right now - for the HUD line.</summary>
        public static int Chasing
        {
            get
            {
                s_Chasing.RemoveAll(c => c == null || !c.IsChasing);
                return s_Chasing.Count;
            }
        }

        public GuardChaseSettings Settings
        {
            get => m_Settings ??= new GuardChaseSettings();
            set => m_Settings = value;
        }

        /// <summary>The chase running right now, or the last one (null before the first).</summary>
        public GuardChase Chase => m_Chase;

        /// <summary>He is after the player (calling out or running).</summary>
        public bool IsChasing => m_Chase != null && !m_Chase.IsOver;

        /// <summary>He is chasing, or walking back to his post afterwards (ReturnHome): his own routine waits.</summary>
        public bool IsBusy => IsChasing || m_Returning;

        /// <summary>How the last chase ended (None while one runs or before the first).</summary>
        public ChaseEnd LastEnd => m_Chase != null ? m_Chase.End : ChaseEnd.None;

        /// <summary>The chaser on <paramref name="guard"/>, added if missing, with <paramref name="settings"/>.</summary>
        public static GuardChaser Apply(Component guard, GuardChaseSettings settings)
        {
            if (!guard.TryGetComponent(out GuardChaser chaser))
            {
                chaser = guard.gameObject.AddComponent<GuardChaser>();
            }

            chaser.Settings = settings;
            return chaser;
        }

        /// <summary>
        /// He has seen an attack: he calls out and goes after the player. <paramref name="caught"/>
        /// runs when he grabs them, <paramref name="gaveUp"/> when he lets them go (with why).
        /// False (and nothing happens) when no chase may start (GuardChaseRules.CanStart) or he is
        /// after the player already. <paramref name="holdSeconds"/>: he was attacked himself and
        /// may not grab before that (#3612, GuardChaseRules.HoldAfterAttack); 0 = only his call.
        /// </summary>
        public bool Begin(Action caught, Action<ChaseEnd> gaveUp, float holdSeconds = 0f)
        {
            GameManager manager = GameManager.Instance;
            if (IsChasing || manager == null || manager.Player == null)
            {
                return false;
            }

            PoliticalShift.Health.PlayerHealth health = manager.Player.GetComponent<PoliticalShift.Health.PlayerHealth>();
            if (!GuardChaseRules.CanStart(PoliticalShift.Tools.PlayerWeapons.Truce, !manager.IsInMainMenu && !manager.IsElectionOver,
                    health != null && health.IsKnockedOut, manager.IsArrested))
            {
                return false;
            }

            m_Sight = GetComponent<GuardSight>();
            m_Chase = new GuardChase(Settings);
            m_Chase.HoldFor(holdSeconds);
            m_StartOutfit = manager.Disguise != null ? manager.Disguise.CurrentOutfit : DisguiseState.OwnClothes;
            m_OnCaught = caught;
            m_OnGaveUp = gaveUp;
            m_LastSeen = manager.Player.transform.position;
            m_Returning = false;
            m_Path.Clear();
            m_RepathIn = 0f;
            if (!s_Chasing.Contains(this))
            {
                s_Chasing.Add(this);
            }

            Alarm();
            return true;
        }

        /// <summary>Calls a running chase off (night begins, he is needed elsewhere); nobody is told.</summary>
        public void Stop()
        {
            if (m_Chase != null)
            {
                m_Chase.Stop();
            }

            m_Returning = false;
            m_Path.Clear();
        }

        /// <summary>
        /// Walks him back to <paramref name="home"/> at <paramref name="speed"/> after a chase and
        /// turns him to <paramref name="facing"/> there; then <paramref name="arrived"/> runs.
        /// </summary>
        public void ReturnHome(Vector3 home, Quaternion facing, float speed, Action arrived)
        {
            m_Returning = true;
            m_Home = home;
            m_HomeFacing = facing;
            m_ReturnSpeed = Mathf.Max(0.1f, speed);
            m_OnHome = arrived;
            m_Path.Clear();
            m_RepathIn = 0f;
        }

        private void OnDisable()
        {
            s_Chasing.Remove(this);
        }

        private void Update()
        {
            if (IsChasing)
            {
                UpdateChase();
            }
            else if (m_Returning)
            {
                UpdateReturn();
            }
        }

        private void UpdateChase()
        {
            GameManager manager = GameManager.Instance;
            if (manager == null || manager.Player == null || manager.IsInMainMenu || manager.IsElectionOver)
            {
                Finish(m_Chase.Stop());
                return;
            }

            Transform player = manager.Player.transform;
            PoliticalShift.Health.PlayerHealth health = manager.Player.GetComponent<PoliticalShift.Health.PlayerHealth>();
            float distance = Flat(player.position - transform.position).magnitude;
            bool canGrab = health == null || health.CanBeHit;
            bool sees = m_Sight == null || m_Sight.HasLineToPlayer();
            bool disguised = manager.Disguise != null && manager.Disguise.CurrentOutfit != m_StartOutfit;
            bool down = (health != null && health.IsKnockedOut) || manager.IsArrested;

            ChaseEnd end = m_Chase.Tick(Time.deltaTime, distance, sees, canGrab, disguised, PoliticalShift.Tools.PlayerWeapons.Truce, down);
            if (end != ChaseEnd.None)
            {
                Finish(end);
                return;
            }

            Alarm();
            bool inSight = sees && canGrab;
            if (inSight)
            {
                m_LastSeen = player.position;
            }

            if (!m_Chase.IsRunning)
            {
                // Calling out: he stands and stares at the player.
                Face(player.position);
                return;
            }

            // After the player while he sees them, up to a step short of them; out of sight, to
            // where he saw them last, and there he looks round - he doesn't know where they went.
            Vector3 target = GuardChaseRules.Target(inSight, player.position, m_LastSeen);
            float stopAt = inSight ? Settings.GrabRange * 0.8f : 0.3f;
            if (Flat(target - transform.position).magnitude > stopAt)
            {
                Vector3 next = Move(target, Settings.RunSpeed);
                Face(inSight ? player.position : next);
            }
            else if (inSight)
            {
                Face(player.position);
            }
            else
            {
                transform.Rotate(0f, LookRoundSpeed * Time.deltaTime, 0f);
            }
        }

        private void UpdateReturn()
        {
            if (Flat(m_Home - transform.position).sqrMagnitude < 0.0025f)
            {
                transform.rotation = Quaternion.RotateTowards(transform.rotation, m_HomeFacing, TurnSpeed * Time.deltaTime);
                if (Quaternion.Angle(transform.rotation, m_HomeFacing) < 1f)
                {
                    transform.rotation = m_HomeFacing;
                    m_Returning = false;
                    Action arrived = m_OnHome;
                    m_OnHome = null;
                    arrived?.Invoke();
                }

                return;
            }

            Vector3 next = Move(m_Home, m_ReturnSpeed);
            Face(next);

            // No way back over the NavMesh for a while (#3687): back at his post once the player
            // doesn't see him - he must not stand about forever, and never walk through a wall.
            if (GuardPathRules.SetsHome(m_Stuck, SeenByPlayer()))
            {
                transform.position = m_Home;
                transform.rotation = m_HomeFacing;
                m_Path.Clear();
                m_Stuck = 0f;
            }
        }

        /// <summary>Whether the player could see him now: in the view, nothing in between.</summary>
        private bool SeenByPlayer()
        {
            GameManager manager = GameManager.Instance;
            Camera view = manager != null && manager.Player != null && manager.Player.Camera != null ? manager.Player.Camera.ViewCamera : null;
            if (view == null)
            {
                return false;
            }

            Vector3 head = transform.position + Vector3.up * 1.6f;
            Vector3 seen = view.WorldToViewportPoint(head);
            if (seen.z <= 0f || seen.x < -0.1f || seen.x > 1.1f || seen.y < -0.1f || seen.y > 1.1f)
            {
                return false;
            }

            foreach (RaycastHit hit in Physics.RaycastAll(view.transform.position, head - view.transform.position, Vector3.Distance(view.transform.position, head), ~0, QueryTriggerInteraction.Ignore))
            {
                if (!hit.collider.transform.IsChildOf(transform) && hit.collider.GetComponentInParent<Player.PlayerController>() == null && hit.collider.attachedRigidbody == null)
                {
                    return false;
                }
            }

            return true;
        }

        private void Finish(ChaseEnd end)
        {
            s_Chasing.Remove(this);
            m_Path.Clear();
            if (end == ChaseEnd.Caught)
            {
                m_OnCaught?.Invoke();
            }
            else if (end != ChaseEnd.Stopped)
            {
                m_OnGaveUp?.Invoke(end);
            }
        }

        /// <summary>One step towards <paramref name="target"/> along the NavMesh; returns the corner he heads for.</summary>
        private Vector3 Move(Vector3 target, float speed)
        {
            m_RepathIn -= Time.deltaTime;
            // Without any way he tries again in the usual rhythm, not every frame (#3687).
            if ((m_Path.Count == 0 && m_PathReaches) || m_RepathIn <= 0f || Flat(target - m_PathTarget).sqrMagnitude > 0.25f)
            {
                m_RepathIn = RepathSeconds;
                m_PathTarget = target;
                FindPath(target);
            }

            if (m_Path.Count == 0)
            {
                // No way over the NavMesh (#3687): he stands - never straight through a wall.
                m_Stuck += Time.deltaTime;
                return target;
            }

            m_Stuck = 0f;
            Vector3 next = m_Path[0];
            next.y = transform.position.y;
            Vector3 to = next - transform.position;
            float step = speed * Time.deltaTime;
            if (to.magnitude <= step)
            {
                transform.position = next;
                m_Path.RemoveAt(0);

                // At the end of the way: the last bit to the target only if the way reached it.
                if (m_Path.Count == 0 && m_PathReaches && GuardPathRules.TakesLastStep(true, Flat(target - next).magnitude))
                {
                    m_Path.Add(target);
                }
            }
            else
            {
                transform.position += to.normalized * step;
            }

            return next;
        }

        /// <summary>The way to <paramref name="target"/> over the NavMesh (#3687: never straight through a wall).</summary>
        private void FindPath(Vector3 target)
        {
            m_PathReaches = PlanPath(transform.position, target, m_Path);
        }

        /// <summary>
        /// The way from <paramref name="from"/> to <paramref name="target"/> over the NavMesh, its
        /// corners into <paramref name="corners"/> (#3687). True if it reaches the target. A way that
        /// only gets close (the NavMesh doesn't connect) ends at its nearest point; without any way
        /// the list stays empty and he stands. Before, he walked straight at the target then - and
        /// after any way the last bit - through whatever wall was in between.
        /// </summary>
        public static bool PlanPath(Vector3 from, Vector3 target, List<Vector3> corners)
        {
            corners.Clear();
            if (NavMesh.SamplePosition(from, out NavMeshHit fromHit, 1.5f, NavMesh.AllAreas))
            {
                from = fromHit.position;
            }

            Vector3 to = target;
            bool onMesh = NavMesh.SamplePosition(to, out NavMeshHit toHit, 1.5f, NavMesh.AllAreas);
            if (onMesh)
            {
                to = toHit.position;
            }

            var path = new NavMeshPath();
            if (onMesh && NavMesh.CalculatePath(from, to, NavMesh.AllAreas, path) && path.status != NavMeshPathStatus.PathInvalid && path.corners.Length > 1)
            {
                for (int i = 1; i < path.corners.Length; i++)
                {
                    corners.Add(path.corners[i]);
                }

                return path.status == NavMeshPathStatus.PathComplete;
            }

            return false;
        }

        private void Face(Vector3 point)
        {
            Vector3 flat = Flat(point - transform.position);
            if (flat.sqrMagnitude > 1e-4f)
            {
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(flat), TurnSpeed * Time.deltaTime);
            }
        }

        private void Alarm()
        {
            if (m_Sight != null)
            {
                m_Sight.Alarm(AlarmHold);
            }
        }

        private static Vector3 Flat(Vector3 v) => new(v.x, 0f, v.z);
    }

    /// <summary>When a guard may take a straight step off the NavMesh's way, and when he is set back at his post (#3687). Pure C#: GuardPathTests.</summary>
    public static class GuardPathRules
    {
        /// <summary>The most the target may lie beyond the end of a way that reaches it (m): what NavMesh.SamplePosition moved it, never through a wall.</summary>
        public const float LastStep = 0.6f;

        /// <summary>Seconds without any way back before he is set at his post - unseen.</summary>
        public const float StuckSeconds = 2f;

        /// <summary>Whether he walks the last bit straight to the target after the way: only after a way that reaches it, and only a short bit.</summary>
        public static bool TakesLastStep(bool reaches, float gap) => reaches && gap <= LastStep;

        /// <summary>Whether he is set at his post: no way back for a while, and the player doesn't see it.</summary>
        public static bool SetsHome(float stuckSeconds, bool seenByPlayer) => stuckSeconds >= StuckSeconds && !seenByPlayer;
    }
}
