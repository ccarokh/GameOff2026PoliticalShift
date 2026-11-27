using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace GraphicsQuality
{
    /**
     * Puts GraphicsSettingsData on the running game: the URP asset (sun shadows, render
     * scale), the SSAO renderer feature, a bloom override volume, the anti-aliasing of
     * the main camera and the frame pacing (VSync, frame rate limit).
     *
     * The render pipeline asset and its renderer are project assets. Changed at runtime
     * in the editor, the files would change as well - so the applier remembers the values
     * it found before its first change and puts them back when the game stops (quit,
     * leaving play mode, the applier destroyed). In a build nothing is ever written back.
     *
     * Bloom is never switched on the asset: a global volume of its own, with a higher
     * priority than the pipeline's default profile, turns it down to zero while it is off.
     *
     * Creates itself on first use (DontDestroyOnLoad) and re-applies the camera options
     * whenever the main camera changes (a new scene, a respawned player).
     */
    [DefaultExecutionOrder(-50)]
    public class GraphicsApplier : MonoBehaviour
    {
        #region Types

        private class AssetSnapshot
        {
            public float ShadowDistance;
            public int Cascades;
            public int Resolution;
            public bool SoftShadows;
            public object SoftQuality;
            public float RenderScale;
            public readonly List<FeatureSnapshot> Features = new List<FeatureSnapshot>();
        }

        private class FeatureSnapshot
        {
            public ScriptableRendererFeature Feature;
            public bool Active;
            public object Settings;
            public object Downsample;
            public object Source;
            public object Samples;
            public object Blur;
        }

        #endregion

        #region Constants

        private const BindingFlags AnyInstance = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        private const string SsaoFeatureType = "ScreenSpaceAmbientOcclusion";
        private const float OverridePriority = 1000f;

        #endregion

        #region Static Fields

        private static GraphicsApplier s_Instance;
        private static readonly Dictionary<UniversalRenderPipelineAsset, AssetSnapshot> s_Snapshots = new Dictionary<UniversalRenderPipelineAsset, AssetSnapshot>();
        private static int s_OriginalVSync = -1;
        private static int s_OriginalTargetFrameRate;

        #endregion

        #region Private Fields

        private GraphicsSettingsData m_Current;
        private Camera m_Camera;
        private Volume m_Volume;
        private VolumeProfile m_Profile;
        private Bloom m_BloomOff;

        #endregion

        #region Properties

        /// <summary>Whether VSync does anything here. Not in WebGL: the browser paces the frames.</summary>
        public static bool VSyncAvailable => Application.platform != RuntimePlatform.WebGLPlayer;

        #endregion

        #region Unity Lifecycle

        private void Awake()
        {
            if (s_Instance != null && s_Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            s_Instance = this;
            DontDestroyOnLoad(gameObject);
            CreateBloomOverride();
        }

        private void Update()
        {
            Camera camera = Camera.main;
            if (camera != m_Camera)
            {
                m_Camera = camera;
                ApplyCamera();
            }
        }

        private void OnApplicationQuit()
        {
            Restore();
        }

        private void OnDestroy()
        {
            if (s_Instance != this)
            {
                return;
            }

            s_Instance = null;
            Restore();
            if (m_Profile != null)
            {
                Destroy(m_Profile);
            }
        }

        #endregion

        #region Public Methods

        /// <summary>Applies <paramref name="data"/> now (and keeps it for cameras that come later).</summary>
        public static void Apply(GraphicsSettingsData data)
        {
            if (data == null)
            {
                return;
            }

            if (s_Instance == null)
            {
                new GameObject(nameof(GraphicsApplier)).AddComponent<GraphicsApplier>();
            }

            s_Instance.ApplyAll(data);
        }

        /// <summary>Puts the project's own render settings back (what the assets held before the first change).</summary>
        public static void Restore()
        {
            foreach (KeyValuePair<UniversalRenderPipelineAsset, AssetSnapshot> entry in s_Snapshots)
            {
                UniversalRenderPipelineAsset asset = entry.Key;
                AssetSnapshot snapshot = entry.Value;
                if (asset == null)
                {
                    continue;
                }

                asset.shadowDistance = snapshot.ShadowDistance;
                asset.shadowCascadeCount = snapshot.Cascades;
                asset.mainLightShadowmapResolution = snapshot.Resolution;
                SetProperty(asset, "supportsSoftShadows", snapshot.SoftShadows);
                if (snapshot.SoftQuality != null)
                {
                    SetProperty(asset, "softShadowQuality", snapshot.SoftQuality);
                }

                asset.renderScale = snapshot.RenderScale;

                foreach (FeatureSnapshot feature in snapshot.Features)
                {
                    if (feature.Feature == null)
                    {
                        continue;
                    }

                    feature.Feature.SetActive(feature.Active);
                    if (feature.Settings != null)
                    {
                        SetField(feature.Settings, "Downsample", feature.Downsample);
                        SetField(feature.Settings, "Source", feature.Source);
                        SetField(feature.Settings, "Samples", feature.Samples);
                        SetField(feature.Settings, "BlurQuality", feature.Blur);
                    }
                }
            }

            s_Snapshots.Clear();

            if (s_OriginalVSync >= 0)
            {
                QualitySettings.vSyncCount = s_OriginalVSync;
                Application.targetFrameRate = s_OriginalTargetFrameRate;
                s_OriginalVSync = -1;
            }
        }

        #endregion

        #region Private Methods

        private void ApplyAll(GraphicsSettingsData data)
        {
            m_Current = data;

            UniversalRenderPipelineAsset asset = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (asset != null)
            {
                Remember(asset);
                ApplyShadows(asset, GraphicsPresets.ShadowsFor(data.Options.Shadows));
                ApplyAmbientOcclusion(asset, GraphicsPresets.AmbientOcclusionFor(data.Options.AmbientOcclusion));
                asset.renderScale = Mathf.Clamp(data.RenderScale, 0.1f, 2f);
            }

            if (m_BloomOff != null)
            {
                m_BloomOff.active = !data.Options.Bloom;
            }

            if (s_OriginalVSync < 0)
            {
                s_OriginalVSync = QualitySettings.vSyncCount;
                s_OriginalTargetFrameRate = Application.targetFrameRate;
            }

            (int vSyncCount, int targetFrameRate) = GraphicsPresets.FramePacing(data.VSync, data.FrameRateLimit, VSyncAvailable);
            QualitySettings.vSyncCount = vSyncCount;
            Application.targetFrameRate = targetFrameRate;

            m_Camera = Camera.main;
            ApplyCamera();
        }

        private static void ApplyShadows(UniversalRenderPipelineAsset asset, ShadowParameters shadows)
        {
            // A distance of 0 switches the sun shadows off: URP draws them only up to the
            // shadow distance (and not at all without one).
            asset.shadowDistance = shadows.Distance;
            asset.shadowCascadeCount = Mathf.Clamp(shadows.Cascades, 1, 4);
            asset.mainLightShadowmapResolution = shadows.Resolution;
            SetProperty(asset, "supportsSoftShadows", shadows.Soft);

            PropertyInfo quality = asset.GetType().GetProperty("softShadowQuality", AnyInstance);
            if (shadows.Soft && quality != null && quality.PropertyType.IsEnum)
            {
                // URP's SoftShadowQuality: UsePipelineSettings, Low, Medium, High.
                SetProperty(asset, "softShadowQuality", Enum.ToObject(quality.PropertyType, shadows.SoftQuality + 1));
            }
        }

        private static void ApplyAmbientOcclusion(UniversalRenderPipelineAsset asset, AmbientOcclusionParameters ao)
        {
            foreach (ScriptableRendererFeature feature in SsaoFeatures(asset))
            {
                feature.SetActive(ao.Enabled);
                object settings = GetField(feature, "m_Settings");
                if (settings == null)
                {
                    continue;
                }

                SetFieldEnumOrValue(settings, "Downsample", ao.Downsample);
                // DepthSource: Depth, DepthNormals. AOSampleOption / BlurQualityOptions: High, Medium, Low.
                SetFieldEnumOrValue(settings, "Source", ao.FromDepth ? 0 : 1);
                SetFieldEnumOrValue(settings, "Samples", ao.Samples);
                SetFieldEnumOrValue(settings, "BlurQuality", ao.Blur);
            }
        }

        private void ApplyCamera()
        {
            if (m_Camera == null || m_Current == null)
            {
                return;
            }

            UniversalAdditionalCameraData data = m_Camera.GetUniversalAdditionalCameraData();
            if (data == null)
            {
                return;
            }

            switch (m_Current.Options.AntiAliasing)
            {
                case AntiAliasingMode.Fxaa:
                    data.antialiasing = UnityEngine.Rendering.Universal.AntialiasingMode.FastApproximateAntialiasing;
                    break;
                case AntiAliasingMode.Smaa:
                    data.antialiasing = UnityEngine.Rendering.Universal.AntialiasingMode.SubpixelMorphologicalAntiAliasing;
                    data.antialiasingQuality = AntialiasingQuality.High;
                    break;
                default:
                    data.antialiasing = UnityEngine.Rendering.Universal.AntialiasingMode.None;
                    break;
            }
        }

        private void CreateBloomOverride()
        {
            var volumeObject = new GameObject("BloomOverride");
            volumeObject.transform.SetParent(transform, false);
            m_Volume = volumeObject.AddComponent<Volume>();
            m_Volume.isGlobal = true;
            m_Volume.priority = OverridePriority;
            m_Profile = ScriptableObject.CreateInstance<VolumeProfile>();
            m_Profile.name = "GraphicsSettingsOverride";
            m_BloomOff = m_Profile.Add<Bloom>(true);
            m_BloomOff.intensity.Override(0f);
            m_BloomOff.active = false;
            m_Volume.sharedProfile = m_Profile;
        }

        private static void Remember(UniversalRenderPipelineAsset asset)
        {
            if (s_Snapshots.ContainsKey(asset))
            {
                return;
            }

            var snapshot = new AssetSnapshot
            {
                ShadowDistance = asset.shadowDistance,
                Cascades = asset.shadowCascadeCount,
                Resolution = asset.mainLightShadowmapResolution,
                SoftShadows = asset.supportsSoftShadows,
                SoftQuality = GetProperty(asset, "softShadowQuality"),
                RenderScale = asset.renderScale,
            };

            foreach (ScriptableRendererFeature feature in SsaoFeatures(asset))
            {
                object settings = GetField(feature, "m_Settings");
                snapshot.Features.Add(new FeatureSnapshot
                {
                    Feature = feature,
                    Active = feature.isActive,
                    Settings = settings,
                    Downsample = GetField(settings, "Downsample"),
                    Source = GetField(settings, "Source"),
                    Samples = GetField(settings, "Samples"),
                    Blur = GetField(settings, "BlurQuality"),
                });
            }

            s_Snapshots[asset] = snapshot;
        }

        private static List<ScriptableRendererFeature> SsaoFeatures(UniversalRenderPipelineAsset asset)
        {
            var result = new List<ScriptableRendererFeature>();
            foreach (ScriptableRendererData data in asset.rendererDataList)
            {
                if (data == null)
                {
                    continue;
                }

                foreach (ScriptableRendererFeature feature in data.rendererFeatures)
                {
                    if (feature != null && feature.GetType().Name == SsaoFeatureType)
                    {
                        result.Add(feature);
                    }
                }
            }

            return result;
        }

        private static object GetProperty(object target, string name)
        {
            MethodInfo getter = target?.GetType().GetProperty(name, AnyInstance)?.GetGetMethod(true);
            return getter?.Invoke(target, null);
        }

        private static void SetProperty(object target, string name, object value)
        {
            MethodInfo setter = target?.GetType().GetProperty(name, AnyInstance)?.GetSetMethod(true);
            setter?.Invoke(target, new[] { value });
        }

        private static object GetField(object target, string name)
        {
            return target?.GetType().GetField(name, AnyInstance)?.GetValue(target);
        }

        private static void SetField(object target, string name, object value)
        {
            if (value != null)
            {
                target?.GetType().GetField(name, AnyInstance)?.SetValue(target, value);
            }
        }

        private static void SetFieldEnumOrValue(object target, string name, object value)
        {
            FieldInfo field = target?.GetType().GetField(name, AnyInstance);
            if (field == null)
            {
                return;
            }

            field.SetValue(target, field.FieldType.IsEnum ? Enum.ToObject(field.FieldType, value) : value);
        }

#if UNITY_EDITOR
        [InitializeOnLoadMethod]
        private static void RestoreWhenLeavingPlayMode()
        {
            EditorApplication.playModeStateChanged += state =>
            {
                if (state == PlayModeStateChange.ExitingPlayMode)
                {
                    Restore();
                }
            };
        }
#endif

        #endregion
    }
}
