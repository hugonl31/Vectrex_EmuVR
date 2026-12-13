// Vectrex shader bundles - Unity editor build script that compiles the mod's shaders into vectrexstereo.bundle.
// Copyright (c) 2026 Hugo Bokhorst. Licensed under the GNU GPL v3 - see LICENSE.
using UnityEditor; using UnityEngine;
// EmuVR 1.0.13 renders both eyes in one pass (Single Pass Stereo), so the bundle must hold the shader's
// UNITY_SINGLE_PASS_STEREO variant (it is only compiled when the project itself is set to VR + single pass).
public static class BuildBundle {
    public static void Run() {
        PlayerSettings.virtualRealitySupported = true;
        UnityEditorInternal.VR.VREditor.SetVREnabledOnTargetGroup(BuildTargetGroup.Standalone, true);
        UnityEditorInternal.VR.VREditor.SetVREnabledDevicesOnTargetGroup(BuildTargetGroup.Standalone, new[] { "OpenVR", "None" });
        PlayerSettings.stereoRenderingPath = StereoRenderingPath.SinglePass;
        AssetDatabase.SaveAssets();
        var build = new AssetBundleBuild { assetBundleName = "vectrexstereo.bundle", assetNames = new[] { "Assets/Shader/VectrexStereoScreen.shader", "Assets/Shader/VectrexImagerClean.shader", "Assets/Shader/VectrexSheet.shader", "Assets/Shader/VectrexScratchGen.shader", "Assets/Shader/VectrexScratchLight.shader", "Assets/Shader/VectrexSheetLit.shader", "Assets/Shader/VectrexSheetPrint.shader", "Assets/Shader/VectrexCaseWall.shader", "Assets/Shader/VectrexPhosphorSheen.shader", "Assets/Shader/VectrexCaseABS.shader", "Assets/Shader/VectrexPhosphorEdge.shader", "Assets/Shader/VectrexCaseBlack.shader", "Assets/Shader/VectrexPhosphorSheenShadow.shader", "Assets/Shader/VectrexPhosphorShade.shader", "Assets/Shader/VectrexGlassSpec.shader", "Assets/Shader/VectrexGlass.shader", "Assets/Shader/VectrexDistance.shader", "Assets/Shader/VectrexPhosphorBake.shader" } };
        System.IO.Directory.CreateDirectory("Bundles");
        BuildPipeline.BuildAssetBundles("Bundles", new[] { build }, BuildAssetBundleOptions.ForceRebuildAssetBundle, BuildTarget.StandaloneWindows64);
        Debug.Log("VECTREX BUNDLE: built, VR " + PlayerSettings.virtualRealitySupported + ", stereo " + PlayerSettings.stereoRenderingPath);
    }
}
