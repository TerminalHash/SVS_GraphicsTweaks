#nullable enable
using System;
using System.Reflection;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP;
using Il2CppInterop.Runtime;
using Il2CppInterop.Runtime.InteropTypes;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;

namespace SVS_GraphicsTweaks
{
    [BepInProcess("SamabakeScramble")]
    [BepInPlugin(GUID, PLUGIN_NAME, VERSION)]
    public class Plugin : BasePlugin
    {
        public const string PLUGIN_NAME = "SVS_GraphicsTweaks";
        public const string COPYRIGHT = "Copyright © TerminalHash 2026";
        public const string COMPANY = "SVS_GraphicsTweaks";

        public const string GUID = "th.SVS.GraphicsTweaks";
        public const string VERSION = "1.1.1";

        internal static new ManualLogSource Log = null!;

        // Rendering (URP)
        public static ConfigEntry<int> RenderScale = null!;
        public static ConfigEntry<int> Msaa = null!;
        public static ConfigEntry<ToggleOption> MainLightShadows = null!;
        public static ConfigEntry<int> MainShadowResolution = null!;
        public static ConfigEntry<float> ShadowDistance = null!;
        public static ConfigEntry<int> ShadowCascades = null!;
        public static ConfigEntry<ToggleOption> SoftShadows = null!;
        public static ConfigEntry<ToggleOption> AdditionalLightShadows = null!;
        public static ConfigEntry<int> AdditionalLights = null!;

        // Quality
        public static ConfigEntry<AnisoOption> AnisotropicFiltering = null!;
        public static ConfigEntry<TextureLimitOption> TextureQuality = null!;
        public static ConfigEntry<float> LodBias = null!;
        public static ConfigEntry<int> MaximumLodLevel = null!;
        public static ConfigEntry<ToggleOption> SoftParticles = null!;
        public static ConfigEntry<int> ParticleRaycastBudget = null!;

        // PostFX - Bloom
        public static ConfigEntry<float> BloomIntensity = null!;
        public static ConfigEntry<float> BloomThreshold = null!;
        public static ConfigEntry<float> BloomMaxBrightness = null!;
        public static ConfigEntry<float> AnamorphicFlaresIntensity = null!;

        // PostFX - Vignette
        public static ConfigEntry<float> VignetteOuterRing = null!;
        public static ConfigEntry<float> VignetteInnerRing = null!;
        public static ConfigEntry<float> VignetteFade = null!;
        public static ConfigEntry<string> VignetteColor = null!;

        // PostFX - Depth of Field
        public static ConfigEntry<float> DofDistance = null!;
        public static ConfigEntry<float> DofAperture = null!;
        public static ConfigEntry<float> DofFocalLength = null!;
        public static ConfigEntry<float> DofBokehIntensity = null!;
        public static ConfigEntry<int> DofDownsampling = null!;

        // PostFX - SSAO
        public static ConfigEntry<float> SsaoIntensity = null!;
        public static ConfigEntry<float> SsaoRadius = null!;
        public static ConfigEntry<int> SsaoSampleCount = null!;
        public static ConfigEntry<ToggleOption> SsaoDownsample = null!;
        public static ConfigEntry<ToggleOption> SsaoAfterOpaque = null!;

        // PostFX - Fog
        public static ConfigEntry<float> FogDensity = null!;
        public static ConfigEntry<float> FogStartDistance = null!;
        public static ConfigEntry<float> FogEndDistance = null!;
        public static ConfigEntry<string> FogColor = null!;

        // Screen
        public static ConfigEntry<int> RefreshRate = null!;
        public static ConfigEntry<FullscreenOption> ScreenMode = null!;

        // Framerate
        public static ConfigEntry<VSyncOption> VSync = null!;
        public static ConfigEntry<int> TargetFps = null!;

        public static ConfigEntry<bool> VerboseLog = null!;

        private static bool _urpWarningLogged;
        private static string? _urpError;
        private static UnityAction<Scene, LoadSceneMode>? _sceneLoaded;
        private static Il2CppSystem.Type? _volumeType;
        private static Type? _volumeWrapperType;
        private static bool _volumeTypeWarningLogged;
        private static Type? _beautifyType;
        private static Type? _ssaoType;
        private static bool _beautifyTypeWarningLogged;
        private static bool _ssaoTypeWarningLogged;
        private static bool _tryCastWarningLogged;
        private static readonly MethodInfo? TryCastMethod = FindTryCastMethod();
        private static int _lastScreenMode = int.MinValue;
        private static int _lastRefreshRate = int.MinValue;

