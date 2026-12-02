using System;
using System.Collections.Generic;
using UnityEngine;
using O=Foraging.Character.Authoring.OrganicMesh;

// Garment sections and anatomical landmarks shared by the mesh and skeleton.
public static class HumanTailor {
    // Shared arm and leg landmarks; skeleton, garment lofts and wrist ribbing all read these.
    public static Vector3 ShoulderRoot(float s)=>new Vector3(s*.140f,1.418f,.002f);
    public static Vector3 UpperArmRoot(float s)=>new Vector3(s*.158f,1.398f,.004f);
    public static Vector3 Elbow(float s)=>new Vector3(s*.196f,1.140f,.014f);
    public static Vector3 Wrist(float s)=>new Vector3(s*.216f,.885f,.030f);
    public static Vector3 HipJoint(float s)=>new Vector3(s*.104f,.885f,.002f);
    public static Vector3 KneeJoint(float s)=>new Vector3(s*.106f,.470f,.016f);
    public static Vector3 AnkleJoint(float s)=>new Vector3(s*.104f,.078f,.018f);
    public static float FootX(float s)=>s*.104f;

    struct Row{public float y,x,z,cz,open;
        public Row(float y,float x,float z,float open=0f,float cz=0f){this.y=y;this.x=x;this.z=z;this.open=open;this.cz=cz;}}
    struct Ring{public float x,z,cz,open;}
    static Ring Loft(Row[] rows,float y){
        int i=0;while(i<rows.Length-2&&rows[i+1].y<y)i++;
        float u=Mathf.InverseLerp(rows[i].y,rows[i+1].y,y);
        float Cubic(Func<Row,float> f){float v0=f(rows[Mathf.Max(0,i-1)]),v1=f(rows[i]),v2=f(rows[i+1]),v3=f(rows[Mathf.Min(rows.Length-1,i+2)]);
            return .5f*(2*v1+(-v0+v2)*u+(2*v0-5*v1+4*v2-v3)*u*u+(-v0+3*v1-3*v2+v3)*u*u*u);}
        return new Ring{x=Mathf.Max(.002f,Cubic(r=>r.x)),z=Mathf.Max(.002f,Cubic(r=>r.z)),cz=Cubic(r=>r.cz),open=Mathf.Max(0f,Cubic(r=>r.open))};
    }

    static readonly Row[] torso={
        new Row(.930f,.153f,.095f),
        new Row(.942f,.159f,.101f),
        new Row(.979f,.162f,.105f),
        new Row(1.070f,.164f,.106f),
        new Row(1.175f,.166f,.109f),
        new Row(1.280f,.175f,.112f),
        new Row(1.370f,.175f,.103f),
        new Row(1.421f,.168f,.092f),
        new Row(1.451f,.136f,.073f),
        new Row(1.468f,.083f,.057f),
        new Row(1.475f,.053f,.049f,0,-.006f),
        new Row(1.477f,.043f,.042f,0,-.009f)};

    static Ring Sample(float y)=>Loft(torso,Mathf.Clamp(y,torso[0].y,torso[torso.Length-1].y));
    public static float TorsoZ(float y,float x,float offset=0f){
        var r=Sample(y);
        float u=Mathf.Clamp01(Mathf.Abs(x)/r.x);
        return r.cz+r.z*Mathf.Sqrt(Mathf.Max(0f,1f-u*u))+offset;
    }

    public static Mesh Torso()=>Profile("Plain pullover",torso,72,caps:false);

    public static void FitTrims(Mesh mesh){
        if(mesh.name=="Fitted cords and zip")return;
        var vertices=mesh.vertices;var normals=mesh.normals;
        for(int k=0;k<vertices.Length;k++){var p=vertices[k];
            p.z=TorsoZ(p.y,p.x,.0035f)+normals[k].z*.0022f;vertices[k]=p;}
        mesh.vertices=vertices;mesh.RecalculateNormals();mesh.RecalculateBounds();mesh.name="Fitted cords and zip";
    }

    public static Mesh Collar(){
        return Grid("Round knit neckline",12,72,(r,j)=>{
            float angle=j*Mathf.PI*2f/72f;
            float cross=r*Mathf.PI*2f/11f;
            float y=1.469f-.008f*Mathf.Cos(angle)+.0055f*Mathf.Sin(cross);
            return new Vector3((.061f+.008f*Mathf.Cos(cross))*Mathf.Sin(angle),y,
                -.006f+(.053f+.008f*Mathf.Cos(cross))*Mathf.Cos(angle));
        },(r,j)=>{
            float angle=j*Mathf.PI*2f/72f;
            float cross=r*Mathf.PI*2f/11f;
            return new Vector3(Mathf.Cos(cross)*Mathf.Sin(angle),Mathf.Sin(cross),Mathf.Cos(cross)*Mathf.Cos(angle));
        },cap:false);
    }

