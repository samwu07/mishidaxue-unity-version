using UnityEngine;
namespace Foraging.Character {
    public class HeroBodyRig : MonoBehaviour {
        public Animator animator;
        public HeroHandRig leftHand,rightHand;
        public SkinnedMeshRenderer[] surfaces;
        string state;
        float stopUntil;
        public void Motion(float speed,bool grounded,float turn,bool stop=false) {
            if(stop)stopUntil=Time.time+.25f;
            if(Time.time<stopUntil&&speed<.3f)stop=true;
            string next=!grounded?"Jump":stop?"Stop":speed>8?"Run":speed>.15f?"Walk":Mathf.Abs(turn)>25?"Turn":"Idle";
            Play(next);
        }
        public void Play(string next){if(state==next)return;state=next;if(animator)animator.CrossFadeInFixedTime(next,.14f);}
        public void ShadowOnly(){foreach(var surface in surfaces)surface.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly;}
    }
}
