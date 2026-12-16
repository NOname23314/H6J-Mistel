import bpy
from mathutils import Vector
for o in bpy.context.scene.objects:
 if o.type=='MESH' and o.visible_get():
  print(o.name,*(tuple(round(f,2) for f in g) for g in [o.matrix_world@(sum(map(Vector,o.bound_box),Vector())/8),o.dimensions]),len(o.data.uv_layers))
