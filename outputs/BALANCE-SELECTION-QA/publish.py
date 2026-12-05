import json,os,subprocess
from pathlib import Path
root=Path(__file__).resolve().parents[2];build=root/'work/ui-fidelity-web';out=root/'outputs/BALANCE-SELECTION-QA'
metadata=json.loads((out/'web-build-report.json').read_text(encoding='utf-8-sig'))
assert metadata['result']=='Succeeded' and metadata['isolatedStorageFailureHarness'] is False
subprocess.run(['git','fetch','--quiet','origin','gh-pages'],cwd=root,check=True)
env=os.environ.copy();env['GIT_INDEX_FILE']=str(root/'work/balance-selection-pages.index')
base=['git','--git-dir='+str(root/'.git'),'--work-tree='+str(build)]
def git(*args):return subprocess.check_output(base+list(args),cwd=build,env=env,text=True).strip()
git('read-tree','--empty');git('add','--all','--','.')
tree=git('write-tree');parent=git('rev-parse','refs/remotes/origin/gh-pages')
commit=git('commit-tree',tree,'-p',parent,'-m','Publish sole recipe-specialization balance and retire test player')
source=subprocess.check_output(['git','rev-parse','HEAD'],cwd=root,text=True).strip()
report={'commit':commit,'parent':parent,'tree':tree,'sourceCommit':source,'url':'https://bewreks.github.io/rush-hour-kitchen/','method':'isolated index; source and existing deployment worktrees preserved','normalGame':True,'files':git('ls-tree','-r','--name-only',tree).splitlines()}
(out/'pages-publication.json').write_bytes(json.dumps(report,indent=2).encode())
subprocess.run(['git','push','origin',commit+':refs/heads/gh-pages'],cwd=root,check=True)
print(json.dumps({k:v for k,v in report.items() if k!='files'}))
