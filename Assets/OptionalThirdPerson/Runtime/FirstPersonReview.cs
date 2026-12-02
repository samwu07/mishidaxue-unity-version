using System;
using System.IO;
using System.Collections;
using System.Text;
using UnityEngine;
using UnityEngine.Rendering;
using Foraging;
using Foraging.Character;

namespace Foraging.OptionalView {
    public sealed class FirstPersonReview : MonoBehaviour {
        string output;
        bool headShadowReview;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install(){
            var a=Environment.GetCommandLineArgs();int i=Array.IndexOf(a,"-firstPersonReview");
            bool shadow=Debug.isDebugBuild&&Array.IndexOf(a,"-headShadowReview")>=0;
            if(shadow)i=Array.IndexOf(a,"-headShadowReview");
            if(i<0||i+1>=a.Length)return;
            var review=new GameObject("First-person composition review").AddComponent<FirstPersonReview>();
            review.output=a[i+1];
            review.headShadowReview=shadow;
        }
        IEnumerator Photo(string name){
            yield return new WaitForEndOfFrame();
            var t=ScreenCapture.CaptureScreenshotAsTexture();
            File.WriteAllBytes(Path.Combine(output,name+".png"),t.EncodeToPNG());
            Destroy(t);
        }
        string BodyDiagnostics(RushRuntime g){
            var b=g.CharacterBody;var c=g.view;var sb=new StringBuilder();
            sb.AppendLine($"player={g.player.position} rot={g.player.eulerAngles} cameraLocal={c.transform.localPosition} pitch={c.transform.localEulerAngles.x}");
            sb.AppendLine($"bodyLocal={b.transform.localPosition} bodyWorld={b.transform.position} active={b.gameObject.activeInHierarchy} lookPitch={b.lookPitch} holding={b.holding} heldMask={b.heldMask} bagCount={g.model.held.Count} delivered={g.model.delivered}");
            sb.AppendLine($"leftWrist={b.leftHand.wrist.position} rightWrist={b.rightHand.wrist.position} bagCount={g.model.held.Count}");
            for(int h=0;h<g.CharacterHands.Length;h++){
                var hand=g.CharacterHands[h];sb.AppendLine($"viewHand{h}: parent={hand.transform.parent.name} local={hand.transform.localPosition} localRot={hand.transform.localEulerAngles} world={hand.transform.position}");
            }
            foreach(var r in b.surfaces){
                var p=r.bounds.center;var sp=c.WorldToScreenPoint(p);
                sb.AppendLine($"{r.name}: active={r.gameObject.activeInHierarchy} enabled={r.enabled} shadows={r.shadowCastingMode} bounds={r.bounds} screen={sp}");
            }
            return sb.ToString();
        }
        IEnumerator CaptureHeadShadow(RushRuntime game){
            var sun=FindObjectsByType<Light>(FindObjectsSortMode.None);
            var directional=Array.Find(sun,light=>light.type==LightType.Directional&&light.shadows!=LightShadows.None);
            var direction=Vector3.ProjectOnPlane(directional.transform.forward,Vector3.up);
            var yaw=Quaternion.LookRotation(direction).eulerAngles.y;
            game.Teleport(new Vector3(1.55f,.08f,4.6f));
            game.Look(yaw,65f);
            var head=Array.Find(game.CharacterBody.GetComponentsInChildren<MeshRenderer>(),r=>r.name=="Head shadow");
            yield return new WaitForSeconds(.3f);
            yield return Photo("01-current");
            var original=head.transform.localScale;
            head.transform.localScale=Vector3.zero;
            yield return null;
            yield return Photo("02-without-head");
            head.transform.localScale=original/1.45f;
            yield return null;
            yield return Photo("03-smaller");
            File.WriteAllText(Path.Combine(output,"diagnostics.txt"),
                $"yaw={yaw}; player={game.player.position}; head={head.bounds}; shader={head.sharedMaterial.shader.name}");
            Application.Quit();
        }
        IEnumerator Start(){
            Directory.CreateDirectory(output);
            yield return null;yield return null;
            var g=FindFirstObjectByType<RushRuntime>();
            g.externalControl=true;g.StartShift(false,true);g.CharacterNoHUD=true;
            if(headShadowReview){
                yield return CaptureHeadShadow(g);
                yield break;
            }
            g.Teleport(new Vector3(2.6f,.08f,4.2f));g.Look(180,4);
            yield return new WaitForSeconds(.3f);File.WriteAllText(Path.Combine(output,"01-level-empty-diagnostics.txt"),BodyDiagnostics(g));yield return Photo("01-level-empty");
            g.Look(180,50);
            yield return new WaitForSeconds(.3f);File.WriteAllText(Path.Combine(output,"02-down-empty-diagnostics.txt"),BodyDiagnostics(g));yield return Photo("02-down-empty");
            for(int i=0;i<20;i++){g.MovePlayer(Vector2.up,false,false,1f/30);yield return null;}
            File.WriteAllText(Path.Combine(output,"03-down-walking-diagnostics.txt"),BodyDiagnostics(g));yield return Photo("03-down-walking");
            g.Teleport(new Vector3(2.6f,.08f,4.2f));g.Look(180,4);
            var bag=g.model.GetBag(g.model.orders[0].bagId);
            g.OpenRack(bag.rack);yield return new WaitForSeconds(.3f);yield return Photo("04-rack-pickup");
            g.ChooseHand(0);g.ChooseBag(bag);g.AttachFinger(1);g.AttachFinger(2);g.CloseRack();
            g.Look(180,50);yield return new WaitForSeconds(.7f);File.WriteAllText(Path.Combine(output,"05-down-held-bag-diagnostics.txt"),BodyDiagnostics(g));yield return Photo("05-down-held-bag");
            g.Look(180,4);yield return new WaitForSeconds(.3f);File.WriteAllText(Path.Combine(output,"06-level-held-bag-diagnostics.txt"),BodyDiagnostics(g));yield return Photo("06-level-held-bag");
            g.Look(90,4);yield return new WaitForSeconds(.3f);yield return Photo("07-turn-held-bag");
            g.Teleport(new Vector3(0,.08f,4.8f));g.Look(180,4);yield return new WaitForSeconds(.3f);yield return Photo("08-delivery-approach");
            g.Teleport(new Vector3(0,.08f,7.4f));g.Look(180,4);yield return new WaitForSeconds(.18f);File.WriteAllText(Path.Combine(output,"09-delivery-diagnostics.txt"),BodyDiagnostics(g));yield return Photo("09-delivery-release");
            File.WriteAllText(Path.Combine(output,"complete.txt"),
                "First-person body, camera, hands, pickup and delivery stills captured in the running Unity player.");
            Application.Quit();
        }
    }
}
