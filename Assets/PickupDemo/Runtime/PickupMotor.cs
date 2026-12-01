using UnityEngine;

namespace Foraging.Pickup {
    [RequireComponent(typeof(CharacterController))]
    public sealed class PickupMotor : MonoBehaviour {
        public Camera view;
        public bool suspended, externalControl;
        CharacterController body;
        Vector3 velocity;
        float yaw,pitch,lookYaw,lookPitch,fall,bob;
        public float Speed=>new Vector2(velocity.x,velocity.z).magnitude;
        void Awake(){body=GetComponent<CharacterController>();}
        void Start(){SetCursor(true);}
        public void SetCursor(bool capture){Cursor.lockState=capture?CursorLockMode.Locked:CursorLockMode.None;Cursor.visible=!capture;Input.ResetInputAxes();}
        public void Suspend(bool value){suspended=value;velocity=Vector3.zero;fall=0;SetCursor(!value);}
        void Update(){
            if(externalControl||suspended)return;
            if(Cursor.lockState!=CursorLockMode.Locked)return;
            float dt=Mathf.Min(Time.deltaTime,.04f);
            lookYaw+=Input.GetAxisRaw("Mouse X")*1.6f;
            lookPitch=Mathf.Clamp(lookPitch-Input.GetAxisRaw("Mouse Y")*1.6f,-65,65);
            yaw=Mathf.LerpAngle(yaw,lookYaw,1-Mathf.Exp(-24*dt));pitch=Mathf.Lerp(pitch,lookPitch,1-Mathf.Exp(-24*dt));
            transform.rotation=Quaternion.Euler(0,yaw,0);
            // This project only configures mouse axes; match the main game's direct key input.
            float x=(Input.GetKey(KeyCode.D)||Input.GetKey(KeyCode.RightArrow)?1:0)-(Input.GetKey(KeyCode.A)||Input.GetKey(KeyCode.LeftArrow)?1:0);
            float z=(Input.GetKey(KeyCode.W)||Input.GetKey(KeyCode.UpArrow)?1:0)-(Input.GetKey(KeyCode.S)||Input.GetKey(KeyCode.DownArrow)?1:0);
            var input=new Vector2(x,z);
            Step(input,Input.GetKey(KeyCode.LeftShift)||Input.GetKey(KeyCode.RightShift),dt);
        }
        public void Step(Vector2 input,bool sprint,float dt){
            var target=transform.TransformDirection(new Vector3(input.x,0,input.y).normalized)*(sprint?4.3f:2.25f);
            velocity=Vector3.MoveTowards(velocity,target,(input.sqrMagnitude>.01f?12:17)*dt);
            fall=body.isGrounded?-2:Mathf.Max(-20,fall-18*dt);
            body.Move((velocity+Vector3.up*fall)*dt);
            bob+=Speed*dt*3.5f;
            float bounce=Mathf.Sin(bob)*.012f*Mathf.Clamp01(Speed);
            view.transform.localPosition=Vector3.Lerp(view.transform.localPosition,new Vector3(0,1.67f+bounce,0),1-Mathf.Exp(-18*dt));
            view.transform.localRotation=Quaternion.Euler(pitch,0,-input.x*Speed*.2f);
        }
        public void RestoreView(){view.transform.localPosition=new Vector3(0,1.67f,0);view.transform.localRotation=Quaternion.Euler(pitch,0,0);}
        void OnApplicationFocus(bool focus){if(!focus)SetCursor(false);}
        void OnDisable(){Cursor.lockState=CursorLockMode.None;Cursor.visible=true;}
    }
}
