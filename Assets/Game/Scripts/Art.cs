using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Foraging {
    public static class Art {
        public static Font Font;
        public static Dictionary<string,Material> Materials=new Dictionary<string,Material>();
        public static Dictionary<string,Mesh> Meshes=new Dictionary<string,Mesh>();
        static bool fontHooked;
        public static readonly Color[] BagColors={C("#efc75e"),C("#89bad9"),C("#d9b88f")};
        public static readonly Color[] StickerColors={C("#db956f"),C("#87a984"),C("#d87880"),C("#ab91c3"),C("#80b7cd")};
        public static Color C(string s){ColorUtility.TryParseHtmlString(s,out var c);return c;}
        public static Material Mat(string hex,float smooth=.35f) {
            string key=hex+smooth.ToString("F2",System.Globalization.CultureInfo.InvariantCulture);
            if(Materials.TryGetValue(key,out var m))return m;
            m=new Material(Shader.Find("Universal Render Pipeline/Lit")){name="Pastel "+key};m.SetColor("_BaseColor",C(hex));m.SetFloat("_Smoothness",smooth);Materials[key]=m;return m;
        }
        public static Material Mat(Color c)=>Mat("#"+ColorUtility.ToHtmlStringRGB(c));
        public static GameObject Part(string name,Vector3 p,Vector3 size,string hex,Transform parent=null,string shape="box",bool collide=false,float bevel=.02f) {
            var go=new GameObject(name);if(parent)go.transform.SetParent(parent,false);go.transform.localPosition=p;
            string key=shape+size.ToString("F4")+bevel.ToString("F4");
            if(!Meshes.TryGetValue(key,out var mesh)) {
                if(shape=="box")mesh=Box(size,bevel);
                else {
                    var temp=GameObject.CreatePrimitive(shape=="sphere"?PrimitiveType.Sphere:PrimitiveType.Cylinder);temp.SetActive(false);
                    mesh=Object.Instantiate(temp.GetComponent<MeshFilter>().sharedMesh);if(Application.isPlaying)Object.Destroy(temp);else Object.DestroyImmediate(temp);
                    var v=mesh.vertices;var s=size;if(shape=="cylinder")s.y*=.5f;for(int i=0;i<v.Length;i++)v[i]=Vector3.Scale(v[i],s);mesh.vertices=v;mesh.RecalculateBounds();mesh.RecalculateNormals();
                }
                mesh.name=name;Meshes[key]=mesh;
            }
            go.AddComponent<MeshFilter>().sharedMesh=mesh;go.AddComponent<MeshRenderer>().sharedMaterial=Mat(hex);
            if(collide)go.AddComponent<BoxCollider>().size=size;
            return go;
        }
        public static GameObject Box(string n,Vector3 p,Vector3 s,string c,Transform t=null,bool collision=false)=>Part(n,p,s,c,t,"box",collision);
        public static GameObject Ball(string n,Vector3 p,Vector3 s,string c,Transform t=null)=>Part(n,p,s,c,t,"sphere");
        public static GameObject Cylinder(string n,Vector3 p,Vector3 s,string c,Transform t=null)=>Part(n,p,s,c,t,"cylinder");
        public static TextMesh Label(string text,Vector3 p,float scale,string hex,Transform parent=null) {
            var go=new GameObject(text);if(parent)go.transform.SetParent(parent,false);go.transform.localPosition=p;
            var tm=go.AddComponent<TextMesh>();tm.text=text;tm.fontSize=48;tm.characterSize=1;tm.anchor=TextAnchor.MiddleCenter;tm.color=C(hex);
            if(Font){tm.font=Font;Font.RequestCharactersInTexture(text,48);go.GetComponent<MeshRenderer>().sharedMaterial=TextMaterial(Font);}
            float nativeHeight=go.GetComponent<MeshRenderer>().localBounds.size.y;tm.characterSize=scale/Mathf.Max(.01f,nativeHeight);
            go.AddComponent<WorldTextFontSync>().font=Font;
            return tm;
        }
        public static Material TextMaterial(Font font) {
            if(!Materials.TryGetValue("World font",out var material)) {
                material=new Material(Shader.Find("Foraging/WorldText")){name="Depth tested world labels"};Materials["World font"]=material;
            }
            material.mainTexture=Application.isPlaying?font.material.mainTexture:null;
            if(!fontHooked){UnityEngine.Font.textureRebuilt+=UpdateFontAtlas;fontHooked=true;}
            return material;
        }
        static void UpdateFontAtlas(Font rebuilt){if(Materials.TryGetValue("World font",out var material)&&material)material.mainTexture=rebuilt.material.mainTexture;}
        public static Transform Plant(Vector3 pos,float scale,Transform parent=null) {
            var t=new GameObject("Potted plant").transform;if(parent)t.SetParent(parent,false);t.localPosition=pos;
            Cylinder("Terracotta planter",Vector3.up*.18f,new Vector3(.38f,.36f,.38f),"#dfb4a2",t);
            Cylinder("Potting soil",Vector3.up*.36f,new Vector3(.32f,.025f,.32f),"#6d5b48",t);
            for(int i=0;i<9;i++){float a=i*2.4f;var leaf=Ball("Leaf",new Vector3(Mathf.Sin(a)*.2f,.48f+i*.025f,Mathf.Cos(a)*.2f),new Vector3(.14f,.34f,.1f),i%2==0?"#86a882":"#a7bd8e",t);leaf.transform.localRotation=Quaternion.Euler(25,i*137,35);}
            t.localScale=Vector3.one*scale;return t;
        }
        public static Transform BagModel(Bag bag,Transform parent=null,bool label=true) {
            var t=new GameObject("Takeout bag "+bag.id).transform;if(parent)t.SetParent(parent,false);
            string color="#"+ColorUtility.ToHtmlStringRGB(BagColors[bag.platform]);
            Part("Soft bag body",Vector3.zero,new Vector3(.43f,.43f,.24f),color,t,bevel:.035f);
            Box("Folded top",new Vector3(0,.205f,0),new Vector3(.44f,.05f,.24f),color,t);
            Box("Bag side seam",new Vector3(.207f,0,0),new Vector3(.012f,.4f,.19f),"#e3caae",t);
            Box("Paper receipt",new Vector3(0,.02f,-.127f),new Vector3(.28f,.24f,.012f),"#fff5e3",t);
            Box("Coloured seal",new Vector3(0,.18f,-.135f),new Vector3(.16f,.065f,.014f),"#"+ColorUtility.ToHtmlStringRGB(StickerColors[bag.sticker]),t);
            if(label) {
                Label(bag.displayTail,new Vector3(0,.035f,-.14f),.048f,"#3e495a",t);
                Label(RushModel.Shops[bag.food],new Vector3(0,-.04f,-.14f),.017f,"#6b6c75",t);
            }
            return t;
        }
        public static LineRenderer Line(string name,Color color,float width,Transform parent) {
            var go=new GameObject(name);go.transform.SetParent(parent,false);var line=go.AddComponent<LineRenderer>();line.useWorldSpace=true;line.positionCount=9;line.widthMultiplier=width;line.numCapVertices=3;line.sharedMaterial=Mat(color);line.startColor=line.endColor=Color.white;return line;
        }
        public static void Strap(LineRenderer line,Vector3 a,Vector3 b,float sag=.025f) {
            for(int i=0;i<9;i++){float f=i/8f;line.SetPosition(i,Vector3.Lerp(a,b,f)+Vector3.down*Mathf.Sin(f*Mathf.PI)*sag);}
        }
        static Mesh Box(Vector3 size,float r) {
            r=Mathf.Min(r,Mathf.Min(size.x,Mathf.Min(size.y,size.z))*.45f);
            var v=new List<Vector3>();var n=new List<Vector3>();var uv=new List<Vector2>();var tris=new List<int>();
            foreach(var normal in new[]{Vector3.right,Vector3.left,Vector3.up,Vector3.down,Vector3.forward,Vector3.back}) {
                Vector3 u=Mathf.Abs(normal.y)>.5f?Vector3.right:Vector3.up,w=Vector3.Cross(normal,u);
                float hn=Vector3.Dot(Abs(normal),size)*.5f,hu=Vector3.Dot(Abs(u),size)*.5f,hw=Vector3.Dot(Abs(w),size)*.5f;
                float[] us={-hu,-hu+r,hu-r,hu},ws={-hw,-hw+r,hw-r,hw};int start=v.Count;
                for(int j=0;j<4;j++)for(int i=0;i<4;i++) {
                    Vector3 p=normal*hn+u*us[i]+w*ws[j],inner=new Vector3(Mathf.Clamp(p.x,-size.x/2+r,size.x/2-r),Mathf.Clamp(p.y,-size.y/2+r,size.y/2-r),Mathf.Clamp(p.z,-size.z/2+r,size.z/2-r));
                    Vector3 d=r>0?(p-inner).normalized:normal;v.Add(r>0?inner+d*r:p);n.Add(d);uv.Add(new Vector2((us[i]+hu)/(hu*2),(ws[j]+hw)/(hw*2)));
                    if(i<3&&j<3){int a=start+j*4+i;tris.AddRange(new[]{a,a+1,a+5,a,a+5,a+4});}
                }
            }
            var mesh=new Mesh();mesh.SetVertices(v);mesh.SetNormals(n);mesh.SetUVs(0,uv);mesh.SetTriangles(tris,0);mesh.RecalculateBounds();return mesh;
        }
        static Vector3 Abs(Vector3 p)=>new Vector3(Mathf.Abs(p.x),Mathf.Abs(p.y),Mathf.Abs(p.z));
    }
}
