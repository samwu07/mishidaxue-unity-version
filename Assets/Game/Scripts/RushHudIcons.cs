using System.Collections.Generic;
using UnityEngine;

namespace Foraging {
    public partial class RushRuntime {
        readonly Dictionary<string,Texture2D> hudIcons=new Dictionary<string,Texture2D>();

        void DrawHudIcon(string name,Rect bounds,Color color,bool mirror=false) {
            if(!hudIcons.TryGetValue(name,out var texture)) {
                texture=CreateHudIcon(name);
                hudIcons.Add(name,texture);
            }
            var previous=GUI.color;
            GUI.color=color;
            GUI.DrawTextureWithTexCoords(bounds,texture,mirror?new Rect(1,0,-1,1):new Rect(0,0,1,1),true);
            GUI.color=previous;
        }

        static Texture2D CreateHudIcon(string name) {
            const int size=72;
            var strokes=new List<(Vector2 start,Vector2 end)>();
            void Path(params float[] xy) {
                for(int i=0;i+3<xy.Length;i+=2)strokes.Add((new Vector2(xy[i],xy[i+1]),new Vector2(xy[i+2],xy[i+3])));
            }
            void Circle(float x,float y,float radius) {
                for(int i=0;i<24;i++) {
                    float a=i*Mathf.PI/12,b=(i+1)*Mathf.PI/12;
                    strokes.Add((new Vector2(x+radius*Mathf.Cos(a),y+radius*Mathf.Sin(a)),new Vector2(x+radius*Mathf.Cos(b),y+radius*Mathf.Sin(b))));
                }
            }
            switch(name) {
                case "phone":
                    Path(8,2,16,2,18,4,18,20,16,22,8,22,6,20,6,4,8,2);
                    Path(10,18,14,18);break;
                case "bag":
                    Path(4,8,20,8,21,21,3,21,4,8);Path(8,10,8,5,10,3,14,3,16,5,16,10);break;
                case "hand":
                    Path(9,22,5,17,3,13,4,11,6,11,8,14,8,5,9,3,11,4,11,12,11,3,13,2,14,4,14,12,14,5,16,4,17,6,17,13,17,8,19,7,21,9,20,18,17,22,9,22);break;
                case "chat":
                    Path(5,4,19,4,21,6,21,15,19,17,11,17,5,21,6,17,3,15,3,6,5,4);
                    Path(7,9,17,9);Path(7,12,14,12);break;
                case "orders":
                    Path(5,3,19,3,19,21,16,19,12,21,8,19,5,21,5,3);
                    Path(8,8,16,8);Path(8,12,16,12);Path(8,16,13,16);break;
                case "sun":
                    Circle(12,12,4.2f);
                    for(int i=0;i<8;i++) {
                        float a=i*Mathf.PI/4;
                        var direction=new Vector2(Mathf.Cos(a),Mathf.Sin(a));
                        strokes.Add((Vector2.one*12+direction*7.2f,Vector2.one*12+direction*9.7f));
                    }
                    break;
                case "rain":
                    Path(5,15,3,13,3,10,5,8,8,8,9,5,12,4,15,5,17,8,20,9,22,11,21,14,19,15,5,15);
                    Path(7,18,6,21);Path(12,18,11,21);Path(17,18,16,21);break;
                case "settings":
                    Path(4,6,20,6);Path(4,12,20,12);Path(4,18,20,18);
                    Path(9,4,9,8);Path(15,10,15,14);Path(10,16,10,20);break;
                case "signal":
                    Path(4,18,4,15);Path(9,18,9,12);Path(14,18,14,8);Path(19,18,19,4);break;
                case "battery":
                    Path(2,7,19,7,19,17,2,17,2,7);Path(21,10,21,14);Path(5,12,15,12);break;
            }
            var pixels=new Color32[size*size];
            for(int y=0;y<size;y++)for(int x=0;x<size;x++) {
                var p=new Vector2((x+.5f)/3,24-(y+.5f)/3);
                float distance=25;
                foreach(var (start,end) in strokes) {
                    var segment=end-start;
                    float fraction=Mathf.Clamp01(Vector2.Dot(p-start,segment)/segment.sqrMagnitude);
                    distance=Mathf.Min(distance,Vector2.Distance(p,start+segment*fraction));
                }
                pixels[y*size+x]=new Color32(255,255,255,(byte)(255*Mathf.Clamp01((.84f-distance)*3)));
            }
            var icon=new Texture2D(size,size,TextureFormat.RGBA32,false){name="HUD "+name,wrapMode=TextureWrapMode.Clamp};
            icon.SetPixels32(pixels);
            icon.Apply(false,true);
            return icon;
        }

        void ReleaseHudIcons(){foreach(var texture in hudIcons.Values)Destroy(texture);hudIcons.Clear();}
    }
}
