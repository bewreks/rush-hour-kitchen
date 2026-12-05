import bpy,json,hashlib
from pathlib import Path
from mathutils import Vector
R=Path(__file__).resolve().parents[2];ROOT=R/'outputs/3d-assets-v2/kitchens'
MOD=R/'outputs/3d-assets-v1/modular-stations/serving-hatch.glb'
records=[]
for key in 'ABC':
 folder=ROOT/key;bpy.ops.wm.open_mainfile(filepath=str(folder/('kitchen-'+key.lower()+'.blend')))
 s=bpy.context.scene
 for socket in json.loads(s['serving_sockets']):
  bpy.ops.import_scene.gltf(filepath=str(MOD))
  for obj in bpy.context.selected_objects:
   if obj.type=='MESH':obj.location+=Vector(socket['mountBlenderM'])
 s.render.engine='CYCLES';s.cycles.samples=16;s.render.resolution_x=1024;s.render.resolution_y=768;s.render.resolution_percentage=100
 for name,pos in [('front',(8,-10,8)),('rear',(-8,10,7)),('side',(8,8,7))]:
  s.camera.location=pos;s.camera.rotation_euler=(Vector((0,0,1))-s.camera.location).to_track_quat('-Z','Y').to_euler();s.camera.data.ortho_scale=8.5
  path=folder/(name+'.png');s.render.filepath=str(path);bpy.ops.render.render(write_still=True)
  records.append({'path':str(path.relative_to(R)),'sha256':hashlib.sha256(path.read_bytes()).hexdigest()})
(R/'outputs/GEOMETRY-QA/room-views.json').write_text(json.dumps({'moduleSha256':hashlib.sha256(MOD.read_bytes()).hexdigest(),'renders':records},indent=2))
print('ROOM_VIEWS_REFRESHED',flush=True)
