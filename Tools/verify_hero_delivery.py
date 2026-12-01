from pathlib import Path
import json, subprocess, re, tarfile, zipfile
P=Path(__file__).resolve().parents[1];D=P/'CharacterRemasterDelivery'
ff=P.parent/'tools/video-encoder/imageio_ffmpeg/binaries/ffmpeg-win-x86_64-v9.0.2.exe'
acceptance=json.loads((D/'Acceptance/acceptance.json').read_text())
regression=json.loads((D/'Regression/native-verification.json').read_text())
assert (D/'Regression/native-verification.json').stat().st_mtime>(P/'Builds/CharacterRemaster/ForagingUniversity_Data/Managed/Assembly-CSharp.dll').stat().st_mtime
results={}
for name,frames in [('Hero-Unity-Review.mp4',acceptance['videoFrames']),('Hero-Gameplay-Regression.mp4',regression['frames'])]:
    metadata=subprocess.run([str(ff),'-hide_banner','-i',str(D/name)],capture_output=True).stderr.decode('utf-8',errors='replace')
    assert '1600x900' in metadata and 'h264' in metadata
    duration=re.search(r'Duration: (\d+):(\d+):(\d+\.\d+)',metadata)
    seconds=int(duration[1])*3600+int(duration[2])*60+float(duration[3]);assert abs(seconds-frames/24)<.15
    result=subprocess.run([str(ff),'-hide_banner','-i',str(D/name),'-vf','blackdetect=d=0.2:pix_th=0.05','-an','-f','null','-'],capture_output=True)
    log=result.stderr.decode('utf-8',errors='replace');assert result.returncode==0,log[-1500:];assert 'black_start:' not in log
    results[name]={'seconds':seconds,'frames':frames,'fullDecode':True,'blackSegmentsOver200ms':0,'resolution':'1600x900'}
for p in D.glob('*.zip'):
    with zipfile.ZipFile(p) as z:assert z.testzip() is None
with tarfile.open(D/'Hero-Unity6-URP.unitypackage') as archive:
    paths=[archive.extractfile(m).read().decode() for m in archive.getmembers() if m.name.endswith('/pathname')]
    assert any(p.endswith('/HeroFullBody.prefab') for p in paths)
    assert any(p.endswith('/HeroHandRig.cs') for p in paths)
    assert not any(p.endswith('/HeroAcceptance.cs') for p in paths)
    assert not any('/GeneratedV6/' in p for p in paths)
    assert all('/GeneratedV7/' in p or '/Runtime/' in p or '/Resources/' in p or p.endswith('GeneratedV7') or p.endswith('Resources') for p in paths),paths
    results['unityPackage']={'assets':len(paths),'isolatedFromGameAcceptanceCode':True}
(D/'delivery-verification.json').write_text(json.dumps(results,indent=2),encoding='utf-8')
print(json.dumps(results))
