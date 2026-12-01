using System;
using System.IO;
using System.Collections.Generic;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using SunnyDorm;

public static class DormProject {
    const string ScenePath="Assets/Dormitory/Scenes/SunnyDorm.unity";
    const string Gen="Assets/Dormitory/Generated";
    [InitializeOnLoadMethod] static void OnLoad() {
        if(Application.isBatchMode)return;
        EditorApplication.delayCall+=()=> {
            if(!File.Exists(ScenePath)&&!EditorApplication.isPlayingOrWillChangePlaymode) Generate();
        };
    }
    static Vector3 V(float[] a)=>new Vector3(a[0],a[1],a[2]);
    static Color C(string text) { ColorUtility.TryParseHtmlString(text,out var color);return color; }
    static string Hash(string text) {
        using(var hash=MD5.Create()) return BitConverter.ToString(hash.ComputeHash(Encoding.UTF8.GetBytes(text))).Replace("-","").ToLowerInvariant();
    }
    [MenuItem("Dormitory/1 - Generate and open scene")]
    public static void Generate() {
        Directory.CreateDirectory(Gen);Directory.CreateDirectory("Assets/Dormitory/Scenes");
        Directory.CreateDirectory("Assets/Dormitory/Textures");
        foreach(var source in Directory.GetFiles("Assets/StreamingAssets/Textures","*.png")) {
            string destination="Assets/Dormitory/Textures/"+Path.GetFileName(source);
            if(!File.Exists(destination)||File.GetLastWriteTimeUtc(source)>File.GetLastWriteTimeUtc(destination))File.Copy(source,destination,true);
        }
        AssetDatabase.Refresh();
        PlayerSettings.productName="Sunny Dorm";PlayerSettings.companyName="SunnyDorm";
        PlayerSettings.colorSpace=ColorSpace.Linear;
        PlayerSettings.defaultScreenWidth=1600;PlayerSettings.defaultScreenHeight=900;
        PlayerSettings.fullScreenMode=FullScreenMode.Windowed;
        // Explicitly keep legacy input enabled, even if imported into another Unity project.
        var settings=new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset")[0]);
        var input=settings.FindProperty("activeInputHandler");if(input!=null){input.intValue=0;settings.ApplyModifiedPropertiesWithoutUndo();}
        var pipeline=AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(Gen+"/DormURP.asset");
        if(!pipeline) {
            var renderer=ScriptableObject.CreateInstance<UniversalRendererData>();
            renderer.postProcessData=AssetDatabase.LoadAssetAtPath<PostProcessData>("Packages/com.unity.render-pipelines.universal/Runtime/Data/PostProcessData.asset");
            AssetDatabase.CreateAsset(renderer,Gen+"/DormRenderer.asset");
            pipeline=UniversalRenderPipelineAsset.Create(renderer);
            AssetDatabase.CreateAsset(pipeline,Gen+"/DormURP.asset");
        }
        pipeline.supportsHDR=true;pipeline.msaaSampleCount=4;pipeline.shadowDistance=30;
        pipeline.mainLightShadowmapResolution=2048;pipeline.shadowCascadeCount=2;
        var pipelineSettings=new SerializedObject(pipeline);
        pipelineSettings.FindProperty("m_SoftShadowsSupported").boolValue=true;
        pipelineSettings.ApplyModifiedPropertiesWithoutUndo();
        var rendererData=AssetDatabase.LoadAssetAtPath<UniversalRendererData>(Gen+"/DormRenderer.asset");
        bool hasAO=false;
        foreach(var feature in rendererData.rendererFeatures)if(feature is ScreenSpaceAmbientOcclusion)hasAO=true;
        if(!hasAO) {
            var ao=ScriptableObject.CreateInstance<ScreenSpaceAmbientOcclusion>();ao.name="Soft contact occlusion";
            var aoSettings=new SerializedObject(ao);var values=aoSettings.FindProperty("m_Settings");
            values.FindPropertyRelative("Intensity").floatValue=.65f;
            values.FindPropertyRelative("Radius").floatValue=.22f;
            values.FindPropertyRelative("DirectLightingStrength").floatValue=.12f;
            aoSettings.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.AddObjectToAsset(ao,rendererData);rendererData.rendererFeatures.Add(ao);EditorUtility.SetDirty(rendererData);
        }
        EditorUtility.SetDirty(pipeline);
        GraphicsSettings.defaultRenderPipeline=pipeline;QualitySettings.renderPipeline=pipeline;
        QualitySettings.vSyncCount=1;QualitySettings.shadowDistance=30;
        var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
        var data=JsonUtility.FromJson<DormData>(File.ReadAllText("Assets/StreamingAssets/scene.json"));
        var materials=new Dictionary<string,Material>();
        foreach(var m in data.materials) {
            string path=Gen+"/"+m.name+".mat";
            var material=AssetDatabase.LoadAssetAtPath<Material>(path);
            if(!material){material=new Material(Shader.Find("Universal Render Pipeline/Lit"));AssetDatabase.CreateAsset(material,path);}
            material.SetColor("_BaseColor",C(m.color));material.SetFloat("_Smoothness",1-m.roughness);material.SetFloat("_Metallic",m.metalness);
            if(!string.IsNullOrEmpty(m.texture)) {
                string texPath="Assets/Dormitory/Textures/"+m.texture+".png";
                var importer=(TextureImporter)AssetImporter.GetAtPath(texPath);
                importer.sRGBTexture=true;importer.mipmapEnabled=true;importer.anisoLevel=8;importer.SaveAndReimport();
                material.SetTexture("_BaseMap",AssetDatabase.LoadAssetAtPath<Texture2D>(texPath));
            }
            if(m.emission>0){material.EnableKeyword("_EMISSION");material.SetColor("_EmissionColor",C(m.color)*m.emission);if(m.texture!="")material.SetTexture("_EmissionMap",material.GetTexture("_BaseMap"));}
            EditorUtility.SetDirty(material);materials[m.name]=material;
        }
        var groups=new Dictionary<string,Transform>();
        foreach(var n in data.nodes) {
            if(!groups.ContainsKey(n.group))groups[n.group]=new GameObject(n.group).transform;
            var go=new GameObject(n.name);go.transform.SetParent(groups[n.group]);go.transform.position=V(n.position);go.transform.rotation=Quaternion.Euler(V(n.rotation));
            Mesh mesh;
            string key=Hash(n.shape+JsonUtility.ToJson(new SizeKey {size=n.size,radius=n.radius}));
            string path=Gen+"/mesh-"+key+".asset";
            mesh=AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if(!mesh) {
                if(n.shape=="box")mesh=RoundedBox(V(n.size),n.radius);
                else {
                    var temp=GameObject.CreatePrimitive(n.shape=="sphere"?PrimitiveType.Sphere:PrimitiveType.Cylinder);
                    mesh=UnityEngine.Object.Instantiate(temp.GetComponent<MeshFilter>().sharedMesh);UnityEngine.Object.DestroyImmediate(temp);
                    var verts=mesh.vertices;Vector3 scale=V(n.size);if(n.shape=="cylinder")scale.y*=.5f;
                    for(int i=0;i<verts.Length;i++)verts[i]=Vector3.Scale(verts[i],scale);mesh.vertices=verts;mesh.RecalculateNormals();mesh.RecalculateBounds();
                }
                mesh.name=n.name;Unwrapping.GenerateSecondaryUVSet(mesh);AssetDatabase.CreateAsset(mesh,path);
            }
            go.AddComponent<MeshFilter>().sharedMesh=mesh;
            var mr=go.AddComponent<MeshRenderer>();mr.sharedMaterial=materials[n.material];
            mr.shadowCastingMode=(n.material=="window"||n.material=="lamp"||n.material=="glass")?ShadowCastingMode.Off:ShadowCastingMode.On;
            if(n.collider)go.AddComponent<BoxCollider>().size=V(n.size);
            GameObjectUtility.SetStaticEditorFlags(go,StaticEditorFlags.ContributeGI|StaticEditorFlags.BatchingStatic|StaticEditorFlags.ReflectionProbeStatic);
            if(n.name=="Lamp inner") {
                var lamp=new GameObject("DeskLamp");lamp.transform.position=V(n.position)+Vector3.down*.05f;
                var l=lamp.AddComponent<Light>();l.type=LightType.Point;l.color=C("#ffdfb3");l.intensity=.65f;l.range=1.7f;l.lightmapBakeType=LightmapBakeType.Realtime;
            }
        }
        RenderSettings.ambientMode=AmbientMode.Trilight;RenderSettings.ambientSkyColor=C("#c1d4ec");RenderSettings.ambientEquatorColor=C("#c7c0b7");RenderSettings.ambientGroundColor=C("#93847a");RenderSettings.ambientIntensity=1;
        var sun=new GameObject("Afternoon sunlight").AddComponent<Light>();sun.type=LightType.Directional;sun.transform.rotation=Quaternion.LookRotation(new Vector3(3,-5.6f,9));sun.intensity=2.6f;sun.color=C("#fff0d6");sun.shadows=LightShadows.Soft;sun.shadowNormalBias=.12f;sun.lightmapBakeType=LightmapBakeType.Mixed;RenderSettings.sun=sun;
        var fill=new GameObject("Soft window bounce").AddComponent<Light>();fill.type=LightType.Point;fill.transform.position=new Vector3(0,2.3f,-2.6f);fill.range=8;fill.intensity=2;fill.color=C("#e2ebff");fill.lightmapBakeType=LightmapBakeType.Baked;
        var volume=new GameObject("Color and atmosphere").AddComponent<Volume>();volume.isGlobal=true;
        var profile=AssetDatabase.LoadAssetAtPath<VolumeProfile>(Gen+"/Atmosphere.asset");
        if(!profile) {
            profile=ScriptableObject.CreateInstance<VolumeProfile>();AssetDatabase.CreateAsset(profile,Gen+"/Atmosphere.asset");
            var bloom=profile.Add<Bloom>();bloom.intensity.Override(.16f);bloom.threshold.Override(1.15f);
            var tone=profile.Add<Tonemapping>();tone.mode.Override(TonemappingMode.ACES);
            var color=profile.Add<ColorAdjustments>();color.postExposure.Override(.35f);color.saturation.Override(8);color.contrast.Override(3);
            foreach(var component in profile.components)AssetDatabase.AddObjectToAsset(component,profile);
        }
        volume.sharedProfile=profile;
        var probe=new GameObject("Room reflection").AddComponent<ReflectionProbe>();probe.transform.position=new Vector3(0,1.7f,0);probe.size=new Vector3(6,3.5f,8);probe.mode=ReflectionProbeMode.Realtime;probe.refreshMode=ReflectionProbeRefreshMode.OnAwake;probe.resolution=128;
        var probes=new GameObject("Light probes").AddComponent<LightProbeGroup>();var pp=new List<Vector3>();for(int x=-1;x<=1;x++)for(int z=-2;z<=2;z+=2)foreach(float y in new[]{.4f,1.5f,2.8f})pp.Add(new Vector3(x*1.5f,y,z));probes.probePositions=pp.ToArray();
        var player=new GameObject("Player");player.transform.position=V(data.spawn);
        var cc=player.AddComponent<CharacterController>();cc.height=1.65f;cc.radius=.18f;cc.center=new Vector3(0,-.75f,0);cc.stepOffset=.2f;
        var cam=new GameObject("Main Camera").AddComponent<Camera>();cam.tag="MainCamera";cam.transform.SetParent(player.transform,false);cam.fieldOfView=66;cam.nearClipPlane=.04f;cam.farClipPlane=80;cam.backgroundColor=C("#e6e9ef");cam.clearFlags=CameraClearFlags.SolidColor;cam.AdditionalSetup();cam.gameObject.AddComponent<AudioListener>();
        var walk=player.AddComponent<DormWalk>();walk.spawn=V(data.spawn);walk.target=V(data.lookAt);walk.view=cam;
        player.transform.rotation=Quaternion.Euler(0,Quaternion.LookRotation(walk.target-walk.spawn).eulerAngles.y,0);cam.transform.LookAt(walk.target);
        var lighting=new LightingSettings();lighting.bakedGI=true;lighting.realtimeGI=false;lighting.lightmapResolution=20;lighting.lightmapper=LightingSettings.Lightmapper.ProgressiveCPU;lighting.indirectSampleCount=128;lighting.environmentSampleCount=64;
        string lightPath=Gen+"/Lighting.asset";var old=AssetDatabase.LoadAssetAtPath<LightingSettings>(lightPath);if(old){EditorUtility.CopySerialized(lighting,old);UnityEngine.Object.DestroyImmediate(lighting);lighting=old;}else AssetDatabase.CreateAsset(lighting,lightPath);
        lighting.ao=true;lighting.aoMaxDistance=.5f;lighting.aoExponentIndirect=1;
        Lightmapping.lightingSettings=lighting;
        EditorSceneManager.SaveScene(scene,ScenePath);EditorBuildSettings.scenes=new[]{new EditorBuildSettingsScene(ScenePath,true)};
        AssetDatabase.SaveAssets();Debug.Log("Sunny Dorm generated: "+data.nodes.Length+" objects. Press Play or Dormitory > Build Windows.");
    }
    static void AdditionalSetup(this Camera cam) {var extra=cam.GetUniversalAdditionalCameraData();extra.renderPostProcessing=true;extra.antialiasing=AntialiasingMode.SubpixelMorphologicalAntiAliasing;extra.antialiasingQuality=AntialiasingQuality.High;}
    [MenuItem("Dormitory/2 - Bake global illumination")]
    public static void Bake() {if(!File.Exists(ScenePath))Generate();else EditorSceneManager.OpenScene(ScenePath);Lightmapping.Bake();EditorSceneManager.SaveOpenScenes();}
    public static void PrepareAndBake() {Generate();Bake();}
    [MenuItem("Dormitory/3 - Build Windows executable")]
    public static void BuildWindows() {
        if(!File.Exists(ScenePath))Generate();
        PlayerSettings.fullScreenMode=FullScreenMode.Windowed;
        PlayerSettings.runInBackground=true;
        Directory.CreateDirectory("Build/Windows");
        var report=BuildPipeline.BuildPlayer(new BuildPlayerOptions{scenes=new[]{ScenePath},locationPathName="Build/Windows/SunnyDorm.exe",target=BuildTarget.StandaloneWindows64,options=BuildOptions.None});
        if(report.summary.result!=BuildResult.Succeeded)throw new Exception("Windows build failed: "+report.summary.result);
        Debug.Log("Build ready: Build/Windows/SunnyDorm.exe");
    }
    [Serializable] class SizeKey {public float[] size;public float radius;}
    static Mesh RoundedBox(Vector3 size,float r) {
        r=Mathf.Min(r,Mathf.Min(size.x,Mathf.Min(size.y,size.z))*.45f);
        var v=new List<Vector3>();var ns=new List<Vector3>();var uv=new List<Vector2>();var tri=new List<int>();
        var normals=new[]{Vector3.right,Vector3.left,Vector3.up,Vector3.down,Vector3.forward,Vector3.back};
        foreach(var normal in normals) {
            Vector3 u=Mathf.Abs(normal.y)>.5f?Vector3.right:Vector3.up;
            Vector3 w=Vector3.Cross(normal,u);
            float halfN=Vector3.Dot(new Vector3(Mathf.Abs(normal.x),Mathf.Abs(normal.y),Mathf.Abs(normal.z)),size)*.5f;
            float halfU=Vector3.Dot(new Vector3(Mathf.Abs(u.x),Mathf.Abs(u.y),Mathf.Abs(u.z)),size)*.5f;
            float halfW=Vector3.Dot(new Vector3(Mathf.Abs(w.x),Mathf.Abs(w.y),Mathf.Abs(w.z)),size)*.5f;
            float[] us={-halfU,-halfU+r,halfU-r,halfU};float[] ws={-halfW,-halfW+r,halfW-r,halfW};int start=v.Count;
            for(int j=0;j<4;j++)for(int i=0;i<4;i++) {
                Vector3 p=normal*halfN+u*us[i]+w*ws[j];Vector3 inner=new Vector3(Mathf.Clamp(p.x,-size.x/2+r,size.x/2-r),Mathf.Clamp(p.y,-size.y/2+r,size.y/2-r),Mathf.Clamp(p.z,-size.z/2+r,size.z/2-r));
                Vector3 d=r>0?(p-inner).normalized:normal;v.Add(r>0?inner+d*r:p);ns.Add(d);uv.Add(new Vector2((us[i]+halfU)/(2*halfU),(ws[j]+halfW)/(2*halfW)));
                if(i<3&&j<3){int a=start+j*4+i;tri.AddRange(new[]{a,a+1,a+5,a,a+5,a+4});}
            }
        }
        var mesh=new Mesh();mesh.SetVertices(v);mesh.SetNormals(ns);mesh.SetUVs(0,uv);mesh.SetTriangles(tri,0);mesh.RecalculateBounds();return mesh;
    }
}
