import bpy,os,math,bmesh,numpy as np
from mathutils import Vector
from math import sin,cos,pi
s=bpy.context.scene;O=s.objects;root=bpy.data.collections['05_Internal']
base=os.path.dirname(bpy.data.filepath)
src=open(os.path.join(base,'../tools/visual_frames.py'),encoding='utf8').read()

mats=[bpy.data.materials['DMG_'+k] for k in ('Primer','Edge','Web','Ochre')]
exec(src[src.index('V=[]'):src.index('def hull(')])
# Keep rear hoops only. Trim every internal insert against both intake openings.
for o in list(root.all_objects):
 bm=bmesh.new();bm.from_mesh(o.data)
 inv=O['H6J'].matrix_world.inverted()@o.matrix_world
 def inside(v):
  x,y,z=inv@v.co
  return -.65<y<7.61 and abs(abs(x)-1.77)<.85 and abs(z+.28)<1.05
 kill=[v for v in bm.verts if inside(v)]
 if kill:
  bmesh.ops.delete(bm,geom=kill,context='VERTS')
  bm.to_mesh(o.data);o.data.update()
 bm.free()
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
 for y in [.26,1.05]:
  beam([(sign*x,y,z) for x,z in [(2.64,3.36),(3.4,3.33),(4.36,3.3)]],.03,.052,0)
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
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(base,'H6J-Mistel_Damage_v2.blend'))
exec(open(os.path.join(base,'../tools/export_visual_frames.py'),encoding='utf8').read())
