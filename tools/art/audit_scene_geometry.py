import bpy,json
from pathlib import Path
from mathutils import Vector
R=Path(__file__).resolve().parents[2]
OUT=R/'outputs/GEOMETRY-QA';OUT.mkdir(exist_ok=True)
report={}
for path in list((R/'game/Assets/Art/G1Import').glob('*.fbx'))+list((R/'game/Assets/Art/KitchenConfigurations').glob('*.fbx')):
 if 'calibration' in path.name:continue
 bpy.ops.wm.read_factory_settings(use_empty=True)
 bpy.ops.import_scene.fbx(filepath=str(path))
 rows=[]
 for o in bpy.context.scene.objects:
  if o.type!='MESH':continue
  mesh=o.evaluated_get(bpy.context.evaluated_depsgraph_get()).to_mesh();mesh.calc_loop_triangles()
  rows.append({'object':o.name,'triangles':len(mesh.loop_triangles),'vertices':len(mesh.vertices)})
 report[path.stem]={'path':str(path.relative_to(R)),'triangles':sum(o['triangles'] for o in rows),'meshes':rows}
(OUT/'triangles-current.json').write_text(json.dumps(report,indent=2))
bpy.ops.wm.open_mainfile(filepath=str(R/'outputs/3d-assets-v1/kitchen-scene/kitchen.blend'))
s=bpy.context.scene;o=bpy.data.objects['serving-hatch']
stats=[]
for i,slot in enumerate(o.material_slots):
 verts={v for p in o.data.polygons if p.material_index==i for v in p.vertices}
 pts=[o.matrix_world@o.data.vertices[v].co for v in verts]
 if pts:stats.append({'material':slot.name,'vertices':len(verts),'triangles':sum(len(p.vertices)-2 for p in o.data.polygons if p.material_index==i),'min':[min(v[i] for v in pts) for i in range(3)],'max':[max(v[i] for v in pts) for i in range(3)]})
(OUT/'hatch-current.json').write_text(json.dumps(stats,indent=2))
s.render.engine='CYCLES';s.cycles.samples=16;s.render.resolution_x=1000;s.render.resolution_y=800;s.render.resolution_percentage=100
s.camera.location=(4,-2,2.4);s.camera.rotation_euler=(Vector((1.5,2.075,.85))-s.camera.location).to_track_quat('-Z','Y').to_euler();s.camera.data.ortho_scale=2.7
s.render.filepath=str(OUT/'hatch-current.png');bpy.ops.render.render(write_still=True)
print('AUDIT_COMPLETE',json.dumps({k:v['triangles'] for k,v in report.items()}),flush=True)
