using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.Build.Reporting;
using Foraging.Character;

public static class HeroBuild {
    public const string Scene="Assets/CharacterRemaster/Scenes/ForagingHero.unity";
    [Serializable] class Report {public string version;public int fullBodyTriangles,leftHandTriangles,rightHandTriangles,bones;public bool sharedHands,weightsNormalized;public float leftGrip95Stretch,rightGrip95Stretch;public string[] clips;}
    public static void Install() {
        Directory.CreateDirectory("Assets/CharacterRemaster/Scenes");
        var scene=EditorSceneManager.OpenScene(CampusBuilder.ScenePath);
        var old=GameObject.Find("Player shadow");if(old)UnityEngine.Object.DestroyImmediate(old);
        EditorSceneManager.SaveScene(scene,Scene);
        EditorBuildSettings.scenes=new[]{new EditorBuildSettingsScene(Scene,true)};
        AssetDatabase.SaveAssets();Validate();Debug.Log("HERO_INSTALLED_WITH_EXISTING_CAMPUS_LIGHTING");
    }
    static int Triangles(GameObject obj)=>obj.GetComponentsInChildren<SkinnedMeshRenderer>(true).Where(s=>s.gameObject.activeSelf).Sum(s=>s.sharedMesh.triangles.Length/3);
    public static void Validate() {
        var resources=AssetDatabase.LoadAssetAtPath<HeroResources>("Assets/CharacterRemaster/Resources/HeroResources.asset");
        if(!resources)throw new Exception("No protagonist resources");
        var full=(GameObject)PrefabUtility.InstantiatePrefab(resources.fullBody);var left=(GameObject)PrefabUtility.InstantiatePrefab(resources.leftArm);var right=(GameObject)PrefabUtility.InstantiatePrefab(resources.rightArm);
        try {
            var body=full.GetComponent<HeroBodyRig>();var l=left.GetComponent<HeroHandRig>();var r=right.GetComponent<HeroHandRig>();
            var plainTrousers=Array.Find(body.surfaces,s=>s.name=="Trousers_Plain");
            if(plainTrousers&&ConnectedComponents(plainTrousers.sharedMesh)!=1)
                throw new Exception("The plain trousers must be one connected surface at the hips.");
            bool shared=body.leftHand.handSkin.sharedMesh==l.handSkin.sharedMesh&&body.rightHand.handSkin.sharedMesh==r.handSkin.sharedMesh;
            if(!shared)throw new Exception("Full-body and FP hand mesh mismatch");
            foreach(var obj in new[]{full,left,right})foreach(var skin in obj.GetComponentsInChildren<SkinnedMeshRenderer>(true)) {
                if(skin.sharedMesh.bindposes.Length!=skin.bones.Length)throw new Exception("Invalid bindposes "+skin.name);
                foreach(var w in skin.sharedMesh.boneWeights)if(Mathf.Abs(w.weight0+w.weight1+w.weight2+w.weight3-1)>.001f||w.boneIndex0>=skin.bones.Length||w.boneIndex1>=skin.bones.Length||w.boneIndex2>=skin.bones.Length||w.boneIndex3>=skin.bones.Length)throw new Exception("Invalid skin weights");
                foreach(var b in skin.bones)if(!b)throw new Exception("Missing bone");
            }
            foreach(var hand in new[]{l,r}) {
                if(hand.joints.Length!=15||hand.sockets.Length!=5||hand.joints.Any(x=>!x)||hand.sockets.Any(x=>!x))throw new Exception("Missing finger articulations");
                for(int f=0;f<5;f++)if(hand.sockets[f].parent!=hand.joints[f*3])throw new Exception("Handle mount is not at MCP bone root");
                if(ConnectedComponents(hand.handSkin.sharedMesh)!=1)throw new Exception("Hand is made of disconnected pieces");
            }
            var report=new Report{version=resources.version,fullBodyTriangles=Triangles(full),leftHandTriangles=l.handSkin.sharedMesh.triangles.Length/3,rightHandTriangles=r.handSkin.sharedMesh.triangles.Length/3,bones=full.GetComponentsInChildren<SkinnedMeshRenderer>(true).SelectMany(x=>x.bones).Distinct().Count(),sharedHands=shared,weightsNormalized=true,leftGrip95Stretch=Stretch(l),rightGrip95Stretch=Stretch(r),clips=AssetDatabase.FindAssets("t:AnimationClip",new[]{Path.GetDirectoryName(AssetDatabase.GetAssetPath(resources.fullBody)).Replace("\\","/")}).Select(AssetDatabase.GUIDToAssetPath).ToArray()};
            if(report.leftGrip95Stretch>1.85f||report.rightGrip95Stretch>1.85f)throw new Exception("Finger bend has excessive widespread stretching: "+report.leftGrip95Stretch+" / "+report.rightGrip95Stretch);
            Directory.CreateDirectory("CharacterRemasterDelivery");File.WriteAllText("CharacterRemasterDelivery/model-validation.json",JsonUtility.ToJson(report,true));Debug.Log("HERO_RIG_VALIDATED triangles="+report.fullBodyTriangles+" p95Stretch="+report.leftGrip95Stretch+","+report.rightGrip95Stretch);
        }finally{UnityEngine.Object.DestroyImmediate(full);UnityEngine.Object.DestroyImmediate(left);UnityEngine.Object.DestroyImmediate(right);}
    }
    static float Stretch(HeroHandRig rig) {
        rig.RememberRest();rig.PoseNow(0);var rest=new Mesh();rig.handSkin.BakeMesh(rest);var baseline=rest.vertices;rig.PoseNow(1);var bent=new Mesh();rig.handSkin.BakeMesh(bent);var posed=bent.vertices;
        var ratios=new List<float>();int[] t=rest.triangles;
        for(int i=0;i<t.Length;i+=3)for(int j=0;j<3;j++){int a=t[i+j],b=t[i+(j+1)%3];float distance=Vector3.Distance(baseline[a],baseline[b]);if(distance>.002f)ratios.Add(Vector3.Distance(posed[a],posed[b])/distance);}
        foreach(var p in posed)if(float.IsNaN(p.x)||float.IsInfinity(p.x))throw new Exception("Nonfinite deformed vertex");
        ratios.Sort();float result=ratios[(int)(ratios.Count*.95f)];UnityEngine.Object.DestroyImmediate(rest);UnityEngine.Object.DestroyImmediate(bent);return result;
    }
    static int ConnectedComponents(Mesh mesh) {
        int[] p=Enumerable.Range(0,mesh.vertexCount).ToArray();int Root(int i){while(p[i]!=i){p[i]=p[p[i]];i=p[i];}return i;}
        int[] t=mesh.triangles;for(int i=0;i<t.Length;i+=3){p[Root(t[i+1])]=Root(t[i]);p[Root(t[i+2])]=Root(t[i]);}return t.Select(Root).Distinct().Count();
    }
    static void FinalizeHandClips(){
        var resources=AssetDatabase.LoadAssetAtPath<HeroResources>("Assets/CharacterRemaster/Resources/HeroResources.asset");string folder=Path.GetDirectoryName(AssetDatabase.GetAssetPath(resources.fullBody)).Replace("\\","/");
        foreach(var prefab in new[]{resources.leftArm,resources.rightArm}){var rig=prefab.GetComponent<HeroHandRig>();string side=rig.left?"Left":"Right";foreach(float amount in new[]{0f,.45f,1f}){var clip=AssetDatabase.LoadAssetAtPath<AnimationClip>(folder+"/"+side+"Hand_"+(amount==0?"Relax":amount==1?"Grip":"Reach")+".anim");clip.ClearCurves();for(int f=0;f<5;f++)for(int j=0;j<3;j++){var joint=rig.joints[f*3+j];var rest=joint.localRotation;float angle=(f==0?new[]{35f,48f,38f}[j]:new[]{65f,85f,45f}[j])*amount;var q=rest*Quaternion.Euler(-angle,0,f==0&&j==0?(rig.left?-1:1)*amount*12:0);string path=AnimationUtility.CalculateTransformPath(joint,prefab.transform);clip.SetCurve(path,typeof(Transform),"localRotation.x",AnimationCurve.Linear(0,rest.x,.25f,q.x));clip.SetCurve(path,typeof(Transform),"localRotation.y",AnimationCurve.Linear(0,rest.y,.25f,q.y));clip.SetCurve(path,typeof(Transform),"localRotation.z",AnimationCurve.Linear(0,rest.z,.25f,q.z));clip.SetCurve(path,typeof(Transform),"localRotation.w",AnimationCurve.Linear(0,rest.w,.25f,q.w));}clip.EnsureQuaternionContinuity();EditorUtility.SetDirty(clip);}}
        foreach(string move in new[]{"Walk","Run"}){var clip=AssetDatabase.LoadAssetAtPath<AnimationClip>(folder+"/Body_"+move+".anim");foreach(var t in resources.fullBody.GetComponentsInChildren<Transform>(true))if(t.name=="LeftForearm"||t.name=="RightForearm"){string path=AnimationUtility.CalculateTransformPath(t,resources.fullBody.transform);float bend=move=="Run"?-60:-18;clip.SetCurve(path,typeof(Transform),"localEulerAnglesRaw.x",AnimationCurve.Linear(0,bend,clip.length,bend));}EditorUtility.SetDirty(clip);}
        var cords=AssetDatabase.LoadAssetAtPath<Mesh>(folder+"/Hood_Cords_And_ZipEdges.asset");if(cords&&cords.name!="Fitted cords and zip"){HumanTailor.FitTrims(cords);EditorUtility.SetDirty(cords);}
        var pocket=AssetDatabase.LoadAssetAtPath<Mesh>(folder+"/Hoodie_Sewn_Pockets.asset");if(pocket&&pocket.name=="Hoodie cloth pockets"){var t=pocket.triangles;float z=pocket.normals.Average(n=>n.z);if(z<0){for(int k=0;k<t.Length;k+=3){int temp=t[k+1];t[k+1]=t[k+2];t[k+2]=temp;}pocket.triangles=t;pocket.RecalculateNormals();}pocket.name="Front-facing sewn pockets";EditorUtility.SetDirty(pocket);}
        var hood=AssetDatabase.LoadAssetAtPath<Mesh>(folder+"/Hood_Folded_Cloth.asset");if(hood&&hood.name=="Folded hood"){var indices=hood.triangles;var trimmed=new List<int>();for(int k=0;k<indices.Length;k+=3)if(indices[k]<hood.vertexCount-2&&indices[k+1]<hood.vertexCount-2&&indices[k+2]<hood.vertexCount-2)trimmed.AddRange(new[]{indices[k],indices[k+1],indices[k+2]});hood.triangles=trimmed.ToArray();hood.RecalculateNormals();hood.name="Folded hood shell";EditorUtility.SetDirty(hood);}
        AssetDatabase.SaveAssets();
    }
    static void PrepareFirstPersonAbdomen(){
        var config=AssetDatabase.LoadAssetAtPath<HeroResources>("Assets/CharacterRemaster/Resources/HeroResources.asset");string path=AssetDatabase.GetAssetPath(config.fullBody),folder=Path.GetDirectoryName(path).Replace("\\","/");var root=PrefabUtility.LoadPrefabContents(path);
        try{foreach(string source in new[]{"Sweater_Plain_Torso","Hoodie_Tailored_Torso","Tshirt"}){if(root.GetComponentsInChildren<Transform>(true).Any(x=>x.name=="FP_Abdomen_"+source))continue;var original=root.GetComponentsInChildren<SkinnedMeshRenderer>(true).FirstOrDefault(x=>x.name==source);if(!original)continue;
            var mesh=UnityEngine.Object.Instantiate(original.sharedMesh);mesh.name="First person lower torso "+source;var v=mesh.vertices;var t=mesh.triangles;var kept=new List<int>();for(int i=0;i<t.Length;i+=3)if(v[t[i]].y<1.235f&&v[t[i+1]].y<1.235f&&v[t[i+2]].y<1.235f)kept.AddRange(new[]{t[i],t[i+1],t[i+2]});mesh.triangles=kept.ToArray();AssetDatabase.CreateAsset(mesh,folder+"/FP_Abdomen_"+source+".asset");
            var go=new GameObject("FP_Abdomen_"+source);go.transform.SetParent(root.transform,false);var skin=go.AddComponent<SkinnedMeshRenderer>();skin.sharedMesh=mesh;skin.bones=original.bones;skin.rootBone=original.rootBone;skin.sharedMaterial=original.sharedMaterial;skin.localBounds=original.localBounds;skin.updateWhenOffscreen=true;go.SetActive(false);
        }root.GetComponent<HeroBodyRig>().surfaces=root.GetComponentsInChildren<SkinnedMeshRenderer>(true);PrefabUtility.SaveAsPrefabAsset(root,path);}finally{PrefabUtility.UnloadPrefabContents(root);}AssetDatabase.SaveAssets();
    }
    public static void Build() {
        PrepareFirstPersonAbdomen();FinalizeHandClips();Validate();RushVerification.Verify();if(!File.Exists(Scene))Install();EditorSceneManager.OpenScene(Scene);
        foreach(var b in UnityEngine.Object.FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None))if(b.GetType().Namespace?.StartsWith("Foraging")==true){string p=AssetDatabase.GetAssetPath(MonoScript.FromMonoBehaviour(b));if(Path.GetFileNameWithoutExtension(p)!=b.GetType().Name)throw new Exception("Unstable script reference "+b.GetType().Name);}
        Directory.CreateDirectory("Builds/CharacterRemaster");PlayerSettings.runInBackground=true;
        var result=BuildPipeline.BuildPlayer(new BuildPlayerOptions{scenes=new[]{Scene},locationPathName="Builds/CharacterRemaster/ForagingUniversity.exe",target=BuildTarget.StandaloneWindows64,options=BuildOptions.None});
        if(result.summary.result!=BuildResult.Succeeded)throw new Exception("Character remaster build failed");var resources=AssetDatabase.LoadAssetAtPath<HeroResources>("Assets/CharacterRemaster/Resources/HeroResources.asset");string folder=Path.GetDirectoryName(AssetDatabase.GetAssetPath(resources.fullBody)).Replace("\\","/");AssetDatabase.ExportPackage(new[]{folder,"Assets/CharacterRemaster/Resources","Assets/CharacterRemaster/Runtime/HeroResources.cs","Assets/CharacterRemaster/Runtime/HeroHandRig.cs","Assets/CharacterRemaster/Runtime/HeroBodyRig.cs"},"CharacterRemasterDelivery/Hero-Unity6-URP.unitypackage",ExportPackageOptions.Recurse);Debug.Log("HERO_WINDOWS_BUILD_OK");
    }
}
