"""Rebuild exact v2 room shells from the accepted scene; sources stay read-only."""
import bpy,json,math,hashlib
from pathlib import Path
from mathutils import Vector
from mathutils.bvhtree import BVHTree
R=Path(__file__).resolve().parents[1]
SOURCE=R/'outputs/3d-assets-v1/kitchen-scene/kitchen.blend'
if not SOURCE.exists(): SOURCE=R/'outputs/3d-assets-v2/kitchens/source/accepted-kitchen.blend'
OUT=R/'outputs/3d-assets-v2/kitchens';ART=R/'game/Assets/Art/KitchenConfigurations'
OUT.mkdir(parents=True,exist_ok=True);ART.mkdir(parents=True,exist_ok=True)
PROPS=['fridge','prep-counter','single-stove','assembly-counter','serving-hatch','chef-prep','chef-cook']
CONFIGS={'A':{'hatches':[6],'blocked':[]},'B':{'hatches':[0],'blocked':[[x,y] for x in range(4,6) for y in range(3,5)]},'C':{'hatches':[0,6],'blocked':[[x,y] for x in range(4,6) for y in range(5,8)]}}
REPORT={'source':str(SOURCE.relative_to(R)),'sourceSha256':hashlib.sha256(SOURCE.read_bytes()).hexdigest(),'generator':'Blender '+bpy.app.version_string,'unitM':.5,'rooms':[]}

def cube(name,loc,dimensions,material,bevel=.012):
 bpy.ops.mesh.primitive_cube_add(size=1,location=loc);o=bpy.context.object;o.name=name;o.dimensions=dimensions
 bpy.ops.object.transform_apply(location=False,rotation=False,scale=True);o.data.materials.append(bpy.data.materials[material])
 if bevel:
  m=o.modifiers.new('Soft crafted edges','BEVEL');m.width=bevel;m.segments=2
 return o

def bvh(objects):
 vertices=[];polygons=[];graph=bpy.context.evaluated_depsgraph_get()
 for o in objects:
  evaluated=o.evaluated_get(graph);mesh=evaluated.to_mesh();offset=len(vertices)
  vertices.extend(o.matrix_world@v.co for v in mesh.vertices)
  polygons.extend(tuple(offset+i for i in p.vertices) for p in mesh.polygons)
  evaluated.to_mesh_clear()
 return BVHTree.FromPolygons(vertices,polygons)

