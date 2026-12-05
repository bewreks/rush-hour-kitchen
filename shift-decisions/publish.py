import json,os,subprocess,hashlib
from pathlib import Path
root=Path(__file__).resolve().parents[1];build=root/'work/shift-decisions-release/work/ui-fidelity-web';out=root/'outputs/SHIFT-DECISIONS-QA'
metadata=json.loads((out/'web-build-report.json').read_text(encoding='utf-8-sig'))
assert metadata['result']=='Succeeded' and metadata['isolatedStorageFailureHarness'] is False
assert Path(metadata['path']).resolve()==build.resolve()
subprocess.run(['git','fetch','--quiet','origin','gh-pages'],cwd=root,check=True)
env=os.environ.copy();env['GIT_INDEX_FILE']=str(root/'work/shift-decisions-pages.index')
base=['git','--git-dir='+str(root/'.git'),'--work-tree='+str(build)]
def git(*args):return subprocess.check_output(base+list(args),cwd=build,env=env,text=True).strip()
git('read-tree','--empty');git('add','--all','--','.')
tree=git('write-tree');parent=git('rev-parse','refs/remotes/origin/gh-pages')
commit=git('commit-tree',tree,'-p',parent,'-m','Publish phased shift decisions with completed kitchen geometry')
source=subprocess.check_output(['git','rev-parse','HEAD'],cwd=root,text=True).strip()
report={'commit':commit,'parent':parent,'tree':tree,'sourceCommit':source,'url':'https://bewreks.github.io/rush-hour-kitchen/','method':'isolated index; normal release; completed geometry included','files':[{'path':str(p.relative_to(build)).replace('\\','/'),'bytes':p.stat().st_size,'sha256':hashlib.sha256(p.read_bytes()).hexdigest()} for p in build.rglob('*') if p.is_file()]}
(out/'pages-publication.json').write_text(json.dumps(report,indent=2),encoding='utf-8')
subprocess.run(['git','push','origin',commit+':refs/heads/gh-pages'],cwd=root,check=True)
print(json.dumps({k:v for k,v in report.items() if k!='files'}))
