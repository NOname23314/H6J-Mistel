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
def roof(x,y):
 return [round(v.z,4) if (v:=tree.ray_cast(Vector((x,y,z)),Vector((0,0,d)))[0]) else 0 for z,d in [(6,-1),(0,1)]]
def remove(o):bpy.data.objects.remove(o,do_unlink=True)
for o in list(root.all_objects):
 if o.name in ['Tail_Cone_Cage','Aft_Duct_Arches','Tail_Saddle']:remove(o);continue
 if o.name.startswith(('Tail_R_', 'Tail_L_')):
  original=pts(o).copy()
  inv=o.matrix_world.inverted()
  for v in o.data.vertices:
   x,y,z=o.matrix_world@v.co
   if abs(x)<.8:
    if o.name.endswith("Strips"):
     j=v.index//40
     mid=original[j*40:j*40+4,1].mean()
     y=y-mid+[-14.02,-13.63,-13.1,-12.52,-12.06][j]+(abs(x)-.65)*(-.8)
    else:y=-14.08+(y+14.365)*6.35
    v.co=inv@Vector((x,y,z))
 if o.name.startswith('Wing_Fairing_Cage'):
  bm=bmesh.new();bm.from_mesh(o.data)
  bmesh.ops.delete(bm,geom=[v for v in bm.verts if len(v.link_faces)<2],context='VERTS')
  bm.to_mesh(o.data);bm.free()
new('Stabilizer_Center')
for y in [-12.04,-12.38,-12.84,-13.29,-13.72,-14.03]:
 beam([(-.68,y,4.897),(0,y+.17,4.897),(.68,y,4.897)],.027,.025,1)
for side in [-1,1]:
 for x in [.19,.41,.65]:
  beam([(side*x,-11.84-.32*x,4.897),(side*x,-14.08,4.897)],.02,.022,0)
 for y in [-12.1,-12.74,-13.38,-14.01,-14.61,-15.21,-15.83,-16.32]:
  z=np.interp(y,[-16.32,-15,-13,-12],[3.88,4.02,4.19,4.24])
  beam([(side*.16,y,z-.07),(side*.1,y,4.87)],.018,.024,0,(0,1,0))
  beam([(side*.11,y,4.62),(side*.11,y-.29,4.87)],.013,.015,2,(1,0,0))
 beam([(side*.1,-12,4.87),(side*.1,-16.52,4.87)],.022,.022,1)
for y in [-10.85,-10.54,-10.23,-9.94]:
 beam([(-.055,y,4.36),(.0,y,4.88),(.055,y,4.36)],.014,.016,0,(0,1,0))
beam([(0,-11.8,4.878),(0,-9.94,4.878)],.016,.022,1)
beam([(0,-11.82,4.88),(0,-11.25,5.39),(0,-10.85,5.28)],.019,.021,2,(1,0,0))
obj('Stabilizer_Through_Spars')
new('Aft_Continuous')
st=[(-15.67,3.525,.294,.356),(-16,3.51,.266,.316),(-16.24,3.54,.271,.33),(-16.49,3.57,.271,.335),(-16.74,3.60,.26,.325),(-16.94,3.63,.241,.303),(-17.09,3.655,.22,.264),(-17.19,3.68,.196,.21)]
def tip(k,t):
 y,z,a,b=st[k];return (a*cos(t),y,z+b*sin(t))
for k in range(1,len(st)):
 beam([tip(k,t) for t in np.linspace(0,2*pi,33)],.014,.015,0,(0,1,0))
for j in range(16):
 beam([tip(k,j*pi/8) for k in range(len(st))],.016,.014,1 if j%4==0 else 0)
for side in [-1,1]:
 for i in range(5):
  y=-15.35-i*.29
  beam([(side*.106,y,3.81),(side*.11,y,4.41),(side*.06,y,4.855)],.018,.017,0,(0,1,0))
  if i<4:beam([(side*.11,y,3.84),(side*.11,y-.29,4.41)],.014,.015,2,(1,0,0))
 beam([(side*.11,-15.35,4.41),(side*.11,-16.59,4.41)],.02,.02,1)
obj('Tail_Continuous_Loft')
new('Rear_Nacelle')
stations=[(-4.41,2.11,2.71,.616,.59),(-4.24,2.1,2.72,.61,.612),(-4.06,2.08,2.745,.592,.618),(-3.72,2.065,2.775,.615,.65),(-3.37,2.03,2.813,.646,.689),(-3.02,2,2.84,.677,.722),(-2.66,1.96,2.87,.697,.747),(-2.31,1.92,2.89,.7,.754),(-1.9,1.87,2.91,.60,.745)]
for side in [-1,1]:
 def pt(k,t):
  y,x,z,a,b=stations[k]
  f=min(1,(y+4.41)/1.75)
  if k==len(stations)-1:return (side*(1.87+.6*cos(t)),y,2.91+.745*sin(t))
  return (side*(2.14+(.65+.043*f)*cos(t)),y,2.76+.14*f+(.626+.114*f)*sin(t))
 for k in range(len(stations)):
  beam([pt(k,t) for t in np.linspace(0,2*pi,41)],.018,.011,0,(0,1,0))
  if k%2==0:beam([(x,y+.022,z) for x,y,z in [pt(k,t) for t in np.linspace(0,2*pi,41)]],.006,.014,1,(0,1,0))
 for j in range(16):
  beam([pt(k,j*pi/8) for k in range(len(stations))],.01,.009,2 if j%2 else 1)
 obj('Exhaust_Cage_'+str(side))
new('Gear_Crowns')
for side in [-1,1]:
 def skin(x,y):
  h=roof(x,y)[0]
  return Vector((side*x,y,h-.0123))
 def ribbon(path,dx,dy,col):
  for j,(x,y) in enumerate(path):
   a=skin(x-dx,y-dy);b=skin(x+dx,y+dy);d=Vector((0,0,.003))
   r=loop([a+d,b+d,b-d,a-d])
   if j:link(prev,r,col)
   else:F.append(r);C.append(col)
   prev=r
  F.append(r);C.append(col)
 for y in np.linspace(-2.45,1.29,15):
  ribbon([(x,y) for x in np.linspace(4.414,5.346,65)],0,.021,0)
 for x in np.linspace(4.426,5.334,9):
  ribbon([(x,y) for y in np.linspace(-2.46,1.30,95)],.012,0,1)
 for t in np.linspace(.2,pi-.2,9):
  x=4.88+.383*cos(t)
  start=Vector((side*x,-2.724,3.349+.383*sin(t)))
  end=skin(x,-2.46)
  beam([start,Vector((end.x,-2.55,end.z-.045)),end],.009,.005,1)
 for x,edge in [(4.43,4.28),(5.33,5.48)]:
  for y in [-1.1,-.56,.28,.74]:
   beam([skin(x,y),skin(4.405 if x<4.88 else 5.355,y)-Vector((0,0,.002)),(side*edge,y,3.52),(side*edge,y,3.35)],.009,.007,2,(0,1,0))
  beam([(side*edge,-1.24,3.35),(side*edge,1.25,3.35)],.018,.021,0)
  for y in [.7,1.08]:
   beam([(side*edge,y,3.35),(side*(4 if x<4.88 else 5.8),y,3.34)],.022,.023,0)
 obj('Fairing_Roof_'+str(side))
bpy.context.view_layer.update()
bpy.context.window.view_layer=s.view_layers['Internal only']
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(base,'H6J-Mistel_Damage_v5.blend'))
exec(open(os.path.join(base,'../tools/export_visual_frames.py'),encoding='utf8').read())
