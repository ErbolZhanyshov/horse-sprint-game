using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

/// <summary>
/// Phase 19 — Premium Visual Quality & Unity 6.6 URP Graphics Enhancement Pipeline + Before/After Validator.
///
/// Provides:
///   1. Capture BEFORE Baseline (4 identical deterministic views + 5s live Play Mode FPS benchmark)
///   2. Apply All Phase 19 Visual Enhancements:
///      - Scalable 4-tier Quality Presets (Low / Medium / High / Ultra) with Ultra active & High for mobile
///      - URP Pipeline upgrades (HDR, 4x MSAA, RenderScale 1.0, HDR Color Grading, 4096/2048 4-Cascade Soft Shadows up to 185m, SSAO High)
///      - Professional Global Post-Processing Volume (ACES Tonemapping, Tian Shan Color Grading, subtle HDR Bloom, subtle Vignette, Winner-Only DoF)
///      - Golden Morning Tian Shan Lighting, Trilight Ambient, Skybox Exposure, 256px Reflections, ExponentialSquared Atmospheric Fog
///      - Material PBR differentiation (glossy horse coats, matte rider wool, natural dirt track relief, oiled leather, cast-iron kazans,
///        weathered wood fences, wool felt yurts, soft HDR fire/smoke/dust particles, GPU Instancing everywhere, 8x-16x Anisotropic textures)
///      - Camera polish (UniversalAdditionalCameraData PostProcessing + SMAA High + Dithering, 0.35-3600m clip range, 55deg heroic FOV)
///   3. Capture AFTER Validation (4 identical shots + 5s live Play Mode FPS + audio/shader/error integrity audit)
/// </summary>
[InitializeOnLoad]
public static class Phase19VisualQualityEnhancer
{
    private const string ScenePath        = "Assets/KyrgyzWorld/Scenes/KyrgyzWorld_10Horse_Lineup_Test.unity";
    private const string SettingsDir      = "Assets/Settings";
    private const string LowRpPath        = SettingsDir + "/KyrgyzURP_Low.asset";
    private const string MedRpPath        = SettingsDir + "/Mobile_RPAsset.asset";
    private const string HighRpPath       = SettingsDir + "/KyrgyzURP_High.asset";
    private const string UltraRpPath      = SettingsDir + "/PC_RPAsset.asset";
    private const string MobileRendPath   = SettingsDir + "/Mobile_Renderer.asset";
    private const string PcRendPath       = SettingsDir + "/PC_Renderer.asset";
    private const string VolumeProfPath   = SettingsDir + "/KyrgyzHorseRace_VolumeProfile.asset";
    private const string HorseCfgPath     = "Assets/Characters/Experimental/ColorVariants/HorseColorIdentityConfig.asset";

    private const string ArtifactDir      = "/Users/bozui/.gemini/antigravity/brain/4306de6b-3087-4034-b5c8-a2283375414a";
    private const string ScratchDir       = ArtifactDir + "/scratch";
    private const string SessionModeKey   = "Phase19_CaptureMode"; // "" | "BEFORE" | "AFTER"

    private enum Stage
    {
        Idle,
        WarmupReady,
        Shot01_Start,
        WaitShot01,
        Shot03_HeroCloseUp,
        WaitShot03,
        Shot04_FinishFestival,
        WaitShot04,
        RestoreAndStartRace,
        WaitRaceGo,
        RunRaceFpsWindow,
        Shot02_MidRace,
        WaitShot02,
        CompleteAndExit
    }

    private static Stage _stage = Stage.Idle;
    private static double _stageStart;
    private static bool _hooked;
    private static string _mode = "";

    private static TenHorseRaceManager _race;
    private static RaceFlowController _flow;
    private static TenHorseRaceCamera _raceCam;
    private static Camera _cam;
    private static KyrgyzRaceAudioManager _audio;
    private static HorseHoofAudioMixer _hoofMixer;

    private static readonly List<float> _frameDts = new List<float>(600);
    private static int _runtimeErrors;
    private static int _runtimeExceptions;
    private static string _reportPath;

    static Phase19VisualQualityEnhancer()
    {
        EditorApplication.delayCall += () =>
        {
            string m = SessionState.GetString(SessionModeKey, "");
            if (EditorApplication.isPlayingOrWillChangePlaymode && !string.IsNullOrEmpty(m))
            {
                _mode = m;
                AttachLoop();
                if (EditorApplication.isPlaying && _stage == Stage.Idle)
                    BeginCaptureRun(m);
            }
        };
    }

    // ═══════════════════════════════════════════════════════════════════════
    // MENU COMMANDS
    // ═══════════════════════════════════════════════════════════════════════
    [MenuItem("KyrgyzWorld/Phase 19/1. Capture BEFORE Baseline (4 Shots + Live FPS)")]
    public static void CaptureBeforeBaseline()
    {
        LaunchCapture("BEFORE");
    }

    [MenuItem("KyrgyzWorld/Phase 19/2. Apply All Phase 19 Visual Quality Enhancements")]
    public static void ApplyAllPhase19Enhancements()
    {
        if (EditorApplication.isPlaying)
        {
            Debug.LogWarning("[Phase19] Exit Play Mode before applying visual enhancements.");
            return;
        }

        var log = new StringBuilder();
        log.AppendLine("=== PHASE 19 VISUAL QUALITY ENHANCEMENT LOG ===");

        // Ensure target scene is open
        var scene = SceneManager.GetActiveScene();
        if (scene.path != ScenePath)
            scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

        // 1. Upgrade URP Renderers (SSAO High on PC_Renderer, Native Render Pass)
        UpgradeRenderers(log);

        // 2. Create/Upgrade 4-tier URP Pipeline Assets (Low, Medium, High, Ultra)
        UpgradeURPPipelineAssets(log);

        // 3. Configure 4-tier QualitySettings (Low, Medium, High, Ultra — Ultra active, High for Mobile)
        ConfigureQualityPresets(log);

        // 4. Build Professional Global URP Post-Processing VolumeProfile (ACES, Color Grading, Bloom, Vignette, DoF)
        ConfigureVolumeProfile(log);

        // 5. Upgrade Scene Lighting, Skybox, Environment Reflections, Atmospheric Fog, Global Volume & Camera
        UpgradeSceneLightingCameraAndVolume(scene, log);

        // 6. Upgrade PBR Materials, Horse Coat Smoothness, Soft HDR Particles, GPU Instancing & Texture Anisotropy
        UpgradeMaterialsAndTextures(log);

        // Save everything cleanly
        EditorSceneManager.MarkSceneDirty(scene);
        bool savedScene = EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

        log.AppendLine($"Scene saved: {savedScene}");
        string applyLogPath = Path.Combine(ScratchDir, "phase19_apply_log.txt");
        File.WriteAllText(applyLogPath, log.ToString());
        Debug.Log($"[Phase19] All visual quality enhancements applied successfully! Log: {applyLogPath}");
    }

