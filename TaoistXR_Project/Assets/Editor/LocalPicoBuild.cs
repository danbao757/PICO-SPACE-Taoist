using System;
using System.Linq;
using System.IO;
using UnityEngine;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using TaoistMagicAcademy.Core;
public static class LocalPicoBuild
{
    internal static void ValidateDragon(UnityEngine.Video.VideoClip clip)
    {
        if (!clip || clip.width != 4096 || clip.height != 4096 || clip.audioTrackCount != 0 ||
            Math.Abs(clip.length - 18) > .01 || Math.Abs(clip.frameRate - 24) > .01 || clip.frameCount != 432)
            throw new Exception("Expected silent DragonOpening at 4096 square, 432 frames / 24 fps.");
        var plate = Resources.Load<Texture2D>("StoryProps/DragonPlate");
        if (!plate || plate.width != clip.width || plate.height != clip.height)
            throw new Exception("DragonPlate must match the full resolution of DragonOpening.");
    }

    public static void MakeApk()
    {
        if (!Application.isBatchMode || EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
            throw new InvalidOperationException("Android build target required.");
        var scenes=EditorBuildSettings.scenes.Where(s=>s.enabled).Select(s=>s.path).ToArray();
        var expected=new[]{"Scene0_StaircaseHall","Scene1_CharmsClass","Scene2_DefenseDuel","Scene3_FlyingClass"};
        if(!scenes.Select(s=>Path.GetFileNameWithoutExtension(s)).SequenceEqual(expected))
            throw new Exception("Unexpected scenes");
        var c=Resources.Load<StoryCatalog>("StoryCatalog");
        if(!c || !c.Find("F04").clip || c.Find("F05").clip || c.shots.Length!=22 ||
           c.shots.Count(s=>s.clip && s.clip.width==4096 && s.clip.height==4096)!=15)
            throw new Exception("Unexpected catalog or video resolution");
        var lap = c.Find("E12_Lap");
        if (!lap.clip || lap.clip.name != "E12_Lap" || lap.clip.width != 4096 || lap.clip.height != 4096 ||
            lap.clip.audioTrackCount != 0 || lap.clip.frameCount != 432 || Math.Abs(lap.clip.frameRate - 24) > .01 ||
            Math.Abs(lap.clip.length - 18) > .01 || !lap.tail || lap.tail != c.Find("E11_E12").tail)
            throw new Exception("Expected the 18 s silent lap and its matching ring frame.");
        ValidateDragon(c.Find("DragonOpening").clip);
        var target=NamedBuildTarget.Android;
        if(PlayerSettings.GetScriptingBackend(target)!=ScriptingImplementation.IL2CPP ||
           PlayerSettings.Android.targetArchitectures != AndroidArchitecture.ARM64)
            throw new Exception("Expected ARM64 IL2CPP");
        EditorUserBuildSettings.buildAppBundle=false;
        EditorUserBuildSettings.exportAsGoogleAndroidProject=false;
        PlayerSettings.SetApplicationIdentifier(target,"com.picospace.orientexchange.preview");
        PlayerSettings.productName="东方交换生 试玩版";
        PlayerSettings.bundleVersion="0.2.1";
        PlayerSettings.Android.bundleVersionCode=6;
        PlayerSettings.Android.targetSdkVersion=(AndroidSdkVersions)36;
        PlayerSettings.Android.useCustomKeystore=false;
        string output=Environment.GetEnvironmentVariable("LOCAL_PICO_APK");
        if(string.IsNullOrEmpty(output) || File.Exists(output)) throw new Exception("Bad output");
        Debug.Log("[PicoBuild] " + PlayerSettings.GetApplicationIdentifier(target)+" "+PlayerSettings.bundleVersion+" "+string.Join(", ",scenes));
        if (EditorUserBuildSettings.development) throw new Exception("Disable development options");
        PlayerSettings.Android.splitApplicationBinary = false;
        AssetDatabase.SaveAssets();
        var result=BuildPipeline.BuildPlayer(new BuildPlayerOptions {
            scenes=scenes, target=BuildTarget.Android, locationPathName=output,
            options=BuildOptions.CompressWithLz4 | BuildOptions.DetailedBuildReport
        });
        var sum=result.summary;
        Debug.Log($"[PicoBuild] Result {sum.result} bytes {sum.totalSize} warnings {sum.totalWarnings} errors {sum.totalErrors} elapsed {sum.totalTime}.");
        if(sum.result!=BuildResult.Succeeded || !File.Exists(output))throw new Exception("APK build failed");
        var sources=result.packedAssets.SelectMany(p=>p.contents)
            .Where(c=>!string.IsNullOrEmpty(c.sourceAssetPath))
            .Select(c=>c.sourceAssetPath).Distinct().OrderBy(p=>p).ToArray();
        File.WriteAllLines(Path.Combine(Path.GetDirectoryName(output),"included.txt"),sources);
        Debug.Log("[PicoBuild] report paths: "+sources.Length);
    }
}
