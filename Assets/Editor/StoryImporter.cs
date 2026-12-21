using System.IO;
using UnityEditor;
using UnityEngine;

// Import rules for the people in the story scenes: Microsoft Rocketbox avatars (MIT licence) in
// Resources/StoryCharacters and their clips in Resources/StoryAnimations. Every avatar of one sex shares
// a skeleton with its clips, so they play on it directly, bone by bone, without a humanoid rig.
public class StoryImporter : AssetPostprocessor
{
    const string CharacterFolder = "Assets/Resources/StoryCharacters/";
    const string AnimationFolder = "Assets/Resources/StoryAnimations/";

    bool IsCharacter => assetPath.StartsWith(CharacterFolder);
    bool IsAnimation => assetPath.StartsWith(AnimationFolder);

    void OnPreprocessModel()
    {
        if (!IsCharacter && !IsAnimation) return;
        ModelImporter importer = (ModelImporter)assetImporter;
        importer.animationType = ModelImporterAnimationType.Generic;
        importer.avatarSetup = ModelImporterAvatarSetup.NoAvatar;
        importer.importAnimation = IsAnimation;
        importer.animationCompression = ModelImporterAnimationCompression.Optimal;
        importer.importBlendShapes = IsCharacter;
        importer.importBlendShapeNormals = ModelImporterNormals.None;
        importer.importCameras = importer.importLights = false;
        // both must keep the Bip01 object the clips address
        importer.preserveHierarchy = true;
        importer.materialImportMode = IsCharacter ? ModelImporterMaterialImportMode.ImportStandard : ModelImporterMaterialImportMode.None;
        // StoryActor finds a material's pictures by its name
        importer.materialName = ModelImporterMaterialName.BasedOnMaterialName;
    }

    void OnPreprocessAnimation()
    {
        if (!IsAnimation) return;
        ModelImporter importer = (ModelImporter)assetImporter;
        ModelImporterClipAnimation[] clips = importer.defaultClipAnimations;
        foreach (ModelImporterClipAnimation clip in clips)
        {
            clip.name = Path.GetFileNameWithoutExtension(assetPath);
            clip.loopTime = true;
        }
        importer.clipAnimations = clips;
    }

    // speech: one channel, compressed, and only in memory while its line is on
    void OnPreprocessAudio()
    {
        if (!assetPath.StartsWith("Assets/Resources/StoryVoices/") && !assetPath.StartsWith("Assets/Resources/StorySounds/")) return;
        AudioImporter importer = (AudioImporter)assetImporter;
        importer.forceToMono = true;
        AudioImporterSampleSettings settings = importer.defaultSampleSettings;
        settings.loadType = AudioClipLoadType.CompressedInMemory;
        settings.compressionFormat = AudioCompressionFormat.Vorbis;
        settings.quality = 0.6f;
        importer.defaultSampleSettings = settings;
    }

    void OnPreprocessTexture()
    {
        if (!IsCharacter) return;
        TextureImporter importer = (TextureImporter)assetImporter;
        importer.maxTextureSize = 1024;
        importer.textureType = assetPath.EndsWith("_normal.png") ? TextureImporterType.NormalMap : TextureImporterType.Default;
        // the hair pictures are cut out by their alpha, which thins away in the small mipmaps without this
        bool cards = assetPath.EndsWith("_opacity_color.png");
        importer.alphaSource = cards ? TextureImporterAlphaSource.FromInput : TextureImporterAlphaSource.None;
        importer.mipMapsPreserveCoverage = cards;
        importer.alphaTestReferenceValue = 0.35f;
    }
}