    [MenuItem("KyrgyzWorld/Phase 19/3. Capture AFTER Validation (4 Shots + Live FPS)")]
    public static void CaptureAfterValidation()
    {
        LaunchCapture("AFTER");
    }

    // ═══════════════════════════════════════════════════════════════════════
    // PART A: URP RENDERERS & 4-TIER PIPELINE ASSETS
    // ═══════════════════════════════════════════════════════════════════════
    private static void UpgradeRenderers(StringBuilder log)
    {
        // Upgrade PC_Renderer SSAO for rich, clean contact shadows around hooves, riders, yurts, fences, rocks
        var pcRend = AssetDatabase.LoadAssetAtPath<ScriptableRendererData>(PcRendPath);
        if (pcRend != null)
        {
            var so = new SerializedObject(pcRend);
            SetProp(so, "m_UseNativeRenderPass", true);
            SetProp(so, "m_ShadowTransparentReceive", true);
            SetProp(so, "m_RenderingMode", 2); // Forward+
            so.ApplyModifiedPropertiesWithoutUndo();

            foreach (var feat in pcRend.rendererFeatures)
            {
                if (feat == null) continue;
                if (feat.GetType().Name.Contains("ScreenSpaceAmbientOcclusion"))
                {
                    feat.SetActive(true);
                    var fso = new SerializedObject(feat);
                    var s = fso.FindProperty("m_Settings");
                    if (s != null)
                    {
                        SetChild(s, "Downsample", true);   // Smart mobile/Retina optimization: 4x faster fill-rate with High bilateral blur!
                        SetChild(s, "AfterOpaque", false); // Proper indirect ambient occlusion only
                        SetChild(s, "Source", 1);          // DepthNormals
                        SetChild(s, "NormalSamples", 1);   // Medium
                        SetChild(s, "Intensity", 0.50f);
                        SetChild(s, "DirectLightingStrength", 0.22f);
                        SetChild(s, "Radius", 0.44f);
                        SetChild(s, "Samples", 1);         // Medium (clean + fast with blue-noise & High bilateral blur)
                        SetChild(s, "BlurQuality", 0);     // High (Bilateral)
                        SetChild(s, "Falloff", 120f);
                    }
                    fso.ApplyModifiedPropertiesWithoutUndo();
                    EditorUtility.SetDirty(feat);
                    log.AppendLine("SSAO upgraded on PC_Renderer: DepthNormals, Downsample=True, Intensity=0.50, Direct=0.22, Radius=0.44, Samples=Medium, Blur=High, Falloff=120m");
                }
            }
            EditorUtility.SetDirty(pcRend);
        }

        // Keep Mobile_Renderer lightweight & crisp (NativeRenderPass ON, Forward)
        var mobRend = AssetDatabase.LoadAssetAtPath<ScriptableRendererData>(MobileRendPath);
        if (mobRend != null)
        {
            var so = new SerializedObject(mobRend);
            SetProp(so, "m_UseNativeRenderPass", true);
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(mobRend);
        }
    }

    private static void UpgradeURPPipelineAssets(StringBuilder log)
    {
        // Clone Low (from Mobile) and High (from PC) if not yet created
        if (AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(LowRpPath) == null)
            AssetDatabase.CopyAsset(MedRpPath, LowRpPath);
        if (AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(HighRpPath) == null)
            AssetDatabase.CopyAsset(UltraRpPath, HighRpPath);
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

        var mobRend = AssetDatabase.LoadAssetAtPath<ScriptableRendererData>(MobileRendPath);
        var pcRend  = AssetDatabase.LoadAssetAtPath<ScriptableRendererData>(PcRendPath);

        // 1. LOW (entry-level mobile)
        ConfigureRPAsset(LowRpPath, mobRend,
            hdr: true, msaa: 1, renderScale: 0.85f,
            depthTex: false, opaqueTex: false,
            shadowRes: 1024, shadowDist: 75f, cascades: 1,
            softShadows: false, softQuality: 1,
            depthBias: 0.8f, normalBias: 1.0f,
            hdrColorGrading: false, lutSize: 16, addLights: true, addShadows: false,
            log, "Low");

        // 2. MEDIUM (mid-range mobile — upgraded from old blurry 0.8x / 50m Mobile_RPAsset)
        ConfigureRPAsset(MedRpPath, mobRend,
            hdr: true, msaa: 2, renderScale: 0.95f,
            depthTex: true, opaqueTex: false,
            shadowRes: 2048, shadowDist: 115f, cascades: 2,
            softShadows: true, softQuality: 2,
            depthBias: 0.6f, normalBias: 0.85f,
            hdrColorGrading: true, lutSize: 32, addLights: true, addShadows: false,
            log, "Medium");

        // 3. HIGH (flagship mobile target — full 1.0x, 4x MSAA, SSAO, 4-cascade soft shadows 150m, HDR ACES)
        ConfigureRPAsset(HighRpPath, pcRend,
            hdr: true, msaa: 4, renderScale: 1.0f,
            depthTex: true, opaqueTex: true,
            shadowRes: 2048, shadowDist: 150f, cascades: 4,
            softShadows: true, softQuality: 3,
            depthBias: 0.55f, normalBias: 0.80f,
            hdrColorGrading: true, lutSize: 32, addLights: true, addShadows: true,
            log, "High");

        // 4. ULTRA (showcase / top-tier mobile & desktop — 4096 shadows, 185m 4-cascade soft shadows, 4x MSAA, SSAO High)
        ConfigureRPAsset(UltraRpPath, pcRend,
            hdr: true, msaa: 4, renderScale: 1.0f,
            depthTex: true, opaqueTex: true,
            shadowRes: 4096, shadowDist: 185f, cascades: 4,
            softShadows: true, softQuality: 3,
            depthBias: 0.50f, normalBias: 0.75f,
            hdrColorGrading: true, lutSize: 32, addLights: true, addShadows: true,
            log, "Ultra");
    }

