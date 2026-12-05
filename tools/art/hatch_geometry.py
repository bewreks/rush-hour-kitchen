"""Native editable relief within the unchanged revision-4 wall socket (metres)."""
import bpy

def rebuild_hatch():
 old=bpy.data.objects.get('serving-hatch')
 if old:bpy.data.objects.remove(old,do_unlink=True)
 pieces=[]
 def block(name,x,y,z,material,bevel=.004):
  bpy.ops.mesh.primitive_cube_add(size=1,location=((x[0]+x[1])/2,(y[0]+y[1])/2,(z[0]+z[1])/2))
  o=bpy.context.object;o.name=name;o.dimensions=(x[1]-x[0],y[1]-y[0],z[1]-z[0])
  bpy.ops.object.transform_apply(location=False,rotation=False,scale=True)
  o.data.materials.append(bpy.data.materials[material])
  if bevel:
   m=o.modifiers.new('Crafted edge radius','BEVEL');m.width=bevel;m.segments=2
   bpy.ops.object.modifier_apply(modifier=m.name)
  pieces.append(o)
 # Backing stops at the exact clear passage, with no plane across its opening.
 for name,x,z in [('left',[.5,.85],[0,1.52]),('right',[2.15,2.5],[0,1.52]),('below',[.85,2.15],[0,.43]),('above',[.85,2.15],[1.08,1.52])]:
  block('Socket plaster '+name,x,[2.065,2.145],z,'Cream plaster',0)
 for x in [[.5,.62],[2.38,2.5]]:
  block('Outer oak upright',x,[2.015,2.15],[0,1.33],'Warm oak',.006)
 block('Oak header',[.5,2.5],[2,2.15],[1.33,1.52],'Warm oak',.008)
 # Deep continuous jambs and header show real thickness from both directions.
 for x in [[.79,.85],[2.15,2.21]]:
  block('Oak reveal',x,[2.005,2.15],[.43,1.08],'Warm oak',.003)
 block('Opening lintel',[.79,2.21],[2.005,2.15],[1.08,1.14],'Warm oak',.003)
 block('Service sill',[.77,2.23],[2,2.15],[.375,.43],'Warm oak',.004)
 block('Recessed lower panel',[.85,2.15],[2.035,2.06],[.055,.375],'Muted teal trim',.004)
 block('Lower oak rail',[.79,2.21],[2.02,2.065],[0,.055],'Warm oak',.004)
 bpy.ops.object.select_all(action='DESELECT')
 for o in pieces:o.select_set(True)
 bpy.context.view_layer.objects.active=pieces[0];bpy.ops.object.join();o=bpy.context.object;o.name='serving-hatch'
 # Put the authored origin on the mount, at floor level.
 bpy.context.scene.cursor.location=(1.5,2.075,0);bpy.ops.object.origin_set(type='ORIGIN_CURSOR')
 o['wall_socket']='serving-hatch';o['replaceable']=True;o['hatch_header_revision']=3;o['socket_backing_revision']=4;o['relief_revision']=1
 return o
