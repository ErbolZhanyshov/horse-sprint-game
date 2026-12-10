using System.IO;
using System.Text;
using UnityEngine;
using UnityEditor;

namespace KyrgyzHorseRace.Editor
{
    public static class CheckRiggedHierarchy
    {
        [MenuItem("KyrgyzHorseRace/Check Rigged Hierarchy")]
        public static void Run()
        {
            string fbxPath = "Assets/Characters/Horses/Meshy_Test/Rigged/Meshy_Horse_Rigged.fbx";
            var go = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
            var inst = (GameObject)Object.Instantiate(go);
            var sb = new StringBuilder();
            PrintH(inst.transform, 0, sb);
            Debug.Log(sb.ToString());
            Object.DestroyImmediate(inst);
        }

        private static void PrintH(Transform t, int indent, StringBuilder sb)
        {
            string pad = new string(' ', indent * 2);
            sb.AppendLine($"{pad}- {t.name} (pos={t.localPosition}, rot={t.localRotation.eulerAngles})");
            foreach (Transform c in t) PrintH(c, indent + 1, sb);
        }
    }
}
