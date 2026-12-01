from pathlib import Path
from PIL import Image, ImageDraw, ImageFont
import json, hashlib, zipfile, shutil, html, subprocess

P=Path(__file__).resolve().parents[1]
D=P/'CharacterRemasterDelivery'
A=D/'Acceptance'
R=D/'Regression'
def sha(p):return hashlib.sha256(p.read_bytes()).hexdigest()
def zip_tree(source,destination):
    with zipfile.ZipFile(destination,'w',zipfile.ZIP_DEFLATED,compresslevel=5) as z:
        for p in source.rglob('*'):
            if p.is_file():z.write(p,p.relative_to(source))
def main():
    validation=json.loads((D/'model-validation.json').read_text())
    acceptance=json.loads((A/'acceptance.json').read_text())
    regression=json.loads((R/'native-verification.json').read_text())
    assert regression['frames']==1152 and acceptance['videoFrames']>=300
    assert 'actual jump lifts CharacterController' in acceptance['checks']
    assert 'remastered hand carry completes actual order delivery' in acceptance['checks']
    log=(P/'hero-build-release.log').read_text(errors='replace')
    assert 'HERO_WINDOWS_BUILD_OK' in log and 'FORAGING_RULES_PASSED 662' in log
    assert (A/'acceptance.json').stat().st_mtime>(P/'Builds/CharacterRemaster/ForagingUniversity_Data/Managed/Assembly-CSharp.dll').stat().st_mtime
    subprocess.run(['python',str(P/'Tools/preserve_dorm.py'),'--check'],check=True)
    encoder=P.parent/'tools/video-encoder/imageio_ffmpeg/binaries/ffmpeg-win-x86_64-v9.0.2.exe'
    for source,name in [(A/'frames','Hero-Unity-Review.mp4'),(R,'Hero-Gameplay-Regression.mp4')]:
        subprocess.run([str(encoder),'-hide_banner','-loglevel','error','-y','-framerate','24','-i',str(source/'%05d.jpg'),'-an','-c:v','libx264','-preset','fast','-crf','19','-pix_fmt','yuv420p','-movflags','+faststart',str(D/name)],check=True)
    before=D/'Before'/'old-first-person.jpg';shutil.copy2(P/'Recordings/frames/00620.jpg',before)
    shutil.copy2(R/'00620.jpg',D/'after-first-person.jpg')
    font=ImageFont.truetype('C:/Windows/Fonts/msyh.ttc',24)
    canvas=Image.new('RGB',(1500,850),'#f5f0e5');draw=ImageDraw.Draw(canvas)
    for i,(f,label) in enumerate([('01-front','正面'),('02-side','侧面'),('03-back','背面')]):
        im=Image.open(A/(f+'.png')).convert('RGB').crop((550,55,1050,845));canvas.paste(im,(i*500,55));draw.text((i*500+20,12),label,fill='#36463b',font=font)
    canvas.save(D/'主角三视图-实机.png')
    comp=Image.new('RGB',(1600,960),'#f5f0e5');dr=ImageDraw.Draw(comp)
    for i,(f,label) in enumerate([(before,'修改前：分块手掌和分段手指'),(D/'after-first-person.jpg','修改后：连续蒙皮手掌、独立关节、统一袖口')]):
        im=Image.open(f).convert('RGB').resize((800,450),Image.Resampling.LANCZOS);comp.paste(im,(i*800,55));dr.text((i*800+15,15),label,fill='#36463b',font=font)
    # A second row shows actual close-ups without changing the rendered image content.
    for i,f in enumerate(['07-left-hand-close','08-right-hand-close']):comp.paste(Image.open(A/(f+'.png')).convert('RGB').resize((800,450),Image.Resampling.LANCZOS),(i*800,510))
    comp.save(D/'手部前后对比.png')
    captions=['主角完整正面','主角完整侧面','主角完整背面','双手自然下垂','双臂弯曲与抓握','第一人称双手放松','左手近距离','右手近距离','第一人称双手弯曲','双手真实物理挂袋','实际行走','实际奔跑','急停','实际跳跃','带原游戏界面的状态','正确订单交餐与释放']
    shots=sorted(A.glob('*.png'))
    assert len(shots)==16
    readme=f'''觅食大学 · 主角重制交付候选版
版本：{validation['version']}；引擎：Unity {acceptance['unity']} / URP 17.3。

运行：解压“觅食大学-主角重制-Windows.zip”，双击 ForagingUniversity.exe。
当前工程运行场景：Assets/CharacterRemaster/Scenes/ForagingHero.unity。
原宿舍工程与原可运行游戏包保留；本次独立输出 Builds/CharacterRemaster。

模型资源：Hero-Unity6-URP.unitypackage。
源码补丁 Hero-Source-Patch.zip 用于当前觅食大学工程，不是独立完整工程；独立复用角色请导入上述 unitypackage。
在安装了 URP 的 Unity 6 工程导入；包含全身、左右第一人称手臂、蒙皮网格、材质、Generic Avatar、动画和三个独立角色脚本。验收脚本不随独立角色包导出，避免依赖整个游戏。
主要 Prefab：Assets/CharacterRemaster/GeneratedV7/HeroFullBody.prefab、HeroFPLeftArm.prefab、HeroFPRightArm.prefab。
全身 {validation['fullBodyTriangles']} 三角面；左右手分别 {validation['leftHandTriangles']} / {validation['rightHandTriangles']} 三角面；渲染器去重骨骼 {validation['bones']} 根。
每只手 15 个独立关节、5 个提手根部挂点。全身和第一人称直接共享同一手部网格与材质，没有另换写实手模。
连续手掌与五指通过连通性检查；全部蒙皮权重归一化、绑定姿态及骨骼引用检查通过。握拳边长比例的95分位数为 {validation['leftGrip95Stretch']:.3f} / {validation['rightGrip95Stretch']:.3f}；这是数值检查，不等于所有极限姿态都无变形。

设计：自然青年比例、深棕短发、鼠尾草绿连帽外套、浅色内搭、米色工装裤、白色蓝灰运动鞋。未添加背包、斜挎包或肩带。
重建了连续的衣身/肩袖、裤裆/裤腿、手掌/拇指根部/五指，非单纯换材质。
生成并保存可编辑 Unity 网格资源；运行时不重新生成角色网格。

骨骼与动画：使用 Generic 骨架，不是已完成 Humanoid 重定向的外购人物。包含 Idle/Walk/Run/Jump/Turn/Stop/Reach/Carry/Deliver，以及左右手 Relax/Reach/Grip。
移动速度和转向驱动全身动画；取餐/持有/交餐驱动对应视觉状态；第一人称独立关节根据实际提手占用弯曲，非承重手指自然微弯。左右手臂增加轻微步行起伏及交餐释放动作。
正常第一人称仅绘制自己的手臂，全身投射角色阴影以避免头部遮挡相机。三视图与双臂弯曲图是在实际游戏场景中加入同一个全身 Prefab 实例拍摄。
镜头正常站立眼高由原来的1.92米校准为1.67米，匹配角色眼部；货架镜头、玩家碰撞体、移动数值、输入、取餐状态机及订单结算未改。

物理保留：外卖 Rigidbody、袋体碰撞、双 SpringJoint、阻尼、弹簧系数和原来的碰撞过滤均沿用。只将原指根坐标适配到新骨骼挂点。未新增关闭碰撞或瞬移袋体来掩盖模型问题的处理；旧代码已有的超距复位保持原样。

实际运行验收：{len(acceptance['checks'])} 条检查通过，16张1600×900原生截图，含完整三视图、放松、弯曲、双手近景、双手挂袋、行走、奔跑、急停、跳跃、带HUD画面与交餐释放。
原规则验证：662条断言通过。原生玩法回归：{len(regression['checks'])}项通过，1152帧/48秒录制，真实外卖碰撞接触 {regression['contacts']} 次，4张原场景光照贴图保留。
验收设备：{acceptance['gpu']}。
视频 Hero-Unity-Review.mp4 为角色验收；Hero-Gameplay-Regression.mp4 为48秒原玩法回归。均为原生游戏截图序列编码，无配音。
报告：model-validation.json、Acceptance/acceptance.json、Regression/native-verification.json；文件列表及SHA256见 changed-files.json 和 release.json。

修改前后：Before/old-first-person.jpg 和 after-first-person.jpg 取自原版/重制版同一回归流程的第620帧；不是全身模型前后对比，因为审计时原版没有完整主角骨架，只有影子几何体与独立拼装手模。手部前后对比.png是截图排版，未重绘截图。

尚未解决/待确认：
1. 原项目开场只有摄像机巡游；完整的起床、下高架床和出门角色表演尚未制作，已单独向你确认范围。本版保留原开场与跳过流程，不能把它算作已完成的人物起床动画。
2. 本版属于可运行的风格化角色候选稿，头发、脸部与服装褶皱的美术精细度仍低于参考图；需要以实机图确认审美，不能称为完全达到参考图品质。
3. 动画为手工曲线的基础动作，尚无逐物体手指接触IK、布料模拟和极限姿态修形。提手保持原项目线条式表现，粗细较明显；多袋挤压时仍可见原玩法允许的物理摆动。
4. 已检验当前取餐和移动流程，未覆盖所有速度/镜头/手指组合与所有硬件性能。没有伪称已完成所有组合的无穿模认证。

回退：Before内保留修改前RushCarry、RushRuntime、CampusBuilder和原场景，以及原可运行版压缩包。生成过程各迭代资源保留在工程中，最终配置只引用GeneratedV7。
'''
    (D/'交付说明与未解决问题.txt').write_text(readme,encoding='utf-8-sig')
    cards=''.join(f'<figure><a href="Acceptance/{p.name}"><img loading="lazy" src="Acceptance/{p.name}"></a><figcaption>{i+1:02d} · {captions[i]}</figcaption></figure>' for i,p in enumerate(shots))
    page='''<!doctype html><html lang="zh-CN"><meta charset="utf-8"><meta name="viewport" content="width=device-width"><title>觅食大学 · 主角实机验收</title><style>body{margin:0;background:#f4f0e6;color:#34443c;font:17px/1.7 system-ui}main{max-width:1400px;margin:auto;padding:36px}h1{font-size:30px}section{display:grid;grid-template-columns:repeat(auto-fit,minmax(500px,1fr));gap:20px}figure{margin:0;background:#fffaf0;padding:12px;border-radius:12px}img,video{width:100%;border-radius:8px}figcaption{padding:8px}pre{white-space:pre-wrap;font:15px/1.8 system-ui;background:#fffaf0;padding:24px}a{color:#38745b}</style><main><h1>觅食大学 · 主角实机验收候选版</h1><p>Unity 6 URP 原生游戏画面。开场人物表演与美术精细度的剩余问题在下方明确列出。</p><video controls src="Hero-Unity-Review.mp4"></video><p><a href="Hero-Unity6-URP.unitypackage">Unity 角色包</a> · <a href="觅食大学-主角重制-Windows.zip">可运行游戏</a> · <a href="Hero-Gameplay-Regression.mp4">48秒玩法回归</a></p><section>'''+cards+'</section><h2>前后对比</h2><img src="手部前后对比.png"><h2>交付与剩余问题</h2><pre>'+html.escape(readme)+'</pre></main></html>'
    (D/'实机验收.html').write_text(page,encoding='utf-8')
    modified=[P/'Assets/Game/Scripts/RushCarry.cs',P/'Assets/Game/Scripts/RushRuntime.cs',P/'Assets/Game/Scripts/RushUI.cs',P/'Packages/manifest.json',P/'Packages/packages-lock.json',P/'ProjectSettings/EditorBuildSettings.asset']
    added=list((P/'Assets/CharacterRemaster').rglob('*'))
    manifest=[dict(path=str(p.relative_to(P)).replace('\\','/'),sha256=sha(p),bytes=p.stat().st_size,status='modified' if p in modified else 'added') for p in modified+added if p.is_file()]
    (D/'changed-files.json').write_text(json.dumps(manifest,ensure_ascii=False,indent=2),encoding='utf-8')
    with zipfile.ZipFile(D/'Hero-Source-Patch.zip','w',zipfile.ZIP_DEFLATED,compresslevel=5) as z:
        selected=modified+list((P/'Assets/CharacterRemaster/GeneratedV7').rglob('*'))+list((P/'Assets/CharacterRemaster/Runtime').rglob('*'))+list((P/'Assets/CharacterRemaster/Editor').rglob('*'))+list((P/'Assets/CharacterRemaster/Resources').rglob('*'))+list((P/'Assets/CharacterRemaster/Scenes').rglob('*'))
        for p in selected:
            if p.is_file():z.write(p,p.relative_to(P))
        for p in (P/'Assets/CharacterRemaster').glob('*.meta'):z.write(p,p.relative_to(P))
    zip_tree(P/'Builds/CharacterRemaster',D/'觅食大学-主角重制-Windows.zip')
    release={'version':validation['version'],'unity':acceptance['unity'],'checks':{'rules':662,'native':len(regression['checks']),'character':len(acceptance['checks']),'originalDormFiles':383},'artApproved':False,'openingCharacterPerformanceComplete':False,'artifacts':{p.name:sha(p) for p in D.iterdir() if p.suffix in ['.zip','.unitypackage','.mp4']},'buildFiles':{str(p.relative_to(P/'Builds/CharacterRemaster')).replace('\\','/'):sha(p) for p in (P/'Builds/CharacterRemaster').rglob('*') if p.is_file()}}
    (D/'release.json').write_text(json.dumps(release,ensure_ascii=False,indent=2),encoding='utf-8')
    print(json.dumps({'version':validation['version'],'screenshots':len(shots),'characterChecks':len(acceptance['checks']),'nativeChecks':len(regression['checks']),'videoFrames':acceptance['videoFrames'],'files':len(manifest)},ensure_ascii=False))
if __name__=='__main__':main()
