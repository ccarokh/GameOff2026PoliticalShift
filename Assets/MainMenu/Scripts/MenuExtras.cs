using System.Collections.Generic;
using System.Linq;
using PoliticalShift.Characters;
using PoliticalShift.Counting;
using PoliticalShift.Staff;
using PoliticalShift.Voters;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace PoliticalShift.Menus
{
    /**
     * The extras of the main menu's live backdrop (#3652): voters, passers-by, two guards and
     * two counting helpers who move about the sleeping game scene (MenuCrowd) - so every
     * camera of the broadcast has some life in it, while the game itself sleeps.
     *
     * They are figures of their own, built like the game's (CharacterAppearance, the guards'
     * uniform, the helpers' shirt) and kept under one root in the menu's scene, never in the
     * game scene; the game's sleeping figures stay where they are. The one thing of the game
     * scene they move is the sliding glass door at the entrance (AutomaticDoor.Slide), which
     * would otherwise stay shut in front of them.
     *
     * Leave takes everything away again, at once: the door shut as it was, the figures off
     * and destroyed - before the level starts in the scene (LiveBackdrop), so "Play" finds
     * it exactly as it was loaded.
     */
    public class MenuExtras : MonoBehaviour
    {
        /// <summary>The menu's extras: how many voters walk their round and how many people pass by.</summary>
        public const int Voters = 20;
        public const int Passers = 3;

        /// <summary>Seconds the crowd runs at once before the first picture, so the queues are there.</summary>
        public const float WarmSeconds = 240f;

        /// <summary>The longest step the crowd takes (a loading frame doesn't make it jump).</summary>
        public const float LongestStep = 0.1f;

        private readonly List<GameObject> m_Figures = new();
        private readonly List<bool> m_Voting = new();
        private MenuCrowd m_Crowd;
        private AutomaticDoor m_Door;
        private CharacterPartCatalog m_Catalog;
        private GuardOutfit m_GuardModel;
        private HelperShirt m_HelperModel;
        private Vector3 m_HelperScale = Vector3.one;
        private Vector3 m_GuardScale = Vector3.one;
        private int m_Built;
        private bool m_Left;

        /// <summary>The crowd the figures follow.</summary>
        public MenuCrowd Crowd => m_Crowd;

        /// <summary>How many figures are built so far (of Crowd.Actors).</summary>
        public int Built => m_Built;

        /// <summary>Every figure is built.</summary>
        public bool IsComplete => m_Crowd == null || m_Built >= m_Crowd.Actors.Count;

        /// <summary>
        /// Makes the extras for <paramref name="scene"/> (asleep): a root in the scene of
        /// <paramref name="holder"/> with the crowd, warmed up. The figures come with Build.
        /// Null when the scene has nothing to walk on.
        /// </summary>
        public static MenuExtras Create(Scene scene, Transform holder, int seed = 3652)
        {
            MenuCrowd.Layout layout = ReadLayout(scene);
            CharacterPartCatalog catalog = FindCatalog(scene);
            if (layout == null || catalog == null)
            {
                return null;
            }

            var root = new GameObject("Live Backdrop Extras");
            if (holder != null)
            {
                SceneManager.MoveGameObjectToScene(root, holder.gameObject.scene);
            }

            var extras = root.AddComponent<MenuExtras>();
            extras.m_Catalog = catalog;
            extras.m_Door = Find<AutomaticDoor>(scene);
            extras.m_GuardModel = Find<GuardOutfit>(scene);
            extras.m_HelperModel = scene.IsValid() ? FindAll<HelperShirt>(scene).FirstOrDefault(shirt => shirt.GetComponent<CountingHelper>() != null) ?? Find<HelperShirt>(scene) : null;
            if (extras.m_GuardModel != null)
            {
                extras.m_GuardScale = extras.m_GuardModel.transform.lossyScale;
            }

            if (extras.m_HelperModel != null)
            {
                extras.m_HelperScale = extras.m_HelperModel.transform.lossyScale;
            }

            extras.m_Crowd = new MenuCrowd(layout, Voters, Passers, seed);
            extras.m_Crowd.Warm(WarmSeconds);
            return extras;
        }

        /// <summary>Builds up to <paramref name="count"/> more figures; true once all are there.</summary>
        public bool Build(int count)
        {
            while (count-- > 0 && !IsComplete && !m_Left)
            {
                m_Figures.Add(MakeFigure(m_Crowd.Actors[m_Built], m_Built));
                m_Voting.Add(false);
                m_Built++;
            }

            if (IsComplete)
            {
                Apply(0f);
            }

            return IsComplete;
        }

        /// <summary>Moves the crowd on by <paramref name="seconds"/> and the figures and the door with it.</summary>
        public void Tick(float seconds)
        {
            if (m_Crowd == null || m_Left)
            {
                return;
            }

            m_Crowd.Step(seconds);
            Apply(seconds);
        }

        /// <summary>
        /// Takes the extras away at once: the door shut as it was, the figures off and gone
        /// (destroyed at the end of the frame, but out of every search from now on).
        /// </summary>
        public void Leave()
        {
            if (m_Left)
            {
                return;
            }

            m_Left = true;
            if (m_Door != null)
            {
                m_Door.Slide(DoorSides.None, 1000f);
            }

            gameObject.SetActive(false);
            if (Application.isPlaying)
            {
                Destroy(gameObject);
            }
            else
            {
                DestroyImmediate(gameObject);
            }
        }

        #region Unity Event Functions

        private void Update()
        {
            if (m_Crowd == null || m_Left)
            {
                return;
            }

            Tick(Mathf.Min(Time.unscaledDeltaTime, LongestStep));
        }

        private void OnDestroy()
        {
            if (!m_Left && m_Door != null)
            {
                m_Door.Slide(DoorSides.None, 1000f);
            }
        }

        #endregion

        #region The figures

        private void Apply(float seconds)
        {
            var sides = DoorSides.None;
            for (int i = 0; i < m_Figures.Count; i++)
            {
                MenuCrowd.Actor actor = m_Crowd.Actors[i];
                GameObject figure = m_Figures[i];
                if (figure == null)
                {
                    continue;
                }

                if (figure.activeSelf != actor.Visible)
                {
                    figure.SetActive(actor.Visible);
                }

                if (!actor.Visible)
                {
                    continue;
                }

                figure.transform.SetPositionAndRotation(actor.Position, Quaternion.Euler(0f, actor.Yaw, 0f));
                if (m_Door != null)
                {
                    sides |= m_Door.SidesFor(actor.Position);
                }

                Transform visual = figure.transform.Find("Visual");
                if (visual == null)
                {
                    continue;
                }

                if (visual.TryGetComponent(out HumanActions actions))
                {
                    if (m_Voting[i] != actor.Voting)
                    {
                        m_Voting[i] = actor.Voting;
                        actions.SetVoting(actor.Voting);
                    }

                    Play(actions, actor.TakeGesture());
                }

                if (visual.TryGetComponent(out HumanEmote emote))
                {
                    // Writing at the table, else standing easy (Show does nothing for the same pose).
                    emote.Show(actor.Counting ? HandPose.Write : HandPose.Relaxed, actor.Counting ? BodyMotion.Tap : BodyMotion.Breathe);
                }
            }

            if (m_Door != null)
            {
                m_Door.Slide(sides, seconds);
            }
        }

        private static void Play(HumanActions actions, MenuCrowd.Gesture gesture)
        {
            switch (gesture)
            {
                case MenuCrowd.Gesture.Wave:
                    actions.PlayAction(HumanActions.WaveState, 1.6f, 0.2f);
                    break;
                case MenuCrowd.Gesture.Ballot:
                case MenuCrowd.Gesture.PutDown:
                    actions.PlayAction(HumanActions.VoteState, 1.4f, 0.2f);
                    break;
                case MenuCrowd.Gesture.PickUp:
                    actions.PlayAction(HumanActions.PickUpState, 1.2f, 0.2f);
                    break;
                case MenuCrowd.Gesture.Watch:
                    actions.PlayAction(HumanActions.LookAtWatchState, HumanActions.LookAtWatchSeconds, 0.3f);
                    break;
            }
        }

        /// <summary>A figure for <paramref name="actor"/>: a voter's look, or the guards' uniform, or the helpers' shirt.</summary>
        private GameObject MakeFigure(MenuCrowd.Actor actor, int index)
        {
            var go = new GameObject($"{actor.Role} {index}");
            go.SetActive(false);
            go.transform.SetParent(transform, false);
            go.transform.SetPositionAndRotation(actor.Position, Quaternion.Euler(0f, actor.Yaw, 0f));
            var look = go.AddComponent<CharacterAppearance>();
            look.Initialize(m_Catalog, actor.Seed);

            bool guard = (actor.Role is MenuCrowd.Role.Guard or MenuCrowd.Role.Doorman) && m_GuardModel != null;
            bool helper = (actor.Role is MenuCrowd.Role.Counter or MenuCrowd.Role.Carrier) && m_HelperModel != null;
            if (guard)
            {
                go.AddComponent<GuardOutfit>().Initialize(m_GuardModel, actor.Seed);
                go.transform.localScale = m_GuardScale;
            }
            else if (helper)
            {
                go.AddComponent<HelperShirt>().Initialize(m_HelperModel);
                go.transform.localScale = m_HelperScale;
            }

            // The outfits build on Awake; a voter's look is rolled here.
            go.SetActive(true);
            if (!guard && !helper)
            {
                look.Generate(actor.Seed);
                VoterNpc.FitBody(go.transform, look, m_Catalog, VoterBodySize.Default);
                look.BuildAvatar();
            }
            else if (helper)
            {
                look.BuildAvatar();
            }

            // Its parts may bring colliders: the extras are seen, never touched.
            foreach (Collider part in go.GetComponentsInChildren<Collider>(true))
            {
                part.enabled = false;
            }

            Transform visual = go.transform.Find("Visual");
            if (visual != null && visual.TryGetComponent(out HumanLocomotion locomotion))
            {
                // The walk from the crowd's own speed: coming back on stage is no step.
                locomotion.Velocity = () => actor.Velocity;
            }

            go.SetActive(actor.Visible);
            return go;
        }

        #endregion

        #region The layout

        /// <summary>
        /// The ways of the crowd from the game's markers in <paramref name="scene"/>: the voters'
        /// route, the queues' places, the booths, the ballot box, the corridor guard's round,
        /// the counting room. Null without a voter route.
        /// </summary>
        public static MenuCrowd.Layout ReadLayout(Scene scene)
        {
            VoterRoute route = Find<VoterRoute>(scene);
            VoterSpawner spawner = Find<VoterSpawner>(scene);
            if (route == null || spawner == null)
            {
                return null;
            }

            var layout = new MenuCrowd.Layout();
            IReadOnlyList<Vector3> toEntrance = route.StreetToEntrance;
            List<Vector3> outsidePlaces = Places(spawner.OutsidePlaces);
            List<Vector3> insidePlaces = Places(spawner.QueuePlaces);
            if (toEntrance.Count < 2 || outsidePlaces.Count == 0 || insidePlaces.Count == 0)
            {
                return null;
            }

            // Queue outside: from the gate on the sidewalk to the front place by the door.
            Vector3 gate = toEntrance[0];
            outsidePlaces.Reverse();
            layout.Outside = new[] { gate }.Concat(outsidePlaces).ToArray();

            // In through the door (where voters come in), past the check-in, along the queue inside.
            var inside = new List<Vector3> { layout.Outside[^1], toEntrance[^1], spawner.SpawnPoint.position };
            IReadOnlyList<Vector3> toQueue = route.EntranceToQueue;
            insidePlaces.Reverse();
            for (int i = 0; i < toQueue.Count; i++)
            {
                // The last point of the way to the queue lies past its back: straight in.
                bool last = i == toQueue.Count - 1;
                if (last && i > 0 && Vector3.Distance(toQueue[i - 1], insidePlaces[0]) < Vector3.Distance(toQueue[i - 1], toQueue[i]))
                {
                    continue;
                }

                inside.Add(toQueue[i]);
            }

            inside.AddRange(insidePlaces);
            layout.Inside = Flat(inside);
            layout.IntoRoom = Flat(route.QueueToVoting);
            Vector3 hub = layout.IntoRoom.Length > 0 ? layout.IntoRoom[^1] : layout.Inside[^1];

            // The ballot box in the middle of the voting room (the name is not the only one's).
            List<Vector3> stands = FindAll<VotingBooth>(scene).Select(booth => Flat(booth.VoterStandPosition)).ToList();
            Vector3 room = stands.Count > 0 ? stands.Aggregate(Vector3.zero, (sum, p) => sum + p) / stands.Count : hub;
            // Its pieces carry the position, not the object itself: the middle of what is drawn of it.
            Vector3? box = FindAll<Transform>(scene).Where(t => t.name == "BallotBox").Select(Middle).OrderBy(p => (p - room).sqrMagnitude).Cast<Vector3?>().FirstOrDefault();
            Vector3 boxAt = box ?? room;
            layout.UrnSpots = new[] { boxAt + Vector3.left * BoxSide, boxAt + Vector3.right * BoxSide };
            layout.UrnYaws = new[] { 90f, -90f };
            ReadBooths(scene, layout, hub, boxAt);

            IReadOnlyList<Vector3> toExit = route.VotingToExit;
            if (toExit.Count > 0)
            {
                Vector3 exitStart = Flat(toExit[0]);
                layout.UrnToExit = new[]
                {
                    new[] { layout.UrnSpots[0], boxAt + new Vector3(-1f, 0f, -BoxClear), exitStart },
                    new[] { layout.UrnSpots[1], boxAt + new Vector3(1f, 0f, -BoxClear), exitStart },
                };

                var exit = new List<Vector3>(toExit) { spawner.ExitPoint.position };
                exit.AddRange(route.ExitOutside);
                layout.Exit = Flat(exit);
            }

            layout.Sidewalk = Sidewalk(spawner, gate, layout.Exit.Length > 0 ? layout.Exit[^1] : gate);

            AutomaticDoor door = Find<AutomaticDoor>(scene);
            if (door != null)
            {
                Vector3 center = Flat(door.Center);
                layout.Doorman = center + DoormanOffset;
                Vector3 look = layout.Outside[^1] - layout.Doorman;
                layout.DoormanYaw = Mathf.Atan2(look.x, look.z) * Mathf.Rad2Deg;
            }

            NightShift night = Find<NightShift>(scene);
            List<Vector3> round = night != null ? Places(night.Patrol) : new List<Vector3>();
            if (round.Count >= 4)
            {
                // Along the corridor's side of the night round, there and back.
                Vector3 from = round[3], along = (round[2] - round[3]).normalized;
                layout.Patrol = new[] { from - along * PatrolReach, from + along * PatrolReach };
            }

            // The corridor's feed camera hangs at the end where the way back turns into the corridor
            // and the guard's round ends: in the menu they keep their distance (#3676) - the game's
            // own ways and its camera stay as they are.
            MenuFeedAnchor corridor = FindAll<MenuFeedAnchor>(scene).FirstOrDefault(anchor => anchor.CaptionKey == CorridorFeed);
            if (corridor != null)
            {
                layout.Exit = MenuCrowd.KeepClear(layout.Exit, corridor.transform.position, LensClearance);
                layout.Patrol = MenuCrowd.KeepClear(layout.Patrol, corridor.transform.position, GuardClearance);
            }

            ReadCounting(scene, layout);
            return layout;
        }

        /// <summary>The caption of the corridor's feed (MenuFeedAnchor.CaptionKey).</summary>
        public const string CorridorFeed = "FeedCorridor";

        /// <summary>
        /// How far (flat, m) the crowd keeps from the corridor's feed camera (#3676): no figure fills
        /// more than about a quarter of its picture. More doesn't fit - east of the queue's barrier
        /// the way back has to come down to the corridor that close to the camera.
        /// </summary>
        public const float LensClearance = 4.5f;

        /// <summary>How far (flat, m) the corridor guard's round ends from that camera (#3676): he stands tall in his cap, and nothing keeps him closer.</summary>
        public const float GuardClearance = 6f;

        /// <summary>How far from the middle of the ballot box a voter stands at its side (m).</summary>
        public const float BoxSide = 0.85f;

        /// <summary>How far in front of the box (towards the room's door) the way round it goes (m).</summary>
        public const float BoxClear = 1.1f;

        /// <summary>Where the guard at the door stands, from the middle of the door (m).</summary>
        public static readonly Vector3 DoormanOffset = new(-1.75f, 0f, 1.95f);

        /// <summary>How far the corridor guard walks to either side of the round's corner (m).</summary>
        public const float PatrolReach = 5.5f;

        private static void ReadBooths(Scene scene, MenuCrowd.Layout layout, Vector3 hub, Vector3 boxAt)
        {
            var booths = new List<MenuCrowd.Booth>();
            foreach (VotingBooth booth in FindAll<VotingBooth>(scene).OrderBy(b => b.name))
            {
                Vector3 stand = Flat(booth.VoterStandPosition);
                Vector3 facing = booth.VoterStandRotation * Vector3.forward;
                bool right = stand.x > boxAt.x;
                int urn = right ? 1 : 0;
                Vector3 urnSpot = layout.UrnSpots[urn];
                // The way round the helpers' desk by the door on the right, past the box.
                Vector3 rightTurn = new(boxAt.x + 1f, 0f, hub.z + 1f);
                var way = new List<Vector3>();
                var toUrn = new List<Vector3> { stand };
                if (Mathf.Abs(facing.x) > 0.5f)
                {
                    // Along a side wall: in from the room, straight to the booth.
                    Vector3 approach = stand - facing * (right ? 0.6f : 1.4f);
                    if (right)
                    {
                        way.Add(rightTurn);
                        way.Add(new Vector3(approach.x, 0f, rightTurn.z));
                    }

                    way.Add(approach);
                    toUrn.Add(approach);
                    if (right)
                    {
                        toUrn.Add(new Vector3(approach.x, 0f, Mathf.Max(approach.z, rightTurn.z + 0.1f)));
                    }
                }
                else
                {
                    // At the back wall.
                    Vector3 approach = stand - facing * 1.3f;
                    if (right)
                    {
                        way.Add(rightTurn);
                    }

                    way.Add(approach);
                    toUrn.Add(approach);
                }

                way.Add(stand);
                toUrn.Add(urnSpot);
                booths.Add(new MenuCrowd.Booth
                {
                    Stand = stand,
                    Yaw = booth.VoterStandRotation.eulerAngles.y,
                    Way = way.ToArray(),
                    ToUrn = toUrn.ToArray(),
                    Urn = urn,
                });
            }

            layout.Booths = booths.ToArray();
        }

        private static void ReadCounting(Scene scene, MenuCrowd.Layout layout)
        {
            CountingTable table = Find<CountingTable>(scene);
            if (table == null)
            {
                return;
            }

            Vector3 at = Flat(table.transform.position);
            Vector3 front = Flat(table.transform.forward).normalized;
            layout.Counter = at - front * TableReach;
            layout.CounterYaw = Mathf.Atan2(front.x, front.z) * Mathf.Rad2Deg;

            DeliveryPlatform platform = FindAll<DeliveryPlatform>(scene).OrderBy(p => (Flat(p.transform.position) - at).sqrMagnitude).FirstOrDefault();
            SubmissionBin bin = Find<SubmissionBin>(scene);
            if (platform == null || bin == null)
            {
                return;
            }

            Vector3 pick = Flat(platform.transform.position) + (at - Flat(platform.transform.position)).normalized * PlatformReach;
            Vector3 drop = at + front * TableReach;
            Vector3 binStand = Flat(bin.StandPoint.position);
            layout.Carry = new[] { pick, drop, binStand };
            layout.CarryYaws = new[] { Yaw(Flat(platform.transform.position) - pick), Yaw(-front), Yaw(Flat(bin.transform.position) - binStand) };
        }

        /// <summary>How far from the middle of the counting table its helpers stand (m).</summary>
        public const float TableReach = 0.95f;

        /// <summary>How far from the middle of a delivery platform the carrier stands (m).</summary>
        public const float PlatformReach = 1.25f;

        /// <summary>The sidewalk, south to north, through the gate and the exit, out of sight at both ends.</summary>
        private static Vector3[] Sidewalk(VoterSpawner spawner, Vector3 gate, Vector3 exit)
        {
            var north = new List<Vector3>();
            if (spawner.StreetEnds != null && spawner.StreetEnds.Count > 0 && spawner.StreetEnds[0] != null)
            {
                north = Places(spawner.StreetEnds[0]);
            }

            var points = new List<Vector3> { gate, exit };
            points.AddRange(north);
            points = points.Select(Flat).OrderBy(p => p.z).ToList();
            Vector3 south = new(points[0].x, 0f, Mathf.Min(gate.z, exit.z) - SidewalkReach);
            Vector3 last = points[^1];
            Vector3 northEnd = new(last.x, 0f, last.z + SidewalkReach);
            points.Insert(0, south);
            points.Add(northEnd);
            return points.ToArray();
        }

        /// <summary>How far along the sidewalk past the gate (south) and past the last point (north) people come and go (m).</summary>
        public const float SidewalkReach = 12f;

        private static CharacterPartCatalog FindCatalog(Scene scene)
        {
            VoterSpawner spawner = Find<VoterSpawner>(scene);
            if (spawner != null && spawner.Catalog != null)
            {
                return spawner.Catalog;
            }

            return FindAll<CharacterAppearance>(scene).Select(look => look.Catalog).FirstOrDefault(catalog => catalog != null);
        }

        private static List<Vector3> Places(Transform parent)
        {
            var places = new List<Vector3>();
            if (parent != null)
            {
                foreach (Transform child in parent)
                {
                    places.Add(Flat(child.position));
                }
            }

            return places;
        }

        private static Vector3 Flat(Vector3 point) => new(point.x, 0f, point.z);

        /// <summary>The middle of what is drawn of <paramref name="t"/> on the floor, else where it is.</summary>
        private static Vector3 Middle(Transform t)
        {
            Renderer[] renderers = t.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0)
            {
                return Flat(t.position);
            }

            Bounds bounds = renderers[0].bounds;
            foreach (Renderer renderer in renderers)
            {
                bounds.Encapsulate(renderer.bounds);
            }

            return Flat(bounds.center);
        }

        private static Vector3[] Flat(IEnumerable<Vector3> points) => points.Select(Flat).ToArray();

        private static float Yaw(Vector3 direction) => Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg;

        private static T Find<T>(Scene scene) where T : Component => FindAll<T>(scene).FirstOrDefault();

        private static IEnumerable<T> FindAll<T>(Scene scene) where T : Component
        {
            if (!scene.IsValid() || !scene.isLoaded)
            {
                return Enumerable.Empty<T>();
            }

            return scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<T>(true));
        }

        #endregion
    }
}
