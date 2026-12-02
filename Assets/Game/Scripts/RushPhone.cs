using System.Collections.Generic;
using UnityEngine;

namespace Foraging {
    public partial class RushRuntime {
        // The app IDs for the chat and two delivery platforms are shared with the native replay.
        const int PhoneHome=-1,PhoneChat=0,PhoneYellow=1,PhoneBlue=2,PhoneOrders=3,PhoneWeather=4,PhoneSettings=5;
        readonly HashSet<int> viewedOrders=new HashSet<int>();
        Vector2 phoneScroll;
        static readonly Color PhoneShell=Art.C("#293630"),PhoneScreen=Art.C("#F7F4EA"),PhoneGold=Art.C("#F3DFAD"),PhoneRose=Art.C("#EFDED7");
        static readonly string[] AppTitles={"好友群","小黄外卖","小蓝外卖","订单","天气","设置"};
        static readonly string[] AppIcons={"chat","bag","bag","orders","sun","settings"};
        static readonly int[] HomeApps={PhoneOrders,PhoneChat,PhoneWeather,PhoneSettings,PhoneYellow,PhoneBlue};

        void ResetPhonePage(int app){phoneApp=app;phoneOrder=-1;phoneScroll=Vector2.zero;}

        void PhoneUI() {
            var previousEnabled=GUI.enabled;
            GUI.enabled=previousEnabled&&!advert&&!classroom&&!help;
            float y=HudHeight-780;
            Panel(new Rect(30,y+6,396,752),new Color(0,0,0,.24f));
            Panel(new Rect(24,y,396,752),PhoneShell);
            Panel(new Rect(32,y+8,380,736),PhoneScreen);
            GUI.BeginGroup(new Rect(40,y+16,364,720));
            Text(new Rect(10,6,140,24),"梅园校园网",small);
            RectFill(new Rect(164,11,36,4),PhoneShell);
            DrawHudIcon("signal",new Rect(300,5,19,19),HudDark);
            DrawHudIcon("battery",new Rect(329,5,24,19),HudDark);
            RectFill(new Rect(8,35,348,1),Art.C("#DADDD0"));
            if(phoneApp==PhoneHome)DrawPhoneHome();
            else DrawPhoneApp();
            RectFill(new Rect(138,706,88,4),PhoneShell);
            GUI.EndGroup();
            GUI.enabled=previousEnabled;
        }

        void DrawPhoneHome() {
            Text(new Rect(12,52,216,42),"我的手机",title);
            if(Button(new Rect(260,56,94,36),"收起",false,true,true))SetPhone(false);

            Panel(new Rect(10,108,344,134),HudSage);
            DrawHudIcon(model.rain?"rain":"sun",new Rect(288,127,42,42),HudDark);
            Text(new Rect(27,125,230,25),$"午高峰  ·  第 {model.save.shiftIndex+1} 班",small);
            Text(new Rect(26,154,255,40),WeatherName,heading);
            Text(new Rect(27,203,290,26),$"{model.orders.Count} 单待配送    ·    已送达 {model.delivered}",hudEmphasis);

            for(int i=0;i<HomeApps.Length;i++) {
                int app=HomeApps[i];
                float x=13+(i%3)*115,y=270+(i/3)*133;
                var tile=new Rect(x,y,106,114);
                Color tint=app==PhoneYellow?PhoneGold:app==PhoneBlue||app==PhoneWeather?HudBlue:app==PhoneChat?PhoneRose:HudSage;
                if(tile.Contains(Event.current.mousePosition))Panel(tile,Color.white);
                Panel(new Rect(x+20,y+7,66,66),tint);
                DrawHudIcon(AppIcons[app],new Rect(x+35,y+22,36,36),HudDark);
                Text(new Rect(x,y+78,106,28),AppTitles[app],hudKey);
                if(GUI.Button(tile,EmptyContent,hudIconButton))EnterApp(app);
            }
            Text(new Rect(12,655,340,35),"Tab 收起手机  ·  查单时班次继续计时",hudCentered);
        }

