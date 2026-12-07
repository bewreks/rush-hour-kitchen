"""Compact authored tutorial shell; reuses existing room materials/parts, never changes the source."""
import bpy,json,hashlib
from pathlib import Path
from mathutils import Vector
from mathutils.bvhtree import BVHTree
R=Path(__file__).resolve().parents[2];source=R/'outputs/3d-assets-v2/kitchens/source/accepted-kitchen.blend';out=R/'outputs/tutorial-kitchen';out.mkdir(parents=True,exist_ok=True)
original=hashlib.sha256(source.read_bytes()).hexdigest();bpy.ops.wm.open_mainfile(filepath=str(source));scene=bpy.context.scene
hatch=bpy.data.objects['serving-hatch'];hatch.data=hatch.data.copy();hatch.name='Review module source'
props=['fridge','prep-counter','single-stove','assembly-counter','chef-prep','chef-cook']
for o in list(scene.objects):
 if o.type=='ARMATURE' or any(o.name.startswith(n) for n in props) or (o.type=='MESH' and o.name.startswith('Rear wall')):bpy.data.objects.remove(o,do_unlink=True)
for o in list(scene.objects):
 if o.name.startswith('Floor tile') and (o.location.x>1.5 or o.location.y>1):bpy.data.objects.remove(o,do_unlink=True)
 elif o.name.startswith('Left wall tile') and o.location.y>1:bpy.data.objects.remove(o,do_unlink=True)
def resize(name,loc,dimensions):
 o=bpy.data.objects[name];o.location=loc;o.dimensions=dimensions;bpy.context.view_layer.objects.active=o;bpy.ops.object.select_all(action='DESELECT');o.select_set(True);bpy.ops.object.transform_apply(location=False,rotation=False,scale=True)
resize('Floor foundation',(-.5,-.5,-.11),(4.16,3.16,.2));resize('Grout bed',(-.5,-.5,-.016),(4,3,.028));resize('Left wall',(-2.575,-.5,1.3),(.15,3.15,2.6));resize('Left upper trim',(-2.575,-.5,2.61),(.22,3.22,.12));resize('Rear upper trim',(-.5,1.075,2.61),(4.2,.22,.12))
bpy.data.objects['Rear corner trim cap'].location.y=1.075;bpy.data.objects['Right corner trim'].location.x=1.575;bpy.data.objects['Right corner trim'].location.y=1.075
# Keep the decorative window entirely in front of both permitted fridge orientations.
# No change to room dimensions, equipment slots, working approaches or the serving socket.
window=[o for o in scene.objects if o.type=='MESH' and o.name.startswith('Window ')]
for o in window:o.location.y-=.55
bpy.context.view_layer.update()
window_bounds=[o.matrix_world@Vector(v) for o in window for v in o.bound_box]
assert max(v.y for v in window_bounds)+.5<.35
assert min(v.y for v in window_bounds)+.5>-1.5
for o in scene.objects:
 if o.name.startswith(('Spice','Cylinder')):o.location.y-=1

def cube(name,loc,size,mat):
 bpy.ops.mesh.primitive_cube_add(size=1,location=loc);o=bpy.context.object;o.name=name;o.dimensions=size;bpy.ops.object.transform_apply(location=False,rotation=False,scale=True);o.data.materials.append(bpy.data.materials[mat]);return o
cube('Rear wall left',(-1.5375,1.075,1.3),(2.075,.15,2.6),'Cream plaster');cube('Rear wall right',(1.5375,1.075,1.3),(.075,.15,2.6),'Cream plaster');cube('Rear wall lintel',(.5,1.075,2.06),(2,.15,1.08),'Cream plaster')
for x in range(4):
 for z in range(3):cube(f'Rear wall tile {x}-{z}',(-2.25+x*.5,.989,.13+z*.25),(.49,.032,.24),'Terracotta '+str((x+z)%4))
# Use the current independent hatch, not the historical review prop embedded in the room source.
bpy.data.objects.remove(hatch,do_unlink=True)
hatch_source=R/'outputs/3d-assets-v1/modular-stations/serving-hatch.blend'
if not hatch_source.exists():hatch_source=R.parents[1]/'outputs/3d-assets-v1/modular-stations/serving-hatch.blend'
with bpy.data.libraries.load(str(hatch_source),link=False) as (src,dst):dst.objects=list(src.objects)
parts=[o for o in dst.objects if o and o.type=='MESH']
bpy.ops.object.select_all(action='DESELECT')
for o in parts:
 scene.collection.objects.link(o);matrix=o.matrix_world.copy();o.parent=None;o.matrix_world=matrix;o.select_set(True)