    static Mesh Grid(string name,int rows,int sides,Func<int,int,Vector3> point,Func<int,int,Vector3> normal,bool cap=true,Func<int,int,bool> omit=null){
        var v=new List<Vector3>();var n=new List<Vector3>();var uv=new List<Vector2>();var tri=new List<int>();
        for(int r=0;r<rows;r++)for(int j=0;j<sides;j++){v.Add(point(r,j));n.Add(normal(r,j));uv.Add(new Vector2(j/(float)sides,r/(float)(rows-1)));}
        void Face(int a,int b,int c){if(Vector3.Dot(Vector3.Cross(v[b]-v[a],v[c]-v[a]),n[a]+n[b]+n[c])<0){int d=b;b=c;c=d;}tri.Add(a);tri.Add(b);tri.Add(c);}
        for(int r=0;r<rows-1;r++)for(int j=0;j<sides;j++){if(omit!=null&&omit(r,j))continue;int a=r*sides+j,b=r*sides+(j+1)%sides,c=(r+1)*sides+j,d=(r+1)*sides+(j+1)%sides;Face(a,c,b);Face(b,c,d);}
        if(cap)foreach(int r in new[]{0,rows-1}){
            Vector3 c=Vector3.zero;
            for(int j=0;j<sides;j++)c+=v[r*sides+j];
            c/=sides;
            int id=v.Count;
            v.Add(c);
            n.Add(r==0?Vector3.down:Vector3.up);
            uv.Add(new Vector2(.5f,r==0?0:1));
            for(int j=0;j<sides;j++)Face(id,r*sides+j,r*sides+(j+1)%sides);
        }
        var mesh=new Mesh{name=name};mesh.SetVertices(v);mesh.SetNormals(n);mesh.SetUVs(0,uv);mesh.SetTriangles(tri,0);mesh.RecalculateNormals();mesh.RecalculateBounds();return mesh;
    }
    static Mesh Profile(string name,Row[] rows,int sides=64,Func<Vector3,Vector3> sculpt=null,bool caps=true){
        var dense=new List<Row>();
        for(int i=0;i<rows.Length-1;i++)for(int k=0;k<4;k++){float y=Mathf.Lerp(rows[i].y,rows[i+1].y,k/4f);var r=Loft(rows,y);dense.Add(new Row(y,r.x,r.z,r.open,r.cz));}
        dense.Add(rows[rows.Length-1]);var loft=dense.ToArray();
        float Angle(int r,int j){float edge=loft[r].open>1e-4f?Mathf.Asin(Mathf.Clamp01(loft[r].open/loft[r].x)):0f;
            return edge>0f?edge+(Mathf.PI*2f-2f*edge)*j/(sides-1):j*Mathf.PI*2f/sides;}
        Vector3 Point(int r,int j){var a=loft[r];float t=Angle(r,j);var p=new Vector3(a.x*Mathf.Sin(t),a.y,a.cz+a.z*Mathf.Cos(t));return sculpt==null?p:sculpt(p);}
        return Grid(name,loft.Length,sides,Point,(r,j)=>new Vector3(Mathf.Sin(Angle(r,j)),0,Mathf.Cos(Angle(r,j))),loft[0].open<=1e-4f&&caps,(r,j)=>loft[r].open>1e-4f&&j==sides-1);
    }
    static Mesh Shell(string name,Vector3 min,Vector3 max,float step,Func<Vector3,float> field)=>O.Reduce(O.Surface(name,min,max,step,field),step*1.45f);

