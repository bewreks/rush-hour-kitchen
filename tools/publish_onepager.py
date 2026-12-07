"""Append the public PDF to gh-pages without replacing any released game file."""
import hashlib
import json
import os
import subprocess
from pathlib import Path
ROOT=Path(__file__).resolve().parents[1]
def git(*args,env=None):
    return subprocess.check_output(['git',*args],cwd=ROOT,text=True,env=env).strip()
assert git('branch','--show-current')=='main'
pdf=ROOT/'docs/onepager.pdf'
assert pdf.read_bytes().startswith(b'%PDF-')
git('fetch','--quiet','origin','gh-pages')
parent=git('rev-parse','refs/remotes/origin/gh-pages')
env=os.environ.copy();env['GIT_INDEX_FILE']=str(ROOT/'work/gamesup42-pages.index')
git('read-tree',parent,env=env)
blob=git('hash-object','-w',str(pdf))
git('update-index','--add','--cacheinfo','100644',blob,'onepager.pdf',env=env)
tree=git('write-tree',env=env)
commit=git('commit-tree',tree,'-p',parent,'-m','Publish Rush Hour Kitchen one-page project pitch')
changed=git('diff-tree','--no-commit-id','--name-only','-r',commit).splitlines()
assert changed==['onepager.pdf'],changed
git('push','origin',commit+':refs/heads/gh-pages')
out=ROOT/'outputs/GAMESUP42-QA';out.mkdir(parents=True,exist_ok=True)
report=dict(parent=parent,commit=commit,sourceCommit=git('rev-parse','HEAD'),changed=changed,gameFilesUnchanged=True,
            url='https://bewreks.github.io/rush-hour-kitchen/onepager.pdf',sha256=hashlib.sha256(pdf.read_bytes()).hexdigest(),bytes=pdf.stat().st_size)
(out/'publication.json').write_text(json.dumps(report,indent=2)+'\n',encoding='utf-8')
print(json.dumps(report))
