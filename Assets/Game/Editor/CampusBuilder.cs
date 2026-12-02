using System;
using System.IO;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.Build.Reporting;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Foraging;

public static class CampusBuilder {
    public const string ScenePath="Assets/Game/Scenes/ForagingUniversity.unity";
    [MenuItem("Foraging/Generate campus and gameplay")]
    public static void Generate() {
        Directory.CreateDirectory("Assets/Game/Scenes");Directory.CreateDirectory("Assets/Game/Generated");AssetDatabase.Refresh();
        var scene=EditorSceneManager.OpenScene("Assets/Dormitory/Scenes/SunnyDorm.unity");
        var oldPlayer=GameObject.Find("Player");if(oldPlayer)UnityEngine.Object.DestroyImmediate(oldPlayer);
        Art.Font=AssetDatabase.LoadAssetAtPath<Font>("Assets/Game/Chinese.ttf");
        var original=scene.GetRootGameObjects();var room=new GameObject("Preserved four-person dormitory").transform;
        foreach(var root in original){var light=root.GetComponent<Light>();if(!root.GetComponent<Volume>()&&(!light||light.type!=LightType.Directional))root.transform.SetParent(room,true);}
        room.position=new Vector3(0,4,16);
        var openingDoor=GameObject.Find("Door");if(openingDoor){openingDoor.transform.localPosition+=new Vector3(-1.03f,0,-1.03f);openingDoor.transform.localEulerAngles=new Vector3(0,90,0);}
        var outdoor=new GameObject("Meiyuan courtyard").transform;
        Art.Box("Courtyard foundation",new Vector3(0,-.2f,0),new Vector3(32,.35f,25),"#c5b7a4",outdoor,true);
        for(int x=0;x<14;x++)for(int z=0;z<11;z++)Art.Part("Paving slab",new Vector3(-13+x*2,.001f,-9+z*1.8f),new Vector3(1.98f,.07f,1.78f),(x+z)%3==0?"#dfd7c9":"#e8dfd1",outdoor,bevel:.014f);
        Art.Box("Garden ground",new Vector3(0,-.17f,0),new Vector3(500,.2f,500),"#a9bc95",outdoor);
        for(int side=-1;side<=1;side+=2) {
            Art.Box("Low garden curb",new Vector3(side*13.6f,.22f,-.5f),new Vector3(1.5f,.42f,20),"#ded2bd",outdoor,true);
            for(int i=0;i<7;i++){Art.Ball("Hedge",new Vector3(side*13.6f,.65f,-8+i*2.5f),new Vector3(1.25f,1.0f,2.0f),i%2==0?"#96ad83":"#a8bd94",outdoor);}
            for(int i=0;i<3;i++)Tree(new Vector3(side*15.4f,0,-8+i*8),outdoor);
            Bench(new Vector3(side*10.5f,0,3),side*90,outdoor);
            Art.Plant(new Vector3(side*8.8f,.07f,6.8f),1.8f,outdoor);
            for(int i=0;i<3;i++)Bike(new Vector3(side*10.7f,0,5.5f+i*.9f),side*90,outdoor);
        }
        for(int i=0;i<3;i++)Rack(i,outdoor);
        DormFacade(outdoor);
        var notice=Art.Box("Noticeboard",new Vector3(-10,1.45f,-4),new Vector3(2.5f,1.5f,.13f),"#c9ad8e",outdoor,true).transform;
        for(int i=0;i<5;i++)Art.Box("Campus poster",new Vector3(-.9f+i*.45f,0,-.085f),new Vector3(.38f,.96f,.015f),i%2==0?"#b8c9db":"#e7c4c7",notice);
        Art.Label("梅园生活公告",new Vector3(-10,2.4f,-4.1f),.12f,"#59677c",outdoor).transform.localEulerAngles=new Vector3(0,180,0);
        // Background buildings have the same bevels, cream walls and blue/pink accents as the dorm.
        for(int side=-1;side<=1;side+=2) {
            var b=Art.Box("Teaching building",new Vector3(side*24,6,-8),new Vector3(12,12,22),"#e6d9c8",outdoor).transform;
            for(int floor=0;floor<4;floor++)for(int w=0;w<7;w++) {
                Art.Box("Blue classroom glazing",new Vector3(-side*6.03f,-4+floor*2.7f,-8+w*2.6f),new Vector3(.04f,1.5f,1.6f),"#a9c7da",b);
            }
        }
        RenderSettings.ambientSkyColor=Art.C("#c3d5e8");RenderSettings.ambientEquatorColor=Art.C("#d2ccc0");RenderSettings.ambientGroundColor=Art.C("#a29c8b");
        var sky=new Material(Shader.Find("Skybox/Procedural"));sky.SetColor("_SkyTint",Art.C("#a9c6e3"));sky.SetFloat("_AtmosphereThickness",.75f);sky.SetFloat("_Exposure",1.15f);
        AssetDatabase.CreateAsset(sky,Unique("Sky.asset"));RenderSettings.skybox=sky;
        RenderSettings.sun.intensity=1.65f;RenderSettings.sun.transform.rotation=Quaternion.Euler(43,-28,0);
        var lighting=new LightingSettings{bakedGI=true,realtimeGI=false,lightmapResolution=10,indirectSampleCount=64,environmentSampleCount=64,ao=true,aoMaxDistance=.35f,aoExponentIndirect=.7f};
        lighting.lightmapper=LightingSettings.Lightmapper.ProgressiveCPU;AssetDatabase.CreateAsset(lighting,Unique("CampusLighting.asset"));Lightmapping.lightingSettings=lighting;
        var probe=new GameObject("Courtyard reflection").AddComponent<ReflectionProbe>();probe.transform.position=new Vector3(0,2,0);probe.size=new Vector3(29,7,24);probe.mode=ReflectionProbeMode.Baked;probe.resolution=128;
        var game=new GameObject("Rush gameplay").AddComponent<RushRuntime>();game.font=Art.Font;
        var player=new GameObject("First person runner");player.transform.position=new Vector3(0,.08f,5.2f);
        var controller=player.AddComponent<CharacterController>();controller.height=1.85f;controller.center=new Vector3(0,.925f,0);controller.radius=.45f;controller.stepOffset=.3f;controller.skinWidth=.03f;
        var camera=new GameObject("Main Camera").AddComponent<Camera>();camera.tag="MainCamera";camera.transform.SetParent(player.transform,false);camera.transform.localPosition=new Vector3(0,1.92f,0);camera.fieldOfView=70;camera.nearClipPlane=.035f;camera.farClipPlane=180;
        camera.gameObject.AddComponent<AudioListener>();var extra=camera.GetUniversalAdditionalCameraData();extra.renderPostProcessing=true;extra.antialiasing=AntialiasingMode.SubpixelMorphologicalAntiAliasing;
        game.player=player.transform;game.view=camera;game.controller=controller;player.transform.rotation=Quaternion.Euler(0,180,0);
        var body=Art.Part("Player shadow",new Vector3(0,.9f,0),new Vector3(.45f,1.65f,.35f),"#8e9bad",player.transform,"sphere");body.GetComponent<MeshRenderer>().shadowCastingMode=ShadowCastingMode.ShadowsOnly;
        // Persist generated meshes/materials; scene remains fully editable after reopening.
        int seq=0;foreach(var pair in Art.Meshes){var mesh=pair.Value;if(!AssetDatabase.Contains(mesh)){Unwrapping.GenerateSecondaryUVSet(mesh);AssetDatabase.CreateAsset(mesh,Unique("Mesh-"+(seq++)+".asset"));}}
        seq=0;foreach(var pair in Art.Materials)if(!AssetDatabase.Contains(pair.Value))AssetDatabase.CreateAsset(pair.Value,Unique("Material-"+(seq++)+".mat"));
        foreach(var mr in outdoor.GetComponentsInChildren<MeshRenderer>())if(!mr.GetComponent<TextMesh>())GameObjectUtility.SetStaticEditorFlags(mr.gameObject,(mr.name=="Garden ground"?0:StaticEditorFlags.ContributeGI)|StaticEditorFlags.BatchingStatic|StaticEditorFlags.ReflectionProbeStatic);
        PlayerSettings.productName="觅食大学";PlayerSettings.companyName="MeiyuanStudio";PlayerSettings.colorSpace=ColorSpace.Linear;PlayerSettings.runInBackground=true;PlayerSettings.defaultScreenWidth=1600;PlayerSettings.defaultScreenHeight=900;PlayerSettings.fullScreenMode=FullScreenMode.Windowed;
        EditorSceneManager.SaveScene(scene,ScenePath);EditorBuildSettings.scenes=new[]{new EditorBuildSettingsScene(ScenePath,true)};AssetDatabase.SaveAssets();Debug.Log("CAMPUS_SCENE_READY "+outdoor.GetComponentsInChildren<MeshRenderer>().Length+" exterior meshes");
    }
    static string Unique(string name)=>AssetDatabase.GenerateUniqueAssetPath("Assets/Game/Generated/"+name);
    static void Rack(int i,Transform parent) {
        Vector3[] locations={new Vector3(5.8f,0,-1.4f),new Vector3(0,0,-3.6f),new Vector3(-5.8f,0,-1.4f)};
        var root=new GameObject("Rack "+(char)('A'+i)).transform;root.SetParent(parent,false);root.localPosition=locations[i];root.localEulerAngles=new Vector3(0,new[]{-27.5f,0,27.5f}[i],0);root.gameObject.AddComponent<RackMarker>().index=i;
        string color=new[]{"#93b5d2","#e7cb83","#e1ae8b"}[i];
        for(int x=-1;x<=1;x+=2)for(int z=-1;z<=1;z+=2)Art.Box("Rack steel post",new Vector3(x*1.75f,1.25f,z*.48f),new Vector3(.07f,2.5f,.07f),"#d8dedc",root,true);
        foreach(float y in new[]{.45f,.95f,1.78f})Art.Box("Wooden shelf",new Vector3(0,y,0),new Vector3(3.6f,.075f,1.12f),"#d6ba96",root,true);
        Art.Box("Canopy",new Vector3(0,2.55f,-.03f),new Vector3(4.2f,.18f,1.85f),color,root);
        for(int n=0;n<9;n++)Art.Box("Canopy cream stripe",new Vector3(-1.85f+n*.46f,2.65f,-.03f),new Vector3(.16f,.025f,1.82f),"#f9f0dd",root);
        Art.Box("Rack fascia",new Vector3(0,2.33f,.87f),new Vector3(3.9f,.3f,.065f),color,root);
        Art.Label(RushModel.RackNames[i]+" · 取餐处",new Vector3(0,2.34f,.92f),.18f,"#fff7e8",root).transform.localEulerAngles=new Vector3(0,180,0);
        for(int s=0;s<5;s++)Art.Label((s+1).ToString(),SlotLocal(s)+new Vector3(0,-.25f,.58f),.06f,"#6b665b",root).transform.localEulerAngles=new Vector3(0,180,0);
    }
    public static Vector3 SlotLocal(int slot)=>new Vector3(slot<3?(slot-1)*1.1f:(slot-3.5f)*1.5f,slot<3?1.22f:2.05f,0);
    static void Tree(Vector3 pos,Transform parent) {
        var root=new GameObject("Campus tree").transform;root.SetParent(parent,false);root.localPosition=pos;
        Art.Cylinder("Trunk",Vector3.up*1.55f,new Vector3(.3f,3.1f,.3f),"#a98a72",root);
        for(int i=0;i<7;i++){float a=i*2.4f;Art.Ball("Tree crown",new Vector3(Mathf.Sin(a)*1.2f,3.3f+(i%3)*.5f,Mathf.Cos(a)*1.2f),new Vector3(2.6f,2.2f,2.6f),i%2==0?"#a6bd91":"#8ea981",root);}
    }
    static void Bench(Vector3 pos,float angle,Transform parent) {
        var root=new GameObject("Wooden campus bench").transform;root.SetParent(parent,false);root.localPosition=pos;root.localEulerAngles=Vector3.up*angle;
        for(int i=0;i<5;i++)Art.Box("Seat slat",new Vector3(0,.5f,-.22f+i*.11f),new Vector3(2,.055f,.095f),"#cba982",root);
        for(int i=0;i<3;i++)Art.Box("Back slat",new Vector3(0,.8f+i*.12f,.28f),new Vector3(2,.09f,.05f),"#cba982",root);
        for(int side=-1;side<=1;side+=2){Art.Box("Bench leg",new Vector3(side*.7f,.25f,0),new Vector3(.1f,.5f,.48f),"#849294",root,true);}
    }
    static void Bike(Vector3 pos,float angle,Transform parent) {
        var root=new GameObject("Student bicycle").transform;root.SetParent(parent,false);root.localPosition=pos;root.localEulerAngles=Vector3.up*angle;
        for(int side=-1;side<=1;side+=2) {
            var rim=Art.Line("Tyre",Art.C("#58616a"),.045f,root);rim.useWorldSpace=false;rim.positionCount=33;
            for(int i=0;i<33;i++){float a=i*Mathf.PI/16;rim.SetPosition(i,new Vector3(side*.57f+Mathf.Cos(a)*.34f,.36f+Mathf.Sin(a)*.34f,0));}
        }
        Art.Box("Bicycle frame",new Vector3(0,.61f,0),new Vector3(1.1f,.055f,.055f),"#a2bccb",root);
        Art.Box("Saddle",new Vector3(-.18f,.95f,0),new Vector3(.27f,.07f,.17f),"#6f777e",root);
        Art.Box("Handlebar",new Vector3(.57f,1.0f,0),new Vector3(.05f,.05f,.42f),"#849294",root);
        Art.Cylinder("Seat post",new Vector3(-.18f,.75f,0),new Vector3(.04f,.4f,.04f),"#849294",root);
        Art.Box("Basket",new Vector3(.73f,.84f,0),new Vector3(.25f,.25f,.32f),"#c7bba9",root);
    }
    static void DormFacade(Transform parent) {
        var root=new GameObject("Meiyuan 6 dormitory building").transform;root.SetParent(parent,false);
        Art.Box("Dorm base",new Vector3(0,.05f,17),new Vector3(18,.12f,15),"#c3b39f",root,true);
        for(int side=-1;side<=1;side+=2)Art.Box("Front wall wing",new Vector3(side*5.5f,6.8f,10),new Vector3(7,13.6f,.35f),"#eee1cb",root,true);
        Art.Box("Entrance header",new Vector3(0,8.5f,10),new Vector3(4,10.2f,.35f),"#eee1cb",root,true);
        for(int floor=0;floor<4;floor++) {
            Art.Box("Floor moulding",new Vector3(0,3.3f+floor*3.1f,9.76f),new Vector3(18,.12f,.25f),"#d8c8af",root);
            for(int side=-1;side<=1;side+=2)for(int w=0;w<3;w++) {
                float x=side*(3.1f+w*2.3f),y=1.6f+floor*3.1f;
                Art.Box("Window frame",new Vector3(x,y,9.76f),new Vector3(1.7f,1.8f,.12f),"#f9f1df",root);
                Art.Box("Pastel window",new Vector3(x,y,9.68f),new Vector3(1.5f,1.6f,.04f),floor%2==0?"#b0c6d3":"#c4bfd0",root);
                Art.Box("Mullion",new Vector3(x,y,9.63f),new Vector3(.045f,1.6f,.03f),"#f9f1df",root);
            }
        }
        Art.Box("Entry awning",new Vector3(0,3.5f,8.8f),new Vector3(5,.16f,2.6f),"#adc2b0",root);
        Art.Label("梅园 6 栋",new Vector3(0,4.0f,9.5f),.32f,"#687e75",root);
        Art.Box("Green delivery window",new Vector3(0,1.1f,9.65f),new Vector3(3,2.1f,.15f),"#95baa1",root);
        Art.Box("Delivery counter",new Vector3(0,.92f,9.13f),new Vector3(3.3f,.12f,.9f),"#d6ba96",root);
        Art.Label("宿舍交餐处",new Vector3(0,1.65f,9.53f),.22f,"#fff9e9",root);
        Art.Label("走进绿色区域，自动送达",new Vector3(0,1.27f,9.52f),.085f,"#fff9e9",root);
        Art.Box("Green delivery area",new Vector3(0,.055f,7.65f),new Vector3(4.7f,.018f,2.2f),"#b4cdb1",root);
        // Visible corridor and stairs connecting the dormitory and courtyard.
        Art.Box("Upper corridor",new Vector3(2,3.95f,21),new Vector3(12,.15f,2),"#dfd3c0",root);
        for(int i=0;i<16;i++)Art.Box("Stair tread",new Vector3(5.5f,.125f+i*.25f,12.5f+i*.5f),new Vector3(1.8f,.25f,.5f),"#e0d5c5",root);
        Art.Box("Upper landing",new Vector3(5.5f,4,21),new Vector3(2,.15f,2),"#e0d5c5",root);
        Art.Box("Building rear wall",new Vector3(0,6.8f,24.2f),new Vector3(18,13.6f,.25f),"#eee1cb",root);
        foreach(int side in new[]{-1,1})Art.Box("Building side wall",new Vector3(side*9.0f,6.8f,17.1f),new Vector3(.25f,13.6f,14.3f),"#eee1cb",root);
        Art.Box("Hallway rear wall",new Vector3(2,5.8f,22.2f),new Vector3(12,3.6f,.18f),"#eee6d8",root);
        Art.Box("Hallway ceiling",new Vector3(2,7.62f,21),new Vector3(12,.12f,3),"#f2e9d9",root);
        Art.Box("Hallway left return",new Vector3(-4,5.8f,21),new Vector3(.16f,3.6f,2.6f),"#eee6d8",root);
        Art.Box("Hallway end return",new Vector3(8,5.8f,21),new Vector3(.16f,3.6f,2.6f),"#eee6d8",root);
        for(int i=0;i<4;i++) {
            float x=-2+i*2.5f;Art.Box("Hall skirting",new Vector3(x,4.16f,22.07f),new Vector3(2.5f,.18f,.04f),"#cdbba2",root);
            Art.Label("6"+(i+1).ToString("00"),new Vector3(x,6.05f,22.07f),.15f,"#778779",root);
        }
        foreach(float x in new[]{4.45f,6.65f})Art.Box("Stairwell side wall",new Vector3(x,3.7f,16.4f),new Vector3(.13f,7.4f,10.6f),"#eee6d8",root);
        Art.Box("Lobby ceiling west",new Vector3(-2.4f,3.94f,16.8f),new Vector3(13.2f,.14f,14.4f),"#eee6d8",root);
        Art.Box("Lobby ceiling east",new Vector3(7.8f,3.94f,16.8f),new Vector3(2.4f,.14f,14.4f),"#eee6d8",root);
        foreach(var pos in new[]{new Vector3(2,6.9f,21),new Vector3(1,2.8f,12)}) {
            var lamp=new GameObject("Corridor soft light");lamp.transform.SetParent(root,false);lamp.transform.localPosition=pos;
            var light=lamp.AddComponent<Light>();light.type=LightType.Point;light.color=Art.C("#fff0d7");light.intensity=5;light.range=11;light.lightmapBakeType=LightmapBakeType.Mixed;
            Art.Box("Ceiling light diffuser",pos+Vector3.up*.3f,new Vector3(.9f,.04f,.28f),"#fff8df",root);
        }
    }
    [MenuItem("Foraging/Bake complete lighting")]
    public static void Bake(){if(!File.Exists(ScenePath))Generate();else EditorSceneManager.OpenScene(ScenePath);if(!Lightmapping.Bake())throw new Exception("Light bake failed");EditorSceneManager.SaveOpenScenes();Debug.Log("CAMPUS_BAKE_OK");}
    public static void Prepare(){Generate();Bake();}
    [MenuItem("Foraging/Build Windows")]
    public static void Build(){
        PickupDemoBuilder.VerifyInputConfiguration();
        RushVerification.Verify();if(!File.Exists(ScenePath))Generate();
        EditorSceneManager.OpenScene(ScenePath);
        foreach(var behaviour in UnityEngine.Object.FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None)) {
            if(behaviour.GetType().Namespace!="Foraging")continue;
            var script=MonoScript.FromMonoBehaviour(behaviour);string path=AssetDatabase.GetAssetPath(script);
            if(string.IsNullOrEmpty(path)||Path.GetFileNameWithoutExtension(path)!=behaviour.GetType().Name)throw new Exception("Unstable scene script reference: "+behaviour.GetType().Name);
        }
        foreach(var tm in UnityEngine.Object.FindObjectsByType<TextMesh>(FindObjectsSortMode.None)){
            var material=tm.GetComponent<MeshRenderer>().sharedMaterial;
            if(material&&material.shader.name=="Foraging/WorldText"){material.mainTexture=null;EditorUtility.SetDirty(material);}
        }
        AssetDatabase.SaveAssets();PlayerSettings.runInBackground=true;Directory.CreateDirectory("Builds/Windows");
        var scenePaths=new System.Collections.Generic.List<string>();
        foreach(var configured in EditorBuildSettings.scenes)if(configured.enabled&&File.Exists(configured.path)&&configured.path!=PickupDemoBuilder.ScenePath&&!scenePaths.Contains(configured.path))scenePaths.Add(configured.path);
        if(!scenePaths.Contains(ScenePath))scenePaths.Add(ScenePath);
        if(File.Exists(PickupDemoBuilder.ScenePath))scenePaths.Add(PickupDemoBuilder.ScenePath);
        EditorBuildSettings.scenes=scenePaths.ConvertAll(path=>new EditorBuildSettingsScene(path,true)).ToArray();
        var report=BuildPipeline.BuildPlayer(new BuildPlayerOptions{scenes=scenePaths.ToArray(),locationPathName="Builds/Windows/ForagingUniversity.exe",target=BuildTarget.StandaloneWindows64,options=BuildOptions.None});
        if(report.summary.result!=BuildResult.Succeeded)throw new Exception("Build failed");Debug.Log("FORAGING_WINDOWS_BUILD_OK");
    }
}