    // ---- pullover ----
    public static Mesh Sleeve(float side){
        Vector3 s=ShoulderRoot(side),e=Elbow(side),w=Wrist(side);
        Vector3 up=(e-s).normalized,fore=(w-e).normalized;
        Vector3 u1=Vector3.Cross(fore,up).normalized,u2=Vector3.Cross(fore,u1).normalized;
        Vector3 lo=Vector3.Min(Vector3.Min(s,e),w),hi=Vector3.Max(Vector3.Max(s,e),w);
        float x0=Mathf.Min(lo.x,hi.x)-.14f,x1=Mathf.Max(lo.x,hi.x)+.14f;
        return Shell("Draped sleeve",new Vector3(x0,lo.y-.07f,-.14f),new Vector3(x1,hi.y+.08f,.14f),.0068f,p=>{
            float cap=O.Ellipsoid(p,s+new Vector3(-side*.014f,-.021f,.002f),new Vector3(.057f,.049f,.056f));
            float upper=O.Capsule(p,s+up*.038f,e-up*.012f,.064f,.055f);
            float lower=O.Capsule(p,e-up*.004f,w+fore*.012f,.055f,.046f);
            float f=O.Union(O.Union(cap,upper,.028f),lower,.026f);
            Vector3 d=p-e;float along=Vector3.Dot(d,fore);float angle=Mathf.Atan2(Vector3.Dot(d,u2),Vector3.Dot(d,u1));
            f+=.0034f*Mathf.Exp(-Mathf.Pow((along+.070f)/.058f,2))*Mathf.Cos(angle*3f);
            f-=.0015f*Mathf.Exp(-Mathf.Pow((along+.150f)/.048f,2))*(1f+Mathf.Cos(angle*9f))*.5f;
            // Keep the fabric above the wrist plane: fore points down the arm, so the kept half-space is -Dot.
            return Mathf.Max(f,Vector3.Dot(p-(w+fore*.004f),fore));
        });
    }
    public static Mesh Cuff(float side){
        Vector3 w=Wrist(side),e=Elbow(side),axis=(w-e).normalized;
        Vector3 x=Vector3.Cross(axis,Vector3.forward).normalized,z=Vector3.Cross(x,axis).normalized;
        float[] along={-.024f,-.013f,.001f,.010f},radius={.046f,.047f,.044f,.041f};
        return Grid("Fitted wrist ribbing",4,64,(r,j)=>{float t=j*Mathf.PI*2/64;
            return w+axis*along[r]+(x*Mathf.Sin(t)+z*Mathf.Cos(t))*radius[r];},
            (r,j)=>x*Mathf.Sin(j*Mathf.PI*2/64)+z*Mathf.Cos(j*Mathf.PI*2/64));
    }
    static readonly Row[] trousers={
        new Row(.088f,.065f,.068f,0,.018f),
        new Row(.112f,.067f,.070f,0,.018f),
        new Row(.165f,.075f,.077f,0,.014f),
        new Row(.245f,.078f,.082f,0,.012f),
        new Row(.370f,.076f,.079f,0,.009f),
        new Row(.470f,.081f,.084f,0,.006f),
        new Row(.560f,.085f,.092f,0,.006f),
        new Row(.670f,.090f,.101f,0,.006f),
        new Row(.780f,.093f,.106f,0,.006f),
        new Row(.870f,.098f,.107f,0,.006f),
        new Row(.965f,.101f,.101f,0,.006f)
    };

