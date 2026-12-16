import bpy,os
from mathutils import Vector
s=bpy.context.scene
bpy.context.window.view_layer=s.view_layers['Assembly + Internal']
folder=os.path.dirname(bpy.data.filepath)
src=open(os.path.join(folder,'../tools/visual_frames.py'),encoding='utf8').read()
exec(src[src.index("s.render.engine="):src.index("render('Bracket'")])
s.render.resolution_x=720;s.render.resolution_y=440
render('Gear4',(0,2,-20),(0,2,3),21)
render('Rear4',(1.76,-18,2.8),(1.86,-4,2.8),3.6)
render('NoseGear4',(0,10,-8),(0,10,3),6)
render('MainGear4',(4.87,-1,-8),(4.87,-1,3),6)
render('TailSkin4',(16,-12,4), (0,-12,4),13)
exec(open(os.path.join(folder,'../tools/probe4.py'),encoding='utf-8-sig').read())
for o in s.objects:
 if o.type=='MESH' and o.name not in bpy.data.collections['05_Internal'].all_objects:o.hide_render=True
render('Tail4',(16,-12,4),(0,-12,4),13)