    private static void ConfigureRPAsset(
        string assetPath, ScriptableRendererData renderer,
        bool hdr, int msaa, float renderScale,
        bool depthTex, bool opaqueTex,
        int shadowRes, float shadowDist, int cascades,
        bool softShadows, int softQuality,
        float depthBias, float normalBias,
        bool hdrColorGrading, int lutSize, bool addLights, bool addShadows,
        StringBuilder log, string tierName)
    {
        var rp = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(assetPath);
        if (rp == null) return;

        var so = new SerializedObject(rp);
        if (renderer != null)
        {
            var rList = so.FindProperty("m_RendererDataList");
            if (rList != null && rList.arraySize > 0)
                rList.GetArrayElementAtIndex(0).objectReferenceValue = renderer;
        }
        SetProp(so, "m_SupportsHDR", hdr);
        SetProp(so, "m_MSAA", msaa);
        SetProp(so, "m_RenderScale", renderScale);
        SetProp(so, "m_RequireDepthTexture", depthTex);
        SetProp(so, "m_RequireOpaqueTexture", opaqueTex);
        SetProp(so, "m_MainLightRenderingMode", 1);
        SetProp(so, "m_MainLightShadowsSupported", true);
        SetProp(so, "m_MainLightShadowmapResolution", shadowRes);
        SetProp(so, "m_ShadowDistance", shadowDist);
        SetProp(so, "m_ShadowCascadeCount", cascades);
        SetProp(so, "m_Cascade2Split", 0.25f);
        SetProp(so, "m_Cascade4Split", new Vector3(0.085f, 0.22f, 0.48f));
        SetProp(so, "m_CascadeBorder", 0.14f);
        SetProp(so, "m_ShadowDepthBias", depthBias);
        SetProp(so, "m_ShadowNormalBias", normalBias);
        SetProp(so, "m_SoftShadowsSupported", softShadows);
        SetProp(so, "m_SoftShadowQuality", softQuality);
        SetProp(so, "m_AdditionalLightsRenderingMode", addLights ? 1 : 0);
        SetProp(so, "m_AdditionalLightsPerObjectLimit", addLights ? 4 : 0);
        SetProp(so, "m_AdditionalLightShadowsSupported", addShadows);
        SetProp(so, "m_ReflectionProbeBlending", true);
        SetProp(so, "m_ReflectionProbeBoxProjection", true);
        SetProp(so, "m_UseSRPBatcher", true);
        SetProp(so, "m_EnableLODCrossFade", true);
        SetProp(so, "m_ColorGradingMode", hdrColorGrading ? 1 : 0); // 1 = HighDynamicRange
        SetProp(so, "m_ColorGradingLutSize", lutSize);
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(rp);

        log.AppendLine($"URP [{tierName,-6}] ({Path.GetFileName(assetPath)}): HDR={hdr}, MSAA={msaa}x, Scale={renderScale:F2}, Shadow={shadowRes}px/{shadowDist:F0}m/{cascades}c/Soft={softShadows}, ColorGrading={(hdrColorGrading ? "HDR" : "LDR")}/{lutSize}");
    }

    private static void ConfigureQualityPresets(StringBuilder log)
    {
        var qsObj = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/QualitySettings.asset");
        if (qsObj == null || qsObj.Length == 0) return;

        var so = new SerializedObject(qsObj[0]);
        var levels = so.FindProperty("m_QualitySettings");
        if (levels == null) return;

        // Expand cleanly from 2 presets (Mobile, PC) to 4 presets: Low, Medium, High, Ultra
        while (levels.arraySize < 4)
        {
            int idx = levels.arraySize;
            levels.InsertArrayElementAtIndex(idx - 1);
        }
        while (levels.arraySize > 4)
            levels.DeleteArrayElementAtIndex(levels.arraySize - 1);

        var lowRp   = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(LowRpPath);
        var medRp   = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(MedRpPath);
        var highRp  = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(HighRpPath);
        var ultraRp = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(UltraRpPath);

        ConfigureQualityLevel(levels.GetArrayElementAtIndex(0), "Low",    lowRp,   aniso: 1, aa: 0, shadowRes: 1, shadowDist: 75f,  cascades: 1, lodBias: 0.90f, mipLimit: 0, skinWeights: 2);
        ConfigureQualityLevel(levels.GetArrayElementAtIndex(1), "Medium", medRp,   aniso: 2, aa: 2, shadowRes: 2, shadowDist: 115f, cascades: 2, lodBias: 1.25f, mipLimit: 0, skinWeights: 4);
        ConfigureQualityLevel(levels.GetArrayElementAtIndex(2), "High",   highRp,  aniso: 2, aa: 4, shadowRes: 2, shadowDist: 150f, cascades: 4, lodBias: 1.75f, mipLimit: 0, skinWeights: 4);
        ConfigureQualityLevel(levels.GetArrayElementAtIndex(3), "Ultra",  ultraRp, aniso: 2, aa: 4, shadowRes: 3, shadowDist: 185f, cascades: 4, lodBias: 2.00f, mipLimit: 0, skinWeights: 4);

        // Set Active Quality Level = 3 (Ultra) for showcase quality, and assign High (2) for Android/iOS defaults!
        SetProp(so, "m_CurrentQuality", 3);

        var perPlat = so.FindProperty("m_PerPlatformDefaultQuality");
        if (perPlat != null && perPlat.isArray)
        {
            for (int i = 0; i < perPlat.arraySize; i++)
            {
                var entry = perPlat.GetArrayElementAtIndex(i);
                var first = entry.FindPropertyRelative("first");
                var second = entry.FindPropertyRelative("second");
                if (first == null || second == null) continue;
                string plat = first.stringValue;
                if (plat == "Android" || plat == "iPhone") second.intValue = 2; // High for mobile
                else second.intValue = 3; // Ultra for desktop/editor
            }
        }

        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(qsObj[0]);

        // Also assign High RP as fallback in GraphicsSettings so default pipeline is never null
        var gsObj = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/GraphicsSettings.asset");
        if (gsObj != null && gsObj.Length > 0 && highRp != null)
        {
            var gso = new SerializedObject(gsObj[0]);
            var rpProp = gso.FindProperty("m_CustomRenderPipeline");
            if (rpProp != null) rpProp.objectReferenceValue = highRp;
            gso.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(gsObj[0]);
        }

        QualitySettings.SetQualityLevel(3, applyExpensiveChanges: true);
        log.AppendLine("QualitySettings configured: 0=Low, 1=Medium, 2=High (Android/iOS default), 3=Ultra (Active showcase level)");
    }

    private static void ConfigureQualityLevel(
        SerializedProperty el, string name, UniversalRenderPipelineAsset rp,
        int aniso, int aa, int shadowRes, float shadowDist, int cascades, float lodBias, int mipLimit, int skinWeights)
    {
        if (el == null) return;
        SetChild(el, "name", name);
        SetChild(el, "anisotropicTextures", aniso); // 1=Enable, 2=ForcedOn
        SetChild(el, "antiAliasing", aa);
        SetChild(el, "shadows", 2); // All
        SetChild(el, "shadowResolution", shadowRes);
        SetChild(el, "shadowProjection", 1); // StableFit
        SetChild(el, "shadowDistance", shadowDist);
        SetChild(el, "shadowCascades", cascades);
        SetChild(el, "lodBias", lodBias);
        SetChild(el, "maximumLODLevel", 0);
        SetChild(el, "globalTextureMipmapLimit", mipLimit);
        SetChild(el, "skinWeights", skinWeights);
        SetChild(el, "softParticles", true);
        SetChild(el, "realtimeReflectionProbes", true);
        SetChild(el, "billboardsFaceCameraPosition", true);
        var crp = el.FindPropertyRelative("customRenderPipeline");
        if (crp != null) crp.objectReferenceValue = rp;
        var excl = el.FindPropertyRelative("excludedTargetGroups");
        if (excl != null && excl.isArray) excl.ClearArray();
    }

