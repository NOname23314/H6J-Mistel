import bpy as B, math, shutil
from mathutils import Vector,Matrix
from pathlib import Path
D=Path(__file__).resolve().parents[1]/'assets'
T=D/'textures'
T.mkdir(exist_ok=True,parents=True)
s=B.context.scene
s.render.fps=30
s.frame_start=1
s.frame_end=121
s.unit_settings.scale_length=1
objs=[o for o in s.objects if o.type=='MESH' and o.visible_get()]
print('excluded',len(s.objects)-len(objs))
for o in list(s.objects):
 if o not in objs:B.data.objects.remove(o,do_unlink=True)
for i in B.data.images:
 if i.source!='FILE':continue
 p=Path(B.path.abspath(i.filepath))
 dest=T/(B.path.clean_name(Path(i.name).stem)+(Path(i.name).suffix or p.suffix or '.png'))
 if i.packed_file:dest.write_bytes(i.packed_file.data)
 elif p.is_file():shutil.copyfile(p,dest)
 else:continue
 if i.packed_file:i.unpack(method="REMOVE")
 i.filepath=str(dest)
def node(n,p,parent=None):
 o=B.data.objects.new(n,None)
 s.collection.objects.link(o)
 o.parent=parent
 o.location=p
 return o
def box(n,p,size,parent):
 B.ops.mesh.primitive_cube_add(size=1)
 o=B.context.object
 o.name=n
 o.parent=parent
 o.location=p
 o.scale=size
 return o
def export(n,r,anim=False):
 B.ops.object.select_all(action='DESELECT')
 for o in [r,*r.children_recursive]:
  if o.name.startswith('COL_') and n!='H6J_Colliders':continue
  if n=='H6J_Colliders' and o.type=='MESH' and not o.name.startswith('COL_'):continue
  o.select_set(True)
 B.context.view_layer.objects.active=r
 B.ops.export_scene.fbx(filepath=str(D/(n+'.fbx')),use_selection=True,axis_forward='-Z',axis_up='Y',bake_anim=anim,bake_anim_use_all_actions=False,bake_anim_use_nla_strips=False,bake_anim_simplify_factor=0,path_mode='RELATIVE',add_leaf_bones=False)
root=node('H6J',(0,0,0))
A=Matrix.Rotation(math.pi,4,'Z')@Matrix.Translation((0,0,-6.45))
world={o:A@o.matrix_world for o in objs}
gear=[]
wing=[]
for o,M in world.items():
 o.parent=None
 o.data=o.data.copy()
 o.data.transform(M)
 o.matrix_world=Matrix.Identity(4)
 pts=[v.co for v in o.data.vertices]
 lo,hi=[Vector(fn(p[i] for p in pts) for i in range(3)) for fn in (min,max)]
 c=(lo+hi)/2
 if not o.data.uv_layers:
  uv=o.data.uv_layers.new()
  for l in o.data.loops:
   p=pts[l.vertex_index]
   uv.data[l.index].uv=((p.y-lo.y)/(hi.y-lo.y),(p.z-lo.z)/(hi.z-lo.z))
 n=o.name
 parent=root
 if 'gear' in n:
  gear.append(o)
 if any(a in n for a in ['-wing','object486','object507','aileron','flap_9','flap_89','flap_root']):wing.extend([p.copy() for p in pts])
 o.parent=parent
 o.location=-parent.matrix_world.translation
assert len(gear)==43
# Work in aircraft space. Each animated parent maps its rest anchor to
# its current position. Mesh offsets never accumulate across frames.
parts={int(o.name.split('#')[1].split('_')[0]):o for o in gear}
def points(i):
 return [v.co.copy() for v in parts[i].data.vertices]
def center(ps):
 return Vector((min(v[k] for v in ps)+max(v[k] for v in ps))/2 for k in range(3))
def pin(i):
 ps=points(i)
 p=center([v for v in ps if abs(v.x-min(p.x for p in ps))<.001]);p.x=center(ps).x;return p
def rot(a):return Matrix.Rotation(a,3,'X')
def ease(f,a,b):
 t=max(0,min(1,(f-a)/(b-a)))
 return t*t*(3-2*t)
