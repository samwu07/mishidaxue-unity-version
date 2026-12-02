using System;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;
public static class OptionalViewBuild {
    static void EnsureCurrentBodyFootwear(){
        const string sourcePath="Assets/CharacterRemaster/GeneratedV19/HeroFullBody.prefab";
        const string targetPath="Assets/CharacterRemaster/GeneratedV20/HeroFullBody.prefab";
        var source=PrefabUtility.LoadPrefabContents(sourcePath);var target=PrefabUtility.LoadPrefabContents(targetPath);
        try{
            var targetBones=target.GetComponentsInChildren<Transform>(true).GroupBy(t=>t.name).ToDictionary(g=>g.Key,g=>g.First());
            foreach(var old in target.GetComponentsInChildren<SkinnedMeshRenderer>(true).Where(r=>r.name.StartsWith("Sneaker_")).ToArray())UnityEngine.Object.DestroyImmediate(old.gameObject);
            foreach(var original in source.GetComponentsInChildren<SkinnedMeshRenderer>(true).Where(r=>r.name.StartsWith("Sneaker_"))){
                var go=new GameObject(original.name);go.transform.SetParent(target.transform,false);
                go.transform.localPosition=original.transform.localPosition;go.transform.localRotation=original.transform.localRotation;go.transform.localScale=original.transform.localScale;
                var copy=go.AddComponent<SkinnedMeshRenderer>();copy.sharedMesh=original.sharedMesh;copy.sharedMaterials=original.sharedMaterials;
                copy.bones=original.bones.Select(b=>targetBones[b.name]).ToArray();copy.rootBone=targetBones[original.rootBone.name];
                copy.quality=original.quality;copy.updateWhenOffscreen=true;copy.localBounds=original.localBounds;
                copy.shadowCastingMode=original.shadowCastingMode;copy.receiveShadows=original.receiveShadows;
            }
            target.GetComponent<Foraging.Character.HeroBodyRig>().surfaces=target.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            PrefabUtility.SaveAsPrefabAsset(target,targetPath);AssetDatabase.SaveAssets();
        }finally{PrefabUtility.UnloadPrefabContents(source);PrefabUtility.UnloadPrefabContents(target);}
    }
    public static void BuildFirstPersonReview(){
        EnsureCurrentBodyFootwear();
        PlayerSettings.runInBackground=true;
        var report=BuildPipeline.BuildPlayer(new BuildPlayerOptions{
            scenes=new[]{"Assets/CharacterRemaster/Scenes/ForagingHero.unity"},
            locationPathName="Builds/FirstPersonReview/ForagingUniversity.exe",
            target=BuildTarget.StandaloneWindows64, options=BuildOptions.None});
        if(report.summary.result!=BuildResult.Succeeded)throw new Exception("First-person review build failed");
        UnityEngine.Debug.Log("FIRST_PERSON_REVIEW_BUILD_OK");
    }
    public static void Build(){
        PlayerSettings.runInBackground=true;
        var args=Environment.GetCommandLineArgs();
        int outputArg=Array.IndexOf(args,"-cameraTestOutput");
        string output=outputArg>=0&&outputArg+1<args.Length
            ?args[outputArg+1]:"Builds/ThirdPersonReview/ForagingUniversity.exe";
        var report=BuildPipeline.BuildPlayer(new BuildPlayerOptions{
            scenes=EditorBuildSettings.scenes.Where(scene=>scene.enabled).Select(scene=>scene.path).ToArray(),
            locationPathName=output,
            target=BuildTarget.StandaloneWindows64, options=BuildOptions.Development,
            extraScriptingDefines=new[]{"FORAGING_CAMERA_TEST"}});
        if(report.summary.result!=BuildResult.Succeeded)throw new Exception("Optional third-person build failed");
        UnityEngine.Debug.Log("OPTIONAL_THIRD_PERSON_BUILD_OK");
    }
}
