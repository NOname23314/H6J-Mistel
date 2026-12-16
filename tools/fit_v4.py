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
# Re-route overlapping inserts around the existing visible wells.
for o in list(root.all_objects):
 bm=bmesh.new();bm.from_mesh(o.data)
 def cutaway(v):
  x,y,z=o.matrix_world@v.co;x=abs(x)
  if 4.31<x<5.45 and -2.55<y<1.46:return True
  if x<.6 and 8.05<y<11.62 and z<2.86:return True
  if o.name.startswith('Duct_') and y< -2.12:return True
  return False
 bad=[v for v in bm.verts if cutaway(v)]
 if bad:
  bmesh.ops.delete(bm,geom=bad,context='VERTS')
  bmesh.ops.delete(bm,geom=[v for v in bm.verts if not v.link_faces],context='VERTS')
  bm.to_mesh(o.data);o.data.update()
 bm.free()
new('Wheel_Well_Edges')
for side in [-1,1]:
 for x in [4.28,5.48]:
  beam([(side*x,y,3.35) for y in [-1.23,-.55,.28,.92]],.013,.022,0)
 for y in [8.12,8.8,9.48,10.16,10.84,11.43]:
  beam([(side*.76,y,2.71),(side*.61,y,2.88),(side*.61,y,3.24)],.018,.021,0,(0,1,0))
 beam([(side*.61,8.1,2.87),(side*.61,11.5,2.87)],.018,.023,1)
obj('GearBay_Rim')
new('Exhaust_Shoulder')
for side in [-1,1]:
 def shoulder(y,t):
  return (side*(1.85+.69*cos(t)),y,2.94+.74*sin(t))
 for y in [-3.63,-3.38,-3.1,-2.66,-2.22]:
  beam([shoulder(y,t) for t in np.linspace(.9,2.42,18)],.02,.018,0,(0,1,0))
 for t in (1.11,1.57,2.03):
  beam([shoulder(y,t) for y in [-3.63,-3,-2,-1.91]],.016,.016,1)
obj('Aft_Duct_Arches')
new('Tail_Extension')
stations=[(-16,3.51,.245,.3),(-16.3,3.55,.28,.36),(-16.6,3.58,.25,.33),(-16.9,3.62,.24,.32),(-17.1,3.66,.2,.25),(-17.19,3.68,.20,.215)]
def ring(k,t):
 y,z,w,h=stations[k];return (w*cos(t),y,z+h*sin(t))
for k in range(1,len(stations)):
 beam([ring(k,t) for t in np.linspace(0,2*pi,29)],.013,.014,0,(0,1,0))
for t in np.arange(12)*pi/6:beam([ring(k,t) for k in range(len(stations))],.009,.01,1)
obj('Tail_Cone_Cage')
ridge=[(-7.86,4.33,4.49),(-8.28,4.32,4.59),(-8.7,4.31,4.7),(-9.12,4.29,4.81),(-9.55,4.28,4.91),(-10,4.26,5.03),(-10.42,4.25,5.16),(-10.85,4.23,5.28)]
for x in [-.038,.038]:
 for i,(y,b,h) in enumerate(ridge):
  beam([(x,y,b),(x,y,h)],.012,.015,0,(0,1,0))
  if i:
   a,l,u=ridge[i-1]
   beam([(x,a,l if i%2 else u),(x,y,h if i%2 else b)],.01,.01,2,(1,0,0))
 for k in [1,2]:beam([(x,r[0],r[k]) for r in ridge],.012,.014,1)
for side in (-1,1):
 for y in [-15.8,-16.13,-16.46]:
  beam([(side*.11,y,3.86),(side*.1,y,4.41),(side*.06,y,4.855)],.016,.016,0,(0,1,0))
 beam([(side*.1,y,4.35) for y in [-15.42,-16.46]],.015,.018,1)
obj('Dorsal_And_Aft_Web')
bpy.context.view_layer.update()
bpy.context.window.view_layer=s.view_layers['Internal only']
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(base,'H6J-Mistel_Damage_v4.blend'))
exec(open(os.path.join(base,'../tools/export_visual_frames.py'),encoding='utf8').read())

