// Vectrex shader bundles - Unity editor script that builds vectrexwear.bundle (the wear, reflection-occlusion and deferred shaders plus the wear maps).
// Copyright (c) 2026 Hugo Bokhorst. Licensed under the GNU GPL v3 - see LICENSE.
using UnityEditor; using UnityEngine;
// This bundle is compiled in a Linear colour-space project, like the console UGC's own project. The main VectrexStereo bundle project
// is Gamma, and a surface shader compiled there gets the Gamma BRDF and colour-space constants, so it renders brighter.
// Single Pass Stereo, as in the main bundle and EmuVR 1.0.13.
public static class BuildWearBundle {
    public static void Run() {
        PlayerSettings.virtualRealitySupported = true;
        UnityEditorInternal.VR.VREditor.SetVREnabledOnTargetGroup(BuildTargetGroup.Standalone, true);
        UnityEditorInternal.VR.VREditor.SetVREnabledDevicesOnTargetGroup(BuildTargetGroup.Standalone, new[] { "OpenVR", "None" });
        PlayerSettings.stereoRenderingPath = StereoRenderingPath.SinglePass;
        PlayerSettings.colorSpace = ColorSpace.Linear;
        AssetDatabase.ImportAsset("Assets/Tex/case_wear.png", ImportAssetOptions.ForceUpdate);
        var ti = AssetImporter.GetAtPath("Assets/Tex/case_wear.png") as TextureImporter;
        if (ti != null) { ti.sRGBTexture = false; ti.textureCompression = TextureImporterCompression.Uncompressed; ti.mipmapEnabled = true; ti.wrapMode = TextureWrapMode.Repeat;
            ti.filterMode = FilterMode.Trilinear; ti.anisoLevel = 8; ti.isReadable = false; ti.alphaSource = TextureImporterAlphaSource.FromInput; ti.SaveAndReimport(); }
        // Per-part wear maps, Assets/Tex/w5/<mesh name>.png: linear, uncompressed, mipmapped, clamped. The mod puts each map on
        // every renderer whose mesh has that name.
        var w5 = new System.Collections.Generic.List<string>();
        foreach (var f in System.IO.Directory.GetFiles("Assets/Tex/w5", "*.png")) { var ap = f.Replace("\\", "/"); AssetDatabase.ImportAsset(ap, ImportAssetOptions.ForceUpdate);
            var wi = AssetImporter.GetAtPath(ap) as TextureImporter; if (wi == null) continue;
            wi.sRGBTexture = false; wi.textureCompression = TextureImporterCompression.Uncompressed; wi.mipmapEnabled = true; wi.wrapMode = TextureWrapMode.Clamp; wi.filterMode = FilterMode.Trilinear;
            wi.anisoLevel = 8; wi.isReadable = false; wi.maxTextureSize = 4096; wi.alphaSource = TextureImporterAlphaSource.None; wi.SetPlatformTextureSettings(new TextureImporterPlatformSettings { name = "Standalone", overridden = true, maxTextureSize = 4096, format = (ap.Contains("cartridge_mesh_w5") || ap.Contains("insert_mark_mesh_w5")) ? TextureImporterFormat.RG16 : TextureImporterFormat.R8 });   /* The cartridge maps carry the scratch net in G (RG16); the others need one exact channel (R8): the shaders read R, and a 4096 map takes 16 MB instead of 64. */ wi.SaveAndReimport(); w5.Add(ap); }
        AssetDatabase.SaveAssets();
        var build = new AssetBundleBuild { assetBundleName = "vectrexwear.bundle", assetNames = new[] { "Assets/Shader/VectrexCasePlasticWear.shader", "Assets/Shader/VectrexCasePlasticDecalWear.shader", "Assets/Shader/VectrexCasePlasticCtlWear.shader", "Assets/Shader/VectrexCaseVinylWear.shader", "Assets/Shader/VectrexStandardWear.shader", "Assets/Shader/VectrexStandardWearExact.shader", "Assets/Shader/VectrexCasePlasticWords2RO.shader", "Assets/Shader/VectrexCaseBlackRO.shader", "Assets/Shader/VectrexStandardRO.shader", "Assets/Shader/VxDeferredShading.shader", "Assets/Tex/case_wear.png" } };
        var names = new System.Collections.Generic.List<string>(build.assetNames); names.AddRange(w5); build.assetNames = names.ToArray(); Debug.Log("VECTREX WEAR BUNDLE: v2w5 maps " + string.Join(", ", w5.ToArray()));
        System.IO.Directory.CreateDirectory("Bundles");
        BuildPipeline.BuildAssetBundles("Bundles", new[] { build }, BuildAssetBundleOptions.ForceRebuildAssetBundle, BuildTarget.StandaloneWindows64);
        Debug.Log("VECTREX WEAR BUNDLE: built, colour space " + PlayerSettings.colorSpace + ", VR " + PlayerSettings.virtualRealitySupported + ", stereo " + PlayerSettings.stereoRenderingPath);
    }
}
