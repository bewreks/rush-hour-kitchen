"""Wait for the approved Pages commit and verify every delivered runtime file."""
import hashlib
import argparse
import json
import time
import urllib.request
from pathlib import Path

root = Path(__file__).resolve().parents[2]
parser = argparse.ArgumentParser()
parser.add_argument('--output', default='outputs/MANUAL-ORDERS-RELEASE-QA')
args = parser.parse_args()
out = (root / args.output).resolve()
assert out.is_relative_to(root / 'outputs')
release = json.loads((out / 'publication.json').read_text(encoding='utf-8'))
base = release['url']
query = '?release=' + release['commit']
def get(path):
    request = urllib.request.Request(base + path + query, headers={'Cache-Control': 'no-cache'})
    with urllib.request.urlopen(request, timeout=45) as response:
        return response.read(), response.headers.get('Content-Type'), response.status
expected_index = next(f['sha256'] for f in release['files'] if f['path'] == 'index.html')
for attempt in range(18):
    try:
        index, _, _ = get('index.html')
        if hashlib.sha256(index).hexdigest() == expected_index:
            break
    except Exception as error:
        print(type(error).__name__, flush=True)
    if attempt == 17:
        raise RuntimeError('Pages has not served the published index within the verification window')
    print('Waiting for Pages deployment: attempt ' + str(attempt+1), flush=True)
    time.sleep(10)
results = []
for expected in release['files']:
    if expected['path'] == '.nojekyll':
        continue
    body, mime, status = get(expected['path'])
    actual = hashlib.sha256(body).hexdigest()
    assert actual == expected['sha256'], 'Delivery differs: ' + expected['path']
    assert len(body) == expected['bytes']
    results.append(dict(path=expected['path'], sha256=actual, bytes=len(body), mime=mime, status=status))
report = dict(commit=release['commit'], sourceCommit=release['sourceCommit'], url=base, files=results, verified=True)
(out / 'published-delivery.json').write_text(json.dumps(report, indent=2)+'\n', encoding='utf-8')
print('Verified '+str(len(results))+' public runtime files by SHA-256, HTTP and size', flush=True)
