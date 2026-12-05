"""Package raw reproducible evidence, excluding copies of old source retrievable from Git."""
import hashlib,json,zipfile
from pathlib import Path
O=Path(__file__).resolve().parents[1]/'outputs/CHEF-BALANCE-LAB'
files=sorted([p for folder in ['inputs','csv','replays','reference-campaign','smoke-traces'] for p in (O/folder).rglob('*') if p.is_file()]+list(O.glob('*.jsonl'))+list(O.glob('*equivalence.json'))+list(O.glob('*repeats.json'))+[O/'experiment-plan.json',O/'reference-snapshots.json',O/'reference-campaign.json'])
with zipfile.ZipFile(O/'raw-evidence.zip','w',zipfile.ZIP_DEFLATED,compresslevel=9) as z:
    for p in files:z.write(p,p.relative_to(O).as_posix())
manifest=dict(files=[dict(path=p.relative_to(O).as_posix(),bytes=p.stat().st_size,sha256=hashlib.sha256(p.read_bytes()).hexdigest()) for p in files],archiveSha256=hashlib.sha256((O/'raw-evidence.zip').read_bytes()).hexdigest(),archiveBytes=(O/'raw-evidence.zip').stat().st_size)
(O/'artifact-manifest.json').write_text(json.dumps(manifest,indent=2),encoding='utf-8')
print(f'Archived {len(files)} files, {manifest["archiveBytes"]} bytes')
