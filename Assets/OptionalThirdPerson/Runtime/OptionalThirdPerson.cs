using UnityEngine;
using UnityEngine.Rendering;

namespace Foraging.OptionalView {
    // Removable camera tools for model and scene inspection.
    [DefaultExecutionOrder(-100)]
    public sealed class OptionalThirdPerson : MonoBehaviour {
        RushRuntime game;
        public bool Requested { get; private set; }
        public bool Applied { get; private set; }
        public float Distance { get; private set; } = 2.65f;
        public float ActualDistance { get; private set; }
        internal Vector3 OrbitTarget => game.player.position + Vector3.up;
        internal bool CanOrbit => game && isActiveAndEnabled && Requested && !game.Modal && !game.CharacterCaptureMode;
        internal bool FreeFlight { get; private set; }
        Vector3 freePosition;
        float freeYaw,freePitch;
        float orbitYaw;
        float orbitPitch;
        Vector3 fpPosition; Quaternion fpRotation;
        bool snapshot;
        SkinnedMeshRenderer[] surfaces;
        ShadowCastingMode[] shadows;
        bool[] active,forceRenderingOff;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install() {
#if UNITY_EDITOR || FORAGING_CAMERA_TEST
            if(!Debug.isDebugBuild)return;
            var game=FindFirstObjectByType<RushRuntime>();
            if(game && !game.GetComponent<OptionalThirdPerson>())game.gameObject.AddComponent<OptionalThirdPerson>();
#endif
        }
        void Start() {
            game=GetComponent<RushRuntime>();
            if(!game || !game.CharacterBody){enabled=false;return;}
            game.SetOrbitView(this);
            surfaces=game.CharacterBody.surfaces;
            shadows=new ShadowCastingMode[surfaces.Length];active=new bool[surfaces.Length];forceRenderingOff=new bool[surfaces.Length];
        }
        public void SetRequested(bool value) {
            if (Requested == value) return;
            Requested = value;
            if(!value)FreeFlight=false;
            if (value) {
                orbitYaw = game.player.eulerAngles.y;
                orbitPitch = 10f;
            }
        }
        public void SetDistance(float value){Distance=Mathf.Clamp(value,1.4f,4.2f);}

        internal void RotateOrbit(float yawDelta, float pitchDelta) {
            orbitYaw = Mathf.Repeat(orbitYaw + yawDelta, 360f);
            orbitPitch = Mathf.Clamp(orbitPitch + pitchDelta, -20f, 72f);
        }

        internal void ApplyMovement(ref Vector2 input, ref float playerYaw) {
            if (input.sqrMagnitude > .01f) {
                playerYaw = orbitYaw + Mathf.Atan2(input.x, input.y) * Mathf.Rad2Deg;
                input = Vector2.up;
            }
        }

        void Update(){
            Restore();
            if(!game||game.externalControl||game.Modal||game.CharacterCaptureMode)return;
            if(Input.GetKeyDown(KeyCode.V)){
                if(Requested){
                    SetRequested(false);
                    game.Toast("已返回第一人称");
                }else{
                    SetRequested(true);
                    FreeFlight=true;
                    ReframePlayer();
                    game.Toast("测试镜头 · 鼠标转向 · IJKL 移动 · U/O 升降 · Home 回到角色身后 · V 退出");
                }
            }
            if(!CanOrbit||!FreeFlight)return;
            game.ThirdPersonViewActive=true;
            if(Input.GetKeyDown(KeyCode.Home))ReframePlayer();
            if(Cursor.lockState!=CursorLockMode.Locked)return;
            freeYaw=Mathf.Repeat(freeYaw+Input.GetAxisRaw("Mouse X")*1.35f,360f);
            freePitch=Mathf.Clamp(freePitch-Input.GetAxisRaw("Mouse Y")*1.35f,-89f,89f);
            var rotation=Quaternion.Euler(freePitch,freeYaw,0);
            var motion=rotation*(Vector3.right*Axis(KeyCode.L,KeyCode.J)+Vector3.forward*Axis(KeyCode.I,KeyCode.K))
                +Vector3.up*Axis(KeyCode.U,KeyCode.O);
            float speed=Input.GetKey(KeyCode.RightShift)?12f:4f;
            freePosition+=Vector3.ClampMagnitude(motion,1f)*speed*Time.unscaledDeltaTime;
        }

        static float Axis(KeyCode positive,KeyCode negative){
            return (Input.GetKey(positive)?1f:0f)-(Input.GetKey(negative)?1f:0f);
        }

        void ReframePlayer(){
            freeYaw=game.player.eulerAngles.y;
            freePitch=12f;
            var rotation=Quaternion.Euler(freePitch,freeYaw,0);
            freePosition=OrbitTarget+rotation*Vector3.back*Distance;
        }
        // Called after gameplay Update, while keeping the original hand IK and locomotion intact.
        void LateUpdate() {
            if(!game || surfaces==null)return;
            if(!CanOrbit){game.ThirdPersonViewActive=false;return;}
            game.ThirdPersonViewActive=true;
            foreach(var hand in game.CharacterHands)if(hand)hand.gameObject.SetActive(false);
            game.CharacterBody.UseSimpleShadows(false);
            fpPosition=game.view.transform.localPosition;fpRotation=game.view.transform.localRotation;
            for(int i=0;i<surfaces.Length;i++){
                shadows[i]=surfaces[i].shadowCastingMode;active[i]=surfaces[i].gameObject.activeSelf;
                forceRenderingOff[i]=surfaces[i].forceRenderingOff;
                surfaces[i].forceRenderingOff=false;
                if(surfaces[i].name.StartsWith("FP_Abdomen"))surfaces[i].gameObject.SetActive(false);
                else surfaces[i].shadowCastingMode=ShadowCastingMode.On;
            }
            snapshot=true;
            if(FreeFlight){
                game.view.transform.SetPositionAndRotation(freePosition,Quaternion.Euler(freePitch,freeYaw,0));
                ActualDistance=Vector3.Distance(freePosition,OrbitTarget);
                Applied=true;
                return;
            }
            var pivot=OrbitTarget;
            var rotation=Quaternion.Euler(orbitPitch,orbitYaw,0);
            var direction=rotation*Vector3.back;
            float safe=Distance;
            // Ignore triggers and the player's own colliders; preserve all original collisions.
            foreach(var hit in Physics.SphereCastAll(pivot,.18f,direction,Distance,~0,QueryTriggerInteraction.Ignore)){
                if(hit.collider.transform.IsChildOf(game.player))continue;
                safe=Mathf.Min(safe,Mathf.Max(.05f,hit.distance-.08f));
            }
            game.view.transform.position=pivot+direction*safe;
            game.view.transform.rotation=rotation;
            ActualDistance=safe;Applied=true;
        }
        void Restore() {
            if(game)game.ThirdPersonViewActive=false;
            if(!snapshot)return;
            if(game&&game.CharacterBody)game.CharacterBody.UseSimpleShadows(true);
            if(game && game.view){game.view.transform.localPosition=fpPosition;game.view.transform.localRotation=fpRotation;}
            for(int i=0;i<surfaces.Length;i++)if(surfaces[i]){surfaces[i].shadowCastingMode=shadows[i];surfaces[i].forceRenderingOff=forceRenderingOff[i];surfaces[i].gameObject.SetActive(active[i]);}
            snapshot=false;Applied=false;
        }
        void OnDisable(){Restore();}
        void OnDestroy(){Restore();}
    }
}
