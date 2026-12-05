"""Stage reduced room shells, preserving material islands and socket geometry."""
import bpy,bmesh,json,math
from pathlib import Path
from mathutils import Vector
from mathutils.bvhtree import BVHTree
R=Path(__file__).resolve().parents[2];ROOT=R/'outputs/GEOMETRY-QA/reduction'
for name in ['room','kitchen-a','kitchen-b','kitchen-c']:
 folder=ROOT/name;folder.mkdir(parents=True,exist_ok=True)
 path=R/'game/Assets/Art'/('G1Import' if name=='room' else 'KitchenConfigurations')/(name+'.fbx')
 dense=R/'work/backups/before-model-reduction'/path.relative_to(R)
 if dense.exists():path=dense
 bpy.ops.wm.read_factory_settings(use_empty=True);bpy.ops.import_scene.fbx(filepath=str(path));s=bpy.context.scene
 high=next(o for o in s.objects if o.type=='MESH');original_name=high.name;high.name=original_name+'_SOURCE'
 low=high.copy();low.data=high.data.copy();s.collection.objects.link(low);low.name=original_name
 def tris(o):o.data.calc_loop_triangles();return len(o.data.loop_triangles)
 before=tris(high);bpy.ops.object.select_all(action='DESELECT');low.select_set(True);bpy.context.view_layer.objects.active=low
 bm=bmesh.new();bm.from_mesh(low.data);bmesh.ops.remove_doubles(bm,verts=list(bm.verts),dist=1e-6);bm.to_mesh(low.data);bm.free()
 dec=low.modifiers.new('Reduce bevel tessellation','DECIMATE');dec.ratio=.50;dec.use_collapse_triangulate=True;bpy.ops.object.modifier_apply(modifier=dec.name)
 # Room openings must remain clear even very close to their contractual edges.
 pts=[low.matrix_world@v.co for v in low.data.vertices];polys=[tuple(p.vertices) for p in low.data.polygons]
 tree=BVHTree.FromPolygons(pts,polys);mxs=[1.5] if name in ['room','kitchen-a'] else [-1.5] if name=='kitchen-b' else [-1.5,1.5]
 # Imported FBX geometry uses calibrated Blender axes again.
 rays=0
 for mx in mxs:
  for xi in range(9):
   for zi in range(7):
    for y,d in [(1.9,1),(2.3,-1)]:
     p=Vector((mx-.649+xi*1.298/8,y,.431+zi*.648/6))
     assert tree.ray_cast(p,Vector((0,d,0)),.41)[0] is None,(name,list(p));rays+=1
 # Same camera and studio lighting for actual before/after geometry.
 s.render.engine='CYCLES';s.cycles.samples=16;s.render.resolution_x=1024;s.render.resolution_y=768;s.render.resolution_percentage=100;s.render.film_transparent=True
 w=bpy.data.worlds.new('Room review');w.use_nodes=True;w.node_tree.nodes['Background'].inputs[1].default_value=.5;s.world=w
 for loc,power in [((-3,-4,7),700),((4,1,6),500)]:
  bpy.ops.object.light_add(type='AREA',location=loc);l=bpy.context.object;l.data.energy=power;l.data.size=5;l.rotation_euler=(Vector((0,0,.8))-l.location).to_track_quat('-Z','Y').to_euler()
 bpy.ops.object.camera_add();s.camera=bpy.context.object;s.camera.data.type='ORTHO';s.camera.data.ortho_scale=8.5
 for side,loc in [('front',(8,-10,8)),('rear',(-8,10,7))]:
  s.camera.location=loc;s.camera.rotation_euler=(Vector((0,0,1))-s.camera.location).to_track_quat('-Z','Y').to_euler()
  for version,visible in [('before',high),('after',low)]:
   high.hide_render=visible!=high;low.hide_render=visible!=low;s.render.filepath=str(folder/(side+'-'+version+'.png'));bpy.ops.render.render(write_still=True)
 high.hide_render=True;high.hide_set(True);bpy.ops.object.select_all(action='DESELECT');low.select_set(True);bpy.context.view_layer.objects.active=low
 bpy.ops.export_scene.fbx(filepath=str(folder/(name+'.fbx')),use_selection=True,object_types={'MESH'},axis_forward='-Z',axis_up='Y',apply_unit_scale=True,global_scale=1,add_leaf_bones=False,bake_anim=False,path_mode='RELATIVE')
 bpy.ops.export_scene.gltf(filepath=str(folder/(name+'.glb')),export_format='GLB',use_selection=True,export_animations=False)
 bpy.ops.wm.save_as_mainfile(filepath=str(folder/(name+'.blend')))
 report={'id':name,'beforeTriangles':before,'afterTriangles':tris(low),'clearRays':rays,'materials':[m.name for m in low.data.materials]}
 (folder/'report.json').write_text(json.dumps(report,indent=2));print('ROOM_REDUCED',json.dumps(report),flush=True)
