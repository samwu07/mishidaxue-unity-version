from pathlib import Path
import subprocess,json,re
root=Path(__file__).resolve().parents[1]
ff=root.parent/'tools/video-encoder/imageio_ffmpeg/binaries/ffmpeg-win-x86_64-v9.0.2.exe'
video=root/'Recordings/ForagingUniversity-Unity.mp4'
metadata=subprocess.run([str(ff),'-hide_banner','-i',str(video)],capture_output=True).stderr.decode('utf-8',errors='replace')
assert '1600x900' in metadata and 'h264' in metadata
duration=re.search(r'Duration: (\d+):(\d+):(\d+\.\d+)',metadata)
seconds=int(duration[1])*3600+int(duration[2])*60+float(duration[3])
assert abs(seconds-48)<.15,seconds
result=subprocess.run([str(ff),'-hide_banner','-i',str(video),'-vf','blackdetect=d=0.2:pix_th=0.05','-an','-f','null','-'],capture_output=True)
log=result.stderr.decode('utf-8',errors='replace')
assert result.returncode==0,log[-2000:]
assert 'black_start:' not in log,'Black segment detected'
output={'seconds':seconds,'resolution':'1600x900','codec':'H.264','fullDecode':True,'blackSegmentsOver200ms':0}
(root/'Verification/video.json').write_text(json.dumps(output,indent=2),encoding='utf-8')
print(json.dumps(output))
