"""Build the original MarsDSN station. Requires numpy, Pillow and io_object_mu's mu.py.
Run in a staging folder. Copy MarsDSN.mu and MarsDSNAtlas.png to Terrain/Mars together.
Coordinates are metres, +Z up in Python, +Y up after the .mu export.
"""
from pathlib import Path
import math
import numpy as np
from PIL import Image
from mu import (Mu,MuObject,MuTransform,MuTagLayer,MuMesh,MuRenderer,
                MuMaterial,MuMatTex,MuTexture)
HERE=Path(__file__).resolve().parent
NAME='MarsDSN'
X,Y,Z=np.eye(3)
V=[]; N=[]; UV=[]; T=[]
# Solid UV islands, with several nearly equal whites to articulate reflector panels.
COLORS=[
    (238,239,237),(225,230,231),(233,235,234),(215,222,224),
    (177,189,194),(138,152,162),(85,103,117),(47,62,75),
    (204,97,43),(240,154,48),(77,135,156),(148,201,213),
    (176,158,141),(146,129,111),(115,103,94),(27,42,54)]
def unit(p): return p/np.linalg.norm(p)
def plane(a):
    u=unit(np.cross(Z if abs(a[2])<.92 else Y,a))
    return u,np.cross(a,u)
def circle(n,u,v,phase=0):
    return [u*math.cos(t)+v*math.sin(t) for t in
            phase+np.arange(n)*math.tau/n]
