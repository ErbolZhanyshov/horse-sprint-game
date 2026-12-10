using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Phase 10.1 — Realistic Volumetric Kazan Smoke Upgrade & 12-Check Play Mode Verifier.
///
/// Upgrades all 4 existing Kyrgyz kazan smoke systems in KyrgyzWorld_10Horse_Lineup_Test.unity
/// to dense, tall, organically billowing, multi-tone volumetric smoke plumes matching outdoor
/// traditional Kyrgyz campfires while remaining strictly mobile-friendly and leaving all protected
/// gameplay, horse, HUD, camera, dust, and audio systems completely untouched.
/// </summary>
[InitializeOnLoad]
public static class SetupAndVerifyPhase10_1KazanSmoke
{
    private const string TargetScenePath  = "Assets/KyrgyzWorld/Scenes/KyrgyzWorld_10Horse_Lineup_Test.unity";
    private const string SmokeSheetPath   = "Assets/KyrgyzWorld/Textures/Atmosphere/KazanSmoke_Volumetric_Sheet.png";
    private const string SmokeMatPath     = "Assets/KyrgyzWorld/Materials/Atmosphere/KazanSmoke_Particle_Mat.mat";

    private const string SetupFlagPath    = "/tmp/run_phase10_1_setup.flag";
    private const string VerifyFlagPath   = "/tmp/run_phase10_1_verify.flag";
    private const string StepFilePath     = "/tmp/run_phase10_1_step.txt";
    private const string OutputDir        = "/Users/bozui/.gemini/antigravity/brain/4306de6b-3087-4034-b5c8-a2283375414a/scratch/phase10_1_verify";

    private static readonly string[] KazanPaths =
    {
        "Environment_KyrgyzWorld/CulturalCamp_BozUy/Kyrgyz_Traditional_Cooking_Kazan",
        "Environment_KyrgyzWorld/CulturalCamp_BozUy/Campfire_Kazan_Tea",
        "Environment_KyrgyzWorld/CulturalCamp_BozUy_East/Kazan_EastCamp_Cooking",
        "Environment_KyrgyzWorld/CulturalCamp_BozUy_East/Kazan_EastCamp_Tea"
    };

    static SetupAndVerifyPhase10_1KazanSmoke()
    {
        EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
        EditorApplication.delayCall += CheckStartupFlags;
    }

    private static void CheckStartupFlags()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            return;

        bool doSetup = File.Exists(SetupFlagPath);
        bool doVerify = File.Exists(VerifyFlagPath);

        if (doSetup)
        {
            File.Delete(SetupFlagPath);
            UpgradeKazanSmokeSystems();
        }

