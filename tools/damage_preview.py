import bpy,struct,numpy as np,os
from mathutils import Vector
s=bpy.context.scene
bpy.ops.wm.read_factory_settings(use_empty=True)
s=bpy.context.scene
base=os.path.abspath('assets')
mats=[]
for rgb in [(.65,.67,.68),(.13,.32,.24),(.34,.24,.14),(.66,.6,.48)]:
 m=bpy.data.materials.new('Preview');m.diffuse_color=(*rgb,1);mats.append(m)
with open(base+'/damage_preview.bin','rb') as f:
 while block:=f.read(12):
  k,n,t=struct.unpack('<iii',block)
  p=np.frombuffer(f.read(n*12),dtype='<f4').reshape((-1,3))
  idx=np.frombuffer(f.read(t*4),dtype='<i4').reshape((-1,3))
  mesh=bpy.data.meshes.new('skin');mesh.from_pydata(p.tolist(),[],idx[:,::-1].tolist());mesh.materials.append(mats[k]);mesh.update()
  o=bpy.data.objects.new('skin',mesh);s.collection.objects.link(o)
s.render.engine='BLENDER_WORKBENCH';s.render.resolution_x=1050;s.render.resolution_y=570;s.render.resolution_percentage=100
sh=s.display.shading;sh.color_type='MATERIAL';sh.show_cavity=True;sh.cavity_type='BOTH';sh.show_shadows=True
bpy.ops.object.camera_add();c=s.camera=bpy.context.object;c.data.type='ORTHO'
def render(name,pos,look,size):
 c.location=pos;c.rotation_euler=(Vector(look)-c.location).to_track_quat('-Z','Y').to_euler();c.data.ortho_scale=size
 s.render.filepath=base+'/'+name+'.png';bpy.ops.render.render(write_still=True)
render('Tear',(17,-1,6),(14,-4.5,-.1),4.1)
render('Bend',(11,25,3),(10,-2,0),17)