        public override void Load()
        {
            Log = base.Log;

            RenderScale = Bind("Rendering (URP)", "Render scale %", 0,
                "URP render resolution in percent of the window. 0 = vanilla (100). " +
                "50 renders the 3D scene at half resolution and upscales it; UI stays sharp. " +
                "Acceptable 10-200.",
                new AcceptableValueRange<int>(0, 200));

            Msaa = Bind("Rendering (URP)", "MSAA", -1,
                "URP MSAA samples. -1 = vanilla (8). 1 disables MSAA; 2, 4 and 8 set the sample count.",
                new AcceptableValueList<int>(-1, 1, 2, 4, 8));

            MainLightShadows = Bind("Rendering (URP)", "Main light shadows", ToggleOption.Vanilla,
                "Main directional light shadows. Vanilla = on.");

            MainShadowResolution = Bind("Rendering (URP)", "Main shadow resolution", -1,
                "Main light shadowmap resolution. -1 = vanilla (4096).",
                new AcceptableValueList<int>(-1, 256, 512, 1024, 2048, 4096));

            ShadowDistance = Bind("Rendering (URP)", "Shadow distance", -1f,
                "Maximum URP shadow distance in meters. -1 = vanilla (50). " +
                "Lower values reduce shadow draw cost and make cascades sharper.",
                new AcceptableValueRange<float>(-1f, 200f));

            ShadowCascades = Bind("Rendering (URP)", "Shadow cascades", -1,
                "Number of shadow cascades. -1 = vanilla (4). Fewer cascades are cheaper.",
                new AcceptableValueList<int>(-1, 1, 2, 3, 4));

            SoftShadows = Bind("Rendering (URP)", "Soft shadows", ToggleOption.Vanilla,
                "URP soft shadows. Vanilla = on.");

            AdditionalLightShadows = Bind("Rendering (URP)", "Additional light shadows", ToggleOption.Vanilla,
                "Point and spot light shadows. Vanilla = on.");

            AdditionalLights = Bind("Rendering (URP)", "Max additional lights", -1,
                "Per-object limit for additional lights. -1 = vanilla (8). 0 disables them.",
                new AcceptableValueList<int>(-1, 0, 1, 2, 3, 4, 5, 6, 7, 8));

            AnisotropicFiltering = Bind("Quality", "Anisotropic filtering", AnisoOption.Vanilla,
                "Texture anisotropic filtering. Vanilla = Force Enable.");

            TextureQuality = Bind("Quality", "Texture quality", TextureLimitOption.Vanilla,
                "Global texture mipmap limit. Vanilla = Full. Lower values save video memory.");

            LodBias = Bind("Quality", "LOD bias", -1f,
                "LOD selection bias. -1 = vanilla (2.0). Higher values keep higher-detail meshes longer.",
                new AcceptableValueRange<float>(-1f, 10f));

            MaximumLodLevel = Bind("Quality", "Maximum LOD level", -1,
                "Highest LOD level allowed. -1 = vanilla (0 = all LODs). " +
                "Values above 0 discard detailed LODs permanently.",
                new AcceptableValueRange<int>(-1, 8));

            SoftParticles = Bind("Quality", "Soft particles", ToggleOption.Vanilla,
                "Soft particle blending. Vanilla = on.");

            ParticleRaycastBudget = Bind("Quality", "Particle raycast budget", -1,
                "Maximum particle raycasts per frame. -1 = vanilla (4096).",
                new AcceptableValueRange<int>(-1, 8192));

            BloomIntensity = Bind("PostFX - Bloom", "Intensity", -1f,
                "Beautify bloom intensity. -1 = vanilla. Requires Bloom enabled in the game graphics settings.",
                new AcceptableValueRange<float>(-1f, 10f));

            BloomThreshold = Bind("PostFX - Bloom", "Threshold", -1f,
                "Bloom threshold. Higher values restrict bloom to brighter pixels. -1 = vanilla.",
                new AcceptableValueRange<float>(-1f, 10f));

            BloomMaxBrightness = Bind("PostFX - Bloom", "Max brightness", -1f,
                "Bloom maximum brightness. -1 = vanilla.",
                new AcceptableValueRange<float>(-1f, 10f));

            AnamorphicFlaresIntensity = Bind("PostFX - Bloom", "Anamorphic flares intensity", -1f,
                "Beautify anamorphic flare intensity. -1 = vanilla.",
                new AcceptableValueRange<float>(-1f, 10f));

            VignetteOuterRing = Bind("PostFX - Vignette", "Outer ring", -1f,
                "Vignette outer ring. -1 = vanilla.",
                new AcceptableValueRange<float>(-1f, 1f));

            VignetteInnerRing = Bind("PostFX - Vignette", "Inner ring", -1f,
                "Vignette inner ring. -1 = vanilla.",
                new AcceptableValueRange<float>(-1f, 1f));

            VignetteFade = Bind("PostFX - Vignette", "Fade", -1f,
                "Vignette fade. -1 = vanilla.",
                new AcceptableValueRange<float>(-1f, 1f));

            VignetteColor = Bind("PostFX - Vignette", "Color", "",
                "Vignette color as hex #RRGGBBAA. Empty = vanilla.");

            DofDistance = Bind("PostFX - Depth of Field", "Focus distance", -1f,
                "Depth-of-field focus distance. -1 = vanilla.",
                new AcceptableValueRange<float>(-1f, 100f));

            DofAperture = Bind("PostFX - Depth of Field", "Aperture", -1f,
                "Depth-of-field aperture. -1 = vanilla.",
                new AcceptableValueRange<float>(-1f, 32f));

            DofFocalLength = Bind("PostFX - Depth of Field", "Focal length", -1f,
                "Depth-of-field focal length. -1 = vanilla.",
                new AcceptableValueRange<float>(-1f, 300f));

            DofBokehIntensity = Bind("PostFX - Depth of Field", "Bokeh intensity", -1f,
                "Depth-of-field bokeh intensity. -1 = vanilla.",
                new AcceptableValueRange<float>(-1f, 10f));

            DofDownsampling = Bind("PostFX - Depth of Field", "Downsampling", -1,
                "Depth-of-field downsampling level. -1 = vanilla.",
                new AcceptableValueRange<int>(-1, 4));

            SsaoIntensity = Bind("PostFX - SSAO", "Intensity", -1f,
                "SSAO intensity. -1 = vanilla. Requires SSAO enabled in the game graphics settings.",
                new AcceptableValueRange<float>(-1f, 10f));

            SsaoRadius = Bind("PostFX - SSAO", "Radius", -1f,
                "SSAO radius. -1 = vanilla.",
                new AcceptableValueRange<float>(-1f, 5f));

            SsaoSampleCount = Bind("PostFX - SSAO", "Sample count", -1,
                "SSAO sample count. -1 = vanilla.",
                new AcceptableValueList<int>(-1, 4, 6, 8, 10, 12, 14, 16));

            SsaoDownsample = Bind("PostFX - SSAO", "Downsample", ToggleOption.Vanilla,
                "SSAO half-resolution pass. Vanilla = game default.");

            SsaoAfterOpaque = Bind("PostFX - SSAO", "After opaque", ToggleOption.Vanilla,
                "SSAO after-opaque pass. Vanilla = game default.");

            FogDensity = Bind("PostFX - Fog", "Density", -1f,
                "Fog density. -1 = vanilla. Requires Fog enabled in the game graphics settings.",
                new AcceptableValueRange<float>(-1f, 1f));

            FogStartDistance = Bind("PostFX - Fog", "Start distance", -1f,
                "Fog start distance. -1 = vanilla.",
                new AcceptableValueRange<float>(-1f, 500f));

            FogEndDistance = Bind("PostFX - Fog", "End distance", -1f,
                "Fog end distance. -1 = vanilla.",
                new AcceptableValueRange<float>(-1f, 2000f));

            FogColor = Bind("PostFX - Fog", "Color", "",
                "Fog color as hex #RRGGBBAA. Empty = vanilla.");

            RefreshRate = Bind("Screen", "Refresh rate", -1,
                "Preferred display refresh rate. -1 = vanilla. 0 = highest supported by the display. " +
                "Applied with the current resolution and fullscreen mode.",
                new AcceptableValueRange<int>(-1, 360));

            ScreenMode = Bind("Screen", "Fullscreen mode", FullscreenOption.Vanilla,
                "Fullscreen presentation mode. Vanilla = game default.");

            VSync = Bind("Framerate", "V-Sync", VSyncOption.Vanilla,
                "V-Sync mode. Vanilla = On. Set Off for a target FPS cap to take effect.");

            TargetFps = Bind("Framerate", "Target FPS", -2,
                "-2 = vanilla (-1 unlimited). -1 = unlimited. Positive values cap the framerate; " +
                "V-Sync must be Off.",
                new AcceptableValueRange<int>(-2, 1000));

            VerboseLog = Config.Bind("Logging", "Debug log", false,
                "Log the applied values on every apply.");

            _sceneLoaded = new Action<Scene, LoadSceneMode>(OnSceneLoaded);
            SceneManager.sceneLoaded += _sceneLoaded;

            Apply();
            Log.LogInfo($"{PLUGIN_NAME} v{VERSION} loaded.");
        }

