"""Install reviewed staged runtime files with an immutable project-local backup."""
from pathlib import Path
import json,shutil,hashlib
R=Path(__file__).resolve().parents[2];ROOT=R/'outputs/GEOMETRY-QA/reduction';BACK=R/'work/backups/before-model-reduction'
assert json.loads((ROOT/'skin-validation.json').read_text())['passed']
metrics=json.loads((ROOT/'visual-metrics.json').read_text());assert min(m['silhouetteIoU'] for m in metrics)>.99
names=['fridge','prep-counter','single-stove','assembly-counter','chef-prep','chef-cook','room','kitchen-a','kitchen-b','kitchen-c'];records=[]
def backup(path):
 if path.exists():
  dest=BACK/path.relative_to(R);dest.parent.mkdir(parents=True,exist_ok=True)
  if not dest.exists():shutil.copy2(path,dest)
def install(source,dest):
 backup(dest);dest.parent.mkdir(parents=True,exist_ok=True);shutil.copy2(source,dest)
 records.append({'path':str(dest.relative_to(R)),'sha256':hashlib.sha256(dest.read_bytes()).hexdigest()})
backup(R/'outputs/3d-assets-v1/kitchen-scene/kitchen.blend')
for name in names:
 folder=ROOT/name;report=json.loads((folder/'report.json').read_text());assert report['afterTriangles']<report['beforeTriangles']
 dest=R/'game/Assets/Art'/('KitchenConfigurations' if name.startswith('kitchen-') else 'G1Import')/(name+'.fbx');install(folder/(name+'.fbx'),dest)
 if name in names[:6]:
  for texture in (R/'game/Assets/Art/G1Import/Textures'/name).glob('*.png'):
   kind='normal' if 'normal' in texture.name else 'basecolor';install(folder/(kind+'.png'),texture)
  if not name.startswith('chef'):install(folder/(name+'.glb'),R/'outputs/3d-assets-v1/modular-stations'/(name+'.glb'))
 elif name=='room':install(folder/'room.glb',R/'outputs/3d-assets-v1/kitchen-scene/room.glb')
 else:
  key=name[-1].upper();install(folder/(name+'.glb'),R/'outputs/3d-assets-v2/kitchens'/key/(name+'.glb'))
manifest=R/'game/Assets/Art/G1Import/source-import-manifest.json';backup(manifest);data=json.loads(manifest.read_text());data['geometryOptimization']={'date':'2026-12-05','reports':'outputs/GEOMETRY-QA/reduction','method':'Weld split seams, reduce geometry, new UVs and selected-to-active albedo/normal baking; preserve original skeleton/clips. Room bevel reduction.'};manifest.write_text(json.dumps(data,indent=2)+'\n')
(ROOT/'installed-files.json').write_text(json.dumps({'backup':str(BACK.relative_to(R)),'files':records},indent=2));print('REDUCTION_INSTALLED',len(records))
