import bpy,json,shutil
from pathlib import Path
from mathutils import Vector
R=Path(__file__).resolve().parents[2];SRC=R/'outputs/3d-assets-v1';QA=R/'outputs/GEOMETRY-QA'
bpy.ops.wm.open_mainfile(filepath=str(SRC/'kitchen-scene/kitchen.blend'))
s=bpy.context.scene;s.cycles.samples=24;o=bpy.data.objects['serving-hatch']
for obj in s.objects:
 if obj.type=='MESH':obj.hide_render=False;obj.is_holdout=False
s.render.filepath=str(SRC/'kitchen-scene/preview.png');bpy.ops.render.render(write_still=True)
# Keep the material manifest consistent with the new native module.
manifestPath=R/'game/Assets/Art/G1Import/source-import-manifest.json';manifest=json.loads(manifestPath.read_text())
entry=next(a for a in manifest['assets'] if a['id']=='serving-hatch')
entry['materials']=[]
for slot in o.material_slots:
 m=slot.material;bsdf=next(n for n in m.node_tree.nodes if n.type=='BSDF_PRINCIPLED')
 entry['materials'].append({'name':m.name,'color':list(bsdf.inputs['Base Color'].default_value),'images':[]})
manifestPath.write_text(json.dumps(manifest,indent=2)+'\n')
# Update only the changed transparent layer, using the original authored camera.
for obj in s.objects:
 if obj.type=='MESH':
  obj.hide_render=not(obj==o or obj.name.startswith('Rear wall'))
  if obj.name.startswith('Rear wall'):obj.is_holdout=True
s.render.filepath=str(R/'outputs/ui-prototype/assets/serving-hatch-layer.png');bpy.ops.render.render(write_still=True)
for obj in s.objects:
 if obj.type=='MESH':obj.is_holdout=False;obj.hide_render=obj!=o
s.render.film_transparent=True;s.render.resolution_x=512;s.render.resolution_y=512;s.render.resolution_percentage=100
s.camera.location=(4,-3,2.7);s.camera.rotation_euler=(Vector((1.5,2.075,.76))-s.camera.location).to_track_quat('-Z','Y').to_euler();s.camera.data.ortho_scale=2.35
s.render.filepath=str(R/'game/Assets/RushHourKitchen/UI/Resources/UIReference/StationPreviews/hatch-0.png');bpy.ops.render.render(write_still=True)
print('HATCH_ART_REFRESHED',flush=True)
