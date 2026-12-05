import bpy,json,shutil,runpy
from pathlib import Path
from mathutils import Vector,Matrix
R=Path(__file__).resolve().parents[2];OUT=R/'outputs/GEOMETRY-QA';SRC=R/'outputs/3d-assets-v1';MOD=SRC/'modular-stations'
paths=[SRC/'kitchen-scene/kitchen.blend',MOD/'serving-hatch.blend',MOD/'serving-hatch.glb',R/'game/Assets/Art/G1Import/serving-hatch.fbx']
backup=R/'work/backups/before-hatch-relief';backup.mkdir(parents=True,exist_ok=True)
for path in paths:
 dest=backup/path.name
 if not dest.exists():shutil.copy2(path,dest)
bpy.ops.wm.open_mainfile(filepath=str(paths[0]));s=bpy.context.scene
o=runpy.run_path(str(Path(__file__).with_name('hatch_geometry.py')))['rebuild_hatch']()
pts=[o.matrix_world@v.co for v in o.data.vertices]
report={'bounds':{'min':[min(v[i] for v in pts) for i in range(3)],'max':[max(v[i] for v in pts) for i in range(3)]},'clearRays':0,'beforeTriangles':15876}
assert all(2-1e-6<=v.y<=2.15+1e-6 and .5-1e-6<=v.x<=2.5+1e-6 and 0-1e-6<=v.z<=1.52+1e-6 for v in pts)
def check_rays():
 bpy.context.view_layer.update();deps=bpy.context.evaluated_depsgraph_get();n=0
 for xi in range(15):
  for zi in range(9):
   for y,d in [(1.9,1),(2.3,-1)]:
    hit,*rest=s.ray_cast(deps,Vector((.851+xi*(1.298/14),y,.431+zi*(.648/8))),Vector((0,d,0)),distance=.41)
    assert not hit,rest;n+=1
 return n
report['clearRays']=check_rays();o.data.calc_loop_triangles();report['afterTriangles']=len(o.data.loop_triangles)
bpy.ops.wm.save_as_mainfile(filepath=str(paths[0]))
def photograph(name,loc):
 s.render.engine='CYCLES';s.cycles.samples=24;s.render.resolution_x=1000;s.render.resolution_y=800;s.render.resolution_percentage=100
 s.camera.location=loc;s.camera.rotation_euler=(Vector((1.5,2.075,.85))-s.camera.location).to_track_quat('-Z','Y').to_euler();s.camera.data.ortho_scale=2.7
 s.render.filepath=str(OUT/name);bpy.ops.render.render(write_still=True)
photograph('hatch-after.png',(4,-2,2.4))
photograph('hatch-rear.png',(-1,5,2.4))
photograph('hatch-side.png',(5,0,1.6))
# Export only the replaceable module. Room shells and mounting metadata stay intact.
bpy.ops.object.select_all(action='DESELECT');o.select_set(True);bpy.context.view_layer.objects.active=o
o.matrix_world=Matrix.Translation(Vector((-1.5,-2.075,0)))@o.matrix_world
bpy.ops.export_scene.gltf(filepath=str(paths[2]),export_format='GLB',use_selection=True,export_animations=False,export_apply=True)
bpy.ops.export_scene.fbx(filepath=str(paths[3]),use_selection=True,object_types={'MESH'},axis_forward='-Z',axis_up='Y',apply_unit_scale=True,global_scale=1,add_leaf_bones=False,bake_anim=False,path_mode='RELATIVE')
for other in list(bpy.data.objects):
 if other!=o:bpy.data.objects.remove(other,do_unlink=True)
used_materials={slot.material for slot in o.material_slots}
for mesh in list(bpy.data.meshes):
 if mesh!=o.data:bpy.data.meshes.remove(mesh)
for material in list(bpy.data.materials):
 if material not in used_materials:bpy.data.materials.remove(material)
for image in list(bpy.data.images):bpy.data.images.remove(image)
bpy.data.orphans_purge(do_recursive=True)
s['wall_socket_contract']=(MOD/'serving-hatch.socket.json').read_text();bpy.ops.wm.save_as_mainfile(filepath=str(paths[1]))
# Verify the actual delivered GLB and FBX after round-trip importing.
for path in paths[2:]:
 bpy.ops.wm.read_factory_settings(use_empty=True);s=bpy.context.scene
 if path.suffix=='.glb':bpy.ops.import_scene.gltf(filepath=str(path))
 else:bpy.ops.import_scene.fbx(filepath=str(path))
 meshes=[o for o in s.objects if o.type=='MESH'];assert len(meshes)==1
 o=meshes[0];o.location+=Vector((1.5,2.075,0));report[path.suffix+'ClearRays']=check_rays()
 mesh=o.data;mesh.calc_loop_triangles();assert len(mesh.loop_triangles)==report['afterTriangles']
(OUT/'hatch-verification.json').write_text(json.dumps(report,indent=2))
for path in paths[1:3]:shutil.copy2(path,OUT/path.name)
print('HATCH_RELIEF_PASS',json.dumps(report),flush=True)
