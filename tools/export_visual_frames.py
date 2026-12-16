import bpy,struct,os
root=bpy.data.collections['05_Internal']
origin=bpy.context.scene.objects['H6J'].matrix_world.inverted()
with open(os.path.join(os.path.dirname(bpy.data.filepath),'visual_frames.bytes'),'wb') as f:
 f.write(struct.pack('<i',len(root.all_objects)))
 for o in root.all_objects:
  m=o.data;mat=origin@o.matrix_world
  f.write(struct.pack('<ii',len(m.vertices),len(m.loop_triangles)))
  for v in m.vertices:
   x,y,z=mat@v.co;f.write(struct.pack('<fff',x,z,y))
  for tri in m.loop_triangles:
   a,b,c=tri.vertices;f.write(struct.pack('<HHHB',a,c,b,tri.material_index))
