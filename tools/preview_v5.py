import bpy,os
from mathutils import Vector
s=bpy.context.scene
bpy.context.window.view_layer=s.view_layers['Assembly + Internal']
folder=os.path.dirname(bpy.data.filepath)
src=open(os.path.join(folder,'../tools/visual_frames.py'),encoding='utf8').read()
exec(src[src.index("s.render.engine="):src.index("render('Bracket'")])
s.render.resolution_x=720;s.render.resolution_y=440
render('Rear5',(1.8,-18,2.65),(2,-4,2.8),3.6)
exec(open(os.path.join(folder,'../tools/probe5.py'),encoding='utf-8-sig').read())
render('Bay5',(4.88,-.6,-10),(4.88,-.6,3),7)
render('Top5',(4.88,-.6,15),(4.88,-.6,3),7)
render('Skin5',(0,-14,20),(0,-14,4),13)
for o in s.objects:
 if o.type=='MESH' and o.name not in bpy.data.collections['05_Internal'].all_objects:o.hide_render=True
render('Tail5',(0,-14,20),(0,-14,4),13)
render('Side5',(16,-13,4),(0,-13,4),11)
render('Engine5',(10,-10,11),(0,-2,3),14)
render('Roof5',(8,-4,10),(4.88,-.6,3),6)

