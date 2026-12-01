using System;
using System.IO;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Foraging.Pickup {
    // Opt-in native-player checks and framebuffer recording, absent during ordinary play.
    public sealed class PickupNativeVerification : MonoBehaviour {
        string output;int frame;bool failed;
        readonly List<string> checks=new List<string>();
        [Serializable] class Result { public string engine,gpu,scope;public int frames;public bool passed;public string[] checks; }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Initialize(){var args=Environment.GetCommandLineArgs();for(int i=0;i<args.Length-1;i++)if(args[i]=="-verifyPickup"){var go=new GameObject("Pickup phase one native verification");DontDestroyOnLoad(go);go.AddComponent<PickupNativeVerification>().output=Path.GetFullPath(args[i+1]);break;}}
        void Check(bool valid,string name){checks.Add((valid?"PASS ":"FAIL ")+name);if(!valid){failed=true;Debug.LogError("PICKUP_FAIL "+name);}else Debug.Log("PICKUP_PASS "+name);}
        IEnumerator Start(){
            Directory.CreateDirectory(output);Application.targetFrameRate=24;QualitySettings.vSyncCount=0;Time.captureFramerate=24;
            var texture=new Texture2D(Screen.width,Screen.height,TextureFormat.RGB24,false);
            PickupDemoController demo=null;Vector3 start=Vector3.zero;
            for(frame=0;frame<624;frame++){
                if(frame==24)Check(FindFirstObjectByType<RushRuntime>()?.phase=="menu","startup preserves original menu");
                if(frame==48)SceneManager.LoadScene("PickupDemo");
                if(frame==64){demo=FindFirstObjectByType<PickupDemoController>();Check(demo!=null,"dedicated scene loads");if(!demo)break;demo.motor.externalControl=true;start=demo.motor.transform.position;
                    Check(!FindFirstObjectByType<RushRuntime>(),"orders timer actors and settlement runtime absent");
                    var bags=FindObjectsByType<PickupBagView>(FindObjectsSortMode.None);Check(bags.Length==6,"six independent shelf bags");
                    bool handles=true,supported=true;foreach(var bag in bags){handles&=bag.handles.Length==2&&bag.handles[0]!=bag.handles[1];var bounds=bag.GetComponent<BoxCollider>().bounds;supported&=Physics.Raycast(bounds.center,Vector3.down,bounds.extents.y+.012f);}
                    Check(handles,"twelve distinct connected handles");Check(supported,"all bag bottoms supported by shelves");Check(!demo.SetInspection(true),"cannot open rack from outside reach");
                }
                if(frame>=96&&frame<144)demo.motor.Step(Vector2.up,false,1f/24);
                if(frame==150){Check(demo.motor.transform.position.z>start.z+3,"first person forward movement");Check(demo.SetInspection(true),"nearby rack opens");Check(Cursor.visible&&demo.motor.suspended,"inspection releases cursor and suspends walking");}
                if(frame==215){
                    var bags=demo.rack.GetComponentsInChildren<PickupBagView>();var target=bags[1];var ray=new Ray(demo.motor.view.transform.position,target.transform.position-demo.motor.view.transform.position);
                    Check(demo.Select(ray)&&demo.selected==target,"actual bag collider ray selects correct bag");
                }
                if(frame==290){demo.SetInspection(false);Check(!demo.motor.suspended&&demo.selected==null,"rack exit clears selection and restores controls");}
                if(frame>=310&&frame<365)demo.motor.Step(Vector2.up,true,1f/24);
                if(frame==370)Check(demo.motor.transform.position.z<2.7f,"sprinting cannot pass through rack shelves");
                if(frame>=375&&frame<455)demo.motor.Step(Vector2.right,true,1f/24);
                if(frame==460){Check(demo.motor.transform.position.x<5.1f&&demo.motor.transform.position.x>4,"side wall collision stops sprint");demo.ReturnToMenu();}
                if(frame==485){Check(FindFirstObjectByType<RushRuntime>()?.phase=="menu","exit returns to original menu");Check(!FindFirstObjectByType<PickupMotor>()&&FindObjectsByType<PickupBagView>(FindObjectsSortMode.None).Length==0,"demo player bags colliders cleaned on exit");Check(Cursor.visible&&Cursor.lockState==CursorLockMode.None,"menu cursor released");}
                if(frame==520)SceneManager.LoadScene("PickupDemo");
                if(frame==540){demo=FindFirstObjectByType<PickupDemoController>();Check(demo!=null&&demo.selected==null&&!demo.inspecting,"second entry initializes clean state");demo.ReturnToMenu();}
                yield return new WaitForEndOfFrame();
                var captured=ScreenCapture.CaptureScreenshotAsTexture();
                if(captured){Destroy(texture);texture=captured;}
                if(frame==235){float light=0;for(int x=1;x<8;x++)for(int y=1;y<5;y++)light+=texture.GetPixel(texture.width*x/8,texture.height*y/5).grayscale;Check(light>1,"recorded framebuffer contains rendered scene");}
                File.WriteAllBytes(Path.Combine(output,frame.ToString("D5")+".jpg"),texture.EncodeToJPG(88));
                if(frame==30||frame==80||frame==145||frame==235||frame==365||frame==490)File.WriteAllBytes(Path.Combine(output,"stage1-"+frame+".png"),texture.EncodeToPNG());
            }
            var result=new Result{engine=Application.unityVersion,gpu=SystemInfo.graphicsDeviceName,scope="Phase one only. Automated native-player sequence; no hand attachment or carrying implemented.",frames=frame,passed=!failed&&frame==624,checks=checks.ToArray()};
            File.WriteAllText(Path.Combine(output,"verification.json"),JsonUtility.ToJson(result,true));Destroy(texture);Time.captureFramerate=0;Application.Quit(result.passed?0:2);
        }
    }
}
