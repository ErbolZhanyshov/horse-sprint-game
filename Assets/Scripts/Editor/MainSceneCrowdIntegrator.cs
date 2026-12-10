using System;
using System.IO;
using System.Collections.Generic;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;

namespace KyrgyzHorseRace.Crowd.Editor
{
    // [InitializeOnLoad]
    public static class MainSceneCrowdIntegrator
    {
        private const string LogPath = "/Users/bozui/.gemini/antigravity/brain/e7375dc7-05ee-467b-ad44-e6853d0d9efb/scratch/crowd_integration_log.txt";
        private const string ArtifactDir = "/Users/bozui/.gemini/antigravity/brain/e7375dc7-05ee-467b-ad44-e6853d0d9efb";
        private const string MainScenePath = "Assets/Scenes/KyrgyzHorseRace.unity";
        private const string TriggerFile = "/Users/bozui/.gemini/antigravity/brain/e7375dc7-05ee-467b-ad44-e6853d0d9efb/scratch/trigger_integrate.flag";

        static MainSceneCrowdIntegrator()
        {
            EditorApplication.delayCall += () =>
            {
                if (File.Exists(TriggerFile))
                {
                    try { File.Delete(TriggerFile); } catch {}
                    IntegrateCrowdIntoMainScene();
                }
            };
        }

