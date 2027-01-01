# Makes src/pieces.bin.gz (pieces.bin.gz in the current folder) from an export of the player model, made by version 0.6.1 of the mod.
import numpy as np, struct
from PIL import Image, ImageDraw
from scipy.sparse import coo_matrix
from scipy.sparse.csgraph import connected_components
import sys; D=sys.argv[1].rstrip('/')+'/' # the folder of the unpacked model export
def shape(f):
    b=open(D+f,'rb').read(); n,=struct.unpack_from('<i',b,0); o=4
    P=np.frombuffer(b,'<f4',n*3,o).reshape(-1,3); o+=n*12
    U=np.frombuffer(b,'<f4',n*2,o).reshape(-1,2); o+=n*8
    m,=struct.unpack_from('<i',b,o); o+=4
    T=np.frombuffer(b,'<i4',m,o).reshape(-1,3); o+=m*4
    k,=struct.unpack_from('<i',b,o); o+=4; J=[]
    for i in range(k):
        ok,x,y,z=struct.unpack_from('<?fff',b,o); o+=13; J.append((x,y,z) if ok else None)
    return P,U,T,J
def shells(P,T,scale=20000):
    k=np.unique(np.round(P*scale).astype(np.int64),axis=0,return_inverse=True)[1].reshape(-1)
    t=k[T]; n=k.max()+1
    e=np.r_[t[:,[0,1]],t[:,[1,2]]]
    c=connected_components(coo_matrix((np.ones(len(e)),(e[:,0],e[:,1])),shape=(n,n)),directed=False)[1]
    lab=c[t[:,0]]
    u,inv,cnt=np.unique(lab,return_inverse=True,return_counts=True)
    order=np.argsort(-cnt); rank=np.empty_like(order); rank[order]=np.arange(len(order))
    return rank[inv],k
TEX=np.asarray(Image.open(D+'textures/0_MIM_Outer_B.png').convert('RGB'))[::-1].astype(float) # row 0 = v 0
def render(P,U,T,yaw=0,pitch=0,colors=None,box=None,size=700,mask=None,lit=True,ids=False,cull=False):
    """colors: per triangle rgb 0-255 or None for texture. returns image and id buffer"""
    a=np.radians(yaw);p=np.radians(pitch)
    R=np.array([[1,0,0],[0,np.cos(p),-np.sin(p)],[0,np.sin(p),np.cos(p)]])@np.array([[np.cos(a),0,np.sin(a)],[0,1,0],[-np.sin(a),0,np.cos(a)]])
    c=np.array([0,.5,0]); Q=(P-c)@R.T  # +z towards viewer
    sel=np.arange(len(T)) if mask is None else np.nonzero(mask)[0]
    if box is None: box=(-.62,-.55,.62,.55)
    s=size/(box[2]-box[0]); H=int((box[3]-box[1])*s)
    X=(-Q[:,0]-box[0])*s if False else (Q[:,0]*-1-box[0])*s; Y=(box[3]-Q[:,1])*s; Z=Q[:,2]
    zb=np.full((H,size),-1e9); img=np.full((H,size,3),70.); idb=np.full((H,size),-1)
    for t in sel:
        i,j,k=T[t]; x=X[[i,j,k]];y=Y[[i,j,k]]
        x0,x1=max(0,int(np.floor(x.min()))),min(size-1,int(np.ceil(x.max())));y0,y1=max(0,int(np.floor(y.min()))),min(H-1,int(np.ceil(y.max())))
        if x0>x1 or y0>y1: continue
        d=(y[1]-y[2])*(x[0]-x[2])+(x[2]-x[1])*(y[0]-y[2])
        if abs(d)<1e-9: continue
        gx,gy=np.meshgrid(np.arange(x0,x1+1)+.5,np.arange(y0,y1+1)+.5)
        a0=((y[1]-y[2])*(gx-x[2])+(x[2]-x[1])*(gy-y[2]))/d; a1=((y[2]-y[0])*(gx-x[2])+(x[0]-x[2])*(gy-y[2]))/d; a2=1-a0-a1
        ins=(a0>=-1e-6)&(a1>=-1e-6)&(a2>=-1e-6)
        z=a0*Z[i]+a1*Z[j]+a2*Z[k]; sub=zb[y0:y1+1,x0:x1+1]; ins&=z>sub
        if not ins.any(): continue
        sub[ins]=z[ins]; idb[y0:y1+1,x0:x1+1][ins]=t
        if colors is None:
            uv=a0[ins][:,None]*U[i]+a1[ins][:,None]*U[j]+a2[ins][:,None]*U[k]
            uv=uv-np.floor(uv); px=np.minimum((uv*1024).astype(int),1023); col=TEX[px[:,1],px[:,0]]*1.5
        else: col=np.repeat(np.asarray(colors[t],float)[None],ins.sum(),0)
        if lit:
            n=np.cross(Q[j]-Q[i],Q[k]-Q[i]); n/=np.linalg.norm(n)+1e-12; col=col*(.45+.55*abs(n@np.array([.3,.4,.86])))
        img[y0:y1+1,x0:x1+1][ins]=np.minimum(col,255)
    return Image.fromarray(img.astype(np.uint8)),idb
