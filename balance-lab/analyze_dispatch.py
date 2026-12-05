"""Summarize preserved dispatch counterfactuals; assert the frozen causal checks."""
import collections,csv,difflib,hashlib,json,subprocess,zipfile
from pathlib import Path
R=Path(__file__).resolve().parents[1];O=R/'outputs/DISPATCH-INVESTIGATION';B=R/'outputs/CHEF-BALANCE-LAB'
def read(name):return json.loads((O/name).read_text())
old={(c['profile'],c['id']):c for c in map(json.loads,(B/'campaign-results.jsonl').read_text().splitlines()) if c['seedBase']==1}
profiles=['baseline','variant-1','variant-2','variant-3']
results=[]
for mode in ['eta','chain','chain-only']:
    rows=[json.loads(line) for line in (O/(mode+'-campaigns.jsonl')).read_text().splitlines()]
    assert len(rows)==240 and len({(c['profile'],c['id']) for c in rows})==240
    for profile in profiles:
        rs=[c for c in rows if c['profile']==profile];assert len(rs)==60
        results.append(dict(dispatch=mode,profile=profile,complete=sum(c['complete'] for c in rs),attempts=60,rescued=sum(c['complete'] and not old[profile,c['id']]['complete'] for c in rs),regressed=sum(not c['complete'] and old[profile,c['id']]['complete'] for c in rs),failedStatuses=dict(collections.Counter(c['status'] for c in rs if not c['complete']))))
for mode in ['current','chain-only']:
    assert read(mode+'-checks.json')['passed']
    assert len(read(mode+'-checks.json')['checks'])==16
hashes={read('current-'+p+'.json')['inputHash'] for p in profiles};assert len(hashes)==1
assert [read('current-'+p+'.json')['delivered'] for p in profiles]==[9,9,9,7]
assert read('current-variant-3-without-cold-stove.json')['delivered']==9
assert [read('chain-only-'+p+'.json')['delivered'] for p in profiles]==[9,10,10,10]
assert all(r['regressed']==0 for r in results if r['dispatch']=='chain-only')
bad=[];waste={}
for mode in ['current','eta','chain-only']:
 for p in profiles:
    d=read(mode+'-'+p+'.json');lost={e['OrderId']:e['Tick'] for e in d['events'] if e['Kind']==8}
    waste[mode+'/'+p]=sum(min(e['Tick']+e['Amount'],2400)-lost[e['OrderId']] for e in d['events'] if e['Kind']==5 and e['OrderId'] in lost and e['Tick']<=lost[e['OrderId']]<min(e['Tick']+e['Amount'],2400))/10
    for a in d['assignments']:
        chosen=next(c for c in a['alternatives'] if c['chef']==a['chef'])
        if chosen['estimatedFinishTick']>min(a['deadline'],2400):bad.append(dict(dispatch=mode,profile=p,tick=a['tick'],order=a['order'],chef=a['chef'],kind=a['kind'],estimatedFinishTick=chosen['estimatedFinishTick'],deadlineTick=a['deadline'],closeTick=2400))
with (O/'impossible-current-stages.csv').open('w',encoding='utf-8-sig',newline='') as f:
 w=csv.DictWriter(f,fieldnames=list(bad[0]));w.writeheader();w.writerows(bad)
with (O/'campaign-comparison.csv').open('w',encoding='utf-8-sig',newline='') as f:
 w=csv.DictWriter(f,fieldnames=['dispatch','profile','complete','attempts','rescued','regressed','failedStatuses']);w.writeheader();w.writerows(results)
source=R/'game/Assets/RushHourKitchen/Application/ShiftSimulation.cs';trial=R/'work/dispatch-investigation/ShiftSimulation.cs'
assert read('chain-only-counterfactual.json')['sourceSha256']==hashlib.sha256(source.read_bytes()).hexdigest()
assert read('chain-only-counterfactual.json')['trialSha256']==hashlib.sha256(trial.read_bytes()).hexdigest()
assert not subprocess.check_output(['git','diff','--name-only','--','game'],cwd=R,text=True).strip()
(O/'candidate.patch').write_bytes(''.join(difflib.unified_diff(source.read_text().splitlines(True),trial.read_text().splitlines(True),fromfile='a/game/Assets/RushHourKitchen/Application/ShiftSimulation.cs',tofile='b/game/Assets/RushHourKitchen/Application/ShiftSimulation.cs')).encode('utf-8'))
subprocess.run(['git','apply','--check','--cached',str((O/'candidate.patch').relative_to(R))],cwd=R,check=True)
assert hashlib.sha256((B/'raw-evidence.zip').read_bytes()).hexdigest()==json.loads((B/'artifact-manifest.json').read_text())['archiveSha256']
summary=dict(passed=True,sameInputHash=next(iter(hashes)),sourceCommit=subprocess.check_output(['git','rev-parse','HEAD'],cwd=R,text=True).strip(),campaigns=results,postDeadlinePersonSeconds=waste,targetedKernelChecks=32,originalEvidenceUnchanged=True,unityRuntimeUnchanged=True,publishedBuildsUnchanged=True,limits='Counterfactual CLI experiment only. No Unity/PlayMode/Web tests of the candidate, no full independent balance matrix rerun, no global optimality or monotonicity guarantee.')
summary['investigationSourceHashes']={str(p.relative_to(R)):hashlib.sha256(p.read_bytes()).hexdigest() for p in [source,R/'balance-lab/Runner/DispatchAudit.cs',R/'balance-lab/Runner/DispatchChecks.cs',R/'balance-lab/dispatch_experiment.py',R/'balance-lab/Runner/RHK.BalanceLab.Runner.csproj',R/'balance-lab/Runner/Directory.Build.props']}
(O/'summary.json').write_text(json.dumps(summary,ensure_ascii=False,indent=2),encoding='utf-8')
files=sorted([p for p in O.iterdir() if p.suffix in ['.json','.jsonl','.csv','.patch'] and p.name!='artifact-manifest.json'])
with zipfile.ZipFile(O/'raw-dispatch-evidence.zip','w',zipfile.ZIP_DEFLATED,compresslevel=9) as z:
 for p in files:z.write(p,p.name)
(O/'artifact-manifest.json').write_text(json.dumps(dict(files=[dict(path=p.name,sha256=hashlib.sha256(p.read_bytes()).hexdigest(),bytes=p.stat().st_size) for p in files],archiveSha256=hashlib.sha256((O/'raw-dispatch-evidence.zip').read_bytes()).hexdigest()),indent=2),encoding='utf-8')
print(json.dumps(summary,ensure_ascii=False,indent=2))
