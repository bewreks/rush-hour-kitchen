"""Publish the user-approved, tested release from main without touching a deploy worktree."""
import argparse
import hashlib
import json
import os
import subprocess
from pathlib import Path

parser = argparse.ArgumentParser()
parser.add_argument('--build', required=True)
parser.add_argument('--build-report', required=True)
parser.add_argument('--output', default='outputs/MANUAL-ORDERS-RELEASE-QA')
parser.add_argument('--message', default='Publish approved Rush Hour Kitchen release')
args = parser.parse_args()
root = Path(__file__).resolve().parents[2]
build = Path(args.build).resolve()
metadata = json.loads(Path(args.build_report).read_text(encoding='utf-8-sig'))
assert metadata['result'] == 'Succeeded' and metadata['errors'] == metadata['warnings'] == 0
assert metadata['lateWindowTicks'] == 400
assert not metadata['isolatedStorageFailureHarness'] and not metadata['developmentBuild']
assert Path(metadata['path']).resolve() == build
assert (build / 'index.html').is_file() and (build / 'Build').is_dir()
def repo(*command):
    return subprocess.check_output(['git', *command], cwd=root, text=True).strip()
assert repo('branch', '--show-current') == 'main', 'Merge the reviewed source into main first'
source = repo('rev-parse', 'HEAD')
subprocess.run(['git', 'fetch', '--quiet', 'origin', 'gh-pages'], cwd=root, check=True)
env = os.environ.copy()
env['GIT_INDEX_FILE'] = str(root / 'work/manual-approved-pages.index')
git_dir = repo('rev-parse', '--absolute-git-dir')
def artifact(*command):
    return subprocess.check_output(['git', '--git-dir='+git_dir, '--work-tree='+str(build), *command], cwd=build, env=env, text=True).strip()
artifact('read-tree', '--empty')
artifact('add', '--all', '--', '.')
tree = artifact('write-tree')
parent = repo('rev-parse', 'refs/remotes/origin/gh-pages')
commit = artifact('commit-tree', tree, '-p', parent, '-m', args.message)
files = [dict(path=p.relative_to(build).as_posix(), bytes=p.stat().st_size, sha256=hashlib.sha256(p.read_bytes()).hexdigest()) for p in sorted(build.rglob('*')) if p.is_file()]
out = (root / args.output).resolve()
assert out.is_relative_to(root / 'outputs'), 'Publication evidence must remain inside project outputs'
out.mkdir(parents=True, exist_ok=True)
report = dict(commit=commit, parent=parent, tree=tree, sourceCommit=source, url='https://bewreks.github.io/rush-hour-kitchen/', lateWindowTicks=400, normalGame=True, method='isolated index; deployment worktree and legacy storage preserved', build=metadata, files=files)
(out / 'publication.json').write_text(json.dumps(report, indent=2)+'\n', encoding='utf-8')
subprocess.run(['git', 'push', 'origin', commit+':refs/heads/gh-pages'], cwd=root, check=True)
print(json.dumps({k:v for k,v in report.items() if k not in ('files','build')}))
