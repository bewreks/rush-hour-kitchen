"""Read-only verification of the decorative window against both permitted fridge bodies."""
import bpy,json,math
from pathlib import Path
from mathutils import Vector,Matrix
from mathutils.bvhtree import BVHTree

root=Path(__file__).resolve().parents[2]
bpy.ops.wm.open_mainfile(filepath=str(root/'outputs/tutorial-kitchen/tutorial-kitchen.blend'))
windows=[o for o in bpy.context.scene.objects if o.type=='MESH' and o.name.startswith('Window ')]
def mesh(objects,transform=Matrix.Identity(4)):
    vertices=[];faces=[]
    for obj in objects:
        start=len(vertices);vertices.extend(transform@obj.matrix_world@v.co for v in obj.data.vertices)
        faces.extend(tuple(start+i for i in p.vertices) for p in obj.data.polygons)
    return vertices,BVHTree.FromPolygons(vertices,faces)
window_vertices,window_tree=mesh(windows)
before=set(bpy.data.objects)
source=root/'outputs/3d-assets-v1/modular-stations/fridge.glb'
if not source.exists():source=root.parents[1]/'outputs/3d-assets-v1/modular-stations/fridge.glb'
bpy.ops.import_scene.gltf(filepath=str(source))
fridge=[o for o in bpy.data.objects if o not in before and o.type=='MESH']
checks=[]
for rotation in [0,3]:
    # Logical anchor(0,4), 2x2 tiles, in the centered editable room's Blender basis.
    matrix=Matrix.Translation(Vector((-1.5,1,0)))@Matrix.Rotation(rotation*math.pi/2,4,'Z')
    vertices,tree=mesh(fridge,matrix)
    clearance=min(v.y for v in vertices)-max(v.y for v in window_vertices)
    overlap=len(window_tree.overlap(tree))
    assert overlap==0 and clearance>.15
    checks.append(dict(rotation=rotation,overlappingTriangles=overlap,clearanceM=clearance))
report=dict(passed=True,windowMinY=min(v.y for v in window_vertices),windowMaxY=max(v.y for v in window_vertices),checks=checks)
(root/'outputs/tutorial-kitchen/window-clearance.json').write_text(json.dumps(report,indent=2),encoding='utf-8')
