using System;
using System.Collections.Generic;
using UnityEngine;

namespace Foraging.Character.Authoring {
    public static class OrganicMesh {
        public static float Ellipsoid(Vector3 p,Vector3 c,Vector3 r) {
            p-=c;float k0=new Vector3(p.x/r.x,p.y/r.y,p.z/r.z).magnitude;
            if(k0<.000001f)return -Mathf.Min(r.x,Mathf.Min(r.y,r.z));
            float k1=new Vector3(p.x/(r.x*r.x),p.y/(r.y*r.y),p.z/(r.z*r.z)).magnitude;
            return k0*(k0-1)/Mathf.Max(.000001f,k1);
        }
        public static float Capsule(Vector3 p,Vector3 a,Vector3 b,float ra,float rb) {
            Vector3 v=b-a;float t=Mathf.Clamp01(Vector3.Dot(p-a,v)/v.sqrMagnitude);return (p-a-v*t).magnitude-Mathf.Lerp(ra,rb,t);
        }
        public static float Box(Vector3 p,Vector3 center,Vector3 half,float radius) {
            Vector3 q=p-center;q=new Vector3(Mathf.Abs(q.x),Mathf.Abs(q.y),Mathf.Abs(q.z))-half+Vector3.one*radius;
            return new Vector3(Mathf.Max(q.x,0),Mathf.Max(q.y,0),Mathf.Max(q.z,0)).magnitude+Mathf.Min(Mathf.Max(q.x,Mathf.Max(q.y,q.z)),0)-radius;
        }
        public static float Union(float a,float b,float k) {float h=Mathf.Clamp01(.5f+.5f*(b-a)/k);return Mathf.Lerp(b,a,h)-k*h*(1-h);}
        static readonly int[,] Tets={{0,5,1,6},{0,1,2,6},{0,2,3,6},{0,3,7,6},{0,7,4,6},{0,4,5,6}};
        public static Mesh Surface(string name,Vector3 min,Vector3 max,float spacing,Func<Vector3,float> field) {
            int nx=Mathf.CeilToInt((max.x-min.x)/spacing)+1,ny=Mathf.CeilToInt((max.y-min.y)/spacing)+1,nz=Mathf.CeilToInt((max.z-min.z)/spacing)+1;
            var values=new float[nx*ny*nz];
            for(int z=0;z<nz;z++)for(int y=0;y<ny;y++)for(int x=0;x<nx;x++)values[(z*ny+y)*nx+x]=field(min+new Vector3(x,y,z)*spacing);
            var vertices=new List<Vector3>();var normals=new List<Vector3>();var uv=new List<Vector2>();var triangles=new List<int>();var weld=new Dictionary<Vector3Int,int>();
            Vector3[] p=new Vector3[8];float[] d=new float[8];int[] inside=new int[4],outside=new int[4];
            int Vertex(Vector3 point) {
                var key=new Vector3Int(Mathf.RoundToInt(point.x*100000),Mathf.RoundToInt(point.y*100000),Mathf.RoundToInt(point.z*100000));
                if(weld.TryGetValue(key,out int id))return id;
                id=vertices.Count;weld[key]=id;vertices.Add(point);
                float e=spacing*.2f;var grad=new Vector3(field(point+Vector3.right*e)-field(point-Vector3.right*e),field(point+Vector3.up*e)-field(point-Vector3.up*e),field(point+Vector3.forward*e)-field(point-Vector3.forward*e));normals.Add(grad.normalized);uv.Add(new Vector2(point.x,point.y));return id;
            }
            Vector3 Edge(int a,int b)=>Vector3.Lerp(p[a],p[b],Mathf.Clamp01(d[a]/(d[a]-d[b])));
            void Triangle(Vector3 a,Vector3 b,Vector3 c) {
                if(Vector3.Cross(b-a,c-a).sqrMagnitude<1e-15f)return;
                int ia=Vertex(a),ib=Vertex(b),ic=Vertex(c);
                if(Vector3.Dot(Vector3.Cross(b-a,c-a),normals[ia]+normals[ib]+normals[ic])<0){int temp=ib;ib=ic;ic=temp;}
                triangles.Add(ia);triangles.Add(ib);triangles.Add(ic);
            }
            int[,] corner={{0,0,0},{1,0,0},{1,1,0},{0,1,0},{0,0,1},{1,0,1},{1,1,1},{0,1,1}};
            for(int z=0;z<nz-1;z++)for(int y=0;y<ny-1;y++)for(int x=0;x<nx-1;x++) {
                float low=1e9f,high=-1e9f;
                for(int c=0;c<8;c++){int xx=x+corner[c,0],yy=y+corner[c,1],zz=z+corner[c,2];p[c]=min+new Vector3(xx,yy,zz)*spacing;d[c]=values[(zz*ny+yy)*nx+xx];low=Mathf.Min(low,d[c]);high=Mathf.Max(high,d[c]);}
                if(low>0||high<0)continue;
                for(int t=0;t<6;t++) {
                    int ni=0,no=0;for(int j=0;j<4;j++){int c=Tets[t,j];if(d[c]<=0)inside[ni++]=c;else outside[no++]=c;}
                    if(ni==0||ni==4)continue;
                    if(ni==1)Triangle(Edge(inside[0],outside[0]),Edge(inside[0],outside[1]),Edge(inside[0],outside[2]));
                    else if(ni==3)Triangle(Edge(outside[0],inside[0]),Edge(outside[0],inside[1]),Edge(outside[0],inside[2]));
                    else {var a=Edge(inside[0],outside[0]);var b=Edge(inside[0],outside[1]);var c=Edge(inside[1],outside[0]);var e=Edge(inside[1],outside[1]);Triangle(a,b,c);Triangle(b,e,c);}
                }
            }
            var mesh=new Mesh{name=name,indexFormat=UnityEngine.Rendering.IndexFormat.UInt32};mesh.SetVertices(vertices);mesh.SetNormals(normals);mesh.SetUVs(0,uv);mesh.SetTriangles(triangles,0);mesh.RecalculateBounds();return mesh;
        }
        public static Mesh Reduce(Mesh mesh,float cell) {
            var map=new Dictionary<Vector3Int,int>();var sums=new List<Vector3>();var normals=new List<Vector3>();var counts=new List<int>();var remap=new int[mesh.vertexCount];var v=mesh.vertices;var n=mesh.normals;
            for(int i=0;i<v.Length;i++){var key=new Vector3Int(Mathf.FloorToInt(v[i].x/cell),Mathf.FloorToInt(v[i].y/cell),Mathf.FloorToInt(v[i].z/cell));if(!map.TryGetValue(key,out int id)){id=sums.Count;map[key]=id;sums.Add(Vector3.zero);normals.Add(Vector3.zero);counts.Add(0);}remap[i]=id;sums[id]+=v[i];normals[id]+=n[i];counts[id]++;}
            for(int i=0;i<sums.Count;i++){sums[i]/=counts[i];normals[i]=normals[i].normalized;}
            var triangles=new List<int>();var seen=new HashSet<(int,int,int)>();var source=mesh.triangles;
            for(int i=0;i<source.Length;i+=3){int a=remap[source[i]],b=remap[source[i+1]],c=remap[source[i+2]];if(a==b||b==c||a==c)continue;int lo=Mathf.Min(a,Mathf.Min(b,c)),hi=Mathf.Max(a,Mathf.Max(b,c));if(!seen.Add((lo,a+b+c-lo-hi,hi)))continue;triangles.Add(a);triangles.Add(b);triangles.Add(c);}
            var adjacency=new HashSet<int>[sums.Count];for(int i=0;i<adjacency.Length;i++)adjacency[i]=new HashSet<int>();for(int i=0;i<triangles.Count;i+=3)for(int j=0;j<3;j++){int a=triangles[i+j],b=triangles[i+(j+1)%3];adjacency[a].Add(b);adjacency[b].Add(a);}
            for(int pass=0;pass<3;pass++){var next=new List<Vector3>(sums);for(int i=0;i<sums.Count;i++){if(adjacency[i].Count==0)continue;Vector3 avg=Vector3.zero;foreach(int j in adjacency[i])avg+=sums[j];next[i]=Vector3.Lerp(sums[i],avg/adjacency[i].Count,.24f);}sums=next;}
            var result=new Mesh{name=mesh.name,indexFormat=UnityEngine.Rendering.IndexFormat.UInt32};result.SetVertices(sums);result.SetNormals(normals);result.SetUVs(0,sums.ConvertAll(p=>new Vector2(p.x,p.y)));result.SetTriangles(triangles,0);result.RecalculateNormals();result.RecalculateBounds();UnityEngine.Object.DestroyImmediate(mesh);return result;
        }
        public static Mesh Tube(string name,Vector3[] points,float[] radii,int sides=10,float flatten=1) {
            var v=new List<Vector3>();var n=new List<Vector3>();var t=new List<int>();var uv=new List<Vector2>();
            for(int i=0;i<points.Length;i++) {
                Vector3 direction=(points[Mathf.Min(i+1,points.Length-1)]-points[Mathf.Max(0,i-1)]).normalized;
                Vector3 axis=Vector3.Cross(direction,Mathf.Abs(direction.y)>.9f?Vector3.forward:Vector3.up).normalized,other=Vector3.Cross(direction,axis);
                for(int j=0;j<sides;j++){float a=j*Mathf.PI*2/sides;var normal=axis*Mathf.Cos(a)+other*Mathf.Sin(a);v.Add(points[i]+(axis*Mathf.Cos(a)+other*Mathf.Sin(a)*flatten)*radii[i]);n.Add(normal);uv.Add(new Vector2(j/(float)sides,i/(float)(points.Length-1)));if(i>0){int k=i*sides+j,h=i*sides+(j+1)%sides;t.AddRange(new[]{k,h,k-sides,h,h-sides,k-sides});}}
            }
            for(int end=0;end<2;end++) {
                int ring=end==0?0:(points.Length-1)*sides;int center=v.Count;v.Add(points[end==0?0:points.Length-1]);n.Add((points[end==0?0:points.Length-1]-points[end==0?1:points.Length-2]).normalized);uv.Add(new Vector2(.5f,.5f));
                for(int j=0;j<sides;j++)t.AddRange(new[]{center,ring+j,ring+(j+1)%sides});
            }
            for(int i=0;i<t.Count;i+=3)if(Vector3.Dot(Vector3.Cross(v[t[i+1]]-v[t[i]],v[t[i+2]]-v[t[i]]),n[t[i]]+n[t[i+1]]+n[t[i+2]])<0){int temp=t[i+1];t[i+1]=t[i+2];t[i+2]=temp;}
            var mesh=new Mesh{name=name};mesh.SetVertices(v);mesh.SetNormals(n);mesh.SetUVs(0,uv);mesh.SetTriangles(t,0);mesh.RecalculateBounds();return mesh;
        }
        public static Mesh Merge(string name,List<Mesh> meshes) {var ci=new CombineInstance[meshes.Count];for(int i=0;i<ci.Length;i++)ci[i]=new CombineInstance{mesh=meshes[i],transform=Matrix4x4.identity};var merged=new Mesh{name=name,indexFormat=UnityEngine.Rendering.IndexFormat.UInt32};merged.CombineMeshes(ci,true,false);return merged;}
    }
}
