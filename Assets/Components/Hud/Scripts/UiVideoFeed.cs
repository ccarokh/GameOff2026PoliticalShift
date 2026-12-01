using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Video;

namespace Hud
{
    /**
     * A screen that plays video clips one after the other like the feed of a TV channel:
     * camera 1, cut, camera 2, cut ... and round again. Made for backgrounds (the main menu's
     * live pictures from the polling station), so it fills its rect like a cover image and
     * never shows black:
     *
     * - every clip has a still (its poster). The still shows - slowly zooming - until the
     *   video has its first frame, and for the whole length of a clip that can't be played
     *   (a browser without the codec, a missing file). Without any playable video the feed
     *   is a slideshow of the stills.
     * - the next clip is prepared while the current one runs, so the cut is instant.
     * - a cut is a short burst of picture noise with a rolling bar and a sideways jolt, the
     *   look of a channel switching sources.
     *
     * Clips are played by URL (StreamingAssets), the one way VideoPlayer works in WebGL too;
     * they have no sound. Runs on unscaled time.
     *
     * In place of the videos a live source can deliver the pictures (#3636, ILiveSource): a
     * clip the source has a picture for shows it for LiveSeconds, then cuts; until the source
     * has one, the still (or the video) stands in as before.
     */
    public class UiVideoFeed : MonoBehaviour
    {
        /// <summary>Live pictures in place of the videos (#3636), e.g. a camera filming a scene.</summary>
        public interface ILiveSource
        {
            /// <summary>The feed cut to clip <paramref name="clip"/>, which stays on air for <paramref name="seconds"/>.</summary>
            void Select(int clip, float seconds);

            /// <summary>The live picture of clip <paramref name="clip"/> now, or null while there is none.</summary>
            Texture Picture(int clip);
        }

        /// <summary>One clip of the feed.</summary>
        public struct Clip
        {
            /// <summary>Where the video is: a URL or a path (StreamingAssets). Empty = only the still.</summary>
            public string Url;

            /// <summary>Shown until the video has a picture, and in place of a video that can't play.</summary>
            public Texture Poster;

            /// <summary>How long the still stands when there is no video (seconds).</summary>
            public float StillSeconds;
        }

        private sealed class Deck
        {
            public VideoPlayer Player;
            public RenderTexture Target;
            public int Clip = -1;
            public bool Failed;
            public bool Started;
        }

        /// <summary>How long a video plays before its picture replaces the still (seconds).</summary>
        private const double FirstFrameSeconds = 0.25;

        /// <summary>A clip started; its index in the list. Comes at the cut, also for a still.</summary>
        public event Action<int> ClipStarted;

        /// <summary>How long a cut takes (seconds).</summary>
        public float CutSeconds { get; set; } = 0.38f;

        /// <summary>How far a still zooms in over its time (1.08 = 8 %).</summary>
        public float StillZoom { get; set; } = 1.08f;

        /// <summary>The clip on screen; -1 before Play.</summary>
        public int Current => m_Current;

        /// <summary>The graphic everything is drawn into, e.g. to tint it.</summary>
        public RawImage Screen => m_Screen;

        /// <summary>Live pictures in place of the videos; null for none.</summary>
        public ILiveSource LiveSource { get; set; }

        /// <summary>How long a clip with a live picture stays on air (seconds).</summary>
        public float LiveSeconds { get; set; } = 8f;

        /// <summary>The clip on screen shows the live picture.</summary>
        public bool ShowsLive { get; private set; }

        /// <summary>
        /// The picture really moves (#3688): the clip on screen shows its live picture, or its
        /// video has played its first moments - not the still that stands in until then.
        /// </summary>
        public bool HasMovingPicture => m_Running && m_Current >= 0
                                                  && (ShowsLive || (m_Live != null && m_Live.Clip == m_Current && m_Live.Started));

        /// <summary>
        /// Whether it is worth waiting for a moving picture (#3688): there is a live source, or
        /// the clip on screen has a video that has not failed. False once it moves, and for a
        /// feed of stills only.
        /// </summary>
        public bool WaitsForPicture
        {
            get
            {
                if (!m_Running || m_Current < 0 || HasMovingPicture)
                {
                    return false;
                }

                bool video = !string.IsNullOrEmpty(m_Clips[m_Current].Url) && m_Live != null && m_Live.Clip == m_Current && !m_Live.Failed;
                return LiveSource != null || video;
            }
        }

