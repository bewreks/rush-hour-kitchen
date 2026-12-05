import concurrent.futures,hashlib,json,mimetypes,urllib.request
from pathlib import Path
root=Path(__file__).resolve().parents[2];build=root/'work/ui-fidelity-web';out=root/'outputs/BALANCE-SELECTION-QA'
base='https://bewreks.github.io/rush-hour-kitchen/'
paths=[p for p in build.rglob('*') if p.is_file() and p.name!='.nojekyll']
def check(p):
 rel=p.relative_to(build).as_posix();data=p.read_bytes();url=base+rel
 with urllib.request.urlopen(urllib.request.Request(url,headers={'Cache-Control':'no-cache'}),timeout=120) as r:
  downloaded=r.read();mime=r.headers.get_content_type();status=r.status
 expected=hashlib.sha256(data).hexdigest();actual=hashlib.sha256(downloaded).hexdigest()
 mimeok=(mime in ['application/wasm','application/octet-stream'] if p.suffix=='.wasm' else mime in ['text/javascript','application/javascript','application/x-javascript'] if p.suffix=='.js' else True)
 return {'path':rel,'url':url,'bytes':len(data),'status':status,'mime':mime,'sha256':expected,'receivedSha256':actual,'passed':status==200 and actual==expected and mimeok}
with concurrent.futures.ThreadPoolExecutor(max_workers=5) as pool:results=list(pool.map(check,paths))
report={'url':base,'status':'PASS' if all(r['passed'] for r in results) else 'FAIL','files':results,'count':len(results)}
(out/'public-delivery.json').write_bytes(json.dumps(report,indent=2).encode())
print(json.dumps({'status':report['status'],'files':len(results),'bytes':sum(r['bytes'] for r in results)}))
if report['status']!='PASS':raise SystemExit(1)
