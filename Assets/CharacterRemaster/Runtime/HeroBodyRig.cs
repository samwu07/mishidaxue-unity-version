using System.Collections.Generic;
using UnityEngine;
namespace Foraging.Character {
    [DefaultExecutionOrder(-10)]
    public class HeroBodyRig : MonoBehaviour {
        public Animator animator;
        public HeroHandRig leftHand,rightHand;
        public SkinnedMeshRenderer[] surfaces;
        string state;
        float stopUntil;
        Transform head,firstPersonView;
        readonly List<MeshRenderer> shadowShapes=new List<MeshRenderer>();
        Vector3 eyeInHead;
        Transform[] upper=new Transform[2],forearm=new Transform[2];
        public bool holding;
        public bool firstPersonPose;
        public float lookPitch;
        public int heldMask,raisedMask;
        Vector3[] handRestPosition=new Vector3[2];Quaternion[] handRestRotation=new Quaternion[2];
        void Awake(){var all=GetComponentsInChildren<Transform>(true);foreach(var t in all)if(t.name=="Head"){head=t;break;}for(int h=0;h<2;h++){string prefix=h==0?"Left":"Right";foreach(var t in all){if(t.name==prefix+"UpperArm")upper[h]=t;if(t.name==prefix+"Forearm")forearm[h]=t;}var hand=h==0?leftHand:rightHand;handRestPosition[h]=hand.transform.localPosition;handRestRotation[h]=hand.transform.localRotation;}}
        void LateUpdate(){
            if(firstPersonView&&firstPersonPose){
                // The view represents the eye pose. Torso animation can freely move below it.
                head.rotation=firstPersonView.rotation;
                head.position+=firstPersonView.position-head.TransformPoint(eyeInHead);
            }
            for(int h=0;h<2;h++){
                var hand=h==0?leftHand:rightHand;
                var arm=upper[h];
                var elbow=forearm[h];
                if(!arm||!elbow)continue;
                hand.transform.SetLocalPositionAndRotation(handRestPosition[h],handRestRotation[h]);

                float side=h==0?-1f:1f;
                bool held=firstPersonPose&&(heldMask&(1<<h))!=0;
                bool raised=firstPersonPose&&(raisedMask&(1<<h))!=0;
                if(held||raised){
                    float lowerHand=Mathf.SmoothStep(0,1,Mathf.InverseLerp(10,55,lookPitch));
                    var heldTarget=new Vector3(side*(raised?.25f:.32f),
                        Mathf.Lerp(raised?1.48f:1.40f,1.03f,lowerHand),
                        Mathf.Lerp(raised?.48f:.43f,.25f,lowerHand));
                    var rotation=transform.rotation*Quaternion.Euler(held?-20f:0f,0f,side*(held?-7f:-4f));
                    var bend=transform.TransformDirection(new Vector3(side*.12f,-1f,-.25f));
                    PlaceWrist(hand,arm,elbow,transform.TransformPoint(heldTarget),rotation,bend);
                }

                // Sweep the hand bones against the clothes' outer edge, then move the
                // entire arm to make room. Fingers keep their animated grip and stay at the wrist.
                var outward=transform.right*side;
                float clearance=HandClearance(hand.wrist.position-outward*.034f,side);
                clearance=Mathf.Max(clearance,HandClearance(hand.transform.TransformPoint(-.052f,.006f,0f),side));
                clearance=Mathf.Max(clearance,HandClearance(hand.transform.TransformPoint(.052f,.006f,0f),side));
                foreach(var joint in hand.joints)clearance=Mathf.Max(clearance,HandClearance(joint.position,side));
                for(int finger=0;finger<5;finger++){
                    var tipJoint=hand.joints[finger*3+2];
                    clearance=Mathf.Max(clearance,HandClearance(tipJoint.TransformPoint(0f,.027f,0f),side));
                }
                if(clearance<=0f)continue;

                var target=hand.wrist.position+outward*clearance;
                // Lift slightly if necessary to preserve sideways clearance at full reach.
                float reach=Vector3.Distance(arm.position,elbow.position)+Vector3.Distance(elbow.position,hand.wrist.position)-.001f;
                Vector3 offset=target-arm.position;
                float height=Vector3.Dot(offset,transform.up);
                float horizontalLengthSq=(offset-transform.up*height).sqrMagnitude;
                float maxHeight=Mathf.Sqrt(Mathf.Max(0f,reach*reach-horizontalLengthSq));
                target+=transform.up*(Mathf.Clamp(height,-maxHeight,maxHeight)-height);
                var elbowHint=elbow.position-arm.position+outward*.08f;
                PlaceWrist(hand,arm,elbow,target,hand.transform.rotation,elbowHint);
            }
        }

