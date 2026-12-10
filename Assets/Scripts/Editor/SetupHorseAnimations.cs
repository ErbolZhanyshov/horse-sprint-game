using UnityEngine;
using UnityEditor;

namespace KyrgyzHorseRace.Editor
{
    public static class SetupHorseAnimations
    {
        [MenuItem("KyrgyzHorseRace/Configure Horse Rig & Animations")]
        public static void Configure()
        {
            string modelPath = "Assets/Horse/Model/Horse.FBX";
            string[] animPaths = new string[]
            {
                "Assets/Horse/Animation/Horse_Idle.fbx",
                "Assets/Horse/Animation/Horse_Walk.fbx",
                "Assets/Horse/Animation/Horse_Run.fbx"
            };

            // 1. Configure Model Importer with CreateFromThisModel Avatar
            var mi = AssetImporter.GetAtPath(modelPath) as ModelImporter;
            if (mi != null)
            {
                mi.animationType = ModelImporterAnimationType.Generic;
                mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                mi.SaveAndReimport();
            }

            Avatar horseAvatar = null;
            var subAssets = AssetDatabase.LoadAllAssetsAtPath(modelPath);
            foreach (var a in subAssets)
            {
                if (a is Avatar av)
                {
                    horseAvatar = av;
                    break;
                }
            }

            Debug.Log($"[SetupHorseAnimations] Generated horse avatar: {horseAvatar?.name}");

            // 2. Configure Animation Importers copying from Horse.FBX Avatar
            foreach (var ap in animPaths)
            {
                var ami = AssetImporter.GetAtPath(ap) as ModelImporter;
                if (ami != null)
                {
                    ami.animationType = ModelImporterAnimationType.Generic;
                    if (horseAvatar != null)
                    {
                        ami.avatarSetup = ModelImporterAvatarSetup.CopyFromOther;
                        ami.sourceAvatar = horseAvatar;
                    }

                    var clips = ami.defaultClipAnimations;
                    if (clips != null && clips.Length > 0)
                    {
                        clips[0].loopTime = true;
                        if (ap.Contains("Idle")) clips[0].name = "Horse_Idle";
                        else if (ap.Contains("Walk")) clips[0].name = "Horse_Walk";
                        else if (ap.Contains("Run")) clips[0].name = "Horse_Gallop";
                        ami.clipAnimations = clips;
                    }
                    ami.SaveAndReimport();
                }
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[SetupHorseAnimations] Model and Animation importers configured successfully with Avatars!");
        }
    }
}