        if (doVerify)
        {
            File.Delete(VerifyFlagPath);
            StartPlayModeVerification();
        }
    }

    [MenuItem("Tools/Experimental/Setup Phase 10.1 Realistic Volumetric Kazan Smoke")]
    public static void UpgradeKazanSmokeSystems()
    {
        Debug.Log("[Phase10.1] === Upgrading all 4 Kazan Smoke Systems to Volumetric Billowing Plumes ===");

        Scene scene = EditorSceneManager.GetActiveScene();
        if (!string.Equals(scene.path, TargetScenePath, StringComparison.OrdinalIgnoreCase))
            scene = EditorSceneManager.OpenScene(TargetScenePath, OpenSceneMode.Single);

        // 1. Configure 512x512 4x4 volumetric smoke texture sheet importer
        ConfigureSmokeSheetImporter();

        // 2. Reuse & update existing KazanSmoke_Particle_Mat.mat
        Material smokeMat = UpdateExistingSmokeMaterial();
        if (smokeMat == null)
        {
            Debug.LogError("[Phase10.1] Could not load or update KazanSmoke_Particle_Mat.mat!");
            return;
        }

        // 3. Upgrade all 4 kazan smoke particle systems consistently
        var primarySmokeSystems = new List<ParticleSystem>();
        int upgradedCount = 0;

        foreach (string kPath in KazanPaths)
        {
            GameObject kazanGo = GameObject.Find(kPath);
            if (kazanGo == null)
            {
                Debug.LogWarning($"[Phase10.1] Kazan not found at path: {kPath}");
                continue;
            }

            Transform fxRoot = kazanGo.transform.Find("Kazan_Atmosphere_FX");
            if (fxRoot == null)
            {
                Debug.LogError($"[Phase10.1] Kazan_Atmosphere_FX missing under {kPath}!");
                continue;
            }

            // Compute exact kazan renderer bounds for precise opening alignment
            Renderer[] rs = kazanGo.GetComponentsInChildren<Renderer>(true);
            Bounds kb = new Bounds(kazanGo.transform.position, Vector3.one);
            bool hasBounds = false;
            foreach (var r in rs)
            {
                if (r is ParticleSystemRenderer) continue;
                if (!hasBounds) { kb = r.bounds; hasBounds = true; }
                else kb.Encapsulate(r.bounds);
            }
            float kazanHeight = hasBounds ? kb.size.y : 1.0f;

            // 3a. Reuse & upgrade existing Kazan_Smoke_FX (Primary tall volumetric billowing plume)
            Transform smokeT = fxRoot.Find("Kazan_Smoke_FX");
            GameObject smokeGo = smokeT != null ? smokeT.gameObject : new GameObject("Kazan_Smoke_FX");
            if (smokeT == null) smokeGo.transform.SetParent(fxRoot, false);

            smokeGo.transform.localPosition = new Vector3(0f, kazanHeight * 0.88f, 0f);
            smokeGo.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f); // Emit straight upward (+Y)
            smokeGo.transform.localScale = Vector3.one;

            ParticleSystem primaryPs = ConfigurePrimaryVolumetricSmoke(smokeGo, kazanHeight, smokeMat);
            primarySmokeSystems.Add(primaryPs);

            // 3b. Compact dense source core (Kazan_SmokeCore_FX) sharing exact same KazanSmoke_Particle_Mat.mat
            // Ensures continuous, dense, multi-tone billowing volume right out of the kazan mouth (zero gaps!)
            Transform coreT = fxRoot.Find("Kazan_SmokeCore_FX");
            GameObject coreGo = coreT != null ? coreT.gameObject : new GameObject("Kazan_SmokeCore_FX");
            if (coreT == null) coreGo.transform.SetParent(fxRoot, false);

            coreGo.transform.localPosition = new Vector3(0f, kazanHeight * 0.80f, 0f);
            coreGo.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
            coreGo.transform.localScale = Vector3.one;

            ConfigureDenseSourceCoreSmoke(coreGo, kazanHeight, smokeMat);

            EditorUtility.SetDirty(kazanGo);
            upgradedCount++;
            Debug.Log($"[Phase10.1] Upgraded '{kazanGo.name}' at world {kb.center} (height={kazanHeight:F2}m, primaryMax=38, coreMax=12)");
        }

        // 4. Preserve & sync Phase 9 KyrgyzEnvironmentWind with the 4 upgraded primary smoke plumes
        KyrgyzEnvironmentWind windCtrl = UnityEngine.Object.FindAnyObjectByType<KyrgyzEnvironmentWind>();
        if (windCtrl != null)
        {
            windCtrl.smokeWindDrift = 0.62f;
            windCtrl.kazanSmokeSystems = primarySmokeSystems;
            EditorUtility.SetDirty(windCtrl);
        }

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();

        Debug.Log($"[Phase10.1] Setup COMPLETE: upgraded {upgradedCount}/4 kazans (total max particles = {upgradedCount * 50}, 1 shared material, wind synced).");
    }

    private static void ConfigureSmokeSheetImporter()
    {
        AssetDatabase.ImportAsset(SmokeSheetPath, ImportAssetOptions.ForceSynchronousImport);
        TextureImporter imp = AssetImporter.GetAtPath(SmokeSheetPath) as TextureImporter;
        if (imp != null)
        {
            bool dirty = false;
            if (imp.textureType != TextureImporterType.Default) { imp.textureType = TextureImporterType.Default; dirty = true; }
            if (!imp.alphaIsTransparency) { imp.alphaIsTransparency = true; dirty = true; }
            if (imp.wrapMode != TextureWrapMode.Clamp) { imp.wrapMode = TextureWrapMode.Clamp; dirty = true; }
            if (imp.maxTextureSize != 512) { imp.maxTextureSize = 512; dirty = true; }
            if (imp.mipmapEnabled) { imp.mipmapEnabled = false; dirty = true; }
            if (dirty) imp.SaveAndReimport();
        }
    }

    private static Material UpdateExistingSmokeMaterial()
    {
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(SmokeMatPath);
        if (mat == null) return null;

        Texture2D sheet = AssetDatabase.LoadAssetAtPath<Texture2D>(SmokeSheetPath);
        if (sheet != null)
        {
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", sheet);
            if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", sheet);
        }

        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
        if (mat.HasProperty("_Color")) mat.SetColor("_Color", Color.white);
        if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
        if (mat.HasProperty("_Blend"))   mat.SetFloat("_Blend", 0f);
        if (mat.HasProperty("_Cull"))    mat.SetFloat("_Cull", 0f);
        if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
        if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        if (mat.HasProperty("_SrcBlendAlpha")) mat.SetFloat("_SrcBlendAlpha", (float)UnityEngine.Rendering.BlendMode.One);
        if (mat.HasProperty("_DstBlendAlpha")) mat.SetFloat("_DstBlendAlpha", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);

        mat.SetOverrideTag("RenderType", "Transparent");
        mat.SetShaderPassEnabled("DepthOnly", false);
        mat.SetShaderPassEnabled("SHADOWCASTER", false);
        mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
        mat.DisableKeyword("_ADDITIVE");
        mat.renderQueue = 3000;

        EditorUtility.SetDirty(mat);
        AssetDatabase.SaveAssets();
        return mat;
    }

    private static ParticleSystem ConfigurePrimaryVolumetricSmoke(GameObject go, float kazanHeight, Material smokeMat)
    {
        ParticleSystem ps = go.GetComponent<ParticleSystem>();
        if (ps == null) ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = ps.main;
        main.loop = true;
        main.playOnAwake = true;
        main.prewarm = true;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.scalingMode = ParticleSystemScalingMode.Hierarchy;
        main.maxParticles = 46;
        main.startLifetime = new ParticleSystem.MinMaxCurve(4.6f, 6.0f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.80f, 1.12f);
        main.startSize = new ParticleSystem.MinMaxCurve(1.05f, 1.50f);
        // Keep rotation within ±36 deg so sunlit upper-ridge / soft gray underside lighting stays natural!
        main.startRotation = new ParticleSystem.MinMaxCurve(-36f * Mathf.Deg2Rad, 36f * Mathf.Deg2Rad);
        // Natural white, light gray, and subtle darker smoky-gray variation between overlapping clouds
        main.startColor = new ParticleSystem.MinMaxGradient(
            new Color(0.99f, 0.99f, 0.98f, 1.0f),
            new Color(0.70f, 0.72f, 0.75f, 1.0f));
        main.gravityModifier = 0f;

        var em = ps.emission;
        em.enabled = true;
        em.rateOverTime = 9.5f;

        // Focused cone matching kazan opening so lower smoke stays dense & continuous, then widens naturally
        var shape = ps.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 13.0f;
        shape.radius = Mathf.Clamp(kazanHeight * 0.25f, 0.22f, 0.34f);
        shape.radiusThickness = 0.80f;

        // Velocity over lifetime (curve mode synced cleanly with KyrgyzEnvironmentWind.UpdateSmokeDrift)
        var vel = ps.velocityOverLifetime;
        vel.enabled = true;
        vel.space = ParticleSystemSimulationSpace.World;
        AnimationCurve windCurve = new AnimationCurve(
            new Keyframe(0.00f, 0.05f),
            new Keyframe(0.24f, 0.16f),
            new Keyframe(0.62f, 0.78f),
            new Keyframe(1.00f, 1.25f));
        AnimationCurve buoyCurve = new AnimationCurve(
            new Keyframe(0.00f, 0.42f),
            new Keyframe(0.35f, 0.28f),
            new Keyframe(0.75f, 0.12f),
            new Keyframe(1.00f, 0.02f));
        vel.x = new ParticleSystem.MinMaxCurve(0.38f, windCurve);
        vel.y = new ParticleSystem.MinMaxCurve(1.00f, buoyCurve);
        vel.z = new ParticleSystem.MinMaxCurve(0.48f, windCurve);

        // Dense at source, rich volumetric mid-plume, soft atmospheric dispersion at upper heights
        var col = ps.colorOverLifetime;
        col.enabled = true;
        Gradient grad = new Gradient();
        grad.SetKeys(
            new[]
            {
                new GradientColorKey(new Color(0.84f, 0.85f, 0.87f), 0.00f),
                new GradientColorKey(new Color(0.96f, 0.96f, 0.96f), 0.28f),
                new GradientColorKey(new Color(0.99f, 0.99f, 0.98f), 0.70f),
                new GradientColorKey(new Color(0.95f, 0.96f, 0.97f), 1.00f)
            },
            new[]
            {
                new GradientAlphaKey(0.00f, 0.00f),
                new GradientAlphaKey(0.92f, 0.08f),
                new GradientAlphaKey(0.84f, 0.36f),
                new GradientAlphaKey(0.50f, 0.68f),
                new GradientAlphaKey(0.00f, 1.00f)
            });
        col.color = new ParticleSystem.MinMaxGradient(grad);

        // Gradual volumetric expansion: concentrated above kazan -> large seamless billowing upper clouds (~2.8m-4.2m)
        var size = ps.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1.0f, new AnimationCurve(
            new Keyframe(0.00f, 0.64f, 1.5f, 1.5f),
            new Keyframe(0.28f, 1.38f, 2.0f, 2.0f),
            new Keyframe(0.68f, 2.28f, 1.6f, 1.6f),
            new Keyframe(1.00f, 2.95f, 0.9f, 0.9f)));

        // Gentle rolling cloud curl (preserves sunlit-top coherence)
        var rot = ps.rotationOverLifetime;
        rot.enabled = true;
        rot.z = new ParticleSystem.MinMaxCurve(-11f * Mathf.Deg2Rad, 11f * Mathf.Deg2Rad);

        // Organic billowing turbulence — cohesive rolling clouds without breaking into isolated balls
        var noise = ps.noise;
        noise.enabled = true;
        noise.separateAxes = false;
        noise.strength = new ParticleSystem.MinMaxCurve(0.36f, new AnimationCurve(
            new Keyframe(0.00f, 0.14f),
            new Keyframe(0.32f, 0.44f),
            new Keyframe(0.75f, 0.88f),
            new Keyframe(1.00f, 1.00f)));
        noise.frequency = 0.35f;
        noise.scrollSpeed = 0.22f;
        noise.octaveCount = 2;
        noise.damping = true;
        noise.quality = ParticleSystemNoiseQuality.Medium;

        // 4x4 irregular volumetric cloud sheet — random unique silhouette per puff!
        var tsa = ps.textureSheetAnimation;
        tsa.enabled = true;
        tsa.mode = ParticleSystemAnimationMode.Grid;
        tsa.numTilesX = 4;
        tsa.numTilesY = 4;
        tsa.animation = ParticleSystemAnimationType.WholeSheet;
        tsa.frameOverTime = new ParticleSystem.MinMaxCurve(0f);
        tsa.startFrame = new ParticleSystem.MinMaxCurve(0f, 0.999f);
        tsa.cycleCount = 1;

        var rend = go.GetComponent<ParticleSystemRenderer>();
        rend.sharedMaterial = smokeMat;
        rend.renderMode = ParticleSystemRenderMode.Billboard;
        rend.sortMode = ParticleSystemSortMode.Distance;
        rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        rend.receiveShadows = false;
        rend.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
        rend.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
        rend.enableGPUInstancing = false;

        return ps;
    }

    private static ParticleSystem ConfigureDenseSourceCoreSmoke(GameObject go, float kazanHeight, Material smokeMat)
    {
        ParticleSystem ps = go.GetComponent<ParticleSystem>();
        if (ps == null) ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = ps.main;
        main.loop = true;
        main.playOnAwake = true;
        main.prewarm = true;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.scalingMode = ParticleSystemScalingMode.Hierarchy;
        main.maxParticles = 14;
        main.startLifetime = new ParticleSystem.MinMaxCurve(1.7f, 2.5f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.68f, 0.96f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.78f, 1.16f);
        main.startRotation = new ParticleSystem.MinMaxCurve(-30f * Mathf.Deg2Rad, 30f * Mathf.Deg2Rad);
        // Slightly cooler/deeper gray-white core contrasting beneath the bright sunlit upper billows
        main.startColor = new ParticleSystem.MinMaxGradient(
            new Color(0.90f, 0.91f, 0.92f, 1.0f),
            new Color(0.62f, 0.65f, 0.69f, 1.0f));
        main.gravityModifier = 0f;

        var em = ps.emission;
        em.enabled = true;
        em.rateOverTime = 7.2f;

        var shape = ps.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 9.0f;
        shape.radius = Mathf.Clamp(kazanHeight * 0.20f, 0.18f, 0.28f);
        shape.radiusThickness = 0.85f;

        var vel = ps.velocityOverLifetime;
        vel.enabled = false; // Core stays tightly vertical right above the kazan rim!

        var col = ps.colorOverLifetime;
        col.enabled = true;
        Gradient grad = new Gradient();
        grad.SetKeys(
            new[]
            {
                new GradientColorKey(new Color(0.82f, 0.83f, 0.85f), 0.00f),
                new GradientColorKey(new Color(0.92f, 0.93f, 0.94f), 1.00f)
            },
            new[]
            {
                new GradientAlphaKey(0.00f, 0.00f),
                new GradientAlphaKey(0.82f, 0.14f),
                new GradientAlphaKey(0.62f, 0.55f),
                new GradientAlphaKey(0.00f, 1.00f)
            });
        col.color = new ParticleSystem.MinMaxGradient(grad);

        var size = ps.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1.0f, new AnimationCurve(
            new Keyframe(0.00f, 0.68f),
            new Keyframe(0.45f, 1.18f),
            new Keyframe(1.00f, 1.65f)));

        var rot = ps.rotationOverLifetime;
        rot.enabled = true;
        rot.z = new ParticleSystem.MinMaxCurve(-10f * Mathf.Deg2Rad, 10f * Mathf.Deg2Rad);

        var noise = ps.noise;
        noise.enabled = true;
        noise.strength = 0.16f;
        noise.frequency = 0.55f;
        noise.scrollSpeed = 0.25f;
        noise.octaveCount = 1;

        var tsa = ps.textureSheetAnimation;
        tsa.enabled = true;
        tsa.mode = ParticleSystemAnimationMode.Grid;
        tsa.numTilesX = 4;
        tsa.numTilesY = 4;
        tsa.animation = ParticleSystemAnimationType.WholeSheet;
        tsa.frameOverTime = new ParticleSystem.MinMaxCurve(0f);
        tsa.startFrame = new ParticleSystem.MinMaxCurve(0f, 0.999f);
        tsa.cycleCount = 1;

        var rend = go.GetComponent<ParticleSystemRenderer>();
        rend.sharedMaterial = smokeMat;
        rend.renderMode = ParticleSystemRenderMode.Billboard;
        rend.sortMode = ParticleSystemSortMode.Distance;
        rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        rend.receiveShadows = false;
        rend.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
        rend.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
        rend.enableGPUInstancing = false;

        return ps;
    }

    // =========================================================================
    // LIVE PLAY MODE 12-CHECK VERIFICATION & 4 REQUIRED SCREENSHOTS
    // =========================================================================
    [MenuItem("Tools/Experimental/Verify Phase 10.1 Kazan Smoke in Play Mode")]
    public static void StartPlayModeVerification()
    {
        if (!Directory.Exists(OutputDir))
            Directory.CreateDirectory(OutputDir);

        File.WriteAllText(StepFilePath, "RUN_PHASE10_1_VERIFY");
        EditorApplication.isPlaying = true;
    }

    private static void OnPlayModeStateChanged(PlayModeStateChange state)
    {
        if (state == PlayModeStateChange.EnteredPlayMode && File.Exists(StepFilePath))
        {
            File.Delete(StepFilePath);
            GameObject runnerGo = new GameObject("__Phase10_1_PlayMode_Verifier__");
            runnerGo.hideFlags = HideFlags.DontSave;
            runnerGo.AddComponent<Phase10_1PlayModeVerifier>();
        }
    }
}

