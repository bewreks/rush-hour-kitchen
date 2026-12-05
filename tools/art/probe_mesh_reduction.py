import bpy,json
from pathlib import Path
R=Path(__file__).resolve().parents[2];out=R/'outputs/GEOMETRY-QA/reduction';out.mkdir(exist_ok=True)
report=[]
for name,target in [('fridge',5000),('prep-counter',6000),('single-stove',8000),('assembly-counter',7000),('chef-prep',13000),('chef-cook',13000)]:
 if name.startswith('chef'):
  bpy.ops.wm.read_factory_settings(use_empty=True);bpy.ops.import_scene.gltf(filepath=str(R/'outputs/3d-assets-v1'/name/'model.glb'))
 else:bpy.ops.wm.open_mainfile(filepath=str(R/'outputs/3d-assets-v1/kitchen-scene/kitchen.blend'))
 o=bpy.data.objects[name];m=o.data;m.calc_loop_triangles();before=len(m.loop_triangles)
 row={'name':name,'vertices':len(m.vertices),'triangles':before,'uvLayers':[u.name for u in m.uv_layers],'materials':[s.name for s in o.material_slots],'groups':[g.name for g in o.vertex_groups],'modifiers':[p.type for p in o.modifiers]}
 for mod in list(o.modifiers):mod.show_viewport=False;mod.show_render=False
 dec=o.modifiers.new('Reduction probe','DECIMATE');dec.ratio=target/before;dec.use_collapse_triangulate=True
 me=o.evaluated_get(bpy.context.evaluated_depsgraph_get()).to_mesh();me.calc_loop_triangles();row['candidateTriangles']=len(me.loop_triangles);row['candidateVertices']=len(me.vertices)
 row['images']=[{'name':n.image.name,'path':n.image.filepath} for s in o.material_slots if s.material.use_nodes for n in s.material.node_tree.nodes if n.type=='TEX_IMAGE' and n.image]
 report.append(row)
(out/'probe.json').write_text(json.dumps(report,indent=2));print('REDUCTION_PROBE',json.dumps(report),flush=True)
