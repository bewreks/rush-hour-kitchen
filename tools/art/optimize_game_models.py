"""Stage reduced meshes and freshly baked maps; never overwrite runtime assets here."""
import bpy,bmesh,json,sys,math,hashlib
from pathlib import Path
from mathutils import Vector
from mathutils.bvhtree import BVHTree
R=Path(__file__).resolve().parents[2];ROOT=R/'outputs/GEOMETRY-QA/reduction'
TARGETS={'fridge':5000,'prep-counter':6000,'single-stove':8000,'assembly-counter':7000,'chef-prep':13000,'chef-cook':13000}
names=sys.argv[sys.argv.index('--')+1:] if '--' in sys.argv else list(TARGETS)

def activate(o):
 bpy.ops.object.select_all(action='DESELECT');o.hide_set(False);o.select_set(True);bpy.context.view_layer.objects.active=o
def triangles(o):o.data.calc_loop_triangles();return len(o.data.loop_triangles)
def bounds(o):
 pts=[o.matrix_world@v.co for v in o.data.vertices]
 return [[min(p[i] for p in pts) for i in range(3)],[max(p[i] for p in pts) for i in range(3)]]
def studio(s,center,height):
 s.render.engine='CYCLES';s.cycles.samples=16;s.cycles.device='CPU';s.cycles.use_denoising=True
 s.render.resolution_x=512;s.render.resolution_y=512;s.render.resolution_percentage=100;s.render.film_transparent=True
 w=bpy.data.worlds.new('Reduction review world');w.use_nodes=True;w.node_tree.nodes['Background'].inputs[0].default_value=(.65,.60,.52,1);w.node_tree.nodes['Background'].inputs[1].default_value=.5;s.world=w
 for pos,power,size in [((-3,-4,6),450,4),((4,-1,3),200,3),((0,4,5),250,3)]:
  bpy.ops.object.light_add(type='AREA',location=center+Vector(pos));l=bpy.context.object;l.data.energy=power;l.data.shape='DISK';l.data.size=size;l.rotation_euler=(center-l.location).to_track_quat('-Z','Y').to_euler()
 bpy.ops.object.camera_add();s.camera=bpy.context.object;s.camera.data.type='ORTHO';s.camera.data.ortho_scale=height*1.35
 return s.camera