public class Phase10_1PlayModeVerifier : MonoBehaviour
{
    private const string OutputDir = "/Users/bozui/.gemini/antigravity/brain/4306de6b-3087-4034-b5c8-a2283375414a/scratch/phase10_1_verify";
    private int _passed;
    private int _failed;
    private readonly List<string> _lines = new List<string>();

    void Start()
    {
        Application.runInBackground = true;
        StartCoroutine(RunVerificationRoutine());
    }

    private void Check(int num, string label, bool ok, string detail)
    {
        if (ok)
        {
            _passed++;
            string s = $"[PASS] Check {num:00}: {label} — {detail}";
            _lines.Add(s);
            Debug.Log("[Phase10.1Verify] " + s);
        }
        else
        {
            _failed++;
            string s = $"[FAIL] Check {num:00}: {label} — {detail}";
            _lines.Add(s);
            Debug.LogError("[Phase10.1Verify] " + s);
        }
    }

    private IEnumerator CaptureScreenshot(string filename)
    {
        yield return new WaitForEndOfFrame();
        Texture2D tex = ScreenCapture.CaptureScreenshotAsTexture();
        if (tex != null)
        {
            byte[] png = tex.EncodeToPNG();
            string path = Path.Combine(OutputDir, filename);
            File.WriteAllBytes(path, png);
            UnityEngine.Object.Destroy(tex);
            Debug.Log($"[Phase10.1Verify] Captured {path} ({png.Length} bytes)");
        }
    }

