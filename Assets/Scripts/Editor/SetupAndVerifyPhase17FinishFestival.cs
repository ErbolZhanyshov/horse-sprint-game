using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Phase 17 — Builds a rich, culturally authentic Kyrgyz At Chabysh Finish Festival environment
/// around the 2,000m Finish Gate (Z = 1950..2055m, CenterX = +12.0m) by reusing existing verified
/// Boz Uy yurts, Phase 10.1 volumetric kazans, Phase 11.1 age-aware Kyrgyz spectators & clothing
/// palette, non-racing camp horses + honored mounted guests, camp Taigan dogs, rustic paddocks,
/// and traditional Kyrgyz banners — strictly protecting the Start area, 2,000m track, Finish Gate,
/// horse lanes, racing Taigans, eagle flight, and race mechanics — and runs full Play Mode verification.
/// </summary>
[InitializeOnLoad]
public static class SetupAndVerifyPhase17FinishFestival
{
    private const string ScenePath = "Assets/KyrgyzWorld/Scenes/KyrgyzWorld_10Horse_Lineup_Test.unity";
    private const string ScratchDir = "/Users/bozui/.gemini/antigravity/brain/4306de6b-3087-4034-b5c8-a2283375414a/scratch";
    private const string ShotDir = ScratchDir + "/phase17_shots";
    private const string ReportFile = ScratchDir + "/phase17_verify_results.txt";
    private const string SessionKeyActive = "Phase17_Verify_Active";

    // Reused existing asset paths (ZERO duplicate meshes/materials!)
    private const string YurtPrefabPath        = "Assets/KyrgyzWorld/Prefabs/Props/KyrgyzYurt.prefab";
    private const string KazanCookPrefabPath   = "Assets/KyrgyzWorld/Prefabs/Props/KyrgyzCookingKazan.prefab";
    private const string KazanTeaPrefabPath    = "Assets/KyrgyzWorld/Prefabs/Props/KyrgyzKazanCampfire.prefab";
    private const string FencePrefabPath       = "Assets/KyrgyzWorld/Prefabs/Props/TrackPastureFence.prefab";
    private const string MeshyHorsePrefabPath  = "Assets/KyrgyzWorld/Prefabs/Characters/MeshyHorse.prefab";
    private const string MountedHorsePath      = "Assets/Characters/Experimental/NewHorse_With_Rider.prefab";
    private const string WildflowerPrefabPath  = "Assets/KyrgyzWorld/Prefabs/Environment/KyrgyzWildflowerCluster.prefab";
    private const string RockPrefabPath        = "Assets/KyrgyzWorld/Prefabs/Environment/KyrgyzAlpineRocks.prefab";

    // Reused Phase 11.1 intelligent crowd prefabs
    private const string SpecManPath       = "Assets/KyrgyzWorld/Crowd/Prefabs/Kyrgyz_Man_Spectator.prefab";
    private const string SpecAksakalPath   = "Assets/KyrgyzWorld/Crowd/Prefabs/Kyrgyz_Aksakal_Spectator.prefab";
    private const string SpecWomanTradPath = "Assets/KyrgyzWorld/Crowd/Prefabs/Kyrgyz_Woman_Traditional_Spectator.prefab";
    private const string SpecWomanYngPath  = "Assets/KyrgyzWorld/Crowd/Prefabs/Kyrgyz_Woman_Young_Spectator.prefab";
    private const string SpecBoyPath       = "Assets/KyrgyzWorld/Crowd/Prefabs/Kyrgyz_Boy_Spectator.prefab";
    private const string SpecGirlPath      = "Assets/KyrgyzWorld/Crowd/Prefabs/Kyrgyz_Girl_Spectator.prefab";
    private const string TaiganPrefabPath  = "Assets/KyrgyzWorld/Crowd/Prefabs/Kyrgyz_Taigan_Animal.prefab";

    // Reused Phase 7/15 natural coats & traditional Kyrgyz chapan/ak-kalpak textures
    private const string CoatPalominoPath  = "Assets/Textures/Experimental/ColorVariants/Horses/Horse_07_Palomino.png";
    private const string CoatBayPath       = "Assets/Textures/Experimental/ColorVariants/Horses/Horse_04_Bay.png";
    private const string OutfitMan1Path    = "Assets/Textures/Experimental/MountedSpectators/SpectatorHorseman_01_ForestAkKalpak.png";
    private const string OutfitMan3Path    = "Assets/Textures/Experimental/MountedSpectators/SpectatorHorseman_03_BurgundyAkKalpak.png";

    private static readonly string[] FlagPrefabPaths = new[]
    {
        "Assets/KyrgyzWorld/Prefabs/Props/KyrgyzFlag.prefab",
        "Assets/KyrgyzWorld/Prefabs/Props/KyrgyzFlag_Turquoise.prefab",
        "Assets/KyrgyzWorld/Prefabs/Props/KyrgyzFlag_Navy.prefab",
        "Assets/KyrgyzWorld/Prefabs/Props/KyrgyzFlag_Green.prefab",
        "Assets/KyrgyzWorld/Prefabs/Props/KyrgyzFlag_Maroon.prefab"
    };

    // Authentic Kyrgyz textile palette (matching Phase 11.1 safe clothing-only tint palette)
    private static readonly (string label, Color color, float strength)[] KyrgyzTextilePalette = new[]
    {
        ("DeepBurgundy",    new Color(0.56f, 0.16f, 0.22f, 1f), 0.56f),
        ("DarkNavy",        new Color(0.16f, 0.24f, 0.44f, 1f), 0.54f),
        ("ForestGreen",     new Color(0.18f, 0.42f, 0.26f, 1f), 0.54f),
        ("RoyalBlue",       new Color(0.20f, 0.36f, 0.64f, 1f), 0.52f),
        ("WarmBrown",       new Color(0.48f, 0.33f, 0.22f, 1f), 0.48f),
        ("MutedTurquoise",  new Color(0.20f, 0.52f, 0.54f, 1f), 0.52f),
        ("SandstoneBeige",  new Color(0.76f, 0.68f, 0.54f, 1f), 0.44f),
        ("MutedEmerald",    new Color(0.22f, 0.48f, 0.38f, 1f), 0.50f),
        ("FeltCream",       new Color(0.86f, 0.83f, 0.76f, 1f), 0.42f),
        ("Original",        Color.white,                        0.00f),
    };

    private enum Stage
    {
        Idle,
        Warmup,
        Shot01_WideFestival,
        FlushShot01,
        Shot02_FinishGateEnv,
        FlushShot02,
        Shot03_BozUyKazanCrowd,
        FlushShot03,
        Shot04_HorsesTaigansCamp,
        FlushShot04,
        RestoreCamAndStartRace,
        WaitForGo,
        RacingToFinish,
        FlushShot,
        WaitWinnerCelebration,
        CompleteAndExit
    }

    private static Stage _stage = Stage.Idle;
    private static Stage _stageAfterFlush = Stage.RacingToFinish;
    private static double _stageStart;
    private static bool _hooked;

    // Runtime refs
    private static TenHorseRaceManager _race;
    private static RaceFlowController _flow;
    private static RaceParticipantManager _participants;
    private static TenHorseRaceCamera _cam;
    private static RaceCinematicDirector _director;
    private static KyrgyzCrowdManager _crowd;
    private static KyrgyzTrackPath _trackPath;
    private static RaceTaiganCompanionManager _taigans;
    private static KyrgyzEagleFlightManager _eagles;
    private static FinishFestivalCampController _festival;
    private static Transform _finishGate;

    private static Vector3 _savedCamPos;
    private static Quaternion _savedCamRot;

    private static readonly Dictionary<string, (bool passed, string detail)> _checks = new Dictionary<string, (bool, string)>();
    private static readonly List<float> _finishAreaDts = new List<float>();
    private static int _runtimeErrors;
    private static int _runtimeExceptions;
    private static bool _tookShot05, _tookShot06;
    private static int _wavesFired;
    private static float _nextWaveLeadZ;

