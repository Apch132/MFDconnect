"""blender -b -t 8 -P tools/LauncherArt/render.py -- /tmp/parts [part ...]
Orthographic product plates. One world unit = 100 logical pixels.
"""
import bpy as b, os, sys, math
from mathutils import Vector
args = sys.argv[sys.argv.index('--')+1:]
os.makedirs(args[0],exist_ok=True)
b.ops.wm.read_factory_settings(use_empty=True)
s=b.context.scene
s.render.engine='CYCLES'
s.cycles.samples=24
s.cycles.use_denoising=False
s.render.film_transparent=True
s.view_settings.view_transform='AgX'
s.view_settings.look='AgX - Medium High Contrast'
s.world=b.data.worlds.new('Studio')
s.world.color=(.36,.41,.46)
def mat(name,c,rough=.52,metal=.12,grain=0):
    m=b.data.materials.new(name)
    m.use_nodes=True
    n=m.node_tree.nodes
    p=n.get('Principled BSDF')
    p.inputs['Base Color'].default_value=(*c,1)
    p.inputs['Metallic'].default_value=metal
    p.inputs['Roughness'].default_value=rough
    if grain:
        tex=n.new('ShaderNodeTexNoise')
        tex.inputs['Scale'].default_value=64
        bump=n.new('ShaderNodeBump')
        bump.inputs['Strength'].default_value=grain
        bump.inputs['Distance'].default_value=.006
        link=m.node_tree.links.new
        link(n.new('ShaderNodeTexCoord').outputs['Object'],tex.inputs['Vector'])
        link(tex.outputs['Fac'],bump.inputs['Height'])
        link(bump.outputs[0],p.inputs['Normal'])
    return m
metal=mat('Gunmetal',(.055,.067,.072),.43,.56,.27)
steel=mat('Steel',(.5,.52,.52),.22,.94)
rim=mat('Phosphate',(.112,.129,.135),.39,.76)
boot=mat('Elastomer',(.017,.021,.023),.63,0,.32)
key=mat('PBT',(.079,.086,.084),.46,.05,.22)
black=mat('Recess',(.003,.004,.005),.8)
glass=mat('Filter',(.009,.027,.026),.18,.44)
green=mat('Phosphor',(.28,.92,.55))
cloth=mat('Webbing',(.084,.09,.055),.89,0,.88)
thread=mat('Thread',(.24,.22,.13),.79)
red=mat('Enamel',(.58,.019,.008),.31,.2,.08)
def finish(x,y,z,w,h,d,m,r=0,a=0):
    o=b.context.object
    o.location=Vector((x,y,z))*.01
    o.dimensions=Vector((w,h,d))*.01
    b.ops.object.transform_apply(location=False,rotation=False,scale=True)
    o.rotation_euler.z=a
    o.data.materials.append(m)
    if r:
        v=o.modifiers.new('Fillet','BEVEL')
        v.width=.01*r
        v.segments=4
        v.harden_normals=True
        o.modifiers.new('Normals','WEIGHTED_NORMAL')
    return o
def box(x,y,z,w,h,d,m,r=0,a=0):
    b.ops.mesh.primitive_cube_add()
    return finish(x,y,z,w,h,d,m,r,a)
def disk(x,y,z,w,d,m,r=0,n=48):
    b.ops.mesh.primitive_cylinder_add(vertices=n)
    return finish(x,y,z,w,w,d,m,r)
def screw(x,y,z):
    disk(x,y,z,17,2,black,.6)
    disk(x,y,z+1,13,3,rim,1)
    disk(x,y,z+2.55,6,.2,black,0,6)
    disk(x,y,z+2.7,3,.2,metal,0,6)
def lamp(pos,power,size):
    b.ops.object.light_add(type='AREA',location=pos)
    o=b.context.object
    o.rotation_euler=(-o.location).to_track_quat('-Z','Y').to_euler()
    o.data.energy=power
    o.data.shape='RECTANGLE'
    o.data.size=size
    o.data.size_y=size*.47
