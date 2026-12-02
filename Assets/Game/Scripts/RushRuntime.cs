using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace Foraging {
    public partial class RushRuntime : MonoBehaviour {
        public Font font;
        public Transform player;
        public Camera view;
        public CharacterController controller;
        public RushModel model;
        public string phase="menu";
        public int selectedDifficulty=1;
        public bool externalControl,help,phone,advert,classroom;
        public bool ThirdPersonViewActive { get; set; }
        public string verificationSavePath;
        public int phoneApp=-1,phoneOrder=-1;
        public int currentRack=-1,selectedHand=-1,selectedHandle,draftA=-1,draftB=-1;
        public Bag draft;
        public bool confirmRackExit;
        public string notice="欢迎来到梅园。先选择难度，再开始一班午高峰。";
        public float noticeUntil;
        public Transform[] racks=new Transform[3];
        readonly Dictionary<int,Transform> rackBags=new Dictionary<int,Transform>();
        readonly Dictionary<int,LineRenderer[]> rackStraps=new Dictionary<int,LineRenderer[]>();
        Transform bagRoot;
        const float MaxDownwardPitch=65f;
        float yaw=180,pitch=4,vertical,openingTime,adTime;
        Vector3 velocity;
        Vector3 eyePosition;
        bool syncRequired,adChecked;
        AudioSource sound;
        readonly Dictionary<int,AudioClip> tones=new Dictionary<int,AudioClip>();
        public bool IsRack=>currentRack>=0;
        public bool Modal=>phone||IsRack||help||advert||classroom||phase!="playing";
        public bool TimerPaused=>help||advert||classroom;
        void Awake() {
            Art.Font=font;
            Progress progress;
            try{progress=JsonUtility.FromJson<Progress>(PlayerPrefs.GetString("foraging_unity_v1","{}"))??new Progress();}catch{progress=new Progress();}
            model=new RushModel(progress);model.Changed+=()=>syncRequired=true;
            model.OrderCreated+=()=>{Toast("好友发来了新的催单，按 Tab 查看群聊");Tone(720);};
            model.Delivery+=()=>Tone(940);
            foreach(var marker in FindObjectsByType<RackMarker>(FindObjectsSortMode.None))racks[marker.index]=marker.transform;
            bagRoot=new GameObject("Live takeout bags").transform;sound=gameObject.AddComponent<AudioSource>();
            BuildHands();BuildRain();Cursor.lockState=CursorLockMode.None;Cursor.visible=true;
        }
        static readonly Vector3 ShiftStart = new Vector3(0,.08f,5.2f);
        void Start(){ResetShiftView();}
        void ResetShiftView(){
            Teleport(ShiftStart);
            yaw=180;pitch=4;
            RestoreCamera();
        }
        public void StartShift(bool advance=false,bool skipOpening=false) {
            foreach(var a in actors.ToArray())RemoveActor(a);actors.Clear();ResetCarry();
            foreach(var t in rackBags.Values)if(t)Destroy(t.gameObject);rackBags.Clear();rackStraps.Clear();
            model.Start(selectedDifficulty,advance);viewedOrders.Clear();syncRequired=true;phone=help=advert=classroom=false;currentRack=-1;draft=null;selectedHand=-1;
            catTimer=3;actorTimer=5;openingTime=0;phase=skipOpening?"playing":"opening";
            ResetShiftView();
            if(skipOpening)StartPlaying();else {Unlock();Toast("跨寝好友群：哥，救一下！午饭还在楼下！");Tone(680);}
        }
        public void StartPlaying() {phase="playing";if(!externalControl)Lock();Toast("按 Tab 打开手机查看订单。");}
        public void Teleport(Vector3 pos){controller.enabled=false;player.position=pos;controller.enabled=true;velocity=Vector3.zero;vertical=0;}
        void RestoreCamera(){
            player.rotation=Quaternion.Euler(0,yaw,0);
            view.transform.localPosition=eyePosition;
            view.transform.localRotation=Quaternion.Euler(pitch,0,0);
        }
        void ApplyLook(float horizontal,float verticalLook){
            Look(yaw+horizontal,pitch+verticalLook);
        }
        public void Toast(string text){notice=text;noticeUntil=Time.unscaledTime+4;}
        public void Tone(int hz) {
            if(!sound)return;
            if(!tones.TryGetValue(hz,out var clip)) {clip=AudioClip.Create("Soft UI tone",4410,1,44100,false);var samples=new float[4410];for(int i=0;i<samples.Length;i++)samples[i]=Mathf.Sin(i*hz*2*Mathf.PI/44100)*.055f*Mathf.Sin(i*Mathf.PI/samples.Length);clip.SetData(samples,0);tones[hz]=clip;}
            sound.PlayOneShot(clip);
        }
        void Update() {
            float dt=Mathf.Min(Time.deltaTime,.05f);
            if(phase=="opening") {
                openingTime+=dt;
                if(openingTime>=13f||(!externalControl&&(Input.GetKeyDown(KeyCode.Space)||Input.GetKeyDown(KeyCode.Escape))))StartPlaying();
            } else if(phase=="playing") {
                if(draft!=null&&draft.status!="held"&&draft.status!="rack"){draft=null;draftA=draftB=-1;Toast("这袋被拿走了，先退出货架追回外卖。");}
                if(!TimerPaused){model.Tick(dt);UpdateActors(dt);}
                if(model.settled){phase="settled";phone=false;currentRack=-1;draft=null;Unlock();Save();}
                bool wasModal=Modal;
                if(!externalControl&&phase=="playing")InputStep();
                if(!Modal&&!wasModal&&!externalControl)Move(dt);
                if(IsRack)RackLook(dt);
                if(!IsRack&&Vector2.Distance(new Vector2(player.position.x,player.position.z),new Vector2(0,7.4f))<2.35f&&model.held.Count>0) {
                    int correct=model.Deliver();Toast(correct>0?$"送达 {correct} 单！+跑腿费，时间延长，连击 ×{model.combo}":"拿错袋了，风评 -1。请仔细核对尾号与贴纸。");
                }
            }
            if(advert){adTime-=dt;if(adTime<=0)advert=false;}
            UpdateRain(dt);UpdateHandVisibility();
            if(syncRequired){SyncBags();syncRequired=false;}
            if(!externalControl&&Input.GetKeyDown(KeyCode.F11))Screen.fullScreen=!Screen.fullScreen;
        }
        void InputStep() {
            if(Input.GetKeyDown(KeyCode.Escape)) {
                if(advert){advert=false;return;}if(classroom){classroom=false;return;}if(help){CloseHelp();return;}
                if(IsRack){RequestRackExit();return;}
                if(phone){if(phoneApp==PhoneHome)SetPhone(false);else EnterApp(PhoneHome);return;}
                Unlock();return;
            }
            if(advert||classroom){if(advert&&(Input.GetKeyDown(KeyCode.W)||Input.GetKeyDown(KeyCode.A)||Input.GetKeyDown(KeyCode.S)||Input.GetKeyDown(KeyCode.D))){advert=false;classroom=true;}return;}
            if(help)return;
            if(Input.GetKeyDown(KeyCode.Tab)){if(IsRack)Toast("先退出货架，再打开手机。");else SetPhone(!phone);return;}
            if(Input.GetKeyDown(KeyCode.H)&&!phone&&!IsRack){if(Cursor.lockState==CursorLockMode.Locked)Unlock();else Lock();}
            if(IsRack){if(Input.GetKeyDown(KeyCode.E))RequestRackExit();return;}
            if(phone)return;
            if(Input.GetKeyDown(KeyCode.Q)&&model.held.Count>0){var last=model.held.Last();model.Return(last,NearestRack());Toast("已把最近拿起的一袋放回货架。");}
            if(Input.GetKeyDown(KeyCode.E)){int nearest=NearestRack();if(Vector3.Distance(player.position,racks[nearest].position)<4.2f)OpenRack(nearest);else BustFocused();}
            if(Input.GetMouseButtonDown(0)) {if(Cursor.lockState==CursorLockMode.Locked)BustFocused();else {
                var uiPoint=new Vector2(Input.mousePosition.x,Screen.height-Input.mousePosition.y)/HudScale;
                if(!PhoneLauncher.Contains(uiPoint))Lock();
            }}
        }
        // An optional view can take over mouse look and translate movement into its camera frame.
        partial void CustomizeGameplayMovement(ref Vector2 input, ref bool handlesLook);
        void Move(float dt) {
            float x=(Input.GetKey(KeyCode.D)||Input.GetKey(KeyCode.RightArrow)?1:0)-(Input.GetKey(KeyCode.A)||Input.GetKey(KeyCode.LeftArrow)?1:0);
            float z=(Input.GetKey(KeyCode.W)||Input.GetKey(KeyCode.UpArrow)?1:0)-(Input.GetKey(KeyCode.S)||Input.GetKey(KeyCode.DownArrow)?1:0);
            var input=new Vector2(x,z);
            bool handlesLook=false;
            CustomizeGameplayMovement(ref input,ref handlesLook);
            if(!handlesLook&&Cursor.lockState==CursorLockMode.Locked)
                ApplyLook(Input.GetAxisRaw("Mouse X")*1.35f,-Input.GetAxisRaw("Mouse Y")*1.35f);
            MovePlayer(input,Input.GetKey(KeyCode.LeftShift),Input.GetKeyDown(KeyCode.Space),dt);
        }
        public void MovePlayer(Vector2 input,bool sprint,bool jump,float dt) {
            player.rotation=Quaternion.Euler(0,yaw,0);
            float speed=model.MoveSpeed(dt,input.sqrMagnitude>.01f,sprint);
            var target=(player.right*input.x+player.forward*input.y).normalized*speed;
            velocity=Vector3.MoveTowards(velocity,target,(input.sqrMagnitude>.01f?42:30)*dt);
            if(controller.isGrounded){vertical=-2;if(jump)vertical=7.6f;}else vertical-=22*dt;
            controller.Move((velocity+Vector3.up*vertical)*dt);
            var pos=player.position;pos.x=Mathf.Clamp(pos.x,-12.5f,12.5f);pos.z=Mathf.Clamp(pos.z,-8.5f,9.2f);player.position=pos;
            RestoreCamera();
        }
        public void Look(float y,float p){
            yaw=Mathf.Repeat(y,360f);
            pitch=Mathf.Clamp(p,-75f,MaxDownwardPitch);
            RestoreCamera();
        }
        public int NearestRack(){int best=0;float distance=float.MaxValue;for(int i=0;i<3;i++){float d=Vector3.Distance(player.position,racks[i].position);if(d<distance){distance=d;best=i;}}return best;}
        public Vector3 SlotPosition(Bag bag)=>racks[bag.rack].TransformPoint(SlotLocal(bag.slot));
        public static Vector3 SlotLocal(int slot)=>new Vector3(slot<3?(slot-1)*1.1f:(slot-3.5f)*1.5f,slot<3?1.22f:2.05f,0);
        void SyncBags() {
            foreach(var b in model.bags) {
                bool onRack=b.status=="rack";
                if(!rackBags.TryGetValue(b.id,out var visual)&&onRack) {
                    visual=Art.BagModel(b,bagRoot);rackBags[b.id]=visual;
                    var hit=visual.gameObject.AddComponent<BoxCollider>();hit.size=new Vector3(.43f,.43f,.24f);hit.isTrigger=true;visual.gameObject.AddComponent<BagMarker>().id=b.id;
                    var lines=new[]{Art.Line("Handle A",Art.C("#e9d5ae"),.012f,visual),Art.Line("Handle B",Art.C("#e9d5ae"),.012f,visual)};rackStraps[b.id]=lines;
                }
                if(visual) {
                    visual.gameObject.SetActive(onRack);if(onRack){visual.position=SlotPosition(b);visual.rotation=racks[b.rack].rotation*Quaternion.Euler(0,180,0);
                        var lines=rackStraps[b.id];for(int h=0;h<2;h++){for(int j=0;j<9;j++){float a=j*Mathf.PI/8;lines[h].SetPosition(j,visual.TransformPoint(new Vector3(Mathf.Cos(a)*.13f,.23f+Mathf.Sin(a)*.14f,h==0?-.08f:.08f)));}}}
                }
            }
            SyncCarry();
        }
        public void SetPhone(bool open) {
            if(open&&(phase!="playing"||IsRack||help||advert||classroom))return;
            phone=open;
            ResetPhonePage(PhoneHome);
            if(open){adChecked=false;velocity=Vector3.zero;Unlock();}
            else if(!externalControl&&phase=="playing"&&!Modal&&Application.isFocused)Lock();
        }
        public void EnterApp(int app) {
            ResetPhonePage(app);
            if((app==PhoneYellow||app==PhoneBlue)&&!adChecked){adChecked=true;if(model.difficulty>0&&model.Chance()<.35f){advert=true;adTime=4;}}
        }
        void CloseHelp(){help=false;if(!Modal&&!externalControl&&Application.isFocused)Lock();}
        public void OpenRack(int index) {
            if(index<0||index>2||phase!="playing")return;phone=false;currentRack=index;selectedHand=-1;draft=null;draftA=draftB=-1;selectedHandle=0;confirmRackExit=false;velocity=Vector3.zero;Unlock();Toast("先选左手或右手，再选袋，分别把两个提手挂到手指根部。");
        }
        public void ChooseHand(int hand) {
            if(hand<0||hand>1)return;
            if(draft!=null&&(draftA>=0||draftB>=0)&&(draftA<0||draftB<0)&&selectedHand!=hand){Toast("先挂完当前袋子，或取消挂载再换手。");return;}
            if(selectedHand==hand)return;selectedHand=hand;if(draft!=null){draftA=draftB=-1;selectedHandle=0;}
        }
        public bool ChooseBag(Bag bag) {
            if(bag!=null&&bag.status=="held"&&selectedHand<0)selectedHand=bag.hand;
            if(bag==null||selectedHand<0){Toast("先选择一只手。");return false;}
            if(draft!=null&&(draftA<0||draftB<0)){Toast("先完成当前挂载，或取消。");return false;}
            if(bag.status!="held"&&(bag.status!="rack"||bag.rack!=currentRack))return false;
            if(bag.status!="held"&&model.held.Count>=2){Toast("最多持有两袋，请先交餐或放回。");return false;}
            draft=bag;selectedHandle=0;if(bag.status=="held"){selectedHand=bag.hand;draftA=bag.fingerA;draftB=bag.fingerB;}else draftA=draftB=-1;return true;
        }
        public bool AttachFinger(int finger) {
            if(draft==null||confirmRackExit)return false;
            int other=selectedHandle==0?draftB:draftA;
            if(!RushModel.CanAttach(other,finger)){Toast("两个提手要在同一根手指，或相距不超过两指。");return false;}
            if(selectedHandle==0)draftA=finger;else draftB=finger;
            if(draftA<0||draftB<0){selectedHandle=draftA<0?0:1;Toast("还剩一个提手，挂齐后才算拿到。");}
            else {
                if(draft.status=="held"){draft.hand=selectedHand;draft.fingerA=draftA;draft.fingerB=draftB;ResetBody(draft.id);syncRequired=true;}
                else if(!model.Pickup(draft,selectedHand,draftA,draftB))return false;
                Toast("双提手已挂好，可以继续拿取或退出货架。");Tone(590);
            }
            return true;
        }
        public void RequestRackExit(){if(draft!=null&&(draftA<0||draftB<0)){confirmRackExit=true;return;}CloseRack();}
        public void CloseRack(){currentRack=-1;draft=null;selectedHand=-1;confirmRackExit=false;RestoreCamera();if(!externalControl)Lock();}
        float LookAxis(KeyCode positive,KeyCode positiveArrow,KeyCode negative,KeyCode negativeArrow){
            return (Input.GetKey(positive)||Input.GetKey(positiveArrow)?1:0)
                -(Input.GetKey(negative)||Input.GetKey(negativeArrow)?1:0);
        }
        void RackLook(float dt){
            if(externalControl||confirmRackExit)return;
            float horizontal=LookAxis(KeyCode.D,KeyCode.RightArrow,KeyCode.A,KeyCode.LeftArrow);
            float verticalLook=LookAxis(KeyCode.S,KeyCode.DownArrow,KeyCode.W,KeyCode.UpArrow);
            if(horizontal!=0||verticalLook!=0)ApplyLook(horizontal*35f*dt,verticalLook*25f*dt);
        }
        public void Save(){string json=JsonUtility.ToJson(model.save);if(!string.IsNullOrEmpty(verificationSavePath)){File.WriteAllText(verificationSavePath,json);return;}PlayerPrefs.SetString("foraging_unity_v1",json);PlayerPrefs.Save();}
        void Lock(){Cursor.lockState=CursorLockMode.Locked;Cursor.visible=false;}
        void Unlock(){Cursor.lockState=CursorLockMode.None;Cursor.visible=true;}
        void OnApplicationFocus(bool focus){if(!focus)Unlock();}
        void OnDestroy(){Cursor.lockState=CursorLockMode.None;Cursor.visible=true;if(rounded)Destroy(rounded);foreach(var clip in tones.Values)if(clip)Destroy(clip);ReleaseHudIcons();}
    }
}
