using System;
using System.IO;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Foraging.OptionalView {
    public sealed class ThirdPersonReview : MonoBehaviour {
        string output; readonly List<string> checks=new List<string>();
        [Serializable] class Result { public bool passed;public string[] checks;public string gpu; }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)] static void Install(){
#if UNITY_EDITOR || FORAGING_CAMERA_TEST
            if(!Debug.isDebugBuild)return;
            var args=Environment.GetCommandLineArgs();int i=Array.IndexOf(args,"-thirdPersonReview");
            if(i>=0 && i+1<args.Length)new GameObject("Optional view verification").AddComponent<ThirdPersonReview>().output=args[i+1];
#endif
        }
        void Check(bool ok,string name){if(!ok){Debug.LogError("THIRD_PERSON_REVIEW_FAILED: "+name);Application.Quit(1);throw new Exception(name);}checks.Add(name);}
        IEnumerator Photo(string name){yield return new WaitForEndOfFrame();var texture=ScreenCapture.CaptureScreenshotAsTexture();File.WriteAllBytes(Path.Combine(output,name+".png"),texture.EncodeToPNG());Destroy(texture);}
        IEnumerator Start(){
            Directory.CreateDirectory(output);yield return null;yield return null;
            var g=FindFirstObjectByType<RushRuntime>();var c=g.GetComponent<OptionalThirdPerson>();
            g.externalControl=true;g.StartShift(false,true);g.CharacterNoHUD=true;g.Teleport(new Vector3(2.6f,.08f,4.2f));g.Look(180,12);
            yield return new WaitForEndOfFrame();
            Check(!c.Requested&&!c.Applied,"Default remains first person");
            var fp=g.view.transform.localPosition;
            c.SetRequested(true);yield return null;yield return new WaitForEndOfFrame();
            Check(c.Applied&&c.ActualDistance>1,"Third-person follows the actual player");
            foreach(var s in g.CharacterBody.surfaces){
                if(s.name.Contains("FP_"))Check(!s.gameObject.activeSelf,"First-person-only geometry remains disabled: "+s.name);
                else Check(s.gameObject.activeSelf&&s.shadowCastingMode==ShadowCastingMode.On,"Full body visible: "+s.name);
            }
            yield return Photo("01-third-person-idle");
            var facing = g.player.rotation;
            c.RotateOrbit(90f, 0f);
            yield return Photo("06-orbit-side");
            Vector3 offset = g.view.transform.position - c.OrbitTarget;
            Check(Mathf.Abs(Vector3.Dot(offset.normalized,g.player.forward))<.05f,"Camera reaches the side without rotating the player");
            float movementYaw=g.player.eulerAngles.y;
            var input=Vector2.up;
            c.ApplyMovement(ref input,ref movementYaw);
            Check(Mathf.Abs(Mathf.Abs(Mathf.DeltaAngle(g.player.eulerAngles.y,movementYaw))-90f)<.1f,
                "Forward movement follows the camera heading");
            c.RotateOrbit(90f, 0f);
            yield return Photo("07-orbit-front");
            offset=g.view.transform.position-c.OrbitTarget;
            Check(Vector3.Dot(offset.normalized,g.player.forward)>.95f&&Quaternion.Angle(facing,g.player.rotation)<.1f,
                "Camera reaches the character's front while the player keeps facing forward");
            Check(Vector3.Angle(g.view.transform.forward,-offset)<.1f,"Orbit remains centered on the full character");
            c.RotateOrbit(0f,35f);c.SetDistance(1.7f);
            yield return Photo("08-orbit-overhead");
            offset=g.view.transform.position-c.OrbitTarget;
            Check(offset.y>.9f&&Mathf.Abs(c.ActualDistance-1.7f)<.1f,"Orbit tilts and zooms independently");
            c.RotateOrbit(180f,-35f);c.SetDistance(2.65f);
            for(int i=0;i<20;i++){g.MovePlayer(Vector2.up,false,false,Time.deltaTime);yield return null;}
            yield return Photo("02-third-person-walk");
            for(int i=0;i<15;i++){g.MovePlayer(Vector2.up,true,false,Time.deltaTime);yield return null;}
            yield return Photo("03-third-person-run");
            g.OpenRack(0);yield return null;yield return new WaitForEndOfFrame();Check(!c.Applied&&c.Requested,"Rack temporarily suspends third person");
            var bag=g.model.GetBag(g.model.orders[0].bagId);g.OpenRack(bag.rack);g.ChooseHand(0);g.ChooseBag(bag);g.AttachFinger(1);g.AttachFinger(2);g.CloseRack();
            g.Teleport(new Vector3(2.6f,.08f,4.2f));g.Look(180,12);yield return new WaitForSeconds(.5f);yield return new WaitForEndOfFrame();
            Check(c.Applied&&g.model.held.Count>0,"Carrying works and third person resumes after rack");yield return Photo("04-third-person-carry");
            var pivot=c.OrbitTarget;var direction=(g.view.transform.position-pivot).normalized;
            var wall=GameObject.CreatePrimitive(PrimitiveType.Cube);wall.name="Temporary camera obstruction test";wall.transform.position=pivot+direction*.8f;wall.transform.localScale=Vector3.one*.45f;Physics.SyncTransforms();
            yield return null;yield return new WaitForEndOfFrame();Check(c.ActualDistance<.7f,"Camera retracts before solid obstruction");Destroy(wall);yield return null;
            c.SetRequested(false);g.Look(180,12);yield return null;yield return new WaitForEndOfFrame();
            Check(!c.Applied&&Vector3.Distance(g.view.transform.localPosition,fp)<.05f,"Switch restores original first-person pose");yield return Photo("05-first-person-restored");
            c.SetRequested(true);yield return null;yield return new WaitForEndOfFrame();c.enabled=false;
            Check(!c.Applied&&g.view.transform.localPosition.z<.1f,"Disabling module immediately restores original camera");
            Check(Array.Exists(g.CharacterBody.surfaces,s=>s.shadowCastingMode==ShadowCastingMode.ShadowsOnly),"Disabling module restores first-person surface visibility");
            var result=new Result{passed=true,checks=checks.ToArray(),gpu=SystemInfo.graphicsDeviceName};File.WriteAllText(Path.Combine(output,"verification.json"),JsonUtility.ToJson(result,true));Debug.Log("THIRD_PERSON_REVIEW_OK checks="+checks.Count);Application.Quit();
        }
    }
}