for name in names:
 folder=ROOT/name;folder.mkdir(parents=True,exist_ok=True);character=name.startswith('chef')
 if character:
  bpy.ops.wm.read_factory_settings(use_empty=True);bpy.ops.import_scene.gltf(filepath=str(R/'outputs/3d-assets-v1'/name/'model.glb'))
 else:
  dense=R/'work/backups/before-model-reduction/outputs/3d-assets-v1/kitchen-scene/kitchen.blend'
  bpy.ops.wm.open_mainfile(filepath=str(dense if dense.exists() else R/'outputs/3d-assets-v1/kitchen-scene/kitchen.blend'))
 s=bpy.context.scene;high=bpy.data.objects[name];rig=next((m.object for m in high.modifiers if m.type=='ARMATURE'),None)
 # Keep only the source mesh/rig, removing unrelated room lights and packed models.
 for other in list(bpy.data.objects):
  if other not in [high,rig]:bpy.data.objects.remove(other,do_unlink=True)
 if rig:
  rig.data.pose_position='REST'
  for track in rig.animation_data.nla_tracks:track.mute=True
 source_bounds=bounds(high);height=source_bounds[1][2]-source_bounds[0][2];center=Vector([(source_bounds[0][i]+source_bounds[1][i])/2 for i in range(3)])
 source_material=high.data.materials[0];original_material_name=source_material.name
 high.name=name+'_SOURCE';high.data=high.data.copy()
 low=high.copy();low.data=high.data.copy();s.collection.objects.link(low);low.name=name
 for mod in list(low.modifiers):mod.show_viewport=False;mod.show_render=False
 activate(low);before=triangles(high)
 # glTF/FBX split vertices at UV seams; weld positions before reduction, then rebake UVs.
 bm=bmesh.new();bm.from_mesh(low.data);bmesh.ops.remove_doubles(bm,verts=list(bm.verts),dist=1e-6);bm.to_mesh(low.data);bm.free();low.data.update()
 dec=low.modifiers.new('Reviewed game reduction','DECIMATE');dec.ratio=TARGETS[name]/before;dec.use_collapse_triangulate=True
 bpy.ops.object.modifier_apply(modifier=dec.name)
 tri=low.modifiers.new('Stable bake triangulation','TRIANGULATE');bpy.ops.object.modifier_apply(modifier=tri.name)
 if not character:
  reduced=bounds(low);inverse=low.matrix_world.inverted()
  for vertex in low.data.vertices:
   world=low.matrix_world@vertex.co
   for axis in range(3):world[axis]=source_bounds[0][axis]+(world[axis]-reduced[0][axis])*(source_bounds[1][axis]-source_bounds[0][axis])/(reduced[1][axis]-reduced[0][axis])
   vertex.co=inverse@world
  low.data.update()
 for p in low.data.polygons:p.use_smooth=True
 # Fresh UVs avoid collapsed seams and preserve both colour and old baked detail.
 bpy.ops.object.mode_set(mode='EDIT');bpy.ops.mesh.select_all(action='SELECT');bpy.ops.uv.smart_project(angle_limit=math.radians(66),island_margin=.008,scale_to_bounds=True);bpy.ops.object.mode_set(mode='OBJECT')
 low.data.materials.clear();source_material.name=original_material_name+'_SOURCE'
 mat=bpy.data.materials.new(original_material_name);mat.use_nodes=True;low.data.materials.append(mat);nodes=mat.node_tree.nodes;bsdf=nodes.get('Principled BSDF');bsdf.inputs['Roughness'].default_value=.74
 images={}
 for kind,space in [('basecolor','sRGB'),('normal','Non-Color')]:
  image=bpy.data.images.new(name+'_'+kind,width=1024,height=1024,alpha=False);image.colorspace_settings.name=space
  image.filepath_raw=str(folder/(kind+'.png'));image.file_format='PNG';node=nodes.new('ShaderNodeTexImage');node.image=image;images[kind]=(image,node)
 s.render.engine='CYCLES';s.cycles.samples=8;s.cycles.device='CPU';s.render.bake.margin=12
 # Bake with armatures disabled so meshes share the same rest-space projection.
 for m in high.modifiers:m.show_viewport=False;m.show_render=False
 high.hide_render=False;low.hide_render=False;activate(low);high.select_set(True)
 bake_args=dict(use_selected_to_active=True,use_cage=True,cage_extrusion=.01 if character else .015,max_ray_distance=.06,margin=12,use_clear=True,target='IMAGE_TEXTURES')
 nodes.active=images['basecolor'][1];bpy.ops.object.bake(type='DIFFUSE',pass_filter={'COLOR'},**bake_args)
 nodes.active=images['normal'][1];bpy.ops.object.bake(type='NORMAL',normal_space='TANGENT',**bake_args)
 for image,node in images.values():image.save();image.pack()
 mat.node_tree.links.new(images['basecolor'][1].outputs['Color'],bsdf.inputs['Base Color'])
 normal=nodes.new('ShaderNodeNormalMap');mat.node_tree.links.new(images['normal'][1].outputs['Color'],normal.inputs['Color']);mat.node_tree.links.new(normal.outputs['Normal'],bsdf.inputs['Normal'])
 low_bounds=bounds(low);delta=max(abs(low_bounds[a][i]-source_bounds[a][i]) for a in range(2) for i in range(3));assert delta<.01,(name,delta)
 # Deformation weights must remain finite, normalized, and attached to the same rig.
 weight_error=0
 if rig:
  for v in low.data.vertices:
   weights=[g.weight for g in v.groups if low.vertex_groups[g.group].name in rig.data.bones]
   assert weights and all(math.isfinite(w) and w>=0 for w in weights),(name,v.index)
   total=sum(weights);weight_error=max(weight_error,abs(total-1))
   for g in v.groups:
    if low.vertex_groups[g.group].name in rig.data.bones:low.vertex_groups[g.group].add([v.index],g.weight/total,'REPLACE')
  for obj in [high,low]:
   for m in obj.modifiers:m.show_viewport=True;m.show_render=True
  rig.data.pose_position='POSE';rig.animation_data.action=None
 camera=studio(s,center,max(height,source_bounds[1][0]-source_bounds[0][0]))
 reviews=[]
 poses=[('rest',None,1)]
 if rig:
  poses += [(a.name,a,int((a.frame_range[0]+a.frame_range[1])/2)) for a in bpy.data.actions if a.name in ['walk','prep','cook','assembly','carry','idle']]
 for pose,action,frame in poses:
  if rig:
   for p in rig.pose.bones:p.rotation_quaternion=(1,0,0,0);p.location=(0,0,0)
   rig.animation_data.action=action
   if action and hasattr(rig.animation_data,'action_slot') and len(action.slots):rig.animation_data.action_slot=action.slots[0]
   s.frame_set(frame)
  for angle in ([0,90,180,270] if pose=='rest' else [0]):
   rad=math.radians(angle);offset=Vector((math.sin(rad)*2.5+math.cos(rad)*1.1,-math.cos(rad)*2.5+math.sin(rad)*1.1,1.3))*max(height,.8)
   camera.location=center+offset;camera.rotation_euler=(center-camera.location).to_track_quat('-Z','Y').to_euler()
   for version,visible in [('before',high),('after',low)]:
    high.hide_render=visible!=high;low.hide_render=visible!=low
    path=folder/(pose+'-'+str(angle)+'-'+version+'.png');s.render.filepath=str(path);bpy.ops.render.render(write_still=True)
   reviews.append(pose+'-'+str(angle))
 # Retain ALL original clips in the optimized editable source and exports.
 high.hide_render=True;high.hide_set(True);low.hide_render=False;activate(low)
 if rig:
  rig.animation_data.action=bpy.data.actions.get('idle')
  for track in rig.animation_data.nla_tracks:track.mute=False
  rig.select_set(True);s.frame_set(1)
 for action in bpy.data.actions:action.use_fake_user=True
 for m in low.modifiers:m.show_viewport=True;m.show_render=True
 saved=low.matrix_world.copy()
 if not character:low.matrix_world.translation-=Vector((saved.translation.x,saved.translation.y,0))
 bpy.ops.export_scene.fbx(filepath=str(folder/(name+'.fbx')),use_selection=True,object_types={'MESH','ARMATURE'},axis_forward='-Z',axis_up='Y',apply_unit_scale=True,global_scale=1,add_leaf_bones=False,bake_anim=character,bake_anim_use_all_actions=False,bake_anim_use_nla_strips=character,path_mode='RELATIVE')
 bpy.ops.export_scene.gltf(filepath=str(folder/(name+'.glb')),export_format='GLB',use_selection=True,export_animations=character,export_apply=True)
 low.matrix_world=saved
 bpy.ops.wm.save_as_mainfile(filepath=str(folder/(name+'.blend')))
 report={'id':name,'beforeTriangles':before,'afterTriangles':triangles(low),'beforeVertices':len(high.data.vertices),'afterVertices':len(low.data.vertices),'sourceBounds':source_bounds,'optimizedBounds':low_bounds,'maxBoundsDeltaM':delta,'bones':len(rig.data.bones) if rig else 0,'actions':[a.name for a in bpy.data.actions],'weightNormalizationErrorBeforeRepair':weight_error,'reviews':reviews,'maps':{k:hashlib.sha256((folder/(k+'.png')).read_bytes()).hexdigest() for k in images},'staged':True}
 (folder/'report.json').write_text(json.dumps(report,indent=2));print('MODEL_REDUCED',json.dumps(report),flush=True)
