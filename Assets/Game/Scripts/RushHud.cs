using System.Collections.Generic;
using UnityEngine;

namespace Foraging {
    public partial class RushRuntime {
        static readonly Color HudPaper=Art.C("#FAF4E8"), HudSage=Art.C("#DCE6D6"), HudDark=Art.C("#293C36"), HudBlue=Art.C("#D9E7EA");
        static readonly GUIContent EmptyContent=GUIContent.none;
        GUIStyle hudTimer,hudCentered,hudEmphasis,hudKey,hudIconButton;
        float HudScale=>Mathf.Min(Screen.width/1200f,Screen.height/900f);
        float HudWidth=>Screen.width/HudScale;
        float HudHeight=>Screen.height/HudScale;
        Rect PhoneLauncher=>new Rect(24,HudHeight-66,104,42);
        string WeatherName=>model.rain?"阵雨":"晴天";
        string ShiftStage=>model.act>=3?"下课双单":model.rain?"雨中抢餐":"热饭开场";

        void HudStyles() {
            if(hudTimer!=null)return;
            hudTimer=new GUIStyle(title){fontSize=30,normal={textColor=HudDark}};
            hudCentered=new GUIStyle(small){alignment=TextAnchor.MiddleCenter,wordWrap=false};
            hudEmphasis=new GUIStyle(label){fontSize=17,fontStyle=FontStyle.Bold,normal={textColor=HudDark}};
            hudKey=new GUIStyle(hudCentered){fontStyle=FontStyle.Bold,normal={textColor=HudDark}};
            hudIconButton=new GUIStyle(GUIStyle.none);
        }

        void HUD() {
            HudStyles();
            var timerRect=new Rect(24,22,234,55);
            Panel(timerRect,HudPaper);
            int seconds=Mathf.Max(0,Mathf.CeilToInt(model.remaining));
            var old=GUI.contentColor;
            if(seconds<=10)GUI.contentColor=Art.C("#C9604B");
            Text(new Rect(37,30,91,41),$"{seconds/60:00}:{seconds%60:00}",hudTimer);
            GUI.contentColor=old;
            RectFill(new Rect(127,34,1,31),Art.C("#D8D8C9"));
            DrawHudIcon(model.rain?"rain":"sun",new Rect(137,38,23,23),HudDark);
            Text(new Rect(165,32,80,23),WeatherName,hudEmphasis);
            Text(new Rect(165,52,80,21),$"风评 {model.reputation}/3",small);

            float right=HudWidth-308;
            Panel(new Rect(right,22,284,55),HudPaper);
            Text(new Rect(right+13,30,258,24),$"{model.score:N0} 分    ·    本班 ¥{model.cash}",hudEmphasis);
            Text(new Rect(right+13,53,258,21),$"送达 {model.delivered}    ·    连击 ×{model.combo}",small);

            if(!phone&&!help&&!advert&&!classroom) {
                DrawHandStatus(0,new Rect(HudWidth-284,HudHeight-66,124,42));
                DrawHandStatus(1,new Rect(HudWidth-148,HudHeight-66,124,42));
            }
            if(Modal)return;
            var launcher=PhoneLauncher;
            Panel(launcher,launcher.Contains(Event.current.mousePosition)?HudSage:HudPaper);
            DrawHudIcon("phone",new Rect(launcher.x+12,launcher.y+8,27,27),HudDark);
            Panel(new Rect(launcher.x+48,launcher.y+9,44,24),HudSage);
            Text(new Rect(launcher.x+48,launcher.y+9,44,24),"Tab",hudKey);
            if(GUI.Button(launcher,EmptyContent,hudIconButton))SetPhone(true);

            if(model.stamina<99.5f) {
                var bar=new Rect(24,HudHeight-79,104,5);
                RectFill(bar,HudPaper);
                bar.width*=Mathf.Clamp01(model.stamina/100);
                RectFill(bar,green);
            }
            var focus=FocusedActor(out bool showReticle);
            if(showReticle&&Cursor.lockState==CursorLockMode.Locked){
                RectFill(new Rect(HudWidth*.5f-3,HudHeight*.5f-1,6,2),Color.white);
                RectFill(new Rect(HudWidth*.5f-1,HudHeight*.5f-3,2,6),Color.white);
            }
            int nearby=NearestRack();
            if(focus!=null)HudHint($"左键 / E  喝止 · {ActorHint(focus)}");
            else if(Vector3.Distance(player.position,racks[nearby].position)<4.2f)HudHint($"E  进入 {RushModel.RackNames[nearby]}");
            else if(Cursor.lockState!=CursorLockMode.Locked)HudHint("点击场景恢复环顾");
        }

        void DrawHandStatus(int hand,Rect rect) {
            string tails=null;
            Color bagColor=HudSage;
            foreach(var bag in model.held) {
                if(bag.hand!=hand)continue;
                if(tails==null){tails=bag.displayTail;bagColor=Art.BagColors[bag.platform];}
                else tails+=" / "+bag.displayTail;
            }
            Panel(rect,tails==null?HudPaper:HudSage);
            if(tails!=null) {
                Panel(new Rect(rect.x+7,rect.y+8,25,25),bagColor);
                DrawHudIcon("bag",new Rect(rect.x+10,rect.y+11,19,19),HudDark);
            } else DrawHudIcon("hand",new Rect(rect.x+9,rect.y+10,22,22),muted,hand==1);
            Text(new Rect(rect.x+38,rect.y+4,73,19),hand==0?"左手":"右手",small);
            Text(new Rect(rect.x+38,rect.y+21,83,20),tails??"空闲",small);
        }

        void HudHint(string hint) {
            float width=Mathf.Clamp(small.CalcSize(new GUIContent(hint)).x+34,164,600);
            var rect=new Rect((HudWidth-width)*.5f,HudHeight*.68f,width,33);
            Panel(rect,HudPaper);
            Text(rect,hint,hudCentered);
        }

        void HudNotice() {
            float width=Mathf.Clamp(small.CalcSize(new GUIContent(notice)).x+36,240,620);
            float y=HudWidth<1240?82:25;
            var rect=new Rect((HudWidth-width)*.5f,y,width,37);
            Panel(rect,HudSage);
            Text(rect,notice,hudCentered);
        }
    }
}
