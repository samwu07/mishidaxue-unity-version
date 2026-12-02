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
            var legacyMatrix=GUI.matrix;
            GUI.matrix=Matrix4x4.Scale(Vector3.one*HudScale);
            HUD();
            if(phone)PhoneUI();
            if(Time.unscaledTime<noticeUntil&&!advert&&!classroom&&!help)HudNotice();
            GUI.matrix=legacyMatrix;
            if(IsRack)RackUI();if(help)HelpUI();if(advert||classroom)AdUI();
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
            Panel(new Rect(430,770,740,84));Text(new Rect(455,790,450,40),openingTime<4?"手机响了，好友在群里发来催单。":openingTime<9?"按 Tab 打开手机，核对订单信息。":"去前面的三色货架取餐，再送回绿色交餐窗。",small);
            if(Button(new Rect(990,785,150,48),"跳过 / 空格"))StartPlaying();
        }
        static string FingerName(int i)=>i<0?"未挂":new[]{"拇指","食指","中指","无名指","小指"}[Mathf.Clamp(i,0,4)];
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
            if(Button(new Rect(402,648,795,53),"关闭操作帮助",true))CloseHelp();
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