        /// <summary>How big the picture is on the screen, in pixels (#3652).</summary>
        public Vector2 PixelSize
        {
            get
            {
                if (m_Area == null)
                {
                    return new Vector2(UnityEngine.Screen.width, UnityEngine.Screen.height);
                }

                Canvas canvas = m_Area.GetComponentInParent<Canvas>();
                float scale = canvas != null ? canvas.rootCanvas.scaleFactor : 1f;
                return m_Area.rect.size * scale;
            }
        }

        private readonly List<Clip> m_Clips = new();
        private Deck m_Live;
        private Deck m_Next;
        private RawImage m_Screen;
        private RawImage m_Noise;
        private Image m_Bar;
        private RectTransform m_Area;
        private Texture2D m_NoiseTexture;
        private int m_Current = -1;
        private float m_ClipTime;
        private float m_CutTime = -1f;
        private bool m_Running;
        private Vector2Int m_Size = new(1280, 720);

        #region Unity Event Functions

        private void Update()
        {
            if (!m_Running || m_Clips.Count == 0)
            {
                return;
            }

            float dt = Time.unscaledDeltaTime;
            m_ClipTime += dt;
            UpdateCut(dt);

            Clip clip = m_Clips[m_Current];
            Texture live = LiveSource?.Picture(m_Current);
            ShowsLive = live != null;
            if (live != null)
            {
                Show(live, 1f);
                if (m_ClipTime >= LiveSeconds)
                {
                    CutToNext();
                }

                return;
            }

            bool video = m_Live != null && m_Live.Clip == m_Current && !m_Live.Failed && !string.IsNullOrEmpty(clip.Url);
            // The deck's texture still holds the clip it played before until the new one has
            // decoded a few frames - the still (the clip's first frame) covers that time.
            if (video && m_Live.Player.isPlaying && m_Live.Player.time > FirstFrameSeconds)
            {
                m_Live.Started = true;
            }

            if (video && m_Live.Started)
            {
                Show(m_Live.Target, 1f);

                // Near the end: cut to the next one. loopPointReached is not reliable on every
                // platform, so the time decides as well.
                double length = m_Live.Player.length;
                if (length > 0.5 && m_Live.Player.time >= length - 0.06)
                {
                    CutToNext();
                }
                else if (!m_Live.Player.isPlaying && m_ClipTime > 1f)
                {
                    CutToNext();
                }

                return;
            }

            // The still: zooming in slowly while the video gets ready - or instead of it.
            float seconds = Mathf.Max(2f, clip.StillSeconds);
            float zoom = Mathf.Lerp(1f, StillZoom, Mathf.Clamp01(m_ClipTime / seconds));
            Show(clip.Poster, zoom);

            bool waiting = video && !m_Live.Failed && m_ClipTime < seconds + 4f;
            if (!waiting && m_ClipTime >= seconds)
            {
                CutToNext();
            }
        }

        private void OnDestroy()
        {
            Release(m_Live);
            Release(m_Next);
            if (m_NoiseTexture != null)
            {
                Destroy(m_NoiseTexture);
            }
        }

        #endregion

        #region Public Methods

        /// <summary>
        /// Builds the screen into <paramref name="area"/> (it is filled). <paramref name="size"/>
        /// is the size the clips are encoded in.
        /// </summary>
        public void Build(RectTransform area, Vector2Int size)
        {
            m_Area = area;
            m_Size = new Vector2Int(Mathf.Max(16, size.x), Mathf.Max(16, size.y));

            var screen = new GameObject("Screen", typeof(RectTransform), typeof(RawImage));
            screen.transform.SetParent(area, false);
            m_Screen = screen.GetComponent<RawImage>();
            m_Screen.raycastTarget = false;
            m_Screen.color = Color.black;
            HudUi.Fill(m_Screen.rectTransform);

            m_NoiseTexture = MakeNoise(160, 90);
            var noise = new GameObject("Noise", typeof(RectTransform), typeof(RawImage));
            noise.transform.SetParent(area, false);
            m_Noise = noise.GetComponent<RawImage>();
            m_Noise.texture = m_NoiseTexture;
            m_Noise.raycastTarget = false;
            m_Noise.color = new Color(1f, 1f, 1f, 0f);
            HudUi.Fill(m_Noise.rectTransform);

            m_Bar = HudUi.Image("Roll Bar", area, new Color(1f, 1f, 1f, 0f));
            RectTransform bar = m_Bar.rectTransform;
            bar.anchorMin = new Vector2(0f, 0f);
            bar.anchorMax = new Vector2(1f, 0f);
            bar.pivot = new Vector2(0.5f, 0.5f);
            bar.sizeDelta = new Vector2(0f, 90f);

            m_Live = MakeDeck("Deck A");
            m_Next = MakeDeck("Deck B");
        }

