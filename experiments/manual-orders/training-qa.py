import json
import subprocess
import xml.etree.ElementTree as ET
from pathlib import Path

root = Path(__file__).resolve().parents[2]
folder = root / 'experiments/manual-orders/results'
def read(name):
    return json.loads((folder / name).read_text(encoding='utf-8-sig'))

qa = {
    'implementationCommit': subprocess.check_output(['git', 'rev-parse', 'HEAD'], cwd=root, text=True).strip(),
    'branch': 'codex/manual-order-assignment',
    'unity': '6000.3.24f1',
    'dotNet': {variant: {'passed': sum(t['passed'] for t in read(f'tests-{variant}.json')), 'failed': sum(not t['passed'] for t in read(f'tests-{variant}.json'))} for variant in ['ordinary', 'linear']},
    'unityTests': {name: dict(ET.parse(folder / name).getroot().attrib) for name in ['unity-editmode.xml', 'coach-playmode.xml']},
    'builds': {variant: read(f'build-{variant}.json') for variant in ['baseline', 'linear']},
    'layouts': {variant: read(f'training-room-layouts-{variant}.json') for variant in ['ordinary', 'linear']},
    'geometry': json.loads((root / 'outputs/tutorial-kitchen/unity-verification.json').read_text(encoding='utf-8-sig')),
    'browser': {
        'url': 'http://127.0.0.1:18767/?training=20261207-v4',
        'audio': 'Music and effects 0% visually verified',
        'migration': 'Existing preparation loaded in T with equipment and 220 money; paid existing cart75 and started',
        'assignment': 'Real select and inline chef actions advance lesson; acknowledgement resumes ticking',
        'input': 'Header, settings, unrelated stop-list, Space and Escape leave tutorial and tick unchanged',
        'overload': 'At tick750 before second burst: four soup portions free, one active soup; real closure retained accepted work',
        'pause': 'Manual pause preserved through risk lesson; Resume works after acknowledgement',
        'latePayment': 'Actual burger paid22/24 and explained by chef',
        'scope': 'Browser interaction verified through reopening lesson; closure and layout balance verified by full pure simulations'
    },
    'screenshots': ['captures/live-training-order.jpg', 'captures/live-training-overload.jpg'],
    'animation': 'captures/mentor-arrow.gif: 24 distinct native UI frames at120ms; presenter fixture without 3D world',
    'httpFilesVerified': len(read('local-delivery.json')),
    'historical': 'Previous studies and mentor-package-qa belong to previous schedule; new layout evidence is separate',
    'publication': 'Local only; main and gh-pages unchanged'
}
(folder / 'training-package-qa.json').write_text(json.dumps(qa, ensure_ascii=False, indent=2), encoding='utf-8')
