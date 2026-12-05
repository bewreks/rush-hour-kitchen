"""Keep the local kitchen master and editable room files in sync with reduced meshes."""
import bpy,json,shutil
from pathlib import Path
R=Path(__file__).resolve().parents[2];ROOT=R/'outputs/GEOMETRY-QA/reduction';SRC=R/'outputs/3d-assets-v1';BACK=R/'work/backups/before-model-reduction'
path=SRC/'kitchen-scene/kitchen.blend';bpy.ops.wm.open_mainfile(filepath=str(path))
for name in ['fridge','prep-counter','single-stove','assembly-counter','chef-prep','chef-cook']:
 old=bpy.data.objects[name];oldmatnames=[m.name for m in old.data.materials];existing=set(bpy.data.objects)
 with bpy.data.libraries.load(str(ROOT/name/(name+'.blend')),link=False) as (available,load):load.objects=[name]
 candidate=load.objects[0];data=candidate.data.copy();groupnames=[g.name for g in candidate.vertex_groups]
 # Remove old groups before assigning the new deform layer, then preserve its indices.
 old.vertex_groups.clear()
 for group in groupnames:old.vertex_groups.new(name=group)
 old.data=data
 for mat,matname in zip(data.materials,oldmatnames):
  previous=bpy.data.materials.get(matname)
  if previous and previous!=mat:previous.name=matname+'_DENSE_ARCHIVE'
  mat.name=matname
 for obj in set(bpy.data.objects)-existing:bpy.data.objects.remove(obj,do_unlink=True)
 old.data.calc_loop_triangles();assert len(old.data.loop_triangles)==json.loads((ROOT/name/'report.json').read_text())['afterTriangles']
bpy.ops.wm.save_as_mainfile(filepath=str(path))
# Keep optimized standalone sources compact, but retain their dense reference meshes.
for folder in [f for f in ROOT.iterdir() if f.is_dir() and (f/(f.name+'.blend')).exists()]:
 staged=folder/(folder.name+'.blend');bpy.ops.wm.open_mainfile(filepath=str(staged))
 bpy.data.orphans_purge(do_recursive=True);bpy.ops.wm.save_as_mainfile(filepath=str(staged),compress=True)
 if folder.name.startswith('kitchen-'):
  key=folder.name[-1].upper();target=R/'outputs/3d-assets-v2/kitchens'/key/(folder.name+'.blend');backup=BACK/target.relative_to(R);backup.parent.mkdir(parents=True,exist_ok=True)
  if not backup.exists():shutil.copy2(target,backup)
  # Retain original cameras, studio/world lighting, sockets and configuration metadata.
  bpy.ops.wm.open_mainfile(filepath=str(backup))
  for obj in list(bpy.context.scene.objects):
   if obj.type=='MESH':bpy.data.objects.remove(obj,do_unlink=True)
  with bpy.data.libraries.load(str(staged),link=False) as (available,load):load.objects=['RoomArchitecture']
  bpy.context.scene.collection.objects.link(load.objects[0]);load.objects[0].hide_render=False;load.objects[0].hide_set(False)
  bpy.ops.wm.save_as_mainfile(filepath=str(target),compress=True)
print('REDUCED_SOURCES_SYNCED',flush=True)
