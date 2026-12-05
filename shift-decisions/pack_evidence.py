from pathlib import Path
import json,zipfile,hashlib
out=Path('outputs/SHIFT-DECISIONS-QA')
files=list(out.glob('*first-failure.xml'))+list(out.glob('phase-*.cs'))+list(out.glob('REPORT-before*.md'))+list(out.glob('*-results.jsonl'))+list(out.glob('*-campaigns.jsonl'))+list(out.glob('tactic-v*.cs'))+list(out.glob('tactic-v*-plan.json'))
for folder in ['legacy-wire','inputs','meat-inputs','examples','examples-before-recovery','iterations','dispatch-candidate']:files.extend(p for p in (out/folder).rglob('*') if p.is_file())
manifest={str(p.relative_to(out)).replace('\\','/'):hashlib.sha256(p.read_bytes()).hexdigest() for p in sorted(set(files))}
with zipfile.ZipFile(out/'raw-evidence.zip','w',zipfile.ZIP_DEFLATED,compresslevel=7) as z:
 for p in sorted(set(files)):z.write(p,str(p.relative_to(out)))
 z.writestr('archive-sha256.json',json.dumps(manifest,indent=2))
print('Archived',len(manifest),'files;', (out/'raw-evidence.zip').stat().st_size,'bytes')
