using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Foraging {
    public partial class RushRuntime {
        class Actor {
            public int id;public string kind,state="approach";
            public Transform root,head,leftLeg,rightLeg,loot;
            public Bag target;public float wait,phase;
            public Vector3 destination;
        }
        readonly List<Actor> actors=new List<Actor>();
        int actorSequence;float actorTimer,catTimer;
        LineRenderer[] rainLines;Vector3[] rainPositions;
        public int ActiveActorCount=>actors.Count;
        public int[] SuspiciousIds=>actors.Where(a=>(a.kind=="thief"||a.kind=="cat")&&a.state!="flee"&&a.state!="leave").Select(a=>a.id).ToArray();
        public int TheftEvents {get;private set;}
        void BuildRain() {
            rainLines=new LineRenderer[140];rainPositions=new Vector3[140];
            var root=new GameObject("Stylized courtyard rain").transform;
            for(int i=0;i<rainLines.Length;i++) {
                var line=Art.Line("Rain streak",Art.C("#b3c8d6"),.012f,root);line.positionCount=2;line.enabled=false;line.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
                rainLines[i]=line;rainPositions[i]=new Vector3(Random.Range(-13f,13f),Random.Range(.2f,11f),Random.Range(-9f,10f));
            }
        }
        void UpdateRain(float dt) {
            bool rain=phase=="playing"&&model.rain;
            for(int i=0;i<rainLines.Length;i++) {
                rainLines[i].enabled=rain;if(!rain)continue;
                var pos=rainPositions[i];pos+=new Vector3(.55f,-10.5f,0)*dt;if(pos.y<.1f){pos.y=11;pos.x=Random.Range(-13f,13f);pos.z=Random.Range(-9f,9f);}rainPositions[i]=pos;
                rainLines[i].SetPosition(0,pos);rainLines[i].SetPosition(1,pos+new Vector3(-.03f,.34f,0));
            }
            if(RenderSettings.sun)RenderSettings.sun.intensity=Mathf.Lerp(RenderSettings.sun.intensity,rain?1.0f:1.65f,dt*2);
        }
        public int SpawnActorForVerification(bool thief,bool cat=false) {
            var target=model.bags.FirstOrDefault(b=>b.status=="rack"&&b.orderId>=0);
            var a=CreateActor(cat?"cat":thief?"thief":"student",target,new Vector3(1,0,3));actors.Add(a);return a.id;
        }
        Actor CreateActor(string kind,Bag target,Vector3 pos) {
            var a=new Actor{id=actorSequence++,kind=kind,target=target,phase=Random.value*6};a.root=new GameObject(kind+" "+a.id).transform;a.root.position=pos;
            var marker=a.root.gameObject.AddComponent<ActorMarker>();marker.id=a.id;
            if(kind=="cat"||kind=="guard") {
                Art.Ball("Orange cat body",new Vector3(0,.32f,0),new Vector3(.4f,.43f,.72f),"#cfa474",a.root);
                a.head=Art.Ball("Cat head",new Vector3(0,.58f,.34f),new Vector3(.42f,.36f,.36f),"#dbb385",a.root).transform;
                Art.Ball("Cream muzzle",new Vector3(0,.51f,.49f),new Vector3(.23f,.15f,.11f),"#f4e8ce",a.root);
                for(int side=-1;side<=1;side+=2) {
                    Art.Part("Cat ear",new Vector3(side*.14f,.79f,.3f),new Vector3(.14f,.18f,.1f),"#cfa474",a.root,"box",bevel:.04f).transform.localEulerAngles=new Vector3(0,0,-side*18);
                    Art.Ball("Cat eye",new Vector3(side*.1f,.61f,.505f),new Vector3(.045f,.056f,.025f),"#5a6656",a.root);
                    for(int end=-1;end<=1;end+=2)Art.Cylinder("Cat paw",new Vector3(side*.13f,.13f,end*.24f),new Vector3(.12f,.26f,.12f),"#d8af81",a.root);
                }
                Art.Ball("Nose",new Vector3(0,.54f,.551f),new Vector3(.045f,.028f,.021f),"#ad7d79",a.root);
                for(int i=0;i<7;i++)Art.Ball("Curled tail",new Vector3(.12f+Mathf.Sin(i*.35f)*.23f,.32f+i*.065f,-.36f-i*.055f),new Vector3(.11f,.13f,.13f),"#cfa474",a.root);
                if(kind=="guard")Art.Box("Green guard bandana",new Vector3(0,.45f,.25f),new Vector3(.44f,.12f,.12f),"#91b8a0",a.root);
            }else {
                bool thief=kind=="thief";string cloth=thief?"#6b7180":new[]{"#b1c7d5","#c6b6ce","#b9c5a6"}[a.id%3];
                var torso=Art.Part("Student jacket",new Vector3(0,1.08f,0),new Vector3(.45f,.62f,.26f),cloth,a.root,bevel:.07f);if(thief)torso.transform.localEulerAngles=new Vector3(10,0,0);
                Art.Cylinder("Neck",new Vector3(0,1.45f,0),new Vector3(.15f,.17f,.15f),"#e7c5ac",a.root);
                a.head=Art.Ball("Anime student head",new Vector3(0,1.64f,.01f),new Vector3(.32f,.36f,.29f),"#e7c5ac",a.root).transform;
                Art.Ball("Hair",new Vector3(0,1.76f,-.035f),new Vector3(.34f,.2f,.29f),"#5f5959",a.root);
                for(int side=-1;side<=1;side+=2) {
                    Art.Ball("Eye",new Vector3(side*.071f,1.67f,.151f),new Vector3(.024f,.04f,.015f),"#505368",a.root);
                    var arm=Art.Part("Jacket sleeve",new Vector3(side*.275f,1.08f,.04f),new Vector3(.14f,.47f,.15f),cloth,a.root,bevel:.045f);arm.transform.localEulerAngles=new Vector3(thief?-25:-42,0,side*8);
                    Art.Ball("Hand",new Vector3(side*.265f,.88f,.15f),new Vector3(.1f,.14f,.09f),"#e7c5ac",a.root);
                    var leg=new GameObject(side<0?"Left leg":"Right leg").transform;leg.SetParent(a.root,false);leg.localPosition=new Vector3(side*.12f,.78f,0);
                    Art.Part("Trouser leg",new Vector3(0,-.32f,0),new Vector3(.16f,.66f,.19f),"#8491a2",leg,bevel:.04f);Art.Part("Sneaker",new Vector3(0,-.68f,.045f),new Vector3(.19f,.13f,.3f),"#eee8db",leg,bevel:.04f);
                    if(side<0)a.leftLeg=leg;else a.rightLeg=leg;
                }
                if(thief){Art.Ball("Black cap",new Vector3(0,1.85f,-.01f),new Vector3(.39f,.15f,.35f),"#424957",a.root);Art.Box("Cap peak",new Vector3(0,1.82f,.17f),new Vector3(.36f,.03f,.22f),"#424957",a.root);Art.Box("Dark glasses",new Vector3(0,1.68f,.16f),new Vector3(.29f,.07f,.035f),"#424957",a.root);}
                else Art.Part("Phone held by student",new Vector3(0,1.11f,.24f),new Vector3(.13f,.22f,.025f),"#556574",a.root,bevel:.015f).transform.localEulerAngles=new Vector3(25,0,0);
            }
            a.destination=target!=null?SlotPosition(target)+racks[target.rack].forward*.8f:new Vector3(-8,0,-1);a.destination.y=0;
            return a;
        }
        void RemoveActor(Actor a){if(a.root)Destroy(a.root.gameObject);actors.Remove(a);}
        bool StepActor(Actor a,Vector3 target,float speed,float dt) {
            target.y=0;Vector3 pos=a.root.position;pos.y=0;Vector3 delta=target-pos;
            if(delta.sqrMagnitude>.03f)a.root.rotation=Quaternion.Slerp(a.root.rotation,Quaternion.LookRotation(delta),dt*9);
            a.root.position=Vector3.MoveTowards(pos,target,speed*dt);return Vector3.Distance(a.root.position,target)<.2f;
        }
        void UpdateActors(float dt) {
            actorTimer-=dt;catTimer-=dt;
            if(model.ThiefChance>0&&actorTimer<=0) {
                actorTimer=4.3f+model.Chance()*2;
                if(actors.Count(a=>a.kind=="thief"||a.kind=="student")<(model.act>=3?5:3)) {
                    bool thief=model.Chance()<model.ThiefChance;
                    Bag target=model.bags.FirstOrDefault(b=>b.status=="rack"&&(thief?b.orderId>=0:b.orderId<0));
                    actors.Add(CreateActor(thief?"thief":"student",target,new Vector3(model.Chance()<.5f?-12.8f:12.8f,0,-6)));
                }
            }
            if(model.save.catTreats&&model.ThiefChance>0&&!actors.Any(a=>a.kind=="guard"))actors.Add(CreateActor("guard",null,new Vector3(-8,0,3)));
            if(!model.save.catTreats&&model.CatChance>0&&catTimer<=0&&!actors.Any(a=>a.kind=="cat")) {
                catTimer=model.CatInterval;var target=model.bags.FirstOrDefault(b=>b.status=="rack"&&b.orderId>=0);
                if(target!=null&&model.Chance()<model.CatChance){actors.Add(CreateActor("cat",target,new Vector3(model.Chance()<.5f?-12.2f:12.2f,0,1.5f)));Toast("灌木里窜出一只大橘，注意外卖！");}
            }
            foreach(var a in actors.ToArray()) {
                a.phase+=dt*(a.state=="flee"?18:10);
                if(a.leftLeg){a.leftLeg.localEulerAngles=new Vector3(Mathf.Sin(a.phase)*24,0,0);a.rightLeg.localEulerAngles=new Vector3(-Mathf.Sin(a.phase)*24,0,0);}
                if(a.kind=="guard") {
                    var thief=actors.FirstOrDefault(n=>n.kind=="thief"&&n.state!="flee");
                    var target=thief!=null?thief.root.position:new Vector3(Mathf.Sin(model.elapsed*.7f)*5.2f,0,1.8f+Mathf.Cos(model.elapsed*.5f)*1.6f);
                    StepActor(a,target,thief!=null?6.4f:2.6f,dt);
                    if(thief!=null&&Vector3.Distance(a.root.position,thief.root.position)<1.15f){BustActor(thief);Toast("保安大橘抓到小偷！+¥10，时间 +5 秒。");}continue;
                }
                if(a.kind=="thief"&&a.head)a.head.localRotation=Quaternion.Euler(0,Mathf.Sin(model.elapsed*7)*23,0);
                if(a.state=="approach") {
                    if(a.target==null||a.target.status!="rack"){a.state="leave";continue;}
                    if(StepActor(a,a.destination,a.kind=="cat"?3.4f:2.4f,dt)){a.state="reach";a.wait=a.kind=="cat"?3:1.7f;}
                }else if(a.state=="reach") {
                    a.wait-=dt;
                    if(a.target==null||a.target.status!="rack"){a.state="leave";continue;}
                    if(a.wait<=0) {
                        if(a.kind=="student"){a.state="leave";continue;}
                        a.target.status="stolen";syncRequired=true;TheftEvents++;
                        a.loot=Art.BagModel(a.target,a.root,false);a.loot.localScale=Vector3.one*(a.kind=="cat"?.55f:.85f);a.loot.localPosition=new Vector3(.2f,a.kind=="cat"?.3f:.85f,.4f);a.state="escape";Toast(a.kind=="cat"?"大橘叼走了外卖，快对准喝止！":"有人拿走外卖准备逃跑，快拦住他！");
                    }
                }else {
                    var exit=new Vector3(a.root.position.x>0?14.5f:-14.5f,0,-6);
                    float speed=a.state=="flee"?7.8f:a.state=="escape"?3.8f:2.8f;
                    if(StepActor(a,exit,speed,dt)){if(a.state=="escape")model.Lose(a.target);RemoveActor(a);}
                }
            }
        }
        partial void CustomizeGameplayAim(ref Ray aim, ref bool showReticle);
        Actor FocusedActor(out bool showReticle) {
            var aim=new Ray(view.transform.position,view.transform.forward);
            showReticle=true;
            CustomizeGameplayAim(ref aim,ref showReticle);
            Actor best=null;float closest=float.MaxValue;
            foreach(var a in actors) {
                if(a.kind=="guard"||a.state=="flee"||a.state=="leave")continue;
                Vector3 target=a.root.position+Vector3.up*(a.kind=="cat"?.4f:1.25f),delta=target-aim.origin;
                if(delta.magnitude>model.BustRange||Vector3.Dot(delta.normalized,aim.direction)<.965f)continue;
                if(delta.magnitude<closest){closest=delta.magnitude;best=a;}
            }
            return best;
        }
        string ActorHint(Actor a)=>a.kind=="cat"?"叼餐大橘":a.kind=="thief"&&(model.save.eagleEye||a.state=="reach"||a.state=="escape")?"可疑黑帽 · 正在盯外卖":a.kind=="student"?"低头核单的同学":"左顾右盼的黑帽同学";
        void BustFocused(){var actor=FocusedActor(out _);if(actor!=null)BustActor(actor);}
        public bool BustActorById(int id){var a=actors.FirstOrDefault(n=>n.id==id);if(a==null)return false;BustActor(a);return true;}
        void BustActor(Actor a) {
            if(a.state=="flee"||a.state=="leave"||a.kind=="guard")return;
            if(a.kind=="thief"){model.Bust(a.target);Toast("抓到偷餐贼！+¥10，时间 +5 秒。");Tone(1050);}
            else if(a.kind=="cat"){model.Shoo(a.target);Toast("大橘跑开了！+¥5，追回外卖。");Tone(870);}
            else {model.Accuse();Toast("这位同学在核对自己的订单，误认扣 1 点风评。");Tone(190);}
            if(a.loot)Destroy(a.loot.gameObject);a.state="flee";syncRequired=true;
        }
    }
}