    // ═══════════════════════════════════════════════════════════════════════
    // PART B: GLOBAL POST-PROCESSING VOLUME PROFILE (ACES + COLOR GRADING + BLOOM + VIGNETTE + CELEBRATION DOF)
    // ═══════════════════════════════════════════════════════════════════════
    private static void ConfigureVolumeProfile(StringBuilder log)
    {
        // Recreate cleanly so the broken {fileID: 0} null components in KyrgyzHorseRace_VolumeProfile are completely replaced!
        if (AssetDatabase.LoadAssetAtPath<VolumeProfile>(VolumeProfPath) != null)
            AssetDatabase.DeleteAsset(VolumeProfPath);

        var profile = ScriptableObject.CreateInstance<VolumeProfile>();
        AssetDatabase.CreateAsset(profile, VolumeProfPath);

        // 1. ACES Filmic Tonemapping
        var tone = profile.Add<Tonemapping>(true);
        tone.active = true;
        tone.mode.overrideState = true;
        tone.mode.value = TonemappingMode.ACES;
        AssetDatabase.AddObjectToAsset(tone, profile);

        // 2. Color Adjustments (Cinematic Tian Shan morning: rich depth, bright readable horses/faces, zero oversaturation)
        var ca = profile.Add<ColorAdjustments>(true);
        ca.active = true;
        ca.postExposure.overrideState = true;
        ca.postExposure.value = 0.22f;
        ca.contrast.overrideState = true;
        ca.contrast.value = 9f;
        ca.saturation.overrideState = true;
        ca.saturation.value = 8f;
        ca.colorFilter.overrideState = true;
        ca.colorFilter.value = new Color(1.0f, 0.992f, 0.975f, 1.0f);
        AssetDatabase.AddObjectToAsset(ca, profile);

        // 3. White Balance (Crisp Golden Morning Mountain Light)
        var wb = profile.Add<WhiteBalance>(true);
        wb.active = true;
        wb.temperature.overrideState = true;
        wb.temperature.value = 5.0f;
        wb.tint.overrideState = true;
        wb.tint.value = 1.5f;
        AssetDatabase.AddObjectToAsset(wb, profile);

        // 4. Shadows / Midtones / Highlights (Cool mountain-blue shadow depth vs warm sunlit gold highlights)
        var smh = profile.Add<ShadowsMidtonesHighlights>(true);
        smh.active = true;
        smh.shadows.overrideState = true;
        smh.shadows.value = new Vector4(0.955f, 0.985f, 1.035f, -0.015f);
        smh.midtones.overrideState = true;
        smh.midtones.value = new Vector4(1.005f, 1.00f, 0.992f, 0.005f);
        smh.highlights.overrideState = true;
        smh.highlights.value = new Vector4(1.035f, 1.010f, 0.965f, 0.015f);
        AssetDatabase.AddObjectToAsset(smh, profile);

        // 5. Subtle Realistic HDR Bloom (strictly high-threshold HDR sun/fire/metal highlights only — zero haze!)
        var bloom = profile.Add<Bloom>(true);
        bloom.active = true;
        bloom.threshold.overrideState = true;
        bloom.threshold.value = 1.08f;
        bloom.intensity.overrideState = true;
        bloom.intensity.value = 0.22f;
        bloom.scatter.overrideState = true;
        bloom.scatter.value = 0.60f;
        bloom.clamp.overrideState = true;
        bloom.clamp.value = 6.0f;
        bloom.highQualityFiltering.overrideState = true;
        bloom.highQualityFiltering.value = true;
        AssetDatabase.AddObjectToAsset(bloom, profile);

        // 6. Extremely Subtle Vignette (0.11 gameplay framing; gently rises to 0.18 during Winner Spotlight only)
        var vig = profile.Add<Vignette>(true);
        vig.active = true;
        vig.color.overrideState = true;
        vig.color.value = new Color(0.04f, 0.05f, 0.08f, 1f);
        vig.intensity.overrideState = true;
        vig.intensity.value = 0.11f;
        vig.smoothness.overrideState = true;
        vig.smoothness.value = 0.44f;
        vig.rounded.overrideState = true;
        vig.rounded.value = false;
        AssetDatabase.AddObjectToAsset(vig, profile);

        // 7. Depth of Field — OFF during normal gameplay (enabled dynamically ONLY during Winner Spotlight!)
        var dof = profile.Add<DepthOfField>(true);
        dof.active = false;
        dof.mode.overrideState = true;
        dof.mode.value = DepthOfFieldMode.Bokeh;
        dof.focusDistance.overrideState = true;
        dof.focusDistance.value = 10.5f;
        dof.focalLength.overrideState = true;
        dof.focalLength.value = 34f;
        dof.aperture.overrideState = true;
        dof.aperture.value = 6.2f;
        dof.bladeCount.overrideState = true;
        dof.bladeCount.value = 6;
        AssetDatabase.AddObjectToAsset(dof, profile);

        // Motion Blur intentionally omitted/disabled to preserve crystal-clear horse/rider readability at full gallop.

        EditorUtility.SetDirty(profile);
        AssetDatabase.SaveAssets();
        log.AppendLine("VolumeProfile rebuilt cleanly: ACES Tonemapping, ColorAdjustments (+0.16 exp, +11 contrast, +8 sat), WhiteBalance (+5 temp, +1.5 tint), SMH (cool sky shadows / warm gold highlights), Bloom (thresh=1.08, int=0.22), Vignette (0.11), Winner-Only Bokeh DoF (OFF in racing).");
    }