def group(name,ids,p):
 h=node(name,p,root)
 for i in ids:
  o=parts[i];o.parent=h;o.location=-p
  if 'wheel' in o.name:
   ps=points(i)
   box('COL_'+str(i),center(ps)-p,Vector(max(v[k] for v in ps)-min(v[k] for v in ps) for k in range(3)),h)
 return h
def key(h,f,p,a,axis=0):
 h.location=p
 h.rotation_euler[axis]=a
 for path in ('location','rotation_euler'):h.keyframe_insert(data_path=path,frame=f)
def link(i,a,b,trajectory):
 # Rest-axis basis makes local Y scaling act only along the eye-to-eye line.
 theta=math.atan2((b-a).z,(b-a).y)
 h=group('Link_'+str(i),[i],a)
 o=parts[i];o.rotation_euler.x=-theta;o.location=rot(-theta)@(-a)
 prev=theta
 for f in range(1,122):
  u,v=trajectory[min(f,122-f)]
  d=v-u
  angle=prev+math.remainder(math.atan2(d.z,d.y)-prev,2*math.pi)
  prev=angle
  h.scale.y=d.length/(b-a).length
  h.keyframe_insert(data_path='scale',frame=f)
  key(h,f,u,angle)
for i,o in parts.items():
 ps=points(i);c=center(ps)
 print('PART',o.name,tuple(round(x,5) for x in c))
 if 'door' not in o.name:continue
 mid=0 if abs(c.x)<1 else math.copysign(4.88,c.x)
 edge=max(ps,key=lambda v:abs(v.x-mid))
 p=center([v for v in ps if abs(v.x-edge.x)<.006])
 h=group('Door_'+str(i),[i],p)
 for f in range(1,122):
  key(h,f,p,math.copysign(math.radians(100),c.x-p.x)*ease(min(f,122-f),1,15),1)
nose=pin(75)
nh=group('Gear_N',[75,76,77,79,80,82,84],nose)
print("NOSE PIN",nose)
na=math.pi/2
def nosepos(p,t):return nose+rot(na*t)@(p-nose)
bottom=min(nosepos(v,1).z for v in points(82))
for f in range(1,122):key(nh,f,nose,na*ease(min(f,122-f),12,55))
a=pin(86);b=center([v for v in points(85) if v.y<10.197]);joint=Vector((a.x,10.69,-.84))
for i,u,v in [(85,b,joint),(86,a,joint)]:
 path={}
 for f in range(1,62):
  t=ease(f,12,55)
  j=a+rot(-1.2*t)@(joint-a)
  path[f]=(nosepos(b,t) if i==85 else a,j)
 link(i,u,v,path)
