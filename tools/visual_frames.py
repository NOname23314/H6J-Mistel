import bpy,math,numpy as np,os
from mathutils import Vector
from math import sin,cos,pi
s=bpy.context.scene
O=s.objects
def pts(o):return np.array([o.matrix_world@v.co for v in o.data.vertices])
def select(ids):return [o for o in O if o.name.startswith('vehicle#') and o.name.split('#')[1].split('_')[0] in ids.split()]
def section(ids,axis):
 a=[];c=[]
 for o in select(ids):
  p=pts(o);ij=np.array([e.vertices[:] for e in o.data.edges]);a.extend(p[ij[:,0]]);c.extend(p[ij[:,1]])
 a=np.array(a);c=np.array(c)
 def sample(x):
  k=(a[:,axis]-x)*(c[:,axis]-x)<0
  u=a[k];d=c[k]-u
  return u+d*((x-u[:,axis])/d[:,axis])[:,None]
 return sample
body=section('0 12 13 fuse',1)
wing=section('133 137 155 161',0)
tail=section('0',0)
fin=section('0',2)
from mathutils.bvhtree import BVHTree
import bmesh
folder=os.path.dirname(bpy.data.filepath)
root=bpy.data.collections.new('05_Internal')
s.collection.children.link(root)
mats=[]
for label,rgb in [('Primer',(.19,.30,.25)),('Edge',(.52,.63,.59)),('Web',(.11,.18,.19)),('Ochre',(.65,.32,.08))]:
 m=bpy.data.materials.new('DMG_'+label);m.diffuse_color=(*rgb,1);m.use_nodes=True
 bs=next(n for n in m.node_tree.nodes if n.type=='BSDF_PRINCIPLED');bs.inputs[0].default_value=(*rgb,1);bs.inputs['Metallic'].default_value=.46;bs.inputs['Roughness'].default_value=.52
 mats.append(m)
V=[];F=[];C=[]
def obj(name):
 mesh=bpy.data.meshes.new(name);mesh.from_pydata(V,[],F)
 for m in mats:mesh.materials.append(m)
 mesh.polygons.foreach_set('material_index',C)
 b=bmesh.new();b.from_mesh(mesh);bmesh.ops.recalc_face_normals(b,faces=list(b.faces));b.to_mesh(mesh);b.free();mesh.update()
 o=bpy.data.objects.new(name,mesh);group.objects.link(o);o.parent=O['H6J'];o.matrix_parent_inverse=o.parent.matrix_world.inverted()
 V.clear();F.clear();C.clear()
def link(a,b,col):
 for i in range(len(a)):
  F.append((a[i-1],a[i],b[i],b[i-1]));C.append(col)
def loop(ps):
 j=len(V);V.extend(ps);return list(range(j,len(V)))
def beam(P,w,h,col,axis=(0,0,1)):
 for i,p in enumerate(P):
  d=(Vector(P[min(i+1,len(P)-1)])-Vector(P[max(i-1,0)])).normalized()
  u=d.cross(Vector(axis)).normalized();v=d.cross(u)
  ring=loop([Vector(p)+u*(a*w)+v*(b*h) for a,b in [(1,1),(-1,1),(-1,-1),(1,-1)]])
  if i:link(last,ring,col)
  else:F.append(ring);C.append(col)
  last=ring
 F.append(ring);C.append(col)
def new(name):
 global group
 group=bpy.data.collections.new(name);root.children.link(group)
def hull(y):
 ys=[-16.5,-15,-13,-10,-8,-5,5,8,11.25,12,13,14,14.55]
 return [np.interp(y,ys,k) for k in [[3.51,3.57,3.53,3.35,3.27,3.24,3.24,3.24,3.24,3.29,3.29,3.29,3.29],[.27,.39,.58,.82,.91,.99,1.02,.97,1.076,1.14,1.27,1.32,1.05],[.32,.51,.71,.89,.955,1.057,1.07,1.05,1.07,1.10,1.27,1.32,1.05]]]
def hp(y,t,r):
 z,w,h=hull(y);return (w*r*cos(t),y,z+h*r*sin(t))
def band(y,r1,r2,h,col):
 rings=[loop([hp(y+d,2*pi*i/32,r) for i in range(32)]) for d,r in [(-h,r1),(h,r1),(h,r2),(-h,r2)]]
 for i in range(4):link(rings[i-1],rings[i],col)
