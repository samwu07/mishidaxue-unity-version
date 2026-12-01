using System;
using System.IO;
using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace SunnyDorm {
    // Opt-in capture and smoke test for the actual Windows player. No effect in normal play.
    public class NativeCapture : MonoBehaviour {
        string output;
        bool failed;
        RenderTexture recordingTarget;
        void OnGUI() {
            if(recordingTarget)GUI.DrawTexture(new Rect(0,0,Screen.width,Screen.height),recordingTarget,ScaleMode.StretchToFill,false);
        }
        [Serializable] class Verification {
            public string engine, graphics, pipeline, timestamp;
            public bool forwardMovement, furnitureCollision, reset, lampToggle, daylightToggle;
            public int lightmaps, capturedFrames;
        }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Initialize() {
            var args=Environment.GetCommandLineArgs();
            for(int i=0;i<args.Length-1;i++)if(args[i]=="-tourCapture") {
                var go=new GameObject("Native player verification and capture");
                go.AddComponent<NativeCapture>().output=Path.GetFullPath(args[i+1]);break;
            }
        }
        IEnumerator Start() {
            Directory.CreateDirectory(output);
            QualitySettings.vSyncCount=0;Application.targetFrameRate=60;Time.captureFramerate=24;
            var walk=FindFirstObjectByType<DormWalk>();
            yield return null;yield return null;
            walk.ExternalControl=true;walk.HelpVisible=false;
            var result=new Verification{engine=Application.unityVersion,graphics=SystemInfo.graphicsDeviceName,pipeline=GraphicsSettings.currentRenderPipeline?.GetType().FullName,timestamp=DateTime.UtcNow.ToString("o"),lightmaps=LightmapSettings.lightmaps.Length};
            Vector3 start=walk.transform.position;
            for(int i=0;i<30;i++){walk.MoveStep(Vector2.up,1f/24);yield return null;}
            result.forwardMovement=Vector3.Distance(start,walk.transform.position)>.8f;
            walk.ResetView();
            recordingTarget=new RenderTexture(Screen.width,Screen.height,24,RenderTextureFormat.ARGB32);
            recordingTarget.name="Native Unity recording target";recordingTarget.Create();
            walk.view.targetTexture=recordingTarget;
            for(int i=0;i<100;i++){walk.MoveStep(Vector2.right,1f/24);yield return null;}
            result.furnitureCollision=walk.transform.position.x>-2.85f&&walk.transform.position.x<2.85f&&Mathf.Abs(walk.transform.position.x-start.x)<4;
            walk.ResetView();result.reset=Vector3.Distance(walk.transform.position,walk.spawn)<.05f;
            walk.ToggleLamps();result.lampToggle=!walk.LampsOn;walk.ToggleLamps();
            walk.ToggleDaylight();result.daylightToggle=!walk.DaylightOn;walk.ToggleDaylight();
            failed=!(result.forwardMovement&&result.furnitureCollision&&result.reset&&result.lampToggle&&result.daylightToggle);
            if(failed){File.WriteAllText(Path.Combine(output,"verification.json"),JsonUtility.ToJson(result,true));Debug.LogError("NATIVE_SMOKE_TEST_FAILED");Application.Quit(1);yield break;}
            Debug.Log("NATIVE_SMOKE_TEST_PASSED engine="+result.engine+" pipeline="+result.pipeline+" lightmaps="+result.lightmaps);
            walk.ResetView();
            // Let reflection probes and exposure settle before taking the first frame.
            for(int i=0;i<16;i++)yield return new WaitForEndOfFrame();
            var texture=new Texture2D(Screen.width,Screen.height,TextureFormat.RGB24,false);
            float yaw=walk.transform.eulerAngles.y;
            const int frames=24*28;
            for(int frame=0;frame<frames;frame++) {
                float t=frame/24f;
                float offset=0,pitch=1;
                if(t<3){}
                else if(t<6){walk.MoveStep(Vector2.up,1f/24,.6f);}
                else if(t<9){offset=Mathf.SmoothStep(0,43,(t-6)/3);pitch=Mathf.SmoothStep(1,-12,(t-6)/3);}
                else if(t<13){offset=Mathf.SmoothStep(43,-43,(t-9)/4);pitch=-12;}
                else if(t<16){offset=Mathf.SmoothStep(-43,0,(t-13)/3);pitch=Mathf.SmoothStep(-12,1,(t-13)/3);}
                else if(t<18){walk.MoveStep(Vector2.up,1f/24,.7f);}
                else if(t<21){offset=Mathf.SmoothStep(0,28,(t-18)/3);pitch=4;}
                else if(t<23){offset=28;pitch=4;}
                else if(t<26){offset=Mathf.SmoothStep(28,-28,(t-23)/3);pitch=4;}
                else {offset=Mathf.SmoothStep(-28,0,(t-26)/2);pitch=1;}
                walk.SetViewAngles(yaw+offset,pitch);
                if(frame==21*24)walk.ToggleDaylight();
                if(frame==23*24)walk.ToggleDaylight();
                yield return new WaitForEndOfFrame();
                RenderPipeline.SubmitRenderRequest(walk.view,new UniversalRenderPipeline.SingleCameraRequest{destination=recordingTarget});
                var previous=RenderTexture.active;RenderTexture.active=recordingTarget;
                texture.ReadPixels(new Rect(0,0,Screen.width,Screen.height),0,0,false);texture.Apply(false);
                RenderTexture.active=previous;
                if(frame==0) {
                    float luminance=0;for(int xx=1;xx<8;xx++)for(int yy=1;yy<5;yy++)luminance+=texture.GetPixel(Screen.width*xx/8,Screen.height*yy/5).grayscale;
                    if(luminance<.1f){Debug.LogError("NATIVE_CAPTURE_BLACK_FRAME");Application.Quit(2);yield break;}
                }
                File.WriteAllBytes(Path.Combine(output,frame.ToString("D5")+".jpg"),texture.EncodeToJPG(92));
            }
            result.capturedFrames=frames;
            File.WriteAllText(Path.Combine(output,"verification.json"),JsonUtility.ToJson(result,true));
            walk.view.targetTexture=null;recordingTarget.Release();Destroy(recordingTarget);
            Destroy(texture);Debug.Log("NATIVE_CAPTURE_COMPLETE frames="+frames);Time.captureFramerate=0;Application.Quit(0);
        }
    }
}
