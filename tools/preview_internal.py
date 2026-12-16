import bpy,os
from mathutils import Vector
s=bpy.context.scene
bpy.context.window.view_layer=s.view_layers['Assembly + Internal']
folder=os.path.dirname(bpy.data.filepath)
src=open(os.path.join(folder,'../tools/visual_frames.py'),encoding='utf8').read()
exec(src[src.index("s.render.engine="):src.index("render('Bracket'")])
s.render.resolution_x=720;s.render.resolution_y=440
render('Inlet_v2',(2.3,19,3.1),(1.78,6,3.02),3.6)
for o in s.objects:
 if o.type=='MESH' and o.name not in bpy.data.collections['05_Internal'].all_objects:o.hide_render=True
render('Fairing_v2',(12,-9,8),(4.88,-1.4,3.35),7.3)
render('Tail_v2',(11,-10,6),(0,-13.45,4.64),7.7)