for label,y0,y1,n in [('Aft',-16,-6,12),('Center',-6,6,14),('Forward',6,14.4,10)]:
 new('Body_'+label)
 for j,y in enumerate(np.linspace(y0,y1,n,endpoint=False)):
  heavy=j%4==0
  band(y,.815 if heavy else .89,.977,.032 if heavy else .019,0)
  band(y,.80 if heavy else .88,.834 if heavy else .905,.055 if heavy else .033,1)
  if heavy:band(y,.95,.99,.054,2)
 obj(label+'_Frames')
 for i in range(16):
  beam([hp(y,i*pi/8,.983) for y in np.linspace(y0,y1,26)],.022,.019,1 if i%4==0 else 0,(0,0,1))
 obj(label+'_Rails')
 for side in [-1,1]:
  for zoff in [-.13,.13]:
   beam([(side*hull(y)[1]*.757,y,hull(y)[0]+zoff) for y in np.linspace(y0,y1,24)],.015,.013,3 if zoff>0 else 2)
 obj(label+'_Trim')
def tree(ids):
 v=[];f=[]
 for o in select(ids):
  k=len(v);v.extend(pts(o));f.extend([tuple(k+i for i in t.vertices) for t in o.data.loop_triangles])
 return BVHTree.FromPolygons(v,f,all_triangles=True)
def scan(x,vertical,lo,hi):
 rows=[]
 for y in np.linspace(lo,hi,100):
  origin=(-2,y,x) if vertical else (x,y,1.6)
  axis=(1,0,0) if vertical else (0,0,1)
  a=tr.ray_cast(origin,axis)[0];b=tr.ray_cast((2,y,x) if vertical else (x,y,5.5),tuple(-j for j in axis))[0]
  if a is None or b is None:continue
  j=0 if vertical else 2
  if .048<b[j]-a[j]<(.52 if vertical else .85):rows.append((y,(a[j]+b[j])/2,(b[j]-a[j])*.305))
 assert rows,(x,lo,hi)
 rows=np.array(rows)
 return rows
def rib(x,r,vertical,th):
 def point(y,z,k):return (z,y,x+k) if vertical else (x+k,y,z)
 for i,(y,c,h) in enumerate(r):
  rr=loop([point(y,c+t*h,k*th) for t,k in [(-1,-1),(-1,1),(1,1),(1,-1)]])
  if i:link(last,rr,0)
  if i in (0,len(r)-1):F.append(rr);C.append(0)
  last=rr
 for t in [-1,1]:
  beam([point(y,c+t*h,0) for y,c,h in r],th*1.6,.008,1,(1,0,0) if vertical else (0,0,1))
for kind,ids,span,count in [('Wing','133 137 155 161',(2.54,16.73),23),('Tail','0',(.65,5.74),10),('Fin','134',(4.89,9.35),10)]:
 tr=tree(ids);vert=kind=='Fin'
 for side in ([1] if vert else [-1,1]):
  label=kind+('_L' if side==-1 else '_R' if not vert else '')
  new(label)
  tracks=[[] for i in range(5)]
  for i,x in enumerate(np.linspace(*span,count)):
   if kind=='Wing':hi=min(6.1,7.9-.798*x);lo=hi-max(1.6,5.6-.23*x)
   elif vert:lo=-14.1-.63*(x-5);hi=lo+4.4
   else:hi=-10.8-1.04*x;lo=hi-3.4
   r=scan(side*x,vert,lo,hi)
   if kind=='Wing' and x<6.5:
    base=np.interp(x,[2.54,4.5,6.5],[.22,-.39,-1.53])
    top=np.interp(x,[2.54,4.5,6.5],[5.9,4.17,2.43])
    r=np.array([(y,3.46-.037*(x-2.54),.093+.02*cos((y-base)/(top-base)*pi)) for y in np.linspace(base,top,50)])
   r=r[np.linspace(int(.12*len(r)),int(.89*len(r)),10).astype(int)]
   rib(side*x,r,vert,.021 if kind=='Wing' else .013)
   for track,j in zip(tracks,[0,2,4,7,9]):
    y,z,h=r[j];track.append((z,y,x) if vert else (side*x,y,z))
  obj(label+'_Ribs')
  for j,track in enumerate(tracks):
   beam(track,.034 if kind=='Wing' else .019,.018 if kind=='Wing' else .011,2 if j in (0,2,4) else 1,(0,1,0) if vert else (0,0,1))
  obj(label+'_Strips')
new('Center_Fairings')
for side in [-1,1]:
 for y in [.94,1.67,2.41,3.17,3.88,4.53]:
  beam([(side*x,y,z) for x,z in [(.86,3.55),(1.35,3.76),(1.77,3.83),(2.12,3.67),(2.53,3.45),(2.85,3.45)]],.038,.068,0)
  beam([(side*x,y,z+.065) for x,z in [(.86,3.55),(1.35,3.76),(1.77,3.83),(2.12,3.67),(2.53,3.45),(2.85,3.45)]],.052,.009,1)
 for x in [1.08,2.48]:
  beam([(side*x,y,3.45) for y in [.6,4.93]],.024,.047,2)
 obj('Fairing_'+str(side))
