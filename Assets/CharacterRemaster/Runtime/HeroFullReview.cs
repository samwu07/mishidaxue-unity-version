using System;
using System.IO;
using System.Collections;
using UnityEngine;
namespace Foraging.Character {
    public class HeroFullReview:MonoBehaviour {
        string output;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]static void Init(){if(!Debug.isDebugBuild)return;var a=Environment.GetCommandLineArgs();for(int i=0;i<a.Length-1;i++)if(a[i]=="-heroFullReview")new GameObject("Full protagonist still review").AddComponent<HeroFullReview>().output=a[i+1];}
        IEnumerator Photo(string name){yield return new WaitForEndOfFrame();var t=ScreenCapture.CaptureScreenshotAsTexture();File.WriteAllBytes(Path.Combine(output,name+".png"),t.EncodeToPNG());Destroy(t);}
        IEnumerator Start(){Directory.CreateDirectory(output);yield return null;yield return null;var g=FindFirstObjectByType<RushRuntime>();g.externalControl=true;g.CharacterNoHUD=true;g.help=true;g.CharacterBody.gameObject.SetActive(false);foreach(var h in g.CharacterHands)h.gameObject.SetActive(false);var config=Resources.Load<HeroResources>("HeroResources");var body=Instantiate(config.fullBody,new Vector3(0,.014f,2.8f),Quaternion.identity).GetComponent<HeroBodyRig>();body.Play("Idle");body.leftHand.PoseNow(.28f);body.rightHand.PoseNow(.28f);
            var fill=new GameObject("Portrait fill").AddComponent<Light>();fill.type=LightType.Directional;fill.intensity=.65f;fill.color=new Color(1,.92f,.83f);fill.transform.rotation=Quaternion.Euler(32,190,0);fill.shadows=LightShadows.None;
            var camera=g.view;camera.fieldOfView=28;var aim=body.transform.position+Vector3.up*.93f;
            foreach(string name in new[]{"front","side","back","three-quarter"}){var dir=name=="front"?Vector3.forward:name=="side"?Vector3.right:name=="back"?Vector3.back:new Vector3(.65f,0,.76f);camera.transform.position=aim+dir*4.4f;camera.transform.LookAt(aim);yield return new WaitForSeconds(.4f);yield return Photo(name);}
            camera.fieldOfView=30;camera.transform.position=body.transform.position+new Vector3(.30f,1.65f,1.15f);camera.transform.LookAt(body.transform.position+new Vector3(0,1.63f,0));yield return Photo("face");
            camera.fieldOfView=28;camera.transform.position=aim+new Vector3(2.5f,.1f,3.6f);camera.transform.LookAt(aim);body.Play("Carry");body.leftHand.PoseNow(.85f);body.rightHand.PoseNow(.85f);yield return new WaitForSeconds(.5f);yield return Photo("bent-arms");
            body.Play("Walk");yield return new WaitForSeconds(.23f);yield return Photo("walk-pose");body.Play("Run");yield return new WaitForSeconds(.2f);yield return Photo("run-pose");
            File.WriteAllText(Path.Combine(output,"complete.txt"),config.version+": 8 full-character still images; no video.");Application.Quit();
        }
    }
}