def face(points,col,normals=None):
    i=len(V)
    if normals is None:
        normals=[unit(np.cross(points[1]-points[0],points[2]-points[0]))]*len(points)
    V.extend(points);N.extend(normals)
    UV.extend([((col%4+.5)/4,(col//4+.5)/4)]*len(points))
    T.extend((i,i+j,i+j+1) for j in range(1,len(points)-1))
def shaft(a,b,r,col,n=8,r2=None,caps=True,smooth=False):
    if r2 is None:r2=r
    axis=unit(b-a)
    ring=circle(n,*plane(axis),math.pi/n)
    lower=[a+r*k for k in ring];upper=[b+r2*k for k in ring]
    if caps:
        face(lower[::-1],col);face(upper,col)
    for j in range(n):
        i=j-1
        ns=None
        if smooth:
            ni,nj=[unit(ring[m]+axis*((r-r2)/np.linalg.norm(b-a))) for m in (i,j)]
            ns=[ni,nj,nj,ni]
        face([lower[i],lower[j],upper[j],upper[i]],col,ns)
def bar(a,b,r,col=4):shaft(a,b,r,col,3,caps=False)
def box(o,u,v,w,col):
    for i,j,k in ((u,v,w),(w,u,v),(v,w,u)):
        for sign in [-1,1]:
            center=o+sign*k
            face([center-i-sign*j,center+i-sign*j,center+i+sign*j,center-i+sign*j],col)
def tower(c,s,az,el,main=False):
    a,e=np.deg2rad([az,el])
    h=X*math.cos(a)+Y*math.sin(a)
    u=Y*math.cos(a)-X*math.sin(a)
    axis=h*math.cos(e)+Z*math.sin(e)
    v=np.cross(axis,u)
    pivot=c+22*s*Z
    vertex=pivot+6*s*axis
    # The foundations can accommodate several metres of local terrain variation.
    def ring(z1,z2,r,col,r2=None):
        shaft(c+Z*z1*s,c+Z*z2*s,r*s,col,16 if main else 12,
              (r if r2 is None else r2)*s,smooth=True)
    shaft(c-6*Z,c+2.1*s*Z,16*s,13,16 if main else 12)
    ring(2,2.5,16.3,12)
    ring(2.5,4,12.5,6)
    ring(4,9,12.2,3,10)
    ring(9,9.7,10.6,8)
    ring(9.7,10.8,10.3,6)
    ring(10.8,11.3,10.8,4)
    # Concrete A-frame and elevation journals.
    for sign in (-1,1):
        trunnion=pivot+sign*u*7.2*s
        for side in (-1,1):
            base=c+s*(11*Z+sign*u*6.5+side*h*5.9)
            shaft(base,trunnion,2.5*s,2,5,r2=1.85*s)
        shaft(trunnion,trunnion+sign*u*2.25*s,3.3*s,5,10)
        shaft(trunnion+sign*u*2.25*s,trunnion+sign*u*2.6*s,2.5*s,8,10)
        shaft(trunnion+sign*u*2.6*s,trunnion+sign*u*2.8*s,1.5*s,4,8)
    shaft(pivot-u*8*s,pivot+u*8*s,2.85*s,6,8)
    shaft(pivot-3.8*s*axis,vertex,4*s,5,12,r2=8*s)
    # Two concentric reflector skins separated by a turned metal rim.
    # The inner face is a paraboloid with D=70 m, focal length 27.5 m.
    count=32 if main else 24
    directions=circle(count,u,v)
    def panel(r,d,depth=0):
        return vertex+s*(d*r+axis*(r*r/110.-depth))
    def normal(r,d):return unit(axis-d*r/55.)
    radii=([3,7,12,17,22,27,31,35] if main else [3,10,17,24,30,35])
    for j,d in enumerate(directions):
        prev=directions[j-1]
        for k,(r1,r2) in enumerate(zip(radii,radii[1:])):
            pairs=[(r1,prev),(r2,prev),(r2,d),(r1,d)]
            shade=(0,2,2,0,2,1,2,2)[(j*3+k*7)%8]
            face([panel(r,b) for r,b in pairs],shade,[normal(r,b) for r,b in pairs])
        for r1,r2 in [(3,14),(14,25),(25,35)]:
            pairs=[(r1,d),(r2,d),(r2,prev),(r1,prev)]
            face([panel(r,b,.68) for r,b in pairs],4,[-normal(r,b) for r,b in pairs])
        face([panel(35,prev,.68),panel(35,d,.68),panel(35,d),panel(35,prev)],3)
    # Annular back-up truss and radial braces.
    rays=circle(12 if main else 8,u,v)
    for j,d in enumerate(rays):
        foot=pivot+s*(d*5-2*axis)
        joint=panel(24,d,5)
        lip=panel(34.8,d,.6)
        bar(foot,joint,.57*s,6)
        bar(joint,lip,.38*s,5)
        bar(joint,panel(24,rays[j-1],5),.31*s,5)
        bar(joint,panel(19,d,.53),.32*s,3)
        bar(joint,panel(28,d,.52),.32*s,3)
        bar(foot,panel(13,d,.55),.45*s,4)
        if main:bar(joint,panel(29,rays[j-1],.59),.22*s,4)
    # Receiver cabin and the Cassegrain feed quadripod.
    shaft(vertex-axis*s,vertex+axis*s*2.4,s*3.8,6,12,r2=s*3.3)
    shaft(vertex+axis*s*2.4,vertex+axis*s*4.3,s*1.8,3,10,r2=s*1.25)
    feed=vertex+axis*s*22
    for d in circle(4,u,v,math.pi/4):
        other=np.cross(axis,d)
        top=feed+2.25*s*d
        for sign in (-1,1):
            base=panel(28.5,unit(d+.09*sign*other),.10)
            bar(base,top,.245*s,5)
            if main:bar((base+top)*.5,(top+panel(28.5,d))*.5,.12*s,4)
    shaft(feed-1.3*s*axis,feed,1.1*s,6,12,r2=3.4*s)
    shaft(feed,feed+.38*s*axis,3.4*s,1,12)
    shaft(feed+.38*s*axis,feed+1.1*s*axis,1.75*s,8,8,r2=1.25*s)
    return feed
def buildings(c):
    # Service hall, instrument room, inset glazing, ducts, antenna mast.
    def block(x,y,z,w,d,h,col):box(c+x*X+y*Y+z*Z,w*X/2,d*Y/2,h*Z/2,col)
    block(0,0,-2.1,40,23,7.8,13)
    block(0,0,1.95,40.5,23.5,.3,12)
    block(-6,0,5.7,22,17,7.2,3)
    block(11,1,4.55,12,13,4.9,4)
    block(-6,0,9.35,23,17.7,.4,6)
    block(11,1,7.1,12.5,13.5,.3,6)
    block(-6,0,8.75,22.1,17.1,.4,8)
    block(-6,0,7.25,22.12,17.12,1.8,7)
    for sign in (-1,1):
        for x in range(-15,5,3):block(x,8.59*sign,7.25,2.55,.08,1.25,10)
        for y in range(-6,7,3):block(-6+11.09*sign,y,7.5, .08,2.45,.82,10)
    for x in (8,14):
        block(x,-5.55,4.1,4.8,.2,4,7)
        block(x,-5.7,4,4.35,.2,3.76,5)
        block(x,-5.9,6.2,5,.9,.2,8)
    for x in (-12,-6,0):
        block(x,3,10.4,4.1,5,1.7,4)
        shaft(c+X*x+Y*3+Z*11.2,c+X*x+Y*3+Z*11.45,1.83,6,8)
    p=c+X*14+Y*5
    for i in range(5):shaft(p+Z*(7+2*i),p+Z*(9+2*i),.25,8 if i%2 else 0,6)
    for d in (-X,-Y,X):bar(p+Z*14,p+Z*7.1+3*d,.085,6)
    shaft(p+Z*17,p+Z*19,.08,6,4)
def node(name,position=(0,0,0)):
    o=MuObject(name);o.transform=MuTransform();o.transform.name=name
    o.transform.localPosition=position;o.transform.localRotation=(1,0,0,0)
    o.transform.localScale=(1,1,1)
    o.tag_and_layer=MuTagLayer();o.tag_and_layer.layer=15;o.tag_and_layer.tag='Untagged'
    return o
def main():
    feed=tower(np.zeros(3),1,-63,51,True)
    tower(-69*X-31*Y,34/70,-93,38)
    tower(69*X-31*Y,34/70,-33,65)
    buildings(28*X+47*Y)
    m=Mu(NAME);m.obj=node(NAME)
    mat=MuMaterial();mat.name=NAME+'_Enamel';mat.shaderName='KSP/Diffuse'
    mat.colorProperties['_Color']=(1,1,1,1)
    tex=MuTexture();tex.name=NAME+'Atlas';tex.type=0
    ref=MuMatTex();ref.index=0;ref.scale=(1,1);ref.offset=(0,0)
    mat.textureProperties['_MainTex']=ref;m.materials=[mat];m.textures=[tex]
    palette=np.array(COLORS,dtype=np.uint8).reshape(4,4,3)[::-1]
    Image.fromarray(palette.repeat(32,axis=0).repeat(32,axis=1)).save(HERE/(tex.name+'.png'))
    child=node(NAME+'_Array');child.shared_mesh=geo=MuMesh()
    geo.verts=list(map(tuple,V));geo.normals=list(map(tuple,N))
    geo.uvs=UV;geo.submeshes=[T];child.renderer=MuRenderer();child.renderer.materials=[0]
    m.obj.children=[child,node(NAME+'Feed',tuple(feed))]
    path=str(HERE/(NAME+'.mu'));m.write(path)
    restored=Mu();restored.read(path)
    mesh=restored.obj.children[0].shared_mesh
    xyz=np.array(mesh.verts);normals=np.array(mesh.normals);tri=np.array(mesh.submeshes[0])
    a,b,c=xyz[tri].transpose(1,0,2)
    area=np.cross(b-a,c-a)
    assert np.allclose(xyz,V) and np.allclose(np.linalg.norm(normals,axis=1),1)
    assert np.all(np.sum(area*normals[tri].mean(axis=1),axis=1)>1e-5)
    assert len(tri)<65535 and len(xyz)<65535
    print(len(xyz),'vertices',len(tri),'triangles',xyz.min(axis=0),xyz.max(axis=0))
    print('Radius',np.linalg.norm(xyz[:,:2],axis=1).max(),'m, feed in Unity',feed[[0,2,1]])
if __name__=='__main__':main()
