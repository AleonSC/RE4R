using UnityEditor;
using UnityEngine;

/// <summary>
/// How the city's models (Resources/City) are imported: meshes the game can read, since it folds them into its scenery,
/// and textures of the right kind. See RE4CityModels.
/// </summary>
sealed class RE4CityModelImport : AssetPostprocessor
{
    const string Folder = "/Resources/City/";

    public override uint GetVersion() => 1;

    void OnPreprocessModel()
    {
        if (!assetPath.Contains(Folder)) return;
        var m = (ModelImporter)assetImporter;
        m.isReadable = true;
        m.materialImportMode = ModelImporterMaterialImportMode.None;    // (the game makes them: models.json)
        m.animationType = ModelImporterAnimationType.None;
        m.importAnimation = m.importBlendShapes = m.importCameras = m.importLights = false;
        m.importNormals = ModelImporterNormals.Import;
        m.importTangents = ModelImporterTangents.CalculateMikk;
        m.meshCompression = ModelImporterMeshCompression.Off;
        m.addCollider = false;
    }

    void OnPreprocessTexture()
    {
        if (!assetPath.Contains(Folder)) return;
        var t = (TextureImporter)assetImporter;
        string name = System.IO.Path.GetFileNameWithoutExtension(assetPath);
        bool normal = name.EndsWith("_Normal") || name.Contains("_bumps_");
        t.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
        t.sRGBTexture = !normal && !name.EndsWith("_Mask");
        t.alphaIsTransparency = false;
        t.mipmapEnabled = true;
        t.mipMapsPreserveCoverage = assetPath.EndsWith(".png") && !name.EndsWith("_Mask") && !name.EndsWith("_Glow");       // (leaves: don't thin out far away)
        t.alphaTestReferenceValue = 0.4f;
        t.maxTextureSize = 4096;
        t.anisoLevel = 4;
    }
}
