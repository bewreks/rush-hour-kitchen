import json,hashlib,urllib.request
from pathlib import Path
r=Path(__file__).resolve().parents[2]
results=[]
for variant,port in [('baseline',18766),('linear',18767)]:
 root=r/'work'/f'manual-{variant}-web'
 for p in sorted(path for path in root.rglob('*') if path.is_file() and path.name!='.nojekyll'):
  relative=p.relative_to(root).as_posix()
  with urllib.request.urlopen(f'http://127.0.0.1:{port}/{relative}',timeout=30) as reply:
   data=reply.read();mime=reply.headers.get('Content-Type')
  expected=hashlib.sha256(p.read_bytes()).hexdigest();actual=hashlib.sha256(data).hexdigest()
  if expected!=actual:raise RuntimeError('Delivery mismatch '+relative)
  results.append(dict(variant=variant,path=relative,bytes=len(data),sha256=actual,mime=mime))
(r/'experiments/manual-orders/results/local-delivery.json').write_text(json.dumps(results,indent=2),encoding='utf-8')
print('Verified',len(results),'local HTTP files')
