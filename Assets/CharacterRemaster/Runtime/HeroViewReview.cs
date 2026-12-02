using System;
using System.IO;
using System.Linq;
using System.Collections;
using UnityEngine;
namespace Foraging.Character {
    public class HeroViewReview:MonoBehaviour {
        string output;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)] static void Init(){var a=Environment.GetCommandLineArgs();for(int i=0;i<a.Length-1;i++)if(a[i]=="-heroViews")new GameObject("Still image character review").AddComponent<HeroViewReview>().output=a[i+1];}
        IEnumerator Start(){Directory.CreateDirectory(output);yield return null;yield return null;var g=FindFirstObjectByType<RushRuntime>();g.externalControl=true;g.model.save=new Progress();g.selectedDifficulty=0;g.StartShift(false,true);g.help=false;g.CharacterNoHUD=true;g.view.fieldOfView=80;
            foreach(string mode in new[]{"idle","walk","run","carry-walk","carry-run"}){
                if(mode=="carry-walk"){var b=g.model.GetBag(g.model.orders[0].bagId);g.OpenRack(b.rack);g.ChooseHand(0);g.ChooseBag(b);g.AttachFinger(1);g.AttachFinger(2);g.CloseRack();}
                foreach(int angle in new[]{0,65,-40}){
                    g.Teleport(new Vector3(2.6f,.08f,4.2f));g.Look(180,angle);
                    for(int i=0;i<150;i++){g.MovePlayer(mode=="idle"?Vector2.zero:Vector2.up,mode.Contains("run"),false,Time.deltaTime);yield return null;}
                    yield return new WaitForEndOfFrame();var t=ScreenCapture.CaptureScreenshotAsTexture();File.WriteAllBytes(Path.Combine(output,mode+"-"+(angle==0?"forward":angle>0?"down":"up")+".png"),t.EncodeToPNG());Destroy(t);
                }
            }
            File.WriteAllText(Path.Combine(output,"complete.txt"),"15 still images captured; no video recording.");Application.Quit();
        }
    }
}