        float HandClearance(Vector3 worldPoint,float side){
            Vector3 point=transform.InverseTransformPoint(worldPoint);
            // Trousers can sweep forward and back during locomotion. Their lateral
            // extent stays within 22 cm. Above the waist only check near the pullover.
            if(point.y>1f&&Mathf.Abs(point.z)>.15f)return 0f;
            float outerEdge=Mathf.Lerp(.22f,.18f,Mathf.InverseLerp(.94f,1.04f,point.y));
            return outerEdge+.015f-side*point.x;
        }

        static void PlaceWrist(HeroHandRig hand,Transform upperArm,Transform elbow,
            Vector3 target,Quaternion handRotation,Vector3 elbowHint){
            Vector3 shoulder=upperArm.position;
            float upperLength=Vector3.Distance(shoulder,elbow.position);
            float forearmLength=Vector3.Distance(elbow.position,hand.wrist.position);
            Vector3 delta=target-shoulder;
            if(delta.sqrMagnitude<.000001f)return;
            Vector3 axis=delta.normalized;
            float distance=Mathf.Clamp(delta.magnitude,Mathf.Abs(upperLength-forearmLength)+.001f,upperLength+forearmLength-.001f);
            Vector3 bend=Vector3.ProjectOnPlane(elbowHint,axis).normalized;
            float along=(upperLength*upperLength-forearmLength*forearmLength+distance*distance)/(2f*distance);
            float height=Mathf.Sqrt(Mathf.Max(0f,upperLength*upperLength-along*along));
            Vector3 desiredElbow=shoulder+axis*along+bend*height;
            upperArm.rotation=Quaternion.FromToRotation(elbow.position-shoulder,desiredElbow-shoulder)*upperArm.rotation;
            elbow.rotation=Quaternion.FromToRotation(hand.wrist.position-elbow.position,shoulder+axis*distance-elbow.position)*elbow.rotation;
            Vector3 wrist=hand.wrist.position;
            hand.transform.rotation=handRotation;
            hand.transform.position+=wrist-hand.wrist.position;
        }
        public void Motion(float speed,bool grounded,float turn,bool stop=false) {
            if(stop)stopUntil=Time.time+.25f;
            if(Time.time<stopUntil&&speed<.3f)stop=true;
            string next=!grounded?"Jump":stop?"Stop":speed>8?"Run":speed>.15f?"Walk":Mathf.Abs(turn)>25?"Turn":"Idle";
            Play(next);
        }
        public void Play(string next){if(state==next)return;state=next;if(animator)animator.CrossFadeInFixedTime(next,.14f);}
        public Vector3 BindFirstPersonEyes(Transform view){
            var eyes=System.Array.Find(surfaces,surface=>surface.name=="Eyes");
            Vector3 eyeCenter=eyes.transform.TransformPoint(eyes.sharedMesh.bounds.center);
            eyeInHead=head.InverseTransformPoint(eyeCenter);
            firstPersonView=view;
            CreateShadowShapes();
            ShowFirstPersonBody(false);
            return eyeCenter;
        }
        void CreateShadowShapes(){
            // Follow the chest so looking down doesn't turn the projected skull on end.
            Transform chest=head.parent.parent;
            var material=leftHand.handSkin.sharedMaterial;
            shadowShapes.Add(CreateShadowShape("Head shadow",chest,
                chest.InverseTransformPoint(transform.TransformPoint(0f,1.608f,.014f)),
                new Vector3(.407f,.429f,.362f),material));
            shadowShapes.Add(CreateShadowShape("Neck shadow",chest,
                chest.InverseTransformPoint(transform.TransformPoint(0f,1.488f,0f)),
                new Vector3(.145f,.172f,.133f),material));

            var bones=GetComponentsInChildren<Transform>(true);
            for(int i=0;i<2;i++){
                string side=i==0?"Left":"Right";
                var hand=i==0?leftHand:rightHand;
                var thigh=System.Array.Find(bones,bone=>bone.name==side+"Thigh");
                var shin=System.Array.Find(bones,bone=>bone.name==side+"Shin");
                var foot=System.Array.Find(bones,bone=>bone.name==side+"Foot");
                AddLimbShadow(side+" upper arm shadow",upper[i],forearm[i],.185f,material);
                AddLimbShadow(side+" forearm shadow",forearm[i],hand.wrist,.166f,material);
                AddLimbShadow(side+" thigh shadow",thigh,shin,.223f,material);
                AddLimbShadow(side+" shin shadow",shin,foot,.193f,material);
                shadowShapes.Add(CreateShadowShape(side+" hand shadow",hand.wrist,
                    Vector3.up*.066f,new Vector3(.098f,.171f,.056f),material));
            }
        }
        void AddLimbShadow(string label,Transform start,Transform end,float width,Material material){
            if(!start||!end)return;
            Vector3 segment=start.InverseTransformPoint(end.position);
            // Overlap each joint so the silhouette stays continuous as the limbs bend.
            var scale=new Vector3(width,(segment.magnitude+width*.65f)*.5f,width);
            var renderer=CreateShadowShape(label,start,segment*.5f,scale,material,PrimitiveType.Capsule);
            renderer.transform.localRotation=Quaternion.FromToRotation(Vector3.up,segment);
            shadowShapes.Add(renderer);
        }
        static MeshRenderer CreateShadowShape(string label,Transform parent,Vector3 offset,Vector3 scale,Material material,
            PrimitiveType primitive=PrimitiveType.Sphere){
            var shape=GameObject.CreatePrimitive(primitive);
            shape.name=label;
            shape.transform.SetParent(parent,false);
            shape.transform.localPosition=offset;
            shape.transform.localScale=scale;
            var collider=shape.GetComponent<Collider>();
            collider.enabled=false;
            Destroy(collider);
            var renderer=shape.GetComponent<MeshRenderer>();
            renderer.sharedMaterial=material;
            renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly;
            renderer.receiveShadows=false;
            return renderer;
        }
        public void UseSimpleShadows(bool enabled){
            foreach(var shape in shadowShapes)if(shape)shape.enabled=enabled;
        }
        public void ShowFirstPersonBody(bool visible){
            UseSimpleShadows(true);
            foreach(var surface in surfaces){
                string part=surface.name;
                bool head=part.StartsWith("Hair")||part.StartsWith("Brows")||part.StartsWith("Eye")
                    ||part.StartsWith("Face")||part.StartsWith("Head")||part.StartsWith("Neck");
                bool hand=surface==leftHand.handSkin||surface==rightHand.handSkin||part.StartsWith("Fingernails")
                    ||part.EndsWith("Fingernails");
                bool show=visible&&!head&&!part.StartsWith("FP_Abdomen");
                bool useProxy=head||hand;
                surface.forceRenderingOff=useProxy&&!show;
                surface.shadowCastingMode=useProxy?UnityEngine.Rendering.ShadowCastingMode.Off:
                    show?UnityEngine.Rendering.ShadowCastingMode.On:UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly;
            }
        }
        public void ShadowOnly(){foreach(var surface in surfaces)surface.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly;}
    }
}