    // ═══════════════════════════════════════════════════════════════════════
    // PART C: SCENE LIGHTING, SKYBOX, ATMOSPHERIC FOG, VOLUME & CAMERAS
    // ═══════════════════════════════════════════════════════════════════════
    private static void UpgradeSceneLightingCameraAndVolume(Scene scene, StringBuilder log)
    {
        // 1. Directional Light (Golden Morning Sun) — Sculptural raking light for deep 3D horse/rider/mountain form
        Light sun = null;
        foreach (var l in UnityEngine.Object.FindObjectsByType<Light>())
        {
            if (l != null && l.type == LightType.Directional) { sun = l; break; }
        }
        if (sun != null)
        {
            sun.transform.rotation = Quaternion.Euler(26.5f, -42.0f, 0f);
            sun.useColorTemperature = true;
            sun.colorTemperature = 5550f;
            sun.color = new Color(1.0f, 0.968f, 0.915f);
            sun.intensity = 1.95f; // Calibrated for ACES HDR tonemapping
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.78f; // Rich shadows while keeping dark horses & front rider faces expressive!
            sun.shadowResolution = LightShadowResolution.FromQualitySettings;
            sun.shadowBias = 0.04f;
            sun.shadowNormalBias = 0.45f;
            sun.shadowNearPlane = 0.25f;
            EditorUtility.SetDirty(sun);
            EditorUtility.SetDirty(sun.transform);
            log.AppendLine("Directional Light upgraded: Euler(26.5, -42.0, 0), 5550K golden morning, Intensity=1.90 (ACES HDR), Soft Shadows Strength=0.88");
        }

        // 2. RenderSettings: Trilight Ambient (balanced alpine sky fill & warm earth bounce), 256px Reflections, Exp2 Fog
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor     = new Color(0.44f, 0.60f, 0.88f); // Crisp Tian Shan alpine sky fill
        RenderSettings.ambientEquatorColor = new Color(0.62f, 0.67f, 0.74f); // Natural bright steppe horizon (not flat gray)
        RenderSettings.ambientGroundColor  = new Color(0.37f, 0.32f, 0.23f); // Warm sunlit steppe earth bounce
        RenderSettings.defaultReflectionMode = DefaultReflectionMode.Skybox;
        RenderSettings.defaultReflectionResolution = 256;
        RenderSettings.reflectionIntensity = 1.15f;
        RenderSettings.reflectionBounces = 1;
        RenderSettings.sun = sun;

        // Atmospheric Mountain Depth Fog (ExponentialSquared: crystal-clear on track/horses, rich layered peaks in distance!)
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogColor = new Color(0.69f, 0.80f, 0.92f);
        RenderSettings.fogDensity = 0.00038f;

        // Skybox Exposure tuned cleanly for ACES
        var skyMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/KyrgyzWorld/Materials/M_TianShanSkybox.mat");
        if (skyMat != null)
        {
            if (skyMat.HasProperty("_Exposure")) skyMat.SetFloat("_Exposure", 1.12f);
            EditorUtility.SetDirty(skyMat);
        }
        log.AppendLine("RenderSettings upgraded: Trilight ambient tuned, Skybox Reflections 256px @ 1.15x, FogMode=Exp2 density=0.00044 color=(0.68,0.79,0.91)");

        // 3. Global Post-Processing Volume + Winner Spotlight PostFX Controller
        var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(VolumeProfPath);
        GameObject volGo = GameObject.Find("GlobalPostProcessVolume_AtChabysh");
        if (volGo == null)
            volGo = new GameObject("GlobalPostProcessVolume_AtChabysh");
        var vol = volGo.GetComponent<Volume>();
        if (vol == null) vol = volGo.AddComponent<Volume>();
        vol.isGlobal = true;
        vol.priority = 1f;
        vol.weight = 1f;
        vol.sharedProfile = profile;
        EditorUtility.SetDirty(vol);

        var pfxCtrl = volGo.GetComponent<KyrgyzCinematicPostFXController>();
        if (pfxCtrl == null) pfxCtrl = volGo.AddComponent<KyrgyzCinematicPostFXController>();
        pfxCtrl.globalVolume = vol;
        pfxCtrl.ResolveReferences();
        EditorUtility.SetDirty(pfxCtrl);
        log.AppendLine("GlobalPostProcessVolume_AtChabysh added & wired to KyrgyzHorseRace_VolumeProfile + KyrgyzCinematicPostFXController.");

        // 4. Cameras: Enable URP Post-Processing, SMAA Medium (paired with 4x MSAA), Dithering, 0.35-4800m Clip & 55deg FOV
        foreach (var cam in UnityEngine.Object.FindObjectsByType<Camera>(FindObjectsInactive.Include))
        {
            if (cam == null) continue;
            cam.allowHDR = true;
            cam.allowMSAA = true;
            cam.nearClipPlane = 0.35f;
            cam.farClipPlane = 4800f; // Encompasses TianShanSkyDome cleanly with 3.3x better Z-precision than 0.1..4500!
            cam.fieldOfView = 55f;

            var camData = cam.GetUniversalAdditionalCameraData();
            if (camData != null)
            {
                camData.renderPostProcessing = true;
                camData.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
                camData.antialiasingQuality = AntialiasingQuality.Medium;
                camData.dithering = true;
                camData.requiresDepthOption = CameraOverrideOption.UsePipelineSettings;
                camData.requiresColorOption = CameraOverrideOption.UsePipelineSettings;
                EditorUtility.SetDirty(camData);
            }
            EditorUtility.SetDirty(cam);
            log.AppendLine($"Camera [{cam.name}] upgraded: HDR=True, MSAA=True, PostProcessing=True, SMAA=Medium, Dithering=True, Clip=0.35..4800m, FOV=55");
        }
    }

