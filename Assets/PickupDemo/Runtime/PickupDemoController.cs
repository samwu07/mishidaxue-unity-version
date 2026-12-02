using UnityEngine;
using UnityEngine.SceneManagement;

namespace Foraging.Pickup {
    public sealed class PickupDemoController : MonoBehaviour {
        public Font font;
        public PickupMotor motor;
        public Transform rack;
        public bool inspecting {get;private set;}
        public PickupBagView selected {get;private set;}
        PickupBagView hovered;
        bool leaving,debug;
        GUIStyle panel,label,title,small,button;
        Texture2D rounded;
        public float RackDistance=>Vector2.Distance(new Vector2(motor.transform.position.x,motor.transform.position.z),new Vector2(rack.position.x,rack.position.z));
        void Update(){
            if(leaving)return;
            if(Input.GetKeyDown(KeyCode.F3))debug=!debug;
            if(Input.GetKeyDown(KeyCode.F11))Screen.fullScreen=!Screen.fullScreen;
            if(Input.GetKeyDown(KeyCode.Escape)){if(inspecting)SetInspection(false);else motor.SetCursor(false);return;}
            if(Input.GetKeyDown(KeyCode.E)){if(inspecting)SetInspection(false);else if(RackDistance<2.65f)SetInspection(true);}
            if(inspecting){
                if(!motor.externalControl){
                    float horizontal=LookAxis(KeyCode.D,KeyCode.RightArrow,KeyCode.A,KeyCode.LeftArrow);
                    float vertical=LookAxis(KeyCode.S,KeyCode.DownArrow,KeyCode.W,KeyCode.UpArrow);
                    if(horizontal!=0||vertical!=0)motor.Look(horizontal*35f*Time.deltaTime,vertical*25f*Time.deltaTime);
                }
                var point=new Vector2(Input.mousePosition.x/Screen.width*1600,900-Input.mousePosition.y/Screen.height*900);
                bool overUI=point.y<126||point.y>734||point.x>1200;
                PickupBagView hitBag=null;
                if(!overUI&&Physics.Raycast(motor.view.ScreenPointToRay(Input.mousePosition),out var hit,6))hitBag=hit.collider.GetComponentInParent<PickupBagView>();
                hovered=hitBag;
                if(Input.GetMouseButtonDown(0)&&hovered)Select(motor.view.ScreenPointToRay(Input.mousePosition));
                foreach(var bag in rack.GetComponentsInChildren<PickupBagView>())bag.ShowHighlight(bag==hovered||bag==selected);
            }else if(Input.GetMouseButtonDown(0)&&Cursor.lockState!=CursorLockMode.Locked){
                var point=new Vector2(Input.mousePosition.x/Screen.width*1600,900-Input.mousePosition.y/Screen.height*900);
                if(point.y>130)motor.SetCursor(true);
            }
        }
        static float LookAxis(KeyCode positive,KeyCode positiveArrow,KeyCode negative,KeyCode negativeArrow){
            return (Input.GetKey(positive)||Input.GetKey(positiveArrow)?1:0)
                -(Input.GetKey(negative)||Input.GetKey(negativeArrow)?1:0);
        }
        public bool Select(Ray ray){
            if(!inspecting||!Physics.Raycast(ray,out var hit,6))return false;
            var bag=hit.collider.GetComponentInParent<PickupBagView>();if(!bag)return false;selected=bag;return true;
        }
        public bool SetInspection(bool open){
            if(open&&RackDistance>=2.65f)return false;
            inspecting=open;motor.Suspend(open);hovered=null;
            if(!open){selected=null;foreach(var bag in rack.GetComponentsInChildren<PickupBagView>())bag.ShowHighlight(false);}
            return true;
        }
        public void ReturnToMenu(){if(leaving)return;leaving=true;motor.Suspend(true);Input.ResetInputAxes();SceneManager.LoadScene(PickupDemoNavigation.MenuScene,LoadSceneMode.Single);}
        void Styles(){
            if(label!=null)return;
            label=new GUIStyle(GUI.skin.label){font=font,fontSize=20,wordWrap=true,normal={textColor=Art.C("#3d5052")}};
            small=new GUIStyle(label){fontSize=17};title=new GUIStyle(label){fontSize=28,fontStyle=FontStyle.Bold};
            rounded=new Texture2D(32,32,TextureFormat.RGBA32,false);rounded.wrapMode=TextureWrapMode.Clamp;
            for(int y=0;y<32;y++)for(int x=0;x<32;x++){float dx=Mathf.Max(9-x,0,x-22),dy=Mathf.Max(9-y,0,y-22);rounded.SetPixel(x,y,new Color(1,1,1,Mathf.Clamp01(9.5f-Mathf.Sqrt(dx*dx+dy*dy))));}rounded.Apply();
            panel=new GUIStyle{normal={background=rounded},border=new RectOffset(9,9,9,9)};
            button=new GUIStyle(panel){font=font,fontSize=19,alignment=TextAnchor.MiddleCenter,normal={background=rounded,textColor=Art.C("#3d5052")},hover={background=rounded,textColor=Art.C("#293e39")},active={background=rounded,textColor=Color.white}};
        }
        void Paper(Rect r){var old=GUI.color;GUI.color=new Color(.98f,.96f,.9f,.96f);GUI.Box(r,"",panel);GUI.color=old;}
        bool Button(Rect r,string text){var previous=GUI.backgroundColor;GUI.backgroundColor=Art.C("#c0d4bd");bool clicked=GUI.Button(r,text,button);GUI.backgroundColor=previous;return clicked;}
        void OnGUI(){
            if(leaving)return;Styles();GUI.matrix=Matrix4x4.Scale(new Vector3(Screen.width/1600f,Screen.height/900f,1));
            Paper(new Rect(28,26,1544,98));GUI.Label(new Rect(51,41,800,43),"独立取餐 Demo  /  梅园生活驿站",title);
            GUI.Label(new Rect(52,86,1030,30),"阶段一 · 场景与基础控制    |    手持外卖 0 / 2    |    无订单、倒计时与结算",small);
            if(Button(new Rect(1372,48,174,49),"返回主菜单"))ReturnToMenu();
            Paper(new Rect(28,757,1544,116));
            if(inspecting){
                GUI.Label(new Rect(52,773,1040,36),"A 架 · WASD / 方向键转头，点击架上的外卖袋查看信息",label);
                GUI.Label(new Rect(52,824,1040,30),"E / Esc 退出观察    ·    本阶段尚未开放挂载与拿取",small);
                if(Button(new Rect(1290,791,255,51),"退出货架观察"))SetInspection(false);
                Paper(new Rect(1220,156,352,342));
                GUI.Label(new Rect(1244,179,302,45),selected?selected.code:"观察实际外卖模型",title);
                GUI.Label(new Rect(1244,242,302,126),selected?selected.description:"点击袋体进行选择。\n每袋有两个独立立体提手，分别连接袋口两侧。",label);
                GUI.Label(new Rect(1244,393,302,85),"下一阶段：双手预览、独立提手选择与五指挂载。",small);
            }else{
                GUI.Label(new Rect(52,777,1400,35),$"WASD 移动    鼠标环顾    Shift 冲刺    Esc 释放鼠标    F3 调试    ·    距货架 {RackDistance:F1} m",label);
                GUI.Label(new Rect(52,826,1400,32),RackDistance<2.65f?"E  进入 A 架观察；可直接点击真实袋体":"沿地面导向线靠近货架，按 E 进入观察",small);
                GUI.Label(new Rect(788,435,30,35),"·",title);
                if(Cursor.lockState!=CursorLockMode.Locked){Paper(new Rect(545,626,510,58));GUI.Label(new Rect(568,640,470,35),"鼠标已释放 · 点击场景继续第一人称环顾",small);}
            }
            if(debug){Paper(new Rect(28,153,480,193));GUI.Label(new Rect(48,173,440,165),$"调试 / 阶段一\n输入：{(inspecting?"货架观察":"第一人称")}\n速度 {motor.Speed:F2} m/s  ·  距架 {RackDistance:F2} m\n场景袋体 {rack.GetComponentsInChildren<PickupBagView>().Length}  ·  动态持物 0\nCharacterController + 静态袋体/货架碰撞",small);}
        }
        void OnDestroy(){Cursor.lockState=CursorLockMode.None;Cursor.visible=true;if(rounded)Destroy(rounded);}
    }
}
