using System;
using System.IO;
using System.Collections.Generic;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace KyrgyzHorseRace.Editor
{
    /// <summary>
    /// Ultimate Professional Environment Generator for Kyrgyz Horse Racing (At Chabysh).
    /// Overhauls the scene to match the target visual reference:
    /// - Layered Tian Shan mountain cordillera with continuous razor arêtes, snow couloirs, and dark slate ribs
    /// - Undulating Kyrgyz steppe landscape with lush jailoo green meadows
    /// - Wide 17.5m dirt race track with rustic split-rail wooden fences
    /// - Traditional Kyrgyz festival settlement behind the track (Khan Boz Üy, family yurts, small ail yurts, campfire with kazan, picnic tables)
    /// - Groups of authentic Kyrgyz spectators in traditional attire (Ak Kalpak, Chapan, Beldemchi, Shökülö, Elechek, Aksakal)
    /// - True 3D stylized wildflower clusters (Daisies, Buttercups, Gentians, Mixed Meadow) with crisp alpha clipping
    /// - Authentic Start Gate ("Башталыш") and Finish Gate ("Мара")
    /// - Procedural alpine skybox with bright morning sun, warm ground bounce, soft atmospheric haze, and cinematic composition
    /// </summary>
    public static class KyrgyzEnvironmentGenerator
    {
        private const string ScenePath = "Assets/Scenes/KyrgyzHorseRace.unity";
        private const string MeshesDir = "Assets/Environment/Meshes";
        private const string MaterialsDir = "Assets/Materials/Environment";
        private const string TexturesDir = "Assets/Textures/Environment";
        private const string SettingsDir = "Assets/Settings";

        public static void GenerateBatch()
        {
            Debug.Log("[KyrgyzHorseRace] Batch generation started...");
            try
            {
                var mats = BindMaterials();
                BuildScene(mats);
                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();
                Debug.Log("[KyrgyzHorseRace] Batch generation completed successfully!");
            }
            catch (Exception ex)
            {
                Debug.LogError("[KyrgyzHorseRace] Batch generation failed: " + ex);
            }
        }

        [MenuItem("KyrgyzHorseRace/Generate Kyrgyz Horse Race Environment", priority = 1)]
        public static void GenerateFromMenu()
        {
            GenerateAll(true);
        }

        public static void GenerateAll(bool openSceneAfter = true)
        {
            try
            {
                EditorUtility.DisplayProgressBar("Kyrgyz Horse Race Setup", "Binding textures and materials...", 0.2f);
                var mats = BindMaterials();

                EditorUtility.DisplayProgressBar("Kyrgyz Horse Race Setup", "Assembling scene hierarchy...", 0.5f);
                BuildScene(mats);

                EditorUtility.DisplayProgressBar("Kyrgyz Horse Race Setup", "Saving scene...", 0.9f);
                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();

                EditorUtility.ClearProgressBar();
                Debug.Log("<color=#4CAF50><b>[KyrgyzHorseRace] Environment successfully generated and saved to: " + ScenePath + "</b></color>");

                if (openSceneAfter)
                {
                    EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
                }
            }
            catch (Exception ex)
            {
                EditorUtility.ClearProgressBar();
                Debug.LogError("[KyrgyzHorseRace] Failed to generate environment: " + ex);
            }
        }

        private static Dictionary<string, Material> BindMaterials()
        {
            Dictionary<string, Material> mats = new Dictionary<string, Material>();

            string[] matNames = new string[]
            {
                "M_Steppe_Grass", "M_Dirt_Track", "M_Mountain_Rock", "M_Mountain_Snow",
                "M_Mountain_Foothill", "M_Yurt_Felt", "M_Yurt_Trim_Red", "M_Yurt_Wood",
                "M_Yurt_Gold", "M_Flag_Cloth", "M_Start_Timber", "M_Finish_Timber",
                "M_White_Chalk", "M_Steppe_Stone", "M_Banner_Start", "M_Banner_Finish",
                "M_Festival_Banner", "M_Wildflowers", "M_Kyrgyz_Spectator"
            };

            Shader litShader = Shader.Find("Universal Render Pipeline/Lit");

            foreach (var name in matNames)
            {
                string path = $"{MaterialsDir}/{name}.mat";
                Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (m == null && litShader != null)
                {
                    m = new Material(litShader);
                    m.name = name;
                    AssetDatabase.CreateAsset(m, path);
                }
                if (m != null)
                {
                    if (name == "M_Wildflowers")
                    {
                        m.SetFloat("_AlphaClip", 1.0f);
                        m.SetFloat("_Cutoff", 0.35f);
                        m.EnableKeyword("_ALPHATEST_ON");
                        m.renderQueue = 2450;
                        EditorUtility.SetDirty(m);
                    }
                    else if (name == "M_Kyrgyz_Spectator")
                    {
                        m.SetFloat("_Smoothness", 0.15f);
                        EditorUtility.SetDirty(m);
                    }
                    mats[name] = m;
                }
            }

            // Link textures to materials with exact visual tiling scales
            SetMaterialTexture(mats, "M_Steppe_Grass", $"{TexturesDir}/T_Steppe_Grass.tga", new Vector2(16f, 16f));
            SetMaterialTexture(mats, "M_Dirt_Track", $"{TexturesDir}/T_Dirt_Track.tga", new Vector2(1f, 1f));
            SetMaterialTexture(mats, "M_Mountain_Snow", $"{TexturesDir}/T_Mountain_Snow.tga", new Vector2(1f, 1f));
            SetMaterialTexture(mats, "M_Mountain_Rock", $"{TexturesDir}/T_Mountain_Rock.tga", new Vector2(1f, 1f));
            SetMaterialTexture(mats, "M_Mountain_Foothill", $"{TexturesDir}/T_Mountain_Foothill.tga", new Vector2(1f, 1f));
            SetMaterialTexture(mats, "M_Steppe_Stone", $"{TexturesDir}/T_Steppe_Stone.tga", new Vector2(2f, 2f));
            SetMaterialTexture(mats, "M_Yurt_Felt", $"{TexturesDir}/T_Yurt_Felt.tga", new Vector2(3f, 2f));
            SetMaterialTexture(mats, "M_Yurt_Trim_Red", $"{TexturesDir}/T_Yurt_Trim.tga", new Vector2(6f, 1f));
            SetMaterialTexture(mats, "M_Start_Timber", $"{TexturesDir}/T_Gate_Pillars.tga", new Vector2(1f, 3f));
            SetMaterialTexture(mats, "M_Finish_Timber", $"{TexturesDir}/T_Gate_Pillars.tga", new Vector2(1f, 3f));
            SetMaterialTexture(mats, "M_Flag_Cloth", $"{TexturesDir}/T_Kyrgyz_Flag.tga", new Vector2(1f, 1f));
            SetMaterialTexture(mats, "M_Banner_Start", $"{TexturesDir}/T_Start_Banner_Bashtalysh.tga", new Vector2(1f, 1f));
            SetMaterialTexture(mats, "M_Banner_Finish", $"{TexturesDir}/T_Finish_Banner_Mara.tga", new Vector2(1f, 1f));
            SetMaterialTexture(mats, "M_Festival_Banner", $"{TexturesDir}/T_Festival_Banner.tga", new Vector2(1f, 1f));
            SetMaterialTexture(mats, "M_Wildflowers", $"{TexturesDir}/T_Wildflowers.tga", new Vector2(1f, 1f));
            SetMaterialTexture(mats, "M_Kyrgyz_Spectator", $"{TexturesDir}/T_Kyrgyz_Spectators.tga", new Vector2(1f, 1f));

            // Ensure M_Wildflowers has alpha clip enabled
            if (mats.TryGetValue("M_Wildflowers", out Material wf))
            {
                wf.SetFloat("_AlphaClip", 1.0f);
                wf.SetFloat("_Cutoff", 0.35f);
                wf.EnableKeyword("_ALPHATEST_ON");
                wf.renderQueue = 2450;
                EditorUtility.SetDirty(wf);
            }

            return mats;
        }

        private static void SetMaterialTexture(Dictionary<string, Material> mats, string matName, string texPath, Vector2 tiling)
        {
            if (mats.TryGetValue(matName, out Material mat))
            {
                Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
                if (tex != null)
                {
                    if (mat.HasProperty("_BaseMap"))
                    {
                        mat.SetTexture("_BaseMap", tex);
                        mat.SetTextureScale("_BaseMap", tiling);
                    }
                    if (mat.HasProperty("_MainTex"))
                    {
                        mat.SetTexture("_MainTex", tex);
                        mat.SetTextureScale("_MainTex", tiling);
                    }
                    if (mat.HasProperty("_BaseColor"))
                    {
                        mat.SetColor("_BaseColor", Color.white);
                    }
                    if (mat.HasProperty("_Color"))
                    {
                        mat.SetColor("_Color", Color.white);
                    }
                    EditorUtility.SetDirty(mat);
                }
            }
        }

        private static GameObject InstantiateModel(string objFileName, Transform parent, Vector3 pos, Quaternion rot, Vector3 scale, Material[] overrideMats = null, Dictionary<string, Material> allMats = null)
        {
            string path = $"{MeshesDir}/{objFileName}";
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab == null)
            {
                Debug.LogWarning($"[KyrgyzHorseRace] Model not found at {path}, creating placeholder.");
                GameObject fallback = GameObject.CreatePrimitive(PrimitiveType.Cube);
                fallback.transform.SetParent(parent, false);
                fallback.transform.position = pos;
                fallback.transform.rotation = rot;
                fallback.transform.localScale = scale;
                return fallback;
            }

            GameObject instance = PrefabUtility.InstantiatePrefab(prefab) as GameObject;
            if (instance != null)
            {
                instance.transform.SetParent(parent, false);
                instance.transform.position = pos;
                instance.transform.rotation = rot;
                instance.transform.localScale = scale;

                var renderers = instance.GetComponentsInChildren<MeshRenderer>();
                if (renderers != null && renderers.Length > 0)
                {
                    if (renderers.Length == 1 && overrideMats != null && overrideMats.Length > 0)
                    {
                        renderers[0].sharedMaterials = overrideMats;
                        EditorUtility.SetDirty(renderers[0]);
                    }
                    else
                    {
                        foreach (var mr in renderers)
                        {
                            bool matched = false;
                            if (allMats != null && allMats.TryGetValue(mr.gameObject.name, out Material targetMat))
                            {
                                mr.sharedMaterial = targetMat;
                                matched = true;
                            }
                            else if (overrideMats != null)
                            {
                                foreach (var mat in overrideMats)
                                {
                                    if (mat != null && (mr.gameObject.name == mat.name || mr.gameObject.name.Contains(mat.name) || mat.name.Contains(mr.gameObject.name)))
                                    {
                                        mr.sharedMaterial = mat;
                                        matched = true;
                                        break;
                                    }
                                }
                            }

                            if (!matched && overrideMats != null && overrideMats.Length > 0)
                            {
                                mr.sharedMaterial = overrideMats[0];
                            }
                            EditorUtility.SetDirty(mr);
                        }
                    }
                }
                EditorUtility.SetDirty(instance);
                return instance;
            }
            return null;
        }

        private static void BuildScene(Dictionary<string, Material> mats)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // ==========================================
            // 1. ENVIRONMENT ROOT
            // ==========================================
            GameObject envRoot = new GameObject("--- ENVIRONMENT ---");

            // Tian Shan Snow Peaks (Alpine Backdrop: Submesh 0=Rock, Submesh 1=Snow)
            Material snowMat = mats.ContainsKey("M_Mountain_Snow") ? mats["M_Mountain_Snow"] : null;
            Material rockMat = mats.ContainsKey("M_Mountain_Rock") ? mats["M_Mountain_Rock"] : null;
            Material[] peaksMats = (rockMat != null && snowMat != null) ? new Material[] { rockMat, snowMat } : null;

            var snowPeaks = InstantiateModel("TianShan_SnowPeaks.obj", envRoot.transform, Vector3.zero, Quaternion.identity, Vector3.one, peaksMats, mats);
            if (snowPeaks != null) snowPeaks.name = "Tian Shan Mountain Range (Snow Peaks)";

            // Tian Shan Green Alpine Ridges (Midground Foothills)
            Material foothillMat = mats.ContainsKey("M_Mountain_Foothill") ? mats["M_Mountain_Foothill"] : null;
            Material[] ridgeMats = (foothillMat != null) ? new Material[] { foothillMat } : null;

            var greenRidges = InstantiateModel("TianShan_GreenRidges.obj", envRoot.transform, Vector3.zero, Quaternion.identity, Vector3.one, ridgeMats, mats);
            if (greenRidges != null) greenRidges.name = "Tian Shan Alpine Ridges (Green Slopes)";

            // Steppe Landscape (Rolling Plains & Valley)
            Material grassMat = mats.ContainsKey("M_Steppe_Grass") ? mats["M_Steppe_Grass"] : null;
            Material[] grassMats = (grassMat != null) ? new Material[] { grassMat } : null;

            var landscape = InstantiateModel("Steppe_Landscape.obj", envRoot.transform, Vector3.zero, Quaternion.identity, Vector3.one, grassMats, mats);
            if (landscape != null)
            {
                landscape.name = "Kyrgyz Steppe Landscape";
                var col = landscape.AddComponent<MeshCollider>();
                var mf = landscape.GetComponentInChildren<MeshFilter>();
                if (mf != null) col.sharedMesh = mf.sharedMesh;
            }

            // Wide Dirt Race Track (17.5m width, elevated cleanly above grassland)
            Material dirtMat = mats.ContainsKey("M_Dirt_Track") ? mats["M_Dirt_Track"] : null;
            Material[] dirtMats = (dirtMat != null) ? new Material[] { dirtMat } : null;

            var track = InstantiateModel("Dirt_RaceTrack.obj", envRoot.transform, new Vector3(0, 0.05f, 0), Quaternion.identity, Vector3.one, dirtMats, mats);
            if (track != null) track.name = "Dirt Race Track (At Chabysh Course)";

            // ==========================================
            // 2. RACING INFRASTRUCTURE ROOT
            // ==========================================
            GameObject raceRoot = new GameObject("--- RACING INFRASTRUCTURE ---");

            Material startTimber = mats.ContainsKey("M_Start_Timber") ? mats["M_Start_Timber"] : null;
            Material startBanner = mats.ContainsKey("M_Banner_Start") ? mats["M_Banner_Start"] : null;
            Material flagMat = mats.ContainsKey("M_Flag_Cloth") ? mats["M_Flag_Cloth"] : null;

            // Start Gate: Submesh 0=Arch Banner, Submesh 1=Flags, Submesh 2=Pillars
            Material[] startGateMats = new Material[] { startBanner, flagMat, startTimber };

            var startGate = InstantiateModel("Start_Gate_Bashtalysh.obj", raceRoot.transform, new Vector3(0f, 0.05f, 0f), Quaternion.identity, Vector3.one, startGateMats, mats);
            if (startGate != null) startGate.name = "Start Gate (Башталыш)";

            // Finish Line Gate ("Мара") down the curve - positioned cleanly at z = 120m
            Material finishTimber = mats.ContainsKey("M_Finish_Timber") ? mats["M_Finish_Timber"] : null;
            Material finishBanner = mats.ContainsKey("M_Banner_Finish") ? mats["M_Banner_Finish"] : null;
            Material[] finishGateMats = new Material[] { finishBanner, flagMat, finishTimber };

            float zFinish = 120.0f;
            float tzFinish = zFinish / 180.0f;
            float xFinish = Mathf.Pow(tzFinish, 1.25f) * 78.0f;
            float dXFinish = 1.25f * Mathf.Pow(tzFinish, 0.25f) * (78.0f / 180.0f);
            float rotFinish = Mathf.Atan2(dXFinish, 1.0f) * Mathf.Rad2Deg;

            var finishGate = InstantiateModel("Finish_Gate_Mara.obj", raceRoot.transform, new Vector3(xFinish, 0.05f, zFinish), Quaternion.Euler(0, rotFinish, 0), Vector3.one, finishGateMats, mats);
            if (finishGate != null) finishGate.name = "Finish Gate (Мара)";

            // Split-Rail Wooden Fences lining both sides of the 17.5m track
            GameObject fencesGroup = new GameObject("Rustic Track Fences");
            fencesGroup.transform.SetParent(raceRoot.transform, false);

            float halfWidth = 9.2f;

            // Left Fence
            for (float z = -28f; z <= 160f; z += 4.0f)
            {
                float xTrack;
                float angleTrack;
                if (z < 0f)
                {
                    xTrack = (z / 40.0f) * -12.0f;
                    angleTrack = Mathf.Atan2(12.0f, 40.0f) * Mathf.Rad2Deg;
                }
                else
                {
                    float tz = z / 180.0f;
                    xTrack = Mathf.Pow(tz, 1.25f) * 78.0f;
                    float dX = 1.25f * Mathf.Pow(tz, 0.25f) * (78.0f / 180.0f);
                    angleTrack = Mathf.Atan2(dX, 1.0f) * Mathf.Rad2Deg;
                }

                Vector3 fwd = Quaternion.Euler(0, angleTrack, 0) * Vector3.forward;
                Vector3 right = Vector3.Cross(Vector3.up, fwd).normalized;
                Vector3 posL = new Vector3(xTrack, 0.05f, z) - right * halfWidth;
                var fL = InstantiateModel("Rustic_Fence_PostRail.obj", fencesGroup.transform, posL, Quaternion.Euler(0, angleTrack, 0), Vector3.one, new Material[] { startTimber });
                if (fL != null) fL.name = $"Fence_L_{z:F0}";
            }

            // Right Fence
            for (float z = -6f; z <= 160f; z += 4.0f)
            {
                float xTrack;
                float angleTrack;
                if (z < 0f)
                {
                    xTrack = (z / 40.0f) * -12.0f;
                    angleTrack = Mathf.Atan2(12.0f, 40.0f) * Mathf.Rad2Deg;
                }
                else
                {
                    float tz = z / 180.0f;
                    xTrack = Mathf.Pow(tz, 1.25f) * 78.0f;
                    float dX = 1.25f * Mathf.Pow(tz, 0.25f) * (78.0f / 180.0f);
                    angleTrack = Mathf.Atan2(dX, 1.0f) * Mathf.Rad2Deg;
                }

                Vector3 fwd = Quaternion.Euler(0, angleTrack, 0) * Vector3.forward;
                Vector3 right = Vector3.Cross(Vector3.up, fwd).normalized;
                Vector3 posR = new Vector3(xTrack, 0.05f, z) + right * halfWidth;
                var fR = InstantiateModel("Rustic_Fence_PostRail.obj", fencesGroup.transform, posR, Quaternion.Euler(0, angleTrack, 0), Vector3.one, new Material[] { startTimber });
                if (fR != null) fR.name = $"Fence_R_{z:F0}";
            }

            // Festival Pennants along meadow edge
            Material festMat = mats.ContainsKey("M_Festival_Banner") ? mats["M_Festival_Banner"] : null;
            if (festMat != null)
            {
                float[] bannerZs = new float[] { -18f, -2f, 14f, 30f, 46f, 62f };
                for (int bIdx = 0; bIdx < bannerZs.Length; bIdx++)
                {
                    float bz = bannerZs[bIdx];
                    float bx = (bz < 0f) ? (bz / 40.0f) * -12.0f - 10.5f : Mathf.Pow(bz / 180.0f, 1.25f) * 78.0f - 10.5f;
                    GameObject bannerGo = GameObject.CreatePrimitive(PrimitiveType.Quad);
                    bannerGo.name = $"Festival_Banner_{bIdx + 1}";
                    bannerGo.transform.SetParent(raceRoot.transform, false);
                    bannerGo.transform.position = new Vector3(bx, 2.2f, bz);
                    bannerGo.transform.rotation = Quaternion.Euler(0f, 75f, 0f);
                    bannerGo.transform.localScale = new Vector3(0.75f, 2.8f, 1f);
                    var mrB = bannerGo.GetComponent<MeshRenderer>();
                    if (mrB != null) mrB.sharedMaterial = festMat;
                    var colB = bannerGo.GetComponent<Collider>();
                    if (colB != null) UnityEngine.Object.DestroyImmediate(colB);
                }
            }

            // ==========================================
            // 3. BOZ ÜY FESTIVAL SETTLEMENT
            // ==========================================
            GameObject yurtRoot = new GameObject("--- BOZ UY FESTIVAL SETTLEMENT ---");

            Material yurtFelt = mats.ContainsKey("M_Yurt_Felt") ? mats["M_Yurt_Felt"] : null;
            Material yurtTrim = mats.ContainsKey("M_Yurt_Trim_Red") ? mats["M_Yurt_Trim_Red"] : null;
            Material yurtWood = mats.ContainsKey("M_Yurt_Wood") ? mats["M_Yurt_Wood"] : null;
            Material yurtGold = mats.ContainsKey("M_Yurt_Gold") ? mats["M_Yurt_Gold"] : null;

            // Khan Boz Üy: 0: Felt, 1: Trim, 2: Gold, 3: Wood
            Material[] khanYurtMats = new Material[] { yurtFelt, yurtTrim, yurtGold, yurtWood };
            // Family Boz Üy: 0: Felt, 1: Trim, 2: Wood
            Material[] familyYurtMats = new Material[] { yurtFelt, yurtTrim, yurtWood };

            // Left Meadow Settlement: Khan Boz Üy (Grand Chieftain Yurt)
            var khanYurt = InstantiateModel("BozUy_Khan.obj", yurtRoot.transform, new Vector3(-28f, 0.75f, 6f), Quaternion.Euler(0, 130f, 0), Vector3.one, khanYurtMats, mats);
            if (khanYurt != null) khanYurt.name = "Khan Boz Uy (Chieftain Yurt)";

            // Family Boz Üy Yurts (Left Settlement Crescent)
            Vector3[] yurtPositions = new Vector3[]
            {
                new Vector3(-44f, 0.85f, 22f),
                new Vector3(-52f, 0.85f, -6f),
                new Vector3(-62f, 0.95f, 10f),
                new Vector3(-58f, 0.90f, -22f),
                new Vector3(-72f, 1.05f, 26f),
                new Vector3(-36f, 0.80f, 42f)
            };
            float[] yurtRots = new float[] { 125f, 110f, 115f, 95f, 135f, 140f };

            for (int i = 0; i < yurtPositions.Length; i++)
            {
                var y = InstantiateModel("BozUy_Family.obj", yurtRoot.transform, yurtPositions[i], Quaternion.Euler(0, yurtRots[i], 0), Vector3.one, familyYurtMats, mats);
                if (y != null) y.name = $"Family Boz Uy (Left) {i + 1}";
            }

            // Small Ail Yurts (Left Settlement Infill)
            Vector3[] smallYurtPos = new Vector3[]
            {
                new Vector3(-36f, 0.72f, -14f),
                new Vector3(-48f, 0.85f, 5f),
                new Vector3(-68f, 0.95f, -12f),
                new Vector3(-80f, 1.10f, 8f)
            };
            float[] smallYurtRots = new float[] { 80f, 105f, 100f, 120f };
            for (int i = 0; i < smallYurtPos.Length; i++)
            {
                var y = InstantiateModel("BozUy_Small.obj", yurtRoot.transform, smallYurtPos[i], Quaternion.Euler(0, smallYurtRots[i], 0), Vector3.one, familyYurtMats, mats);
                if (y != null) y.name = $"Small Ail Yurt (Left) {i + 1}";
            }

            // Right Hillside Festival Yurts (Overlooking the track with depth)
            Vector3[] rightYurtPos = new Vector3[]
            {
                new Vector3(36f, 1.15f, 55f),
                new Vector3(48f, 1.35f, 75f),
                new Vector3(32f, 1.05f, 40f),
                new Vector3(44f, 1.25f, 92f)
            };
            float[] rightYurtRots = new float[] { -110f, -125f, -100f, -130f };
            string[] rightYurtModels = new string[] { "BozUy_Family.obj", "BozUy_Family.obj", "BozUy_Small.obj", "BozUy_Small.obj" };

            for (int i = 0; i < rightYurtPos.Length; i++)
            {
                var y = InstantiateModel(rightYurtModels[i], yurtRoot.transform, rightYurtPos[i], Quaternion.Euler(0, rightYurtRots[i], 0), Vector3.one, familyYurtMats, mats);
                if (y != null) y.name = $"Festival Boz Uy (Right Hillside) {i + 1}";
            }

            // Spectator Tables and Benches
            var t1 = InstantiateModel("Picnic_Table_Bench.obj", yurtRoot.transform, new Vector3(-20f, 0.6f, -10f), Quaternion.Euler(0, -15f, 0), Vector3.one, new Material[] { startTimber });
            if (t1 != null) t1.name = "Spectator Table & Benches 1";

            var t2 = InstantiateModel("Picnic_Table_Bench.obj", yurtRoot.transform, new Vector3(-18f, 0.6f, 8f), Quaternion.Euler(0, 25f, 0), Vector3.one, new Material[] { startTimber });
            if (t2 != null) t2.name = "Spectator Table & Benches 2";

            // Traditional Campfire with Kazan (iron cauldron over firepit)
            Material stoneMat = mats.ContainsKey("M_Steppe_Stone") ? mats["M_Steppe_Stone"] : null;
            GameObject campfire = new GameObject("Campfire with Kazan");
            campfire.transform.SetParent(yurtRoot.transform, false);
            campfire.transform.position = new Vector3(-19f, 0.65f, -2f);

            var cauldron = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            cauldron.name = "Kazan Cauldron";
            cauldron.transform.SetParent(campfire.transform, false);
            cauldron.transform.localPosition = new Vector3(0f, 0.55f, 0f);
            cauldron.transform.localScale = new Vector3(0.65f, 0.45f, 0.65f);
            var mrC = cauldron.GetComponent<MeshRenderer>();
            if (mrC != null && stoneMat != null) mrC.sharedMaterial = stoneMat;
            var colC = cauldron.GetComponent<Collider>();
            if (colC != null) UnityEngine.Object.DestroyImmediate(colC);

            // Campfire smoke wisps
            for (int smk = 0; smk < 5; smk++)
            {
                var smoke = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                smoke.name = $"Smoke_Puff_{smk}";
                smoke.transform.SetParent(campfire.transform, false);
                smoke.transform.localPosition = new Vector3(smk * 0.08f, 0.85f + smk * 0.45f, smk * 0.05f);
                float sScale = 0.25f + smk * 0.12f;
                smoke.transform.localScale = new Vector3(sScale, sScale * 0.8f, sScale);
                var mrSmk = smoke.GetComponent<MeshRenderer>();
                if (mrSmk != null && mats.ContainsKey("M_White_Chalk")) mrSmk.sharedMaterial = mats["M_White_Chalk"];
                var colSmk = smoke.GetComponent<Collider>();
                if (colSmk != null) UnityEngine.Object.DestroyImmediate(colSmk);
            }

            for (int s = 0; s < 8; s++)
            {
                float a = (s / 8.0f) * Mathf.PI * 2f;
                var stone = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                stone.transform.SetParent(campfire.transform, false);
                stone.transform.localPosition = new Vector3(Mathf.Cos(a) * 0.55f, 0.05f, Mathf.Sin(a) * 0.55f);
                stone.transform.localScale = new Vector3(0.25f, 0.16f, 0.22f);
                var mrS = stone.GetComponent<MeshRenderer>();
                if (mrS != null && stoneMat != null) mrS.sharedMaterial = stoneMat;
                var colS = stone.GetComponent<Collider>();
                if (colS != null) UnityEngine.Object.DestroyImmediate(colS);
            }

            // ==========================================
            // 4. SPECTATORS ALONG THE RACE TRACK
            // ==========================================
            GameObject spectatorsRoot = new GameObject("--- SPECTATORS (KYRGYZ FESTIVAL CROWD) ---");
            Material spectatorMat = mats.ContainsKey("M_Kyrgyz_Spectator") ? mats["M_Kyrgyz_Spectator"] : null;
            Material[] specMats = (spectatorMat != null) ? new Material[] { spectatorMat } : null;

            // Group 1: Near Start Line (Left Track Border)
            GameObject grpStartL = new GameObject("Spectator_Group_Left_Start");
            grpStartL.transform.SetParent(spectatorsRoot.transform, false);
            InstantiateModel("Spectator_Male_Kalpak_Blue.obj", grpStartL.transform, new Vector3(-11.8f, 0.6f, -12.0f), Quaternion.Euler(0, 75f, 0), Vector3.one, specMats);
            InstantiateModel("Spectator_Female_Shokulo.obj", grpStartL.transform, new Vector3(-12.8f, 0.6f, -11.2f), Quaternion.Euler(0, 85f, 0), Vector3.one, specMats);
            InstantiateModel("Spectator_Boy_Youth.obj", grpStartL.transform, new Vector3(-11.2f, 0.6f, -9.5f), Quaternion.Euler(0, 65f, 0), Vector3.one, specMats);
            InstantiateModel("Spectator_Male_Kalpak_Maroon.obj", grpStartL.transform, new Vector3(-12.4f, 0.6f, -4.5f), Quaternion.Euler(0, 70f, 0), Vector3.one, specMats);
            InstantiateModel("Spectator_Female_Elechek.obj", grpStartL.transform, new Vector3(-13.2f, 0.65f, -3.8f), Quaternion.Euler(0, 80f, 0), Vector3.one, specMats);
            InstantiateModel("Spectator_Elder_Aksakal.obj", grpStartL.transform, new Vector3(-14.0f, 0.68f, -2.5f), Quaternion.Euler(0, 85f, 0), Vector3.one, specMats);
            InstantiateModel("Spectator_Male_Kalpak_Blue.obj", grpStartL.transform, new Vector3(-12.2f, 0.62f, 1.5f), Quaternion.Euler(0, 75f, 0), Vector3.one, specMats);

            // Group 2: Left Mid-Track (Near Khan Yurt & Festival Banners)
            GameObject grpMidL = new GameObject("Spectator_Group_Left_Mid");
            grpMidL.transform.SetParent(spectatorsRoot.transform, false);
            InstantiateModel("Spectator_Male_Kalpak_Maroon.obj", grpMidL.transform, new Vector3(-13.0f, 0.65f, 14.0f), Quaternion.Euler(0, 70f, 0), Vector3.one, specMats);
            InstantiateModel("Spectator_Female_Shokulo.obj", grpMidL.transform, new Vector3(-14.2f, 0.68f, 15.2f), Quaternion.Euler(0, 75f, 0), Vector3.one, specMats);
            InstantiateModel("Spectator_Elder_Aksakal.obj", grpMidL.transform, new Vector3(-15.0f, 0.70f, 18.0f), Quaternion.Euler(0, 80f, 0), Vector3.one, specMats);
            InstantiateModel("Spectator_Boy_Youth.obj", grpMidL.transform, new Vector3(-13.5f, 0.65f, 22.0f), Quaternion.Euler(0, 65f, 0), Vector3.one, specMats);
            InstantiateModel("Spectator_Male_Kalpak_Blue.obj", grpMidL.transform, new Vector3(-13.8f, 0.66f, 28.0f), Quaternion.Euler(0, 70f, 0), Vector3.one, specMats);
            InstantiateModel("Spectator_Female_Elechek.obj", grpMidL.transform, new Vector3(-14.5f, 0.68f, 29.5f), Quaternion.Euler(0, 75f, 0), Vector3.one, specMats);
            InstantiateModel("Spectator_Male_Kalpak_Maroon.obj", grpMidL.transform, new Vector3(-14.0f, 0.68f, 35.0f), Quaternion.Euler(0, 65f, 0), Vector3.one, specMats);

            // Group 3: Village Encampment Elders (Tables & Kazan)
            GameObject grpElders = new GameObject("Spectator_Group_Village_Elders");
            grpElders.transform.SetParent(spectatorsRoot.transform, false);
            InstantiateModel("Spectator_Elder_Aksakal.obj", grpElders.transform, new Vector3(-21.5f, 0.65f, -9.0f), Quaternion.Euler(0, 50f, 0), Vector3.one, specMats);
            InstantiateModel("Spectator_Female_Elechek.obj", grpElders.transform, new Vector3(-22.2f, 0.65f, -8.2f), Quaternion.Euler(0, 45f, 0), Vector3.one, specMats);
            InstantiateModel("Spectator_Male_Kalpak_Blue.obj", grpElders.transform, new Vector3(-19.5f, 0.62f, 6.5f), Quaternion.Euler(0, 60f, 0), Vector3.one, specMats);
            InstantiateModel("Spectator_Female_Shokulo.obj", grpElders.transform, new Vector3(-20.2f, 0.63f, 7.5f), Quaternion.Euler(0, 55f, 0), Vector3.one, specMats);
            InstantiateModel("Spectator_Elder_Aksakal.obj", grpElders.transform, new Vector3(-17.5f, 0.65f, -0.5f), Quaternion.Euler(0, 40f, 0), Vector3.one, specMats);

            // Group 4: Right Foreground Knoll (Overlooking Track)
            GameObject grpKnollR = new GameObject("Spectator_Group_Right_Knoll");
            grpKnollR.transform.SetParent(spectatorsRoot.transform, false);
            InstantiateModel("Spectator_Male_Kalpak_Blue.obj", grpKnollR.transform, new Vector3(11.8f, 0.72f, -10.0f), Quaternion.Euler(0, -85f, 0), Vector3.one, specMats);
            InstantiateModel("Spectator_Female_Elechek.obj", grpKnollR.transform, new Vector3(12.5f, 0.74f, -9.0f), Quaternion.Euler(0, -90f, 0), Vector3.one, specMats);
            InstantiateModel("Spectator_Boy_Youth.obj", grpKnollR.transform, new Vector3(11.2f, 0.70f, -6.5f), Quaternion.Euler(0, -80f, 0), Vector3.one, specMats);
            InstantiateModel("Spectator_Male_Kalpak_Maroon.obj", grpKnollR.transform, new Vector3(12.0f, 0.73f, -2.0f), Quaternion.Euler(0, -85f, 0), Vector3.one, specMats);
            InstantiateModel("Spectator_Female_Shokulo.obj", grpKnollR.transform, new Vector3(12.8f, 0.75f, -1.2f), Quaternion.Euler(0, -95f, 0), Vector3.one, specMats);
            InstantiateModel("Spectator_Elder_Aksakal.obj", grpKnollR.transform, new Vector3(13.5f, 0.78f, 3.5f), Quaternion.Euler(0, -100f, 0), Vector3.one, specMats);
            InstantiateModel("Spectator_Male_Kalpak_Blue.obj", grpKnollR.transform, new Vector3(13.0f, 0.76f, 6.0f), Quaternion.Euler(0, -90f, 0), Vector3.one, specMats);

            // Group 5: Right Hillside (Curve Overview)
            GameObject grpHillsideR = new GameObject("Spectator_Group_Right_Hillside");
            grpHillsideR.transform.SetParent(spectatorsRoot.transform, false);
            InstantiateModel("Spectator_Male_Kalpak_Maroon.obj", grpHillsideR.transform, new Vector3(16.5f, 0.85f, 25.0f), Quaternion.Euler(0, -80f, 0), Vector3.one, specMats);
            InstantiateModel("Spectator_Female_Elechek.obj", grpHillsideR.transform, new Vector3(17.8f, 0.88f, 26.5f), Quaternion.Euler(0, -85f, 0), Vector3.one, specMats);
            InstantiateModel("Spectator_Boy_Youth.obj", grpHillsideR.transform, new Vector3(19.2f, 0.90f, 34.0f), Quaternion.Euler(0, -75f, 0), Vector3.one, specMats);
            InstantiateModel("Spectator_Female_Shokulo.obj", grpHillsideR.transform, new Vector3(21.5f, 0.95f, 42.0f), Quaternion.Euler(0, -85f, 0), Vector3.one, specMats);
            InstantiateModel("Spectator_Male_Kalpak_Blue.obj", grpHillsideR.transform, new Vector3(23.0f, 0.98f, 43.5f), Quaternion.Euler(0, -80f, 0), Vector3.one, specMats);
            InstantiateModel("Spectator_Elder_Aksakal.obj", grpHillsideR.transform, new Vector3(28.0f, 1.05f, 56.0f), Quaternion.Euler(0, -90f, 0), Vector3.one, specMats);
            InstantiateModel("Spectator_Male_Kalpak_Maroon.obj", grpHillsideR.transform, new Vector3(32.5f, 1.12f, 68.0f), Quaternion.Euler(0, -85f, 0), Vector3.one, specMats);

            // Group 6: Finish Gate Crowds (z ~ 116m to 122m)
            GameObject grpFinish = new GameObject("Spectator_Group_Finish");
            grpFinish.transform.SetParent(spectatorsRoot.transform, false);
            InstantiateModel("Spectator_Boy_Youth.obj", grpFinish.transform, new Vector3(xFinish - 11.5f, 0.8f, 116.0f), Quaternion.Euler(0, 45f, 0), Vector3.one, specMats);
            InstantiateModel("Spectator_Male_Kalpak_Blue.obj", grpFinish.transform, new Vector3(xFinish - 12.2f, 0.8f, 118.5f), Quaternion.Euler(0, 50f, 0), Vector3.one, specMats);
            InstantiateModel("Spectator_Female_Shokulo.obj", grpFinish.transform, new Vector3(xFinish - 13.0f, 0.8f, 120.0f), Quaternion.Euler(0, 55f, 0), Vector3.one, specMats);
            InstantiateModel("Spectator_Male_Kalpak_Maroon.obj", grpFinish.transform, new Vector3(xFinish + 11.5f, 0.8f, 118.0f), Quaternion.Euler(0, -65f, 0), Vector3.one, specMats);
            InstantiateModel("Spectator_Elder_Aksakal.obj", grpFinish.transform, new Vector3(xFinish + 12.5f, 0.8f, 122.0f), Quaternion.Euler(0, -70f, 0), Vector3.one, specMats);

            // ==========================================
            // 5. 3D WILDFLOWER CLUSTERS & FLORA
            // ==========================================
            GameObject flowersRoot = new GameObject("--- 3D WILDFLOWER CLUSTERS ---");
            Material flowerMat = mats.ContainsKey("M_Wildflowers") ? mats["M_Wildflowers"] : null;
            Material[] flMats = (flowerMat != null) ? new Material[] { flowerMat } : null;

            // Knoll foreground clusters
            InstantiateModel("Wildflowers_Daisy_Cluster.obj", flowersRoot.transform, new Vector3(10.5f, 0.45f, -14.0f), Quaternion.Euler(0, 15f, 0), Vector3.one, flMats);
            InstantiateModel("Wildflowers_Buttercup_Cluster.obj", flowersRoot.transform, new Vector3(13.2f, 0.50f, -16.5f), Quaternion.Euler(0, 45f, 0), Vector3.one, flMats);
            InstantiateModel("Wildflowers_Mixed_Meadow.obj", flowersRoot.transform, new Vector3(12.0f, 0.48f, -12.5f), Quaternion.Euler(0, 75f, 0), Vector3.one, flMats);
            InstantiateModel("Wildflowers_Gentian_Cluster.obj", flowersRoot.transform, new Vector3(14.5f, 0.52f, -10.5f), Quaternion.Euler(0, 110f, 0), Vector3.one, flMats);
            InstantiateModel("Wildflowers_Daisy_Cluster.obj", flowersRoot.transform, new Vector3(9.8f, 0.42f, -8.0f), Quaternion.Euler(0, 30f, 0), Vector3.one, flMats);
            InstantiateModel("Wildflowers_Buttercup_Cluster.obj", flowersRoot.transform, new Vector3(11.5f, 0.45f, -5.0f), Quaternion.Euler(0, 90f, 0), Vector3.one, flMats);
            InstantiateModel("Wildflowers_Mixed_Meadow.obj", flowersRoot.transform, new Vector3(13.8f, 0.50f, -2.5f), Quaternion.Euler(0, 135f, 0), Vector3.one, flMats);
            InstantiateModel("Wildflowers_Gentian_Cluster.obj", flowersRoot.transform, new Vector3(15.2f, 0.55f, 4.0f), Quaternion.Euler(0, 60f, 0), Vector3.one, flMats);

            // Left fence line clusters
            InstantiateModel("Wildflowers_Mixed_Meadow.obj", flowersRoot.transform, new Vector3(-10.2f, 0.40f, -15.0f), Quaternion.Euler(0, 40f, 0), Vector3.one, flMats);
            InstantiateModel("Wildflowers_Buttercup_Cluster.obj", flowersRoot.transform, new Vector3(-10.5f, 0.40f, -8.0f), Quaternion.Euler(0, 20f, 0), Vector3.one, flMats);
            InstantiateModel("Wildflowers_Daisy_Cluster.obj", flowersRoot.transform, new Vector3(-10.3f, 0.40f, -1.0f), Quaternion.Euler(0, 80f, 0), Vector3.one, flMats);
            InstantiateModel("Wildflowers_Gentian_Cluster.obj", flowersRoot.transform, new Vector3(-10.6f, 0.42f, 6.0f), Quaternion.Euler(0, 100f, 0), Vector3.one, flMats);
            InstantiateModel("Wildflowers_Mixed_Meadow.obj", flowersRoot.transform, new Vector3(-11.0f, 0.44f, 13.0f), Quaternion.Euler(0, 50f, 0), Vector3.one, flMats);
            InstantiateModel("Wildflowers_Buttercup_Cluster.obj", flowersRoot.transform, new Vector3(-11.5f, 0.46f, 21.0f), Quaternion.Euler(0, 120f, 0), Vector3.one, flMats);
            InstantiateModel("Wildflowers_Daisy_Cluster.obj", flowersRoot.transform, new Vector3(-12.2f, 0.48f, 31.0f), Quaternion.Euler(0, 70f, 0), Vector3.one, flMats);
            InstantiateModel("Wildflowers_Gentian_Cluster.obj", flowersRoot.transform, new Vector3(-13.0f, 0.50f, 42.0f), Quaternion.Euler(0, 110f, 0), Vector3.one, flMats);

            // Yurt encampment meadow clusters
            InstantiateModel("Wildflowers_Daisy_Cluster.obj", flowersRoot.transform, new Vector3(-22.5f, 0.45f, -11.5f), Quaternion.Euler(0, 35f, 0), Vector3.one, flMats);
            InstantiateModel("Wildflowers_Mixed_Meadow.obj", flowersRoot.transform, new Vector3(-24.0f, 0.48f, 2.0f), Quaternion.Euler(0, 65f, 0), Vector3.one, flMats);
            InstantiateModel("Wildflowers_Buttercup_Cluster.obj", flowersRoot.transform, new Vector3(-31.5f, 0.52f, 4.5f), Quaternion.Euler(0, 140f, 0), Vector3.one, flMats);
            InstantiateModel("Wildflowers_Gentian_Cluster.obj", flowersRoot.transform, new Vector3(-26.0f, 0.48f, 10.0f), Quaternion.Euler(0, 95f, 0), Vector3.one, flMats);

            // Right fence curve clusters
            InstantiateModel("Wildflowers_Buttercup_Cluster.obj", flowersRoot.transform, new Vector3(12.5f, 0.45f, 12.0f), Quaternion.Euler(0, 25f, 0), Vector3.one, flMats);
            InstantiateModel("Wildflowers_Mixed_Meadow.obj", flowersRoot.transform, new Vector3(15.0f, 0.50f, 22.0f), Quaternion.Euler(0, 85f, 0), Vector3.one, flMats);
            InstantiateModel("Wildflowers_Daisy_Cluster.obj", flowersRoot.transform, new Vector3(18.5f, 0.55f, 33.0f), Quaternion.Euler(0, 130f, 0), Vector3.one, flMats);
            InstantiateModel("Wildflowers_Gentian_Cluster.obj", flowersRoot.transform, new Vector3(22.0f, 0.60f, 45.0f), Quaternion.Euler(0, 45f, 0), Vector3.one, flMats);
            InstantiateModel("Wildflowers_Buttercup_Cluster.obj", flowersRoot.transform, new Vector3(26.5f, 0.65f, 58.0f), Quaternion.Euler(0, 90f, 0), Vector3.one, flMats);
            InstantiateModel("Wildflowers_Mixed_Meadow.obj", flowersRoot.transform, new Vector3(32.0f, 0.70f, 72.0f), Quaternion.Euler(0, 115f, 0), Vector3.one, flMats);

            // ==========================================
            // 6. FOREGROUND DETAILS (Low Natural Boulders)
            // ==========================================
            GameObject detailRoot = new GameObject("--- FOREGROUND DETAILS ---");
            Material[] stoneMats = (stoneMat != null) ? new Material[] { stoneMat } : null;

            Vector3[] boulderPos = new Vector3[]
            {
                new Vector3(17.5f, 0.40f, -15.5f), // Low natural granite stone tucked in grass at right frame edge
                new Vector3(19.2f, 0.30f, -18.0f), // Small companion boulder
                new Vector3(-19.0f, 0.38f, 4.0f),  // Subtle stone across meadow near yurts
                new Vector3(38.0f, 0.55f, 32.0f)   // Distant steppe boulder along the outer bend
            };
            Vector3[] boulderScales = new Vector3[]
            {
                new Vector3(0.70f, 0.35f, 0.65f),
                new Vector3(0.55f, 0.28f, 0.50f),
                new Vector3(0.60f, 0.32f, 0.55f),
                new Vector3(0.75f, 0.42f, 0.70f)
            };
            Quaternion[] boulderRots = new Quaternion[]
            {
                Quaternion.Euler(-5f, 35f, 5f),
                Quaternion.Euler(10f, 110f, -5f),
                Quaternion.Euler(0f, 45f, 0f),
                Quaternion.Euler(0f, 120f, 0f)
            };

            for (int i = 0; i < boulderPos.Length; i++)
            {
                var b = InstantiateModel("Steppe_Boulder.obj", detailRoot.transform, boulderPos[i], boulderRots[i], boulderScales[i], stoneMats);
                if (b != null) b.name = $"Steppe Boulder {i + 1}";
            }

            // ==========================================
            // 7. LIGHTING & ATMOSPHERE ROOT
            // ==========================================
            GameObject lightRoot = new GameObject("--- LIGHTING & ATMOSPHERE ---");

            // Warm Morning Sun (Directional Light)
            GameObject sunGo = new GameObject("Directional Light (Tian Shan Sun)");
            sunGo.transform.SetParent(lightRoot.transform, false);
            sunGo.transform.position = new Vector3(0f, 40f, 0f);
            sunGo.transform.rotation = Quaternion.Euler(32f, 45f, 0f);

            Light sunLight = sunGo.AddComponent<Light>();
            sunLight.type = LightType.Directional;
            sunLight.color = new Color(1.0f, 0.96f, 0.90f);
            sunLight.intensity = 1.35f;
            sunLight.shadows = LightShadows.Soft;
            var uLightData = sunGo.AddComponent<UniversalAdditionalLightData>();
            uLightData.usePipelineSettings = true;

            // Procedural Skybox Material
            Shader skyShader = Shader.Find("Skybox/Procedural");
            if (skyShader != null)
            {
                Material skyMat = new Material(skyShader);
                skyMat.name = "M_Skybox_Procedural";
                skyMat.SetFloat("_SunDisk", 2);
                skyMat.SetFloat("_SunSize", 0.045f);
                skyMat.SetFloat("_SunSizeConvergence", 5f);
                skyMat.SetFloat("_AtmosphereThickness", 1.05f);
                skyMat.SetColor("_SkyTint", new Color(0.55f, 0.75f, 1.0f));
                skyMat.SetColor("_GroundColor", new Color(0.35f, 0.55f, 0.28f));
                skyMat.SetFloat("_Exposure", 1.3f);
                RenderSettings.skybox = skyMat;
            }

            // Atmospheric Settings: Soft blue sky ambient fill, warm ground bounce
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.52f, 0.72f, 0.95f);
            RenderSettings.ambientEquatorColor = new Color(0.82f, 0.88f, 0.95f);
            RenderSettings.ambientGroundColor = new Color(0.38f, 0.52f, 0.26f);

            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(0.70f, 0.80f, 0.92f);
            RenderSettings.fogStartDistance = 350f;
            RenderSettings.fogEndDistance = 2600f;

            // Global Volume Post-Processing
            GameObject volumeGo = new GameObject("Global Volume");
            volumeGo.transform.SetParent(lightRoot.transform, false);
            Volume vol = volumeGo.AddComponent<Volume>();
            vol.isGlobal = true;

            string profilePath = $"{SettingsDir}/KyrgyzHorseRace_VolumeProfile.asset";
            VolumeProfile profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(profilePath);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, profilePath);
            }

            if (!profile.Has<Tonemapping>())
            {
                Tonemapping tone = profile.Add<Tonemapping>(true);
                tone.mode.Override(TonemappingMode.ACES);
            }
            if (!profile.Has<Bloom>())
            {
                Bloom bloom = profile.Add<Bloom>(true);
                bloom.threshold.Override(1.05f);
                bloom.intensity.Override(0.22f);
            }
            if (!profile.Has<ColorAdjustments>())
            {
                ColorAdjustments colorAdj = profile.Add<ColorAdjustments>(true);
                colorAdj.contrast.Override(18f);
                colorAdj.saturation.Override(15f);
            }

            EditorUtility.SetDirty(profile);
            vol.sharedProfile = profile;

            // ==========================================
            // 8. CAMERAS ROOT
            // ==========================================
            GameObject camRoot = new GameObject("--- CAMERAS ---");

            GameObject camGo = new GameObject("Main Camera");
            camGo.transform.SetParent(camRoot.transform, false);
            camGo.tag = "MainCamera";

            camGo.transform.position = new Vector3(14.0f, 2.7f, -22.0f);
            camGo.transform.rotation = Quaternion.Euler(5.2f, -23.5f, 0f);

            Camera cam = camGo.AddComponent<Camera>();
            cam.fieldOfView = 48f;
            cam.nearClipPlane = 0.3f;
            cam.farClipPlane = 3200f;
            cam.clearFlags = CameraClearFlags.Skybox;

            camGo.AddComponent<AudioListener>();

            var uCamData = camGo.AddComponent<UniversalAdditionalCameraData>();
            uCamData.renderPostProcessing = true;

            camGo.AddComponent<CinematicCameraPreview>();

            // Save Scene
            EditorSceneManager.SaveScene(scene, ScenePath);
        }
    }
}
