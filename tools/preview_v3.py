import bpy,os
from mathutils import Vector
s=bpy.context.scene
bpy.context.window.view_layer=s.view_layers['Assembly + Internal']
folder=os.path.dirname(bpy.data.filepath)
src=open(os.path.join(folder,'../tools/visual_frames.py'),encoding='utf8').read()
exec(src[src.index("s.render.engine="):src.index("render('Bracket'")])
s.render.resolution_x=720;s.render.resolution_y=440
render('Inlet_v3',(2.3,19,3.1),(1.78,6,3.02),3.6)
render('Intakes_v3',(0,22,2.9),(0,5,3.02),6.5)
render('Under_v3',(4,9,-14),(0,1,3),15)
for o in s.objects:
 if o.type=='MESH' and o.name not in bpy.data.collections['05_Internal'].all_objects:o.hide_render=True
render('Box_v3',(8,14,13),(0,1,3.3),13)
render('Belly_v3',(0,1,-15),(0,1,3),16)
for o in s.objects:
 if o.type=='MESH' and o.name in bpy.data.collections['05_Internal'].all_objects:o.hide_render=True
 if o.name.startswith('vehicle#'):o.hide_render=False
render('NoRibs',(4,9,-14),(0,1,3),15)
for o in bpy.data.collections['05_Internal'].all_objects:o.hide_viewport=False
dg=bpy.context.evaluated_depsgraph_get()
for i in [215,220,225]:
 a=c.matrix_world@Vector(((i-360)*15/720,(220-185)*15/720,0))
 d=c.rotation_euler.to_matrix()@Vector((0,0,-1))
 for _ in range(4):
  ok,b,n,f,o,m=s.ray_cast(dg,a,d)
  if not ok:break
  print('RAY',o.name,b);a=b+d*.001
