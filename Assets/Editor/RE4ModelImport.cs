using UnityEditor;
using UnityEngine;

/// <summary>
/// How the weapons and the player (Resources/Models) are imported: parts and bones kept as they were made, meshes the game
/// can read, and textures of the right kind. See RE4Models.
/// </summary>
sealed class RE4ModelImport : AssetPostprocessor
{
    const string Folder = "/Resources/Models/";

    public override uint GetVersion() => 2;

    void OnPreprocessModel()
    {
        if (!assetPath.Contains(Folder)) return;
        var m = (ModelImporter)assetImporter;
        bool bones = System.IO.Path.GetFileName(assetPath).StartsWith("Player");
        m.globalScale = 1f;
        m.useFileScale = true;
        m.isReadable = true;
        m.preserveHierarchy = true;
        m.optimizeGameObjects = false;
        m.optimizeBones = false;                                        // (or each skin loses the bones that don't move it)
        m.materialImportMode = ModelImporterMaterialImportMode.None;    // (the game makes them: RE4Models.Look)
        m.animationType = bones ? ModelImporterAnimationType.Generic : ModelImporterAnimationType.None;
        if (bones) m.avatarSetup = ModelImporterAvatarSetup.NoAvatar;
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
        bool normal = name.EndsWith("_Normal");
        t.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
        t.sRGBTexture = !normal && !name.EndsWith("_Mask");
        t.alphaIsTransparency = false;
        t.mipmapEnabled = true;
        t.maxTextureSize = 2048;
        t.textureCompression = TextureImporterCompression.CompressedHQ; // held right up to the eye
        t.anisoLevel = 8;
    }
}
