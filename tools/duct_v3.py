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
from mathutils.bvhtree import BVHTree
o=O['vehicle#0___0']
bvh=BVHTree.FromPolygons([o.matrix_world@v.co for v in o.data.vertices],[p.vertices[:] for p in o.data.polygons])
def cast(y,t):
 a=Vector((1.77,y,3.02));d=Vector((cos(t),0,sin(t)));r=[]
 for _ in range(12):
  b,n,i,dist=bvh.ray_cast(a,d,1.5)
  if not b:break
  r.append(round((b-Vector((1.77,y,3.02))).length,3));a=b+.0005*d
 return r

for o in list(root.all_objects):
 if o.name.startswith(('Duct_','Fairing_')):bpy.data.objects.remove(o,do_unlink=True)
new('Duct_Lattice')
ys=np.linspace(-4.42,7.13,24)
def prof(y,i):
 t=i*pi/24
 if y<.6:
  cx,cz,w,h=[np.interp(y,[-4.42,-3,-1,.6],a) for a in [[1.85,1.87,1.86,1.8],[2.83,2.88,2.94,3],[.434,.54,.65,.68],[.48,.65,.775,.79]]]
  return cx+w*cos(t),cz+h*sin(t)
 def width(j):
  a=j*pi/24
  if abs(sin(a))<.21 and y<5.85:
   j0=0 if cos(a)>0 else 24
   return np.interp((j-j0+24)%48-24,[-2,2],[width(j0-2),width(j0+2)])
  hits=[u for u in cast(y,a) if .32<u<1.4]
  r=hits[0] if hits else .63
  if j in [22,26] and r>.74:r=.65
  if r>1:r=.87
  return r+min(.089,max(.034,(hits[1]-r)*.49) if len(hits)>1 else .065)
 r=width(i)
 return 1.77+r*cos(t),3.02+r*sin(t)
profiles=[[prof(y,i) for i in range(48)] for y in ys]
for sign in [-1,1]:
 def xyz(k,i):
  x,z=profiles[k][i%48];return (sign*x,ys[k],z)
 for k in range(len(ys)):
  beam([xyz(k,i) for i in range(49)],.022,.014,0,(0,1,0))
  if k%3==0:beam([(x,y+.026,z) for x,y,z in [xyz(k,i) for i in range(49)]],.007,.02,1,(0,1,0))
 obj('Duct_Rings_'+str(sign))
 for i in range(0,48,3):
  beam([xyz(k,i) for k in range(len(ys))],.013,.012,2 if i%2 else 1)
 obj('Duct_Stringers_'+str(sign))
new('Center_Wing_Box')
for k,y in enumerate(ys):
 if not .85<y<5.4:continue
 crown=[(profiles[k][i][0],y,profiles[k][i][1]) for i in range(18,4,-1)]
 path=[(.0,y,3.92),(.78,y,3.92)]+crown+[(2.54,y,3.47)]
 for sign in (-1,1):
  beam([(sign*x,y,z) for x,y,z in path],.039,.016,0,(0,1,0))
  beam([(sign*.82,y,3.92),(sign*.82,y,3.32),(0,y,3.32)],.035,.035,2,(0,1,0))
  beam([(sign*.82,y,3.32),(0,y,3.92)],.02,.02,1,(0,1,0))
  beam([(sign*2.54,y,3.47),(sign*3.18,y-.28,3.435)],.03,.035,0)
for x in [-.82,0,.82]:
 for z in [3.32,3.92]:beam([(x,y,z) for y in [.9,5.25]],.029,.036,1)
obj('Center_Box_Through_Frames')
new('Fairing_Cages')
for sign in [-1,1]:
 def pt(y,t):
  r=np.interp(y,[-3.5,-3,-2.5,-2,-1.4,0,1,1.5],[.17,.34,.45,.51,.55,.55,.49,.4])
  return (sign*(4.88+r*cos(t)),y,3.349+r*sin(t))
 ys=np.linspace(-3.47,1.38,14)
 for y in ys:
  arc=np.linspace(0 if y> -2.5 else -pi,pi,25)
  beam([pt(y,t) for t in arc],.022,.023,0,(0,1,0))
  if y< -2.5:beam([pt(y,t) for t in [0,pi]],.018,.022,2,(0,1,0))
 for t in np.linspace(0,pi,7):
  beam([pt(y,t) for y in ys],.014,.017,1)
 for t in [-pi/4,-pi/2,-3*pi/4]:
  beam([pt(y,t) for y in ys if y< -2.5],.014,.017,2)
 for y in [-1.85,-1.22,-.55,.12,.82,1.32]:
  beam([(sign*x,y,z) for x,z in [(4.18,3.29),(4.88,3.36),(5.55,3.26)]],.028,.042,2)
  for side in (-1,1):
   beam([(sign*(4.88+.47*side),y,3.32),(sign*4.88,y,3.79)],.016,.017,0,(0,1,0))
 beam([(sign*4.88,y,3.36) for y in [-3.47,-1.85,1.32]],.022,.034,1)
 for y in [.68,1.05]:
  beam([(sign*x,y,z) for x,z in [(2.64,3.43),(3.4,3.39),(4.36,3.35)]],.03,.052,0)
 obj('Wing_Fairing_Cage_'+str(sign))
new('Fin_Root_Web')
ys=np.linspace(-15.48,-10.85,13)
for sign in [-1,1]:
 def row(y):
  z=np.interp(y,[-15.5,-14,-12,-10.8],[3.96,4.11,4.28,4.28])
  return [(sign*.18,y,z-.15),(sign*.14,y,z),(sign*.065,y,4.875)]
 for i,y in enumerate(ys):
  beam(row(y),.024,.022,0,(0,1,0))
  if i:beam([row(ys[i-1])[2 if i%2 else 1],row(y)[1 if i%2 else 2]],.016,.016,2,(1,0,0))
 for j in (1,2):beam([row(y)[j] for y in ys],.019,.021,1)
for y in ys:beam([row(y)[2],(-.065,y,4.875)],.022,.02,0)
obj('Fin_Root_Truss')
bpy.context.view_layer.update()
for o in root.all_objects:
 assert len(o.data.vertices)<65535
print('PATCH',len(root.all_objects),[(o.name,len(o.data.vertices)) for o in root.all_objects if 'Cage' in o.name or 'Truss' in o.name])
bpy.context.window.view_layer=s.view_layers["Internal only"]
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(base,'H6J-Mistel_Damage_v3.blend'))
exec(open(os.path.join(base,'../tools/export_visual_frames.py'),encoding='utf8').read())


