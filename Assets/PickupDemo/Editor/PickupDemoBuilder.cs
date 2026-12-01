using System;
using System.IO;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Foraging;
using Foraging.Pickup;

public static class PickupDemoBuilder {
    public const string ScenePath="Assets/PickupDemo/Scenes/PickupDemo.unity";
    const string Generated="Assets/PickupDemo/Generated";
    public static void VerifyInputConfiguration(){
        var settings=new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/InputManager.asset")[0]);
        var axes=settings.FindProperty("m_Axes");var configured=new System.Collections.Generic.HashSet<string>();
        for(int i=0;i<axes.arraySize;i++)configured.Add(axes.GetArrayElementAtIndex(i).FindPropertyRelative("m_Name").stringValue);
        var source=File.ReadAllText("Assets/PickupDemo/Runtime/PickupMotor.cs");
        foreach(System.Text.RegularExpressions.Match match in System.Text.RegularExpressions.Regex.Matches(source,"Input\\.GetAxis(?:Raw)?\\(\"([^\"]+)\"\\)"))
            if(!configured.Contains(match.Groups[1].Value))throw new Exception("Pickup Demo uses an unconfigured input axis: "+match.Groups[1].Value);
        Debug.Log("PICKUP_INPUT_CONFIGURATION_OK");
    }
    [MenuItem("Foraging/Pickup Demo/Build phase one")]
    public static void Build(){
        Generate();
        CampusBuilder.Build();
    }
    public static void Generate(){
        Directory.CreateDirectory(Generated);Directory.CreateDirectory("Assets/PickupDemo/Scenes");AssetDatabase.Refresh();
        var configuredScenes=new System.Collections.Generic.List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
        var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
        Art.Materials.Clear();Art.Meshes.Clear();Art.Font=AssetDatabase.LoadAssetAtPath<Font>("Assets/Game/Chinese.ttf");
        var root=new GameObject("Meiyuan pickup pavilion").transform;
        Art.Box("Foundation",new Vector3(0,-.15f,0),new Vector3(11,.3f,10),"#c7bba7",root,true);
        for(int x=0;x<11;x++)for(int z=0;z<10;z++)Art.Part("Terrazzo tile",new Vector3(x-5,.005f,z-4.5f),new Vector3(.988f,.014f,.988f),(x+z)%3==0?"#dfd8c9":"#ece5d8",root,bevel:.007f);
        Art.Box("Back wall",new Vector3(0,1.9f,4.9f),new Vector3(11,3.8f,.18f),"#ece2d0",root,true);
        foreach(int side in new[]{-1,1}){
            Art.Box("Side wall",new Vector3(side*5.4f,1.9f,0),new Vector3(.18f,3.8f,10),"#e9e1d3",root,true);
            Art.Box("Sage lower wall",new Vector3(side*5.28f,.52f,0),new Vector3(.05f,1.04f,10),"#bdcbb7",root);
            Art.Box("Oak wall trim",new Vector3(side*5.23f,1.08f,0),new Vector3(.05f,.05f,10),"#c4ad8c",root);
            for(int z=0;z<3;z++){
                Art.Box("Window recess",new Vector3(side*5.27f,2.33f,-2.6f+z*2.4f),new Vector3(.05f,1.55f,1.8f),"#a6c5cc",root);
                for(int bar=-1;bar<=1;bar++)Art.Box("Window oak mullion",new Vector3(side*5.21f,2.33f,-2.6f+z*2.4f+bar*.86f),new Vector3(.08f,1.65f,.045f),"#f2e8d7",root);
            }
        }
        Art.Box("Entry wall",new Vector3(0,1.9f,-4.9f),new Vector3(11,3.8f,.18f),"#e9e1d3",root,true);
        Art.Box("Entry sage panel",new Vector3(0,1.25f,-4.78f),new Vector3(2.6f,2.5f,.06f),"#8fa692",root);
        Label("梅园生活驿站",new Vector3(0,2.55f,-4.72f),.21f,180,root);
        Art.Box("Ceiling",new Vector3(0,3.87f,0),new Vector3(11,.14f,10),"#f5ecdc",root);
        foreach(float z in new[]{-3f,0f,3f})Art.Box("Ceiling timber beam",new Vector3(0,3.72f,z),new Vector3(10.8f,.17f,.12f),"#c7b295",root);
        var sun=new GameObject("Soft afternoon sun").AddComponent<Light>();sun.type=LightType.Directional;sun.intensity=1.6f;sun.color=Art.C("#fff0d5");sun.transform.rotation=Quaternion.Euler(52,-28,0);sun.shadows=LightShadows.Soft;
        foreach(float x in new[]{-3.5f,0f,3.5f}){
            var lamp=new GameObject("Warm ceiling fill").AddComponent<Light>();lamp.transform.position=new Vector3(x,3.35f,.8f);lamp.type=LightType.Point;lamp.color=Art.C("#ffedcf");lamp.intensity=4;lamp.range=7;
            Art.Cylinder("Milk glass pendant",new Vector3(x,3.48f,.8f),new Vector3(.6f,.12f,.6f),"#fff3d6",root);
        }
        RenderSettings.ambientMode=AmbientMode.Trilight;RenderSettings.ambientSkyColor=Art.C("#cbd9e2");RenderSettings.ambientEquatorColor=Art.C("#c9c6b5");RenderSettings.ambientGroundColor=Art.C("#ada28d");RenderSettings.ambientIntensity=1;
        RenderSettings.skybox=null;
        var volume=new GameObject("Demo color and lighting").AddComponent<Volume>();volume.isGlobal=true;var profile=ScriptableObject.CreateInstance<VolumeProfile>();profile.Add<Tonemapping>().mode.Override(TonemappingMode.ACES);profile.Add<ColorAdjustments>().postExposure.Override(-.15f);volume.sharedProfile=profile;
        AssetDatabase.CreateAsset(profile,AssetDatabase.GenerateUniqueAssetPath(Generated+"/Lighting.asset"));
        var rack=new GameObject("A - independent takeout rack").transform;rack.SetParent(root);rack.position=new Vector3(0,0,3.5f);
        foreach(float x in new[]{-1.86f,1.86f})foreach(float z in new[]{-.48f,.48f})Art.Box("Powder coated post",new Vector3(x,1.35f,z),new Vector3(.085f,2.7f,.085f),"#8aa7a5",rack,true);
        foreach(float y in new[]{.22f,.92f,1.74f}){
            Art.Box("Solid oak shelf",new Vector3(0,y,0),new Vector3(3.9f,.09f,1.12f),"#cdb18b",rack,true);
            Art.Box("Shelf edge trim",new Vector3(0,y,-.58f),new Vector3(3.94f,.12f,.045f),"#8ba5a1",rack);
        }
        Art.Box("Rack header",new Vector3(0,2.65f,0),new Vector3(4.05f,.35f,1.2f),"#8faeae",rack,true);
        Label("A  /  梅园取餐架",new Vector3(0,2.65f,-.615f),.19f,0,rack);
        for(int i=0;i<6;i++){
            int column=i%3,row=i/3;
            float y=(row==0?.92f:1.74f)+.045f+.216f;
            var bag=CreateBag(i,rack);bag.transform.localPosition=new Vector3((column-1)*1.13f,y,-.13f);
            Label($"A-{i+1:00}",new Vector3((column-1)*1.13f,(row==0?.92f:1.74f)-.025f,-.611f),.058f,0,rack);
        }
        Art.Plant(new Vector3(-3.55f,0,3.5f),2.1f,root);Art.Plant(new Vector3(3.65f,0,3.65f),1.7f,root);
        Art.Box("Campus bulletin frame",new Vector3(-3.35f,2.1f,4.75f),new Vector3(1.6f,1.2f,.1f),"#bda181",root);
        Art.Box("Campus bulletin",new Vector3(-3.35f,2.1f,4.68f),new Vector3(1.45f,1.05f,.02f),"#f4e8ce",root);
        Label("文明取餐\n核对尾号 · 轻拿轻放",new Vector3(-3.35f,2.1f,4.65f),.16f,0,root);
        Label("热饭在等你。",new Vector3(3.35f,2.5f,4.77f),.17f,0,root);
        for(int slat=0;slat<5;slat++)Art.Box("Bench oak slat",new Vector3(-4.0f,.46f,-1+slat*.11f),new Vector3(1.6f,.065f,.095f),"#c6a785",root);
        foreach(float x in new[]{-4.6f,-3.4f})Art.Box("Bench leg",new Vector3(x,.22f,-.78f),new Vector3(.09f,.44f,.5f),"#879a91",root,true);
        Art.Box("Bench seat collision",new Vector3(-4,.43f,-.78f),new Vector3(1.6f,.07f,.55f),"#c6a785",root,true);
        Art.Plant(new Vector3(-4,0,-3.6f),1.25f,root);
        for(int i=0;i<5;i++)Art.Box("Floor guide",new Vector3(.0f,.018f,-1.8f+i*.63f),new Vector3(.06f,.008f,.32f),"#92aa9a",root);
        Label("A  取餐区",new Vector3(0,.03f,1.55f),.13f,0,root).transform.localRotation=Quaternion.Euler(90,0,0);
        var player=new GameObject("Demo first person player");player.transform.position=new Vector3(0,.06f,-2.7f);
        var body=player.AddComponent<CharacterController>();body.height=1.8f;body.center=Vector3.up*.9f;body.radius=.3f;body.skinWidth=.025f;body.stepOffset=.18f;
        var camera=new GameObject("Demo camera").AddComponent<Camera>();camera.tag="MainCamera";camera.transform.SetParent(player.transform,false);camera.transform.localPosition=new Vector3(0,1.67f,0);camera.fieldOfView=66;camera.nearClipPlane=.045f;camera.farClipPlane=50;camera.backgroundColor=Art.C("#d9e2dc");camera.clearFlags=CameraClearFlags.SolidColor;camera.gameObject.AddComponent<AudioListener>();camera.GetUniversalAdditionalCameraData().renderPostProcessing=true;
        var motor=player.AddComponent<PickupMotor>();motor.view=camera;
        var inspection=new GameObject("Safe rack inspection camera pose").transform;inspection.position=new Vector3(.7f,1.85f,.45f);inspection.rotation=Quaternion.LookRotation(new Vector3(.7f,1.50f,3.5f)-inspection.position);
        var demo=new GameObject("Independent pickup lifecycle").AddComponent<PickupDemoController>();demo.font=Art.Font;demo.motor=motor;demo.rack=rack;demo.inspectionPose=inspection;
        int sequence=0;foreach(var pair in Art.Meshes)if(!AssetDatabase.Contains(pair.Value))AssetDatabase.CreateAsset(pair.Value,AssetDatabase.GenerateUniqueAssetPath(Generated+"/Mesh-"+(sequence++)+".asset"));
        sequence=0;foreach(var pair in Art.Materials)if(!AssetDatabase.Contains(pair.Value))AssetDatabase.CreateAsset(pair.Value,AssetDatabase.GenerateUniqueAssetPath(Generated+"/Material-"+(sequence++)+".mat"));
        EditorSceneManager.SaveScene(scene,ScenePath);configuredScenes.RemoveAll(s=>s.path==ScenePath);configuredScenes.Add(new EditorBuildSettingsScene(ScenePath,true));EditorBuildSettings.scenes=configuredScenes.ToArray();AssetDatabase.SaveAssets();
        Debug.Log("PICKUP_PHASE_ONE_SCENE_READY six independent bags / twelve handles");
    }
    public static void PolishAndBuild(){
        EditorSceneManager.OpenScene(ScenePath);
        var demo=UnityEngine.Object.FindFirstObjectByType<PickupDemoController>();demo.inspectionPose.position=new Vector3(.7f,1.85f,.45f);demo.inspectionPose.rotation=Quaternion.LookRotation(new Vector3(.7f,1.5f,3.5f)-demo.inspectionPose.position);
        foreach(var light in UnityEngine.Object.FindObjectsByType<Light>(FindObjectsSortMode.None))if(light.type==LightType.Point)light.intensity=4;
        var profile=UnityEngine.Object.FindFirstObjectByType<Volume>().sharedProfile;if(profile.TryGet<ColorAdjustments>(out var adjust)){adjust.postExposure.Override(-.15f);EditorUtility.SetDirty(profile);}
        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());EditorSceneManager.SaveOpenScenes();AssetDatabase.SaveAssets();CampusBuilder.Build();
    }
    static TextMesh Label(string text,Vector3 position,float scale,float yaw,Transform parent){var label=Art.Label(text,position,scale,"#405956",parent);label.transform.localRotation=Quaternion.Euler(0,yaw,0);return label;}
    static PickupBagView CreateBag(int index,Transform parent){
        var root=new GameObject("Pickup bag A-"+(index+1)).transform;root.SetParent(parent,false);
        var bag=root.gameObject.AddComponent<PickupBagView>();bag.code=$"A-{index+1:00} · {new[]{"小黄外卖","小蓝外卖","牛皮纸袋"}[index%3]}";bag.description="尾号 "+(8101+index*17)+"\n独立袋体 · 两个独立提手\n提手 A：袋口前侧\n提手 B：袋口后侧\n放置状态：货架承托";
        // Rounded fabric/paper contour with subtle unevenness, rather than a primitive box.
        const int segments=40,rings=13;var vertices=new Vector3[(rings+1)*segments+2];var uv=new Vector2[vertices.Length];var triangles=new System.Collections.Generic.List<int>();
        for(int r=0;r<=rings;r++)for(int n=0;n<segments;n++){
            float t=(float)r/rings,a=n*Mathf.PI*2/segments;
            float bulge=.87f+.13f*Mathf.Sin(t*Mathf.PI);float crease=1+.014f*Mathf.Cos(a*6+t*9);
            float x=Mathf.Sign(Mathf.Cos(a))*Mathf.Pow(Mathf.Abs(Mathf.Cos(a)),.45f)*.224f*bulge*crease;
            float z=Mathf.Sign(Mathf.Sin(a))*Mathf.Pow(Mathf.Abs(Mathf.Sin(a)),.65f)*.132f*bulge;
            vertices[r*segments+n]=new Vector3(x,(t-.5f)*.432f,z);uv[r*segments+n]=new Vector2((float)n/segments,t);
            if(r<rings){int next=(n+1)%segments,k=r*segments+n,j=r*segments+next;triangles.AddRange(new[]{k,k+segments,j,j,k+segments,j+segments});}
        }
        int bottom=vertices.Length-2,top=vertices.Length-1;vertices[bottom]=Vector3.down*.216f;vertices[top]=Vector3.up*.216f;
        for(int n=0;n<segments;n++){int next=(n+1)%segments;triangles.AddRange(new[]{bottom,n,next,top,rings*segments+next,rings*segments+n});}
        var mesh=new Mesh{name="Soft takeout bag"};mesh.vertices=vertices;mesh.uv=uv;mesh.triangles=triangles.ToArray();mesh.RecalculateNormals();mesh.RecalculateBounds();
        root.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;root.gameObject.AddComponent<MeshRenderer>().sharedMaterial=Art.Mat(Art.BagColors[index%3]);Art.Meshes["Demo soft bag "+index]=mesh;
        var collider=root.gameObject.AddComponent<BoxCollider>();collider.size=new Vector3(.44f,.432f,.26f);
        Art.Box("Folded bag mouth",new Vector3(0,.207f,0),new Vector3(.4f,.024f,.22f),"#e7d8b8",root);
        Art.Box("Receipt",new Vector3(0,.005f,-.134f),new Vector3(.255f,.24f,.008f),"#fff6e4",root);
        Art.Box("Seal",new Vector3(.02f,.15f,-.138f),new Vector3(.16f,.065f,.01f),index%2==0?"#cd9479":"#99ac8a",root);
        Label((8101+index*17).ToString(),new Vector3(0,.025f,-.142f),.052f,0,root);
        Label("梅园 · 轻拿轻放",new Vector3(0,-.05f,-.142f),.019f,0,root);
        for(int h=0;h<2;h++){
            var handle=new GameObject(h==0?"Handle A - front":"Handle B - back").transform;handle.SetParent(root,false);bag.handles[h]=handle;
            var line=handle.gameObject.AddComponent<LineRenderer>();line.useWorldSpace=false;line.positionCount=25;line.widthMultiplier=.013f;line.numCornerVertices=4;line.numCapVertices=4;line.sharedMaterial=Art.Mat("#f1deb9");
            for(int n=0;n<25;n++){float a=n*Mathf.PI/24;line.SetPosition(n,new Vector3(-Mathf.Cos(a)*.132f,.21f+Mathf.Sin(a)*.19f,h==0?-.084f:.084f));}
            foreach(int side in new[]{-1,1})Art.Box("Reinforced strap attachment",new Vector3(side*.132f,.17f,h==0?-.115f:.115f),new Vector3(.028f,.08f,.012f),"#e5ce9f",root);
        }
        var halo=Art.Cylinder("Selection ring",new Vector3(0,-.209f,0),new Vector3(.59f,.012f,.38f),"#79bba2",root);bag.highlight=halo.GetComponent<Renderer>();bag.highlight.enabled=false;
        return bag;
    }
}
