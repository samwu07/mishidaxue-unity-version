from pathlib import Path
import zipfile,json,hashlib
root=Path(__file__).resolve().parents[1]
report=json.loads((root/'Verification/native-verification.json').read_text(encoding='utf-8'))
release=json.loads((root/'Verification/release.json').read_text(encoding='utf-8-sig'))
video=json.loads((root/'Verification/video.json').read_text(encoding='utf-8'))
exe=root/'Builds/Windows/ForagingUniversity.exe'
sha=lambda p:hashlib.sha256(p.read_bytes()).hexdigest()
assert sha(exe).upper()==release['exeSha256'].upper(),'Executable has changed since successful native run'
assert sha(root/'Recordings/ForagingUniversity-Unity.mp4').upper()==release['videoSha256'].upper()
assert report['frames']==1152 and report['contacts']>0 and report['lightmaps']>0
assert 'UniversalRenderPipelineAsset' in report['pipeline']
for fragment in ['guard cat autonomously','rehang changes hand','four physical handle','finger pressure','recorded movement delivers','settlement shop purchase saved']:
    assert any(fragment in text for text in report['checks']),fragment
assert video['fullDecode'] and video['blackSegmentsOver200ms']==0
note='''觅食大学：午高峰外卖修罗场 / Unity 原生 PC 版

解压完整文件夹，双击 ForagingUniversity.exe。保留相邻数据目录和 DLL。
不需要安装 Unity 编辑器。新旧宿舍工程保持独立。

WASD / 方向键移动，鼠标环顾，Shift 冲刺，空格跳跃。
Tab 手机，E 货架，Q 放回外卖，H 释放鼠标，Esc 退出交互，F11 全屏。
手机群聊查单，进入指定应用查看线索订单。
货架中先选手，再选袋，把提手 A 与 B 分别挂到手指根部。
同一袋两个提手需在同指或相距不超过两指，最多持有两袋。
走进宿舍绿色区域自动交餐，90 秒后进入结算并购买永久升级。

引擎 Unity 6000.3.29f1 / URP 17.3.0。
已执行规则断言与原生端到端检查，报告随包提供。
当前采用程序化模型，与此前宿舍保持同级建模精度。
'''
target=root/'觅食大学-Unity-Windows.zip'
with zipfile.ZipFile(target,'w',zipfile.ZIP_DEFLATED,compresslevel=6) as z:
    build=root/'Builds/Windows'
    for p in sorted(build.rglob('*')):
        if p.is_file() and not any('DoNotShip' in s for s in p.parts):z.write(p,p.relative_to(build).as_posix())
    z.writestr('运行说明.txt',note)
    z.write(root/'README.md','项目说明.md')
    for name in ['native-verification.json','release.json','video.json']:z.write(root/'Verification'/name,'Verification/'+name)
with zipfile.ZipFile(target) as z:assert z.testzip() is None
(root/'Verification/package.json').write_text(json.dumps({'file':target.name,'sha256':sha(target),'bytes':target.stat().st_size},ensure_ascii=False,indent=2),encoding='utf-8')
print('Package verified:',target.name,round(target.stat().st_size/1024/1024,1),'MiB')
