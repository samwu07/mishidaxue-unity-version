using System;
using System.IO;
using System.Linq;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
namespace Foraging.Character {
    public class HeroAcceptance:MonoBehaviour {
        string output; readonly List<string> checks=new List<string>();RushRuntime game;int frame;
        [Serializable] class Report {public string unity,pipeline,gpu,version,captureMode;public int lightmaps,contacts,videoFrames,simulatedFrames;public string[] checks;}
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)] static void Init(){if(!Debug.isDebugBuild)return;var a=Environment.GetCommandLineArgs();for(int i=0;i<a.Length-1;i++)if(a[i]=="-heroAcceptance"){new GameObject("Character acceptance capture").AddComponent<HeroAcceptance>().output=Path.GetFullPath(a[i+1]);return;}}
        void Check(bool ok,string text){if(!ok){File.WriteAllText(Path.Combine(output,"failure.txt"),text);Debug.LogError("HERO_ACCEPTANCE_FAIL "+text);Application.Quit(2);throw new Exception(text);}checks.Add(text);Debug.Log("HERO_ACCEPTANCE_PASS "+text);}
        IEnumerator Photo(string name){yield return new WaitForEndOfFrame();var t=ScreenCapture.CaptureScreenshotAsTexture();Check(t!=null,"captured "+name);File.WriteAllBytes(Path.Combine(output,name+".png"),t.EncodeToPNG());Destroy(t);}
        IEnumerator Frames(int count,Action<int> action=null){for(int i=0;i<count;i++){action?.Invoke(i);yield return new WaitForEndOfFrame();frame++;}}
        IEnumerator Start(){Directory.CreateDirectory(output);yield return null;yield return null;
            game=FindFirstObjectByType<RushRuntime>();game.externalControl=true;game.verificationSavePath=Path.Combine(output,"test-save.json");game.model.save=new Progress();game.selectedDifficulty=0;game.StartShift(false,true);game.help=true;game.CharacterNoHUD=true;
            Time.captureFramerate=24;QualitySettings.vSyncCount=0;Application.targetFrameRate=60;
            var resources=Resources.Load<HeroResources>("HeroResources");var actor=Instantiate(resources.fullBody,new Vector3(0,.012f,2.8f),Quaternion.identity).GetComponent<HeroBodyRig>();actor.Play("Idle");game.CharacterBody.gameObject.SetActive(false);
            Check(actor.leftHand.handSkin.sharedMesh==game.CharacterHands[0].handSkin.sharedMesh&&actor.rightHand.handSkin.sharedMesh==game.CharacterHands[1].handSkin.sharedMesh,"body and FP use identical hand mesh assets");
            Check(game.controller.enabled,"player collision remains enabled");
            game.view.fieldOfView=33;var aim=actor.transform.position+Vector3.up*.93f;
            game.view.transform.position=aim+new Vector3(0,.03f,3.8f);game.view.transform.LookAt(aim);yield return new WaitForSeconds(.5f);yield return Photo("01-front");yield return Frames(24);
            game.view.transform.position=aim+new Vector3(3.8f,.03f,0);game.view.transform.LookAt(aim);yield return Photo("02-side");yield return Frames(24);
            game.view.transform.position=aim+new Vector3(0,.03f,-3.8f);game.view.transform.LookAt(aim);yield return Photo("03-back");yield return Frames(24);
            game.view.transform.position=aim+new Vector3(2.4f,.12f,3.0f);game.view.transform.LookAt(aim);yield return Photo("04-arms-relaxed");
            actor.Play("Carry");actor.leftHand.PoseNow(1);actor.rightHand.PoseNow(1);yield return new WaitForSeconds(.5f);yield return Photo("05-body-arms-bent");yield return Frames(36);Destroy(actor.gameObject);game.CharacterBody.gameObject.SetActive(true);
            game.Teleport(new Vector3(2.6f,.08f,3.2f));game.Look(180,10);game.view.fieldOfView=65;game.CharacterCaptureMode=true;game.CharacterPoseOverride=.1f;yield return new WaitForSeconds(.3f);yield return Photo("06-fp-both-relaxed");yield return Frames(24);
            game.CharacterHands[1].gameObject.SetActive(false);game.CharacterCaptureMode=false;
            // Close-ups preserve actual arm mounting; lens shift aims at each existing hand.
            game.CharacterCaptureMode=true;game.view.usePhysicalProperties=true;game.view.fieldOfView=42;game.view.lensShift=new Vector2(-.42f,0);yield return Photo("07-left-hand-close");
            game.view.lensShift=new Vector2(.42f,0);yield return Photo("08-right-hand-close");game.view.lensShift=Vector2.zero;game.view.usePhysicalProperties=false;game.view.fieldOfView=65;
            game.CharacterPoseOverride=1;yield return new WaitForSeconds(.4f);yield return Photo("09-fp-both-grip");yield return Frames(36);
            game.CharacterPoseOverride=-1;
            var target=game.model.GetBag(game.model.orders[0].bagId);var bags=new[]{target,game.model.bags.First(b=>b.id!=target.id&&b.status=="rack")};Check(bags.Length==2,"two rack bags available");
            // Exercise a real bag/bag collision before separating the two hands. Merely carrying
            // one bag per hand does not guarantee any contact, so a zero count was not a useful test.
            for(int h=0;h<2;h++){game.OpenRack(bags[h].rack);game.ChooseHand(0);Check(game.ChooseBag(bags[h]),"choose actual rack bag "+h);Check(game.AttachFinger(1)&&game.AttachFinger(2),"both real handles attached for bag "+h);game.CloseRack();}
            yield return Frames(36);
            game.OpenRack(bags[1].rack);game.ChooseBag(bags[1]);game.ChooseHand(1);game.AttachFinger(1);game.AttachFinger(2);game.CloseRack();
            game.Teleport(new Vector3(2.6f,.08f,3.2f));game.Look(180,10);game.view.fieldOfView=65;yield return new WaitForSeconds(1);
            Check(game.model.held.Count==2&&game.PhysicsContacts>0,"two held bags and real collision contact through original game logic");Check(FindObjectsByType<SpringJoint>(FindObjectsSortMode.None).Length==4,"four unchanged physical handle springs");
            foreach(var spring in FindObjectsByType<SpringJoint>(FindObjectsSortMode.None))Check(Mathf.Abs(spring.spring-68)<.01f&&Mathf.Abs(spring.damper-8.5f)<.01f&&spring.GetComponent<Collider>().enabled,"spring constants and bag collider preserved");
            yield return Photo("10-fp-two-bags");yield return Frames(48);
            Vector3 start=game.player.position;game.help=false;
            yield return Frames(30,i=>{game.Look(180,12);game.MovePlayer(Vector2.up,false,false,1f/24);});yield return Photo("11-fp-walking");
            yield return Frames(24,i=>{game.Look(0,12);game.MovePlayer(Vector2.up,true,false,1f/24);});yield return Photo("12-fp-running");
            yield return Frames(12,i=>game.MovePlayer(Vector2.zero,false,false,1f/24));yield return Photo("13-fp-stopping");
            Check(Vector3.Distance(start,game.player.position)>.1f,"actual CharacterController walk and sprint moved player");
            float floor=game.player.position.y;float maxHeight=floor;yield return Frames(12,i=>{game.MovePlayer(Vector2.zero,false,i==0,1f/24);maxHeight=Mathf.Max(maxHeight,game.player.position.y);});yield return Photo("14-fp-jump");Check(maxHeight>floor+.15f,"actual jump lifts CharacterController");
            game.help=true;game.CharacterNoHUD=false;yield return Photo("15-gameplay-hud");
            game.Teleport(new Vector3(0,.08f,7.4f));game.Look(0,12);yield return null;yield return null;Check(game.model.delivered>=1,"remastered hand carry completes actual order delivery");yield return Photo("16-delivery-release");yield return Frames(20);
            var report=new Report{unity=Application.unityVersion,pipeline=GraphicsSettings.currentRenderPipeline.GetType().FullName,gpu=SystemInfo.graphicsDeviceName,lightmaps=LightmapSettings.lightmaps.Length,contacts=game.PhysicsContacts,version=resources.version,captureMode="stills-only",videoFrames=0,simulatedFrames=frame,checks=checks.ToArray()};File.WriteAllText(Path.Combine(output,"acceptance.json"),JsonUtility.ToJson(report,true));Debug.Log("HERO_ACCEPTANCE_COMPLETE");Time.captureFramerate=0;Application.Quit(0);
        }
    }
}