bpy.context.view_layer.objects.active=parts[0];bpy.ops.object.join();hatch=bpy.context.object;hatch.name='Review module source'
bounds=[hatch.matrix_world@Vector(c) for c in hatch.bound_box];center=Vector(((min(v.x for v in bounds)+max(v.x for v in bounds))/2,(min(v.y for v in bounds)+max(v.y for v in bounds))/2,min(v.z for v in bounds)))
hatch.location+=Vector((.5,1.075,0))-center

architecture=[o for o in scene.objects if o.type=='MESH' and o!=hatch]
# Center the editable shell and exports; the presentation adapter places it at the logical grid origin.
for o in architecture+[hatch]:o.location.x+=.5;o.location.y+=.5
vertices=[];polys=[];graph=bpy.context.evaluated_depsgraph_get()
for o in architecture:
 obj=o.evaluated_get(graph);m=obj.to_mesh();offset=len(vertices);vertices.extend(o.matrix_world@v.co for v in m.vertices);polys.extend(tuple(offset+i for i in p.vertices) for p in m.polygons);obj.to_mesh_clear()
tree=BVHTree.FromPolygons(vertices,polys);rays=[]
for x in range(5):
 for z in range(5):rays.append(tree.ray_cast(Vector((1-.58+x*.29,1.3,.48+z*.1375)),Vector((0,1,0)),.55)[0] is None)
assert all(rays);assert tree.ray_cast(Vector((1,1.3,1.8)),Vector((0,1,0)),.55)[0] is not None
assert len([o for o in architecture if o.name.startswith('Floor tile')])==48
scene.render.engine='CYCLES';scene.cycles.samples=12;scene.cycles.use_denoising=True;scene.render.resolution_x=800;scene.render.resolution_y=600;scene.render.resolution_percentage=100;scene.render.film_transparent=True
for name,loc in [('front',(8,-10,8)),('rear',(-8,10,7)),('side',(8,8,7))]:
 scene.camera.location=loc;scene.camera.data.ortho_scale=7;scene.camera.rotation_euler=(Vector((0,0,1))-scene.camera.location).to_track_quat('-Z','Y').to_euler();scene.render.filepath=str(out/(name+'.png'));bpy.ops.render.render(write_still=True)
bpy.data.objects.remove(hatch,do_unlink=True);bpy.ops.object.empty_add(location=(1,1.575,0));bpy.context.object.name='Socket serving-hatch'
bpy.ops.wm.save_as_mainfile(filepath=str(out/'tutorial-kitchen.blend'));bpy.ops.object.select_all(action='DESELECT')
for o in architecture:
 o.select_set(True);bpy.context.view_layer.objects.active=o
 for m in list(o.modifiers):bpy.ops.object.modifier_apply(modifier=m.name)
bpy.context.view_layer.objects.active=bpy.data.objects['Floor foundation'];bpy.ops.object.join();room=bpy.context.object;room.name='TutorialRoomArchitecture';bpy.ops.object.transform_apply(location=True,rotation=True,scale=True)
art=R/'game/Assets/Art/KitchenConfigurations/kitchen-t.fbx';bpy.ops.export_scene.fbx(filepath=str(art),use_selection=True,object_types={'MESH'},axis_forward='-Z',axis_up='Y',apply_unit_scale=True,global_scale=1,add_leaf_bones=False,bake_anim=False,path_mode='RELATIVE',embed_textures=False);bpy.ops.export_scene.gltf(filepath=str(out/'tutorial-kitchen.glb'),export_format='GLB',use_selection=True,export_animations=False,export_apply=True)
assert hashlib.sha256(source.read_bytes()).hexdigest()==original
(out/'serving-hatch.socket.json').write_text(json.dumps(dict(roomM=[4,3],tiles=[8,6],tileM=.5,pivot='floor center',logicalAnchor=[4,6],localMountBlenderM=[1,1.575,0],worldMountUnityM=[-.5,0,-1.075],roomWorldOffsetUnityM=[.5,0,.5],localWallY=[1.5,1.65],clearLocalX=[.35,1.65],clearZ=[.43,1.08],floorReservationTiles=0,windowMergedIntoRoom=False,lampRemoved=True,clearRays25=all(rays),lintelPositiveControl=True,sourceSha256=original),indent=2))
print('TUTORIAL_ROOM_READY',flush=True)
