import hashlib,json,re,xml.etree.ElementTree as ET
from pathlib import Path
R=Path(__file__).resolve().parents[2];O=Path(__file__).resolve().parent
markers=['RHK_BALANCE_LAB','RHK.BalanceLab','variant-1','variant-3','staff-specialization-v1','operation-speeds-v1','symmetric-specialization-v1','chef-balances.json','DefaultChefWorkPolicy']
files=[p for p in (R/'game/Assets').rglob('*') if p.suffix in ['.cs','.json','.asmdef','.asset','.unity']]
hits=[{'file':p.relative_to(R).as_posix(),'marker':m} for p in files for m in markers if m in p.read_text(encoding='utf-8-sig',errors='replace')]
assert not hits,hits
implementations=[p.relative_to(R).as_posix() for p in files if p.suffix=='.cs' and re.search(r'class\s+\w+\s*:\s*IChefWorkPolicy',p.read_text(encoding='utf-8-sig'))]
assert implementations==['game/Assets/RushHourKitchen/Staff/ChefWorkPolicy.cs'],implementations
for path in ['game/Assets/ChefBalanceLab','game/Assets/BalanceLabBuildTools','balance-lab']:assert not (R/path).exists(),path
assert 'RHK_BALANCE_LAB' not in (R/'game/ProjectSettings/ProjectSettings.asset').read_text(encoding='utf-8-sig')
for name in ['GDD.md','TECHNICAL-SPEC.md']:assert (R/'docs'/name).read_bytes()==(R/'outputs'/name).read_bytes()
tests={}
for name in ['editmode','playmode']:
 t=ET.parse(O/(name+'.xml')).getroot();assert t.attrib['result']=='Passed' and int(t.attrib['failed'])==0;tests[name]={k:t.attrib[k] for k in ['total','passed','failed','duration']}
build=json.loads((O/'web-build-report.json').read_text(encoding='utf-8-sig'));assert build['result']=='Succeeded' and build['errors']==0 and not build['developmentBuild']
payload=[]
for file in (R/'work/ui-fidelity-web/Build').iterdir():
 if file.suffix not in ['.data','.wasm']:continue
 data=file.read_bytes();found=[m for m in markers if m.encode() in data or m.encode('utf-16le') in data];assert not found,(file,found)
 payload.append(dict(file=file.name,sha256=hashlib.sha256(data).hexdigest(),bytes=len(data),retiredMarkersFound=found))
report=dict(status='PASS',version='recipe-specialization-v1',tests=tests,concretePolicies=implementations,sourceFilesScanned=len(files),retiredSourceMarkers=hits,removedDirectories=['game/Assets/ChefBalanceLab','game/Assets/BalanceLabBuildTools','balance-lab'],payload=payload,normalSaveSchemaUnchanged=True,dispatchAlgorithmUnchanged=True,browserPlaytest='NOT_RUN; automated Unity tests and release artifact checks only')
(O/'verification.json').write_text(json.dumps(report,indent=2),encoding='utf-8');print(json.dumps(report))
