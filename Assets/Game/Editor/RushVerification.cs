using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using Foraging;

public static class RushVerification {
    static List<string> results;
    static void Check(bool condition,string label){if(!condition)throw new Exception("RULE_FAILED "+label);results.Add(label);}
    public static void Verify() {
        results=new List<string>();
        for(int difficulty=0;difficulty<4;difficulty++)for(int seed=0;seed<40;seed++) {
            var m=new RushModel(null,seed);m.Start(difficulty);int count=m.clues.Count(x=>x);
            Check(difficulty==0?count==0:difficulty==1?count>=0&&count<=2:difficulty==2?count==3:count==4,$"difficulty {difficulty} clue counts seed {seed}");
            Check(m.bags.Select(b=>b.tail).Distinct().Count()==m.bags.Count,"unique complete bag tails");
            Check(m.orders.All(o=>o.app<2&&o.app>=0),"kraft clue orders use a searchable app");
            Check(m.bags.Where(b=>b.status=="rack").GroupBy(b=>new{b.rack,b.slot}).All(g=>g.Count()==1),"one bag per rack slot");
        }
        Check(RushModel.CanAttach(1,1)&&RushModel.CanAttach(1,3)&&!RushModel.CanAttach(0,4),"finger span <= two, same finger allowed");
        var game=new RushModel(null,9);game.Start(0);var target=game.GetBag(game.orders[0].bagId);
        Check(!game.Pickup(target,0,1,-1)&&game.held.Count==0,"one handle cannot pick up a bag");
        Check(game.Pickup(target,0,1,2),"two attached handles pick up bag");
        game.remaining=80;Check(game.Deliver()==1&&game.score==220&&game.cash==6&&game.remaining==88,"correct delivery score, fee and +8 seconds");
        var b=game.GetBag(game.orders[0].bagId);game.Pickup(b,0,1,1);game.Deliver();Check(game.score==495&&game.combo==2,"delivery combo multiplier 1.25");
        var wrong=game.bags.First(x=>x.status=="rack"&&x.orderId<0);game.Pickup(wrong,1,1,2);game.Deliver();Check(game.reputation==2&&game.combo==0,"wrong delivery reputation and combo");
        game.Start(3);game.Tick(30);Check(game.rain&&game.act==2,"rain starts at effective second 30");game.Tick(30);Check(game.act==3&&game.orders.Count==2,"two simultaneous orders at second 60");
        var held=game.GetBag(game.orders[0].bagId);game.Pickup(held,0,1,2);var held2=game.GetBag(game.orders[1].bagId);game.Pickup(held2,1,2,3);
        Check(!game.Pickup(game.bags.First(x=>x.status=="rack"),0,1,1)&&game.held.Count==2,"two-bag capacity");
        int prior=game.reputation;game.Return(held,2);Check(held.status=="rack"&&game.reputation==prior,"return bag preserves reputation and updates slot");
        game.Start(2);game.Bust();Check(game.cash==10&&game.score==260&&game.remaining==95,"thief bounty and +5 seconds");game.Shoo();Check(game.cash==15&&game.score==410,"cat shoo reward");
        game.Accuse();game.Accuse();game.Accuse();Check(game.settled&&game.grade=="D"&&game.reputation==0,"false accusations settle at zero reputation");
        game.Start(0);game.Tick(90);Check(game.grade=="D","zero deliveries cannot pass");
        game.Start(0);game.Pickup(game.GetBag(game.orders[0].bagId),0,1,2);game.Deliver();game.Tick(120);Check(game.grade!="D"&&game.FinalScore==580,"pass requires one delivery and adds reputation bonus");
        game.save.wallet=110;Check(game.Buy(0)&&game.Buy(1)&&game.Buy(2)&&game.Buy(3)&&game.save.wallet==4,"four upgrades exact prices");Check(!game.Buy(0),"upgrade cannot be bought twice");
        game.Start(0);float speed=game.MoveSpeed(1,true,true);Check(Mathf.Abs(speed-12.75f)<.01f,"shoes increase sprint speed 25 percent");
        game.MoveSpeed(3,true,true);Check(game.stamina==0&&game.sprintExhausted,"sprint exhausts stamina");game.MoveSpeed(.7f,false,false);Check(!game.sprintExhausted,"sprint recovery threshold 22");
        string saved=JsonUtility.ToJson(game.save);var restored=JsonUtility.FromJson<Progress>(saved);Check(restored.catTreats&&restored.wallet==4&&restored.bestScore>0,"save roundtrip preserves upgrades wallet and high score");
        game.Start(3);var stolen=game.GetBag(game.orders[0].bagId);stolen.status="stolen";var occupying=game.bags.First(x=>x.orderId<0);occupying.rack=stolen.rack;occupying.slot=stolen.slot;game.Bust(stolen);Check(game.bags.Where(x=>x.status=="rack").GroupBy(x=>new{x.rack,x.slot}).All(g=>g.Count()==1),"recovered bag uses a free slot when old slot has been refilled");
        Directory.CreateDirectory("Verification");File.WriteAllText("Verification/rules.txt",string.Join("\n",results));Debug.Log("FORAGING_RULES_PASSED "+results.Count);
    }
}
