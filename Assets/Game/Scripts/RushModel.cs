using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Foraging {
    [Serializable] public class Progress {
        public int wallet,shiftIndex,bestScore;
        public bool shoes,eagleEye,megaphone,catTreats;
        public bool Has(int i)=>i==0?shoes:i==1?eagleEye:i==2?megaphone:catTreats;
        public void Set(int i){if(i==0)shoes=true;else if(i==1)eagleEye=true;else if(i==2)megaphone=true;else catTreats=true;}
    }
    [Serializable] public class Bag {
        public int id,rack,slot,platform,sticker,food,note;
        public string tail,displayTail,status="rack";
        public int orderId=-1,hand=-1,fingerA=-1,fingerB=-1;
        public float weight;
        public bool Complete=>hand>=0&&fingerA>=0&&fingerB>=0;
    }
    [Serializable] public class Order {
        public int id,sender,bagId,app;
        public bool needPhone;
    }
    public class RushModel {
        public static readonly string[] DifficultyNames={"简单","普通","离谱","逆天"};
        public static readonly string[] DifficultyDescriptions={"晴天 · 一次一单 · 全信息 · 无广告与干扰","30 秒阵雨 · 偶尔查单 · 大橘低概率出现","3 位好友只给线索 · 小偷和大橘出没","4 位好友只给线索 · 更频繁的猫和偷餐贼"};
        public static readonly string[] Senders={"老王（2床）","阿哲（3床）","胖虎（4床）","卷王班长","隔壁学弟"};
        public static readonly string[] FoodNames={"脆皮香辣炸鸡桶","番茄肥牛拌饭","红油冒烤鸭","冰厚乳拿铁","双层芝士牛肉堡","大碗红烧牛肉面","暴打柠檬茶","黑椒脆皮鸡拌饭"};
        public static readonly string[] Shops={"老王炸鸡","小巷食堂","川味冒菜","深海咖啡","饱饱汉堡","清真拉面","快乐水铺","烤肉拌饭"};
        public static readonly string[] PlatformNames={"小黄袋","小蓝袋","牛皮纸袋"};
        public static readonly string[] AppNames={"小黄外卖","小蓝外卖"};
        public static readonly string[] Stickers={"橙色封口贴","绿色封口贴","红色封口贴","紫色封口贴","天蓝封口贴"};
        public static readonly string[] Notes={"不要香菜","加双倍变态辣","去冰三分糖","多给两双筷子","米饭和菜分开装","千万别放葱花"};
        public static readonly string[] RackNames={"A 左蓝架","B 中黄架","C 右橙架"};
        public static readonly string[] UpgradeNames={"疾风运动鞋","鹰眼热敏镜","宿管大喇叭","冻干猫粮罐头"};
        public static readonly string[] UpgradeDescriptions={"移动与冲刺速度 +25%","还原新订单的污损尾号，更早识别小偷","喝止距离提升至 9.2 米","大橘成为保安猫，自动追赶小偷"};
        public static readonly int[] Costs={18,24,28,36};
        public Progress save;
        public int difficulty=1,act=1,reputation=3,score,cash,combo,maxCombo,delivered,wrong,caught,catShooed,stolen,falseAccusations;
        public float remaining=90,elapsed,stamina=100;
        public bool settled,rain,sprintExhausted;
        public string endReason,grade;
        public List<Bag> bags=new List<Bag>();
        public List<Bag> held=new List<Bag>();
        public List<Order> orders=new List<Order>();
        public bool[] clues=new bool[5];
        public Action Changed,OrderCreated,Delivery;
        readonly System.Random random;
        readonly HashSet<string> tails=new HashSet<string>();
        readonly List<int> senderQueue=new List<int>();
        int sequence,orderSequence;
        public RushModel(Progress progress=null,int seed=-1){save=progress??new Progress();random=seed<0?new System.Random():new System.Random(seed);}
        int R(int n)=>random.Next(n);
        public float Chance()=>(float)random.NextDouble();
        public int OrderLimit=>difficulty>0&&act>=3?2:1;
        public float SpeedMultiplier=>save.shoes?1.25f:1;
        public float BustRange=>save.megaphone?9.2f:4.6f;
        public float ThiefChance=>difficulty<2?0:difficulty==2?(act>=2?.52f:.42f):(act>=2?.84f:.72f);
        public float CatChance=>difficulty==0?0:difficulty==3?.72f:.12f;
        public float CatInterval=>difficulty==3?9:18;
        public int FinalScore=>score+(endReason=="timeup"&&delivered>0?reputation*120:0);
        public void Start(int mode,bool advance=false) {
            difficulty=Mathf.Clamp(mode,0,3);if(advance)save.shiftIndex++;
            settled=false;endReason=null;grade=null;remaining=90;elapsed=0;act=1;rain=false;reputation=3;
            score=cash=combo=maxCombo=delivered=wrong=caught=catShooed=stolen=falseAccusations=0;stamina=100;sprintExhausted=false;
            bags.Clear();held.Clear();orders.Clear();tails.Clear();senderQueue.Clear();Array.Clear(clues,0,5);
            int count=mode==0?0:mode==1?new[]{0,0,1,1,1,2}[R(6)]:mode==2?3:4;
            var permutation=Enumerable.Range(0,5).OrderBy(_=>random.Next()).ToArray();
            for(int i=0;i<count;i++)clues[permutation[i]]=true;
            for(int rack=0;rack<3;rack++)for(int slot=0;slot<3;slot++)bags.Add(NewBag(rack,slot));
            Spawn(0);if(difficulty==0)Refill();Changed?.Invoke();
        }
        string Tail() {
            string s;do{s=string.Concat(Enumerable.Range(0,10).OrderBy(_=>random.Next()).Take(4));}while(!tails.Add(s));return s;
        }
        Bag NewBag(int rack,int slot) {
            string t=Tail();return new Bag{id=sequence++,rack=rack,slot=slot,tail=t,displayTail=t,platform=R(3),sticker=R(5),food=R(8),note=R(6),weight=.45f+(int.Parse(t)%9)*.09f};
        }
        public Vector2Int FreeSlot(int preferred=-1) {
            int first=preferred<0?R(3):preferred;
            for(int offset=0;offset<3;offset++)for(int slot=0;slot<5;slot++) {
                int rack=(first+offset)%3;if(!bags.Any(b=>b.status=="rack"&&b.rack==rack&&b.slot==slot))return new Vector2Int(rack,slot);
            }
            var filler=bags.FirstOrDefault(b=>b.status=="rack"&&b.orderId<0);
            if(filler!=null){filler.status="gone";return new Vector2Int(filler.rack,filler.slot);}
            return new Vector2Int(1,0);
        }
        public Order Spawn(int forced=-1) {
            if(orders.Count>=OrderLimit)return null;
            if(senderQueue.Count==0)senderQueue.AddRange(Enumerable.Range(0,5).OrderBy(_=>random.Next()));
            int sender=senderQueue[0];senderQueue.RemoveAt(0);var slot=FreeSlot();var bag=NewBag(slot.x,slot.y);
            bag.orderId=orderSequence++;
            bool smudge=difficulty>0&&(rain||(forced<0?Mathf.Min(delivered,2):forced)>=1);
            if(smudge&&!save.eagleEye)bag.displayTail=bag.tail.Substring(0,2)+"**";
            var order=new Order{id=bag.orderId,sender=sender,bagId=bag.id,needPhone=clues[sender],app=bag.platform==2?R(2):bag.platform};
            bags.Add(bag);orders.Add(order);
            if(difficulty>0) {
                var twinSlot=FreeSlot(bag.rack);
                if(twinSlot.x==bag.rack) {
                    var twin=NewBag(twinSlot.x,twinSlot.y);string t=bag.tail.Substring(0,2)+bag.tail[3]+bag.tail[2];
                    if(tails.Add(t))twin.tail=t;
                    twin.platform=rain?(bag.platform+1+R(2))%3:bag.platform;twin.sticker=(bag.sticker+1+R(4))%5;
                    twin.food=bag.food;twin.note=(bag.note+1+R(5))%6;twin.displayTail=smudge&&!save.eagleEye?twin.tail.Substring(0,2)+"**":twin.tail;bags.Add(twin);
                }
            }
            OrderCreated?.Invoke();Changed?.Invoke();return order;
        }
        public void Refill(){if(bags.Count(b=>b.status=="rack")>=11)return;var p=FreeSlot();bags.Add(NewBag(p.x,p.y));}
        public Bag GetBag(int id)=>bags.FirstOrDefault(b=>b.id==id);
        public string Chat(Order o) {
            var b=GetBag(o.bagId);
            return o.needPhone?$"帮我带一下{FoodNames[b.food]}！我在「{AppNames[o.app]}」下单，取餐信息在订单里。":$"帮拿{FoodNames[b.food]}，在【{RackNames[b.rack]}】，{PlatformNames[b.platform]}，尾号 {b.tail}，{Stickers[b.sticker]}，{Notes[b.note]}。";
        }
        public static bool CanAttach(int other,int finger)=>finger>=0&&finger<5&&(other<0||Math.Abs(other-finger)<=2);
        public bool Pickup(Bag b,int hand,int a,int c) {
            if(settled||b==null||b.status!="rack"||held.Count>=2||hand<0||hand>1||!CanAttach(a,c)||a<0)return false;
            b.hand=hand;b.fingerA=a;b.fingerB=c;b.status="held";held.Add(b);Changed?.Invoke();return true;
        }
        public void Return(Bag b,int rack) {
            if(b==null||!held.Remove(b))return;
            var slot=FreeSlot(difficulty==0?b.rack:rack);b.rack=slot.x;b.slot=slot.y;b.status="rack";b.hand=b.fingerA=b.fingerB=-1;Changed?.Invoke();
        }
        void Combo(){combo++;maxCombo=Mathf.Max(maxCombo,combo);}
        float Mult=>Mathf.Min(2.5f,1+(combo-1)*.25f);
        public int Deliver() {
            if(settled||held.Count==0)return 0;
            int good=0;var process=held.ToArray();held.Clear();
            foreach(var b in process) {
                var order=orders.FirstOrDefault(o=>o.bagId==b.id);b.status="delivered";
                if(order!=null){orders.Remove(order);delivered++;good++;Combo();score+=Mathf.RoundToInt(220*Mult*(act>=3?1.5f:1));cash+=act>=3?12:6;remaining=Mathf.Min(99,remaining+8);}
                else {wrong++;combo=0;reputation=Mathf.Max(0,reputation-1);if(difficulty==0)Refill();}
            }
            if(reputation<=0)Settle("reputation");else while(orders.Count<OrderLimit)Spawn();
            Delivery?.Invoke();Changed?.Invoke();return good;
        }
        public void Bust(Bag recovered=null) {if(settled)return;caught++;Combo();score+=Mathf.RoundToInt(260*Mult);cash+=10;remaining=Mathf.Min(99,remaining+5);Recover(recovered);Changed?.Invoke();}
        public void Shoo(Bag recovered=null) {if(settled)return;catShooed++;Combo();score+=150;cash+=5;Recover(recovered);Changed?.Invoke();}
        void Recover(Bag b){if(b!=null&&b.status=="stolen"){if(bags.Any(other=>other!=b&&other.status=="rack"&&other.rack==b.rack&&other.slot==b.slot)){var free=FreeSlot(b.rack);b.rack=free.x;b.slot=free.y;}b.status="rack";}}
        public void Accuse(){if(settled)return;falseAccusations++;combo=0;reputation=Mathf.Max(0,reputation-1);if(reputation==0)Settle("reputation");Changed?.Invoke();}
        public void Lose(Bag b){if(settled)return;stolen++;combo=0;reputation=Mathf.Max(0,reputation-1);if(b!=null){b.status="gone";orders.RemoveAll(o=>o.bagId==b.id);}if(reputation==0)Settle("reputation");else Spawn();Changed?.Invoke();}
        public float MoveSpeed(float dt,bool moving,bool wantSprint) {
            bool sprint=moving&&wantSprint&&!sprintExhausted&&stamina>0;
            if(sprint){stamina=Mathf.Max(0,stamina-36*dt);if(stamina==0)sprintExhausted=true;}
            else{stamina=Mathf.Min(100,stamina+32*dt);if(stamina>=22)sprintExhausted=false;}
            return(sprint?10.2f:6.8f)*SpeedMultiplier;
        }
        public void Tick(float dt) {
            if(settled)return;elapsed+=dt;remaining=Mathf.Max(0,remaining-dt);
            if(difficulty>0){int next=elapsed>=60?3:elapsed>=30?2:1;if(next>act){act=next;rain=act>=2;if(act==3)Spawn(2);Changed?.Invoke();}}
            if(remaining<=0)Settle("timeup");
        }
        public void Settle(string reason) {
            if(settled)return;settled=true;endReason=reason;
            int value=FinalScore;grade=reason!="timeup"||delivered==0?"D":value>=2400?"SSS":value>=1700?"S":value>=1100?"A":value>=600?"B":"C";
            save.wallet+=cash;save.bestScore=Mathf.Max(save.bestScore,value);Changed?.Invoke();
        }
        public bool Buy(int i){if(i<0||i>3||!settled||save.Has(i)||save.wallet<Costs[i])return false;save.wallet-=Costs[i];save.Set(i);Changed?.Invoke();return true;}
    }
}
