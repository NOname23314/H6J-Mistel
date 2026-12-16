import bpy,os,math,bmesh,numpy as np
from mathutils import Vector
from math import sin,cos,pi
s=bpy.context.scene;O=s.objects;root=bpy.data.collections['05_Internal']
base=os.path.dirname(bpy.data.filepath)
src=open(os.path.join(base,'../tools/visual_frames.py'),encoding='utf8').read()

mats=[bpy.data.materials['DMG_'+k] for k in ('Primer','Edge','Web','Ochre')]
exec(src[src.index('V=[]'):src.index('def hull(')])
bpy.context.window.view_layer=s.view_layers['Assembly + Internal']
bpy.context.view_layer.update()
exec(src[src.index("def pts"):src.index("body=section")])
for o in [O['Tail_L_Strips'],O['Tail_R_Strips']]:
 for x in [.65,1.21]:
  a=pts(o);print(x,[(round(float(y),3),round(float(z),3)) for _,y,z in a[np.abs(abs(a[:,0])-x)<.04][::4]])
for o in [O['Wing_Fairing_Cage_1'],O['Wing_R_Strips'],O['Fin_Strips']]:
 a=pts(o);print(o.name,np.unique(np.round(a[:,1],2))[:14],a.min(0),a.max(0))
