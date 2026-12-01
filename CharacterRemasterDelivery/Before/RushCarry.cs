using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Foraging {
    public partial class RushRuntime {
        class Carried {
            public Bag bag;public Transform body;public Rigidbody physics;
            public Rigidbody[] anchors=new Rigidbody[2];public LineRenderer[] straps=new LineRenderer[2];
        }
        Transform[] hands=new Transform[2];Transform[,] fingerRoots=new Transform[2,5];
        readonly Dictionary<int,Carried> carried=new Dictionary<int,Carried>();
        Transform ghost;LineRenderer[] ghostStraps;int ghostId=-1;
        public int PhysicsContacts {get;private set;}
        void BuildHands() {
            for(int hand=0;hand<2;hand++) {
                float side=hand==0?-1:1;
                var root=new GameObject(hand==0?"Left hand":"Right hand").transform;root.SetParent(view.transform,false);root.localPosition=new Vector3(side*.34f,-.08f,.75f);root.localEulerAngles=new Vector3(-12,0,side*-7);hands[hand]=root;
                Art.Part("Palm",Vector3.zero,new Vector3(.155f,.13f,.065f),"#ebc7ae",root,bevel:.024f);
                Art.Part("Wrist",new Vector3(0,-.11f,.005f),new Vector3(.095f,.12f,.075f),"#ebc7ae",root,bevel:.026f);
                Art.Part("Cream sweatshirt cuff",new Vector3(0,-.21f,.015f),new Vector3(.13f,.1f,.105f),"#e8e8df",root,bevel:.024f);
                Art.Part("Blue sleeve",new Vector3(0,-.35f,.04f),new Vector3(.145f,.22f,.13f),"#a6becf",root,bevel:.03f);
                for(int finger=0;finger<5;finger++) {
                    float x=side*(finger==0?-.1f:-.064f+(finger-1)*.042f),length=new[]{.075f,.11f,.125f,.115f,.09f}[finger];
                    var f=new GameObject(new[]{"Thumb","Index","Middle","Ring","Little"}[finger]).transform;f.SetParent(root,false);f.localPosition=new Vector3(x,finger==0?-.025f:.066f,-.005f);if(finger==0)f.localEulerAngles=new Vector3(0,0,side*40);
                    fingerRoots[hand,finger]=f;
                    for(int segment=0;segment<3;segment++) {
                        Art.Part("Finger phalanx",new Vector3(0,length*(segment+.5f)/3,0),new Vector3(.029f,length/3+.008f,.031f),"#ebc7ae",f,"box",bevel:.012f);
                        Art.Ball("Knuckle",new Vector3(0,length*segment/3,0),new Vector3(.031f,.028f,.033f),"#e8c3aa",f);
                    }
                    Art.Part("Fingernail",new Vector3(0,length-.012f,-.017f),new Vector3(.018f,.024f,.004f),"#f5dfd0",f,bevel:.002f);
                    var marker=f.gameObject.AddComponent<FingerMarker>();marker.hand=hand;marker.finger=finger;var hit=f.gameObject.AddComponent<BoxCollider>();hit.isTrigger=true;hit.center=new Vector3(0,length*.5f,0);hit.size=new Vector3(.038f,length,.05f);
                }
                root.gameObject.SetActive(false);
            }
        }
        Vector3 FingerPoint(int hand,int finger)=>fingerRoots[Mathf.Clamp(hand,0,1),Mathf.Clamp(finger,0,4)].TransformPoint(new Vector3(0,.008f,-.016f));
        void SyncCarry() {
            foreach(var id in carried.Keys.ToArray())if(!model.held.Any(b=>b.id==id))ResetBody(id);
            foreach(var b in model.held)if(!carried.ContainsKey(b.id))CreateBody(b);
        }
        void CreateBody(Bag bag) {
            var body=Art.BagModel(bag,null);body.position=view.transform.TransformPoint(new Vector3((bag.hand==0?-1:1)*.34f,-.49f,.9f));body.rotation=view.transform.rotation;
            var collider=body.gameObject.AddComponent<BoxCollider>();collider.size=new Vector3(.43f,.43f,.24f);
            collider.material=new PhysicsMaterial("Takeout bag contacts"){dynamicFriction=.14f,staticFriction=.2f,bounciness=.16f};
            Physics.IgnoreCollision(collider,controller,true);
            var rb=body.gameObject.AddComponent<Rigidbody>();rb.mass=bag.weight;rb.linearDamping=2;rb.angularDamping=5.8f;rb.collisionDetectionMode=CollisionDetectionMode.ContinuousDynamic;rb.interpolation=RigidbodyInterpolation.Interpolate;rb.solverIterations=12;rb.solverVelocityIterations=8;rb.maxAngularVelocity=5;
            var state=new Carried{bag=bag,body=body,physics=rb};
            for(int handle=0;handle<2;handle++) {
                var anchor=new GameObject("Kinematic finger root "+handle).AddComponent<Rigidbody>();anchor.isKinematic=true;anchor.position=FingerPoint(bag.hand,handle==0?bag.fingerA:bag.fingerB);state.anchors[handle]=anchor;
                var spring=body.gameObject.AddComponent<SpringJoint>();spring.autoConfigureConnectedAnchor=false;spring.connectedBody=anchor;spring.connectedAnchor=Vector3.zero;spring.anchor=new Vector3(handle==0?-.09f:.09f,.225f,handle==0?-.075f:.075f);spring.minDistance=.14f;spring.maxDistance=.21f;spring.spring=68;spring.damper=8.5f;spring.tolerance=.003f;
                state.straps[handle]=Art.Line("Handle "+(char)('A'+handle),Art.C("#e8d3ac"),.012f,body);
            }
            body.gameObject.AddComponent<CarryContact>().owner=this;carried[bag.id]=state;
        }
        public void CountContact(){PhysicsContacts++;}
        void ResetBody(int id) {
            if(!carried.TryGetValue(id,out var c))return;
            foreach(var anchor in c.anchors)if(anchor)Destroy(anchor.gameObject);if(c.body)Destroy(c.body.gameObject);carried.Remove(id);
        }
        void ResetCarry(){foreach(var id in carried.Keys.ToArray())ResetBody(id);if(ghost)Destroy(ghost.gameObject);ghost=null;ghostId=-1;}
        void FixedUpdate() {
            foreach(var c in carried.Values) {
                if(!c.body)continue;
                for(int handle=0;handle<2;handle++)c.anchors[handle].MovePosition(FingerPoint(c.bag.hand,handle==0?c.bag.fingerA:c.bag.fingerB));
                Vector3 anchor=FingerPoint(c.bag.hand,c.bag.fingerA);
                if(Vector3.Distance(c.physics.position,anchor)>1.0f){c.physics.position=anchor+Vector3.down*.4f;c.physics.linearVelocity=Vector3.zero;c.physics.angularVelocity=Vector3.zero;}
            }
        }
        void LateUpdate() {
            foreach(var c in carried.Values)for(int h=0;h<2;h++)Art.Strap(c.straps[h],c.body.TransformPoint(new Vector3(h==0?-.09f:.09f,.225f,h==0?-.075f:.075f)),FingerPoint(c.bag.hand,h==0?c.bag.fingerA:c.bag.fingerB),.015f);
            bool pending=IsRack&&draft!=null&&draft.status=="rack";
            if(pending) {
                if(ghostId!=draft.id){if(ghost)Destroy(ghost.gameObject);ghost=Art.BagModel(draft,view.transform);ghostId=draft.id;ghostStraps=new[]{Art.Line("Pending A",Art.C("#e8d3ac"),.012f,ghost),Art.Line("Pending B",Art.C("#e8d3ac"),.012f,ghost)};}
                ghost.gameObject.SetActive(true);ghost.localPosition=new Vector3((selectedHand==0?-1:1)*.34f,-.49f,.9f);ghost.localRotation=Quaternion.identity;
                for(int h=0;h<2;h++) {
                    int finger=h==0?draftA:draftB;Vector3 mount=ghost.TransformPoint(new Vector3(h==0?-.09f:.09f,.225f,h==0?-.075f:.075f));
                    Art.Strap(ghostStraps[h],mount,finger>=0?FingerPoint(selectedHand,finger):mount+view.transform.up*.13f,.02f);
                }
            }else if(ghost)ghost.gameObject.SetActive(false);
        }
        void UpdateHandVisibility(){for(int i=0;i<2;i++)hands[i].gameObject.SetActive(phase=="playing"&&(model.held.Any(b=>b.hand==i)||(IsRack&&(selectedHand==i||hoverHand==i))));}
        public float[] Pressure(int hand) {
            var pressure=new float[5];
            foreach(var b in model.held) {
                int side=b==draft?selectedHand:b.hand,a=b==draft?draftA:b.fingerA,c=b==draft?draftB:b.fingerB;
                if(side!=hand)continue;if(a>=0)pressure[a]+=b.weight*.5f;if(c>=0)pressure[c]+=b.weight*.5f;
            }
            if(draft!=null&&draft.status=="rack"&&selectedHand==hand){if(draftA>=0)pressure[draftA]+=draft.weight*.5f;if(draftB>=0)pressure[draftB]+=draft.weight*.5f;}
            return pressure;
        }
    }
}