band(14.4,.8,.99,.031,0);band(-16,.72,.98,.027,0);obj('End_Trim')
new('Tail_Transition')
for y in [-13.1,-13.7,-14.3,-14.9,-15.5]:
 for side in [-1,1]:
  beam([(side*.22,y,3.85),(side*.19,y,4.49),(side*.09,y,4.86)],.025,.024,0,(0,1,0))
 beam([(-(.72 if y>-14.5 else .2),y,4.89),((.72 if y>-14.5 else .2),y,4.89)],.032,.026,1)
for x in [-.13,.13]:beam([(x,-15.55,4.73),(x,-12.7,4.73)],.024,.022,2)
obj('Tail_Saddle')
# Visual inserts for the empty fairings. Keep the centre of each inlet open.
new('Intake_Frames')
for side in [-1,1]:
 def shell(y,t,r):
  ys=[-4.55,-3.2,-1.5,1.5,4.5,6.5,7.28]
  cx,cz,w,h=[np.interp(y,ys,samples) for samples in [
   [1.83,1.88,1.86,1.74,1.68,1.73,1.77],
   [2.83,2.88,2.94,2.97,3.,3.04,3.05],
   [.45,.58,.69,.69,.655,.735,.68],
   [.51,.695,.826,.906,.895,.864,.768]]]
  return (side*(cx+r*w*cos(t)),y,cz+r*h*sin(t))
 def hoop(y,a,b,d,col):
  rings=[loop([shell(y+off,i*pi/12,r) for i in range(24)]) for off,r in [(-d,a),(d,a),(d,b),(-d,b)]]
  for i in range(4):link(rings[i-1],rings[i],col)
 for i,y in enumerate(np.linspace(-4.48,7.19,16)):
  hoop(y,.88,.98,.023,0)
  hoop(y,.865,.895,.039,1)
  if i%5==0:hoop(y,.945,.99,.056,2)
 obj('Duct_Hoops_'+str(side))
 for i in range(12):
  beam([shell(y,i*pi/6,.975) for y in np.linspace(-4.48,7.19,18)],.016,.016,1 if i%3==0 else 0)
 obj('Duct_Rails_'+str(side))
sage=bpy.data.materials['Mistel_Sage']
sage.diffuse_color=(.085,.123,.112,1)
if sage.node_tree:
 for n in sage.node_tree.nodes:
  if n.type=='BSDF_PRINCIPLED':n.inputs[0].default_value=sage.diffuse_color


for o in list(O):
 if o.name.startswith(('COL_','REF_')):o.hide_set(True);o.hide_render=True
for a in bpy.context.screen.areas:
 if a.type=='VIEW_3D':
  sp=a.spaces.active;sp.shading.color_type='MATERIAL';sp.overlay.show_overlays=False
  reg=sp.region_3d;reg.view_location=(0,0,3.5);reg.view_distance=40;reg.view_rotation=Vector((-1,-1,-.8)).to_track_quat('-Z','Y')
print('stats',len(root.all_objects),sum(len(o.data.loop_triangles) for o in root.all_objects))
vl=s.view_layers.new('Internal only')
for lc in vl.layer_collection.children:
 if lc.collection!=root:lc.exclude=True
vl.use=False
main=bpy.context.view_layer
main.name='Assembly + Internal'
intact=s.view_layers.new('Intact')
intact.layer_collection.children[root.name].exclude=True
intact.use=False
for o in O:
 if o.name.startswith(('COL_','REF_')) and o.type=='MESH':o.hide_set(True,view_layer=intact)
bpy.context.preferences.filepaths.save_version=0
bpy.context.window.view_layer=vl
bpy.ops.wm.save_as_mainfile(filepath=folder+'/H6J-Mistel_Damage.blend')
bpy.context.window.view_layer=main
s.render.engine='BLENDER_WORKBENCH';s.render.resolution_x=1200;s.render.resolution_y=780;s.render.resolution_percentage=100
sh=s.display.shading;sh.color_type='MATERIAL';sh.show_cavity=True;sh.cavity_type='BOTH';sh.show_shadows=True
bpy.ops.object.camera_add();c=s.camera=bpy.context.object;c.data.type='ORTHO'
def render(name,pos,look,size):
 c.location=pos;c.rotation_euler=(Vector(look)-c.location).to_track_quat('-Z','Y').to_euler();c.data.ortho_scale=size
 s.render.filepath=folder+'/'+name+'.png';bpy.ops.render.render(write_still=True)
render('Bracket',(11,6,6),(0,3.55,5.7),7)
render('Skin',(21,42,20),(0,0,4),49)
for o in O:
 if o.type=='MESH' and o.name not in root.all_objects:o.hide_render=True
render('Internal',(34,45,54),(0,0,4),46)
render('Frames',(11,8,10),(0,4,3.3),9)


render('Intake',(11,15,7),(0,4.2,3.1),10)