def sheet(ims,cols,labels=None):
    w=max(i.width for i in ims);h=max(i.height for i in ims);r=-(-len(ims)//cols)
    o=Image.new('RGB',(w*cols,h*r),(30,30,30));d=ImageDraw.Draw(o)
    for n,i in enumerate(ims):
        o.paste(i,(n%cols*w,n//cols*h))
        if labels: d.text((n%cols*w+5,n//cols*h+4),labels[n],fill=(255,255,0))
    return o
import colorsys
def islands(f):
    P,U,T,J=shape(f); lab,k=shells(P,T)
    key=np.c_[k,np.round(U*4096).astype(int)]
    kk=np.unique(key,axis=0,return_inverse=True)[1].reshape(-1); t=kk[T]; n=kk.max()+1
    e=np.r_[t[:,[0,1]],t[:,[1,2]]]
    c=connected_components(coo_matrix((np.ones(len(e)),(e[:,0],e[:,1])),shape=(n,n)),directed=False)[1][t[:,0]]
    u,i,m=np.unique(c,return_inverse=True,return_counts=True); o=np.argsort(-m,kind='stable'); r=np.empty_like(o); r[o]=np.arange(len(o)); 
    return P,U,T,lab,r[i.reshape(-1)]
def uvmap(U,T,val,S=1024):
    im=np.full((S,S),-1); cnt=0; clash=0
    for t in range(len(T)):
        u=U[T[t]]; u=(u-np.floor(u.mean(0)))*S; x,y=u[:,0],u[:,1]
        x0,x1=max(0,int(x.min())),min(S-1,int(np.ceil(x.max())));y0,y1=max(0,int(y.min())),min(S-1,int(np.ceil(y.max())))
        d=(y[1]-y[2])*(x[0]-x[2])+(x[2]-x[1])*(y[0]-y[2])
        if abs(d)<1e-9 or x0>x1 or y0>y1: continue
        gx,gy=np.meshgrid(np.arange(x0,x1+1)+.5,np.arange(y0,y1+1)+.5)
        a0=((y[1]-y[2])*(gx-x[2])+(x[2]-x[1])*(gy-y[2]))/d;a1=((y[2]-y[0])*(gx-x[2])+(x[0]-x[2])*(gy-y[2]))/d
        ins=(a0>=0)&(a1>=0)&(a0+a1<=1); im[y0:y1+1,x0:x1+1][ins]=val[t]
    return im
import gzip
from scipy.ndimage import distance_transform_edt
NAMES='Hood Coat Tunic Strap Bag Gloves Trousers Boots Beak Eyes Metal Mask Sleeves Cuffs Skirt Pockets ArmGuards Belt Cords Brooch'.split()
I={n:i for i,n in enumerate(NAMES)}
P,U,T,lab,c=islands('prefab_PlayerPuppet/r0.shape0.bin'); M=P[T].mean(1)
byshell={1:'Mask',2:'Bag',3:'Beak',4:'Cords',5:'Eyes',6:'Eyes',7:'Strap',8:'Cords',21:'Brooch',24:'Brooch',22:'Pockets',23:'Pockets',25:'Metal',26:'Metal',27:'Metal',**{i:'Metal' for i in range(9,21)}}
hand={'Hood':[19,20,30],'Coat':[29,60,61,135],'Sleeves':[31,32],'Cuffs':[9,10],'Tunic':[138,139],'Metal':[41],'Belt':[128,163,164],'Skirt':[78,79,80,104,105,161,162,165,167,169,170],'Trousers':[39,40],'Boots':[33,34,36,37,68,69,72,73,115,116]}
of={i:n for n,l in hand.items() for i in l}
piece=np.zeros(len(T),int)
for j in range(c.max()+1):
    q=c==j; s=lab[q][0]
    if s: n=byshell[s]
    elif j in of: n=of[j]
    else:
        x=abs(M[q].mean(0)[0]); n='ArmGuards' if .28<x<.37 else 'Gloves' if x>.38 else None
        assert n,(j,x)
    piece[q]=I[n]
m=uvmap(U,T,piece); 
# overlaps: every triangle's middle must read back its own piece
um=U[T].mean(1); px=np.minimum(((um-np.floor(um))*1024).astype(int),1023); A=np.linalg.norm(np.cross(P[T[:,1]]-P[T[:,0]],P[T[:,2]]-P[T[:,0]]),axis=1)
idx=distance_transform_edt(m<0,return_distances=False,return_indices=True); full=m[idx[0],idx[1]].astype(np.uint8)
bad=full[px[:,1],px[:,0]]!=piece; print('covered',(m>=0).mean(),'wrong tris',bad.sum(),'area share',A[bad].sum()/A.sum())
sig=TEX.reshape(16,64,16,64,3).mean((1,3)).round().astype(np.uint8)
open('pieces.bin.gz','wb').write(gzip.compress(sig.tobytes()+full.tobytes(),9,mtime=0))
