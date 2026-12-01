using UnityEngine;
namespace Foraging.Character {
    [DefaultExecutionOrder(-30)]
    public class HeroHandRig : MonoBehaviour {
        public Transform wrist,elbow,shoulder;
        public Transform[] joints=new Transform[15],sockets=new Transform[5];
        public SkinnedMeshRenderer handSkin,sleeveSkin,cuffSkin;
        public bool left;
        public bool immediatePose;
        public float[] curl=new float[5];
        Quaternion[] rest;
        float[] actual=new float[5];
        void Awake(){RememberRest();}
        public void RememberRest(){if(rest!=null)return;rest=new Quaternion[15];for(int i=0;i<15;i++)rest[i]=joints[i].localRotation;}
        public void Grip(int a,int b,float amount=1) {
            for(int f=0;f<5;f++)curl[f]=(f==a||f==b)?amount:.16f;
            if(a<0&&b<0)for(int f=0;f<5;f++)curl[f]=.10f;
        }
        public void PoseNow(float value){for(int i=0;i<5;i++){curl[i]=value;actual[i]=value;}Apply(1);}
        void LateUpdate(){Apply(immediatePose?1:1-Mathf.Exp(-15*Time.deltaTime));}
        public void Apply(float response) {
            RememberRest();
            for(int f=0;f<5;f++) {
                actual[f]=Mathf.Lerp(actual[f],curl[f],response);
                for(int j=0;j<3;j++) {
                    float angle=(f==0?new[]{35f,48f,38f}[j]:new[]{65f,85f,45f}[j])*actual[f];
                    joints[f*3+j].localRotation=rest[f*3+j]*Quaternion.Euler(-angle,0,f==0&&j==0?(left?-1:1)*actual[f]*12:0);
                }
            }
        }
        public void FullBodyMode(){if(sleeveSkin)sleeveSkin.gameObject.SetActive(false);if(cuffSkin)cuffSkin.gameObject.SetActive(false);}
    }
}
