import bpy,json,math
from pathlib import Path
from mathutils.bvhtree import BVHTree
R=Path(__file__).resolve().parents[2];ROOT=R/'outputs/GEOMETRY-QA/reduction';results=[]
for name in ['chef-prep','chef-cook']:
 folder=ROOT/name;bpy.ops.wm.open_mainfile(filepath=str(folder/(name+'.blend')))
 low=bpy.data.objects[name];high=bpy.data.objects[name+'_SOURCE'];rig=next(m.object for m in low.modifiers if m.type=='ARMATURE')
 for track in rig.animation_data.nla_tracks:track.mute=True
 rows=[]
 for action in bpy.data.actions:
  if action.name not in ['idle','walk','prep','cook','assembly','carry']:continue
  rig.animation_data.action=action
  if len(action.slots):rig.animation_data.action_slot=action.slots[0]
  for frame in [1,7,13,19,25]:
   bpy.context.scene.frame_set(frame);bpy.context.view_layer.update();deps=bpy.context.evaluated_depsgraph_get()
   h=high.evaluated_get(deps);hm=h.to_mesh();l=low.evaluated_get(deps);lm=l.to_mesh()
   assert all(math.isfinite(c) for v in lm.vertices for c in v.co)
   tree=BVHTree.FromPolygons([v.co.copy() for v in hm.vertices],[tuple(p.vertices) for p in hm.polygons])
   distances=[tree.find_nearest(v.co)[3] for v in lm.vertices]
   extent_error=max(abs(f(v.co[i] for v in hm.vertices)-f(v.co[i] for v in lm.vertices)) for f in [min,max] for i in range(3))
   assert max(distances)<.02,(name,action.name,frame,max(distances))
   assert extent_error<.012,(name,action.name,frame,extent_error)
   rows.append({'clip':action.name,'frame':frame,'maxSurfaceDistanceM':max(distances),'meanSurfaceDistanceM':sum(distances)/len(distances),'maxBoundsDeltaM':extent_error})
   h.to_mesh_clear();l.to_mesh_clear()
 bpy.ops.wm.read_factory_settings(use_empty=True);bpy.ops.import_scene.fbx(filepath=str(folder/(name+'.fbx')))
 meshes=[o for o in bpy.context.scene.objects if o.type=='MESH'];assert len(meshes)==1
 mesh=meshes[0];mesh.data.calc_loop_triangles();assert len(mesh.data.loop_triangles)==13000
 rig=next(o for o in bpy.context.scene.objects if o.type=='ARMATURE');assert len(rig.data.bones)==20
 assert len(bpy.data.actions)==6,[(a.name,list(a.frame_range)) for a in bpy.data.actions]
 results.append({'id':name,'framesChecked':len(rows),'fbxTriangles':13000,'fbxBones':20,'fbxActions':[a.name for a in bpy.data.actions],'poses':rows})
(ROOT/'skin-validation.json').write_text(json.dumps({'passed':True,'models':results},indent=2));print('SKIN_REDUCTION_PASS',flush=True)
