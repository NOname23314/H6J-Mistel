dg=bpy.context.evaluated_depsgraph_get()
for i,j in [(495,230),(462,312),(391,140)]:
 a=c.matrix_world@Vector(((i-360)*3.6/720,(220-j)*3.6/720,0));d=c.rotation_euler.to_matrix()@Vector((0,0,-1))
 for _ in range(4):
  ok,b,n,f,o,m=s.ray_cast(dg,a,d)
  if not ok:break
  print(o.name,b);a=b+d*.001
