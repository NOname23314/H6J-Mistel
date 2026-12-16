import bpy as B
from pathlib import Path
from mathutils import Matrix,Vector
from mathutils.bvhtree import BVHTree
import math
def tree(o):
 return BVHTree.FromPolygons([o.matrix_world@v.co for v in o.data.vertices],[p.vertices[:] for p in o.data.polygons])
def num(o):return o.name.split('#')[1].split('_')[0]
B.ops.wm.open_mainfile(filepath=str(Path('../H6J-Mistel.blend').resolve()),use_scripts=False)
A=Matrix.Rotation(math.pi,4,'Z')@Matrix.Translation((0,0,-6.45))
ref={o.name:[(A@o.matrix_world)@v.co for v in o.data.vertices] for o in B.context.scene.objects if 'gear' in o.name and o.visible_get()}
assert len(ref)==43
B.ops.wm.open_mainfile(filepath=str(Path('assets/Assembly.blend').resolve()),use_scripts=False)
s=B.context.scene
gear=[s.objects[n] for n in ref]
doors=[o for o in gear if 'door' in o.name]
walls=[o for o in s.objects if o.name.startswith('vehicle#') and o not in gear and o.type=='MESH']
static={o:tree(o) for o in walls}
descriptions={1:'原始收起态',15:'舱门全开，轮组开始出舱',30:'支柱前摆，轮架反向补偿',45:'放下后段',61:'全放下，前轮先接地',121:'镜像回收完成'}
seen={}
by={int(num(o)):o for o in gear}
pins={}
for o in gear:
 for k in o.keys():
  if k.startswith('Pin_'):pins.setdefault(k,[]).append(o)
assert len(pins)==16
peak=0
interference={}
face_gap=0
for f in range(1,122):
 s.frame_set(f)
 if f in (1,121):
  inv=s.objects['H6J'].matrix_world.inverted()
  err=max(((inv@o.matrix_world)@v.co-ref[o.name][v.index]).length for o in gear for v in o.data.vertices)
  print('REST',f,err)
  assert err<.00001
 for name,pair in pins.items():
  a,b=pair
  gap=(a.matrix_world@Vector(a[name])-b.matrix_world@Vector(b[name])).length
  peak=max(peak,gap)
  assert gap<.00002,(f,name,gap)
 for link,beam,cyl,leg,w1,w2 in [(47,35,34,33,36,37),(58,61,60,50,62,63)]:
  rel=by[leg].matrix_world.inverted()@by[cyl].matrix_world
  assert abs(rel.translation.x)+abs(rel.translation.z)<.00002 and rel.to_quaternion().angle<.001
  assert abs(rel.translation.y)<.24
  for i,j in ([(46,47),(38,39)] if link==47 else [(57,58),(64,65)]):
   t=tree(by[i])
   gap=min(t.find_nearest(by[j].matrix_world@v.co)[3] for v in by[j].data.vertices)
   face_gap=max(face_gap,gap)
   assert gap<.0025,(f,i,j,gap)
  for i,j in [(link,beam),(link,cyl),(link,w1),(link,w2),(cyl,w1),(cyl,w2),(cyl,beam)]:
   if tree(by[i]).overlap(tree(by[j])):interference.setdefault((i,j),[]).append(f)
 hits={}
 obstacles={**static,**{o:tree(o) for o in doors}}
 for o in gear:
  if o in doors:continue
  t=tree(o)
  for w,u in obstacles.items():
   n=len(t.overlap(u))
   if n:hits[num(o)+'/'+num(w)]=n
 for pair in hits:seen.setdefault(pair,[]).append(f)
 if f not in descriptions:continue
 print('HIT',f,descriptions[f],hits)
 if f==61:
  by={int(num(o)):o for o in gear}
  assert all(o.parent for o in gear)
  for side,ids,cylinder,leg,links in [('L',[36,37],34,33,[46,47,48,38,39]),('R',[62,63],60,50,[57,58,59,64,65])]:
   for i in ids:
    assert by[i].parent.name=='Bogie_'+side
    assert not tree(by[i]).overlap(tree(by[leg]))
   for i in ids+links[:3]:
    assert not tree(by[i]).overlap(tree(by[cylinder])),(i,cylinder)
   z=[min((by[i].matrix_world@v.co).z for v in by[i].data.vertices) for i in ids]
   centers=[sum((by[i].matrix_world@Vector(c) for c in by[i].bound_box),Vector())/8 for i in ids]
   d=centers[0]-centers[1]
   assert d.y>0 and abs(math.degrees(math.atan2(d.z,d.y))+10)<.02
   assert abs(z[0])<.001 and .20<z[1]<.22
  assert abs(s.objects['Gear_N'].rotation_euler.x-math.pi/2)<.0001
 print('SAMPLE',f,[(num(o),round(min((o.matrix_world@v.co).z for v in o.data.vertices),4)) for o in gear if 'wheel' in o.name])
import bpy as B
from pathlib import Path
print('JOINT',peak,'face clearance',face_gap,'CONTACT',interference)
assert not interference,interference
for pair,frames in seen.items():
 print('PAIR',pair,'baseline' if 1 in frames else 'NEW',[f for f in frames if f<=61])
for p in Path('assets').absolute().glob('*.fbx'):
 B.ops.wm.read_factory_settings(use_empty=True)
 B.ops.import_scene.fbx(filepath=str(p),anim_offset=0)
 s=B.context.scene
 print(p.name,len(s.objects),len(B.data.actions),len([o for o in s.objects if o.name.startswith('COL_')]),[i.name for i in B.data.images if i.source=='FILE' and not Path(B.path.abspath(i.filepath)).exists()])
 if B.data.actions:
  a=B.data.actions[0]
  print(a.name,a.frame_range[:])
  for f in a.frame_range:
   s.frame_set(round(f))
   print(f,[(o.name[:10],round(min((o.matrix_world@v.co).z for v in o.data.vertices),4)) for o in s.objects if 'wheel' in o.name])
 cols=[o for o in s.objects if o.name.startswith('COL_')]
 assert len(cols)==(17 if p.stem=='H6J_Colliders' else 0)
 if p.stem=='MountedReference':
  wheels=[min((o.matrix_world@v.co).z for v in o.data.vertices) for o in s.objects if 'wheel' in o.name]
  print('ground',wheels,'KR',s.objects['KR67_REF'].matrix_world.translation[:])
  assert len(wheels)==5 and abs(min(wheels))<.001 and sum(abs(z)<.001 for z in wheels)==3 and max(wheels)<.22
  assert abs(s.objects['KR67_REF'].matrix_world.translation.z-s.objects['H6J'].matrix_world.translation.z-5.3)<.001