for key,cfg in CONFIGS.items():
 bpy.ops.wm.open_mainfile(filepath=str(SOURCE));s=bpy.context.scene
 hatch=bpy.data.objects['serving-hatch'];hatch.data=hatch.data.copy();hatch.name='Review module source'
 for o in list(s.objects):
  if o.type=='ARMATURE' or any(o.name.startswith(n) for n in PROPS) or (o.type=='MESH' and o.name.startswith('Rear wall')):bpy.data.objects.remove(o,do_unlink=True)
 openings=[];sockets=[]
 for anchor in cfg['hatches']:
  mount=-2.5+(anchor+2)*.5;openings.append((mount-1,mount+1))
  sockets.append({'stationId':('serving-hatch' if key!='C' else 'serving-hatch-west' if anchor==0 else 'serving-hatch-east'),'anchor':[anchor,8],'rotation':0,'mountBlenderM':[mount,2.075,0],'mountUnityM':[-mount,0,-2.075],'socketXBlenderM':[mount-1,mount+1],'socketZBlenderM':[0,1.52],'clearXBlenderM':[mount-.65,mount+.65],'clearZBlenderM':[.43,1.08],'wallYM':[2,2.15],'floorReservationTiles':0,'replaceable':True,'lampRemoved':True})
 last=-2.575
 for index,(left,right) in enumerate(openings):
  if left>last:cube('Rear wall solid '+str(index),((last+left)/2,2.075,1.3),(left-last,.15,2.6),'Cream plaster',0)
  cube('Rear wall lintel '+str(index),((left+right)/2,2.075,(1.52+2.6)/2),(right-left,.15,2.6-1.52),'Cream plaster',0)
  last=right
 if last<2.575:cube('Rear wall solid end',((last+2.575)/2,2.075,1.3),(2.575-last,.15,2.6),'Cream plaster',0)
 for x in range(10):
  cx=-2.25+x*.5
  if any(cx+.245>left and cx-.245<right for left,right in openings):continue
  for z in range(3):cube(f'Rear wall tile {x}-{z}',(cx,1.989,.13+z*.25),(.49,.032,.24),'Terracotta '+str((x+z)%4),.004)
 if key=='B':
  cube('Fixed island base',(0,0,.435),(1,1,.87),'Muted teal trim',.018)
  cube('Fixed island worktop',(0,0,.905),(1,1,.07),'Warm oak',.018)
 if key=='C':
  cube('Fixed rear divider',(0,1.25,.65),(1,1.5,1.3),'Cream plaster',.012)
  cube('Fixed rear divider cap',(0,1.25,1.325),(1,1.5,.05),'Muted teal trim',.012)
 # Keep review hatch meshes independent and excluded from every room export.
 for index,socket in enumerate(sockets):
  o=hatch.copy();o.data=hatch.data;s.collection.objects.link(o);o.name='Review hatch '+str(index)
  o.location.x+=socket['mountBlenderM'][0]-1.5
 bpy.data.objects.remove(hatch,do_unlink=True)
 architecture=[o for o in s.objects if o.type=='MESH' and not o.name.startswith('Review hatch')]
 tree=bvh(architecture);checks=[]
 for socket in sockets:
  mx=socket['mountBlenderM'][0]
  clear=True
  for xi in range(5):
   for zi in range(5):
    p=Vector((mx-.58+xi*.29,1.80,.48+zi*.1375));hit=tree.ray_cast(p,Vector((0,1,0)),.55)[0]
    clear=clear and hit is None
  assert clear,('blocked opening',key,socket)
  roof=tree.ray_cast(Vector((mx,1.8,1.8)),Vector((0,1,0)),.55)[0]
  assert roof is not None,('no lintel',key,socket)
  checks.append({'stationId':socket['stationId'],'clearFrontToRear25Rays':clear,'lintelPositiveControl':True})
 for x,y in cfg['blocked']:
  point=Vector((-2.25+x*.5,-1.75+y*.5,3));hit=tree.ray_cast(point,Vector((0,0,-1)),5)[0]
  assert hit is not None and hit.z>.8,('missing obstacle',key,x,y,hit)
 # Photo review keeps separate modules, then room-only file excludes them entirely.
 folder=OUT/key;folder.mkdir(exist_ok=True)
 s.render.engine='CYCLES';s.cycles.samples=12;s.cycles.use_denoising=True;s.render.resolution_x=1024;s.render.resolution_y=768;s.render.resolution_percentage=100
 s.camera.data.ortho_scale=8.5;s.camera.location=(8,-10,8);target=Vector((0,0,1.0));s.camera.rotation_euler=(target-s.camera.location).to_track_quat('-Z','Y').to_euler()
 s.render.filepath=str(folder/'front.png');bpy.ops.render.render(write_still=True)
 s.camera.location=(-8,10,7);s.camera.rotation_euler=(target-s.camera.location).to_track_quat('-Z','Y').to_euler();s.render.filepath=str(folder/'rear.png');bpy.ops.render.render(write_still=True)
 s.camera.location=(8,8,7);s.camera.rotation_euler=(target-s.camera.location).to_track_quat('-Z','Y').to_euler();s.render.filepath=str(folder/'side.png');bpy.ops.render.render(write_still=True)
 for o in list(s.objects):
  if o.name.startswith('Review hatch'):bpy.data.objects.remove(o,do_unlink=True)
 for socket in sockets:
  bpy.ops.object.empty_add(location=socket['mountBlenderM']);bpy.context.object.name='Socket '+socket['stationId']
 s.camera.location=(8,-10,8);s.camera.rotation_euler=(target-s.camera.location).to_track_quat('-Z','Y').to_euler()
 s['configuration_id']=key;s['blocked_tiles']=json.dumps(cfg['blocked']);s['serving_sockets']=json.dumps(sockets)
 bpy.ops.wm.save_as_mainfile(filepath=str(folder/('kitchen-'+key.lower()+'.blend')))
 bpy.ops.object.select_all(action='DESELECT')
 for o in architecture:o.select_set(True)
 # Apply existing bevels before joining so the geometry exported to Unity matches the review.
 for o in architecture:
  bpy.context.view_layer.objects.active=o
  for modifier in list(o.modifiers):bpy.ops.object.modifier_apply(modifier=modifier.name)
 bpy.context.view_layer.objects.active=next(o for o in architecture if o.name=='Floor foundation');bpy.ops.object.join();room=bpy.context.object;room.name='RoomArchitecture'
 bounds=[room.matrix_world@Vector(c) for c in room.bound_box]
 bpy.ops.export_scene.fbx(filepath=str(ART/('kitchen-'+key.lower()+'.fbx')),use_selection=True,object_types={'MESH'},axis_forward='-Z',axis_up='Y',apply_unit_scale=True,global_scale=1,add_leaf_bones=False,bake_anim=False,path_mode='RELATIVE',embed_textures=False)
 bpy.ops.export_scene.gltf(filepath=str(folder/('kitchen-'+key.lower()+'.glb')),export_format='GLB',use_selection=True,export_animations=False,export_apply=True,export_materials='EXPORT')
 manifest={'id':key,'roomM':[5,4],'tileM':.5,'tiles':[10,8],'blocked':cfg['blocked'],'sockets':sockets,'checks':checks,'windowMergedIntoRoom':False,'meshBoundsBlenderM':{'min':[min(v[i] for v in bounds) for i in range(3)],'max':[max(v[i] for v in bounds) for i in range(3)]},'vertices':len(room.data.vertices),'triangles':sum(len(p.vertices)-2 for p in room.data.polygons),'files':{'blend':'kitchen-'+key.lower()+'.blend','glb':'kitchen-'+key.lower()+'.glb','fbx':str((ART/('kitchen-'+key.lower()+'.fbx')).relative_to(R))}}
 (folder/'socket-manifest.json').write_text(json.dumps(manifest,ensure_ascii=False,indent=2),encoding='utf-8');REPORT['rooms'].append(manifest)
 print('KITCHEN_CONFIG_READY',key,flush=True)
assert hashlib.sha256(SOURCE.read_bytes()).hexdigest()==REPORT['sourceSha256']
(OUT/'verification.json').write_text(json.dumps(REPORT,ensure_ascii=False,indent=2),encoding='utf-8')
print('KITCHEN_CONFIGS_ALL_READY',flush=True)