        public override bool Unload()
        {
            if (_sceneLoaded != null)
                SceneManager.sceneLoaded -= _sceneLoaded;
            return true;
        }

        private ConfigEntry<T> Bind<T>(string section, string key, T value, string description,
            AcceptableValueBase? acceptable = null)
        {
            ConfigEntry<T> entry = acceptable == null
                ? Config.Bind(section, key, value, new ConfigDescription(description))
                : Config.Bind(section, key, value, new ConfigDescription(description, acceptable));
            entry.SettingChanged += (_, _) => Apply();
            return entry;
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => Apply();

        private static void Apply()
        {
            ApplySafely("quality", ApplyQuality);
            ApplySafely("urp", ApplyUrp);
            ApplySafely("post-fx", ApplyPostFx);
            ApplySafely("screen", ApplyScreen);

            if (VerboseLog.Value)
                Log.LogInfo($"[GraphicsTweaks] quality: aniso={QualitySettings.anisotropicFiltering} " +
                            $"textureLimit={QualitySettings.masterTextureLimit} lodBias={QualitySettings.lodBias} " +
                            $"maxLod={QualitySettings.maximumLODLevel} softParticles={QualitySettings.softParticles} " +
                            $"particleBudget={QualitySettings.particleRaycastBudget} " +
                            $"vSync={QualitySettings.vSyncCount} targetFps={Application.targetFrameRate} " +
                            $"screen={Screen.fullScreenMode}/{Screen.currentResolution.refreshRate}Hz");
        }

        private static void ApplySafely(string name, Action action)
        {
            try { action(); }
            catch (Exception ex) { Log.LogWarning($"[GraphicsTweaks] {name} apply failed: {ex}"); }
        }

        private static void ApplyQuality()
        {
            if (AnisotropicFiltering.Value != AnisoOption.Vanilla)
                QualitySettings.anisotropicFiltering = (AnisotropicFiltering)(int)AnisotropicFiltering.Value;

            if (TextureQuality.Value != TextureLimitOption.Vanilla)
#pragma warning disable CS0618
                QualitySettings.masterTextureLimit = (int)TextureQuality.Value;
#pragma warning restore CS0618

            if (LodBias.Value >= 0f)
                QualitySettings.lodBias = LodBias.Value;

            if (MaximumLodLevel.Value >= 0)
                QualitySettings.maximumLODLevel = MaximumLodLevel.Value;

            if (SoftParticles.Value != ToggleOption.Vanilla)
                QualitySettings.softParticles = SoftParticles.Value == ToggleOption.On;

            if (ParticleRaycastBudget.Value >= 0)
                QualitySettings.particleRaycastBudget = ParticleRaycastBudget.Value;

            if (VSync.Value != VSyncOption.Vanilla)
                QualitySettings.vSyncCount = (int)VSync.Value;

            if (TargetFps.Value != -2)
                Application.targetFrameRate = TargetFps.Value;
        }

        private static void ApplyUrp()
        {
            object? asset = GetUrpAsset();
            if (asset == null)
            {
                if (!_urpWarningLogged)
                {
                    _urpWarningLogged = true;
                    Log.LogWarning("[GraphicsTweaks] URP asset not found; rendering settings were not applied." +
                                   (_urpError == null ? "" : " " + _urpError));
                }
                return;
            }

            if (RenderScale.Value > 0)
                SetUrp(asset, "renderScale", Mathf.Clamp(RenderScale.Value, 10, 200) / 100f);

            if (Msaa.Value >= 0)
                SetUrp(asset, "msaaSampleCount", Msaa.Value);

            if (MainLightShadows.Value != ToggleOption.Vanilla)
                SetUrp(asset, "supportsMainLightShadows", MainLightShadows.Value == ToggleOption.On);

            if (MainShadowResolution.Value >= 0)
                SetUrp(asset, "mainLightShadowmapResolution", MainShadowResolution.Value);

            if (ShadowDistance.Value >= 0f)
                SetUrp(asset, "shadowDistance", ShadowDistance.Value);

            if (ShadowCascades.Value >= 0)
                SetUrp(asset, "shadowCascadeCount", ShadowCascades.Value);

            if (SoftShadows.Value != ToggleOption.Vanilla)
                SetUrp(asset, "supportsSoftShadows", SoftShadows.Value == ToggleOption.On);

            if (AdditionalLightShadows.Value != ToggleOption.Vanilla)
                SetUrp(asset, "supportsAdditionalLightShadows", AdditionalLightShadows.Value == ToggleOption.On);

            if (AdditionalLights.Value >= 0)
                SetUrp(asset, "maxAdditionalLightsCount", AdditionalLights.Value);
        }

        internal static void ApplyPostFx()
        {
            int beautifyCount = 0;
            int ssaoCount = 0;
            try
            {
                beautifyCount = ApplySceneVolumes();

                object? ssaoList = typeof(Manager.Game)
                    .GetProperty("SSAOFeatures", BindingFlags.Public | BindingFlags.Static)?
                    .GetValue(null);
                if (ssaoList != null)
                    ForEachList(ssaoList, f => { if (ApplyToSsao(f)) ssaoCount++; });

                ApplyFog();
                if (VerboseLog.Value)
                    Log.LogInfo($"[GraphicsTweaks] post-fx: beautify={beautifyCount} ssao={ssaoCount}");
            }
            catch (Exception ex)
            {
                Log.LogWarning($"[GraphicsTweaks] post-fx apply failed: {ex}");
            }
        }

        private static int ApplySceneVolumes()
        {
            Il2CppSystem.Type? volumeType = GetVolumeType();
            Type? volumeWrapperType = GetVolumeWrapperType();
            Type? beautifyType = GetBeautifyType();
            if (volumeType == null || volumeWrapperType == null || beautifyType == null) return 0;

            int count = 0;
            int sceneCount = SceneManager.sceneCount;
            for (int s = 0; s < sceneCount; s++)
            {
                Scene scene = SceneManager.GetSceneAt(s);
                if (!scene.isLoaded) continue;

                foreach (GameObject root in scene.GetRootGameObjects())
                {
                    if (root == null) continue;
                    foreach (Component component in root.GetComponentsInChildren(volumeType, true))
                    {
                        if (component == null) continue;
                        object? volume = CastObject(component, volumeWrapperType);
                        if (volume == null) continue;
                        object? profile = GetMember(volume, "profile");
                        if (profile == null) continue;
                        object? components = GetMember(profile, "components");
                        if (components == null) continue;

                        ForEachList(components, c =>
                        {
                            object? beautify = CastObject(c, beautifyType);
                            if (beautify == null) return;
                            ApplyToBeautify(beautify);
                            count++;
                        });
                    }
                }
            }
            return count;
        }

        private static Il2CppSystem.Type? GetVolumeType()
        {
            if (_volumeType != null) return _volumeType;
            try
            {
                IntPtr classPointer = IL2CPP.GetIl2CppClass(
                    "Unity.RenderPipelines.Core.Runtime.dll", "UnityEngine.Rendering", "Volume");
                if (classPointer == IntPtr.Zero)
                {
                    if (!_volumeTypeWarningLogged)
                    {
                        _volumeTypeWarningLogged = true;
                        Log.LogWarning("[GraphicsTweaks] Volume class not found; post-effect scan skipped.");
                    }
                    return null;
                }
                _volumeType = Il2CppType.TypeFromPointer(classPointer);
                return _volumeType;
            }
            catch (Exception ex)
            {
                if (!_volumeTypeWarningLogged)
                {
                    _volumeTypeWarningLogged = true;
                    Log.LogWarning($"[GraphicsTweaks] Volume type lookup failed: {ex.Message}");
                }
                return null;
            }
        }

        private static Type? GetVolumeWrapperType()
        {
            if (_volumeWrapperType != null) return _volumeWrapperType;
            _volumeWrapperType = FindType("UnityEngine.Rendering.Volume", "Unity.RenderPipelines.Core.Runtime");
            if (_volumeWrapperType == null && !_volumeTypeWarningLogged)
            {
                _volumeTypeWarningLogged = true;
                Log.LogWarning("[GraphicsTweaks] Volume wrapper type not found; post-effect scan skipped.");
            }
            return _volumeWrapperType;
        }

        private static Type? GetBeautifyType()
        {
            if (_beautifyType != null) return _beautifyType;
            _beautifyType = FindType("Beautify.Universal.Beautify", "Beautify.Universal.Runtime");
            if (_beautifyType == null && !_beautifyTypeWarningLogged)
            {
                _beautifyTypeWarningLogged = true;
                Log.LogWarning("[GraphicsTweaks] Beautify type not found; post-effect values were not applied.");
            }
            return _beautifyType;
        }

        private static Type? GetSsaoType()
        {
            if (_ssaoType != null) return _ssaoType;
            _ssaoType = FindType(
                "UnityEngine.Rendering.Universal.ScreenSpaceAmbientOcclusion",
                "Unity.RenderPipelines.Universal.Runtime");
            if (_ssaoType == null && !_ssaoTypeWarningLogged)
            {
                _ssaoTypeWarningLogged = true;
                Log.LogWarning("[GraphicsTweaks] SSAO feature type not found; SSAO values were not applied.");
            }
            return _ssaoType;
        }

        private static Type? FindType(string fullName, string assemblyName)
        {
            try
            {
                Type? type = Type.GetType($"{fullName}, {assemblyName}");
                type ??= Assembly.Load(assemblyName).GetType(fullName);
                return type;
            }
            catch
            {
                return null;
            }
        }

        private static MethodInfo? FindTryCastMethod()
        {
            foreach (MethodInfo method in typeof(Il2CppObjectBase)
                         .GetMethods(BindingFlags.Public | BindingFlags.Instance))
            {
                if (method.Name == "TryCast" && method.IsGenericMethodDefinition) return method;
            }
            return null;
        }

        private static object? CastObject(object source, Type targetType)
        {
            if (TryCastMethod == null)
            {
                if (!_tryCastWarningLogged)
                {
                    _tryCastWarningLogged = true;
                    Log.LogWarning("[GraphicsTweaks] Il2Cpp TryCast was not found; post-effect scan skipped.");
                }
                return null;
            }
            try
            {
                return TryCastMethod.MakeGenericMethod(targetType).Invoke(source, null);
            }
            catch (Exception ex)
            {
                Log.LogWarning($"[GraphicsTweaks] cast to {targetType.Name} failed: {ex.Message}");
                return null;
            }
        }

        private static void ApplyToBeautify(object beautify)
        {
            // The game owns the main Bloom/Vignette/DOF override switches. Only
            // the secondary parameters are forced on, so a disabled game toggle
            // cannot be overridden by a detail value.
            SetParameterFloat(beautify, "bloomIntensity", BloomIntensity, false);
            SetParameterFloat(beautify, "bloomThreshold", BloomThreshold);
            SetParameterFloat(beautify, "bloomMaxBrightness", BloomMaxBrightness);
            SetParameterFloat(beautify, "anamorphicFlaresIntensity", AnamorphicFlaresIntensity, false);

            SetParameterFloat(beautify, "vignettingOuterRing", VignetteOuterRing);
            SetParameterFloat(beautify, "vignettingInnerRing", VignetteInnerRing, false);
            SetParameterFloat(beautify, "vignettingFade", VignetteFade);
            SetParameterColor(beautify, "vignettingColor", VignetteColor);

            SetParameterFloat(beautify, "depthOfFieldDistance", DofDistance);
            SetParameterFloat(beautify, "depthOfFieldAperture", DofAperture);
            SetParameterFloat(beautify, "depthOfFieldFocalLength", DofFocalLength);
            SetParameterFloat(beautify, "depthOfFieldBokehIntensity", DofBokehIntensity);
            SetParameterInt(beautify, "depthOfFieldDownsampling", DofDownsampling);
        }

        private static bool ApplyToSsao(object feature)
        {
            Type? ssaoType = GetSsaoType();
            if (ssaoType == null) return false;

            object? ssao = CastObject(feature, ssaoType);
            if (ssao == null) return false;

            object? settings = GetMember(ssao, "m_Settings");
            if (settings == null) return false;

            SetFieldFloat(settings, "Intensity", SsaoIntensity);
            SetFieldFloat(settings, "Radius", SsaoRadius);
            SetFieldInt(settings, "SampleCount", SsaoSampleCount);
            SetFieldToggle(settings, "Downsample", SsaoDownsample);
            SetFieldToggle(settings, "AfterOpaque", SsaoAfterOpaque);
            return true;
        }

        private static void ApplyFog()
        {
            if (FogDensity.Value >= 0f)
                RenderSettings.fogDensity = FogDensity.Value;
            if (FogStartDistance.Value >= 0f)
                RenderSettings.fogStartDistance = FogStartDistance.Value;
            if (FogEndDistance.Value >= 0f)
                RenderSettings.fogEndDistance = FogEndDistance.Value;
            if (TryParseColor(FogColor.Value, out Color color))
                RenderSettings.fogColor = color;
        }

        private static void ApplyScreen()
        {
            if (ScreenMode.Value == FullscreenOption.Vanilla && RefreshRate.Value < 0) return;
            if (Screen.width <= 0 || Screen.height <= 0) return;

            FullScreenMode mode = ScreenMode.Value == FullscreenOption.Vanilla
                ? Screen.fullScreenMode
                : (FullScreenMode)(int)ScreenMode.Value;
            int rate = RefreshRate.Value >= 0 ? RefreshRate.Value : Screen.currentResolution.refreshRate;

            if (_lastScreenMode == (int)mode && _lastRefreshRate == rate) return;
            Screen.SetResolution(Screen.width, Screen.height, mode, rate);
            _lastScreenMode = (int)mode;
            _lastRefreshRate = rate;
        }

        private static void ForEachList(object list, Action<object> action)
        {
            Type type = list.GetType();
            PropertyInfo? countProperty = type.GetProperty("Count", BindingFlags.Public | BindingFlags.Instance);
            MethodInfo? countMethod = type.GetMethod("get_Count", BindingFlags.Public | BindingFlags.Instance);
            PropertyInfo? itemProperty = type.GetProperty("Item", BindingFlags.Public | BindingFlags.Instance);
            MethodInfo? itemMethod = type.GetMethod("get_Item", BindingFlags.Public | BindingFlags.Instance);
            if ((countProperty == null && countMethod == null) || (itemProperty == null && itemMethod == null))
            {
                Log.LogWarning($"[GraphicsTweaks] unsupported list type {type.FullName}.");
                return;
            }

            int count = countProperty != null
                ? (int)countProperty.GetValue(list)!
                : (int)countMethod!.Invoke(list, null)!;
            for (int i = 0; i < count; i++)
            {
                object? item = itemProperty != null
                    ? itemProperty.GetValue(list, new object[] { i })
                    : itemMethod!.Invoke(list, new object[] { i });
                if (item != null) action(item);
            }
        }

        private static object? GetMember(object target, string name)
        {
            Type type = target.GetType();
            PropertyInfo? property = type.GetProperty(name, BindingFlags.Public | BindingFlags.Instance);
            if (property != null) return property.GetValue(target);
            FieldInfo? field = type.GetField(name, BindingFlags.Public | BindingFlags.Instance);
            return field?.GetValue(target);
        }

        private static void SetMember(object target, string name, object value)
        {
            Type type = target.GetType();
            try
            {
                PropertyInfo? property = type.GetProperty(name, BindingFlags.Public | BindingFlags.Instance);
                if (property != null && property.CanWrite)
                {
                    property.SetValue(target, value);
                    return;
                }
                FieldInfo? field = type.GetField(name, BindingFlags.Public | BindingFlags.Instance);
                if (field != null)
                {
                    field.SetValue(target, value);
                    return;
                }
                Log.LogWarning($"[GraphicsTweaks] {type.Name} has no writable '{name}'.");
            }
            catch (Exception ex)
            {
                Log.LogWarning($"[GraphicsTweaks] failed to set {type.Name}.{name}: {ex.Message}");
            }
        }

        private static void SetParameterValue(object component, string name, object value, bool forceOverride = true)
        {
            object? parameter = GetMember(component, name);
            if (parameter == null)
            {
                Log.LogWarning($"[GraphicsTweaks] {component.GetType().Name} has no '{name}' parameter.");
                return;
            }
            if (forceOverride)
                SetMember(parameter, "overrideState", true);
            SetMember(parameter, "value", value);
        }

        private static void SetParameterFloat(object component, string name, ConfigEntry<float> entry,
            bool forceOverride = true)
        {
            if (entry.Value >= 0f) SetParameterValue(component, name, entry.Value, forceOverride);
        }

        private static void SetParameterInt(object component, string name, ConfigEntry<int> entry)
        {
            if (entry.Value >= 0) SetParameterValue(component, name, entry.Value);
        }

        private static void SetParameterColor(object component, string name, ConfigEntry<string> entry)
        {
            if (TryParseColor(entry.Value, out Color color))
                SetParameterValue(component, name, color);
        }

        private static void SetFieldFloat(object target, string name, ConfigEntry<float> entry)
        {
            if (entry.Value >= 0f) SetMember(target, name, entry.Value);
        }

        private static void SetFieldInt(object target, string name, ConfigEntry<int> entry)
        {
            if (entry.Value >= 0) SetMember(target, name, entry.Value);
        }

        private static void SetFieldToggle(object target, string name, ConfigEntry<ToggleOption> entry)
        {
            if (entry.Value != ToggleOption.Vanilla)
                SetMember(target, name, entry.Value == ToggleOption.On);
        }

        private static bool TryParseColor(string? text, out Color color)
        {
            color = default;
            if (string.IsNullOrWhiteSpace(text)) return false;
            if (ColorUtility.TryParseHtmlString(text, out color)) return true;
            Log.LogWarning($"[GraphicsTweaks] invalid color '{text}', expected #RRGGBBAA.");
            return false;
        }

        private static object? GetUrpAsset()
        {
            try
            {
                Type? type = Type.GetType(
                    "UnityEngine.Rendering.Universal.UniversalRenderPipeline, Unity.RenderPipelines.Universal.Runtime");
                type ??= Assembly.Load("Unity.RenderPipelines.Universal.Runtime")
                    .GetType("UnityEngine.Rendering.Universal.UniversalRenderPipeline");
                return type?.GetProperty("asset", BindingFlags.Public | BindingFlags.Static)?.GetValue(null);
            }
            catch (Exception ex)
            {
                _urpError = ex.Message;
                return null;
            }
        }

        private static void SetUrp(object asset, string name, object value) => SetMember(asset, name, value);

        public enum ToggleOption
        {
            Vanilla = -1,
            Off = 0,
            On = 1,
        }

        public enum AnisoOption
        {
            Vanilla = -1,
            Disable = 0,
            Enable = 1,
            ForceEnable = 2,
        }

        public enum TextureLimitOption
        {
            Vanilla = -1,
            Full = 0,
            Half = 1,
            Quarter = 2,
            Eighth = 3,
        }

        public enum VSyncOption
        {
            Vanilla = -1,
            Off = 0,
            On = 1,
            Half = 2,
        }

        public enum FullscreenOption
        {
            Vanilla = -1,
            Exclusive = 0,
            Borderless = 1,
            Maximized = 2,
            Windowed = 3,
        }
    }
}