for side,ids in [('L',(32,33,34,35,36,37,38,39,40,46,47,48)),('R',(49,50,60,61,62,63,64,65,51,57,58,59))]:
 upper,leg,cyl,beam,w1,w2,l1,l2,brace,r1,r2,r3=ids
 top=pin(upper);knee=pin(leg);x=top.x
 # Cylinder and beam share a 150 mm diameter transverse bearing.
 axle=center([v for v in points(beam) if v.y< -1.166 and v.y> -1.32 and v.z<-.058 and abs(math.hypot(v.y+1.243,v.z+.136)-.075)<.002])
 axle.x=x;axle.z=min(v.z for v in points(beam))+.075
 print('PINS',side,top,knee,axle)
 up=group('Trunnion_'+side,[upper],top)
 sh=group('Gear_'+side,[leg],knee)
 bh=group('Bogie_'+side,[beam,w1,w2],axle)
 bh.parent=sh
 # The stowed aft axle becomes the leading axle. The lug stays above the beam when extended.
 pitch=math.pi-math.radians(10)
 target=bottom-min((rot(pitch)@(v-axle)).z for v in points(w1))
 assert all(parts[i].parent==bh for i in (beam,w1,w2))
 swing=math.atan2((knee-top).z,(knee-top).y)
 maxarc=-math.pi/2-swing
 def P(y,z):return Vector((x,y,z))
 # The offset axle lug is on the end of a slider parallel to rest Y.
 rod=group('Piston_'+side,[cyl],axle)
 def bearing(i,y,z,r):
  ring=[v for v in points(i) if abs(v.y-y)<r and abs(v.z-z)<r]
  assert ring
  c=center(ring)
  return P(c.y,c.z)
 lower=bearing(cyl,-1.108,-.178,.044)
 upperpin=bearing(l2,-.517,-.097,.045)
 joint=bearing(l1,-.79,-.05,.031)
 A1=pin(r1)
 J=P(-.72,-.50)
 E=P(-1.99,-.149)
 # 47 and 48 are nested lengths of one pitch actuator.
 anchors={brace:(P(1.28,-.429),A1),l1:(lower,joint),l2:(upperpin,joint),r1:(A1,J),r2:(J,E),r3:(J,E)}
 for i,j,v in [(leg,l2,upperpin),(l2,l1,joint),(l1,cyl,lower),(cyl,beam,axle),(leg,r1,A1),(r1,r2,J),(r2,r3,(J+E)/2),(r3,beam,E)]:
  for n in [i,j]:parts[n]['Pin_%d_%d'%(i,j)]=list(v)
 tracks={i:{} for i in anchors}
 def solve(a,b,u,v,sign):
  d=b-a
  along=(u*u-v*v+d.length_squared)/(2*d.length)
  unit=d.normalized()
  return a+unit*along+Vector((0,-unit.z,unit.y))*sign*math.sqrt(max(0,u*u-along*along))
 for f in range(1,122):
  m=min(f,122-f);t=ease(m,12,55)
  alpha=maxarc*ease(m,26,55)
  k=top+rot(alpha)@(knee-top)
  beta=math.pi/2*t
  def move(p):return k+rot(beta)@(p-knee)
  extension=target-(top+rot(maxarc)@(knee-top)+rot(math.pi/2)@(axle-knee)).z
  slide=rot(beta)@Vector((0,extension*ease(m,32,55),0))
  q=move(axle)+slide
  tilt=pitch*ease(m,12,48)
  key(up,f,top,alpha);key(sh,f,k,beta);key(bh,f,rot(-beta)@(q-k),tilt-beta)
  key(rod,f,q,beta)
  def cart(p):return q+rot(tilt)@(p-axle)
  a=move(lower)+slide;b=move(upperpin)
  elbow=solve(a,b,(lower-joint).length,(upperpin-joint).length,1)
  p=move(A1);e=cart(E)
  rocker=solve(p,e,(A1-J).length,(E-J).length,1)
  if m<=12:elbow=joint;rocker=J
  for i,pair in [(brace,(anchors[brace][0],p)),(l1,(a,elbow)),(l2,(b,elbow)),(r1,(p,rocker)),(r2,(rocker,e)),(r3,(rocker,e))]:
   tracks[i][m]=pair
 for i,(a,b) in anchors.items():link(i,a,b,tracks[i])
s.frame_set(1)
for frame,label in [(1,'收起基准'),(12,'支柱启动'),(15,'舱门全开'),(30,'轮组出舱'),(45,'前轮下垂'),(55,'放下到位'),(61,'接地'),(67,'开始回收'),(107,'舱门开始关闭'),(110,'轮组归位'),(121,'收起基准')]:
 s.timeline_markers.new(label,frame=frame)
for name,p,size in [('Body',(0,1,0),(2.8,27,2.7)),('Nose',(0,15,0),(2,5,2)),('Tail',(0,-14,1.4),(1.4,6,1.6)),('Fin',(0,-14,3.6),(.35,4,4))]:
 box('COL_'+name,p,size,root)
for sign in [-1,1]:
 for j,(x,y,w,l,z) in enumerate([(4,1,5,5,0),(9,-1.8,5,3.7,-.2),(14.3,-5.6,5.6,2.6,-.5),(3,-16,5,2,1.5)]):
  b=box('COL_Panel_%s_%s'%(sign,j),(sign*x,y,z),(w,l,.42),root)
  b.rotation_euler.z=-sign*.61 if j!=3 else 0
