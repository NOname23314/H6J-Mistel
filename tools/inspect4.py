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
