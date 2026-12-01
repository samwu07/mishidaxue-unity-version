using UnityEngine;

namespace SunnyDorm {
    [RequireComponent(typeof(CharacterController))]
    public class DormWalk : MonoBehaviour {
        public Vector3 spawn = new Vector3(-.35f,1.63f,3.45f);
        public Vector3 target = new Vector3(0,1.55f,-1.5f);
        public Camera view;
        CharacterController controller;
        float yaw, pitch, fall;
        bool showHelp = true, lamps = true, day = true;
        public bool ExternalControl { get; set; }
        public bool HelpVisible { get=>showHelp; set=>showHelp=value; }
        public bool LampsOn => lamps;
        public bool DaylightOn => day;
        void Start() {
            controller = GetComponent<CharacterController>();
            if (!view) view = GetComponentInChildren<Camera>();
            ResetView();
            Application.targetFrameRate = 120;
        }
        public void ResetView() {
            controller.enabled = false; transform.position = spawn; controller.enabled = true;
            var angles = Quaternion.LookRotation(target-spawn).eulerAngles;
            yaw=angles.y; pitch=angles.x>180 ? angles.x-360 : angles.x; fall=0;
            ApplyView();
        }
        void ApplyView() {
            transform.rotation=Quaternion.Euler(0,yaw,0);
            view.transform.localRotation=Quaternion.Euler(pitch,0,0);
        }
        void Update() {
            if(ExternalControl)return;
            if (Input.GetMouseButton(1)) {
                yaw+=Input.GetAxisRaw("Mouse X")*2.0f;
                pitch=Mathf.Clamp(pitch-Input.GetAxisRaw("Mouse Y")*2.0f,-70,70);
            }
            ApplyView();
            float x=(Input.GetKey(KeyCode.D)?1:0)-(Input.GetKey(KeyCode.A)?1:0);
            float z=(Input.GetKey(KeyCode.W)?1:0)-(Input.GetKey(KeyCode.S)?1:0);
            MoveStep(new Vector2(x,z),Time.deltaTime,Input.GetKey(KeyCode.LeftShift)?2.7f:1.6f);
            if(Input.GetKeyDown(KeyCode.R))ResetView();
            if(Input.GetKeyDown(KeyCode.H))showHelp=!showHelp;
            if(Input.GetKeyDown(KeyCode.E)) ToggleLamps();
            if(Input.GetKeyDown(KeyCode.L)) ToggleDaylight();
            if(Input.GetKeyDown(KeyCode.F11))Screen.fullScreen=!Screen.fullScreen;
            if(Input.GetKeyDown(KeyCode.Escape))Application.Quit();
        }
        public void MoveStep(Vector2 input,float dt,float speed=1.6f) {
            Vector3 movement=(transform.right*input.x+transform.forward*input.y).normalized*speed;
            fall=controller.isGrounded?-1:Mathf.Max(-10,fall-12*dt);
            controller.Move((movement+Vector3.up*fall)*dt);
        }
        public void SetViewAngles(float y,float p) {yaw=y;pitch=Mathf.Clamp(p,-70,70);ApplyView();}
        public void ToggleLamps() {
            lamps=!lamps;
            foreach(var l in FindObjectsByType<Light>(FindObjectsSortMode.None))if(l.name=="DeskLamp")l.enabled=lamps;
        }
        public void ToggleDaylight() {
            day=!day;
            if(RenderSettings.sun)RenderSettings.sun.intensity=day?2.6f:.3f;
            RenderSettings.ambientIntensity=day?1:.4f;
        }
        void OnGUI() {
            if(!showHelp)return;
            GUI.color=new Color(1,1,1,.9f);
            GUI.Box(new Rect(18,18,370,54),"SUNNY DORM  /  Unity 6 URP\nWASD move | Right mouse look | Shift faster");
            GUI.Box(new Rect(18,Screen.height-46,430,28),"E lamps   L daylight   R reset   H hide help   Esc quit");
        }
    }
}