        /// <summary>Starts the feed with <paramref name="first"/>; the others follow in order and round again.</summary>
        public void Play(IReadOnlyList<Clip> clips, int first = 0)
        {
            m_Clips.Clear();
            if (clips != null)
            {
                m_Clips.AddRange(clips);
            }

            if (m_Clips.Count == 0 || m_Screen == null)
            {
                m_Running = false;
                return;
            }

            m_Running = true;
            m_Current = -1;
            Begin(((first % m_Clips.Count) + m_Clips.Count) % m_Clips.Count, false);
        }

        /// <summary>Cuts to the next clip now, with the cut's noise.</summary>
        public void CutToNext()
        {
            if (!m_Running || m_Clips.Count == 0)
            {
                return;
            }

            Begin((m_Current + 1) % m_Clips.Count, true);
        }

        /// <summary>Stops the videos (the still of the current clip stays).</summary>
        public void Stop()
        {
            m_Running = false;
            if (m_Live != null && m_Live.Player != null)
            {
                m_Live.Player.Stop();
            }

            if (m_Next != null && m_Next.Player != null)
            {
                m_Next.Player.Stop();
            }
        }

        /// <summary>
        /// The part of a texture of <paramref name="texture"/> size that covers a rect of
        /// <paramref name="area"/> size without stretching, zoomed in by <paramref name="zoom"/> around the middle.
        /// </summary>
        public static Rect CoverRect(Vector2 texture, Vector2 area, float zoom)
        {
            if (texture.x <= 0f || texture.y <= 0f || area.x <= 0f || area.y <= 0f)
            {
                return new Rect(0f, 0f, 1f, 1f);
            }

            float textureAspect = texture.x / texture.y;
            float areaAspect = area.x / area.y;
            float width = 1f, height = 1f;
            if (areaAspect > textureAspect)
            {
                height = textureAspect / areaAspect;
            }
            else
            {
                width = areaAspect / textureAspect;
            }

            zoom = Mathf.Max(1f, zoom);
            width /= zoom;
            height /= zoom;
            return new Rect((1f - width) * 0.5f, (1f - height) * 0.5f, width, height);
        }

        #endregion

        #region Private Methods

        private void Begin(int index, bool cut)
        {
            m_Current = index;
            m_ClipTime = 0f;
            if (cut)
            {
                m_CutTime = 0f;
            }

            // The deck that prepared this clip goes live; the other one gets the clip after it.
            if (m_Next.Clip == index && !m_Next.Failed)
            {
                (m_Live, m_Next) = (m_Next, m_Live);
            }
            else
            {
                Load(m_Live, index);
            }

            m_Live.Started = false;
            if (!m_Live.Failed && !string.IsNullOrEmpty(m_Clips[index].Url))
            {
                m_Live.Player.time = 0;
                m_Live.Player.Play();
            }

            if (m_Next.Player != null)
            {
                m_Next.Player.Stop();
            }

            if (m_Clips.Count > 1)
            {
                Load(m_Next, (index + 1) % m_Clips.Count);
            }

            // The new clip's still at once, so caption and picture change in the same frame -
            // or its live picture, where there is one already.
            LiveSource?.Select(index, LiveSeconds);
            Texture live = LiveSource?.Picture(index);
            ShowsLive = live != null;
            Show(live != null ? live : m_Clips[index].Poster, 1f);
            ClipStarted?.Invoke(index);
        }

