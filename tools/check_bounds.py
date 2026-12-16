import UnityPy,sys
from UnityPy.helpers.TypeTreeGenerator import TypeTreeGenerator
d=sys.argv[1]
e=UnityPy.load(*[d+'/'+x+'.assets' for x in ['globalgamemanagers','resources','sharedassets0','sharedassets1']])
e.typetree_generator=t=TypeTreeGenerator('2022.3.62f2')
t.load_local_dll_folder(d+'/Managed')
objs=list(e.objects)
ids={o.path_id for o in objs if o.type.name=='MonoScript' and o.read().m_ClassName=='AircraftDefinition'}
for o in objs:
 if o.type.name!='MonoBehaviour':continue
 try:s='AircraftDefinition' if int.from_bytes(o.get_raw_data()[20:28],'little') in ids else ''
 except:continue
 if s=='AircraftDefinition':
  a=o.read_typetree()
  print({k:v for k,v in a.items() if isinstance(v,str) and v and len(v)<65})
  if a['code']!='KR-67':continue
  import numpy as np,re
  from scipy.spatial.transform import Rotation
  def xyz(v):return [v.x,v.y,v.z]
  def walk(t,M):
   g=t.m_GameObject.read()
   for comp in g.m_Component:
    ptr=comp.component
    if ptr.type.name!='MeshFilter':continue
    mesh=ptr.read().m_Mesh
    if not mesh.m_PathID:continue
    b=mesh.read().m_LocalAABB
    center=M[:3,:3]@xyz(b.m_Center)+M[:3,3]
    extent=abs(M[:3,:3])@xyz(b.m_Extent)
    print(g.m_Name,(center-extent).round(3),(center+extent).round(3))
   for c in t.m_Children:
    b=c.read()
    q=b.m_LocalRotation
    L=np.eye(4)
    L[:3,:3]=Rotation.from_quat(xyz(q)+[q.w]).as_matrix()@np.diag(xyz(b.m_LocalScale))
    L[:3,3]=xyz(b.m_LocalPosition)
    walk(b,M@L)
  print(a['length'],a['width'],a['height'],a['spawnOffset'])
  walk(o.assets_file.objects[a['unitPrefab']['m_PathID']].read().m_Component[0].component.read(),np.eye(4))

