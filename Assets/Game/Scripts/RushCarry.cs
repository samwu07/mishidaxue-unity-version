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
        Foraging.Character.HeroHandRig[] heroHands=new Foraging.Character.HeroHandRig[2];
        public Foraging.Character.HeroHandRig[] CharacterHands=>heroHands;
        public Foraging.Character.HeroBodyRig CharacterBody { get;private set; }
        public bool CharacterCaptureMode { get;set; }
        public bool CharacterNoHUD { get;set; }
        public float CharacterPoseOverride=-1;
        Vector3 visualLastPosition;float visualLastSpeed,visualLastYaw;
        float visualStride,visualDeliveryUntil;
        void BuildHands() {
            var resources=Resources.Load<Foraging.Character.HeroResources>("HeroResources");
            if(!resources)throw new System.InvalidOperationException("Character remaster resources missing. Run HeroAuthor.Create first.");
            for(int hand=0;hand<2;hand++) {
                float side=hand==0?-1:1;
                var instance=Instantiate(hand==0?resources.leftArm:resources.rightArm,view.transform,false);
                instance.name=hand==0?"Left hand":"Right hand";var root=instance.transform;
                root.localPosition=new Vector3(side*.34f,-.08f,.75f);root.localEulerAngles=new Vector3(-12,0,side*-7);hands[hand]=root;
                var rig=instance.GetComponent<Foraging.Character.HeroHandRig>();heroHands[hand]=rig;
                for(int f=0;f<5;f++) {
                    fingerRoots[hand,f]=rig.joints[f*3];
                    var marker=fingerRoots[hand,f].gameObject.AddComponent<FingerMarker>();marker.hand=hand;marker.finger=f;
                    var hit=fingerRoots[hand,f].gameObject.AddComponent<BoxCollider>();hit.isTrigger=true;hit.center=new Vector3(0,.015f,0);hit.size=new Vector3(.023f,.032f,.027f);
                }
                root.gameObject.SetActive(false);
            }
            CharacterBody=Instantiate(resources.fullBody,player,false).GetComponent<Foraging.Character.HeroBodyRig>();
            CharacterBody.name="Rigged protagonist shadow";CharacterBody.ShadowOnly();visualLastPosition=player.position;visualLastYaw=player.eulerAngles.y;
            model.Delivery+=()=>visualDeliveryUntil=Time.time+.65f;
        }
        Vector3 FingerPoint(int hand,int finger)=>heroHands[Mathf.Clamp(hand,0,1)].sockets[Mathf.Clamp(finger,0,4)].position;
        // 提手锚点由挂载手指根部向掌心轻微聚拢，使袋子落在四指围成的握持区内，而非指尖勾挂。
        // 聚拢幅度刻意很小：两个提手仍保留各自独立的挂载位置，压力计算与 fingerA/fingerB 规则不变。
        Vector3 HandleAnchor(int hand,int fingerA,int fingerB,int handle) {
            int f=handle==0?fingerA:fingerB;
            Vector3 p=FingerPoint(hand,f),palm=Vector3.zero;
            for(int k=0;k<5;k++)palm+=FingerPoint(hand,k);
            palm*=.2f; // 五指根部均值 ≈ 掌心握持中心
            return Vector3.Lerp(p,palm,.16f);
        }
        Vector3 HandleAnchor(Bag bag,int handle)=>HandleAnchor(bag.hand,bag.fingerA,bag.fingerB,handle);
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
                var anchor=new GameObject("Kinematic finger root "+handle).AddComponent<Rigidbody>();anchor.isKinematic=true;anchor.position=HandleAnchor(bag,handle);state.anchors[handle]=anchor;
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
                for(int handle=0;handle<2;handle++)c.anchors[handle].MovePosition(HandleAnchor(c.bag,handle));
                Vector3 anchor=HandleAnchor(c.bag,0);
                if(Vector3.Distance(c.physics.position,anchor)>1.0f){c.physics.position=anchor+Vector3.down*.4f;c.physics.linearVelocity=Vector3.zero;c.physics.angularVelocity=Vector3.zero;}
            }
        }
        void LateUpdate() {
            foreach(var c in carried.Values)for(int h=0;h<2;h++)Art.Strap(c.straps[h],c.body.TransformPoint(new Vector3(h==0?-.09f:.09f,.225f,h==0?-.075f:.075f)),HandleAnchor(c.bag,h),.015f);
            bool pending=IsRack&&draft!=null&&draft.status=="rack";
            if(pending) {
                if(ghostId!=draft.id){if(ghost)Destroy(ghost.gameObject);ghost=Art.BagModel(draft,view.transform);ghostId=draft.id;ghostStraps=new[]{Art.Line("Pending A",Art.C("#e8d3ac"),.012f,ghost),Art.Line("Pending B",Art.C("#e8d3ac"),.012f,ghost)};}
                ghost.gameObject.SetActive(true);ghost.localPosition=new Vector3((selectedHand==0?-1:1)*.34f,-.49f,.9f);ghost.localRotation=Quaternion.identity;
                for(int h=0;h<2;h++) {
                    int finger=h==0?draftA:draftB;Vector3 mount=ghost.TransformPoint(new Vector3(h==0?-.09f:.09f,.225f,h==0?-.075f:.075f));
                    Art.Strap(ghostStraps[h],mount,finger>=0?HandleAnchor(selectedHand,draftA,draftB,h):mount+view.transform.up*.13f,.02f);
                }
            }else if(ghost)ghost.gameObject.SetActive(false);
        }
        void UpdateHandVisibility(){
            float dt=Mathf.Max(Time.deltaTime,.0001f);float speed=(player.position-visualLastPosition).magnitude/dt;
            visualStride+=Mathf.Min(speed,11)*dt*1.8f;
            for(int i=0;i<2;i++) {
                bool delivering=Time.time<visualDeliveryUntil;
                bool raised=CharacterCaptureMode||delivering||model.held.Any(b=>b.hand==i)||(IsRack&&(selectedHand==i||hoverHand==i));
                bool visible=phase=="playing"&&(raised||(!phone&&!IsRack&&!help&&!advert&&!classroom));
                hands[i].gameObject.SetActive(visible);var rig=heroHands[i];rig.Grip(-1,-1);
                float side=i==0?-1:1;float bob=Mathf.Min(speed/8,1)*.006f;
                var mount=raised?new Vector3(side*.34f,-.08f,.75f):new Vector3(side*.31f,-.37f,.58f);
                if(delivering)mount+=new Vector3(0,.025f,.13f)*Mathf.Sin((1-(visualDeliveryUntil-Time.time)/.65f)*Mathf.PI);
                mount+=new Vector3(Mathf.Sin(visualStride)*bob,Mathf.Cos(visualStride*2)*bob,0);
                hands[i].localPosition=Vector3.Lerp(hands[i].localPosition,mount,1-Mathf.Exp(-12*dt));
                hands[i].localRotation=Quaternion.Slerp(hands[i].localRotation,Quaternion.Euler(raised?-12:110,0,side*-7),1-Mathf.Exp(-12*dt));
                // 整手环握提手：四指收拢、拇指扣压；承重提手所在手指握到最紧，其余手指辅助受力。
                // 手型由两点勾挂变为掌心握持，配合 HandleAnchor 向掌心聚拢的挂点更自然。
                // curl 采用三档：拇指 .68 扣压、辅助四指 .84 环握、承重手指 1.0 收紧受力。
                if(model.held.Any(b=>b.hand==i)){for(int f=0;f<5;f++)rig.curl[f]=f==0?.68f:.84f;}
                foreach(var bag in model.held.Where(b=>b.hand==i)){rig.curl[bag.fingerA]=1;rig.curl[bag.fingerB]=1;}
                if(IsRack&&draft!=null&&selectedHand==i){
                    for(int f=0;f<5;f++)rig.curl[f]=f==0?.68f:.84f;
                    if(draftA>=0)rig.curl[draftA]=1;if(draftB>=0)rig.curl[draftB]=1;
                }
                if(CharacterPoseOverride>=0)for(int f=0;f<5;f++)rig.curl[f]=CharacterPoseOverride;
                var bodyHand=i==0?CharacterBody.leftHand:CharacterBody.rightHand;
                for(int f=0;f<5;f++)bodyHand.curl[f]=rig.curl[f];
            }
            float turning=Mathf.DeltaAngle(visualLastYaw,player.eulerAngles.y)/dt;
            if(Time.time<visualDeliveryUntil)CharacterBody.Play("Deliver");
            else if(IsRack&&draft!=null)CharacterBody.Play("Reach");
            else if(model.held.Count>0&&speed<.15f)CharacterBody.Play("Carry");
            else CharacterBody.Motion(speed,controller.isGrounded,turning,visualLastSpeed>6&&speed<.3f);
            visualLastPosition=player.position;visualLastYaw=player.eulerAngles.y;visualLastSpeed=speed;
        }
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