# strip silhouette from projected triangles
strips={}
for o in objs:
 if not any(a in o.name for a in ['-wing','object486','object507','aileron','flap_9','flap_89','flap_root']):continue
 for tri in o.data.loop_triangles:
  a,b,c=[o.data.vertices[i].co for i in tri.vertices]
  for u,v in [(a,b),(b,c),(c,a)]:
   if u.x>v.x:u,v=v,u
   for j in range(math.ceil(u.x*20),math.ceil(v.x*20)):
    y=u.y+(v.y-u.y)*(j/20-u.x)/(v.x-u.x)
    r=strips.setdefault(j,[y,y]);r[0]=min(r[0],y);r[1]=max(r[1],y)
area=sum(b-a for a,b in strips.values())/20
print('WING',min(strips)/20,max(strips)/20,area,area*20/len(strips),[(j,strips.get(j)) for j in (60,160,300)])
node('REF_CG_provisional',(0,0,0),root)
for sign in [-1,1]:node('REF_Wing_'+str(sign),(sign*8,sum(strips[sign*160])/2,-.2),root)
def bounds():
 B.context.view_layer.update()
 pts=[o.matrix_world@v.co for o in objs for v in o.data.vertices]
 print('BOUNDS',s.frame_current,*[[round(fn(p[i] for p in pts),4) for i in range(3)] for fn in (min,max)])
coll=B.data.collections.new('Collision Proxies')
s.collection.children.link(coll)
for o in list(root.children_recursive):
 if o.name.startswith('COL_'):
  for collection in list(o.users_collection):collection.objects.unlink(o)
  coll.objects.link(o)
  o.display_type='WIRE'
  o.hide_render=True
s.frame_set(1);bounds()
export('H6J',root)
export('H6J_Colliders',root,True)
for n,f in [('GearDeploy',1),('GearRetract',61)]:
 s.frame_start=f;s.frame_end=f+60;s.frame_set(f);bounds()
 s.name=n
 export(n,root,True)
s.name='Mistel'
s.frame_start=1;s.frame_end=121;s.frame_set(61)
def vertices(o):
 return [o.matrix_world@v.co for v in o.data.vertices]
floor=min(p.z for o in gear if 'wheel' in o.name for p in vertices(o))
h=-floor
# Check triangles, including those crossing the aft boundary of the proxy.
dy,dz=3.0,5.3
aft=dy-9.5
zmax=-100
fore=-100
for o in objs:
 pts=vertices(o)
 for tri in o.data.loop_triangles:
  v=[pts[i] for i in tri.vertices]
  y=max(p.y for p in v)
  z=max(p.z for p in v)
  for a,b in zip(v,v[1:]+v[:1]):
   if a.y>=aft:zmax=max(zmax,a.z)
   if a.z>=dz-1.2:fore=max(fore,a.y)
   if (a.y-aft)*(b.y-aft)<0:zmax=max(zmax,a.lerp(b,(aft-a.y)/(b.y-a.y)).z)
   if (a.z-dz+1.2)*(b.z-dz+1.2)<0:fore=max(fore,a.lerp(b,(dz-1.2-a.z)/(b.z-a.z)).y)
print('CLEARANCE',h,aft,zmax,fore,aft-fore,dz-1.2-zmax)
assert fore<aft and zmax<dz-1.2
from mathutils.bvhtree import BVHTree
tree=BVHTree.FromObject(next(o for o in objs if o.name=='vehicle#0___0'),B.context.evaluated_depsgraph_get())
def dorsal(y):
 hit=tree.ray_cast(Vector((0,y,10)),Vector((0,0,-1)))[0]
 assert hit
 print('DORSAL',y,hit.z)
 return hit.z
assembly=node('Mistel_Ground',(0,0,0))
root.parent=assembly
root.location.z=h
kr=node('KR67_REF',(0,dy,h+dz),assembly)
kr['jsonKey']='Multirole1'
kr['GearState']='Retracted'
box('REF_Body',(0,1.5,0),(2.6,15.8,1.6),kr)
box('REF_Span',(0,-1,0),(14.3,3,.25),kr)
box('REF_Tail',(0,-6.304,.102),(1.49,3.964,1.278),kr)
for sign in [-1,1]:
 box('REF_TailSide',(sign*2,-4.775,.076),(.92,6.14,1.4),kr)
 box('REF_Elevator',(sign*3.398,-6.3225,1.1765),(2.268,3.207,2.013),kr)
