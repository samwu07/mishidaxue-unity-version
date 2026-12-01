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
    const string Folder="Assets/CharacterRemaster/GeneratedV7";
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
        float sum=best.Sum();return new BoneWeight{boneIndex0=ids[0],boneIndex1=ids[1],boneIndex2=ids[2],boneIndex3=ids[3],weight0=best[0]/sum,weight1=best[1]/sum,weight2=best[2]/sum,weight3=best[3]/sum};
    }
    static SkinnedMeshRenderer Skin(string name,Mesh mesh,Transform root,Transform[] bones,Func<Vector3,BoneWeight> weights,Material mat) {
        mesh.boneWeights=mesh.vertices.Select(weights).ToArray();mesh.bindposes=bones.Select(b=>b.worldToLocalMatrix*root.localToWorldMatrix).ToArray();
        AssetDatabase.CreateAsset(mesh,Folder+"/"+name+".asset");
        var go=new GameObject(name);go.transform.SetParent(root,false);var skin=go.AddComponent<SkinnedMeshRenderer>();skin.sharedMesh=mesh;skin.bones=bones;skin.rootBone=bones[0];skin.sharedMaterial=mat;skin.updateWhenOffscreen=true;skin.quality=SkinQuality.Bone4;skin.localBounds=new Bounds(mesh.bounds.center,mesh.bounds.size+Vector3.one*.65f);return skin;
    }
    static BoneWeight Rigid(int bone)=>new BoneWeight{boneIndex0=bone,weight0=1};
    static BoneWeight Mix(BoneWeight a,BoneWeight b,float t){var entries=new Dictionary<int,float>();void Add(BoneWeight w,float amount){int[] ids={w.boneIndex0,w.boneIndex1,w.boneIndex2,w.boneIndex3};float[] v={w.weight0,w.weight1,w.weight2,w.weight3};for(int k=0;k<4;k++){if(!entries.ContainsKey(ids[k]))entries[ids[k]]=0;entries[ids[k]]+=v[k]*amount;}}Add(a,1-t);Add(b,t);var ranked=entries.OrderByDescending(x=>x.Value).Take(4).ToArray();float sum=ranked.Sum(x=>x.Value);return new BoneWeight{boneIndex0=ranked[0].Key,weight0=ranked[0].Value/sum,boneIndex1=ranked.Length>1?ranked[1].Key:0,weight1=ranked.Length>1?ranked[1].Value/sum:0,boneIndex2=ranked.Length>2?ranked[2].Key:0,weight2=ranked.Length>2?ranked[2].Value/sum:0,boneIndex3=ranked.Length>3?ranked[3].Key:0,weight3=ranked.Length>3?ranked[3].Value/sum:0};}
    static Mesh Surface(string name,Vector3 min,Vector3 max,float step,Func<Vector3,float> field)=>O.Reduce(O.Surface(name,min,max,step,field),step*1.55f);
    public static void Create() {
        Directory.CreateDirectory(Folder);Directory.CreateDirectory("Assets/CharacterRemaster/Resources");AssetDatabase.Refresh();
        if(File.Exists(Folder+"/HeroFullBody.prefab"))throw new Exception("This authored version exists; preserve it and use a new version folder.");
        materials=new Dictionary<string,Material>();
        var skin=Mat("WarmSkin","#e7bfa5",.17f);var green=Mat("SageCotton","#8b987d",.12f);var cuff=Mat("SageRib","#7e8c72",.14f);var ivory=Mat("IvoryTshirt","#f1eadc",.12f);
        var beige=Mat("SandCargo","#c8af8d",.12f);var shoes=Mat("ChalkSneaker","#eae5da",.22f);var blue=Mat("BlueGreyPanels","#8298a7",.19f);var sole=Mat("RubberSole","#c8c1ad",.1f);
        var hair=Mat("SoftBrownHair","#604a3b",.21f);var eyes=Mat("WarmDarkEyes","#443a31",.23f);var white=Mat("EyeCream","#eaddc9",.15f);
        var left=CreateArm(true,skin,green,cuff);var right=CreateArm(false,skin,green,cuff);
        var root=new GameObject("Campus protagonist - sage hoodie");
        var hips=Bone("Hips",root.transform,new Vector3(0,.94f,0));var spine=Bone("Spine",hips,new Vector3(0,1.15f,0));var chest=Bone("Chest",spine,new Vector3(0,1.38f,0));var neck=Bone("Neck",chest,new Vector3(0,1.50f,0));var head=Bone("Head",neck,new Vector3(0,1.625f,0));
        var transforms=new List<Transform>{hips,spine,chest,neck,head};var influences=new List<Influence>{
            new Influence{bone=hips,a=new Vector3(0,.85f,0),b=new Vector3(0,1.01f,0)},new Influence{bone=spine,a=new Vector3(0,1.01f,0),b=new Vector3(0,1.28f,0)},new Influence{bone=chest,a=new Vector3(0,1.28f,0),b=new Vector3(0,1.45f,0)},new Influence{bone=neck,a=new Vector3(0,1.45f,0),b=new Vector3(0,1.52f,0)},new Influence{bone=head,a=new Vector3(0,1.52f,0),b=new Vector3(0,1.79f,0)}};
        var fullHands=new HeroHandRig[2];
        for(int h=0;h<2;h++) {
            float side=h==0?-1:1;string prefix=h==0?"Left":"Right";
            Vector3 s=new Vector3(side*.19f,1.40f,0),e=new Vector3(side*.33f,1.185f,.012f),w=new Vector3(side*.45f,.98f,.024f);
            var shoulder=Bone(prefix+"Shoulder",chest,new Vector3(side*.15f,1.415f,0));var upper=Bone(prefix+"UpperArm",shoulder,s);var lower=Bone(prefix+"Forearm",upper,e);
            transforms.AddRange(new[]{shoulder,upper,lower});influences.AddRange(new[]{new Influence{bone=shoulder,a=new Vector3(side*.14f,1.415f,0),b=s},new Influence{bone=upper,a=s,b=e},new Influence{bone=lower,a=e,b=w}});
            var instance=(GameObject)PrefabUtility.InstantiatePrefab(h==0?left:right);instance.name=prefix+"SharedHand";instance.transform.SetParent(lower,false);
            Vector3 direction=(w-e).normalized;instance.transform.position=w+direction*.075f;instance.transform.rotation=Quaternion.FromToRotation(Vector3.up,direction)*Quaternion.Euler(0,180,0);
            var rig=instance.GetComponent<HeroHandRig>();rig.FullBodyMode();fullHands[h]=rig;
        }
        for(int h=0;h<2;h++) {
            float side=h==0?-1:1;string prefix=h==0?"Left":"Right";
            var thigh=Bone(prefix+"Thigh",hips,new Vector3(side*.104f,.89f,0));var shin=Bone(prefix+"Shin",thigh,new Vector3(side*.108f,.49f,.012f));var foot=Bone(prefix+"Foot",shin,new Vector3(side*.108f,.105f,.025f));
            transforms.AddRange(new[]{thigh,shin,foot});influences.AddRange(new[]{new Influence{bone=thigh,a=thigh.position,b=shin.position},new Influence{bone=shin,a=shin.position,b=foot.position},new Influence{bone=foot,a=foot.position,b=foot.position+Vector3.forward*.14f}});
        }
        var bones=transforms.ToArray();var inf=influences.ToArray();
        BoneWeight Subset(Vector3 p,int[] indices){var w=Weights(p,indices.Select(i=>inf[i]).ToArray());w.boneIndex0=indices[w.boneIndex0];w.boneIndex1=indices[w.boneIndex1];w.boneIndex2=indices[w.boneIndex2];w.boneIndex3=indices[w.boneIndex3];return w;}
        BoneWeight BodyWeight(Vector3 p){var torso=Subset(p,new[]{0,1,2});var arm=Subset(p,p.x<0?new[]{5,6,7}:new[]{8,9,10});float blend=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.17f,.30f,Mathf.Abs(p.x)));return Mix(torso,arm,blend);}
        BoneWeight PantsWeight(Vector3 p)=>Subset(p,new[]{0,11,12,13,14,15,16});
        // Clothing is a continuous sculpted surface through the shoulders and elbows.
        float Hoodie(Vector3 p) {
            float waist=.18f+.025f*Mathf.Clamp01((p.y-1.03f)/.3f);
            float f=O.Box(p,new Vector3(0,1.235f,0),new Vector3(waist,.245f,.126f),.07f);
            for(int side=-1;side<=1;side+=2) {
                var s=new Vector3(side*.19f,1.40f,0);var e=new Vector3(side*.33f,1.185f,.012f);var w=new Vector3(side*.45f,.98f,.024f);var d=(w-e).normalized;
                float arm=O.Union(O.Capsule(p,s,e,.080f,.068f),O.Capsule(p,e,w,.068f,.047f),.035f);
                arm=Mathf.Max(arm,Vector3.Dot(p-w,d)+.035f);
                f=O.Union(f,arm,.045f);
            }
            float open=O.Box(p,new Vector3(0,1.24f,.18f),new Vector3(.058f,.31f,.087f),.012f);
            return Mathf.Max(f,-open);
        }
        Skin("Hoodie_Continuous_Shoulders_Elbows",Surface("Hoodie",new Vector3(-.60f,.90f,-.18f),new Vector3(.60f,1.54f,.22f),.011f,Hoodie),root.transform,bones,BodyWeight,green);
        Skin("Tshirt",Surface("Tshirt",new Vector3(-.21f,.91f,-.12f),new Vector3(.21f,1.50f,.14f),.014f,p=>Mathf.Max(O.Box(p,new Vector3(0,1.20f,.008f),new Vector3(.165f,.265f,.104f),.055f),-O.Capsule(p,new Vector3(0,1.48f,.005f),new Vector3(0,1.58f,.005f),.065f,.065f))),root.transform,bones,p=>Subset(p,new[]{0,1,2}),ivory);
        Skin("Hood_Folded_Cloth",Surface("Hood",new Vector3(-.18f,1.30f,-.19f),new Vector3(.18f,1.58f,.04f),.009f,p=>Mathf.Max(O.Ellipsoid(p,new Vector3(0,1.43f,-.07f),new Vector3(.154f,.118f,.102f)),-O.Ellipsoid(p,new Vector3(0,1.50f,-.006f),new Vector3(.131f,.11f,.094f)))),root.transform,bones,p=>Rigid(2),green);
        var trim=new List<Mesh>();
        for(int side=-1;side<=1;side+=2) {
            var w=new Vector3(side*.45f,.98f,.024f);var e=new Vector3(side*.33f,1.185f,.012f);var direction=(w-e).normalized;
            trim.Add(Surface("Cuff",w-Vector3.one*.10f,w+Vector3.one*.10f,.005f,p=>{
                float along=Vector3.Dot(p-w,direction);var radial=p-w-direction*along;float radius=Mathf.Lerp(.052f,.032f,Mathf.InverseLerp(-.075f,-.008f,along));float angle=Mathf.Atan2(radial.z,radial.x);
                return Mathf.Max(radial.magnitude-radius-Mathf.Cos(angle*24)*.0008f,Mathf.Abs(along+.0415f)-.0335f);
            }));
        }
        trim.Add(Surface("Hem",new Vector3(-.23f,.966f,-.15f),new Vector3(.23f,1.06f,.15f),.009f,p=>Mathf.Max(O.Box(p,new Vector3(0,1.013f,0),new Vector3(.187f,.034f,.125f),.019f),-O.Box(p,new Vector3(0,1.013f,.18f),new Vector3(.057f,.1f,.09f),.009f))));
        Skin("Ribbed_Cuffs_And_Hem",O.Merge("Rib trim",trim),root.transform,bones,BodyWeight,cuff);
        float Pants(Vector3 p) {
            float f=O.Ellipsoid(p,new Vector3(0,.91f,-.005f),new Vector3(.173f,.133f,.112f));
            for(int side=-1;side<=1;side+=2) {
                Vector3 a=new Vector3(side*.101f,.87f,0),k=new Vector3(side*.108f,.49f,.01f),ank=new Vector3(side*.108f,.13f,.005f);
                float leg=O.Union(O.Capsule(p,a,k,.106f,.076f),O.Capsule(p,k,ank,.076f,.064f),.032f);
                // A few broad cloth creases around the knee and ankle, not skin microdetail.
                float fold=Mathf.Exp(-Mathf.Pow((p.y-.48f)/.07f,2))*.003f*Mathf.Sin(p.y*120+p.z*20)+Mathf.Exp(-Mathf.Pow((p.y-.17f)/.045f,2))*.003f*Mathf.Sin(p.y*140+p.x*25);
                f=O.Union(f,leg+fold,.035f);
            }
            return Mathf.Max(f,.092f-p.y);
        }
        Skin("CargoPants_Continuous_Hips_And_Knees",Surface("Cargo pants",new Vector3(-.245f,.07f,-.15f),new Vector3(.245f,1.05f,.15f),.011f,Pants),root.transform,bones,PantsWeight,beige);
        var pockets=new List<Mesh>();var soles=new List<Mesh>();var uppers=new List<Mesh>();var panels=new List<Mesh>();var laces=new List<Mesh>();
        for(int h=0;h<2;h++) {
            float side=h==0?-1:1;float x=side*.108f;
            pockets.Add(Surface("Cargo pocket",new Vector3(side*.202f-.03f,.57f,-.08f),new Vector3(side*.202f+.03f,.80f,.09f),.007f,p=>O.Box(p,new Vector3(side*.202f,.68f,.005f),new Vector3(.021f,.10f,.075f),.012f)));
            pockets.Add(Surface("Cargo flap",new Vector3(side*.208f-.03f,.75f,-.085f),new Vector3(side*.208f+.03f,.81f,.095f),.006f,p=>O.Box(p,new Vector3(side*.19f,.775f,.008f),new Vector3(.016f,.027f,.081f),.011f)));
            uppers.Add(Surface("Sneaker upper",new Vector3(x-.09f,.03f,-.13f),new Vector3(x+.09f,.21f,.22f),.007f,p=>Mathf.Max(O.Union(O.Box(p,new Vector3(x,.091f,.064f),new Vector3(.069f,.043f,.141f),.03f),O.Ellipsoid(p,new Vector3(x,.132f,-.028f),new Vector3(.061f,.066f,.071f)),.023f),.055f-p.y)));
            soles.Add(Surface("Sneaker sole",new Vector3(x-.09f,.018f,-.12f),new Vector3(x+.09f,.09f,.22f),.007f,p=>O.Box(p,new Vector3(x,.049f,.052f),new Vector3(.074f,.026f,.151f),.024f)));
            panels.Add(Surface("Heel panel",new Vector3(x-.08f,.06f,-.12f),new Vector3(x+.08f,.19f,-.027f),.007f,p=>Mathf.Max(O.Ellipsoid(p,new Vector3(x,.122f,-.051f),new Vector3(.071f,.064f,.046f)),-O.Ellipsoid(p,new Vector3(x,.122f,-.022f),new Vector3(.065f,.057f,.046f)))));
            panels.Add(Surface("Side sneaker panel",new Vector3(x-.083f,.07f,-.03f),new Vector3(x+.083f,.155f,.12f),.007f,p=>Mathf.Max(O.Box(p,new Vector3(x,.115f,.047f),new Vector3(.073f,.023f,.049f),.015f),-O.Box(p,new Vector3(x,.115f,.047f),new Vector3(.064f,.06f,.09f),.01f))));
            for(int i=0;i<4;i++) {
                Vector3[] pts=new Vector3[7];float[] radii=Enumerable.Repeat(.002f,7).ToArray();for(int j=0;j<7;j++){float t=j/6f;pts[j]=new Vector3(x+Mathf.Lerp(-.039f,.039f,t),.163f-.011f*i+Mathf.Sin(t*Mathf.PI)*.003f,.008f+i*.023f);}
                laces.Add(O.Tube("Lace",pts,radii,6));
            }
        }
        Skin("CargoPocket_Flaps",O.Merge("Pockets",pockets),root.transform,bones,PantsWeight,beige);
        BoneWeight FeetWeight(Vector3 p)=>Rigid(p.x<0?13:16);
        Skin("Sneaker_SculptedUpper",O.Merge("Shoe upper",uppers),root.transform,bones,FeetWeight,shoes);
        Skin("Sneaker_RubberSoles",O.Merge("Soles",soles),root.transform,bones,FeetWeight,sole);
        Skin("Sneaker_BlueGreyPanels",O.Merge("Panels",panels),root.transform,bones,FeetWeight,blue);
        Skin("Sneaker_Laces",O.Merge("Laces",laces),root.transform,bones,FeetWeight,ivory);
        float HeadField(Vector3 p) {
            float jaw=Mathf.Lerp(.94f,1,Mathf.InverseLerp(1.50f,1.62f,p.y));
            float f=O.Ellipsoid(p,new Vector3(0,1.625f,0),new Vector3(.117f*jaw,.138f,.103f));
            f=O.Union(f,O.Capsule(p,new Vector3(0,1.43f,0),new Vector3(0,1.535f,0),.052f,.050f),.025f);
            f=O.Union(f,O.Ellipsoid(p,new Vector3(0,1.62f,.102f),new Vector3(.014f,.022f,.022f)),.012f);
            for(int side=-1;side<=1;side+=2){f=O.Union(f,O.Ellipsoid(p,new Vector3(side*.105f,1.625f,-.005f),new Vector3(.019f,.033f,.017f)),.014f);}
            return f;
        }
        Skin("Face_Neck_Ears_Continuous",Surface("Head",new Vector3(-.135f,1.41f,-.12f),new Vector3(.135f,1.78f,.13f),.0055f,HeadField),root.transform,bones,p=>{float f=Mathf.SmoothStep(0,1,Mathf.InverseLerp(1.47f,1.55f,p.y));return new BoneWeight{boneIndex0=3,boneIndex1=4,weight0=1-f,weight1=f};},skin);
        var eyeMeshes=new List<Mesh>();var eyeWhites=new List<Mesh>();var expression=new List<Mesh>();
        for(int side=-1;side<=1;side+=2) {
            eyeWhites.Add(Surface("Eye socket",new Vector3(side*.036f-.022f,1.625f,.078f),new Vector3(side*.036f+.022f,1.675f,.112f),.003f,p=>O.Ellipsoid(p,new Vector3(side*.036f,1.649f,.093f),new Vector3(.017f,.021f,.004f))));
            eyeMeshes.Add(Surface("Eye",new Vector3(side*.036f-.014f,1.628f,.092f),new Vector3(side*.036f+.014f,1.668f,.110f),.0025f,p=>O.Ellipsoid(p,new Vector3(side*.036f,1.648f,.100f),new Vector3(.009f,.0155f,.004f))));
            Vector3[] brow=new Vector3[9];float[] br=new float[9];for(int j=0;j<9;j++){float t=j/8f;brow[j]=new Vector3(side*(.019f+.036f*t),1.681f+Mathf.Sin(t*Mathf.PI)*.004f,.109f);br[j]=.0023f*Mathf.Sin(.2f+t*2.7f)+.0008f;}expression.Add(O.Tube("Brow",brow,br,7));
        }
        Vector3[] mouth=new Vector3[15];float[] mr=new float[15];for(int i=0;i<15;i++){float t=i/14f;mouth[i]=new Vector3(Mathf.Lerp(-.022f,.022f,t),1.587f+.004f*Mathf.Pow((t-.5f)*2,2),.108f-Mathf.Abs(t-.5f)*.005f);mr[i]=.00125f;}expression.Add(O.Tube("Quiet smile",mouth,mr,7));
        Skin("Eyes",O.Merge("Eyes",eyeMeshes),root.transform,bones,p=>Rigid(4),eyes);Skin("EyeSurface",O.Merge("Eye cream",eyeWhites),root.transform,bones,p=>Rigid(4),white);Skin("Brows_And_Smile",O.Merge("Expression",expression),root.transform,bones,p=>Rigid(4),hair);
        var hairs=new List<Mesh>();hairs.Add(Surface("Hair cap",new Vector3(-.125f,1.57f,-.125f),new Vector3(.125f,1.795f,.104f),.007f,p=>Mathf.Max(O.Ellipsoid(p,new Vector3(0,1.684f,-.012f),new Vector3(.119f,.108f,.110f)),1.605f+.07f*Mathf.Clamp01((p.z+.08f)/.18f)-p.y)));
        for(int i=0;i<36;i++) {
            float angle=(i<12?i/12f:(i-12)/24f)*Mathf.PI*2;bool fringe=i<12;Vector3 start,end;
            if(fringe){float x=Mathf.Lerp(-.102f,.102f,i/11f);start=new Vector3(-.028f+(x+.028f)*.25f,1.77f,-.01f);end=new Vector3(x,1.661f+(i%3)*.014f,.109f);}
            else{start=new Vector3(Mathf.Cos(angle)*.068f,1.765f,-.015f+Mathf.Sin(angle)*.05f);end=new Vector3(Mathf.Cos(angle)*.113f,1.60f+(i%4)*.014f,-.025f+Mathf.Sin(angle)*.095f);}
            Vector3 control=Vector3.Lerp(start,end,.5f)+Vector3.up*.055f+new Vector3(Mathf.Cos(angle)*.045f,0,Mathf.Sin(angle)*.04f);
            Vector3[] pts=new Vector3[13];float[] rad=new float[13];for(int j=0;j<13;j++){float t=j/12f;pts[j]=(1-t)*(1-t)*start+2*(1-t)*t*control+t*t*end;rad[j]=Mathf.Lerp(.019f,.0018f,t)+Mathf.Sin(t*Mathf.PI)*.017f;}
            hairs.Add(O.Tube("Sculpted hair lock",pts,rad,9,.6f));
        }
        Skin("Hair_Swept_Clumps",O.Merge("Hair",hairs),root.transform,bones,p=>Rigid(4),hair);
        var cords=new List<Mesh>();
        for(int side=-1;side<=1;side+=2){Vector3[] pts=new Vector3[13];float[] rad=Enumerable.Repeat(.0023f,13).ToArray();for(int i=0;i<13;i++){float t=i/12f;pts[i]=new Vector3(side*(.067f+.005f*Mathf.Sin(t*3)),1.46f-t*.24f,.14f+.005f*Mathf.Sin(t*5));}cords.Add(O.Tube("Hood cord",pts,rad,7));
            pts=new Vector3[14];rad=Enumerable.Repeat(.0018f,14).ToArray();for(int i=0;i<14;i++){float t=i/13f;pts[i]=new Vector3(side*.060f,1.02f+t*.425f,.128f);}cords.Add(O.Tube("Zip piping",pts,rad,6));}
        Skin("Hood_Cords_And_ZipEdges",O.Merge("Cords and zip",cords),root.transform,bones,p=>Subset(p,new[]{0,1,2}),ivory);
        var bodyRig=root.AddComponent<HeroBodyRig>();bodyRig.leftHand=fullHands[0];bodyRig.rightHand=fullHands[1];
        var animator=root.AddComponent<Animator>();animator.applyRootMotion=false;animator.cullingMode=AnimatorCullingMode.AlwaysAnimate;
        var avatar=AvatarBuilder.BuildGenericAvatar(root,"");avatar.name="Campus student generic skeletal avatar";AssetDatabase.CreateAsset(avatar,Folder+"/HeroGenericAvatar.asset");animator.avatar=avatar;
        animator.runtimeAnimatorController=CreateAnimations(root.transform,bones);bodyRig.animator=animator;bodyRig.surfaces=root.GetComponentsInChildren<SkinnedMeshRenderer>(true);
        var full=PrefabUtility.SaveAsPrefabAsset(root,Folder+"/HeroFullBody.prefab");UnityEngine.Object.DestroyImmediate(root);
        var resources=AssetDatabase.LoadAssetAtPath<HeroResources>("Assets/CharacterRemaster/Resources/HeroResources.asset");if(!resources){resources=ScriptableObject.CreateInstance<HeroResources>();AssetDatabase.CreateAsset(resources,"Assets/CharacterRemaster/Resources/HeroResources.asset");}resources.fullBody=full;resources.leftArm=left;resources.rightArm=right;resources.version="sage-campus-07";EditorUtility.SetDirty(resources);
        AssetDatabase.SaveAssets();Debug.Log("HERO_ASSETS_CREATED: shared skinned hands, continuous clothing, skeleton, avatar and animation controller");
    }
    static GameObject CreateArm(bool left,Material skin,Material green,Material cuff) {
        float mir=left?1:-1;string name=left?"Left":"Right";
        var root=new GameObject("HeroFP"+name+"Arm");var rig=root.AddComponent<HeroHandRig>();rig.left=left;
        var armature=new GameObject("Armature").transform;armature.SetParent(root.transform,false);
        rig.shoulder=Bone("Shoulder",armature,new Vector3(.015f*mir,-.67f,.045f));rig.elbow=Bone("Elbow",rig.shoulder,new Vector3(.008f*mir,-.365f,.02f));rig.wrist=Bone("Wrist",rig.elbow,new Vector3(0,-.075f,0));
        var bones=new List<Transform>{rig.wrist,rig.elbow,rig.shoulder};var influences=new List<Influence>{new Influence{bone=rig.wrist,a=new Vector3(0,-.12f,0),b=new Vector3(0,.027f,0)},new Influence{bone=rig.elbow,a=rig.elbow.position,b=rig.wrist.position},new Influence{bone=rig.shoulder,a=rig.shoulder.position,b=rig.elbow.position}};
        Vector3[][] paths=new Vector3[5][];
        paths[0]=new[]{new Vector3(mir*.035f,-.033f,-.002f),new Vector3(mir*.055f,-.011f,-.006f),new Vector3(mir*.071f,.013f,-.009f),new Vector3(mir*.079f,.033f,-.012f)};
        float[] xx={0,.031f,.009f,-.014f,-.036f},yy={0,.038f,.046f,.041f,.028f},length={0,.075f,.085f,.079f,.064f},radius={.0095f,.0087f,.0094f,.0086f,.0073f};
        for(int f=1;f<5;f++){float x=xx[f]*mir,spread=(f==1?.008f:f==4?-.008f:0)*mir;paths[f]=new[]{new Vector3(x,yy[f],0),new Vector3(x+spread*.35f,yy[f]+length[f]*.44f,-.001f),new Vector3(x+spread*.7f,yy[f]+length[f]*.75f,-.003f),new Vector3(x+spread,yy[f]+length[f],-.005f)};}
        for(int f=0;f<5;f++) {
            Transform parent=rig.wrist;
            for(int j=0;j<3;j++) {
                var joint=Bone((f==0?"Thumb":f==1?"Index":f==2?"Middle":f==3?"Ring":"Little")+new[]{"MCP","PIP","DIP"}[j],parent,paths[f][j]);joint.rotation=Quaternion.FromToRotation(Vector3.up,(paths[f][j+1]-paths[f][j]).normalized);rig.joints[f*3+j]=joint;parent=joint;bones.Add(joint);influences.Add(new Influence{bone=joint,a=paths[f][j],b=paths[f][j+1]});
            }
            var socket=new GameObject("GripSocket_"+f).transform;socket.SetParent(rig.joints[f*3],false);socket.localPosition=new Vector3(0,.004f,-radius[f]*.85f);rig.sockets[f]=socket;
        }
        var inf=influences.ToArray();var boneArray=bones.ToArray();
        float Hand(Vector3 p) {
            float f=O.Ellipsoid(p,new Vector3(0,-.006f,.001f),new Vector3(.042f,.056f,.017f));
            f=O.Union(f,O.Capsule(p,new Vector3(0,-.13f,0),new Vector3(0,-.043f,.001f),.022f,.026f),.022f);
            f=O.Union(f,O.Ellipsoid(p,new Vector3(mir*.027f,-.024f,-.002f),new Vector3(.025f,.031f,.0185f)),.014f);
            for(int finger=0;finger<5;finger++)for(int segment=0;segment<3;segment++) {
                float a=radius[finger]*(1-segment*.10f),b=radius[finger]*(1-(segment+1)*.10f);
                f=O.Union(f,O.Capsule(p,paths[finger][segment],paths[finger][segment+1],a,b),.003f);
            }
            return f;
        }
        rig.handSkin=Skin(name+"Hand_ContinuousPalmAndFiveFingers",Surface(name+" organic hand",new Vector3(-.10f,-.164f,-.032f),new Vector3(.10f,.15f,.032f),.003f,Hand),root.transform,boneArray,p=>{
            // Sleeve bones have no influence on distal fingers; palm/wrist and finger bones are smoothly blended.
            var w=Weights(p,inf);float gate=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.014f,.045f,p.y));float thumb=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.028f,.052f,p.x*mir))*Mathf.SmoothStep(0,1,Mathf.InverseLerp(-.04f,-.012f,p.y));gate=Mathf.Max(gate,thumb);
            var entries=new Dictionary<int,float>{{0,1-gate}};int[] ids={w.boneIndex0,w.boneIndex1,w.boneIndex2,w.boneIndex3};float[] amounts={w.weight0,w.weight1,w.weight2,w.weight3};for(int k=0;k<4;k++){if(!entries.ContainsKey(ids[k]))entries[ids[k]]=0;entries[ids[k]]+=amounts[k]*gate;}var ranked=entries.OrderByDescending(x=>x.Value).Take(4).ToArray();var bw=new BoneWeight();float sum=ranked.Sum(x=>x.Value);for(int k=0;k<ranked.Length;k++){if(k==0){bw.boneIndex0=ranked[k].Key;bw.weight0=ranked[k].Value/sum;}if(k==1){bw.boneIndex1=ranked[k].Key;bw.weight1=ranked[k].Value/sum;}if(k==2){bw.boneIndex2=ranked[k].Key;bw.weight2=ranked[k].Value/sum;}if(k==3){bw.boneIndex3=ranked[k].Key;bw.weight3=ranked[k].Value/sum;}}return bw;
        },skin);
        float Sleeve(Vector3 p) {
            float f=O.Union(O.Capsule(p,new Vector3(.015f*mir,-.67f,.045f),new Vector3(.008f*mir,-.365f,.02f),.083f,.067f),O.Capsule(p,new Vector3(.008f*mir,-.365f,.02f),new Vector3(0,-.13f,0),.067f,.046f),.033f);
            float fold=.0022f*Mathf.Exp(-Mathf.Pow((p.y+.36f)/.055f,2))*Mathf.Sin(p.y*135+p.z*26);
            return Mathf.Max(Mathf.Max(f+fold,-.68f-p.y),p.y+.126f);
        }
        rig.sleeveSkin=Skin(name+"FP_Sleeve_ElbowTopology",Surface(name+" sleeve",new Vector3(-.11f,-.70f,-.085f),new Vector3(.11f,-.11f,.14f),.0075f,Sleeve),root.transform,boneArray,p=>Weights(p,new[]{inf[0],inf[1],inf[2]}),green);
        rig.cuffSkin=Skin(name+"FP_ElasticRibCuff",Surface(name+" cuff",new Vector3(-.06f,-.15f,-.06f),new Vector3(.06f,-.071f,.06f),.0045f,p=>{float radius=Mathf.Lerp(.046f,.030f,Mathf.InverseLerp(-.145f,-.078f,p.y));return Mathf.Max(new Vector2(p.x,p.z).magnitude-radius-Mathf.Cos(Mathf.Atan2(p.z,p.x)*24)*.0007f,Mathf.Abs(p.y+.1115f)-.0335f);}),root.transform,boneArray,p=>Rigid(0),cuff);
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
            Curve(6,"z",new[]{18f,18f});Curve(9,"z",new[]{-18f,-18f});
            float[] armPose=name=="Carry"?new[]{-50f,-50f}:name=="Reach"?new[]{-10f,-55f,-30f}:name=="Deliver"?new[]{-50f,-70f,-20f}:new[]{0f,-2f,0};
            Curve(6,"x",walk?new[]{0f,amplitude,0,-amplitude,0}:armPose);
            Curve(9,"x",walk?new[]{0f,-amplitude,0,amplitude,0}:armPose);
            Curve(7,"x",new[]{name=="Carry"?-65f:-8f,name=="Carry"?-65f:-8f});Curve(10,"x",new[]{name=="Carry"?-65f:-8f,name=="Carry"?-65f:-8f});
            Curve(11,"x",walk?new[]{0f,-amplitude,0,amplitude,0}:new[]{0f,0f});Curve(14,"x",walk?new[]{0f,amplitude,0,-amplitude,0}:new[]{0f,0f});
            Curve(12,"x",walk?new[]{5f,5f,22f,30f,5f}:new[]{name=="Jump"?35f:3,name=="Jump"?35f:3});Curve(15,"x",walk?new[]{22f,30f,5f,5f,22f}:new[]{name=="Jump"?35f:3,name=="Jump"?35f:3});
            Curve(1,"x",new[]{name=="Run"?8f:name=="Stop"?-6f:0,name=="Run"?9f:1,name=="Run"?8f:0});Curve(2,"y",new[]{0f,name=="Turn"?14f:2f,0f});
            var settings=AnimationUtility.GetAnimationClipSettings(clip);settings.loopTime=walk||name=="Idle"||name=="Carry";AnimationUtility.SetAnimationClipSettings(clip,settings);
            AssetDatabase.CreateAsset(clip,Folder+"/Body_"+name+".anim");var state=machine.AddState(name);state.motion=clip;if(name=="Idle")machine.defaultState=state;
        }
        return controller;
    }
}