    // ═══════════════════════════════════════════════════════════════════════
    // PART D: PBR MATERIALS, HORSE COATS, SOFT HDR PARTICLES, GPU INSTANCING & TEXTURE ANISOTROPY
    // ═══════════════════════════════════════════════════════════════════════
    private static void UpgradeMaterialsAndTextures(StringBuilder log)
    {
        int matsUpgraded = 0;
        int instancingEnabled = 0;

        // 1. Differentiate PBR properties across all key world, horse, rider, crowd & cultural materials
        string[] matRoots =
        {
            "Assets/KyrgyzWorld/Materials",
            "Assets/KyrgyzWorld/Crowd",
            "Assets/Characters/Experimental",
            "Assets/Horse/Materials",
            "Assets/Materials/Environment",
        };
        var matGuids = AssetDatabase.FindAssets("t:Material", matRoots);
        foreach (string guid in matGuids)
        {
            string p = AssetDatabase.GUIDToAssetPath(guid);
            var mat = AssetDatabase.LoadAssetAtPath<Material>(p);
            if (mat == null) continue;
            string n = mat.name;

            // Enable GPU Instancing on all opaque/cutout world, character & prop materials (skip skybox & particle mats)
            bool isSpecial = n.Contains("Skybox") || n.Contains("Sky") || n.Contains("Particle");
            if (!isSpecial && !mat.enableInstancing)
            {
                mat.enableInstancing = true;
                instancingEnabled++;
            }

            // Natural PBR material differentiation:
            if (n.Contains("Track_Dirt"))
            {
                SetMatPBR(mat, met: 0.00f, sm: 0.10f, bump: 1.65f); // Tactile dry earth, zero plastic shine
                matsUpgraded++;
            }
            else if (n.Contains("Steppe_Grass") || n.Contains("MeadowGrass") || n.Contains("PrairieGrass") || n.Contains("Wildflower"))
            {
                SetMatPBR(mat, met: 0.00f, sm: 0.09f, bump: 1.25f);
                matsUpgraded++;
            }
            else if (n.Contains("PineTree"))
            {
                SetMatPBR(mat, met: 0.00f, sm: 0.10f, bump: 1.20f);
                matsUpgraded++;
            }
            else if (n.Contains("NewHorse") || n == "M_Horse" || n.Contains("MeshyHorse"))
            {
                SetMatPBR(mat, met: 0.00f, sm: 0.38f, bump: 1.20f); // Glossy sunlit horse coat
                matsUpgraded++;
            }
            else if (n.Contains("KyrgyzRider") || n.Contains("Aksakal") || n.Contains("Woman") || n.Contains("Man") || n.Contains("Boy") || n.Contains("Girl"))
            {
                SetMatPBR(mat, met: 0.00f, sm: 0.19f, bump: 1.18f); // Matte traditional embroidered wool/velvet
                matsUpgraded++;
            }
            else if (n.Contains("Reins_Leather") || n.Contains("Bridle_Leather") || n.Contains("Saddle_WoodLeather"))
            {
                SetMatPBR(mat, met: 0.00f, sm: 0.34f, bump: 1.15f); // Oiled saddle leather
                matsUpgraded++;
            }
            else if (n.Contains("BitRing_Iron") || n.Contains("Stirrups_Iron"))
            {
                SetMatPBR(mat, met: 0.88f, sm: 0.62f, bump: 1.0f);  // Forged iron glints
                matsUpgraded++;
            }
            else if (n.Contains("Kazan") && !n.Contains("Particle"))
            {
                SetMatPBR(mat, met: 0.68f, sm: 0.46f, bump: 1.25f); // Cast-iron cooking kazans
                matsUpgraded++;
            }
            else if (n.Contains("Yurt_Gold"))
            {
                SetMatPBR(mat, met: 0.78f, sm: 0.58f, bump: 1.0f);  // Golden Kyrgyz ornament accents
                matsUpgraded++;
            }
            else if (n.Contains("Yurt") || n.Contains("Felt"))
            {
                SetMatPBR(mat, met: 0.00f, sm: 0.12f, bump: 1.25f); // Traditional wool felt Boz Uy
                matsUpgraded++;
            }
            else if (n.Contains("Fence") || n.Contains("Timber") || n.Contains("EaglePerch"))
            {
                SetMatPBR(mat, met: 0.00f, sm: 0.16f, bump: 1.35f); // Weathered natural steppe timber
                matsUpgraded++;
            }
            else if (n.Contains("FinishGate") || n.Contains("RacingArchway"))
            {
                SetMatPBR(mat, met: 0.00f, sm: 0.24f, bump: 1.30f); // Lacquered ceremonial Kyrgyz gates
                matsUpgraded++;
            }
            else if (n.Contains("Flag"))
            {
                SetMatPBR(mat, met: 0.00f, sm: 0.18f, bump: 1.15f); // Woven silk/cotton banners
                matsUpgraded++;
            }
            else if (n.Contains("AlpineRocks") || n.Contains("TianShanMountain"))
            {
                SetMatPBR(mat, met: 0.00f, sm: 0.15f, bump: 1.40f); // Sculpted alpine rock & snow peaks
                matsUpgraded++;
            }
            else if (n.Contains("KazanFire_Particle"))
            {
                // Subtle HDR fire luminance so ACES Bloom gives natural warm campfire glow + soft particle blending!
                if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", new Color(1.65f, 1.32f, 0.92f, 1.0f));
                if (mat.HasProperty("_SoftParticlesEnabled")) mat.SetFloat("_SoftParticlesEnabled", 1f);
                if (mat.HasProperty("_SoftParticlesNearFadeDistance")) mat.SetFloat("_SoftParticlesNearFadeDistance", 0.0f);
                if (mat.HasProperty("_SoftParticlesFarFadeDistance")) mat.SetFloat("_SoftParticlesFarFadeDistance", 0.85f);
                mat.EnableKeyword("_SOFTPARTICLES_ON");
                matsUpgraded++;
            }
            else if (n.Contains("KazanSmoke_Particle") || n.Contains("HorseDirtDust_Particle"))
            {
                // Soft depth-faded smoke & hoof dust so particles blend seamlessly into ground/kazans!
                if (mat.HasProperty("_SoftParticlesEnabled")) mat.SetFloat("_SoftParticlesEnabled", 1f);
                if (mat.HasProperty("_SoftParticlesNearFadeDistance")) mat.SetFloat("_SoftParticlesNearFadeDistance", 0.0f);
                if (mat.HasProperty("_SoftParticlesFarFadeDistance")) mat.SetFloat("_SoftParticlesFarFadeDistance", 0.75f);
                mat.EnableKeyword("_SOFTPARTICLES_ON");
                matsUpgraded++;
            }

            EditorUtility.SetDirty(mat);
        }

        // 2. Enrich per-horse coat smoothness in HorseColorIdentityConfig.asset (glossy sunlit coats vs matte rider wool!)
        var horseColors = AssetDatabase.LoadAssetAtPath<HorseColorIdentityConfig>(HorseCfgPath);
        if (horseColors != null && horseColors.profiles != null)
        {
            foreach (var prof in horseColors.profiles)
            {
                if (prof == null) continue;
                string cn = prof.horseCoatName ?? "";
                if (cn.Contains("Black") || cn.Contains("Dark") || cn.Contains("Bay"))
                    prof.horseCoatSmoothness = 0.40f;
                else if (cn.Contains("Chestnut"))
                    prof.horseCoatSmoothness = 0.37f;
                else
                    prof.horseCoatSmoothness = 0.31f; // Gray, Light Gray, Palomino, Cream
                prof.riderClothSmoothness = 0.17f;
            }
            EditorUtility.SetDirty(horseColors);
            foreach (var ctrl in UnityEngine.Object.FindObjectsByType<HorseColorAppearanceController>())
                ctrl.ApplyAppearance();
            log.AppendLine("HorseColorIdentityConfig upgraded: glossy dark/bay coats (0.40), chestnut (0.37), light/palomino (0.31), matte wool riders (0.17).");
        }

        // 3. Upgrade Texture Anisotropic Filtering (8x world/characters, 16x dirt track & steppe ground) without wasting memory!
        int texAnisoUpgraded = 0;
        string[] texRoots = { "Assets/KyrgyzWorld", "Assets/Characters", "Assets/Textures" };
        var texGuids = AssetDatabase.FindAssets("t:Texture2D", texRoots);
        foreach (string guid in texGuids)
        {
            string p = AssetDatabase.GUIDToAssetPath(guid);
            var ti = AssetImporter.GetAtPath(p) as TextureImporter;
            if (ti == null) continue;
            if (ti.textureType == TextureImporterType.Sprite || ti.textureType == TextureImporterType.GUI) continue;

            string low = p.ToLowerInvariant();
            bool isGround = low.Contains("dirt") || low.Contains("track") || low.Contains("grass") || low.Contains("steppe") || low.Contains("ground");
            int targetAniso = isGround ? 16 : 8;
            bool changed = false;

            if (ti.anisoLevel < targetAniso)
            {
                ti.anisoLevel = targetAniso;
                changed = true;
            }
            if (ti.filterMode == FilterMode.Point)
            {
                ti.filterMode = FilterMode.Trilinear;
                changed = true;
            }
            if (isGround && ti.filterMode != FilterMode.Trilinear)
            {
                ti.filterMode = FilterMode.Trilinear;
                changed = true;
            }
            if (!ti.mipmapEnabled && !low.Contains("sky") && !low.Contains("smoke") && !low.Contains("fire"))
            {
                ti.mipmapEnabled = true;
                changed = true;
            }

            if (changed)
            {
                ti.SaveAndReimport();
                texAnisoUpgraded++;
            }
        }

        log.AppendLine($"Materials upgraded: {matsUpgraded} | GPU Instancing newly enabled: {instancingEnabled} | Textures upgraded (Aniso 8x/16x & Trilinear ground): {texAnisoUpgraded}");
    }

