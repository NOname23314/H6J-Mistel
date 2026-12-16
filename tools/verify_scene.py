import bpy as B
from mathutils import Vector
s=B.context.scene
for y in [2.12,3.88]:
 print([(o.name,round(o.ray_cast(Vector((0,y,10)),Vector((0,0,-1)))[1].z,3)) for o in s.objects if o.name.startswith('vehicle') and o.ray_cast(Vector((0,y,10)),Vector((0,0,-1)))[0]])
c=B.data.collections['Collision Proxies']
assert len(c.objects)==17 and all(o.display_type=='WIRE' and o.hide_render and len(o.users_collection)==1 for o in c.objects)