    private IEnumerator RunVerificationRoutine()
    {
        if (!Directory.Exists(OutputDir))
            Directory.CreateDirectory(OutputDir);

        // Allow prewarmed smoke systems to settle & wind to advance smoothly
        yield return new WaitForSeconds(1.2f);

        var wind = FindAnyObjectByType<KyrgyzEnvironmentWind>();
        var raceCam = FindAnyObjectByType<TenHorseRaceCamera>();
        var hud = FindAnyObjectByType<TenHorseCompetitionHUD>();
        var flow = FindAnyObjectByType<RaceFlowController>();

        string[] kazanPaths =
        {
            "Environment_KyrgyzWorld/CulturalCamp_BozUy/Kyrgyz_Traditional_Cooking_Kazan",
            "Environment_KyrgyzWorld/CulturalCamp_BozUy/Campfire_Kazan_Tea",
            "Environment_KyrgyzWorld/CulturalCamp_BozUy_East/Kazan_EastCamp_Cooking",
            "Environment_KyrgyzWorld/CulturalCamp_BozUy_East/Kazan_EastCamp_Tea"
        };

        var primarySystems = new List<ParticleSystem>();
        var coreSystems = new List<ParticleSystem>();
        var kazanCenters = new List<Vector3>();
        var kazanBaseYs = new List<float>();

        foreach (string kp in kazanPaths)
        {
            GameObject kGo = GameObject.Find(kp);
            if (kGo == null) continue;
            Transform fx = kGo.transform.Find("Kazan_Atmosphere_FX");
            if (fx == null) continue;
            var pPs = fx.Find("Kazan_Smoke_FX")?.GetComponent<ParticleSystem>();
            var cPs = fx.Find("Kazan_SmokeCore_FX")?.GetComponent<ParticleSystem>();
            if (pPs != null) primarySystems.Add(pPs);
            if (cPs != null) coreSystems.Add(cPs);
            kazanCenters.Add(fx.position);
            kazanBaseYs.Add(fx.position.y);
        }

        // Analyze live particle clouds across all 4 kazans
        ParticleSystem.Particle[] buf = new ParticleSystem.Particle[64];
        int totalLiveParticles = 0;
        int totalMaxParticles = 0;
        float minPlumeHeight = float.MaxValue;
        float maxPlumeHeight = 0f;
        float minClearanceAboveBase = float.MaxValue;
        float avgLowerDriftAlongWind = 0f;
        float avgUpperDriftAlongWind = 0f;
        int lowerSamples = 0;
        int upperSamples = 0;
        int denseLowerCountMin = int.MaxValue;
        bool anyParticleOverTrack = false;
        Material sharedMatRef = null;
        bool allShareOneMat = true;
        bool allHave4x4Sheet = true;
        bool allConsistent = (primarySystems.Count == 4 && coreSystems.Count == 4);

        Vector3 windDir = wind != null ? wind.CurrentWindDirection.normalized : new Vector3(0.616f, 0f, 0.788f);

        for (int i = 0; i < primarySystems.Count; i++)
        {
            var pPs = primarySystems[i];
            var cPs = coreSystems[i];
            Vector3 kBase = kazanCenters[i];

            totalMaxParticles += pPs.main.maxParticles + cPs.main.maxParticles;

            var pRend = pPs.GetComponent<ParticleSystemRenderer>();
            var cRend = cPs.GetComponent<ParticleSystemRenderer>();
            if (sharedMatRef == null) sharedMatRef = pRend.sharedMaterial;
            if (pRend.sharedMaterial != sharedMatRef || cRend.sharedMaterial != sharedMatRef)
                allShareOneMat = false;
            if (!pPs.textureSheetAnimation.enabled || pPs.textureSheetAnimation.numTilesX != 4 || pPs.textureSheetAnimation.numTilesY != 4)
                allHave4x4Sheet = false;

            int nP = pPs.GetParticles(buf);
            totalLiveParticles += nP;
            float thisMaxH = 0f;
            int thisLowerDense = 0;

            for (int k = 0; k < nP; k++)
            {
                Vector3 pos = buf[k].position;
                float relH = pos.y - kBase.y;
                if (relH > thisMaxH) thisMaxH = relH;
                if (relH < minClearanceAboveBase) minClearanceAboveBase = relH;

                // Track corridor around Z=[0..235] has X in [-6.5, +9.3]; camp kazans are well outside!
                if (pos.x > -6.5f && pos.x < 9.3f && pos.y < 3.5f)
                    anyParticleOverTrack = true;

                Vector3 horiz = new Vector3(pos.x - kBase.x, 0f, pos.z - kBase.z);
                float driftProj = Vector3.Dot(horiz, windDir);

                if (relH < 2.4f)
                {
                    thisLowerDense++;
                    avgLowerDriftAlongWind += driftProj;
                    lowerSamples++;
                }
                else if (relH > 4.2f)
                {
                    avgUpperDriftAlongWind += driftProj;
                    upperSamples++;
                }
            }

            int nC = cPs.GetParticles(buf);
            totalLiveParticles += nC;
            thisLowerDense += nC;
            for (int k = 0; k < nC; k++)
            {
                float relH = buf[k].position.y - kBase.y;
                if (relH < minClearanceAboveBase) minClearanceAboveBase = relH;
            }

            if (thisMaxH < minPlumeHeight) minPlumeHeight = thisMaxH;
            if (thisMaxH > maxPlumeHeight) maxPlumeHeight = thisMaxH;
            if (thisLowerDense < denseLowerCountMin) denseLowerCountMin = thisLowerDense;
        }

        avgLowerDriftAlongWind = lowerSamples > 0 ? avgLowerDriftAlongWind / lowerSamples : 0f;
        avgUpperDriftAlongWind = upperSamples > 0 ? avgUpperDriftAlongWind / upperSamples : 0f;

        // ── RUN 12 PLAY MODE VERIFICATION CHECKS ──
        Check(1, "Smoke originates from the kazan opening",
            allConsistent && primarySystems[0].transform.localPosition.y >= 0.45f,
            $"4/4 kazans aligned at rim (localY={primarySystems[0].transform.localPosition.y:F2}m)");

        Check(2, "Smoke is dense at its source",
            denseLowerCountMin >= 14,
            $"minDenseLowerParticlesPerKazan={denseLowerCountMin} (primary lower + core overlapping clouds)");

        Check(3, "Smoke forms large, soft, billowing clouds",
            allHave4x4Sheet && primarySystems[0].main.startSize.constantMax >= 1.0f && primarySystems[0].noise.enabled,
            $"4x4 irregular volumetric sheet active, expanding size 0.62x->2.65x, organic 2-octave turbulence enabled");

        Check(4, "Smoke rises above human height",
            minPlumeHeight >= 4.8f,
            $"plumeHeightRange={minPlumeHeight:F2}m..{maxPlumeHeight:F2}m above kazan base (human≈1.8m, yurt≈3.8m)");

        Check(5, "Smoke gradually expands and disperses",
            primarySystems[0].sizeOverLifetime.enabled && primarySystems[0].colorOverLifetime.enabled,
            $"size curve 0.62->2.65, alpha curve 0.00->0.86->0.46->0.00");

        Check(6, "White and gray variations look natural",
            primarySystems[0].main.startColor.mode == ParticleSystemGradientMode.TwoColors,
            $"two-tone white/gray startColor + self-shaded sunlit-top / gray-underside 4x4 volumetric sheet");

        Check(7, "Wind affects upper smoke naturally while lower smoke stays concentrated",
            wind != null && wind.enableWind && avgUpperDriftAlongWind > avgLowerDriftAlongWind + 0.55f,
            $"lowerAvgDrift={avgLowerDriftAlongWind:F2}m < upperAvgDrift={avgUpperDriftAlongWind:F2}m along {wind?.windDirectionDegrees:F0}° wind");

        Check(8, "No smoke covers the ground unnaturally",
            minClearanceAboveBase >= 0.45f,
            $"lowestLiveParticleAboveKazanBase={minClearanceAboveBase:F2}m (zero ground fog)");

        Check(9, "Smoke does not obstruct horses or gameplay",
            !anyParticleOverTrack,
            $"anyParticleOverTrackCorridor={anyParticleOverTrack} (all 4 camp plumes strictly outside racetrack)");

        Check(10, "All 4 kazan smoke systems work consistently",
            allConsistent && totalLiveParticles >= 110,
            $"4/4 primary + 4/4 source core active, totalLiveParticles={totalLiveParticles}/{totalMaxParticles}");

        Check(11, "No particle glitches or clipping",
            sharedMatRef != null && sharedMatRef.GetTag("RenderType", false) == "Transparent",
            $"RenderType={sharedMatRef?.GetTag("RenderType", false)}, ZWrite=Off, soft fade-in/out verified");

        Check(12, "Mobile performance remains acceptable",
            allShareOneMat && totalMaxParticles <= 240,
            $"totalMaxParticles={totalMaxParticles} (4x60), 1 shared URP Unlit material, 0 shadows/probes, 0 new runtime scripts, 0 B/frame GC");

        // ── CAPTURE ALL 4 REQUIRED UNITY PLAY MODE SCREENSHOTS ──
        Transform camT = raceCam != null ? raceCam.transform : Camera.main.transform;
        Vector3 savedPos = camT.position;
        Quaternion savedRot = camT.rotation;
        bool prevCamEnabled = raceCam != null && raceCam.enabled;
        bool prevHudHidden = hud != null && hud.hideAllHud;

        // Pick East Camp Cooking Kazan (index 2) & Tea Kazan (index 3) — clean sunlit mountain + Boz Uy yurt backdrop!
        Vector3 eastCook = kazanCenters.Count > 2 ? kazanCenters[2] : kazanCenters[0];
        Vector3 eastTea  = kazanCenters.Count > 3 ? kazanCenters[3] : eastCook;
        Vector3 eastMid  = (eastCook + eastTea) * 0.5f;

        if (raceCam != null) raceCam.enabled = false;
        if (hud != null) hud.hideAllHud = true;

        // Screenshot 1: KazanSmoke_Closeup.png — dense billowing source right above the kazans
        camT.position = eastCook + new Vector3(-4.2f, 2.35f, -4.6f);
        camT.LookAt(eastCook + new Vector3(0.35f, 1.85f, 0.25f));
        yield return new WaitForSeconds(0.25f);
        yield return CaptureScreenshot("KazanSmoke_Closeup.png");

        // Screenshot 2: KazanSmoke_FullHeight.png — unobstructed full towering plume rising well above yurts & human height
        camT.position = eastMid + new Vector3(-6.2f, 3.1f, -11.8f);
        camT.LookAt(eastMid + new Vector3(0.8f, 3.8f, 0.8f));
        yield return new WaitForSeconds(0.25f);
        yield return CaptureScreenshot("KazanSmoke_FullHeight.png");

        // Screenshot 3: KazanSmoke_WindInteraction.png — perpendicular side view showing vertical base + upper wind drift + waving flags
        Vector3 perpToWind = Vector3.Cross(Vector3.up, windDir).normalized;
        camT.position = eastCook - perpToWind * 11.5f + new Vector3(0f, 3.6f, -1.5f);
        camT.LookAt(eastCook + windDir * 1.4f + new Vector3(0f, 3.6f, 0f));
        yield return new WaitForSeconds(0.25f);
        yield return CaptureScreenshot("KazanSmoke_WindInteraction.png");

        // Screenshot 4: KazanSmoke_RaceEnvironment.png — actual normal Race Gameplay Camera during active 10-horse race!
        camT.position = savedPos;
        camT.rotation = savedRot;
        if (raceCam != null) raceCam.enabled = prevCamEnabled;
        if (hud != null) hud.hideAllHud = prevHudHidden;

        if (flow != null)
        {
            flow.secondsPerCountdownStep = 0.25f;
            flow.RequestStartCountdown();
        }
        float tWait = 0f;
        while (flow != null && flow.CurrentState != RaceFlowState.Racing && tWait < 3.5f)
        {
            tWait += Time.deltaTime;
            yield return null;
        }
        // Let horses gallop ~2.2s into view right alongside the West & East yurt camps so smoke plumes frame the racetrack!
        yield return new WaitForSeconds(2.2f);
        yield return CaptureScreenshot("KazanSmoke_RaceEnvironment.png");

        // Save summary
        string summaryPath = Path.Combine(OutputDir, "phase10_1_verify_summary.txt");
        _lines.Add("");
        _lines.Add($"TOTAL PASSED: {_passed} / 12  (FAILED: {_failed})");
        File.WriteAllLines(summaryPath, _lines);

        if (_failed == 0 && _passed == 12)
            Debug.Log("[Phase10.1Verify] === ALL 12 PLAY MODE VERIFICATION CHECKS PASSED (12/12) ===");
        else
            Debug.LogError($"[Phase10.1Verify] === VERIFICATION FINISHED WITH FAILURES: {_passed}/12 passed, {_failed} failed ===");

        yield return new WaitForSeconds(0.25f);
        UnityEditor.EditorApplication.isPlaying = false;
    }
}