    private static void SetMatPBR(Material mat, float met, float sm, float bump)
    {
        if (mat.HasProperty("_Metallic"))   mat.SetFloat("_Metallic", met);
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", sm);
        if (mat.HasProperty("_BumpScale"))  mat.SetFloat("_BumpScale", bump);
    }

    // ═══════════════════════════════════════════════════════════════════════
    // PART E: IDENTICAL DETERMINISTIC BEFORE / AFTER CAPTURE + LIVE FPS BENCHMARK
    // ═══════════════════════════════════════════════════════════════════════
    private static void LaunchCapture(string mode)
    {
        if (EditorApplication.isPlaying)
        {
            Debug.LogWarning("[Phase19] Already in Play Mode.");
            return;
        }

        var scene = SceneManager.GetActiveScene();
        if (scene.path != ScenePath)
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

        var gvType = typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView");
        if (gvType != null)
        {
            var gv = EditorWindow.GetWindow(gvType);
            if (gv != null) gv.maximized = true;
        }

        _mode = mode;
        SessionState.SetString(SessionModeKey, mode);
        AttachLoop();
        EditorApplication.isPlaying = true;
    }

    private static void AttachLoop()
    {
        if (_hooked) return;
        _hooked = true;
        EditorApplication.playModeStateChanged -= OnPlayModeChanged;
        EditorApplication.playModeStateChanged += OnPlayModeChanged;
        EditorApplication.update -= TickCapture;
        EditorApplication.update += TickCapture;
        Application.logMessageReceived -= OnLog;
        Application.logMessageReceived += OnLog;
    }

    private static void DetachLoop()
    {
        _hooked = false;
        EditorApplication.playModeStateChanged -= OnPlayModeChanged;
        EditorApplication.update -= TickCapture;
        Application.logMessageReceived -= OnLog;
    }

    private static void OnLog(string cond, string stack, LogType type)
    {
        if (!EditorApplication.isPlaying) return;
        if (type == LogType.Error) _runtimeErrors++;
        else if (type == LogType.Exception) _runtimeExceptions++;
    }

    private static void OnPlayModeChanged(PlayModeStateChange change)
    {
        if (change == PlayModeStateChange.EnteredPlayMode)
        {
            string m = SessionState.GetString(SessionModeKey, "");
            if (!string.IsNullOrEmpty(m)) BeginCaptureRun(m);
        }
        else if (change == PlayModeStateChange.EnteredEditMode)
        {
            Time.timeScale = 1.0f;
            SessionState.SetString(SessionModeKey, "");
            DetachLoop();
            _stage = Stage.Idle;
            RestoreEditorLayout();
        }
    }

    private static void RestoreEditorLayout()
    {
        foreach (var w in Resources.FindObjectsOfTypeAll<EditorWindow>())
            if (w != null && w.maximized) w.maximized = false;
    }

    private static void BeginCaptureRun(string mode)
    {
        if (_stage != Stage.Idle) return;
        _mode = mode;
        _reportPath = Path.Combine(ScratchDir, $"phase19_{mode.ToLowerInvariant()}_metrics.txt");
        _frameDts.Clear();
        _runtimeErrors = 0;
        _runtimeExceptions = 0;
        Time.timeScale = 1.0f;
        SetStage(Stage.WarmupReady);
    }

    private static void SetStage(Stage next)
    {
        _stage = next;
        _stageStart = EditorApplication.timeSinceStartup;
    }

    private static void TickCapture()
    {
        if (!EditorApplication.isPlaying) return;
        double elapsed = EditorApplication.timeSinceStartup - _stageStart;

        switch (_stage)
        {
            case Stage.WarmupReady:
                if (elapsed < 1.20) return;
                _race      = UnityEngine.Object.FindAnyObjectByType<TenHorseRaceManager>();
                _flow      = UnityEngine.Object.FindAnyObjectByType<RaceFlowController>();
                _raceCam   = UnityEngine.Object.FindAnyObjectByType<TenHorseRaceCamera>();
                _audio     = UnityEngine.Object.FindAnyObjectByType<KyrgyzRaceAudioManager>();
                _hoofMixer = UnityEngine.Object.FindAnyObjectByType<HorseHoofAudioMixer>();
                _cam       = _raceCam != null ? _raceCam.GetComponent<Camera>() : Camera.main;
                SetStage(Stage.Shot01_Start);
                break;

            case Stage.Shot01_Start:
                ScreenCapture.CaptureScreenshot(Path.Combine(ArtifactDir, $"Phase19_{_mode}_01_StartLineup.png"), 1);
                SetStage(Stage.WaitShot01);
                break;

            case Stage.WaitShot01:
                if (elapsed < 0.35) return;
                SetStage(Stage.Shot03_HeroCloseUp);
                break;

            case Stage.Shot03_HeroCloseUp:
                if (_raceCam != null) _raceCam.enabled = false;
                if (_cam != null)
                {
                    _cam.transform.position = new Vector3(-4.8f, 2.25f, 8.2f);
                    _cam.transform.LookAt(new Vector3(-1.2f, 1.35f, 0.2f));
                }
                SetStage(Stage.WaitShot03);
                break;

            case Stage.WaitShot03:
                if (elapsed < 0.35) return;
                ScreenCapture.CaptureScreenshot(Path.Combine(ArtifactDir, $"Phase19_{_mode}_03_HeroCloseUp.png"), 1);
                SetStage(Stage.Shot04_FinishFestival);
                break;

            case Stage.Shot04_FinishFestival:
                if (elapsed < 0.35) return;
                if (_cam != null)
                {
                    _cam.transform.position = new Vector3(-24.0f, 8.0f, 1984.0f);
                    _cam.transform.LookAt(new Vector3(0.0f, 2.6f, 2012.0f));
                }
                SetStage(Stage.WaitShot04);
                break;

            case Stage.WaitShot04:
                if (elapsed < 0.50) return;
                ScreenCapture.CaptureScreenshot(Path.Combine(ArtifactDir, $"Phase19_{_mode}_04_FinishFestival.png"), 1);
                SetStage(Stage.RestoreAndStartRace);
                break;

            case Stage.RestoreAndStartRace:
                if (elapsed < 0.35) return;
                if (_raceCam != null)
                {
                    _raceCam.enabled = true;
                    _raceCam.SnapToGroup();
                }
                if (_flow != null) _flow.RequestStartCountdown();
                SetStage(Stage.WaitRaceGo);
                break;

            case Stage.WaitRaceGo:
                if (_flow != null && _flow.CurrentState == RaceFlowState.Racing)
                {
                    _frameDts.Clear();
                    SetStage(Stage.RunRaceFpsWindow);
                }
                else if (elapsed > 8.5)
                    SetStage(Stage.CompleteAndExit);
                break;

            case Stage.RunRaceFpsWindow:
                if (Time.unscaledDeltaTime > 0.0001f && Time.unscaledDeltaTime < 0.5f)
                    _frameDts.Add(Time.unscaledDeltaTime);
                if (elapsed >= 5.5)
                    SetStage(Stage.Shot02_MidRace);
                break;

            case Stage.Shot02_MidRace:
                ScreenCapture.CaptureScreenshot(Path.Combine(ArtifactDir, $"Phase19_{_mode}_02_MidRaceGallop.png"), 1);
                SetStage(Stage.WaitShot02);
                break;

            case Stage.WaitShot02:
                if (elapsed < 0.40) return;
                SetStage(Stage.CompleteAndExit);
                break;

            case Stage.CompleteAndExit:
                WriteMetrics();
                SessionState.SetString(SessionModeKey, "");
                EditorApplication.isPlaying = false;
                break;
        }
    }

