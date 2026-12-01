using System.Linq;
using UnityEngine;

namespace Foraging {
    public partial class RushRuntime {
        GUIStyle paper,button,smallButton,label,title,small,heading;
        Texture2D rounded,white;
        Color ink=new Color(.24f,.29f,.35f),green=new Color(.46f,.61f,.52f),muted=new Color(.48f,.51f,.54f);
        int hoverHand=-1;
        Bag hoverBag;
        void Styles() {
            if(paper!=null)return;
            rounded=new Texture2D(32,32,TextureFormat.RGBA32,false);rounded.wrapMode=TextureWrapMode.Clamp;
            for(int y=0;y<32;y++)for(int x=0;x<32;x++){float dx=Mathf.Max(10-x,0,x-21),dy=Mathf.Max(10-y,0,y-21);rounded.SetPixel(x,y,new Color(1,1,1,Mathf.Clamp01(10.5f-Mathf.Sqrt(dx*dx+dy*dy))));}rounded.Apply();
            white=Texture2D.whiteTexture;
            paper=new GUIStyle{normal={background=rounded},border=new RectOffset(10,10,10,10),padding=new RectOffset(16,16,12,12)};
            label=new GUIStyle{font=font,fontSize=18,wordWrap=true,normal={textColor=ink}};
            title=new GUIStyle(label){fontSize=42,fontStyle=FontStyle.Bold};heading=new GUIStyle(label){fontSize=24,fontStyle=FontStyle.Bold};small=new GUIStyle(label){fontSize=14,normal={textColor=muted}};
            button=new GUIStyle(paper){font=font,fontSize=18,alignment=TextAnchor.MiddleCenter,wordWrap=true,normal={background=rounded,textColor=ink},hover={background=rounded,textColor=ink},active={background=rounded,textColor=Color.white}};
            smallButton=new GUIStyle(button){fontSize=15};
        }
        void Panel(Rect r,Color? color=null){var old=GUI.color;GUI.color=color??new Color(1,.97f,.91f,.97f);GUI.Box(r,"",paper);GUI.color=old;}
        void RectFill(Rect r,Color c){var old=GUI.color;GUI.color=c;GUI.DrawTexture(r,white);GUI.color=old;}
        void Text(Rect r,string s,GUIStyle style=null){GUI.Label(r,s,style??label);}
        bool Button(Rect r,string s,bool active=false,bool enabled=true,bool compact=false) {
            bool old=GUI.enabled;GUI.enabled=old&&enabled;Color previous=GUI.backgroundColor;GUI.backgroundColor=active?new Color(.69f,.81f,.72f):new Color(.91f,.9f,.84f);
            bool clicked=GUI.Button(r,s,compact?smallButton:button);GUI.backgroundColor=previous;GUI.enabled=old;return clicked;
        }
        void OnGUI() {
            if(CharacterNoHUD)return;
            if(model==null)return;Styles();GUI.matrix=Matrix4x4.TRS(Vector3.zero,Quaternion.identity,new Vector3(Screen.width/1600f,Screen.height/900f,1));
            if(phase=="menu"){MenuUI();return;}
            if(phase=="opening"){OpeningUI();return;}
            if(phase=="settled"){SettlementUI();return;}
            HUD();if(phone)PhoneUI();if(IsRack)RackUI();if(help)HelpUI();if(advert||classroom)AdUI();
            if(Time.unscaledTime<noticeUntil&&!advert&&!classroom){Panel(new Rect(365,25,870,54),new Color(1,.97f,.9f,.95f));Text(new Rect(385,39,830,36),notice,small);}
        }
        void MenuUI() {
            Panel(new Rect(65,85,580,770));Text(new Rect(102,120,500,28),"MEIYUAN CAMPUS  /  UNITY 6 URP",small);
            Text(new Rect(100,165,500,70),"觅食大学",title);Text(new Rect(102,235,500,40),"午高峰外卖修罗场",heading);
            Text(new Rect(102,294,490,90),"帮跨寝好友找餐、核对小票，把两个提手挂到手指根部，再把热乎饭送回绿色交餐窗。",label);
            for(int i=0;i<4;i++) {
                if(Button(new Rect(102,398+i*66,120,52),RushModel.DifficultyNames[i],selectedDifficulty==i))selectedDifficulty=i;
                Text(new Rect(237,411+i*66,365,48),RushModel.DifficultyDescriptions[i],small);
            }
            if(Button(new Rect(102,692,315,60),"开始午高峰",true))StartShift();
            if(Button(new Rect(430,692,174,60),"退出游戏"))Application.Quit();
            if(Button(new Rect(102,760,502,40),"独立取餐 Demo",false,true,true))Foraging.Pickup.PickupDemoNavigation.Enter();
            Text(new Rect(100,809,500,30),$"钱包 ¥{model.save.wallet}    最高分 {model.save.bestScore}    班次 {model.save.shiftIndex+1}",small);
            Panel(new Rect(1050,704,505,140));Text(new Rect(1072,725,460,110),"WASD 移动 · 鼠标环顾 · Shift 冲刺 · 空格跳跃\nTab 手机 · E 货架 · Q 放回 · H 释放鼠标\n90 秒一班，计时从交给你控制后开始。",small);
        }
        void OpeningUI() {
            Panel(new Rect(38,35,420,110));Text(new Rect(62,55,370,32),"12:00  跨寝干饭互助群",heading);Text(new Rect(62,96,370,45),"老王：哥！炸鸡还在楼下，帮我带一下！",small);
            Panel(new Rect(430,770,740,84));Text(new Rect(455,790,450,40),openingTime<4?"关掉电脑，手机催单响个不停…":openingTime<9?"出门，下楼，冲向午高峰。":"三色货架就在前面，取完餐记得送回绿色交餐窗。",small);
            if(Button(new Rect(990,785,150,48),"跳过 / 空格"))StartPlaying();
            float fade=Mathf.Max(0,1-Mathf.Abs(openingTime-4.0f)/.4f);if(fade>0)RectFill(new Rect(0,0,1600,900),new Color(.08f,.1f,.12f,fade));
        }
        void HUD() {
            Panel(new Rect(24,22,310,128));Text(new Rect(44,34,270,35),$"午高峰  ·  第 {model.save.shiftIndex+1} 班",small);
            int seconds=Mathf.CeilToInt(model.remaining);Text(new Rect(42,64,150,55),$"{seconds/60:00}:{seconds%60:00}",title);
            Text(new Rect(194,72,130,40),$"风评 {model.reputation}/3",heading);
            Text(new Rect(44,119,270,30),$"{(model.rain?"阵雨":"晴天")}  ·  {(model.act>=3?"下课双单":model.act>=2?"雨中抢餐":"热饭开场")}",small);
            Panel(new Rect(1300,22,275,128));Text(new Rect(1320,40,240,34),$"送达 {model.delivered}  ·  连击 ×{model.combo}",label);Text(new Rect(1320,80,240,42),$"{model.score} 分     本班 ¥{model.cash}",heading);
            Panel(new Rect(24,747,240,127));if(Button(new Rect(40,762,207,52),"Tab  跨寝好友群",phone))SetPhone(!phone);
            Text(new Rect(42,830,205,30),$"体力  {Mathf.RoundToInt(model.stamina)}%",small);RectFill(new Rect(42,857,200,5),new Color(.82f,.82f,.78f));RectFill(new Rect(42,857,model.stamina*2,5),green);
            Panel(new Rect(1120,760,455,115));Text(new Rect(1138,777,420,28),$"手上外卖  {model.held.Count} / 2",heading);
            for(int i=0;i<model.held.Count;i++){var b=model.held[i];Text(new Rect(1138,814+i*24,425,27),$"{(b.hand==0?"左":"右")}手 · {b.displayTail} · {FingerName(b.fingerA)} + {FingerName(b.fingerB)}",small);}
            if(model.held.Count==0)Text(new Rect(1138,818,420,40),"选手 → 选袋 → 提手 A → 提手 B",small);
            if(!Modal) {
                RectFill(new Rect(796,447,8,2),Color.white);RectFill(new Rect(799,444,2,8),Color.white);
                int n=NearestRack();string hint=Vector3.Distance(player.position,racks[n].position)<4.2f?$"E  进入 {RushModel.RackNames[n]}":"Tab 查单  ·  找到对应货架";
                var focus=FocusedActor();if(focus!=null)hint=$"鼠标左键 / E 喝止 · {ActorHint(focus)}";
                Panel(new Rect(555,616,490,45),new Color(1,.97f,.91f,.82f));Text(new Rect(575,627,450,35),hint,small);
                if(Cursor.lockState!=CursorLockMode.Locked)Text(new Rect(520,680,700,40),"单击画面继续环顾；H 切换鼠标锁定，Esc 释放。",small);
            }
            if(Button(new Rect(1488,173,87,37),"帮助",false,true,true)){help=true;Unlock();}
        }
        static string FingerName(int i)=>i<0?"未挂":new[]{"拇指","食指","中指","无名指","小指"}[Mathf.Clamp(i,0,4)];
        void PhoneUI() {
            Panel(new Rect(1070,173,480,566),new Color(.21f,.25f,.3f,.99f));Panel(new Rect(1082,185,456,542),new Color(.96f,.94f,.89f,1));
            Text(new Rect(1103,201,300,27),"12:00  ·  梅园校园网",small);
            if(Button(new Rect(1452,195,64,35),"收起",false,true,true))SetPhone(false);
            if(phoneApp<0) {
                Text(new Rect(1110,250,400,55),"今天也要好好吃饭",heading);
                if(Button(new Rect(1105,330,407,78),"跨寝好友群\n查看催单与线索",true))EnterApp(0);
                if(Button(new Rect(1105,426,195,108),"小黄外卖"))EnterApp(1);
                if(Button(new Rect(1315,426,195,108),"小蓝外卖"))EnterApp(2);
                Text(new Rect(1110,580,390,95),"查单时计时仍在继续。线索催单只给菜品与应用，要到对应应用找取餐信息。",small);
            }else {
                if(Button(new Rect(1100,244,70,35),"桌面",false,true,true)){phoneApp=-1;phoneOrder=-1;}
                Text(new Rect(1190,245,320,40),phoneApp==0?"跨寝好友群":RushModel.AppNames[phoneApp-1],heading);
                if(phoneApp==0) {
                    float y=304;foreach(var o in model.orders) {Panel(new Rect(1102,y,409,170),Color.white);Text(new Rect(1117,y+12,380,30),RushModel.Senders[o.sender],heading);Text(new Rect(1117,y+49,377,113),model.Chat(o),label);y+=185;}
                    Text(new Rect(1107,690,400,28),"五位发单人来自本寝与隔壁寝室。",small);
                }else {
                    var list=model.orders.Where(o=>o.app==phoneApp-1).ToArray();
                    if(list.Length==0)Text(new Rect(1110,320,390,90),"这个应用暂无好友的待取订单。请确认群聊里的应用线索。",label);
                    float y=305;foreach(var o in list) {
                        var b=model.GetBag(o.bagId);bool expand=phoneOrder==o.id;
                        if(Button(new Rect(1103,y,409,68),$"{RushModel.Senders[o.sender]} · {RushModel.Shops[b.food]}\n{RushModel.FoodNames[b.food]}",expand,true,true))phoneOrder=expand?-1:o.id;
                        y+=78;
                        if(expand){Panel(new Rect(1103,y,409,225),Color.white);Text(new Rect(1118,y+15,380,205),$"尾号 {b.tail}\n位置：{RushModel.RackNames[b.rack]} · {b.slot+1} 号位\n包装：{RushModel.PlatformNames[b.platform]}\n{RushModel.Stickers[b.sticker]}\n备注：{RushModel.Notes[b.note]}",label);y+=235;}
                    }
                }
            }
        }
        void RackUI() {
            hoverHand=-1;hoverBag=null;
            Panel(new Rect(24,172,304,555));Text(new Rect(45,192,270,45),RushModel.RackNames[currentRack],heading);
            Text(new Rect(45,238,265,45),"WASD / 方向键调整观察角度",small);
            int row=0;foreach(var b in model.bags.Where(b=>b.status=="rack"&&b.rack==currentRack).OrderBy(b=>b.slot)) {
                var r=new Rect(41,294+row*64,270,54);if(r.Contains(Event.current.mousePosition))hoverBag=b;
                if(Button(r,$"{b.slot+1} 号位 · {b.displayTail}\n{RushModel.PlatformNames[b.platform]}",draft==b,true,true))ChooseBag(b);row++;
            }
            Text(new Rect(45,625,260,30),"已持有 · 可重挂 / 放回",small);
            for(int i=0;i<model.held.Count;i++)if(Button(new Rect(41,656+i*50,270,42),$"{model.held[i].displayTail} · {(model.held[i].hand==0?"左":"右")}手",draft==model.held[i],true,true))ChooseBag(model.held[i]);
            Panel(new Rect(1160,172,415,555));Text(new Rect(1180,190,380,35),"把提手套到手指根部",heading);
            var left=new Rect(1180,240,179,52);var right=new Rect(1375,240,179,52);
            if(left.Contains(Event.current.mousePosition))hoverHand=0;if(right.Contains(Event.current.mousePosition))hoverHand=1;
            if(Button(left,"左手",selectedHand==0))ChooseHand(0);if(Button(right,"右手",selectedHand==1))ChooseHand(1);
            Bag info=draft??hoverBag;
            if(info!=null)Text(new Rect(1180,310,370,154),$"尾号 {info.displayTail} · {info.weight:F2} kg\n{RushModel.Shops[info.food]}\n{RushModel.Stickers[info.sticker]}\n{RushModel.Notes[info.note]}",label);
            else Text(new Rect(1180,315,370,125),"悬停预览手，点击选定；再选一袋外卖。双提手未挂齐前不会拿走。",label);
            if(Button(new Rect(1180,478,179,48),$"提手 A · {FingerName(draftA)}",selectedHandle==0,draft!=null,true))selectedHandle=0;
            if(Button(new Rect(1375,478,179,48),$"提手 B · {FingerName(draftB)}",selectedHandle==1,draft!=null,true))selectedHandle=1;
            int hand=hoverHand>=0?hoverHand:selectedHand;float[] loads=Pressure(Mathf.Max(0,hand));
            for(int finger=0;finger<5;finger++) {
                int i=finger;float x=1180+i*76;
                if(Button(new Rect(x,555,69,61),FingerName(i),false,draft!=null,true))AttachFinger(i);
                RectFill(new Rect(x+8,630,52,7),new Color(.82f,.83f,.79f));RectFill(new Rect(x+8,630,Mathf.Min(52,loads[i]*52),7),loads[i]>.9f?Art.C("#c98f7b"):green);
                Text(new Rect(x+3,648,72,30),$"{loads[i]:F2}kg",small);
            }
            Text(new Rect(1180,688,375,28),"压力只显示负荷，不改变移动参数。",small);
            Panel(new Rect(360,762,740,110));
            if(Button(new Rect(378,780,217,51),"取消当前挂载",false,draft!=null,true)){draft=null;draftA=draftB=-1;}
            if(Button(new Rect(610,780,217,51),"放回当前外卖",false,draft!=null&&draft.status=="held",true)){model.Return(draft,currentRack);draft=null;draftA=draftB=-1;}
            if(Button(new Rect(841,780,238,51),"返回 / E / Esc",true))RequestRackExit();
            Text(new Rect(382,842,690,27),"每袋两个提手独立操作，可挂同一根手指，或相距不超过两指。",small);
            if(confirmRackExit) {
                RectFill(new Rect(0,0,1600,900),new Color(0,0,0,.25f));Panel(new Rect(495,310,610,255));Text(new Rect(525,340,550,76),"这袋还没有挂齐两个提手。\n继续挂载，或取消本次操作并退出。",heading);
                if(Button(new Rect(525,458,252,62),"继续挂载",true))confirmRackExit=false;
                if(Button(new Rect(798,458,277,62),"取消并退出"))CloseRack();
            }
            if(Event.current.type==EventType.MouseDown&&Event.current.button==0&&Event.current.mousePosition.x>335&&Event.current.mousePosition.x<1150&&Event.current.mousePosition.y>165&&Event.current.mousePosition.y<745&&!confirmRackExit) {
                var ray=view.ScreenPointToRay(Input.mousePosition);
                if(Physics.Raycast(ray,out var hit,8)){var f=hit.collider.GetComponentInParent<FingerMarker>();if(f!=null&&f.hand==selectedHand)AttachFinger(f.finger);else {var b=hit.collider.GetComponentInParent<BagMarker>();if(b)ChooseBag(model.GetBag(b.id));}}
                Event.current.Use();
            }
        }
        void HelpUI() {
            RectFill(new Rect(0,0,1600,900),new Color(.15f,.2f,.25f,.5f));Panel(new Rect(365,190,870,540));Text(new Rect(400,220,800,45),"热乎饭，不等人。",title);
            Text(new Rect(400,295,800,320),"1  Tab 打开手机，进入跨寝好友群。只有线索时，在指定外卖应用核对尾号、架位、袋色、贴纸和备注。\n\n2  靠近货架按 E，选左 / 右手，再选袋。提手 A 和 B 分别套在手指根部，挂齐后才算拿到，最多两袋。\n\n3  返回背后的绿色交餐区自动送达。Q 放回最近拿起的袋子。\n\n4  对准可疑目标用鼠标左键喝止。误认普通同学会扣风评。Shift 冲刺、空格跳跃；H 释放鼠标。",label);
            if(Button(new Rect(402,648,795,53),"知道了，继续取餐",true)){help=false;if(!phone&&!IsRack&&!externalControl)Lock();}
        }
        void AdUI() {
            RectFill(new Rect(0,0,1600,900),new Color(.12f,.16f,.2f,.65f));Panel(new Rect(470,230,660,420));
            Text(new Rect(500,260,600,55),classroom?"校园反诈小课堂":"校园生活 · 应用内广告",heading);
            Text(new Rect(500,340,590,180),classroom?"陌生链接不要点，先收费的返利不要信。\n游戏里的跑腿费与商品均为虚拟数值。\n广告期间误按移动键会进入本课堂。":"今日校园特惠\n再忙也要记得按时吃饭。\n广告可立即跳过，也会在四秒后收起。",label);
            if(Button(new Rect(500,550,595,60),classroom?"我记住了，返回订单":$"跳过广告  {Mathf.CeilToInt(adTime)}s",true)){advert=classroom=false;}
        }
        void SettlementUI() {
            RectFill(new Rect(0,0,1600,900),new Color(.1f,.14f,.2f,.38f));Panel(new Rect(310,60,980,790));
            Text(new Rect(350,85,900,35),$"第 {model.save.shiftIndex+1} 班  ·  午高峰结算",small);
            Text(new Rect(350,135,820,65),model.grade=="D"?"这班还差一点，下次再来！":"热饭送到，好友满分好评！",title);
            Text(new Rect(350,220,450,80),$"{model.FinalScore} 分    {model.grade}",title);
            Text(new Rect(850,229,370,70),$"钱包 ¥{model.save.wallet}\n历史最高 {model.save.bestScore} 分",heading);
            Text(new Rect(350,325,880,82),$"正确送达 {model.delivered}  ·  抓贼 {model.caught}  ·  赶猫 {model.catShooed}  ·  最高连击 ×{model.maxCombo}\n错送 {model.wrong}  ·  误认 {model.falseAccusations}  ·  被偷逃脱 {model.stolen}  ·  本班入账 ¥{model.cash}",label);
            Text(new Rect(350,421,850,35),"梅园跑腿补给站 · 升级永久生效",heading);
            for(int i=0;i<4;i++) {
                float x=348+(i%2)*455,y=475+(i/2)*119;Panel(new Rect(x,y,433,103),Color.white);
                Text(new Rect(x+14,y+11,273,30),RushModel.UpgradeNames[i],heading);Text(new Rect(x+14,y+47,270,50),RushModel.UpgradeDescriptions[i],small);
                if(Button(new Rect(x+294,y+21,121,63),model.save.Has(i)?"已拥有":$"¥{RushModel.Costs[i]}\n购买",model.save.Has(i),!model.save.Has(i)&&model.save.wallet>=RushModel.Costs[i],true)){model.Buy(i);Save();Tone(810);}
            }
            if(Button(new Rect(350,749,590,61),"开启下一班午高峰",true))StartShift(true);
            if(Button(new Rect(963,749,285,61),"返回难度选择")){phase="menu";selectedDifficulty=model.difficulty;Unlock();}
        }
    }
}
