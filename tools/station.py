for o in [O['Tail_L_Strips'],O['Tail_R_Strips']]:
 for x in [.65,1.21]:
  a=pts(o);print(x,[(round(float(y),3),round(float(z),3)) for _,y,z in a[np.abs(abs(a[:,0])-x)<.04][::4]])
for o in [O['Wing_Fairing_Cage_1'],O['Wing_R_Strips'],O['Fin_Strips']]:
 a=pts(o);print(o.name,np.unique(np.round(a[:,1],2))[:14],a.min(0),a.max(0))