        void DrawPhoneApp() {
            int app=phoneApp;
            if(Button(new Rect(10,54,70,36),"返回",false,true,true)){EnterApp(PhoneHome);return;}
            Text(new Rect(94,53,256,43),AppTitles[app],heading);
            if(app==PhoneWeather){DrawWeather();return;}
            if(app==PhoneSettings){DrawPhoneSettings();return;}

            bool platform=app==PhoneYellow||app==PhoneBlue;
            float contentHeight=8;
            int count=0;
            foreach(var order in model.orders) {
                var bag=model.GetBag(order.bagId);
                if(bag==null||(platform&&order.app!=app-PhoneYellow))continue;
                contentHeight+=PhoneRowHeight(app,order,bag)+10;
                count++;
            }
            if(count==0) {
                Text(new Rect(15,115,334,90),app==PhoneChat?"暂时没有新的好友消息。":"当前没有待配送订单。",label);
                return;
            }
            Vector2 scroll=GUI.BeginScrollView(new Rect(10,105,350,587),phoneScroll,new Rect(0,0,324,contentHeight));
            float y=4;
            int openOrder=-1;
            int platformLink=-1;
            foreach(var order in model.orders) {
                var bag=model.GetBag(order.bagId);
                if(bag==null||(platform&&order.app!=app-PhoneYellow))continue;
                float height=PhoneRowHeight(app,order,bag);
                Panel(new Rect(0,y,323,height),Color.white);
                if(app==PhoneChat) {
                    Text(new Rect(13,y+11,297,27),RushModel.Senders[order.sender],hudEmphasis);
                    Text(new Rect(13,y+43,297,height-49),model.Chat(order),label);
                } else if(platform) {
                    if(Button(new Rect(9,y+8,305,51),$"{RushModel.Senders[order.sender]} · {RushModel.FoodNames[bag.food]}",phoneOrder==order.id,true,true))openOrder=order.id;
                    if(phoneOrder==order.id)DrawPickupDetails(bag,y+67);
                } else {
                    Text(new Rect(13,y+10,295,27),RushModel.FoodNames[bag.food],hudEmphasis);
                    Text(new Rect(13,y+40,295,23),$"{RushModel.Senders[order.sender]}  ·  {DeliveryState(bag)}",small);
                    if(HasPickupDetails(order))DrawPickupDetails(bag,y+70);
                    else if(Button(new Rect(12,y+72,298,42),$"前往{RushModel.AppNames[order.app]}查取餐信息",true,true,true))platformLink=order.app+PhoneYellow;
                }
                y+=height+10;
            }
            GUI.EndScrollView();
            phoneScroll=scroll;
            if(platformLink>=0)EnterApp(platformLink);
            if(openOrder>=0) {
                phoneOrder=phoneOrder==openOrder?-1:openOrder;
                if(phoneOrder>=0)viewedOrders.Add(phoneOrder);
            }
        }

        bool HasPickupDetails(Order order)=>!order.needPhone||viewedOrders.Contains(order.id);

        float PhoneRowHeight(int app,Order order,Bag bag) {
            if(app==PhoneChat)return 53+label.CalcHeight(new GUIContent(model.Chat(order)),297);
            if(app==PhoneOrders)return HasPickupDetails(order)?219:127;
            return phoneOrder==order.id?217:67;
        }

        void DrawPickupDetails(Bag bag,float y) {
            RectFill(new Rect(13,y-5,297,1),HudSage);
            string location=bag.status=="held"?"已离架，前往宿舍交餐区":bag.status=="stolen"?"已离架，需追回外卖":$"{RushModel.RackNames[bag.rack]}  ·  {bag.slot+1} 号位";
            Text(new Rect(13,y+8,295,27),location,hudEmphasis);
            Text(new Rect(13,y+40,295,27),$"尾号 {bag.tail}  ·  {RushModel.PlatformNames[bag.platform]}",label);
            Text(new Rect(13,y+73,295,64),$"{RushModel.Shops[bag.food]}  ·  {RushModel.Stickers[bag.sticker]}\n备注：{RushModel.Notes[bag.note]}",small);
        }

        static string DeliveryState(Bag bag) {
            if(bag.status=="held")return bag.hand==0?"配送中 · 左手":"配送中 · 右手";
            if(bag.status=="stolen")return "外卖被拿走";
            return "待取餐";
        }

        void DrawWeather() {
            Panel(new Rect(10,106,344,169),model.rain?HudBlue:HudSage);
            DrawHudIcon(model.rain?"rain":"sun",new Rect(273,132,56,56),HudDark);
            Text(new Rect(26,123,225,28),"梅园校园 · 当前天气",small);
            Text(new Rect(25,155,225,55),WeatherName,title);
            Text(new Rect(26,224,295,30),$"班次阶段  ·  {ShiftStage}",hudEmphasis);
            Text(new Rect(14,298,334,65),"当前班次还剩 "+Mathf.CeilToInt(model.remaining)+" 秒",label);
        }

        void DrawPhoneSettings() {
            Panel(new Rect(10,106,344,112),Color.white);
            Text(new Rect(24,121,140,32),"全屏显示",hudEmphasis);
            Text(new Rect(25,164,120,23),"快捷键 F11",small);
            if(Button(new Rect(231,141,107,43),Screen.fullScreen?"已开启":"已关闭",Screen.fullScreen,true,true))Screen.fullScreen=!Screen.fullScreen;
            if(Button(new Rect(10,234,344,54),"操作帮助",false,true,true))help=true;
        }
    }
}
