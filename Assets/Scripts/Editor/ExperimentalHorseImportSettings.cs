using UnityEngine;
using UnityEditor;

/// <summary>
/// Post-import processor strictly scoped to Assets/Characters/Experimental/
/// and Assets/Textures/Experimental/.
/// Does NOT affect any existing project assets.
/// </summary>
public class ExperimentalHorseImportSettings : AssetPostprocessor
{
    private const string HORSE_FBX = "Assets/Characters/Experimental/Meshy_AI_Remeshed_Horse_10k_20261127_character.fbx";
    private const string RIDER_FBX = "Assets/Characters/Experimental/Meshy_AI_kyrgyz_rider_rigged_20261127_animated_mixamo.fbx";

    void OnPreprocessModel()
    {
        var importer = assetImporter as ModelImporter;
        if (importer == null) return;

        if (assetPath == HORSE_FBX)
        {
            importer.animationType = ModelImporterAnimationType.Generic;
            importer.importAnimation = false;
            importer.isReadable = true;
            importer.addCollider = false;
            importer.importNormals = ModelImporterNormals.Import;
            importer.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
        }
        else if (assetPath == RIDER_FBX)
        {
            importer.animationType = ModelImporterAnimationType.Generic;
            importer.importAnimation = true;
            importer.isReadable = true;
            importer.addCollider = false;
            importer.importNormals = ModelImporterNormals.Import;
        }
    }

    void OnPreprocessTexture()
    {
        if (!assetPath.StartsWith("Assets/Textures/Experimental/"))
            return;

        var texImporter = assetImporter as TextureImporter;
        if (texImporter == null) return;

        if (assetPath.EndsWith("normal.png"))
        {
            texImporter.textureType = TextureImporterType.NormalMap;
        }
    }
}
