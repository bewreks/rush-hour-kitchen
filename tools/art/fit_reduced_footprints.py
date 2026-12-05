"""Keep the exact pre-reduction station AABBs and floor grounding after simplification."""
import bpy,json,math,shutil
from pathlib import Path
from mathutils import Vector
R=Path(__file__).resolve().parents[2];ROOT=R/'outputs/GEOMETRY-QA/reduction'
for name in ['fridge','prep-counter','single-stove','assembly-counter']:
 folder=ROOT/name;path=folder/(name+'.blend');bpy.ops.wm.open_mainfile(filepath=str(path));low=bpy.data.objects[name];high=bpy.data.objects[name+'_SOURCE'];s=bpy.context.scene
 def bounds(obj):
  pts=[obj.matrix_world@v.co for v in obj.data.vertices];return [[min(p[i] for p in pts) for i in range(3)],[max(p[i] for p in pts) for i in range(3)]]
 wanted=bounds(high);current=bounds(low);inverse=low.matrix_world.inverted()
 for vertex in low.data.vertices:
  world=low.matrix_world@vertex.co
  for axis in range(3):world[axis]=wanted[0][axis]+(world[axis]-current[0][axis])*(wanted[1][axis]-wanted[0][axis])/(current[1][axis]-current[0][axis])
  vertex.co=inverse@world
 low.data.update();exact=bounds(low);error=max(abs(exact[a][i]-wanted[a][i]) for a in range(2) for i in range(3));assert error<2e-6
 # Submillimetre fit keeps UVs; existing baked maps remain attached to the same corners.
 center=Vector([(wanted[0][i]+wanted[1][i])/2 for i in range(3)]);height=max(wanted[1][2]-wanted[0][2],wanted[1][0]-wanted[0][0])
 for angle in [0,90,180,270]:
  rad=math.radians(angle);s.camera.location=center+Vector((math.sin(rad)*2.5+math.cos(rad)*1.1,-math.cos(rad)*2.5+math.sin(rad)*1.1,1.3))*max(wanted[1][2]-wanted[0][2],.8)
  s.camera.rotation_euler=(center-s.camera.location).to_track_quat('-Z','Y').to_euler();high.hide_render=True;low.hide_render=False;s.render.filepath=str(folder/('rest-'+str(angle)+'-after.png'));bpy.ops.render.render(write_still=True)
 bpy.ops.object.select_all(action='DESELECT');low.select_set(True);bpy.context.view_layer.objects.active=low;saved=low.matrix_world.copy();low.matrix_world.translation-=Vector((saved.translation.x,saved.translation.y,0))
 bpy.ops.export_scene.fbx(filepath=str(folder/(name+'.fbx')),use_selection=True,object_types={'MESH'},axis_forward='-Z',axis_up='Y',apply_unit_scale=True,global_scale=1,add_leaf_bones=False,bake_anim=False,path_mode='RELATIVE')
 bpy.ops.export_scene.gltf(filepath=str(folder/(name+'.glb')),export_format='GLB',use_selection=True,export_animations=False)
 low.matrix_world=saved;bpy.ops.wm.save_as_mainfile(filepath=str(path),compress=True)
 data=json.loads((folder/'report.json').read_text());data['optimizedBounds']=exact;data['maxBoundsDeltaM']=error;data['exactFootprintRestored']=True;(folder/'report.json').write_text(json.dumps(data,indent=2))
 shutil.copy2(folder/(name+'.fbx'),R/'game/Assets/Art/G1Import'/(name+'.fbx'));shutil.copy2(folder/(name+'.glb'),R/'outputs/3d-assets-v1/modular-stations'/(name+'.glb'))
print('EXACT_FOOTPRINTS_PASS',flush=True)