base=node('PylonBase',(0,0,-.8),kr)
# Paired Mistel trestles. Local X is lateral, Y forward, Z up.
def finish(name,rgb,metal):
 mat=B.data.materials.new(name)
 mat.diffuse_color=(*rgb,1)
 mat.metallic=metal
 mat.roughness=.43
 return mat
paint=finish('Mistel_Sage',(.29,.37,.36),.32)
steel=finish('Mistel_Steel',(.37,.4,.41),.74)
dark=finish('Mistel_Joints',(.075,.092,.1),.6)
def detail(o,mat,r):
 o.data.materials.append(mat)
 mod=o.modifiers.new('Edge radius','BEVEL')
 mod.width=r
 mod.segments=3
 return o
def plate(n,p,d,parent,mat):
 o=box(n,p,d,parent)
 o.data.transform(Matrix.Diagonal(Vector((*d,1))))
 o.scale=(1,1,1)
 return detail(o,mat,.014)
def pinmesh(n,p,r,length,parent,mat,axis=(0,0,1)):
 B.ops.mesh.primitive_cylinder_add(vertices=24,radius=r,depth=length)
 o=B.context.object
 o.name=n;o.parent=parent;o.location=p
 o.rotation_euler=Vector(axis).to_track_quat('Z','Y').to_euler()
 return detail(o,mat,.006)
def stay(n,a,b,w,depth,mat):
 delta=b-a
 o=plate(n,(a+b)*.5,(depth,w,delta.length),kr,mat)
 o.rotation_euler=delta.to_track_quat('Z','X').to_euler()
 return o
for sign in (-1,1):
 x=sign*.96
 plate('Mistel_Shoe',(x,0,-.035),(.32,.58,.11),base,paint)
 pinmesh('Mistel_Socket',(x,0,-.118),.125,.115,base,steel)
 pinmesh('Mistel_Ring',(x,0,-.17),.132,.035,base,dark)
export('PylonSeparated',base)
for sign in (-1,1):
 peak=Vector((sign*.96,0,-1.055))
 pinmesh('ExplosiveBolts',peak,.084,.21,kr,steel)
 pinmesh('Mistel_Clevis',peak-Vector((0,0,.09)),.095,.255,kr,dark,(1,0,0))
 for side in (-1,1):
  pinmesh('Mistel_Cap',peak+Vector((side*.137,0,-.09)),.065,.035,kr,steel,(1,0,0))
 for i,(x,y) in enumerate([(1.18,-1.25),(1.18,2.38),(.32,-.42)]):
  hit,normal,_,_=tree.ray_cast(Vector((sign*x,dy+y,10)),Vector((0,0,-1)))
  assert hit and normal.z>.1
  print('FOOT',hit,normal)
  foot=hit-Vector((0,dy,dz))
  shoe=plate('Mistel_Foot',foot,(.25,.42,.09),kr,dark)
  shoe.rotation_euler=normal.to_track_quat('Z','Y').to_euler()
  toe=foot+normal*.09
  pinmesh('Mistel_Hinge',toe,.067,.215,kr,steel,(1,0,0))
  tip=peak+Vector((-.07*sign if i==2 else .035*sign,0,-.09))
  stay('Mistel_Strut',toe,tip.lerp(toe,.085),.235 if i!=2 else .17,.105,paint)
  stay('Mistel_End',tip.lerp(toe,.115),tip,.086,.073,steel)
export('MountedReference',assembly)
B.ops.object.select_all(action='DESELECT')
for a in B.context.screen.areas:
 if a.type=='VIEW_3D':
  rv=a.spaces.active.region_3d
  rv.view_location=(0,0,4)
  rv.view_distance=43
  rv.view_rotation=Vector((-1,.6,-.28)).to_track_quat('-Z','Y')
  a.spaces.active.overlay.show_relationship_lines=False
B.context.preferences.filepaths.save_version=0
B.ops.wm.save_as_mainfile(filepath=str(D/'Assembly.blend'))