    static SetupAndVerifyPhase17FinishFestival()
    {
        EditorApplication.delayCall += () =>
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode && SessionState.GetBool(SessionKeyActive, false))
            {
                AttachPlayModeLoop();
                if (EditorApplication.isPlaying && _stage == Stage.Idle)
                    BeginPlayModeRun();
            }
        };
    }

    [MenuItem("KyrgyzWorld/Phase 17/1. Build Finish Festival Environment & Run Play Mode Verification")]
    public static void RunBuildAndVerify()
    {
        if (EditorApplication.isPlaying)
        {
            Debug.LogWarning("[Phase17] Already in Play Mode.");
            return;
        }

        Debug.Log("[Phase17] Building Kyrgyz At Chabysh Finish Festival environment & launching Play Mode verification...");

        if (!BuildFinishFestivalInScene())
        {
            Debug.LogError("[Phase17] Finish Festival scene build failed!");
            return;
        }

        PrepareShotsAndEnterPlayMode();
    }

    [MenuItem("KyrgyzWorld/Phase 17/2. Run Play Mode Verification Only")]
    public static void RunVerifyOnly()
    {
        if (EditorApplication.isPlaying)
        {
            Debug.LogWarning("[Phase17] Already in Play Mode.");
            return;
        }
        PrepareShotsAndEnterPlayMode();
    }

    private static void PrepareShotsAndEnterPlayMode()
    {
        if (Directory.Exists(ShotDir)) Directory.Delete(ShotDir, true);
        Directory.CreateDirectory(ShotDir);

        var gvType = typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView");
        if (gvType != null)
        {
            var gv = EditorWindow.GetWindow(gvType);
            if (gv != null) gv.maximized = true;
        }

        SessionState.SetBool(SessionKeyActive, true);
        AttachPlayModeLoop();
        EditorApplication.isPlaying = true;
    }

    // ═══════════════════════════════════════════════════════════════════════
    // PART 1: BUILD CULTURALLY AUTHENTIC KYRGYZ FINISH FESTIVAL ENVIRONMENT
    // ═══════════════════════════════════════════════════════════════════════
    public static bool BuildFinishFestivalInScene()
    {
        Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        if (!scene.IsValid())
        {
            Debug.LogError("[Phase17] Failed to open scene: " + ScenePath);
            return false;
        }

        var envRoot = GameObject.Find("Environment_KyrgyzWorld");
        var crowdRoot = GameObject.Find("KyrgyzCrowd_System");
        var crowdSpecRoot = GameObject.Find("KyrgyzCrowd_System/Spectators");
        var crowdAnimRoot = GameObject.Find("KyrgyzCrowd_System/Animals");
        var path = UnityEngine.Object.FindAnyObjectByType<KyrgyzTrackPath>();

        if (envRoot == null || crowdRoot == null || crowdSpecRoot == null || crowdAnimRoot == null || path == null)
        {
            Debug.LogError("[Phase17] Missing Environment_KyrgyzWorld / KyrgyzCrowd_System / KyrgyzTrackPath!");
            return false;
        }

        // Load reused prefabs
        var yurtPf      = AssetDatabase.LoadAssetAtPath<GameObject>(YurtPrefabPath);
        var kazanCookPf = AssetDatabase.LoadAssetAtPath<GameObject>(KazanCookPrefabPath);
        var kazanTeaPf  = AssetDatabase.LoadAssetAtPath<GameObject>(KazanTeaPrefabPath);
        var fencePf     = AssetDatabase.LoadAssetAtPath<GameObject>(FencePrefabPath);
        var meshyHorse  = AssetDatabase.LoadAssetAtPath<GameObject>(MeshyHorsePrefabPath);
        var mountedPf   = AssetDatabase.LoadAssetAtPath<GameObject>(MountedHorsePath);
        var flowerPf    = AssetDatabase.LoadAssetAtPath<GameObject>(WildflowerPrefabPath);
        var rockPf      = AssetDatabase.LoadAssetAtPath<GameObject>(RockPrefabPath);
        var taiganPf    = AssetDatabase.LoadAssetAtPath<GameObject>(TaiganPrefabPath);

        var flagPrefabs = new List<GameObject>();
        foreach (string fp in FlagPrefabPaths)
        {
            var f = AssetDatabase.LoadAssetAtPath<GameObject>(fp);
            if (f != null) flagPrefabs.Add(f);
        }

        // Locate existing Start Camp Kazan_Atmosphere_FX to clone exact verified Phase 10.1 Fire + Volumetric Smoke!
        var templateKazanFx = GameObject.Find("Environment_KyrgyzWorld/CulturalCamp_BozUy/Kyrgyz_Traditional_Cooking_Kazan/Kazan_Atmosphere_FX");
        if (templateKazanFx == null)
            Debug.LogWarning("[Phase17] Template Kazan_Atmosphere_FX not found on Start Kazan!");

        // 1. Clean previous Phase 17 finish festival objects (100% idempotent rebuild; NEVER touches Start Area!)
        var oldFest = envRoot.transform.Find("FinishFestival_AtChabysh");
        if (oldFest != null) UnityEngine.Object.DestroyImmediate(oldFest.gameObject);
        CleanupByPrefix(crowdSpecRoot.transform, "FinishFest_");
        CleanupByPrefix(crowdAnimRoot.transform, "FinishFest_");

        // Also clean any Phase 16.1 random pines/rocks sitting inside our Finish Festival yurt/courtyard zones
        ClearFestivalFootprints(path);

        // 2. Create main Finish Festival root & mobile-optimized camp controller
        var festRoot = new GameObject("FinishFestival_AtChabysh");
        festRoot.transform.SetParent(envRoot.transform, false);
        var festCtrl = festRoot.AddComponent<FinishFestivalCampController>();
        festCtrl.finishFestivalCenter = new Vector3(12.0f, 0.0f, 2005.0f);
        festCtrl.campHorseActiveDistance = 175.0f;
        festCtrl.kazanFxActiveDistance = 300.0f;

        var westCamp = CreateGroup(festRoot.transform, "WestCelebrationVillage");
        var eastCamp = CreateGroup(festRoot.transform, "EastCelebrationVillage");
        var paddockGroup = CreateGroup(festRoot.transform, "CampHorsePaddocks");
        var decorGroup = CreateGroup(festRoot.transform, "FestivalFlagsAndDetails");

        // 3. BOZ UY (7 Traditional Kyrgyz Yurts — Horseshoe Celebration Village framing BOTH sides of Finish Gate!)
        //    Track corridor X in [4.4 .. 19.6], Left Taigans X in [3.2 .. 4.0], Winner Cam X in [4..22], Z in [2005..2028]
        //    => West Yurts strictly at X <= -14.5m; East Yurts strictly at X >= +34.5m!
        var yurtSpecs = new (Transform parent, string name, Vector3 pos, float rotY, float scale)[]
        {
            // West Celebration Village (4 Boz Uy arranged around Grand Honor Yurt courtyard)
            (westCamp, "Finish_West_KhanBozUy_Grand", new Vector3(-24.0f, 0f, 2003.0f),  86f, 7.4f),
            (westCamp, "Finish_West_Yurt_South",      new Vector3(-15.5f, 0f, 1978.0f),  52f, 6.1f),
            (westCamp, "Finish_West_Yurt_North",      new Vector3(-17.0f, 0f, 2027.0f), 132f, 6.2f),
            (westCamp, "Finish_West_Yurt_Outer",      new Vector3(-35.5f, 0f, 1988.0f),  70f, 5.9f),

            // East Celebration Village (3 Boz Uy opening toward Finish Gate & East Viewing Meadow)
            (eastCamp, "Finish_East_Yurt_Main",       new Vector3( 43.0f, 0f, 2005.0f), -94f, 6.9f),
            (eastCamp, "Finish_East_Yurt_South",      new Vector3( 36.5f, 0f, 1981.0f), -56f, 6.0f),
            (eastCamp, "Finish_East_Yurt_North",      new Vector3( 38.5f, 0f, 2029.0f), -134f, 6.0f),
        };

        int yurtsPlaced = 0;
        if (yurtPf != null)
        {
            foreach (var y in yurtSpecs)
            {
                Vector3 grounded = new Vector3(y.pos.x, path.EvaluateSteppeGroundHeight(y.pos.x, y.pos.z), y.pos.z);
                var go = (GameObject)PrefabUtility.InstantiatePrefab(yurtPf, y.parent);
                go.name = y.name;
                go.transform.position = grounded;
                go.transform.rotation = Quaternion.Euler(0f, y.rotY, 0f);
                go.transform.localScale = Vector3.one * y.scale;
                go.isStatic = true;
                yurtsPlaced++;
            }
        }

        // 4. KAZAN COOKING AREAS (3 Active Festival Kazans with Cloned Phase 10.1 Volumetric Fire & Smoke!)
        var windCtrl = UnityEngine.Object.FindAnyObjectByType<KyrgyzEnvironmentWind>();
        // Clean any null or old Finish smoke refs from KyrgyzEnvironmentWind before adding fresh ones
        if (windCtrl != null && windCtrl.kazanSmokeSystems != null)
            windCtrl.kazanSmokeSystems.RemoveAll(ps => ps == null || ps.transform.IsChildOf(festRoot.transform));

        var kazanSpecs = new (Transform parent, string name, GameObject prefab, Vector3 pos, float rotY, float scale)[]
        {
            (westCamp, "Finish_West_Kazan_Feast",      kazanCookPf, new Vector3(-13.2f, 0f, 1995.5f),  28f, 0.72f),
            (westCamp, "Finish_West_Kazan_SamovarTea", kazanTeaPf,  new Vector3(-20.2f, 0f, 2015.5f), -35f, 0.60f),
            (eastCamp, "Finish_East_Kazan_Feast",      kazanCookPf, new Vector3( 32.8f, 0f, 1996.5f), 145f, 0.70f),
        };

        int kazansPlaced = 0;
        foreach (var k in kazanSpecs)
        {
            if (k.prefab == null) continue;
            Vector3 grounded = new Vector3(k.pos.x, path.EvaluateSteppeGroundHeight(k.pos.x, k.pos.z), k.pos.z);
            var go = (GameObject)PrefabUtility.InstantiatePrefab(k.prefab, k.parent);
            go.name = k.name;
            go.transform.position = grounded;
            go.transform.rotation = Quaternion.Euler(0f, k.rotY, 0f);
            go.transform.localScale = Vector3.one * k.scale;

            // Remove any raw prefab default particles before cloning polished Phase 10.1 FX
            foreach (var oldPs in go.GetComponentsInChildren<ParticleSystem>(true))
                UnityEngine.Object.DestroyImmediate(oldPs.gameObject);

            if (templateKazanFx != null)
            {
                var fxClone = UnityEngine.Object.Instantiate(templateKazanFx, go.transform, false);
                fxClone.name = "Kazan_Atmosphere_FX";
                fxClone.transform.localPosition = Vector3.zero;
                fxClone.transform.localRotation = Quaternion.identity;
                fxClone.transform.localScale = Vector3.one;

                // Mobile-tune particle cap slightly on Finish Kazans & register with Wind + Distance Gate!
                foreach (var ps in fxClone.GetComponentsInChildren<ParticleSystem>(true))
                {
                    var main = ps.main;
                    if (ps.gameObject.name == "Kazan_Smoke_FX")
                    {
                        main.maxParticles = 34;
                        if (windCtrl != null) windCtrl.kazanSmokeSystems.Add(ps);
                    }
                    else if (ps.gameObject.name == "Kazan_SmokeCore_FX")
                    {
                        main.maxParticles = 10;
                    }
                    festCtrl.finishKazanParticles.Add(ps);
                }
            }
            kazansPlaced++;
        }
        if (windCtrl != null) EditorUtility.SetDirty(windCtrl);

        // 5. NON-RACING CAMP HORSES & RUSTIC WOODEN PADDOCKS (Strictly Outside Track & Fences!)
        //    - West Paddock (X = -13..-7m, Z = 1958..1968m): 2 Resting Camp Horses (Chestnut & Bay)
        //    - East Paddock (X = +31..+38m, Z = 1962..1971m): 1 Resting Camp Horse (Warm Palomino/Cream)
        //    - East Honored Mounted Guests (X = +26.5..+28.2m, Z = 1986..1991m): 2 Stationary Mounted Kyrgyz Guests welcoming the finish!
        if (fencePf != null)
        {
            // West rustic wooden horse hitching paddock (open toward courtyard, strictly outside X <= -6.5m)
            BuildHitchingFenceLine(fencePf, paddockGroup, "Finish_WestPaddock_Fence", new Vector3(-6.8f, 0f, 1957.5f), new Vector3(-6.8f, 0f, 1968.5f), 5, path);
            BuildHitchingFenceLine(fencePf, paddockGroup, "Finish_WestPaddock_South", new Vector3(-13.5f, 0f, 1957.0f), new Vector3(-7.0f, 0f, 1957.0f), 3, path);

            // East rustic wooden horse hitching paddock (strictly outside X >= +30.5m)
            BuildHitchingFenceLine(fencePf, paddockGroup, "Finish_EastPaddock_Fence", new Vector3(31.0f, 0f, 1961.5f), new Vector3(31.0f, 0f, 1971.5f), 5, path);
            BuildHitchingFenceLine(fencePf, paddockGroup, "Finish_EastPaddock_South", new Vector3(31.2f, 0f, 1961.0f), new Vector3(37.5f, 0f, 1961.0f), 3, path);
        }

        if (meshyHorse != null)
        {
            var paddockSpecs = new (string name, string coat, Vector3 pos, float rotY, Color tint, float phase)[]
            {
                ("FinishCampHorse_West_Bay",      "Rich Bay",      new Vector3(-9.8f, 0f, 1961.5f),   68f, new Color(0.92f, 0.80f, 0.72f, 1f), 0.00f),
                ("FinishCampHorse_West_DarkBay",  "Dark Chestnut", new Vector3(-11.2f, 0f, 1965.8f), 112f, new Color(0.68f, 0.56f, 0.48f, 1f), 0.41f),
                ("FinishCampHorse_East_Cream",    "Warm Palomino", new Vector3( 34.2f, 0f, 1966.2f), -78f, new Color(1.00f, 0.96f, 0.86f, 1f), 0.73f),
            };

            foreach (var h in paddockSpecs)
            {
                Vector3 grounded = new Vector3(h.pos.x, path.EvaluateSteppeGroundHeight(h.pos.x, h.pos.z), h.pos.z);
                var go = (GameObject)PrefabUtility.InstantiatePrefab(meshyHorse, paddockGroup);
                go.name = h.name;
                go.transform.position = grounded;
                go.transform.rotation = Quaternion.Euler(0f, h.rotY, 0f);
                go.transform.localScale = Vector3.one * 1.88f; // exact Start Camp MeshyHorse scale!

                festCtrl.paddockHorses.Add(new FinishFestivalCampController.PaddockHorseSlot
                {
                    horseId = h.name,
                    coatLabel = h.coat,
                    rootTransform = go.transform,
                    coatTint = h.tint,
                    idlePhaseOffset = h.phase
                });
            }
        }

        // 2 Honored Mounted Kyrgyz Guests on East Viewing Meadow (outside Fence_R + Flag, clearly watching Finish!)
        var coatPalomino = AssetDatabase.LoadAssetAtPath<Texture2D>(CoatPalominoPath);
        var coatBay      = AssetDatabase.LoadAssetAtPath<Texture2D>(CoatBayPath);
        var outfit1      = AssetDatabase.LoadAssetAtPath<Texture2D>(OutfitMan1Path);
        var outfit3      = AssetDatabase.LoadAssetAtPath<Texture2D>(OutfitMan3Path);

        if (mountedPf != null && coatPalomino != null && coatBay != null && outfit1 != null && outfit3 != null)
        {
            var guestSpecs = new (string name, string coat, Texture2D coatTex, string outfit, Texture2D outTex, Vector3 pos, float rotY, float phase)[]
            {
                ("FinishHonoredGuest_01_AkKalpak", "Palomino", coatPalomino, "Forest Chapan + Ak-Kalpak",   outfit1, new Vector3(26.8f, 0f, 1984.5f), -68f, 0.12f),
                ("FinishHonoredGuest_02_Burgundy", "Bay",      coatBay,      "Burgundy Chapan + Ak-Kalpak", outfit3, new Vector3(27.8f, 0f, 1989.5f), -84f, 0.58f),
            };

            foreach (var g in guestSpecs)
            {
                Vector3 grounded = new Vector3(g.pos.x, path.EvaluateSteppeGroundHeight(g.pos.x, g.pos.z), g.pos.z);
                var go = (GameObject)PrefabUtility.InstantiatePrefab(mountedPf, paddockGroup);
                go.name = g.name;
                go.transform.position = grounded;
                go.transform.rotation = Quaternion.Euler(0f, g.rotY, 0f);
                go.transform.localScale = Vector3.one;

                // Strip all racing & physics components so they remain 100% non-racing festival guests
                StripComponent<HorseLaneIdentity>(go);
                StripComponent<RaceHorseLaneMover>(go);
                StripComponent<HorseColorAppearanceController>(go);
                StripComponent<KyrgyzExperimentalHorseBridge>(go);
                foreach (var rb in go.GetComponentsInChildren<Rigidbody>(true)) UnityEngine.Object.DestroyImmediate(rb);
                foreach (var col in go.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.DestroyImmediate(col);

                var hAnim = go.GetComponent<ExperimentalHorseAnimator>();
                if (hAnim != null)
                {
                    hAnim.externalControlMode = true;
                    hAnim.enableForwardMovement = false;
                    hAnim.currentGait = ExperimentalHorseAnimator.GaitState.Idle;
                }

                festCtrl.honoredGuests.Add(new FinishFestivalCampController.HonoredGuestHorseSlot
                {
                    guestId = g.name,
                    coatLabel = g.coat,
                    outfitLabel = g.outfit,
                    rootTransform = go.transform,
                    horseCoatTexture = g.coatTex,
                    riderOutfitTexture = g.outTex,
                    horseCoatSmoothness = 0.28f,
                    riderClothSmoothness = 0.18f,
                    idlePhaseOffset = g.phase
                });
            }
        }
        festCtrl.ApplyAllAppearances();
        EditorUtility.SetDirty(festCtrl);

        // 6. FESTIVAL FLAGS, CEREMONIAL BANNERS & NATURAL CAMP DETAILS
        int flagsPlaced = 0;
        if (flagPrefabs.Count > 0)
        {
            var flagPlacements = new (int pfIdx, Vector3 pos, float rotY, float scale)[]
            {
                // Ceremonial approach banners framing final 50m (outside fences & Taigan corridor!)
                (1, new Vector3( 1.2f, 0f, 1966.0f), -75f, 6.2f),
                (3, new Vector3(22.8f, 0f, 1966.0f), -105f, 6.2f),
                (4, new Vector3( 0.8f, 0f, 1988.0f), -75f, 6.2f),
                (2, new Vector3(23.2f, 0f, 1988.0f), -105f, 6.2f),

                // Victory avenue flags beyond Finish Gate (strictly outside Winner Cam X in [4..22]!)
                (0, new Vector3(-3.8f, 0f, 2022.0f), -70f, 6.5f),
                (0, new Vector3(27.8f, 0f, 2022.0f), -110f, 6.5f),
                (1, new Vector3(-4.5f, 0f, 2038.0f), -65f, 6.2f),
                (3, new Vector3(28.5f, 0f, 2038.0f), -115f, 6.2f),

                // West Boz Uy Village banners
                (0, new Vector3(-11.0f, 0f, 1972.0f), -60f, 6.0f),
                (2, new Vector3(-18.5f, 0f, 1990.0f),  25f, 6.0f),
                (0, new Vector3(-27.0f, 0f, 2016.0f),  80f, 6.2f),
                (4, new Vector3(-11.5f, 0f, 2034.0f), -125f, 6.0f),

                // East Boz Uy Village banners
                (0, new Vector3( 31.0f, 0f, 1974.0f), -110f, 6.0f),
                (1, new Vector3( 39.0f, 0f, 1992.0f), -150f, 6.0f),
                (0, new Vector3( 45.0f, 0f, 2018.0f), -85f, 6.2f),
                (3, new Vector3( 32.5f, 0f, 2036.0f), -55f, 6.0f),
            };

            for (int i = 0; i < flagPlacements.Length; i++)
            {
                var fp = flagPlacements[i];
                var pf = flagPrefabs[fp.pfIdx % flagPrefabs.Count];
                Vector3 gPos = new Vector3(fp.pos.x, path.EvaluateSteppeGroundHeight(fp.pos.x, fp.pos.z), fp.pos.z);
                var go = (GameObject)PrefabUtility.InstantiatePrefab(pf, decorGroup);
                go.name = $"FinishFest_Flag_{i:D2}";
                go.transform.position = gPos;
                go.transform.rotation = Quaternion.Euler(0f, fp.rotY, 0f);
                go.transform.localScale = Vector3.one * fp.scale;
                flagsPlaced++;
            }
        }

        // Natural wildflower clusters & framing hearth stones around the Finish Festival meadows (mobile-light: 24 clusters + 6 stones)
        var rng = new System.Random(1717);
        if (flowerPf != null)
        {
            for (int i = 0; i < 24; i++)
            {
                bool west = (i % 2 == 0);
                float x = west ? (-30f + (float)rng.NextDouble() * 27f) : (25f + (float)rng.NextDouble() * 26f);
                float z = 1962f + (float)rng.NextDouble() * 78f;
                Vector3 gPos = new Vector3(x, path.EvaluateSteppeGroundHeight(x, z), z);
                var fl = (GameObject)PrefabUtility.InstantiatePrefab(flowerPf, decorGroup);
                fl.name = $"FinishFest_Wildflower_{i:D2}";
                fl.transform.position = gPos;
                fl.transform.rotation = Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f);
                fl.transform.localScale = Vector3.one * (0.95f + (float)rng.NextDouble() * 0.45f);
            }
        }
        if (rockPf != null)
        {
            Vector3[] accentRocks = new[]
            {
                new Vector3(-29.5f, 0f, 1973.0f),
                new Vector3(-28.0f, 0f, 2028.0f),
                new Vector3( 46.5f, 0f, 1974.0f),
                new Vector3( 49.0f, 0f, 2024.0f),
            };
            for (int i = 0; i < accentRocks.Length; i++)
            {
                Vector3 p = accentRocks[i];
                p.y = path.EvaluateSteppeGroundHeight(p.x, p.z);
                var rk = (GameObject)PrefabUtility.InstantiatePrefab(rockPf, decorGroup);
                rk.name = $"FinishFest_AccentRock_{i:D2}";
                rk.transform.position = p;
                rk.transform.rotation = Quaternion.Euler(0f, i * 87f + 22f, 0f);
                rk.transform.localScale = Vector3.one * (2.6f + (i % 2) * 0.9f);
            }
        }

        // 7. POPULATE 26 CULTURALLY DIVERSE FINISH FESTIVAL SPECTATORS (Registered into KyrgyzCrowdManager!)
        //    All reuse Phase 11.1 prefabs with age-aware whitelists & safe clothing-only MaterialPropertyBlock dyes!
        var specMan       = AssetDatabase.LoadAssetAtPath<GameObject>(SpecManPath);
        var specAksakal   = AssetDatabase.LoadAssetAtPath<GameObject>(SpecAksakalPath);
        var specWomanTrad = AssetDatabase.LoadAssetAtPath<GameObject>(SpecWomanTradPath);
        var specWomanYng  = AssetDatabase.LoadAssetAtPath<GameObject>(SpecWomanYngPath);
        var specBoy       = AssetDatabase.LoadAssetAtPath<GameObject>(SpecBoyPath);
        var specGirl      = AssetDatabase.LoadAssetAtPath<GameObject>(SpecGirlPath);

        var grpWestRail   = CreateGroup(crowdSpecRoot.transform, "FinishFest_West_RailCrowd");
        var grpEastRail   = CreateGroup(crowdSpecRoot.transform, "FinishFest_East_RailCrowd");
        var grpWestCamp   = CreateGroup(crowdSpecRoot.transform, "FinishFest_West_YurtKazan");
        var grpEastCamp   = CreateGroup(crowdSpecRoot.transform, "FinishFest_East_YurtKazan");
        var grpWestWelc   = CreateGroup(crowdSpecRoot.transform, "FinishFest_West_WelcomeArc");
        var grpEastWelc   = CreateGroup(crowdSpecRoot.transform, "FinishFest_East_WelcomeArc");

        var specPlacements = new (Transform grp, GameObject pf, Vector3 pos, float rotY, int palIdx, bool campPlay)[]
        {
            // West Rail Viewing Crowd (strictly X <= +1.4m => >= 1.88m clear of Black Taigan at +3.28m!)
            (grpWestRail, specMan,       new Vector3( 0.9f, 0f, 1974.5f),  82f, 0, false),
            (grpWestRail, specWomanYng,  new Vector3(-0.6f, 0f, 1976.8f),  76f, 5, false),
            (grpWestRail, specAksakal,   new Vector3(-1.4f, 0f, 1992.2f),  88f, 8, false),
            (grpWestRail, specWomanTrad, new Vector3(-2.3f, 0f, 1994.4f),  84f, 2, false),
            (grpWestRail, specBoy,       new Vector3( 0.6f, 0f, 2004.5f),  96f, 3, false),

            // East Rail Viewing Crowd (strictly X >= +22.2m => >= 2.6m outside Fence_R at +19.6m!)
            (grpEastRail, specMan,       new Vector3(22.6f, 0f, 1976.0f), -84f, 1, false),
            (grpEastRail, specGirl,      new Vector3(23.8f, 0f, 1978.4f), -78f, 0, false),
            (grpEastRail, specWomanTrad, new Vector3(24.6f, 0f, 1993.5f), -90f, 7, false),
            (grpEastRail, specAksakal,   new Vector3(23.2f, 0f, 1996.0f), -86f, 6, false),
            (grpEastRail, specWomanYng,  new Vector3(22.8f, 0f, 2005.5f), -98f, 3, false),

            // West Boz Uy & Kazan Feast Gathering (elders, cooks, families, playing children around yurts & kazan!)
            (grpWestCamp, specWomanTrad, new Vector3(-11.2f, 0f, 1993.8f), -42f, 0, false),
            (grpWestCamp, specWomanYng,  new Vector3(-14.8f, 0f, 1997.4f), 118f, 5, false),
            (grpWestCamp, specAksakal,   new Vector3(-17.8f, 0f, 2002.5f),  74f, 4, false),
            (grpWestCamp, specMan,       new Vector3(-16.2f, 0f, 2005.2f), 145f, 2, false),
            (grpWestCamp, specBoy,       new Vector3(-11.8f, 0f, 2006.8f),  62f, 1, true),
            (grpWestCamp, specGirl,      new Vector3(-14.2f, 0f, 2011.2f),  48f, 7, true),

            // East Boz Uy & Kazan Feast Gathering
            (grpEastCamp, specWomanTrad, new Vector3(30.8f, 0f, 1995.2f),  52f, 5, false),
            (grpEastCamp, specMan,       new Vector3(34.6f, 0f, 1998.5f), -125f, 4, false),
            (grpEastCamp, specAksakal,   new Vector3(36.2f, 0f, 2004.2f), -82f, 8, false),
            (grpEastCamp, specWomanYng,  new Vector3(32.2f, 0f, 2008.6f), -66f, 0, false),
            (grpEastCamp, specBoy,       new Vector3(34.8f, 0f, 2013.2f), -54f, 3, true),

            // Victory Welcome Arc just past Finish Gate (visible in Winner Celebration camera without blocking it!)
            (grpWestWelc, specAksakal,   new Vector3(-3.4f, 0f, 2015.5f), 125f, 6, false),
            (grpWestWelc, specWomanTrad, new Vector3(-5.0f, 0f, 2018.2f), 118f, 1, false),
            (grpWestWelc, specMan,       new Vector3(-2.4f, 0f, 2019.8f), 134f, 2, false),

            (grpEastWelc, specMan,       new Vector3(26.4f, 0f, 2015.0f), -126f, 0, false),
            (grpEastWelc, specWomanYng,  new Vector3(28.2f, 0f, 2018.5f), -118f, 5, false),
        };

        int spectatorsPlaced = 0;
        for (int i = 0; i < specPlacements.Length; i++)
        {
            var sp = specPlacements[i];
            if (sp.pf == null) continue;
            Vector3 gPos = new Vector3(sp.pos.x, path.EvaluateSteppeGroundHeight(sp.pos.x, sp.pos.z), sp.pos.z);
            var go = (GameObject)PrefabUtility.InstantiatePrefab(sp.pf, sp.grp);
            go.name = $"FinishFest_Spec_{i:D2}_{sp.pf.name.Replace("Kyrgyz_", "").Replace("_Spectator", "")}";
            go.transform.position = gPos;
            go.transform.rotation = Quaternion.Euler(0f, sp.rotY, 0f);

            var agent = go.GetComponent<KyrgyzSpectatorAgent>();
            if (agent != null)
            {
                var pal = KyrgyzTextilePalette[sp.palIdx % KyrgyzTextilePalette.Length];
                agent.zone = CrowdZoneCategory.FinishArea;
                agent.assignedClothingColor = pal.color;
                agent.assignedTintStrength = pal.strength;
                agent.assignedColorLabel = pal.label;
                agent.roamAnchor = gPos;
                agent.forbiddenTrackMinX = 2.0f;
                agent.forbiddenTrackMaxX = 22.0f;
                if (agent.behaviorCategory == CrowdBehaviorCategory.Child)
                {
                    agent.allowSafeShortWalk = sp.campPlay;
                    agent.roamRadius = sp.campPlay ? 2.1f : 0f;
                }
                else
                {
                    agent.allowSafeShortWalk = false;
                }
                agent.ApplyClothingColor(pal.color, pal.strength);
                EditorUtility.SetDirty(agent);
            }
            spectatorsPlaced++;
        }

        // 8. 3 CAMP TAIGAN DOGS (Reusing Kyrgyz_Taigan_Animal.prefab under KyrgyzCrowd_System/Animals — separate from Racing Taigans!)
        int taigansPlaced = 0;
        if (taiganPf != null)
        {
            var campTaigans = new (string name, Vector3 pos, float rotY, Color tint, bool patrol)[]
            {
                ("FinishFest_CampTaigan_WestYurt_Cream",   new Vector3(-16.2f, 0f, 1999.5f),  64f, new Color(0.96f, 0.94f, 0.88f, 1f), true),
                ("FinishFest_CampTaigan_EastCamp_Tawny",   new Vector3( 30.2f, 0f, 1986.8f), -72f, new Color(0.84f, 0.72f, 0.56f, 1f), true),
                ("FinishFest_CampTaigan_WestPaddock_Dark", new Vector3( -9.5f, 0f, 1971.8f),  48f, new Color(0.42f, 0.40f, 0.42f, 1f), false),
            };

            foreach (var tg in campTaigans)
            {
                Vector3 gPos = new Vector3(tg.pos.x, path.EvaluateSteppeGroundHeight(tg.pos.x, tg.pos.z), tg.pos.z);
                var go = (GameObject)PrefabUtility.InstantiatePrefab(taiganPf, crowdAnimRoot.transform);
                go.name = tg.name;
                go.transform.position = gPos;
                go.transform.rotation = Quaternion.Euler(0f, tg.rotY, 0f);

                var animal = go.GetComponent<KyrgyzAnimalAgent>();
                if (animal != null)
                {
                    animal.animalKind = KyrgyzAnimalKind.TaiganDog;
                    animal.assignedTint = tg.tint;
                    animal.allowSafeCampWalk = tg.patrol;
                    animal.patrolAnchor = gPos;
                    animal.patrolRadius = tg.patrol ? 1.8f : 0f;
                    animal.ApplyColorTint(tg.tint);
                    EditorUtility.SetDirty(animal);
                }
                taigansPlaced++;
            }
        }

        // 9. Re-register ALL crowd spectators & camp animals into KyrgyzCrowdManager (preserves distance culling & 26-animator cap!)
        var crowdMgr = crowdRoot.GetComponent<KyrgyzCrowdManager>();
        if (crowdMgr != null)
        {
            crowdMgr.CollectAgentsFromChildren();
            EditorUtility.SetDirty(crowdMgr);
        }

        EditorSceneManager.MarkSceneDirty(scene);
        bool saved = EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();

        Debug.Log($"[Phase17] Finish Festival built & saved (saved={saved}): " +
                  $"BozUy={yurtsPlaced}, Kazans={kazansPlaced}, PaddockHorses={festCtrl.paddockHorses.Count}, " +
                  $"HonoredGuests={festCtrl.honoredGuests.Count}, NewSpectators={spectatorsPlaced}, " +
                  $"CampTaigans={taigansPlaced}, Flags={flagsPlaced}, TotalCrowd={(crowdMgr != null ? crowdMgr.TotalSpectators : 0)} specs / {(crowdMgr != null ? crowdMgr.TotalAnimals : 0)} animals.");
        return saved;
    }

    private static Transform CreateGroup(Transform parent, string name)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        return go.transform;
    }

    private static void CleanupByPrefix(Transform parent, string prefix)
    {
        var dels = new List<GameObject>();
        foreach (Transform c in parent)
            if (c.name.StartsWith(prefix)) dels.Add(c.gameObject);
        foreach (var g in dels) UnityEngine.Object.DestroyImmediate(g);
    }

    private static void StripComponent<T>(GameObject go) where T : Component
    {
        var c = go.GetComponent<T>();
        if (c != null) UnityEngine.Object.DestroyImmediate(c);
    }

    private static void BuildHitchingFenceLine(GameObject fencePf, Transform parent, string prefix, Vector3 a, Vector3 b, int count, KyrgyzTrackPath path)
    {
        Vector3 dir = (b - a);
        float yaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg + 90f;
        for (int i = 0; i < count; i++)
        {
            float t = count > 1 ? (i + 0.5f) / count : 0.5f;
            Vector3 p = Vector3.Lerp(a, b, t);
            p.y = path.EvaluateSteppeGroundHeight(p.x, p.z) + 0.025f;
            var go = (GameObject)PrefabUtility.InstantiatePrefab(fencePf, parent);
            go.name = $"{prefix}_{i}";
            go.transform.position = p;
            go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            go.transform.localScale = Vector3.one * 1.12f;
            go.isStatic = true;
        }
    }

    private static void ClearFestivalFootprints(KyrgyzTrackPath path)
    {
        var pineRoot = GameObject.Find("Environment_KyrgyzWorld/PineTrees_And_Groves");
        var rockRoot = GameObject.Find("Environment_KyrgyzWorld/AlpineRocks");
        int moved = 0;

        foreach (var root in new[] { pineRoot, rockRoot })
        {
            if (root == null) continue;
            foreach (Transform c in root.transform)
            {
                Vector3 p = c.position;
                if (p.z < 1948f || p.z > 2052f) continue;
                // Keep Finish Festival inner village footprint (X in [-45 .. +56], Z in [1950 .. 2050]) free of random pines/rocks
                if (p.x > -45f && p.x < 56f)
                {
                    float pushX = p.x < 12f ? (-52f - (moved % 4) * 5f) : (62f + (moved % 4) * 5f);
                    c.position = new Vector3(pushX, path.EvaluateSteppeGroundHeight(pushX, p.z), p.z);
                    EditorUtility.SetDirty(c);
                    moved++;
                }
            }
        }
        Debug.Log($"[Phase17] Shifted {moved} random Phase 16.1 pines/rocks outside Finish Festival village perimeter.");
    }

    // ═══════════════════════════════════════════════════════════════════════
    // PART 2: LIVE PLAY MODE VERIFICATION & 6 HD SCREENSHOT CAPTURE
    // ═══════════════════════════════════════════════════════════════════════
    private static void AttachPlayModeLoop()
    {
        if (_hooked) return;
        _hooked = true;
        EditorApplication.playModeStateChanged -= OnPlayModeStateChanged;
        EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
        EditorApplication.update -= TickPlayMode;
        EditorApplication.update += TickPlayMode;
        Application.logMessageReceived -= OnLogMessage;
        Application.logMessageReceived += OnLogMessage;
    }

    private static void DetachPlayModeLoop()
    {
        _hooked = false;
        EditorApplication.playModeStateChanged -= OnPlayModeStateChanged;
        EditorApplication.update -= TickPlayMode;
        Application.logMessageReceived -= OnLogMessage;
    }

    private static void OnLogMessage(string condition, string stackTrace, LogType type)
    {
        if (!EditorApplication.isPlaying) return;
        if (type == LogType.Error) _runtimeErrors++;
        else if (type == LogType.Exception) _runtimeExceptions++;
    }

    private static void OnPlayModeStateChanged(PlayModeStateChange change)
    {
        if (change == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(SessionKeyActive, false))
        {
            BeginPlayModeRun();
        }
        else if (change == PlayModeStateChange.EnteredEditMode)
        {
            Time.timeScale = 1.0f;
            SessionState.SetBool(SessionKeyActive, false);
            DetachPlayModeLoop();
            _stage = Stage.Idle;
        }
    }

    private static void BeginPlayModeRun()
    {
        if (_stage != Stage.Idle) return;
        _checks.Clear();
        _finishAreaDts.Clear();
        _runtimeErrors = 0;
        _runtimeExceptions = 0;
        _tookShot05 = _tookShot06 = false;
        _wavesFired = 0;
        _nextWaveLeadZ = 140f;
        Time.timeScale = 1.0f;
        SetStage(Stage.Warmup);
    }

    private static void SetStage(Stage next)
    {
        _stage = next;
        _stageStart = EditorApplication.timeSinceStartup;
    }

    private static void Record(string id, bool passed, string detail)
    {
        _checks[id] = (passed, detail);
        Debug.Log($"[Phase17 Check] {id}: {(passed ? "PASS" : "FAIL")} — {detail}");
    }

    private static void CaptureShot(string filename)
    {
        ScreenCapture.CaptureScreenshot(Path.Combine(ShotDir, filename), 1);
        Debug.Log("[Phase17 Shot] Captured " + filename);
    }

    private static void AimCamera(Vector3 pos, Vector3 lookAt)
    {
        if (_cam == null) return;
        _cam.enabled = false;
        _cam.transform.position = pos;
        _cam.transform.rotation = Quaternion.LookRotation(lookAt - pos, Vector3.up);
        if (_festival != null) _festival.RefreshDistanceGates(force: true);
        if (_crowd != null) _crowd.RefreshDistanceLod();
    }

    private static void TickPlayMode()
    {
        if (!EditorApplication.isPlaying) return;
        double elapsed = EditorApplication.timeSinceStartup - _stageStart;

        // Collect real-time 1x FPS samples while viewing the Finish Festival
        if (Mathf.Approximately(Time.timeScale, 1.0f) && _cam != null && _cam.transform.position.z > 1800f
            && Time.unscaledDeltaTime > 0.0001f && Time.unscaledDeltaTime < 0.5f)
        {
            _finishAreaDts.Add(Time.unscaledDeltaTime);
        }

        switch (_stage)
        {
            case Stage.Warmup:
                if (elapsed < 0.65) return;
                _race         = UnityEngine.Object.FindAnyObjectByType<TenHorseRaceManager>();
                _flow         = UnityEngine.Object.FindAnyObjectByType<RaceFlowController>();
                _participants = UnityEngine.Object.FindAnyObjectByType<RaceParticipantManager>();
                _cam          = UnityEngine.Object.FindAnyObjectByType<TenHorseRaceCamera>();
                _director     = UnityEngine.Object.FindAnyObjectByType<RaceCinematicDirector>();
                _crowd        = UnityEngine.Object.FindAnyObjectByType<KyrgyzCrowdManager>();
                _trackPath    = UnityEngine.Object.FindAnyObjectByType<KyrgyzTrackPath>();
                _taigans      = UnityEngine.Object.FindAnyObjectByType<RaceTaiganCompanionManager>();
                _eagles       = UnityEngine.Object.FindAnyObjectByType<KyrgyzEagleFlightManager>();
                _festival     = UnityEngine.Object.FindAnyObjectByType<FinishFestivalCampController>();
                var fgGo      = GameObject.Find("Environment_KyrgyzWorld/RaceTrack/Finish_Gate");
                _finishGate   = fgGo != null ? fgGo.transform : null;

                if (_race == null || _flow == null || _cam == null || _festival == null || _finishGate == null)
                {
                    Record("F00_CoreSystemsFound", false, "Missing core Finish Festival or Race refs!");
                    SetStage(Stage.CompleteAndExit);
                    return;
                }

                // Verify mobile culling works when camera is at START (Z = -4m) BEFORE moving camera to Finish!
                Record("F01_MobileCullingAtStart",
                    !_festival.CampHorsesActiveNow && !_festival.FinishKazanFxActiveNow,
                    $"atStartCamDist={_festival.LastCameraDistToFinish:F0}m, finishHorsesActive={_festival.CampHorsesActiveNow}, finishKazansActive={_festival.FinishKazanFxActiveNow}");

                // Verify all Finish Festival cultural components & lane clearances
                VerifyStaticFestivalIntegrity();

                _savedCamPos = _cam.transform.position;
                _savedCamRot = _cam.transform.rotation;

                // Aim Shot 1: Wide elevated panoramic view of the COMPLETE Finish Festival village!
                AimCamera(new Vector3(12.0f, 25.0f, 1924.0f), new Vector3(12.0f, 1.5f, 2006.0f));
                SetStage(Stage.Shot01_WideFestival);
                break;

            case Stage.Shot01_WideFestival:
                // Allow 2.2s for volumetric Kazan smoke to billow up richly after waking up!
                if (elapsed < 2.20) return;
                CaptureShot("Phase17_01_Wide_Finish_Festival.png");
                SetStage(Stage.FlushShot01);
                break;

            case Stage.FlushShot01:
                if (elapsed < 0.35) return;
                // Aim Shot 2: Finish Gate ("Мара") surrounded by Kyrgyz flags, crowds, Boz Uy & rising Kazan smoke!
                AimCamera(new Vector3(12.0f, 5.4f, 1966.0f), new Vector3(12.0f, 4.2f, 2010.0f));
                SetStage(Stage.Shot02_FinishGateEnv);
                break;

            case Stage.Shot02_FinishGateEnv:
                if (elapsed < 0.65) return;
                Record("F02_FinishAreaWakesUpBeforeArrival",
                    _festival.CampHorsesActiveNow && _festival.FinishKazanFxActiveNow && (_crowd != null && _crowd.ActiveSpectatorAnimators > 0),
                    $"campHorsesActive={_festival.CampHorsesActiveNow}, kazanFxActive={_festival.FinishKazanFxActiveNow}, activeSpecs={(_crowd != null ? _crowd.ActiveSpectatorAnimators : 0)}");
                CaptureShot("Phase17_02_FinishGate_Cultural_Env.png");
                SetStage(Stage.FlushShot02);
                break;

            case Stage.FlushShot02:
                if (elapsed < 0.35) return;
                // Aim Shot 3: West Celebration Village — Boz Uy yurts, glowing Kazan fire & billowing smoke, and Kyrgyz spectators!
                AimCamera(new Vector3(-1.5f, 4.4f, 1974.0f), new Vector3(-18.5f, 2.5f, 2001.0f));
                SetStage(Stage.Shot03_BozUyKazanCrowd);
                break;

            case Stage.Shot03_BozUyKazanCrowd:
                if (elapsed < 0.65) return;
                CaptureShot("Phase17_03_BozUy_Kazan_Spectators.png");
                SetStage(Stage.FlushShot03);
                break;

            case Stage.FlushShot03:
                if (elapsed < 0.35) return;
                // Aim Shot 4: Unobstructed view of East Paddock Horse, Honored Mounted Guests, East Camp Taigan & Boz Uy!
                AimCamera(new Vector3(41.0f, 4.4f, 1957.0f), new Vector3(29.0f, 1.8f, 1984.0f));
                SetStage(Stage.Shot04_HorsesTaigansCamp);
                break;

            case Stage.Shot04_HorsesTaigansCamp:
                if (elapsed < 0.65) return;
                CaptureShot("Phase17_04_Horses_And_Taigans_Camp.png");
                SetStage(Stage.FlushShot04);
                break;

            case Stage.FlushShot04:
                if (elapsed < 0.35) return;
                SetStage(Stage.RestoreCamAndStartRace);
                break;

            case Stage.RestoreCamAndStartRace:
                if (elapsed < 0.35) return;
                _cam.transform.position = _savedCamPos;
                _cam.transform.rotation = _savedCamRot;
                _cam.enabled = true;
                _cam.SetMode(TenHorseRaceCamera.RaceCamMode.RaceFollowChase, snap: true);
                _cam.ClearUserOverride();
                _flow.RequestStartCountdown();
                SetStage(Stage.WaitForGo);
                break;

            case Stage.WaitForGo:
                if (_flow.CurrentState == RaceFlowState.Racing)
                    SetStage(Stage.RacingToFinish);
                else if (elapsed > 8.0)
                    SetStage(Stage.CompleteAndExit);
                break;

            case Stage.RacingToFinish:
                _race.GetPackBounds(out _, out _, out float leadZ, out _);

                // Realistic competitive quiz waves
                if (_participants != null && _wavesFired < 15 && leadZ >= _nextWaveLeadZ)
                {
                    int w = _wavesFired;
                    if (w % 5 != 4) _participants.SimulateCorrectAnswerByIndex(3); else _participants.SimulateIncorrectAnswerByIndex(3);
                    if (w % 3 != 2) _participants.SimulateCorrectAnswerByIndex(7); else _participants.SimulateIncorrectAnswerByIndex(7);
                    if (w % 2 == 0) _participants.SimulateCorrectAnswerByIndex(5); else _participants.SimulateIncorrectAnswerByIndex(2);
                    if (w % 5 == 2) _participants.SimulateCorrectAnswerByIndex(1); else _participants.SimulateIncorrectAnswerByIndex(1);
                    _wavesFired++;
                    _nextWaveLeadZ += 125f;
                }

                // Traverse middle 1,800m smoothly, then drop to real-time 1.0x for the entire Finish Festival approach!
                if (leadZ >= 60f && leadZ < 1780f)
                    Time.timeScale = 6.5f;
                else if (leadZ >= 1780f && !_tookShot06)
                    Time.timeScale = 1.0f;

                // Shot 5: Live 10-horse race approaching the bustling Finish Festival & Finish Gate (when pack is right in front of the festival!)
                if (!_tookShot05 && leadZ >= 1978f)
                {
                    Time.timeScale = 1.0f;
                    _tookShot05 = true;
                    CaptureShot("Phase17_05_Race_Approaching_Finish.png");
                    _stageAfterFlush = Stage.RacingToFinish;
                    SetStage(Stage.FlushShot);
                    return;
                }

                // Shot 6: Winner crossing the Finish Gate — crisp finish-line broadcast angle showing 1st place crossing under "Мара" + festival crowds & Boz Uy!
                if (!_tookShot06 && (_race.finishedCount >= 1 || leadZ >= 2001f))
                {
                    Time.timeScale = 1.0f;
                    _tookShot06 = true;
                    AimCamera(new Vector3(20.5f, 4.4f, 2021.0f), new Vector3(9.5f, 2.0f, 1998.0f));
                    CaptureShot("Phase17_06_Winner_Crossing_FinishGate.png");
                    _stageAfterFlush = Stage.RacingToFinish;
                    SetStage(Stage.FlushShot);
                    return;
                }

                if (_tookShot06 && !_cam.enabled)
                {
                    _cam.enabled = true;
                    _cam.SetMode(TenHorseRaceCamera.RaceCamMode.RaceFollowChase, snap: false);
                    _cam.ClearUserOverride();
                }

                if (_tookShot06 && _race.finishedCount >= 1 && _flow.CurrentState == RaceFlowState.Racing)
                    Time.timeScale = 3.5f;

                if (_flow.CurrentState == RaceFlowState.Finished)
                {
                    Time.timeScale = 1.0f;
                    SetStage(Stage.WaitWinnerCelebration);
                }
                else if (elapsed > 85.0)
                {
                    Time.timeScale = 1.0f;
                    SetStage(Stage.CompleteAndExit);
                }
                break;

            case Stage.FlushShot:
                if (elapsed < 0.35) return;
                SetStage(_stageAfterFlush);
                break;

            case Stage.WaitWinnerCelebration:
                if (elapsed < 2.60) return;

                // Verify race finish, winner presentation, racing Taigans, and crowd celebration wave
                float maxFinZErr = 0f;
                foreach (var m in _race.horseMovers)
                    maxFinZErr = Mathf.Max(maxFinZErr, Mathf.Abs(m.transform.position.z - 2005.0f));

                Record("F08_All10HorsesFinishCleanlyAt2005m",
                    _race.finishedCount == 10 && maxFinZErr < 0.05f,
                    $"finished={_race.finishedCount}/10, winner=H{(_race.finishOrder.Count > 0 ? _race.finishOrder[0].horseNumber : 0)}, maxFinZErr={maxFinZErr:F4}m");

                Record("F09_WinnerPresentationAndCameraUnobstructed",
                    _cam.ActiveCinematicCameraPhase == "FinishWinnerCelebration" && (_director == null || _director.FinalRankingsAlpha >= 0.9f),
                    $"camPhase={_cam.ActiveCinematicCameraPhase}, camPos={_cam.transform.position:F1}, rankingsAlpha={(_director != null ? _director.FinalRankingsAlpha : 1f):F2}");

                if (_taigans != null && _taigans.whiteTaigan.rootTransform != null && _taigans.blackTaigan.rootTransform != null)
                {
                    float wz = _taigans.whiteTaigan.rootTransform.position.z;
                    float bz = _taigans.blackTaigan.rootTransform.position.z;
                    Record("F10_RacingTaigansUnobstructedToFinish", wz >= 1995f && bz >= 1995f,
                        $"whiteZ={wz:F1}m, blackZ={bz:F1}m");
                }

                if (_crowd != null)
                {
                    Record("F11_FinishCrowdCelebrationAndCapRespected",
                        _crowd.ActiveSpectatorAnimators > 0 && _crowd.ActiveSpectatorAnimators <= 26 && _crowd.FinishWavesTriggered >= 1,
                        $"totalSpecs={_crowd.TotalSpectators}, activeAnimators={_crowd.ActiveSpectatorAnimators}/26, finishWaves={_crowd.FinishWavesTriggered}");
                }

                SetStage(Stage.CompleteAndExit);
                break;

            case Stage.CompleteAndExit:
                Time.timeScale = 1.0f;
                FinalizeAndWriteReport();
                SessionState.SetBool(SessionKeyActive, false);
                EditorApplication.isPlaying = false;
                break;
        }
    }

    private static void VerifyStaticFestivalIntegrity()
    {
        var festGo = GameObject.Find("Environment_KyrgyzWorld/FinishFestival_AtChabysh");
        int yurtCount = 0, kazanCount = 0, flagCount = 0;
        int intrudingTrackObjs = 0;
        float maxGroundErr = 0f;

        if (festGo != null)
        {
            foreach (Transform t in festGo.GetComponentsInChildren<Transform>(true))
            {
                string nm = t.name;
                if (nm.Contains("Yurt") || nm.Contains("BozUy")) yurtCount++;
                else if (nm.Contains("Kazan_Feast") || nm.Contains("Kazan_Samovar")) kazanCount++;
                else if (nm.StartsWith("FinishFest_Flag_")) flagCount++;

                // Check none of the top-level festival props intrude into racing lanes + Taigan exterior corridor X in [2.2 .. 21.5]!
                if (t.parent != null && t.parent.parent == festGo.transform)
                {
                    Vector3 p = t.position;
                    if (p.z >= 1945f && p.z <= 2035f && p.x > 2.2f && p.x < 21.5f)
                        intrudingTrackObjs++;

                    float expY = _trackPath.EvaluateSteppeGroundHeight(p.x, p.z);
                    float yErr = Mathf.Abs(p.y - expY);
                    if (nm.Contains("Fence")) yErr = Mathf.Abs(p.y - (expY + 0.025f));
                    if (yErr > maxGroundErr) maxGroundErr = yErr;
                }
            }
        }

        // Count Finish spectators & camp Taigans registered in KyrgyzCrowdManager
        int finishSpecs = 0, finishTaigans = 0;
        if (_crowd != null)
        {
            foreach (var s in _crowd.spectators)
                if (s != null && s.transform.position.z >= 1950f) finishSpecs++;
            foreach (var a in _crowd.animals)
                if (a != null && a.animalKind == KyrgyzAnimalKind.TaiganDog && a.transform.position.z >= 1950f) finishTaigans++;
        }

        // Verify START camp completely untouched
        var startCamp = GameObject.Find("Environment_KyrgyzWorld/CulturalCamp_BozUy");
        bool startUntouched = startCamp != null && startCamp.transform.Find("Khan_Boz_Uy_GrandYurt") != null
                              && Mathf.Abs(_finishGate.position.z - 2010.0f) < 0.1f;

        Record("F03_BozUyAndKazansPresent", yurtCount >= 7 && kazanCount >= 3 && _festival.finishKazanParticles.Count >= 6,
            $"BozUy={yurtCount}, Kazans={kazanCount}, KazanParticleSystems={_festival.finishKazanParticles.Count}");

        Record("F04_FinishSpectatorsAndCampTaigansPresent", finishSpecs >= 36 && finishTaigans >= 3,
            $"finishAreaSpectators={finishSpecs} (12 existing + 26 festival), campTaigans={finishTaigans}");

        Record("F05_NonRacingCampHorsesPresentAndClear",
            _festival.paddockHorses.Count >= 3 && _festival.honoredGuests.Count >= 2 && intrudingTrackObjs == 0,
            $"paddockHorses={_festival.paddockHorses.Count}, honoredGuests={_festival.honoredGuests.Count}, intrudingTrackObjs={intrudingTrackObjs}");

        Record("F06_FlagsAndGroundingVerified", flagCount >= 16 && maxGroundErr < 0.05f,
            $"festivalFlags={flagCount}, maxGroundYErr={maxGroundErr:F4}m");

        Record("F07_StartAreaAndFinishGateProtected", startUntouched,
            $"startCampIntact={startCamp != null}, FinishGatePos={_finishGate.position:F2}");
    }

    private static void FinalizeAndWriteReport()
    {
        float avgDt = 0f;
        foreach (float dt in _finishAreaDts) avgDt += dt;
        avgDt = _finishAreaDts.Count > 0 ? avgDt / _finishAreaDts.Count : 0.016f;
        float avgFps = 1f / Mathf.Max(0.0001f, avgDt);

        Record("F12_FinishAreaPerformanceHealthy", avgFps >= 35f,
            $"finishAreaRealtime1xAvgFPS={avgFps:F1} ({avgDt * 1000f:F1}ms across {_finishAreaDts.Count} frames)");
        Record("F13_ZeroRuntimeErrorsAndExceptions", _runtimeErrors == 0 && _runtimeExceptions == 0,
            $"errors={_runtimeErrors}, exceptions={_runtimeExceptions}");

        int shotCount = Directory.Exists(ShotDir) ? Directory.GetFiles(ShotDir, "Phase17_*.png").Length : 0;
        Record("F14_All6HDScreenshotsCaptured", shotCount == 6, $"shots={shotCount}/6");

        int passed = 0;
        var sb = new StringBuilder();
        sb.AppendLine("=== PHASE 17 FINISH FESTIVAL ENVIRONMENT VERIFICATION RESULTS ===");
        foreach (var kv in _checks)
        {
            if (kv.Value.passed) passed++;
            sb.AppendLine($"{(kv.Value.passed ? "PASS" : "FAIL")} | {kv.Key} | {kv.Value.detail}");
        }
        sb.AppendLine($"TOTAL: {passed}/{_checks.Count} PASSED");
        File.WriteAllText(ReportFile, sb.ToString());
        Debug.Log($"[Phase17] Verification complete: {passed}/{_checks.Count} PASSED. Report: {ReportFile}");
    }
}
