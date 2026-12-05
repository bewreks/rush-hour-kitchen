"""Publish the normal root and isolated lab prefix with a private Git index."""
import hashlib,json,os,shutil,subprocess,sys,concurrent.futures,urllib.request
from pathlib import Path
ROOT=Path(__file__).resolve().parents[1];OUT=ROOT/'outputs/CHEF-BALANCE-LAB';WORK=ROOT/'work/chef-balance-lab';WORK.mkdir(parents=True,exist_ok=True)
BUILDS=[(ROOT/'work/ui-fidelity-web',''),(ROOT/'work/chef-balance-lab-web','chef-balance-lab/')]
BASE='https://bewreks.github.io/rush-hour-kitchen/'
def git(*args,env=None,cwd=ROOT):return subprocess.check_output(['git',*args],cwd=cwd,env=env,text=True).strip()
def publish():
    for metadata in ['qa/test-build.json','qa/normal-build.json']:
        assert json.loads((OUT/metadata).read_text(encoding='utf-8-sig'))['result']=='Succeeded'
    isolation=json.loads((OUT/'qa/normal-isolation.json').read_text());assert not any(isolation[k] for k in ['labAssemblies','labReferences','labAssets','parserReferences'])
    stage=WORK/'publication-stage';stage.mkdir(exist_ok=True)
    # Refuse stale stage files; recreating a directory is deliberately not implicit.
    assert not list(stage.iterdir()),'Use a fresh empty publication-stage directory.'
    for source,prefix in BUILDS:
        for file in source.rglob('*'):
            if file.is_file():
                dest=stage/prefix/file.relative_to(source);dest.parent.mkdir(parents=True,exist_ok=True);shutil.copyfile(file,dest)
    git('fetch','--quiet','origin','gh-pages')
    env=os.environ.copy();env['GIT_INDEX_FILE']=str(WORK/'publication.index')
    args=['--git-dir='+str(ROOT/'.git'),'--work-tree='+str(stage)]
    def private(*a):return git(*args,*a,env=env,cwd=stage)
    private('read-tree','--empty');private('add','--all','--','.')
    tree=private('write-tree');parent=git('rev-parse','refs/remotes/origin/gh-pages')
    commit=git('commit-tree',tree,'-p',parent,'-m','Publish normal game and isolated four-profile chef balance lab')
    report=dict(commit=commit,parent=parent,tree=tree,sourceCommit=git('rev-parse','HEAD'),url=BASE,testUrl=BASE+'chef-balance-lab/',normalRoot=True,privateIndex=True,files=private('ls-tree','-r','--name-only',tree).splitlines())
    git('push','origin',commit+':refs/heads/gh-pages');(OUT/'pages-publication.json').write_text(json.dumps(report,indent=2),encoding='utf-8');print(json.dumps(report))
def verify():
    files=[(f,pre,f.relative_to(src).as_posix()) for src,pre in BUILDS for f in src.rglob('*') if f.is_file() and f.name!='.nojekyll']
    def check(item):
        f,pre,rel=item;expected=hashlib.sha256(f.read_bytes()).hexdigest()
        with urllib.request.urlopen(urllib.request.Request(BASE+pre+rel,headers={'Cache-Control':'no-cache'}),timeout=120) as r:
            data=r.read();mime=r.headers.get_content_type();status=r.status
        mimeok=mime in ['application/wasm','application/octet-stream'] if f.suffix=='.wasm' else mime in ['text/javascript','application/javascript','application/x-javascript'] if f.suffix=='.js' else True
        actual=hashlib.sha256(data).hexdigest();return dict(path=pre+rel,bytes=len(data),status=status,mime=mime,sha256=expected,receivedSha256=actual,passed=status==200 and actual==expected and mimeok)
    with concurrent.futures.ThreadPoolExecutor(max_workers=5) as pool:results=list(pool.map(check,files))
    passed=all(r['passed'] for r in results);report=dict(status='PASS' if passed else 'FAIL',files=results,count=len(results),url=BASE,testUrl=BASE+'chef-balance-lab/')
    (OUT/'public-delivery.json').write_text(json.dumps(report,indent=2),encoding='utf-8');print(json.dumps({'status':report['status'],'count':len(results)}));assert passed
if __name__=='__main__': {'publish':publish,'verify':verify}[sys.argv[1]]()