def plate(tablet):
    box(0,0,-55,1310,860,25,cloth if tablet else black)
    if tablet:
        for i in [-1,1]:
            box(i*605,0,-28,110,188,23,boot,6)
            box(i*605,0,-13,110,168,12,cloth,4)
            for k in range(38): box(i*608,k*4-74,-6,105,1.8,2,cloth,.8)
            box(i*613,0,0,13,182,14,rim,5)
            for j in [-1,1]:
                box(i*581,j*86,0,73,13,14,rim,5)
                for k in range(9): box(i*(620+k*4),j*73,-3,3,1,1,thread)
    w=1160 if tablet else 1264
    box(0,0,-10,w,794,56,boot,25)
    box(0,0,13,w-12,782,24,metal,11)
    box(0,0,25,w-25,768,9,boot,4)
    box(0,0,26,w-29,764,13,metal,6)
    for i in [-1,1]:
        x=i*(w/2-35)
        for j in [-1,1]:
            if tablet:
                box(x,j*352,31,80,87,27,boot,13)
                for k in range(4): box(x+i*29,j*(321+6*k),44,14,3,4,metal,1)
            screw(x,j*360,45 if tablet else 33)
            if not tablet:
                for k in range(6): box(x,j*(278+k*7),33,29,4,3,black,1)
        if tablet:
            box(x+i*15,0,36,49,248,35,boot,16)
            for k in range(-9,10): box(x+i*15,k*12,52,40,9,10,metal,4)

def instrument():
    box(0,0,-26,300,300,72,boot,19)
    box(0,0,9,294,294,20,metal,9)
    box(0,0,20,221,221,10,rim,4)
    box(0,0,24,217,217,9,black,4)
    box(0,0,29,202,202,2,glass,1)
    for i in [-1,1]:
        for j in [-1,1]:
            screw(137*i,137*j,20)
            disk(115*i,121*j,26,20,15,boot,3,16)
            box(115*i,121*j,34,2,13,1,steel)
        for k in range(-4,5):
            for x,y in [(i*125,k*23),(k*23,i*125)]:
                d=17 if k%2==0 else 10
                box(x,y,21,d+4,d+4,7,black,3)
                box(x,y,25,d,d,9,key,3)
                if d==17: box(x,y,30,7,2,1,green)
        for k in range(-3,4):
            box(i*83,k*19,31,9 if k%2 else 4,1,1,green)
            box(i*27,k*16,31,27 if k==0 else 10,1,1,green)
    for o in s.objects:
        o.location=Vector(o.location)
        from mathutils import Euler
        rot=Euler((.32,-.4,-.17))
        o.location=rot.to_matrix()@o.location
        o.rotation_euler=rot.to_matrix().to_euler()
for name,w,h,scale in [('bezel',1280,820,1),('mount',1280,820,1),('osb',122,47,3),('guard',56,60,5),('toggle',54,56,5),('socket',54,56,5),('unit',412,412,2)]:
    if len(args)>1 and name not in args[1:]: continue
    b.ops.object.select_all(action='SELECT')
    b.ops.object.delete()
    if name in ['mount','bezel']: plate(name=='mount')
    if name=='unit': instrument()
    if name=='osb':
        box(0,0,0,121,46,9,rim,4)
        box(0,0,3,119,44,11,black,5)
        box(0,-1,8,111,39,12,boot,5)
        box(0,1,13,108,36,11,key,5)
    if name=='guard':
        box(0,0,0,39,52,15,red,6)
        for i in [-1,1]: box(i*18,0,5,7,49,13,red,3)
        for i in range(4): box(0,-11-i*3,8,31,1.8,2.4,red,.8)
        box(0,26,6,54,5,5,steel,2)
        for i in [-1,1]: box(i*16,25,6,15,10,11,red,4)
        box(0,25,6,15,9,10,metal,3)
    if name=='socket':
        disk(0,0,0,40,4,black,1)
        disk(0,0,2,37,4,steel,1)
        disk(0,0,5,32,6,steel,1,6)
        disk(0,0,8,24,3,rim,.8)
        disk(0,0,10,21,3,black,1)
        disk(0,0,12,14,5,steel,2)
    if name=='toggle':
        box(0,-9,20,8,27,9,steel,3.8).rotation_euler.x=-.53
        disk(0,-19,27,11,6,steel,2.7)
    a=w*.01
    lamp((-.54*a,.67*a,.84*a),a*a*14,a*.9)
    lamp((.65*a,.17*a,.42*a),a*a*4,a*.59)
    lamp((-.2*a,-.8*a,.25*a),a*a*2,a*.8)
    b.ops.object.camera_add(location=(0,0,18))
    s.camera=b.context.object
    s.camera.data.type='ORTHO'
    s.camera.data.ortho_scale=max(w,h)*.01
    s.render.resolution_x=w*scale
    s.render.resolution_y=h*scale
    s.render.resolution_percentage=100
    s.render.filepath=os.path.abspath(args[0]+'/'+name+'.png')
    b.ops.render.render(write_still=True)
