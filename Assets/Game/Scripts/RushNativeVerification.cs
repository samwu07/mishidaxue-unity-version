using System;
using System.IO;
using System.Linq;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Foraging {
    public class RushNativeVerification : MonoBehaviour {
        string output;
        readonly List<string> passed=new List<string>();
        [Serializable] class Result {public string unity,pipeline,gpu;public int frames,lightmaps,contacts;public string[] checks;}
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Initialize() {
            var args=Environment.GetCommandLineArgs();for(int i=0;i<args.Length-1;i++)if(args[i]=="-verifyCapture") {
                new GameObject("Native gameplay verification").AddComponent<RushNativeVerification>().output=Path.GetFullPath(args[i+1]);return;
            }
        }
        bool Check(bool value,string message) {
            if(value){passed.Add(message);Debug.Log("NATIVE_CHECK_PASS "+message);return true;}
            Debug.LogError("NATIVE_CHECK_FAIL "+message);File.WriteAllText(Path.Combine(output,"failure.txt"),message);Application.Quit(2);return false;
        }
        IEnumerator Start() {
            Directory.CreateDirectory(output);yield return null;yield return null;
            var game=FindFirstObjectByType<RushRuntime>();game.externalControl=true;game.verificationSavePath=Path.Combine(output,"test-save.json");game.model.save=new Progress();UnityEngine.Random.InitState(20261201);
            game.selectedDifficulty=0;game.StartShift(false,true);yield return null;
            var target=game.model.GetBag(game.model.orders[0].bagId);
            game.OpenRack(target.rack);game.ChooseHand(0);Check(game.ChooseBag(target),"select bag after selecting hand");
            Check(game.AttachFinger(1)&&game.model.held.Count==0,"first handle does not pick up bag");
            Check(!game.AttachFinger(4)&&game.model.held.Count==0,"reject more-than-two-finger span");
            Check(game.AttachFinger(2)&&game.model.held.Count==1,"second handle completes pickup");yield return null;
            var extra=game.model.bags.First(b=>b.status=="rack"&&b.orderId<0&&b.rack==target.rack);
            game.ChooseBag(extra);game.AttachFinger(1);game.AttachFinger(2);yield return null;
            Check(game.model.held.Count==2,"two actual held bags");
            for(int i=0;i<24;i++)yield return new WaitForEndOfFrame();
            Check(FindObjectsByType<SpringJoint>(FindObjectsSortMode.None).Length==4,"four physical handle constraints");
            Check(game.PhysicsContacts>0,"held bags have actual collision contacts");
            Check(Mathf.Abs(game.Pressure(0).Sum()-game.model.held.Sum(b=>b.weight))<.001f,"finger pressure adds independent half-handle loads");
            game.ChooseBag(target);game.ChooseHand(1);game.AttachFinger(3);game.AttachFinger(4);yield return null;
            Check(target.hand==1&&target.fingerA==3&&target.fingerB==4,"rehang changes hand and preserves individual finger mounts");
            game.model.Return(extra,target.rack);game.CloseRack();game.Teleport(new Vector3(0,.08f,7.4f));yield return null;yield return null;
            Check(game.model.delivered==1&&game.model.cash==6,"native delivery area completes order");
            int thief=game.SpawnActorForVerification(true);game.BustActorById(thief);Check(game.model.caught==1,"thief catch feeds gameplay rewards");
            int student=game.SpawnActorForVerification(false);game.BustActorById(student);Check(game.model.reputation==2,"ordinary student accusation loses reputation");
            int cat=game.SpawnActorForVerification(false,true);game.BustActorById(cat);Check(game.model.catShooed==1,"cat shoo rewards");
            game.selectedDifficulty=2;game.StartShift(false,true);game.model.save.catTreats=true;
            game.SpawnActorForVerification(true);yield return new WaitForSeconds(2.5f);
            Check(game.model.caught>=1,"guard cat autonomously catches a thief");game.model.save.catTreats=false;
            game.StartShift(false,false);game.StartPlaying();Check(game.phase=="playing"&&game.model.elapsed<.01f,"opening skip hands control to timed gameplay");
            game.selectedDifficulty=2;
            for(int attempt=0;attempt<20;attempt++){game.StartShift(false,false);if(game.model.orders[0].needPhone)break;}
            target=game.model.GetBag(game.model.orders[0].bagId);Check(game.model.orders[0].needPhone,"clue-only order has searchable app");
            yield return new WaitForEndOfFrame();yield return null;
            // Record the actual visible native game, including Unity IMGUI phone/rack/shop UI.
            Time.captureFramerate=24;QualitySettings.vSyncCount=0;Application.targetFrameRate=60;
            int total=48*24;
            int captured=0;bool bought=false;Vector3 walkGoal=Vector3.zero;
            for(int frame=0;frame<total;frame++) {
                float t=frame/24f;
                if(frame==14*24){game.SetPhone(true);game.EnterApp(0);}
                if(frame==17*24){game.EnterApp(game.model.orders[0].app+1);}
                if(frame==18*24){game.advert=false;game.phoneOrder=game.model.orders[0].id;}
                if(frame==21*24) {
                    foreach(int id in game.SuspiciousIds)game.BustActorById(id);
                    game.SetPhone(false);target=game.model.GetBag(game.model.orders[0].bagId);
                    if(target.status=="stolen")game.model.Bust(target);
                    game.Teleport(game.racks[target.rack].TransformPoint(new Vector3(0,.08f,2.7f)));game.OpenRack(target.rack);
                }
                if(frame==22*24)game.ChooseHand(0);
                if(frame==23*24)game.ChooseBag(target);
                if(frame==24*24)game.AttachFinger(1);
                if(frame==25*24)game.AttachFinger(2);
                if(frame==27*24){game.CloseRack();walkGoal=new Vector3(0,.08f,3.5f);}
                if(t>=27&&t<30&&game.model.held.Count>0){game.Look(180+Mathf.Sin((t-27)*Mathf.PI*2/3)*26,12);game.MovePlayer(Vector2.zero,false,false,1f/24);}
                if(t>=30&&t<35&&game.model.held.Count>0) {
                    if(Vector3.Distance(new Vector3(game.player.position.x,0,game.player.position.z),new Vector3(walkGoal.x,0,walkGoal.z))<.5f)walkGoal=new Vector3(0,.08f,7.4f);
                    Vector3 direction=walkGoal-game.player.position;direction.y=0;
                    game.Look(Quaternion.LookRotation(direction).eulerAngles.y,5);game.MovePlayer(Vector2.up,t>32,false,1f/24);
                }
                if(frame==35*24) {
                    if(!Check(game.model.delivered>=1,"recorded movement delivers the mounted order"))yield break;
                    int id=game.SpawnActorForVerification(true);game.BustActorById(id);
                    id=game.SpawnActorForVerification(false,true);game.BustActorById(id);
                    game.model.Tick(Mathf.Min(60-game.model.elapsed,game.model.remaining-1));
                    Check(game.model.rain&&game.model.orders.Count==2,"native rain and act-three double orders");
                    game.model.Tick(game.model.remaining+.1f);
                }
                if(frame==39*24){bought=game.model.Buy(0);game.Save();Check(bought&&game.model.save.shoes&&JsonUtility.FromJson<Progress>(File.ReadAllText(game.verificationSavePath)).shoes,"settlement shop purchase saved");}
                yield return new WaitForEndOfFrame();
                var texture=ScreenCapture.CaptureScreenshotAsTexture();
                if(!texture){Debug.LogError("SCREENSHOT_NULL");Application.Quit(3);yield break;}
                if(frame==0) {
                    float brightness=0;for(int x=1;x<8;x++)for(int y=1;y<5;y++)brightness+=texture.GetPixel(texture.width*x/8,texture.height*y/5).grayscale;
                    if(!Check(brightness>.1f,"native framebuffer is not black")){Destroy(texture);yield break;}
                }
                File.WriteAllBytes(Path.Combine(output,frame.ToString("D5")+".jpg"),texture.EncodeToJPG(90));Destroy(texture);captured++;
            }
            var result=new Result{unity=Application.unityVersion,pipeline=GraphicsSettings.currentRenderPipeline.GetType().FullName,gpu=SystemInfo.graphicsDeviceName,frames=captured,lightmaps=LightmapSettings.lightmaps.Length,contacts=game.PhysicsContacts,checks=passed.ToArray()};
            File.WriteAllText(Path.Combine(output,"native-verification.json"),JsonUtility.ToJson(result,true));
            Debug.Log("FORAGING_NATIVE_CAPTURE_COMPLETE "+captured);Time.captureFramerate=0;Application.Quit(0);
        }
    }
}