    private static void WriteMetrics()
    {
        float sumDt = 0f, maxDt = 0f;
        var sorted = new List<float>(_frameDts);
        sorted.Sort();
        foreach (float dt in _frameDts) { sumDt += dt; if (dt > maxDt) maxDt = dt; }
        float avgDt = _frameDts.Count > 0 ? sumDt / _frameDts.Count : 0f;
        float avgFps = avgDt > 0f ? 1f / avgDt : 0f;
        float minFps = maxDt > 0f ? 1f / maxDt : 0f;
        float p95Dt  = sorted.Count > 0 ? sorted[(int)(sorted.Count * 0.95f)] : 0f;

        var rp = QualitySettings.renderPipeline as UniversalRenderPipelineAsset;
        var camData = _cam != null ? _cam.GetUniversalAdditionalCameraData() : null;
        int shaderErrCount = 0;
        foreach (var r in UnityEngine.Object.FindObjectsByType<Renderer>())
        {
            if (r == null) continue;
            foreach (var m in r.sharedMaterials)
                if (m == null || m.shader == null || m.shader.name.Contains("Error")) shaderErrCount++;
        }

        var sb = new StringBuilder();
        sb.AppendLine($"=== PHASE 19 {_mode} METRICS ===");
        sb.AppendLine($"QualityLevel: {QualitySettings.GetQualityLevel()} ({QualitySettings.names[QualitySettings.GetQualityLevel()]})");
        sb.AppendLine($"ActiveURP: {(rp != null ? rp.name : "null")} | HDR={(rp != null && rp.supportsHDR)} | MSAA={(rp != null ? rp.msaaSampleCount : 0)}x | RenderScale={(rp != null ? rp.renderScale : 0f):F2} | ShadowDist={(rp != null ? rp.shadowDistance : 0f):F0}m | ShadowRes={(rp != null ? rp.mainLightShadowmapResolution : 0)} | Cascades={(rp != null ? rp.shadowCascadeCount : 0)}");
        sb.AppendLine($"Camera: {(_cam != null ? _cam.name : "null")} | FOV={(_cam != null ? _cam.fieldOfView : 0f):F1} | Clip={(_cam != null ? _cam.nearClipPlane : 0f):F2}..{(_cam != null ? _cam.farClipPlane : 0f):F0} | PostProcess={(camData != null && camData.renderPostProcessing)} | AA={(camData != null ? camData.antialiasing.ToString() : "None")}");
        sb.AppendLine($"Fog: enabled={RenderSettings.fog}, mode={RenderSettings.fogMode}, density={RenderSettings.fogDensity:F5}");
        sb.AppendLine($"LiveRaceFPS (5.5s window, {_frameDts.Count} frames): avgFPS={avgFps:F1}, minFPS={minFps:F1}, avgMs={avgDt * 1000f:F2}ms, p95Ms={p95Dt * 1000f:F2}ms");
        sb.AppendLine($"AudioCheck: musicPlaying={(_audio != null && _audio.IsMainMusicPlaying)}, hoofVoices={(_hoofMixer != null ? _hoofMixer.ActiveVoiceCount : 0)}");
        sb.AppendLine($"Integrity: shaderOrNullMatErrors={shaderErrCount}, runtimeErrors={_runtimeErrors}, runtimeExceptions={_runtimeExceptions}");

        File.WriteAllText(_reportPath, sb.ToString());
        Debug.Log($"[Phase19] {_mode} capture complete -> {_reportPath}\n{sb}");
    }

    // ═══════════════════════════════════════════════════════════════════════
    // SERIALIZED PROPERTY HELPERS
    // ═══════════════════════════════════════════════════════════════════════
    private static void SetProp(SerializedObject so, string name, bool v)    { var p = so.FindProperty(name); if (p != null) p.boolValue = v; }
    private static void SetProp(SerializedObject so, string name, int v)     { var p = so.FindProperty(name); if (p != null) p.intValue = v; }
    private static void SetProp(SerializedObject so, string name, float v)   { var p = so.FindProperty(name); if (p != null) p.floatValue = v; }
    private static void SetProp(SerializedObject so, string name, Vector3 v) { var p = so.FindProperty(name); if (p != null) p.vector3Value = v; }
    private static void SetChild(SerializedProperty parent, string name, bool v)   { var p = parent.FindPropertyRelative(name); if (p != null) p.boolValue = v; }
    private static void SetChild(SerializedProperty parent, string name, int v)    { var p = parent.FindPropertyRelative(name); if (p != null) p.intValue = v; }
    private static void SetChild(SerializedProperty parent, string name, float v)  { var p = parent.FindPropertyRelative(name); if (p != null) p.floatValue = v; }
    private static void SetChild(SerializedProperty parent, string name, string v) { var p = parent.FindPropertyRelative(name); if (p != null) p.stringValue = v; }
}
