def probe(x,y):
 dg=bpy.context.evaluated_depsgraph_get()
 a=c.matrix_world@Vector(((x-360)*c.data.ortho_scale/720,(220-y)*c.data.ortho_scale/720,0))
 d=c.rotation_euler.to_matrix()@Vector((0,0,-1))
 for _ in range(3):
  ok,b,n,f,o,m=s.ray_cast(dg,a,d)
  if not ok:break
  print('RAY',o.name,b);a=b+d*.001
render('Rear4',(1.76,-18,2.8),(1.86,-4,2.8),3.6)
probe(335,35)
render('RearAngle4',(2.8,-16,2.55),(1.86,-4,2.8),3.6)
render('TailEnd4',(1,-25,3.6),(0,-16,3.6),3)
