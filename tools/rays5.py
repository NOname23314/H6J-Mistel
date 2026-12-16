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
from mathutils.bvhtree import BVHTree
o=O["vehicle#0___0"]
tree=BVHTree.FromPolygons([o.matrix_world@v.co for v in o.data.vertices],[p.vertices[:] for p in o.data.polygons])
for y in [-4.41,-4.06,-3.72,-3.37,-3.02,-2.66,-2.31]:
 rows=[]
 for t in np.arange(8)*pi/4:
  a=Vector((2.14,y,2.69));p=a.copy();d=Vector((cos(t),0,sin(t)));arr=[]
  for j in range(8):
   v=tree.ray_cast(p,d,1.35)[0]
   if not v:break
   if .35<(v-a).length<1.25:arr.append(round((v-a).length,3))
   p=v+d*.001
  rows.append(arr)
 print(y,rows)
