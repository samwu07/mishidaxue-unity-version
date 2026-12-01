from pathlib import Path
import hashlib,json,sys
root=Path(__file__).resolve().parents[1]
workspace=root.parent
manifest=root/'Verification/dorm-preservation.json'
def digest(p): return hashlib.sha256(p.read_bytes()).hexdigest()
paths=[]
for base in ['Assets','Packages','ProjectSettings']:
    paths.extend((workspace/'Dormitory/Unity'/base).rglob('*'))
paths.extend([workspace/'Dormitory/SunnyDorm-Windows.zip',workspace/'Dormitory/Unity/Build/Windows/SunnyDorm.exe'])
current={p.relative_to(workspace).as_posix():digest(p) for p in paths if p.is_file()}
if '--check' in sys.argv:
    original=json.loads(manifest.read_text(encoding='utf-8'))
    changes=[key for key,value in original.items() if current.get(key)!=value]
    if changes:raise SystemExit('Dormitory modified: '+', '.join(changes))
    print('Original dormitory preserved:',len(original),'files verified')
else:
    manifest.parent.mkdir(parents=True,exist_ok=True)
    if manifest.exists():raise SystemExit('Baseline already exists; use --check')
    manifest.write_text(json.dumps(current,ensure_ascii=False,indent=2),encoding='utf-8')
    print('Dormitory baseline:',len(current),'files')