        [MenuItem("KyrgyzHorseRace/Crowd/Integrate Crowd Into Main Scene", priority = 1)]
        public static void IntegrateCrowdIntoMainScene()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(LogPath));
            using (var sw = new StreamWriter(LogPath, false))
            {
                sw.WriteLine($"[{DateTime.Now}] Starting Main Scene Crowd Integration (Dense Event Atmosphere, 150+ Spectators)...");
                try
                {
                    // 1. Open KyrgyzHorseRace scene
                    sw.WriteLine($"Opening scene: {MainScenePath}");
                    var scene = EditorSceneManager.OpenScene(MainScenePath, OpenSceneMode.Single);
                    if (!scene.IsValid())
                    {
                        sw.WriteLine("ERROR: Scene is not valid!");
                        return;
                    }

                    // 2. Locate or remove old spectator roots
                    var roots = scene.GetRootGameObjects();
                    foreach (var r in roots)
                    {
                        if (r.name.Contains("SPECTATORS") || r.name == "Crowd" || r.name == "Spectators_Crowd")
                        {
                            sw.WriteLine($"Removing existing crowd root: '{r.name}'");
                            GameObject.DestroyImmediate(r);
                        }
                    }

                    // 3. Find Landscape collider for grounding
                    Collider terrainCol = null;
                    var landscapeGo = GameObject.Find("Kyrgyz Steppe Landscape");
                    if (landscapeGo != null)
                    {
                        terrainCol = landscapeGo.GetComponent<Collider>();
                        if (terrainCol == null)
                        {
                            terrainCol = landscapeGo.GetComponentInChildren<Collider>();
                        }
                        sw.WriteLine($"Found landscape collider: {terrainCol != null} (name={landscapeGo.name})");
                    }
                    else
                    {
                        var allCols = GameObject.FindObjectsByType<Collider>(FindObjectsSortMode.None);
                        foreach (var c in allCols)
                        {
                            if (c.name.Contains("Steppe") || c.name.Contains("Landscape"))
                            {
                                terrainCol = c;
                                sw.WriteLine($"Using fallback terrain collider: {c.name}");
                                break;
                            }
                        }
                    }

                    // 4. Load all spectator prefabs
                    var prefabs = LoadSpectatorPrefabs(sw);
                    if (prefabs.Count == 0)
                    {
                        sw.WriteLine("ERROR: No spectator prefabs found in Assets/Crowd/Prefabs!");
                        return;
                    }

                    // 5. Create Root Object
                    GameObject crowdRoot = new GameObject("--- SPECTATORS (INTEGRATED CROWD) ---");
                    Undo.RegisterCreatedObjectUndo(crowdRoot, "Integrate Spectators");

                    // Sub-groups
                    var groupStart = new GameObject("01_Start_Gate_Festival_Crowd");
                    groupStart.transform.SetParent(crowdRoot.transform, false);

                    var groupLeftRail = new GameObject("02_Left_Track_Rail_Spectators");
                    groupLeftRail.transform.SetParent(crowdRoot.transform, false);

                    var groupRightRail = new GameObject("03_Right_Track_Rail_Spectators");
                    groupRightRail.transform.SetParent(crowdRoot.transform, false);

                    var groupVillage = new GameObject("04_Boz_Uy_Village_Encampment_Spectators");
                    groupVillage.transform.SetParent(crowdRoot.transform, false);

                    var groupHillside = new GameObject("05_Hillside_Overlook_Spectators");
                    groupHillside.transform.SetParent(crowdRoot.transform, false);

                    var groupFinish = new GameObject("06_Finish_Line_Climax_Crowd");
                    groupFinish.transform.SetParent(crowdRoot.transform, false);

                    var rng = new System.Random(104729);
                    int totalPlaced = 0;
                    int prefabCounter = 0;

                    // Prefab categorization for intelligent variation
                    var wavingPrefabs = new List<GameObject>();
                    var attentivePrefabs = new List<GameObject>();
                    var casualPrefabs = new List<GameObject>();
                    var allPrefabs = new List<GameObject>(prefabs);

                    foreach (var p in prefabs)
                    {
                        string pName = p.name;
                        if (pName.Contains("Waving") || pName.Contains("LookingUp")) wavingPrefabs.Add(p);
                        else if (pName.Contains("Standing") || pName.Contains("CoveringEyes") || pName.Contains("Hips")) attentivePrefabs.Add(p);
                        else casualPrefabs.Add(p);
                    }

                    Func<string, GameObject> getPrefab = (type) =>
                    {
                        GameObject selected = null;
                        if (type == "Waving" && wavingPrefabs.Count > 0)
                        {
                            selected = wavingPrefabs[prefabCounter % wavingPrefabs.Count];
                        }
                        else if (type == "Attentive" && attentivePrefabs.Count > 0)
                        {
                            selected = attentivePrefabs[prefabCounter % attentivePrefabs.Count];
                        }
                        else if (type == "Casual" && casualPrefabs.Count > 0)
                        {
                            selected = casualPrefabs[prefabCounter % casualPrefabs.Count];
                        }
                        else
                        {
                            selected = allPrefabs[prefabCounter % allPrefabs.Count];
                        }
                        prefabCounter++;
                        return selected;
                    };

                    // Accurate, calibrated placement action (CHARACTER SCALE UNTOUCHED)
                    Action<GameObject, Vector3, Vector3, Transform, string> placeSpectator = 
                        (prefab, targetPos, lookAtTarget, parentGroup, desc) =>
                    {
                        if (prefab == null) return;
                        var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parentGroup);
                        
                        // Ground elevation
                        float groundY = SampleTerrainHeight(targetPos, terrainCol);
                        Vector3 finalPos = new Vector3(targetPos.x, groundY, targetPos.z);
                        inst.transform.position = finalPos;

                        // Calibrated realistic human proportions (UNTOUCHED)
                        bool isFemale = prefab.name.Contains("Female") || prefab.name.Contains("Woman");
                        float targetHeight = isFemale ? (1.64f + (float)rng.NextDouble() * 0.08f) 
                                                      : (1.74f + (float)rng.NextDouble() * 0.09f);

                        bool isPosed = prefab.name.Contains("Standing") || prefab.name.Contains("LookingUp") ||
                                       prefab.name.Contains("Waving") || prefab.name.Contains("CoveringEyes") ||
                                       prefab.name.Contains("Hips");

                        float calibratedBaseScale = GetCalibratedBaseScale(prefab.name);
                        float scaleFactor = calibratedBaseScale * (targetHeight / 1.75f);

                        Quaternion baseRot = isPosed ? Quaternion.Euler(-90f, 0f, 0f) : Quaternion.identity;
                        inst.transform.localScale = Vector3.one * scaleFactor;

                        // Orientation facing track / target with natural yaw jitter
                        Vector3 lookDir = lookAtTarget - finalPos;
                        lookDir.y = 0;
                        if (lookDir.sqrMagnitude < 0.001f) lookDir = Vector3.forward;
                        lookDir.Normalize();

                        float baseYaw = Mathf.Atan2(lookDir.x, lookDir.z) * Mathf.Rad2Deg;
                        float yawJitter = (float)(rng.NextDouble() * 16.0 - 8.0);
                        float finalYaw = baseYaw + yawJitter;

                        if (isPosed)
                        {
                            inst.transform.rotation = baseRot * Quaternion.Euler(0f, 0f, -finalYaw);
                        }
                        else
                        {
                            inst.transform.rotation = Quaternion.Euler(0f, finalYaw, 0f);
                        }

                        inst.name = $"Spectator_{totalPlaced + 1}_{prefab.name}_{desc}";
                        totalPlaced++;
                    };

                    // Cohesive group generator: spawns 2 to 8 people in natural staggered rows behind the fence
                    Action<float, bool, int, string, Transform> placeRailCluster = (zCenter, isLeft, count, mood, parent) =>
                    {
                        Vector3 trackCenter = GetTrackCenter(zCenter);
                        Vector3 right = GetTrackRight(zCenter);
                        Vector3 fwd = GetTrackForward(zCenter);
                        float sideSign = isLeft ? -1f : 1f;

                        // Divide group into staggered rows
                        int frontCount = Mathf.Min(count, count <= 4 ? count : (count <= 6 ? 3 : 4));
                        int backCount = Mathf.Min(count - frontCount, 3);
                        int thirdCount = count - frontCount - backCount;

                        int placedInCluster = 0;

                        Action<int, float, float> spawnRow = (rowCount, baseDist, trackOffsetSpan) =>
                        {
                            for (int r = 0; r < rowCount; r++)
                            {
                                float norm = rowCount == 1 ? 0f : ((float)r / (rowCount - 1) - 0.5f);
                                float alongOffset = norm * trackOffsetSpan + (float)(rng.NextDouble() * 0.25f - 0.12f);
                                float dist = baseDist + (float)(rng.NextDouble() * 0.35f);

                                Vector3 pos = trackCenter + right * (sideSign * dist) + fwd * alongOffset;
                                Vector3 look = trackCenter + fwd * (alongOffset * 0.4f + (float)rng.NextDouble() * 1.5f);

                                string prefType = mood;
                                if (mood.Contains("Cheer") || mood.Contains("Waving"))
                                {
                                    prefType = (placedInCluster % 2 == 0) ? "Waving" : "Attentive";
                                }
                                else
                                {
                                    prefType = (placedInCluster % 3 == 0) ? "Casual" : ((placedInCluster % 3 == 1) ? "Attentive" : "Casual");
                                }

                                placeSpectator(getPrefab(prefType), pos, look, parent, $"{(isLeft ? "L" : "R")}_Z{zCenter:F0}_P{placedInCluster + 1}");
                                placedInCluster++;
                            }
                        };

                        // Front row: 10.85m to 11.2m
                        float frontSpan = (frontCount - 1) * 0.95f;
                        spawnRow(frontCount, 10.9f, frontSpan);

                        // Second row: 12.25m to 12.6m
                        if (backCount > 0)
                        {
                            float backSpan = (backCount - 1) * 1.05f;
                            spawnRow(backCount, 12.3f, backSpan);
                        }

                        // Third row: 13.35m to 13.6m (for large 7-8 person event groups)
                        if (thirdCount > 0)
                        {
                            float thirdSpan = (thirdCount - 1) * 1.15f;
                            spawnRow(thirdCount, 13.4f, thirdSpan);
                        }
                    };

                    // ---------------------------------------------------------
                    // A. LEFT TRACK RAIL SPECTATORS (Organic clusters, z = -12 to 140)
                    // ---------------------------------------------------------
                    sw.WriteLine("\n--- Placing Left Rail Clustered Spectators ---");
                    // Pre-start area
                    placeRailCluster(-12f, true, 3, "Attentive", groupLeftRail.transform);
                    placeRailCluster(-6f, true, 4, "StartCheer", groupLeftRail.transform);

                    // Start Gate Left Wing (Lively festival gathering of 4-8 people)
                    placeRailCluster(-1f, true, 7, "Waving", groupStart.transform);
                    placeRailCluster(5f, true, 5, "StartCheer", groupStart.transform);

                    // Continuous course clusters with natural 5-9m breathers (no isolated lone models)
                    float[] leftClusterZs = new float[] { 14f, 24f, 34f, 46f, 58f, 70f, 82f, 94f, 104f };
                    int[] leftClusterCounts = new int[] { 4, 4, 4, 4, 4, 4, 4, 4, 4 };
                    for (int i = 0; i < leftClusterZs.Length; i++)
                    {
                        placeRailCluster(leftClusterZs[i], true, leftClusterCounts[i], "Casual", groupLeftRail.transform);
                    }

                    // Finish Approach & Finish Gate (Left Wing)
                    placeRailCluster(113f, true, 5, "StartCheer", groupFinish.transform);
                    placeRailCluster(119f, true, 7, "Waving", groupFinish.transform);
                    placeRailCluster(125f, true, 5, "StartCheer", groupFinish.transform);
                    placeRailCluster(135f, true, 3, "Attentive", groupLeftRail.transform);

                    // ---------------------------------------------------------
                    // B. RIGHT TRACK RAIL SPECTATORS (Organic clusters, z = 3.5 to 140)
                    // NOTE: Kept z < 2.5m completely clear so Gameplay Camera at (14, 2.7, -22) has an unobstructed foreground!
                    // ---------------------------------------------------------
                    sw.WriteLine("\n--- Placing Right Rail Clustered Spectators ---");
                    // Start Gate Right Wing (Starts at z = 3.5m, tucked behind start gate pillar, 4-8 people groups)
                    placeRailCluster(3.5f, false, 6, "Waving", groupStart.transform);
                    placeRailCluster(9.0f, false, 4, "StartCheer", groupStart.transform);

                    // Continuous course clusters along right curve
                    float[] rightClusterZs = new float[] { 18f, 28f, 38f, 50f, 62f, 74f, 86f, 98f, 108f };
                    int[] rightClusterCounts = new int[] { 4, 4, 4, 4, 4, 4, 4, 4, 4 };
                    for (int i = 0; i < rightClusterZs.Length; i++)
                    {
                        placeRailCluster(rightClusterZs[i], false, rightClusterCounts[i], "Casual", groupRightRail.transform);
                    }

                    // Finish Approach & Finish Gate (Right Wing)
                    placeRailCluster(114f, false, 5, "StartCheer", groupFinish.transform);
                    placeRailCluster(119f, false, 7, "Waving", groupFinish.transform);
                    placeRailCluster(125f, false, 5, "StartCheer", groupFinish.transform);
                    placeRailCluster(135f, false, 3, "Attentive", groupRightRail.transform);

                    // ---------------------------------------------------------
                    // C. BOZ ÜY VILLAGE ENCAMPMENT SPECTATORS (Groups of 4)
                    // ---------------------------------------------------------
                    sw.WriteLine("\n--- Placing Village Encampment Spectators ---");
                    // Picnic Table 1 (-20, 0.6, -10)
                    Vector3 table1 = new Vector3(-20f, 0f, -10f);
                    placeSpectator(getPrefab("Casual"), table1 + new Vector3(-1.4f, 0, 0.4f), table1, groupVillage.transform, "Table1_GuestA");
                    placeSpectator(getPrefab("Casual"), table1 + new Vector3(1.3f, 0, -0.4f), table1, groupVillage.transform, "Table1_GuestB");
                    placeSpectator(getPrefab("Attentive"), table1 + new Vector3(0.2f, 0, 1.5f), GetTrackCenter(-10f), groupVillage.transform, "Table1_WatcherA");
                    placeSpectator(getPrefab("Casual"), table1 + new Vector3(-0.3f, 0, -1.4f), table1, groupVillage.transform, "Table1_WatcherB");

                    // Picnic Table 2 (-18, 0.6, 8)
                    Vector3 table2 = new Vector3(-18f, 0f, 8f);
                    placeSpectator(getPrefab("Casual"), table2 + new Vector3(-1.3f, 0, -0.4f), table2, groupVillage.transform, "Table2_GuestA");
                    placeSpectator(getPrefab("Attentive"), table2 + new Vector3(1.3f, 0, 0.4f), GetTrackCenter(8f), groupVillage.transform, "Table2_GuestB");
                    placeSpectator(getPrefab("Casual"), table2 + new Vector3(0.2f, 0, 1.4f), GetTrackCenter(8f), groupVillage.transform, "Table2_WatcherA");
                    placeSpectator(getPrefab("Casual"), table2 + new Vector3(-0.4f, 0, 1.2f), table2, groupVillage.transform, "Table2_WatcherB");

                    // Campfire with Kazan (-19, 0.65, -2)
                    Vector3 fire = new Vector3(-19f, 0f, -2f);
                    placeSpectator(getPrefab("Casual"), fire + new Vector3(1.3f, 0, 0.8f), fire, groupVillage.transform, "Fire_CookA");
                    placeSpectator(getPrefab("Casual"), fire + new Vector3(-1.2f, 0, -0.9f), fire, groupVillage.transform, "Fire_CookB");
                    placeSpectator(getPrefab("Attentive"), fire + new Vector3(0.6f, 0, -1.4f), GetTrackCenter(-2f), groupVillage.transform, "Fire_WatcherA");
                    placeSpectator(getPrefab("Casual"), fire + new Vector3(-0.7f, 0, 1.3f), fire, groupVillage.transform, "Fire_WatcherB");

                    // Khan Boz Üy Chieftain Yurt entrance (-28, 0.75, 6)
                    Vector3 khanEntrance = new Vector3(-25.5f, 0f, 4.5f);
                    placeSpectator(getPrefab("Attentive"), khanEntrance + new Vector3(-1.0f, 0, 0.6f), GetTrackCenter(5f), groupVillage.transform, "Khan_AksakalA");
                    placeSpectator(getPrefab("Attentive"), khanEntrance + new Vector3(0.9f, 0, -0.5f), GetTrackCenter(5f), groupVillage.transform, "Khan_AksakalB");
                    placeSpectator(getPrefab("Casual"), khanEntrance + new Vector3(1.7f, 0, 1.3f), GetTrackCenter(5f), groupVillage.transform, "Khan_GuestA");
                    placeSpectator(getPrefab("Casual"), khanEntrance + new Vector3(-1.8f, 0, -0.4f), GetTrackCenter(5f), groupVillage.transform, "Khan_GuestB");

                    // ---------------------------------------------------------
                    // D. HILLSIDE OVERLOOK SPECTATORS (Groups of 3)
                    // ---------------------------------------------------------
                    sw.WriteLine("\n--- Placing Hillside Overlook Spectators ---");
                    // Hillside yurt 1: (32, 40)
                    placeSpectator(getPrefab("Attentive"), new Vector3(28.8f, 0, 37.5f), GetTrackCenter(40f), groupHillside.transform, "Hillside_Yurt1_A");
                    placeSpectator(getPrefab("Casual"), new Vector3(30.2f, 0, 41.5f), GetTrackCenter(42f), groupHillside.transform, "Hillside_Yurt1_B");
                    placeSpectator(getPrefab("Casual"), new Vector3(31.5f, 0, 38.8f), GetTrackCenter(41f), groupHillside.transform, "Hillside_Yurt1_C");

                    // Hillside yurt 2: (36, 55)
                    placeSpectator(getPrefab("Attentive"), new Vector3(33.2f, 0, 51.5f), GetTrackCenter(55f), groupHillside.transform, "Hillside_Yurt2_A");
                    placeSpectator(getPrefab("Waving"), new Vector3(35.0f, 0, 56.5f), GetTrackCenter(58f), groupHillside.transform, "Hillside_Yurt2_B");
                    placeSpectator(getPrefab("Casual"), new Vector3(36.1f, 0, 53.0f), GetTrackCenter(56f), groupHillside.transform, "Hillside_Yurt2_C");

                    // Hillside yurt 3: (48, 75)
                    placeSpectator(getPrefab("Casual"), new Vector3(44.8f, 0, 71.5f), GetTrackCenter(75f), groupHillside.transform, "Hillside_Yurt3_A");
                    placeSpectator(getPrefab("Attentive"), new Vector3(46.5f, 0, 76.5f), GetTrackCenter(76f), groupHillside.transform, "Hillside_Yurt3_B");
                    placeSpectator(getPrefab("Casual"), new Vector3(47.8f, 0, 73.0f), GetTrackCenter(75f), groupHillside.transform, "Hillside_Yurt3_C");

                    // Natural vantage boulder at (38, 32)
                    placeSpectator(getPrefab("Waving"), new Vector3(36.2f, 0, 30.5f), GetTrackCenter(32f), groupHillside.transform, "Hillside_Boulder_WatcherA");
                    placeSpectator(getPrefab("Attentive"), new Vector3(37.5f, 0, 32.5f), GetTrackCenter(32f), groupHillside.transform, "Hillside_Boulder_WatcherB");
                    placeSpectator(getPrefab("Casual"), new Vector3(38.6f, 0, 30.8f), GetTrackCenter(32f), groupHillside.transform, "Hillside_Boulder_WatcherC");

                    sw.WriteLine($"\nSuccessfully placed {totalPlaced} spectators in cohesive event groups with calibrated scale!");

                    // 6. Save modified scene
                    EditorSceneManager.MarkSceneDirty(scene);
                    bool saved = EditorSceneManager.SaveScene(scene);
                    sw.WriteLine($"Scene saved: {saved}");

                    // 7. Visual Verification Screenshots
                    CaptureAllVerificationViews(sw);

                    sw.WriteLine($"[{DateTime.Now}] Final Crowd Density Adjustment completed successfully!");
                    Debug.Log($"<color=#4CAF50><b>[MainSceneCrowdIntegrator] Successfully integrated {totalPlaced} spectators into KyrgyzHorseRace!</b></color>");
                }
                catch (Exception ex)
                {
                    sw.WriteLine($"ERROR: {ex.Message}\n{ex.StackTrace}");
                    Debug.LogError($"[MainSceneCrowdIntegrator] Error: {ex}");
                }
            }
        }

        private static float GetCalibratedBaseScale(string prefabName)
        {
            // Exact calibrated factor to yield 1.75m adult human height (CHARACTER SCALE UNTOUCHED)
            if (prefabName.Contains("Alternative")) return 0.3693f;
            if (prefabName.Contains("Female_Casual")) return 0.3692f;
            if (prefabName.Contains("Female_Dress")) return 0.3667f;
            if (prefabName.Contains("Female_TankTop")) return 0.3667f;
            if (prefabName.Contains("Male_Casual")) return 0.3550f;
            if (prefabName.Contains("Male_LongSleeve")) return 0.3550f;
            if (prefabName.Contains("Male_Shirt")) return 0.3550f;
            if (prefabName.Contains("Male_Suit")) return 0.3550f;

            // Posed models
            if (prefabName.Contains("Female_LookingUp")) return 48.73f;
            if (prefabName.Contains("Female_Standing_CoveringEyes")) return 46.45f;
            if (prefabName.Contains("Female_Standing_Hips")) return 47.00f;
            if (prefabName.Contains("Female_Standing")) return 47.28f;
            if (prefabName.Contains("Woman_Standing_Waving")) return 48.73f;

            if (prefabName.Contains("Male_LookingUp")) return 47.48f;
            if (prefabName.Contains("Male_Standing_CoveringEyes")) return 45.41f;
            if (prefabName.Contains("Male_Standing_Hips")) return 45.81f;
            if (prefabName.Contains("Male_Standing_Waving")) return 45.88f;
            if (prefabName.Contains("Male_Standing")) return 45.67f;

            return prefabName.Contains("Standing") ? 46.5f : 0.360f;
        }

        private static List<GameObject> LoadSpectatorPrefabs(StreamWriter sw)
        {
            var list = new List<GameObject>();
            var prefabsPaths = Directory.GetFiles("Assets/Crowd/Prefabs", "*.prefab");
            Array.Sort(prefabsPaths);

            foreach (var p in prefabsPaths)
            {
                var go = AssetDatabase.LoadAssetAtPath<GameObject>(p);
                if (go != null) list.Add(go);
            }
            sw.WriteLine($"Loaded {list.Count} unique spectator prefabs from Assets/Crowd/Prefabs/");
            return list;
        }

        public static Vector3 GetTrackCenter(float z)
        {
            float xTrack;
            if (z < 0f)
            {
                xTrack = (z / 40.0f) * -12.0f;
            }
            else
            {
                float tz = z / 180.0f;
                xTrack = Mathf.Pow(tz, 1.25f) * 78.0f;
            }
            return new Vector3(xTrack, 0f, z);
        }

        public static float GetTrackAngle(float z)
        {
            if (z < 0f)
            {
                return Mathf.Atan2(12.0f, 40.0f) * Mathf.Rad2Deg;
            }
            else
            {
                float tz = z / 180.0f;
                float dX = 1.25f * Mathf.Pow(tz, 0.25f) * (78.0f / 180.0f);
                return Mathf.Atan2(dX, 1.0f) * Mathf.Rad2Deg;
            }
        }

        public static Vector3 GetTrackForward(float z)
        {
            float angle = GetTrackAngle(z);
            return Quaternion.Euler(0, angle, 0) * Vector3.forward;
        }

        public static Vector3 GetTrackRight(float z)
        {
            return Vector3.Cross(Vector3.up, GetTrackForward(z)).normalized;
        }

        private static float SampleTerrainHeight(Vector3 pos, Collider terrainCol)
        {
            Ray ray = new Ray(new Vector3(pos.x, 150f, pos.z), Vector3.down);
            RaycastHit hit;

            if (terrainCol != null && terrainCol.Raycast(ray, out hit, 300f))
            {
                return hit.point.y;
            }

            if (Physics.Raycast(ray, out hit, 300f))
            {
                return hit.point.y;
            }

            float tz = Mathf.Clamp01((pos.z + 28f) / 188f);
            float baseElevation = Mathf.Lerp(0.40f, 0.85f, tz);
            return baseElevation;
        }

        private static void CaptureAllVerificationViews(StreamWriter sw)
        {
            sw.WriteLine("\n--- Capturing Verification Screenshots (Including Gameplay Camera) ---");
            Directory.CreateDirectory(ArtifactDir);

            int width = 1600;
            int height = 900;
            var rt = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32);

            // 1. Primary Gameplay Camera in the scene
            var gameCamGo = GameObject.Find("Main Camera");
            if (gameCamGo != null)
            {
                var gameCam = gameCamGo.GetComponent<Camera>();
                if (gameCam != null)
                {
                    gameCam.targetTexture = rt;
                    RenderTexture.active = rt;
                    gameCam.Render();

                    var tex = new Texture2D(width, height, TextureFormat.RGB24, false);
                    tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                    tex.Apply();

                    byte[] bytes = tex.EncodeToPNG();
                    string outPath = Path.Combine(ArtifactDir, "gameplay_camera_final_density.png");
                    File.WriteAllBytes(outPath, bytes);

                    RenderTexture.active = null;
                    gameCam.targetTexture = null;
                    GameObject.DestroyImmediate(tex);

                    sw.WriteLine($"Saved PRIMARY GAMEPLAY CAMERA view: gameplay_camera_final_density.png ({bytes.Length / 1024} KB)");
                }
            }

            // 2. Auxiliary multi-angle verification cameras
            var camGo = new GameObject("__SpectatorVerificationCamera__");
            var cam = camGo.AddComponent<Camera>();
            cam.fieldOfView = 56f;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 6000f;

            var shots = new (string name, Vector3 pos, Vector3 target, float fov)[]
            {
                ("final_crowd_start_gate.png", new Vector3(0.0f, 2.2f, -18.0f), new Vector3(0.0f, 1.8f, 6.0f), 52f),
                ("final_crowd_track_rail.png", new Vector3(5.5f, 1.8f, -4.0f), new Vector3(-11.0f, 1.5f, 4.0f), 48f),
                ("final_crowd_mid_curve.png", new Vector3(4.0f, 3.4f, 18.0f), new Vector3(26.0f, 1.6f, 70.0f), 56f),
                ("final_crowd_finish_gate.png", new Vector3(38.0f, 2.5f, 105.0f), new Vector3(45.5f, 2.0f, 122.0f), 54f),
                ("final_crowd_grand_panorama.png", new Vector3(-25.0f, 16.0f, 30.0f), new Vector3(25.0f, 1.0f, 65.0f), 65f)
            };

            foreach (var shot in shots)
            {
                camGo.transform.position = shot.pos;
                camGo.transform.LookAt(shot.target);
                cam.fieldOfView = shot.fov;
                cam.targetTexture = rt;

                RenderTexture.active = rt;
                cam.Render();

                var tex = new Texture2D(width, height, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                tex.Apply();

                byte[] bytes = tex.EncodeToPNG();
                string outPath = Path.Combine(ArtifactDir, shot.name);
                File.WriteAllBytes(outPath, bytes);

                RenderTexture.active = null;
                cam.targetTexture = null;
                GameObject.DestroyImmediate(tex);

                sw.WriteLine($"Saved verification screenshot: {shot.name} ({bytes.Length / 1024} KB)");
            }

            rt.Release();
            GameObject.DestroyImmediate(rt);
            GameObject.DestroyImmediate(camGo);
        }
    }
}