        private void Load(Deck deck, int index)
        {
            deck.Clip = index;
            deck.Failed = false;
            deck.Started = false;
            string url = m_Clips[index].Url;
            if (string.IsNullOrEmpty(url) || deck.Player == null)
            {
                deck.Failed = true;
                return;
            }

            deck.Player.Stop();
            deck.Player.url = url;
            deck.Player.Prepare();
        }

        private Deck MakeDeck(string name)
        {
            var deck = new Deck();
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            deck.Target = new RenderTexture(m_Size.x, m_Size.y, 0, RenderTextureFormat.ARGB32)
            {
                name = name,
                hideFlags = HideFlags.DontSave,
            };
            deck.Target.Create();

            VideoPlayer player = go.AddComponent<VideoPlayer>();
            player.playOnAwake = false;
            player.isLooping = false;
            player.skipOnDrop = true;
            player.waitForFirstFrame = true;
            player.source = VideoSource.Url;
            player.audioOutputMode = VideoAudioOutputMode.None;
            player.renderMode = VideoRenderMode.RenderTexture;
            player.targetTexture = deck.Target;
            player.aspectRatio = VideoAspectRatio.Stretch;
            player.timeUpdateMode = VideoTimeUpdateMode.UnscaledGameTime;
            player.errorReceived += (source, message) =>
            {
                deck.Failed = true;
                Debug.LogWarning($"{nameof(UiVideoFeed)}: {source.url} can't be played ({message}) - its still stands in.", this);
            };
            deck.Player = player;
            return deck;
        }

        private static void Release(Deck deck)
        {
            if (deck == null)
            {
                return;
            }

            if (deck.Player != null)
            {
                deck.Player.Stop();
            }

            if (deck.Target != null)
            {
                deck.Target.Release();
                Destroy(deck.Target);
            }
        }

        private void Show(Texture texture, float zoom)
        {
            if (texture == null)
            {
                m_Screen.texture = null;
                m_Screen.color = Color.black;
                return;
            }

            m_Screen.texture = texture;
            m_Screen.color = Color.white;
            Vector2 area = m_Area != null ? m_Area.rect.size : new Vector2(1920f, 1080f);
            m_Screen.uvRect = CoverRect(new Vector2(texture.width, texture.height), area, zoom);
        }

        /// <summary>The cut: noise that fades, a bright bar rolling up, the picture jolted sideways.</summary>
        private void UpdateCut(float dt)
        {
            if (m_CutTime < 0f)
            {
                return;
            }

            m_CutTime += dt;
            float p = CutSeconds > 0f ? Mathf.Clamp01(m_CutTime / CutSeconds) : 1f;
            float fade = 1f - p;
            m_Noise.color = new Color(1f, 1f, 1f, 0.85f * fade * fade);
            m_Noise.uvRect = new Rect(UnityEngine.Random.value, UnityEngine.Random.value, 1f, 1f);

            float height = m_Area != null ? m_Area.rect.height : 1080f;
            m_Bar.color = new Color(1f, 1f, 1f, 0.18f * fade);
            m_Bar.rectTransform.anchoredPosition = new Vector2(0f, Mathf.Lerp(-90f, height + 90f, p));

            float jolt = p < 0.35f ? (UnityEngine.Random.value - 0.5f) * 36f * (1f - p / 0.35f) : 0f;
            m_Screen.rectTransform.anchoredPosition = new Vector2(jolt, 0f);

            if (p >= 1f)
            {
                m_CutTime = -1f;
                m_Noise.color = new Color(1f, 1f, 1f, 0f);
                m_Bar.color = new Color(1f, 1f, 1f, 0f);
                m_Screen.rectTransform.anchoredPosition = Vector2.zero;
            }
        }

        private static Texture2D MakeNoise(int width, int height)
        {
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                name = "Feed Noise",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Repeat,
                hideFlags = HideFlags.DontSave,
            };
            var random = new System.Random(7);
            var pixels = new Color32[width * height];
            for (int i = 0; i < pixels.Length; i++)
            {
                byte value = (byte)random.Next(40, 256);
                pixels[i] = new Color32(value, value, value, 255);
            }

            texture.SetPixels32(pixels);
            texture.Apply();
            return texture;
        }

        #endregion
    }
}