    public static Mesh Pants(){
        float Ellipse(float x,float z,float width,float depth){
            return (new Vector2(x/width,z/depth).magnitude-1f)*Mathf.Min(width,depth);
        }
        return Shell("Continuous plain trousers",new Vector3(-.218f,.074f,-.128f),new Vector3(.218f,.980f,.138f),.0045f,p=>{
            var section=Loft(trousers,p.y);
            float waist=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.815f,.950f,p.y));
            float centre=Mathf.Lerp(.104f,.061f,waist);
            float z=p.z-section.cz;
            float knee=Mathf.Exp(-Mathf.Pow((p.y-.48f)/.064f,2));
            float angle=Mathf.Atan2(z,Mathf.Abs(p.x)-centre);
            float fold=.0018f*knee*Mathf.Cos(2f*angle+30f*p.y);
            float left=Ellipse(p.x+centre,z,section.x+fold,section.z+fold);
            float right=Ellipse(p.x-centre,z,section.x+fold,section.z+fold);
            float join=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.742f,.874f,p.y));
            float legs=O.Union(left,right,Mathf.Lerp(.002f,.090f,join));
            float hips=Ellipse(p.x,z,Mathf.Lerp(.180f,.149f,waist),section.z);
            float cloth=Mathf.Lerp(legs,hips,waist);
            return Mathf.Max(cloth,Mathf.Max(.088f-p.y,p.y-.965f));
        });
    }

    public static Mesh BareFoot(float side){
        float x=FootX(side);
        Vector3 min=new Vector3(x-.070f,-.006f,-.078f);
        Vector3 max=new Vector3(x+.070f,.162f,.163f);
        return Shell("Ankle, instep and five toes",min,max,.0027f,p=>{
            p.x=(p.x-x)*side;
            float heel=O.Ellipsoid(p,new Vector3(0,.034f,-.027f),new Vector3(.035f,.036f,.038f));
            float instep=O.Ellipsoid(p,new Vector3(-.005f,.040f,.023f),new Vector3(.036f,.041f,.063f));
            float forefoot=O.Ellipsoid(p,new Vector3(.002f,.025f,.077f),new Vector3(.047f,.027f,.052f));
            float ankle=O.Capsule(p,new Vector3(0,.052f,.005f),new Vector3(0,.140f,.017f),.039f,.034f);
            float foot=O.Union(O.Union(heel,instep,.012f),O.Union(forefoot,ankle,.013f),.018f);
            for(int toe=0;toe<5;toe++){
                float u=toe/4f;
                float centreX=Mathf.Lerp(-.030f,.039f,u);
                float centreZ=Mathf.Lerp(.124f,.102f,Mathf.Pow(u,1.3f));
                Vector3 centre=new Vector3(centreX,Mathf.Lerp(.021f,.017f,u),centreZ);
                Vector3 radii=new Vector3(Mathf.Lerp(.014f,.008f,u),Mathf.Lerp(.017f,.012f,u),Mathf.Lerp(.027f,.017f,u));
                foot=O.Union(foot,O.Ellipsoid(p,centre,radii),.0055f);
            }
            return Mathf.Max(Mathf.Max(foot,.003f-p.y),p.y-.148f);
        });
    }

    public static Mesh Ankle(float side){
        float x=FootX(side);
        return Shell("Visible ankle above sneaker",new Vector3(x-.047f,.067f,-.045f),
            new Vector3(x+.047f,.151f,.063f),.003f,p=>{
                float ankle=O.Capsule(p,new Vector3(x,.068f,.004f),new Vector3(x,.139f,.017f),.032f,.034f);
                return Mathf.Max(ankle,Mathf.Max(.073f-p.y,p.y-.145f));
            });
    }

    // ---- head ----
    static readonly Row[] head={
        new Row(1.424f,.041f,.041f,0f,-.011f),new Row(1.466f,.043f,.043f,0f,-.010f),new Row(1.500f,.047f,.046f,0f,-.005f),
        new Row(1.546f,.069f,.057f,0f,.014f),new Row(1.569f,.088f,.073f,0f,.005f),new Row(1.598f,.098f,.083f),
        new Row(1.624f,.100f,.087f),new Row(1.660f,.099f,.090f,0f,-.002f),new Row(1.696f,.094f,.087f,0f,-.006f),
        new Row(1.730f,.082f,.075f,0f,-.009f),new Row(1.758f,.056f,.050f,0f,-.010f),new Row(1.774f,.012f,.012f,0f,-.010f)};
    // Facial attachments use exactly the same sculpt as the skin, including lip and chin projection.
    static float JawScale(float y)=>Mathf.Lerp(1f,.94f,Mathf.SmoothStep(0,1,Mathf.InverseLerp(1.612f,1.558f,y)));
    static Vector3 SculptHead(Vector3 p){
        p.x*=JawScale(p.y);
        if(p.z>0){float front=Mathf.Clamp01(p.z/.070f);
            float chin=.0084f*Mathf.Exp(-Mathf.Pow(p.x/.028f,2)-Mathf.Pow((p.y-1.558f)/.018f,2));
            float nose=(.0112f+.0021f*Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(1.626f,1.612f,p.y)))*Mathf.Exp(-Mathf.Pow(p.x/.0116f,2)-Mathf.Pow((p.y-1.612f)/.020f,2));
            float lips=.0038f*Mathf.Exp(-Mathf.Pow(p.x/.0240f,2)-Mathf.Pow((p.y-1.585f)/.0110f,2));
            float brow=.0024f*Mathf.Exp(-Mathf.Pow(p.x/.048f,2)-Mathf.Pow((p.y-1.666f)/.016f,2));
            p.z+=(chin+nose+lips+brow)*front;}
        float cheek=Mathf.Exp(-Mathf.Pow((Mathf.Abs(p.x)-.062f)/.026f,2)-Mathf.Pow((p.y-1.612f)/.030f,2));
        p.x*=1f+.026f*cheek;p.z+=.004f*cheek*Mathf.Max(0f,p.z)/.086f;return p;
    }
    public static float FaceZ(float y,float x,float offset=0f){var r=Loft(head,Mathf.Clamp(y,head[3].y,head[head.Length-1].y));
        float rawX=x/JawScale(y);float u=Mathf.Clamp01(Mathf.Abs(rawX)/r.x);return SculptHead(new Vector3(rawX,y,r.cz+r.z*Mathf.Sqrt(Mathf.Max(0,1-u*u)))).z+offset;}
    public static float HeadHalfWidth(float y)=>Loft(head,Mathf.Clamp(y,head[3].y,head[head.Length-1].y)).x*JawScale(y);
    public static Mesh Head()=>Profile("Human face jaw and neck",head,80,SculptHead);
}
