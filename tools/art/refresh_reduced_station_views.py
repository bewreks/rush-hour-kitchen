"""Render reduced props with the original layout camera; update all quarter-turn previews."""
import bpy,json,math
from pathlib import Path
from mathutils import Vector,Matrix
from bpy_extras.object_utils import world_to_camera_view
R=Path(__file__).resolve().parents[2];UI=R/'outputs/ui-prototype/assets';SRC=R/'outputs/3d-assets-v1';ROOT=R/'outputs/GEOMETRY-QA/reduction'
bpy.ops.wm.open_mainfile(filepath=str(SRC/'kitchen-scene/kitchen.blend'))
s=bpy.context.scene;s.cycles.samples=16
names=['fridge','prep-counter','single-stove','assembly-counter'];all_models=names+['serving-hatch','chef-prep','chef-cook'];meshes=[o for o in s.objects if o.type=='MESH']
metadata=json.loads((UI/'layout-metadata.json').read_text());rotations=json.loads((UI/'layout-rotations.json').read_text())
for name in names:
 obj=bpy.data.objects[name];saved=obj.matrix_world.copy();pivot=saved.translation.copy()
 for turn in range(4):
  obj.matrix_world=Matrix.Translation(pivot)@Matrix.Rotation(turn*math.pi/2,4,'Z')@Matrix.Translation(-pivot)@saved;bpy.context.view_layer.update()
  for other in meshes:other.hide_render=other!=obj
  filename=name+'-layer.png' if turn==0 else name+'-r'+str(turn*90)+'-layer.png';s.render.filepath=str(UI/filename);bpy.ops.render.render(write_still=True)
  corners=[obj.matrix_world@Vector(c) for c in obj.bound_box];projected=[world_to_camera_view(s,s.camera,v) for v in corners]
  row={'file':filename,'bounds':{'left':min(v.x for v in projected)*100,'top':(1-max(v.y for v in projected))*100,'width':(max(v.x for v in projected)-min(v.x for v in projected))*100,'height':(max(v.y for v in projected)-min(v.y for v in projected))*100},'dimensions':[max(v[i] for v in corners)-min(v[i] for v in corners) for i in range(3)],'foot':rotations[name][str(turn)]['foot']}
  rotations[name][str(turn)]=row
  if turn==0:metadata[name].update({k:row[k] for k in ['bounds','dimensions']})
 obj.matrix_world=saved
for name in ['chef-prep','chef-cook']:
 for other in meshes:other.hide_render=other.name!=name
 s.render.filepath=str(UI/(name+'-layer.png'));bpy.ops.render.render(write_still=True)
for path,data,prefix in [('layout-metadata.json',metadata,None),('layout-data.js',metadata,'window.KITCHEN_LAYOUT = '),('layout-rotations.json',rotations,None),('layout-rotations.js',rotations,'window.KITCHEN_ROTATIONS = ')]:
 (UI/path).write_text((prefix+json.dumps(data)+';\n') if prefix else json.dumps(data,indent=2))
# Full master scene retains its original native architecture as the dense editable source.
for obj in meshes:obj.hide_render=False
s.render.filepath=str(SRC/'kitchen-scene/preview.png');bpy.ops.render.render(write_still=True)
print('REDUCED_STATION_VIEWS_REFRESHED',flush=True)
