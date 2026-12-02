using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEditor;
using UnityEditor.Animations;
using Foraging.Character;
using O=Foraging.Character.Authoring.OrganicMesh;

public static class HeroAuthor {
    const string Version="sage-campus-21";
    const string Folder="Assets/CharacterRemaster/GeneratedV21";
    static Dictionary<string,Material> materials;
    struct Influence {public Transform bone;public Vector3 a,b;public float width;}
    static Transform Bone(string name,Transform parent,Vector3 world){var t=new GameObject(name).transform;t.SetParent(parent,false);t.position=world;return t;}
    static Material Mat(string name,string color,float smooth=.2f) {
        if(materials.TryGetValue(name,out var mat))return mat;
        mat=new Material(Shader.Find("Universal Render Pipeline/Lit")){name=name};ColorUtility.TryParseHtmlString(color,out var c);mat.SetColor("_BaseColor",c);mat.SetFloat("_Smoothness",smooth);mat.SetFloat("_Metallic",0);
        AssetDatabase.CreateAsset(mat,Folder+"/"+name+".mat");materials[name]=mat;return mat;
    }
    static BoneWeight Weights(Vector3 p,Influence[] influences) {
        float[] best={0,0,0,0};int[] ids={0,0,0,0};
        for(int i=0;i<influences.Length;i++) {
            var x=influences[i];var ab=x.b-x.a;float t=Mathf.Clamp01(Vector3.Dot(p-x.a,ab)/Mathf.Max(ab.sqrMagnitude,.00001f));
            float distance=(p-x.a-ab*t).magnitude;float score=1/Mathf.Pow(.012f+distance,4);
            for(int j=0;j<4;j++)if(score>best[j]){for(int k=3;k>j;k--){best[k]=best[k-1];ids[k]=ids[k-1];}best[j]=score;ids[j]=i;break;}
        }
        float sum=best.Sum();return new BoneWeight{boneIndex0=ids[0],weight0=best[0]/sum,boneIndex1=ids[1],weight1=best[1]/sum,boneIndex2=ids[2],weight2=best[2]/sum,boneIndex3=ids[3],weight3=best[3]/sum};
    }
    static SkinnedMeshRenderer Skin(string name,Mesh mesh,Transform root,Transform[] bones,Func<Vector3,BoneWeight> weights,Material mat) {
        mesh.boneWeights=mesh.vertices.Select(weights).ToArray();mesh.bindposes=bones.Select(b=>b.worldToLocalMatrix*root.localToWorldMatrix).ToArray();
        AssetDatabase.CreateAsset(mesh,Folder+"/"+name+".asset");
        var go=new GameObject(name);go.transform.SetParent(root,false);var skin=go.AddComponent<SkinnedMeshRenderer>();skin.sharedMesh=mesh;skin.bones=bones;skin.rootBone=bones[0];skin.sharedMaterial=mat;skin.updateWhenOffscreen=true;skin.quality=SkinQuality.Bone4;skin.localBounds=new Bounds(mesh.bounds.center,mesh.bounds.size+Vector3.one*.65f);return skin;
    }
    static BoneWeight Rigid(int bone)=>new BoneWeight{boneIndex0=bone,weight0=1};
    static BoneWeight Mix(BoneWeight a,BoneWeight b,float t){var entries=new Dictionary<int,float>();void Add(BoneWeight w,float amount){int[] ids={w.boneIndex0,w.boneIndex1,w.boneIndex2,w.boneIndex3};float[] v={w.weight0,w.weight1,w.weight2,w.weight3};for(int k=0;k<4;k++){if(!entries.ContainsKey(ids[k]))entries[ids[k]]=0;entries[ids[k]]+=v[k]*amount;}}Add(a,1-t);Add(b,t);var ranked=entries.OrderByDescending(x=>x.Value).Take(4).ToArray();float sum=ranked.Sum(x=>x.Value);return new BoneWeight{boneIndex0=ranked[0].Key,weight0=ranked[0].Value/sum,boneIndex1=ranked.Length>1?ranked[1].Key:0,weight1=ranked.Length>1?ranked[1].Value/sum:0,boneIndex2=ranked.Length>2?ranked[2].Key:0,weight2=ranked.Length>2?ranked[2].Value/sum:0,boneIndex3=ranked.Length>3?ranked[3].Key:0,weight3=ranked.Length>3?ranked[3].Value/sum:0};}
    static Mesh Surface(string name,Vector3 min,Vector3 max,float step,Func<Vector3,float> field)=>O.Reduce(O.Surface(name,min,max,step,field),step*1.55f);
    static Mesh SurfaceFine(string name,Vector3 min,Vector3 max,float step,Func<Vector3,float> field)=>O.Reduce(O.Surface(name,min,max,step,field),step*1.30f);
    static float Hash(int i,int salt){float x=Mathf.Sin((i+1)*12.9898f+salt*78.233f)*43758.5453f;return x-Mathf.Floor(x);}
    public static void CreateAndBuild(){
        Create();
        HeroBuild.Build();
    }
    static BoneWeight PantsWeight(Vector3 p){
        int thigh=p.x<0?11:14;
        float thighBlend=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.957f,.73f,p.y));
        float inseamBlend=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.004f,.075f,Mathf.Abs(p.x)));
        float belowCrotch=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.755f,.70f,p.y));
        float leg=thighBlend*Mathf.Max(inseamBlend,belowCrotch);
        float shin=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.56f,.38f,p.y));
        var weights=new[]{(bone:0,weight:1f-leg),(bone:thigh,weight:leg*(1f-shin)),(bone:thigh+1,weight:leg*shin)};
        Array.Sort(weights,(a,b)=>b.weight.CompareTo(a.weight));
        return new BoneWeight{
            boneIndex0=weights[0].bone,weight0=weights[0].weight,
            boneIndex1=weights[1].bone,weight1=weights[1].weight,
            boneIndex2=weights[2].bone,weight2=weights[2].weight
        };
    }
    public static void RebuildTrousers(){
        var existing=AssetDatabase.LoadAssetAtPath<Mesh>(Folder+"/Trousers_Plain.asset");
        if(!existing)throw new InvalidOperationException("Create the protagonist before rebuilding the trousers.");
        var replacement=HumanTailor.Pants();
        replacement.bindposes=existing.bindposes;
        replacement.boneWeights=replacement.vertices.Select(PantsWeight).ToArray();
        EditorUtility.CopySerialized(replacement,existing);
        UnityEngine.Object.DestroyImmediate(replacement);
        EditorUtility.SetDirty(existing);
        AssetDatabase.SaveAssets();
        HeroBuild.Build();
    }
    public static void Create() {
        Directory.CreateDirectory(Folder);Directory.CreateDirectory("Assets/CharacterRemaster/Resources");AssetDatabase.Refresh();
        if(File.Exists(Folder+"/HeroFullBody.prefab"))throw new Exception("This authored version exists; preserve it and use a new version folder.");
        materials=new Dictionary<string,Material>();
        var skin=Mat("WarmSkin","#edc6a4",.15f);
        var green=Mat("SageCotton","#929c75",.14f);
        var ribbing=Mat("SageRibbing","#87936c",.13f);
        var lip=Mat("WarmSmile","#aa7258",.15f);
        var beige=Mat("SandCotton","#d3bb96",.12f);
        var hair=Mat("SoftBrownHair","#63432f",.23f);var eyes=Mat("WarmDarkEyes","#342720",.30f);var white=Mat("EyeCream","#eaddc9",.15f);
        var nail=Mat("FingernailPlate","#e9cdba",.34f);var gloss=Mat("EyeHighlight","#fbf7ef",.55f);
        skin.SetFloat("_ReceiveShadows",0);skin.EnableKeyword("_RECEIVE_SHADOWS_OFF");skin.SetFloat("_SpecularHighlights",0);EditorUtility.SetDirty(skin);
        var left=CreateArm(true,skin,green,ribbing,nail);var right=CreateArm(false,skin,green,ribbing,nail);
        var root=new GameObject("Campus protagonist");
        var hips=Bone("Hips",root.transform,new Vector3(0,.94f,0));var spine=Bone("Spine",hips,new Vector3(0,1.15f,0));var chest=Bone("Chest",spine,new Vector3(0,1.38f,0));var neck=Bone("Neck",chest,new Vector3(0,1.50f,0));var head=Bone("Head",neck,new Vector3(0,1.625f,0));
        var transforms=new List<Transform>{hips,spine,chest,neck,head};var influences=new List<Influence>{
            new Influence{bone=hips,a=new Vector3(0,.85f,0),b=new Vector3(0,1.01f,0)},new Influence{bone=spine,a=new Vector3(0,1.01f,0),b=new Vector3(0,1.28f,0)},new Influence{bone=chest,a=new Vector3(0,1.28f,0),b=new Vector3(0,1.45f,0)},new Influence{bone=neck,a=new Vector3(0,1.45f,0),b=new Vector3(0,1.52f,0)},new Influence{bone=head,a=new Vector3(0,1.52f,0),b=new Vector3(0,1.80f,0)}};
        var fullHands=new HeroHandRig[2];
        for(int h=0;h<2;h++) {
            float side=h==0?-1:1;string prefix=h==0?"Left":"Right";
            Vector3 s=HumanTailor.UpperArmRoot(side),e=HumanTailor.Elbow(side),w=HumanTailor.Wrist(side);
            var shoulder=Bone(prefix+"Shoulder",chest,HumanTailor.ShoulderRoot(side));var upper=Bone(prefix+"UpperArm",shoulder,s);var lower=Bone(prefix+"Forearm",upper,e);
            transforms.AddRange(new[]{shoulder,upper,lower});influences.AddRange(new[]{new Influence{bone=shoulder,a=new Vector3(side*.140f,1.418f,.002f),b=s},new Influence{bone=upper,a=s,b=e},new Influence{bone=lower,a=e,b=w}});
            var instance=(GameObject)PrefabUtility.InstantiatePrefab(h==0?left:right);instance.name=prefix+"SharedHand";instance.transform.SetParent(lower,false);
            Vector3 direction=(w-e).normalized;instance.transform.position=w+direction*.075f;instance.transform.rotation=Quaternion.FromToRotation(Vector3.up,direction)*Quaternion.Euler(0,180,0);
            var rig=instance.GetComponent<HeroHandRig>();rig.FullBodyMode();fullHands[h]=rig;
        }
        for(int h=0;h<2;h++) {
            float side=h==0?-1:1;string prefix=h==0?"Left":"Right";
            var thigh=Bone(prefix+"Thigh",hips,HumanTailor.HipJoint(side));var shin=Bone(prefix+"Shin",thigh,HumanTailor.KneeJoint(side));var foot=Bone(prefix+"Foot",shin,HumanTailor.AnkleJoint(side));
            transforms.AddRange(new[]{thigh,shin,foot});influences.AddRange(new[]{new Influence{bone=thigh,a=thigh.position,b=shin.position},new Influence{bone=shin,a=shin.position,b=foot.position},new Influence{bone=foot,a=foot.position,b=foot.position+Vector3.forward*.14f}});
        }
        var bones=transforms.ToArray();var inf=influences.ToArray();
        BoneWeight Subset(Vector3 p,int[] indices){var w=Weights(p,indices.Select(i=>inf[i]).ToArray());w.boneIndex0=indices[w.boneIndex0];w.boneIndex1=indices[w.boneIndex1];w.boneIndex2=indices[w.boneIndex2];w.boneIndex3=indices[w.boneIndex3];return w;}
        BoneWeight SleeveWeight(Vector3 p){var torso=Subset(p,new[]{0,1,2});var arm=Subset(p,p.x<0?new[]{5,6,7}:new[]{8,9,10});
            // Outboard of the deltoid the fabric must follow the arm as one piece, not split across the tube.
            float outboard=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.150f,.215f,Mathf.Abs(p.x)));
            float buried=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.105f,.140f,Mathf.Abs(p.x)));
            float belowShoulder=Mathf.SmoothStep(0,1,Mathf.InverseLerp(1.330f,1.250f,p.y));
            return Mix(torso,arm,Mathf.Max(outboard,belowShoulder*buried));}
        BoneWeight ArmRig(Vector3 p)=>Subset(p,p.x<0?new[]{5,6,7}:new[]{8,9,10});
        Skin("Sweater_Plain_Torso",HumanTailor.Torso(),root.transform,bones,p=>Subset(p,new[]{0,1,2}),green);
        Skin("Neckline_Ribbing",HumanTailor.Collar(),root.transform,bones,p=>Subset(p,new[]{1,2}),ribbing);
        Skin("Sleeves_Tailored",O.Merge("Tailored sleeves",new List<Mesh>{HumanTailor.Sleeve(-1),HumanTailor.Sleeve(1)}),root.transform,bones,SleeveWeight,green);
        Skin("Ribbed_Sleeve_Cuffs",O.Merge("Plain sleeve hems",new List<Mesh>{HumanTailor.Cuff(-1),HumanTailor.Cuff(1)}),root.transform,bones,ArmRig,ribbing);
        Skin("Trousers_Plain",HumanTailor.Pants(),root.transform,bones,PantsWeight,beige);
        Skin("Ankles",O.Merge("Skin above sneakers",new List<Mesh>{HumanTailor.Ankle(-1),HumanTailor.Ankle(1)}),
            root.transform,bones,p=>Rigid(p.x<0?13:16),skin);
        AddCampusSneakers(root.transform,bones);
        var headParts=new List<Mesh>{HumanTailor.Head()};
        for(int side=-1;side<=1;side+=2) {
            headParts.Add(Surface("Ear",new Vector3(side*.104f-.024f,1.572f,-.024f),new Vector3(side*.104f+.024f,1.666f,.024f),.003f,p=>O.Ellipsoid(p,new Vector3(side*.0955f,1.618f,.001f),new Vector3(.0155f,.0285f,.0165f))));
            Vector3[] lid=new Vector3[9];float[] lr=new float[9];
            for(int j=0;j<9;j++){float t=j/8f;float x=side*Mathf.Lerp(.0220f,.0520f,t);float y=1.6460f+.0060f*Mathf.Sin(t*Mathf.PI);
                lid[j]=new Vector3(x,y,HumanTailor.FaceZ(y,x,.0018f));lr[j]=.00115f;}
            headParts.Add(O.Tube("Upper eyelid",lid,lr,8));
        }
        Skin("Face_Neck_Ears_Continuous",O.Merge("Face neck ears",headParts),root.transform,bones,p=>{float f=Mathf.SmoothStep(0,1,Mathf.InverseLerp(1.48f,1.535f,p.y));return new BoneWeight{boneIndex0=3,boneIndex1=4,weight0=1-f,weight1=f};},skin);
        var eyeWhites=new List<Mesh>();var highlights=new List<Mesh>();var expression=new List<Mesh>();
        for(int side=-1;side<=1;side+=2) {
            float eyeX=side*.0365f,eyeY=1.6360f,eyeZ=HumanTailor.FaceZ(eyeY,eyeX,-.0028f);
            eyeWhites.Add(Surface("Eye socket",new Vector3(eyeX-.022f,eyeY-.019f,eyeZ-.010f),new Vector3(eyeX+.022f,eyeY+.019f,eyeZ+.010f),.0022f,p=>O.Ellipsoid(p,new Vector3(eyeX,eyeY,eyeZ-.0014f),new Vector3(.0134f,.0172f,.0052f))));
            Vector3 spark=new Vector3(eyeX-side*.0052f,eyeY+.0062f,eyeZ+.0062f);
            highlights.Add(Surface("Eye highlight",spark-new Vector3(.007f,.007f,.007f),spark+new Vector3(.007f,.007f,.007f),.0009f,p=>O.Ellipsoid(p,spark,new Vector3(.0029f,.0034f,.0025f))));
            Vector3[] brow=new Vector3[9];float[] br=new float[9];
            for(int j=0;j<9;j++){float t=j/8f;float x=side*Mathf.Lerp(.020f,.055f,t);float y=1.6620f+.0040f*Mathf.Sin(t*Mathf.PI*.75f)-.0030f*t;
                brow[j]=new Vector3(x,y,HumanTailor.FaceZ(y,x,.0035f));br[j]=.0026f*Mathf.Sin(.25f+t*2.5f)+.0009f;}
            expression.Add(O.Tube("Brow",brow,br,7));
        }
        Vector3[] mouth=new Vector3[13];float[] mr=new float[13];
        for(int i=0;i<13;i++){float t=i/12f;float x=Mathf.Lerp(-.0210f,.0210f,t);float y=1.5865f+.0031f*Mathf.Pow((t-.5f)*2,2);
            mouth[i]=new Vector3(x,y,HumanTailor.FaceZ(y,x,.0015f));mr[i]=Mathf.Lerp(.00055f,.00115f,Mathf.Sin(t*Mathf.PI));}
        Skin("Face_Smile",O.Tube("Quiet smile",mouth,mr,9),root.transform,bones,p=>Rigid(4),lip);
        // The camera reads the eye mesh midpoint. Preserve the original mesh so
        // changing the character's appearance preserves the exact first-person anchor.
        var previousEyes=AssetDatabase.LoadAssetAtPath<Mesh>("Assets/CharacterRemaster/GeneratedV20/Eyes.asset");
        if(!previousEyes)throw new InvalidOperationException("The original first-person eye mesh is missing.");
        Skin("Eyes",UnityEngine.Object.Instantiate(previousEyes),root.transform,bones,p=>Rigid(4),eyes);
        Skin("EyeSurface",O.Merge("Eye cream",eyeWhites),root.transform,bones,p=>Rigid(4),white);
        Skin("EyeHighlights",O.Merge("Catchlights",highlights),root.transform,bones,p=>Rigid(4),gloss);
        Skin("Brows",O.Merge("Soft curved brows",expression),root.transform,bones,p=>Rigid(4),hair);
        var skull=new Vector3(0,1.652f,-.006f);var hairInner=new Vector3(.099f,.125f,.092f);var capOuter=new Vector3(.108f,.135f,.101f);var hairOuter=new Vector3(.111f,.140f,.105f);
        var hairs=new List<Mesh>();
        hairs.Add(SurfaceFine("Recessed hair foundation",new Vector3(-.132f,1.520f,-.136f),new Vector3(.132f,1.810f,.124f),.0052f,p=>{
            float shell=Mathf.Max(O.Ellipsoid(p,skull,capOuter),-O.Ellipsoid(p,skull,hairInner));
            float forward=Mathf.SmoothStep(0,1,Mathf.InverseLerp(-.055f,.065f,p.z));
            float line=1.580f+.129f*forward-.028f*Mathf.Max(0,(Mathf.Abs(p.x)-.058f)/.048f)*(1-forward);
            return Mathf.Max(shell,line-p.y);}));
        Vector3 Scalp(float azimuth,float polar)=>new Vector3(Mathf.Sin(polar)*Mathf.Sin(azimuth)*hairOuter.x,skull.y+Mathf.Cos(polar)*hairOuter.y,skull.z+Mathf.Sin(polar)*Mathf.Cos(azimuth)*hairOuter.z);
        // Sample the ellipsoid arc, rather than a chord buried below the cap. Each lock stays visible.
        for(int i=0;i<32;i++){
            float azimuth=((i+.5f)*2.39996f)%(Mathf.PI*2),seed=Hash(i,1),jitter=Hash(i,2);
            float startPolar=.12f+.40f*seed;
            float endPolar=Mathf.Cos(azimuth)>.34f?1.20f+.20f*jitter:1.95f+.24f*jitter;
            var pts=new Vector3[16];var rad=new float[16];
            for(int j=0;j<16;j++){float t=j/15f;float az=azimuth+Mathf.Sin(t*Mathf.PI)*(.22f+.13f*seed);float polar=Mathf.Lerp(startPolar,endPolar,t);var p=Scalp(az,polar);var normal=new Vector3(p.x/(hairOuter.x*hairOuter.x),(p.y-skull.y)/(hairOuter.y*hairOuter.y),(p.z-skull.z)/(hairOuter.z*hairOuter.z)).normalized;
                pts[j]=p+normal*(.002f+.004f*Mathf.Sin(t*Mathf.PI));rad[j]=.0145f*Mathf.Pow(1-t,.72f)+.0025f+Mathf.Sin(t*Mathf.PI)*.0032f;}
            hairs.Add(O.Tube("Swept scalp lock",pts,rad,12,.56f));
        }
        // Two staggered rows of short curved fringe; varied tips leave small, natural gaps.
        for(int layer=0;layer<2;layer++)for(int i=0;i<(layer==0?7:8);i++){
            int count=layer==0?7:8;float u=(i+.35f)/(count-.25f),x=Mathf.Lerp(-.094f,.087f,u);float seed=Hash(i+layer*31,7);
            Vector3 start=new Vector3(x*(layer==0?.64f:.78f)-.010f,layer==0?1.756f:1.730f,layer==0?.061f:.090f);
            float endY=(layer==0?1.703f:1.675f)+.015f*seed-Mathf.Abs(x)*.062f;
            Vector3 end=new Vector3(x+(x>-.025f?.011f:-.009f)+.004f*Mathf.Sin(i*2.1f),endY,HumanTailor.FaceZ(endY,x,layer==0?.010f:.007f));
            Vector3 control=Vector3.Lerp(start,end,.5f)+new Vector3((x>-.025f?.010f:-.006f),.010f,layer==0?.026f:.014f);
            var pts=new Vector3[14];var rad=new float[14];
            for(int j=0;j<14;j++){float t=j/13f;pts[j]=(1-t)*(1-t)*start+2*(1-t)*t*control+t*t*end;rad[j]=(layer==0?.017f:.0125f)*Mathf.Pow(1-t,.65f)+.0018f;}
            hairs.Add(O.Tube("Staggered fringe lock",pts,rad,12,.58f));
        }
        Skin("Hair_Swept_Clumps",O.Merge("Hair",hairs),root.transform,bones,p=>Rigid(4),hair);
        var bodyRig=root.AddComponent<HeroBodyRig>();bodyRig.leftHand=fullHands[0];bodyRig.rightHand=fullHands[1];
        var animator=root.AddComponent<Animator>();animator.applyRootMotion=false;animator.cullingMode=AnimatorCullingMode.AlwaysAnimate;
        var avatar=AvatarBuilder.BuildGenericAvatar(root,"");avatar.name="Campus student generic skeletal avatar";AssetDatabase.CreateAsset(avatar,Folder+"/HeroGenericAvatar.asset");animator.avatar=avatar;
        animator.runtimeAnimatorController=CreateAnimations(root.transform,bones);bodyRig.animator=animator;bodyRig.surfaces=root.GetComponentsInChildren<SkinnedMeshRenderer>(true);
        var full=PrefabUtility.SaveAsPrefabAsset(root,Folder+"/HeroFullBody.prefab");UnityEngine.Object.DestroyImmediate(root);
        var resources=AssetDatabase.LoadAssetAtPath<HeroResources>("Assets/CharacterRemaster/Resources/HeroResources.asset");if(!resources){resources=ScriptableObject.CreateInstance<HeroResources>();AssetDatabase.CreateAsset(resources,"Assets/CharacterRemaster/Resources/HeroResources.asset");}resources.fullBody=full;resources.leftArm=left;resources.rightArm=right;resources.version=Version;EditorUtility.SetDirty(resources);
        AssetDatabase.SaveAssets();Debug.Log("HERO_ASSETS_CREATED: knit neckline, straight trousers, campus sneakers, shared hands and V20 eye anchor");
    }
    static void AddCampusSneakers(Transform root,Transform[] bones){
        const string sourcePath="Assets/CharacterRemaster/GeneratedV19/HeroFullBody.prefab";
        var source=AssetDatabase.LoadAssetAtPath<GameObject>(sourcePath);
        if(!source)throw new InvalidOperationException("The authored campus sneakers are missing.");
        var footwear=source.GetComponentsInChildren<SkinnedMeshRenderer>(true)
            .Where(renderer=>renderer.name.StartsWith("Sneaker_",StringComparison.Ordinal)).ToArray();
        if(footwear.Length!=5)throw new InvalidOperationException("Incomplete campus sneaker meshes.");
        var byName=bones.ToDictionary(bone=>bone.name);
        foreach(var original in footwear){
            var shoe=new GameObject(original.name);
            shoe.transform.SetParent(root,false);
            shoe.transform.SetLocalPositionAndRotation(original.transform.localPosition,original.transform.localRotation);
            shoe.transform.localScale=original.transform.localScale;
            var copy=shoe.AddComponent<SkinnedMeshRenderer>();
            copy.sharedMesh=original.sharedMesh;
            copy.sharedMaterials=original.sharedMaterials;
            copy.bones=original.bones.Select(bone=>byName[bone.name]).ToArray();
            copy.rootBone=byName[original.rootBone.name];
            copy.quality=original.quality;
            copy.localBounds=original.localBounds;
            copy.updateWhenOffscreen=true;
        }
    }
    static GameObject CreateArm(bool left,Material skin,Material green,Material cuff,Material nail) {
        float mir=left?1:-1;string name=left?"Left":"Right";
        var root=new GameObject("HeroFP"+name+"Arm");var rig=root.AddComponent<HeroHandRig>();rig.left=left;
        var armature=new GameObject("Armature").transform;armature.SetParent(root.transform,false);
        rig.shoulder=Bone("Shoulder",armature,new Vector3(.015f*mir,-.67f,.045f));rig.elbow=Bone("Elbow",rig.shoulder,new Vector3(.008f*mir,-.365f,.02f));rig.wrist=Bone("Wrist",rig.elbow,new Vector3(0,-.075f,0));
        var bones=new List<Transform>{rig.wrist,rig.elbow,rig.shoulder};var influences=new List<Influence>{new Influence{bone=rig.wrist,a=new Vector3(0,-.12f,0),b=new Vector3(0,.027f,0)},new Influence{bone=rig.elbow,a=rig.elbow.position,b=rig.wrist.position},new Influence{bone=rig.shoulder,a=rig.shoulder.position,b=rig.elbow.position}};
        Vector3[][] paths=new Vector3[5][];
        paths[0]=new[]{new Vector3(mir*.034f,-.028f,-.003f),new Vector3(mir*.056f,-.002f,-.007f),new Vector3(mir*.072f,.024f,-.010f),new Vector3(mir*.080f,.046f,-.013f)};
        float[] xx={0,.0315f,.0095f,-.0135f,-.0355f},yy={0,.0440f,.0510f,.0455f,.0320f},length={0,.0790f,.0890f,.0820f,.0660f},radius={.0098f,.0088f,.0095f,.0087f,.0074f};
        float[] taper={1f,.905f,.825f,.725f};
        for(int f=1;f<5;f++){float x=xx[f]*mir,spread=(f==1?.010f:f==4?-.011f:0)*mir;
            paths[f]=new[]{new Vector3(x,yy[f],0),new Vector3(x+spread*.30f,yy[f]+length[f]*.42f,-.0015f),new Vector3(x+spread*.65f,yy[f]+length[f]*.72f,-.0035f),new Vector3(x+spread,yy[f]+length[f],-.0055f)};}
        for(int f=0;f<5;f++) {
            Transform parent=rig.wrist;
            for(int j=0;j<3;j++) {
                var joint=Bone((f==0?"Thumb":f==1?"Index":f==2?"Middle":f==3?"Ring":"Little")+new[]{"MCP","PIP","DIP"}[j],parent,paths[f][j]);joint.rotation=Quaternion.FromToRotation(Vector3.up,(paths[f][j+1]-paths[f][j]).normalized);rig.joints[f*3+j]=joint;parent=joint;bones.Add(joint);influences.Add(new Influence{bone=joint,a=paths[f][j],b=paths[f][j+1]});
            }
            var socket=new GameObject("GripSocket_"+f).transform;socket.SetParent(rig.joints[f*3],false);socket.localPosition=new Vector3(0,.004f,-radius[f]*.85f);rig.sockets[f]=socket;
        }
        var inf=influences.ToArray();var boneArray=bones.ToArray();
        float Hand(Vector3 p) {
            float f=1e9f;
            f=O.Union(f,O.Capsule(p,new Vector3(0,-.152f,.006f),new Vector3(0,-.058f,.002f),.0225f,.0268f),.013f);
            f=O.Union(f,O.Ellipsoid(p,new Vector3(mir*.002f,.006f,.0015f),new Vector3(.0390f,.0440f,.0168f)),.014f);
            for(int finger=1;finger<5;finger++)f=O.Union(f,O.Capsule(p,new Vector3(mir*(.006f+.0068f*finger),-.026f,.0105f),new Vector3(paths[finger][0].x*.90f,paths[finger][0].y-.014f,.0085f),radius[finger]*1.00f,radius[finger]*1.06f),.0060f);
            for(int finger=1;finger<5;finger++)f=O.Union(f,O.Ellipsoid(p,paths[finger][0]+new Vector3(0,-.0020f,.0038f),new Vector3(radius[finger]*1.28f,radius[finger]*1.14f,radius[finger]*1.08f)),.0052f);
            f=O.Union(f,O.Ellipsoid(p,new Vector3(mir*.0285f,-.016f,-.0025f),new Vector3(.0248f,.0340f,.0182f)),.0125f);
            f=O.Union(f,O.Ellipsoid(p,new Vector3(-mir*.0340f,-.001f,-.0015f),new Vector3(.0122f,.0315f,.0158f)),.0105f);
            for(int finger=0;finger<5;finger++)for(int segment=0;segment<3;segment++) {
                float a=radius[finger]*taper[segment],b=radius[finger]*taper[segment+1];
                f=O.Union(f,O.Capsule(p,paths[finger][segment],paths[finger][segment+1],a,b),.0024f);
                if(segment<2)f=O.Union(f,O.Ellipsoid(p,paths[finger][segment+1],new Vector3(b*1.13f,b*1.06f,b*.99f)),.0019f);
            }
            for(int finger=0;finger<5;finger++){Vector3 tip=paths[finger][3];
                f=O.Union(f,O.Ellipsoid(p,tip+new Vector3(0,.0032f,-.0010f),new Vector3(radius[finger]*.96f,radius[finger]*1.05f,radius[finger]*.85f)),.0017f);
                for(int segment=1;segment<3;segment++)f=O.Union(f,O.Ellipsoid(p,paths[finger][segment]+new Vector3(0,-.0009f,-radius[finger]*.70f),new Vector3(radius[finger]*1.03f,radius[finger]*.24f,radius[finger]*.30f)),.0013f);}
            return f;
        }
        rig.handSkin=Skin(name+"Hand_ContinuousPalmAndFiveFingers",SurfaceFine(name+" organic hand",new Vector3(-.105f,-.166f,-.034f),new Vector3(.105f,.166f,.034f),.0021f,Hand),root.transform,boneArray,p=>{
            // Sleeve bones have no influence on distal fingers; palm/wrist and finger bones are smoothly blended.
            var w=Weights(p,inf);float gate=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.014f,.045f,p.y));float thumb=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.028f,.052f,p.x*mir))*Mathf.SmoothStep(0,1,Mathf.InverseLerp(-.04f,-.012f,p.y));gate=Mathf.Max(gate,thumb);
            var entries=new Dictionary<int,float>{{0,1-gate}};int[] ids={w.boneIndex0,w.boneIndex1,w.boneIndex2,w.boneIndex3};float[] amounts={w.weight0,w.weight1,w.weight2,w.weight3};for(int k=0;k<4;k++){if(!entries.ContainsKey(ids[k]))entries[ids[k]]=0;entries[ids[k]]+=amounts[k]*gate;}var ranked=entries.OrderByDescending(x=>x.Value).Take(4).ToArray();var bw=new BoneWeight();float sum=ranked.Sum(x=>x.Value);for(int k=0;k<ranked.Length;k++){if(k==0){bw.boneIndex0=ranked[k].Key;bw.weight0=ranked[k].Value/sum;}if(k==1){bw.boneIndex1=ranked[k].Key;bw.weight1=ranked[k].Value/sum;}if(k==2){bw.boneIndex2=ranked[k].Key;bw.weight2=ranked[k].Value/sum;}if(k==3){bw.boneIndex3=ranked[k].Key;bw.weight3=ranked[k].Value/sum;}}return bw;
        },skin);
        var nails=new List<Mesh>();
        for(int finger=0;finger<5;finger++) {
            Vector3 tip=paths[finger][3];float r=radius[finger];
            Vector3 centre=tip+new Vector3(0,.0034f,r*.56f);
            nails.Add(SurfaceFine(name+" fingernail",centre-new Vector3(.014f,.016f,.012f),centre+new Vector3(.014f,.016f,.012f),.0011f,p=>{
                Vector3 q=p-centre;float tilt=(finger==0?.34f:.12f)*mir;
                q=new Vector3(q.x*Mathf.Cos(tilt)+q.z*Mathf.Sin(tilt),q.y,-q.x*Mathf.Sin(tilt)+q.z*Mathf.Cos(tilt));
                return O.Ellipsoid(q,Vector3.zero,new Vector3(r*.66f,r*.94f,r*.34f));}));
        }
        int NailBone(Vector3 p){int best=0;float bestDistance=1e9f;
            for(int finger=0;finger<5;finger++){float d=(p-paths[finger][3]).sqrMagnitude;if(d<bestDistance){bestDistance=d;best=finger;}}
            return 3+best*3+2;}
        Skin("Fingernails_"+name,O.Merge("Fingernails",nails),root.transform,boneArray,p=>Rigid(NailBone(p)),nail);
        float Sleeve(Vector3 p) {
            float f=O.Union(O.Capsule(p,new Vector3(.015f*mir,-.67f,.045f),new Vector3(.008f*mir,-.365f,.02f),.086f,.070f),O.Capsule(p,new Vector3(.008f*mir,-.365f,.02f),new Vector3(0,-.13f,0),.070f,.050f),.032f);
            float fold=.0024f*Mathf.Exp(-Mathf.Pow((p.y+.36f)/.055f,2))*Mathf.Sin(p.y*128+p.z*24);
            fold+=.0018f*Mathf.Exp(-Mathf.Pow((p.y+.180f)/.040f,2))*Mathf.Sin(p.x*90-p.y*40);
            return Mathf.Max(Mathf.Max(f+fold,-.68f-p.y),p.y+.126f);
        }
        rig.sleeveSkin=Skin(name+"FP_Sleeve_ElbowTopology",Surface(name+" sleeve",new Vector3(-.11f,-.70f,-.085f),new Vector3(.11f,-.11f,.14f),.0072f,Sleeve),root.transform,boneArray,p=>Weights(p,new[]{inf[0],inf[1],inf[2]}),green);
        rig.cuffSkin=Skin(name+"FP_ElasticRibCuff",Surface(name+" cuff",new Vector3(-.072f,-.176f,-.072f),new Vector3(.072f,-.046f,.072f),.0042f,p=>{float radius=Mathf.Lerp(.0585f,.0495f,Mathf.InverseLerp(-.170f,-.052f,p.y));return Mathf.Max(new Vector2(p.x,p.z).magnitude-radius-Mathf.Cos(Mathf.Atan2(p.z,p.x)*26)*.0009f,Mathf.Abs(p.y+.111f)-.059f);}),root.transform,boneArray,p=>Rigid(0),cuff);
        // Saved first-person clips expose all joints for later animator/IK authoring.
        foreach(float value in new[]{0f,.45f,1f}) {
            var clip=new AnimationClip{name=name+"Hand_"+(value==0?"Relax":value==1?"Grip":"Reach"),frameRate=30};
            for(int j=0;j<15;j++){float angle=-(j%3==0?65:j%3==1?85:45)*value;string path=AnimationUtility.CalculateTransformPath(rig.joints[j],root.transform);clip.SetCurve(path,typeof(Transform),"localEulerAnglesRaw.x",AnimationCurve.Linear(0,0,.25f,angle));}
            AssetDatabase.CreateAsset(clip,Folder+"/"+clip.name+".anim");
        }
        var prefab=PrefabUtility.SaveAsPrefabAsset(root,Folder+"/HeroFP"+name+"Arm.prefab");UnityEngine.Object.DestroyImmediate(root);return prefab;
    }
    static RuntimeAnimatorController CreateAnimations(Transform root,Transform[] bones) {
        var controller=AnimatorController.CreateAnimatorControllerAtPath(Folder+"/HeroLocomotion.controller");
        var machine=controller.layers[0].stateMachine;
        foreach(string name in new[]{"Idle","Walk","Run","Jump","Turn","Stop","Reach","Carry","Deliver"}) {
            float duration=name=="Run"?.55f:name=="Walk"?.88f:name=="Idle"?2.5f:.65f;
            var clip=new AnimationClip{name=name,frameRate=30};
            void Curve(int bone,string axis,float[] values){string path=AnimationUtility.CalculateTransformPath(bones[bone],root);var keys=new Keyframe[values.Length];for(int i=0;i<keys.Length;i++)keys[i]=new Keyframe(duration*i/(keys.Length-1),values[i]);clip.SetCurve(path,typeof(Transform),"localEulerAnglesRaw."+axis,new AnimationCurve(keys));}
            bool walk=name=="Walk"||name=="Run";float amplitude=name=="Run"?40:23;
            Curve(6,"z",new[]{-5f,-5f});Curve(9,"z",new[]{5f,5f});
            float[] armPose=name=="Carry"?new[]{-50f,-50f}:name=="Reach"?new[]{-10f,-55f,-30f}:name=="Deliver"?new[]{-50f,-70f,-20f}:new[]{0f,-2f,0};
            Curve(6,"x",walk?new[]{0f,amplitude,0,-amplitude,0}:armPose);
            Curve(9,"x",walk?new[]{0f,-amplitude,0,amplitude,0}:armPose);
            Curve(7,"x",new[]{name=="Carry"?-65f:name=="Run"?-60f:name=="Walk"?-18f:-8f,name=="Carry"?-65f:name=="Run"?-60f:name=="Walk"?-18f:-8f});Curve(10,"x",new[]{name=="Carry"?-65f:name=="Run"?-60f:name=="Walk"?-18f:-8f,name=="Carry"?-65f:name=="Run"?-60f:name=="Walk"?-18f:-8f});
            Curve(11,"x",walk?new[]{0f,-amplitude,0,amplitude,0}:new[]{0f,0f});Curve(14,"x",walk?new[]{0f,amplitude,0,-amplitude,0}:new[]{0f,0f});
            Curve(12,"x",walk?new[]{5f,5f,22f,30f,5f}:new[]{name=="Jump"?35f:0,name=="Jump"?35f:0});Curve(15,"x",walk?new[]{22f,30f,5f,5f,22f}:new[]{name=="Jump"?35f:0,name=="Jump"?35f:0});
            Curve(1,"x",new[]{name=="Run"?8f:name=="Stop"?-6f:0,name=="Run"?9f:1,name=="Run"?8f:0});Curve(2,"y",new[]{0f,name=="Turn"?14f:2f,0f});
            var settings=AnimationUtility.GetAnimationClipSettings(clip);settings.loopTime=walk||name=="Idle"||name=="Carry";AnimationUtility.SetAnimationClipSettings(clip,settings);
            AssetDatabase.CreateAsset(clip,Folder+"/Body_"+name+".anim");var state=machine.AddState(name);state.motion=clip;if(name=="Idle")machine.defaultState=state;
        }
        return controller;
    }
}
