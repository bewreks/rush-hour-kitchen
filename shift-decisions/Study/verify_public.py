import json,urllib.request,urllib.parse,hashlib
from pathlib import Path
O=Path('outputs/DECISION-LEVER-STUDY');p=json.loads((O/'pages-publication.json').read_text(encoding='utf-8'));rows=[]
for f in p['files']:
 url=p['url']+urllib.parse.quote(f['path'])+'?rhk-release='+p['commit'][:8]
 req=urllib.request.Request(url,headers={'User-Agent':'RHK-release-verifier','Cache-Control':'no-cache','Accept-Encoding':'identity'})
 try:
  with urllib.request.urlopen(req,timeout=30) as r:data=r.read();mime=r.headers.get('Content-Type','');status=r.status
  ok=status==200 and len(data)==f['bytes'] and hashlib.sha256(data).hexdigest()==f['sha256']
  if f['path'].endswith('.wasm'):ok=ok and 'application/wasm' in mime
  rows.append(dict(path=f['path'],ok=ok,status=status,bytes=len(data),sha256=hashlib.sha256(data).hexdigest(),mime=mime))
 except Exception as e:rows.append(dict(path=f['path'],ok=False,error=str(e)))
report=dict(commit=p['commit'],sourceCommit=p['sourceCommit'],url=p['url'],checks=rows,passed=sum(x['ok'] for x in rows),total=len(rows),scope='HTTP bytes/SHA/MIME; no browser gameplay or audio acceptance')
(O/'public-delivery.json').write_text(json.dumps(report,indent=2),encoding='utf-8');print(json.dumps({k:v for k,v in report.items() if k!='checks'}));raise SystemExit(0 if all(x['ok'] for x in rows) else 2)
