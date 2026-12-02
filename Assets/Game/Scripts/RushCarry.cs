using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Foraging {
    public partial class RushRuntime {
        class Carried {
            public Bag bag;public Transform body;public Rigidbody physics;
            public Rigidbody[] anchors=new Rigidbody[2];public LineRenderer[] straps=new LineRenderer[2];
        }
        Transform[] hands=new Transform[2];
        readonly Collider[,] bodyFingerHits=new Collider[2,5];
        readonly Dictionary<int,Carried> carried=new Dictionary<int,Carried>();
        public int PhysicsContacts {get;private set;}
        Foraging.Character.HeroHandRig[] heroHands=new Foraging.Character.HeroHandRig[2];
        public Foraging.Character.HeroHandRig[] CharacterHands=>heroHands;
        public Foraging.Character.HeroBodyRig CharacterBody { get;private set; }
        bool FirstPersonPresentation=>phase=="playing"&&!CharacterCaptureMode&&!ThirdPersonViewActive;
        public bool CharacterCaptureMode { get;set; }
        public bool CharacterNoHUD { get;set; }
        public float CharacterPoseOverride=-1;
        Vector3 visualLastPosition;float visualLastSpeed,visualLastYaw;
        float visualDeliveryUntil;
        Vector3 carryPhysicsPosition;bool carryPhysicsReady;
        void BuildHands() {
            view.fieldOfView=80;
            view.nearClipPlane=.035f;
            var resources=Resources.Load<Foraging.Character.HeroResources>("HeroResources");
            if(!resources)throw new System.InvalidOperationException("Character remaster resources missing. Run HeroAuthor.Create first.");
            for(int hand=0;hand<2;hand++) {
                float side=hand==0?-1:1;
                var instance=Instantiate(hand==0?resources.leftArm:resources.rightArm,view.transform,false);
                instance.name=hand==0?"Left hand":"Right hand";var root=instance.transform;
                root.localPosition=new Vector3(side*.31f,-.34f,1.02f);root.localScale=Vector3.one*.82f;root.localEulerAngles=new Vector3(-8,0,side*-7);hands[hand]=root;
                var rig=instance.GetComponent<Foraging.Character.HeroHandRig>();heroHands[hand]=rig;
                root.gameObject.SetActive(false);
            }
            CharacterBody=Instantiate(resources.fullBody,player,false).GetComponent<Foraging.Character.HeroBodyRig>();
            CharacterBody.name="Protagonist";
            eyePosition=player.InverseTransformPoint(CharacterBody.BindFirstPersonEyes(view.transform));
            visualLastPosition=player.position;visualLastYaw=player.eulerAngles.y;
            for(int hand=0;hand<2;hand++) {
                var rig=hand==0?CharacterBody.leftHand:CharacterBody.rightHand;
                for(int finger=0;finger<5;finger++) {
                    var joint=rig.joints[finger*3].gameObject;
                    var marker=joint.AddComponent<FingerMarker>();marker.hand=hand;marker.finger=finger;
                    var hit=joint.AddComponent<BoxCollider>();hit.isTrigger=true;hit.center=new Vector3(0,.015f,0);hit.size=new Vector3(.023f,.032f,.027f);
                    bodyFingerHits[hand,finger]=hit;hit.enabled=false;
                }
            }
            model.Delivery+=()=>visualDeliveryUntil=Time.time+.65f;
        }
        Vector3 FingerPoint(int hand,int finger){
            var rig=CharacterCaptureMode?heroHands[hand]:hand==0?CharacterBody.leftHand:CharacterBody.rightHand;
            return rig.sockets[Mathf.Clamp(finger,0,4)].position;
        }
        // Keep each strap attached to its assigned finger while drawing both toward the palm.
        Vector3 HandleAnchor(Bag bag,int handle){
            Vector3 finger=FingerPoint(bag.hand,handle==0?bag.fingerA:bag.fingerB);
            Vector3 palm=Vector3.zero;
            for(int i=0;i<5;i++)palm+=FingerPoint(bag.hand,i);
            return Vector3.Lerp(finger,palm*.2f,.16f);
        }
        void SyncCarry() {
            foreach(var id in carried.Keys.ToArray())if(!model.held.Any(b=>b.id==id))ResetBody(id);
            foreach(var b in model.held)if(!carried.ContainsKey(b.id))CreateBody(b);
        }
        void CreateBody(Bag bag) {
            var body=Art.BagModel(bag,null);
            Vector3 handCenter=(HandleAnchor(bag,0)+HandleAnchor(bag,1))*.5f;
            body.position=handCenter-player.up*.225f+player.forward*.025f;
            body.rotation=Quaternion.Euler(0,player.eulerAngles.y,0);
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
        void ResetCarry(){foreach(var id in carried.Keys.ToArray())ResetBody(id);}
        void FixedUpdate() {
            // Damp bag motion relative to its carrier. World-space drag otherwise acts like a constant
            // backward wind while walking, pulling the bag through the player's body.
            Vector3 carrierVelocity=carryPhysicsReady?(player.position-carryPhysicsPosition)/Time.fixedDeltaTime:Vector3.zero;
            carrierVelocity.y=0;if(carrierVelocity.magnitude>20)carrierVelocity=Vector3.zero;
            carryPhysicsPosition=player.position;carryPhysicsReady=true;
            foreach(var c in carried.Values) {
                if(!c.body)continue;
                c.physics.AddForce(carrierVelocity*c.physics.linearDamping,ForceMode.Acceleration);
                for(int handle=0;handle<2;handle++)c.anchors[handle].MovePosition(HandleAnchor(c.bag,handle));
                Vector3 anchor=HandleAnchor(c.bag,0);
                if(Vector3.Distance(c.physics.position,anchor)>1.0f){c.physics.position=anchor+Vector3.down*.4f;c.physics.linearVelocity=Vector3.zero;c.physics.angularVelocity=Vector3.zero;}
            }
        }
        void LateUpdate() {
            foreach(var c in carried.Values)for(int h=0;h<2;h++)Art.Strap(c.straps[h],c.body.TransformPoint(new Vector3(h==0?-.09f:.09f,.225f,h==0?-.075f:.075f)),HandleAnchor(c.bag,h),.015f);
        }
        void UpdateHandVisibility(){
            float dt=Mathf.Max(Time.deltaTime,.0001f);var displacement=player.position-visualLastPosition;displacement.y=0;float speed=Mathf.Min(displacement.magnitude/dt,12);
            bool delivering=Time.time<visualDeliveryUntil;
            bool bodyVisible=phase=="playing"&&!CharacterCaptureMode&&!help&&!phone&&!advert&&!classroom;
            int previewHand=IsRack?(hoverHand>=0?hoverHand:selectedHand):-1;
            CharacterBody.firstPersonPose=FirstPersonPresentation;
            CharacterBody.lookPitch=pitch;
            CharacterBody.raisedMask=previewHand>=0?1<<previewHand:0;
            if(delivering)CharacterBody.raisedMask|=3;
            CharacterBody.heldMask=0;
            foreach(var held in model.held)CharacterBody.heldMask|=1<<held.hand;
            CharacterBody.holding=CharacterBody.heldMask!=0&&!CharacterCaptureMode;

            for(int i=0;i<2;i++) {
                var rig=heroHands[i];
                hands[i].gameObject.SetActive(phase=="playing"&&CharacterCaptureMode);
                if(CharacterCaptureMode){
                    float side=i==0?-1:1;
                    hands[i].localPosition=new Vector3(side*.34f,-.08f,.75f);
                    hands[i].localRotation=Quaternion.Euler(-12,0,side*-7);
                }

                bool heldByThisHand=(CharacterBody.heldMask&(1<<i))!=0;
                var bodyHand=i==0?CharacterBody.leftHand:CharacterBody.rightHand;
                bool preparingGrip=IsRack&&draft!=null&&selectedHand==i;
                for(int f=0;f<5;f++)rig.curl[f]=(heldByThisHand||preparingGrip)?(f==0?.68f:.84f):.22f;
                foreach(var bag in model.held.Where(b=>b.hand==i)){rig.curl[bag.fingerA]=1;rig.curl[bag.fingerB]=1;}
                if(preparingGrip){if(draftA>=0)rig.curl[draftA]=1;if(draftB>=0)rig.curl[draftB]=1;}
                if(CharacterPoseOverride>=0)for(int f=0;f<5;f++)rig.curl[f]=CharacterPoseOverride;
                for(int f=0;f<5;f++){
                    bodyHand.curl[f]=rig.curl[f];
                    bodyFingerHits[i,f].enabled=bodyVisible&&IsRack&&i==selectedHand;
                }
            }
            CharacterBody.ShowFirstPersonBody(bodyVisible);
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
