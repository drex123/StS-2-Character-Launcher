"""Heroes of the installed mods for the editor.
 own    - Severyn: project.json, full editing, the mod is rebuilt
 pieces - a folder rig/model with parts.txt and PNG parts (Арія of WolfOpera); its moves are code of the mod, so they can be watched, not changed
 spine  - a package (.pck) or loose files with a Spine skeleton in JSON; corrections are laid over the author's animations
The author's files are copied to heroes/<id>/original before the first change and can be put back."""
import json,struct,hashlib,re,shutil,os,math,time
from pathlib import Path
import numpy as np
from PIL import Image
MODS=STORE=Path('.') # both are set by studio.point()
OWN='Severyn'
# ---------- Godot package ----------
def pck(f):
 """{path:(position of its record, absolute offset, size)}"""
 o={}
 with open(f,'rb') as h:
  assert h.read(4)==b'GDPC','це не пакунок Godot';v,*_=struct.unpack('<4I',h.read(16));assert v in(2,3),f'формат пакунка {v} не підтримується'
  fl,base=struct.unpack('<IQ',h.read(12));assert not fl&1,'пакунок зашифровано'
  if v==3:h.seek(struct.unpack('<Q',h.read(8))[0])
  else:h.seek(16*4,1)
  for _ in range(struct.unpack('<I',h.read(4))[0]):
   n=struct.unpack('<I',h.read(4))[0];p=h.read(n).rstrip(b'\0').decode('utf8');at=h.tell();a,s=struct.unpack('<QQ',h.read(16));h.read(20);o[p.replace('res://','')]=(at,a+(base if fl&2 or v==2 else 0),s,base if fl&2 or v==2 else 0)
 return o
def get(f,ix,p):
 with open(f,'rb') as h:h.seek(ix[p][1]);return h.read(ix[p][2])
def replace(src,dst,files):
 """copy of the package where some files have new contents (added at the end, their records point there)"""
 ix=pck(src);tmp=Path(str(dst)+'.new');shutil.copyfile(src,tmp)
 with open(tmp,'r+b') as h:
  for path,data in files.items():at,_,_,base=ix[path];h.seek(0,2);h.write(bytes(-h.tell()%16));pos=h.tell();h.write(data);h.seek(at);h.write(struct.pack('<QQ',pos-base,len(data))+hashlib.md5(data).digest())
 n=pck(tmp);assert all(get(tmp,n,k)==v for k,v in files.items());os.replace(tmp,dst)
def texture(im):
 """a texture as Godot keeps it, with smaller copies; the colour of the edges does not fade to black"""
 import io
 im=im.convert('RGBA');w,h=im.size;L=[];a=np.asarray(im).astype(np.float32);q=np.concatenate([a[...,:3]*(a[...,3:]+.5),a[...,3:]+.5],2)
 while True:
  b=io.BytesIO();o=a if not L else np.concatenate([q[...,:3]/q[...,3:],q[...,3:]-.5],2);Image.fromarray(o.clip(0,255).round().astype(np.uint8)).save(b,'PNG');d=b'PNG '+b.getvalue();L.append(struct.pack('<I',len(d))+d);H,W=q.shape[:2]
  if H==1 and W==1:break
  z=(max(1,W//2),max(1,H//2));q=np.stack([np.asarray(Image.fromarray(q[...,i]).resize(z,Image.BOX)) for i in range(4)],2)
 return b'GST2'+struct.pack('<12I',1,w,h,0,4294967295,0,0,0,1,w+h*65536,len(L)-1,5)+b''.join(L)
def ctex(b):
 import io
 for m in(b'\x89PNG',b'RIFF'):
  i=b.find(m,0,200)
  if i>=0:return Image.open(io.BytesIO(b[i:])).convert('RGBA')
 raise AssertionError('текстуру героя стиснуто для відеокарти, прочитати її не можна')
# ---------- which heroes are there ----------
def spine_files(D):
 """(where, skeleton path, reader) of the first JSON skeleton of a mod"""
 for f in sorted(D.glob('*.pck')):
  try:ix=pck(f)
  except Exception:continue
  s=[p for p in ix if p.endswith('.spjson')]
  if s:return f,sorted(s,key=lambda p:-ix[p][2])[0],ix
 for f in sorted(D.rglob('*.json')):
  if f.stat().st_size>2000 and list(f.parent.glob('*.atlas')):
   try:
    if b'"bones"' in f.read_bytes():return f,None,None
   except OSError:pass
 return None
def heroes():
 o=[]
 for D in sorted(MODS.iterdir()) if MODS.exists() else []:
  try:
   if not D.is_dir() or D.name in('LauncherOptions','LauncherGallery'):continue
   m=next((json.loads(f.read_text(encoding='utf-8-sig')) for f in D.glob('*.json') if b'"id"' in f.read_bytes()[:3000]),{})
   if not any(b'CharacterModel' in f.read_bytes() for f in D.glob('*.dll')):continue
   h=dict(id=D.name,name=m.get('name',D.name),author=m.get('author',''),version=m.get('version',''))
   if (D/'rig/model/parts.txt').exists():h['kind']='pieces'
   elif spine_files(D):h['kind']='spine'
   else:h.update(kind='none',why='Автор зберігає вигляд героя у форматі, якого редактор не знає (не Spine JSON і не окремі частини PNG).')
   o.append(h)
  except Exception as e:o.append(dict(id=D.name,name=D.name,kind='none',why=f'Не вдалося прочитати мод: {e}'))
 return o
def hero(i):
 h=next((h for h in heroes() if h['id']==i),None);assert h,'Такого героя не знайдено. Можливо, мод прибрали.';assert h['kind']!='none',h.get('why','Героя не можна відкрити.');return h
# ---------- author's files ----------
def watched(h):
 D=MODS/h['id']
 if h['kind']=='pieces':return [D/'rig/model/parts.txt',*sorted((D/'rig/model').glob('*.png')),*[f for f in(D/'rig/rooms.png',D/'rig/wolves.png') if f.exists()]]
 f,p,_=spine_files(D);return [f] if p else [f,*f.parent.glob('*.atlas'),*f.parent.glob('*.png')]
def digest(h):
 x=hashlib.md5()
 for f in watched(h):x.update(f.name.encode()+f.read_bytes())
 return x.hexdigest()
def box(i):return STORE/re.sub(r'[^\w.\-]','_',i)
def original(h):
 """copies the author's files once, again for a new version of the mod. Returns (folder, where the former files and changes lie when the mod was updated)"""
 B=box(h['id']);S=B/'state.json';now=digest(h);st=json.loads(S.read_text(encoding='utf8')) if S.exists() else None;D=MODS/h['id']
 if st and now in(st['original'],st.get('installed')):return B/'original',None
 old=None
 if st: # updated by the author or the launcher
  old=B/time.strftime('before-%Y-%m-%d_%H-%M-%S');old.mkdir(parents=True)
  for n in('original','project.json','img'):
   if (B/n).exists():shutil.move(str(B/n),str(old/n))
 for f in watched(h):t=B/'original'/f.relative_to(D);t.parent.mkdir(parents=True,exist_ok=True);shutil.copy2(f,t)
 S.write_text(json.dumps(dict(original=now)),encoding='utf8');return B/'original',old
def note(h):
 S=box(h['id'])/'state.json';st=json.loads(S.read_text(encoding='utf8'));st['installed']=digest(h);S.write_text(json.dumps(st),encoding='utf8')
def restore(h):
 O,_=original(h);D=MODS/h['id']
 for f in O.rglob('*'):
  if f.is_file():shutil.copy2(f,D/f.relative_to(O))
 note(h)
# ---------- pieces ----------
LABEL={11:'Волосся',19:'Плащ',31:'Хвіст',14:'Дальня нога',12:'Ближня нога',18:'Дальнє плече',10:'Тулуб',9:'Пояс',5:'Ближня кисть зі шпагою',7:'Ближнє плече',6:'Накидка з аксельбантами',1:'Голова',21:'Жабо',8:'Дальня шпага',23:'Дальня кисть'}
ROOM=((0,'b','Багаття',675,67,-9),(1,'c','Крамниця',285,0,0))
def clip(form,label,dur,loop,**x):return dict(form=form,label=label,dur=dur,loop=loop,swap=None,color=None,interp='linear',plant=False,tracks={},**x)
def pieces(h,src=None,I=None):
 O,new=src or original(h);R=O/'rig';I=I or box(h['id'])/'img';I.mkdir(exist_ok=True);wolf=h['id']=='WolfOpera';parts=[]
 for l in (R/'model/parts.txt').read_text().splitlines():
  if not l.strip():continue
  i,x,y,w,hh=map(int,l.split());q=Image.open(R/f'model/{i}.png');q.convert('RGBA').save(I/f'{i}.png')
  parts.append(dict(name=f'p{i}',piece=i,label=LABEL.get(i,f'Частина {i}') if wolf else f'Частина {i}',img=f'{i}.png',M=[w/q.width,0,x,0,hh/q.height,y],tint=[1,1,1],bones=[''],soft=.8,show=True))
 F=lambda n,p,cx=0,gy=0:dict(name=n,cx=cx,gy=gy,scale=1,bones=[],parts=p)
 P=dict(version=1,hero=h['id'],forms=dict(a=F('Бій',parts,658,1144)),clips={});X={}
 if wolf:
  P['clips']=dict(idle_loop=clip('a','Спокій',6,True,cue=-1),attack=clip('a','Атака 1',.9,False,cue=0),attack2=clip('a','Атака 2',.9,False,cue=1),skill=clip('a','Навичка',.9,False,cue=2),power=clip('a','Талант',1.1,False,cue=3),hurt=clip('a','Отримує удар',.6,False,cue=4),finale=clip('a','Фінал',1.7,False,cue=5),order=clip('a','Наказ зграї',.9,False,cue=6))
  W=Image.open(R/'wolves.png').convert('RGBA');z=W.width
  for i,b in enumerate(((0,0,z//2,627),(z//2,0,z,627),(0,627,612,z),(612,627,z,z))):W.crop(b).resize((280,280),Image.LANCZOS).save(I/f'fx_wolf{i}.png')
  Q=Image.open(R/'rooms.png').convert('RGBA');c=Q.width//2
  for i,f,n,H,ox,oy in ROOM:
   Q.crop((i*c,0,i*c+c,Q.height)).save(I/f'room{i}.png');P['forms'][f]=F(n,[dict(name=f'room{i}',room=i,label='Уся картинка',img=f'room{i}.png',M=[H/c,0,ox-H/2,0,H/Q.height,oy-.46*H-H/2],tint=[1,1,1],bones=[''],soft=.8,show=True)]);P['clips']['room'+f]=clip(f,'Стоїть нерухомо',2,True)
  X=dict(motion='wolf',scenes=dict(a=dict(fight=[.256,480,740]),b={f'camp{k}':[.38,651,716] for k in(1,2,3)},c=dict(shop=[1,564,766],shop_blitz=[1,564,766])))
 else:P['clips']['still']=clip('a','Без руху (рухи написані в коді мода)',2,True)
 return P,X,new
def warp(img,M,x0,y0,w,h):
 """the picture placed by M, cut to the rectangle x0,y0,w,h"""
 a=np.array([[M[0],M[1],M[2]-x0],[M[3],M[4],M[5]-y0],[0,0,1]]);b=np.linalg.inv(a);k=max(1,round(math.sqrt(abs(b[0,0]*b[1,1]-b[0,1]*b[1,0]))));q=np.array(img.convert('RGBA')).astype(np.float32);q[...,:3]*=q[...,3:]/255 # premultiplied, no dark edges
 q=Image.merge('RGBA',[Image.fromarray(q[...,i].round().astype('uint8')) for i in range(4)]);c=b[:2]/1;s=1/k
 o=q.transform((w*k,h*k),Image.AFFINE,(c[0,0]*s,c[0,1]*s,c[0,2],c[1,0]*s,c[1,1]*s,c[1,2]),Image.BICUBIC)
 if k>1:o=o.resize((w,h),Image.BOX)
 v=np.array(o).astype(np.float32);v[...,:3]=np.where(v[...,3:]>0,v[...,:3]*255/np.maximum(v[...,3:],1),0);return Image.fromarray(v.clip(0,255).round().astype('uint8'))
def bake_pieces(h,P):
 O,_=original(h);base=pieces(h)[0];D=MODS/h['id']/'rig';I=box(h['id'])/'img';rows=[];files={}
 B={p['name']:p for f in base['forms'].values() for p in f['parts']};K=base['forms']['a'];G=P['forms']['a'];k=G['scale']/K['scale']
 S=lambda M,g,b:[M[0]*g['scale']/b['scale'],M[1]*g['scale']/b['scale'],(M[2]-g['cx'])*g['scale']/b['scale']+b['cx'],M[3]*g['scale']/b['scale'],M[4]*g['scale']/b['scale'],(M[5]-g['gy'])*g['scale']/b['scale']+b['gy']] # whole-figure size and centre go into every part
 for p in G['parts']:
  assert p['name'] in B,'Цей мод знає лише свої частини: нову додати не можна.'
  if not p['show']:continue
  i=p['piece'];M=S(p['M'],G,K);q=Image.open(I/p['img'])
  if p['img']==f'{i}.png' and np.allclose(M,B[p['name']]['M'],atol=1e-3):
   rows.append(next(l for l in (O/'rig/model/parts.txt').read_text().splitlines() if l.split() and l.split()[0]==str(i)));continue
  C=[(M[0]*u+M[1]*v+M[2],M[3]*u+M[4]*v+M[5]) for u in(0,q.width) for v in(0,q.height)];x0,y0=(math.floor(min(c[j] for c in C)+1e-6) for j in(0,1));x1,y1=(math.ceil(max(c[j] for c in C)-1e-6) for j in(0,1));assert 0<x1-x0<4000 and 0<y1-y0<4000,f'«{p["label"]}» завелика'
  rows.append(f'{i} {x0} {y0} {x1-x0} {y1-y0}');files[f'model/{i}.png']=warp(q,M,x0,y0,x1-x0,y1-y0)
 assert rows,'Не можна сховати всі частини.'
 rooms=None
 for i,f,_,H,ox,oy in ROOM:
  if f not in P['forms']:continue
  g=P['forms'][f]
  if not g['parts']:continue
  p=g['parts'][0];b=base['forms'][f];M=S(p['M'],g,b);M0=B[p['name']]['M']
  if p['img']==f'room{i}.png' and p['show'] and np.allclose(M,M0,atol=1e-3):continue
  rooms=rooms or Image.open(O/'rig/rooms.png').convert('RGBA');c=rooms.width//2;to=lambda m:[m[0]/M0[0],m[1]/M0[0],(m[2]-M0[2])/M0[0],m[3]/M0[4],m[4]/M0[4],(m[5]-M0[5])/M0[4]]
  rooms.paste(warp(Image.open(I/p['img']),to(M),0,0,c,rooms.height) if p['show'] else Image.new('RGBA',(c,rooms.height)),(i*c,0))
 restore(h) # always from the author's files, so repeated installs do not blur the pictures
 for n,q in files.items():q.save(D/n)
 if rooms:rooms.save(D/'rooms.png')
 (D/'model/parts.txt').write_text('\n'.join(rows)+'\n');note(h)
# ---------- spine ----------
def atlas(text):
 """{page:{region:{x,y,w,h,rot,ox,oy,ow,oh}}}"""
 o={};page=None;r=None
 for l in text.splitlines()+['']:
  s=l.strip()
  if not s:page=None;continue
  if page is None:page=s;o[page]={};r=None;continue
  if ':' not in s:r=o[page][s]=dict(x=0,y=0,w=0,h=0,rot=0,ox=0,oy=0,ow=0,oh=0);continue
  if r is None:continue
  k,v=(q.strip() for q in s.split(':',1));n=[q.strip() for q in v.split(',')]
  if k=='bounds':r['x'],r['y'],r['w'],r['h']=map(int,n)
  elif k=='xy':r['x'],r['y']=map(int,n)
  elif k=='size':r['w'],r['h']=map(int,n)
  elif k=='offsets':r['ox'],r['oy'],r['ow'],r['oh']=map(int,n)
  elif k=='orig':r['ow'],r['oh']=map(int,n)
  elif k=='offset':r['ox'],r['oy']=map(int,n)
  elif k=='rotate':r['rot']={'true':90,'false':0}.get(v) if v in('true','false') else int(v)
 for g in o.values():
  for r in g.values():r['ow']=r['ow'] or r['w'];r['oh']=r['oh'] or r['h']
 return o
def region(page,r):
 w,h=(r['h'],r['w']) if r['rot'] in(90,270) else (r['w'],r['h']);q=page.crop((r['x'],r['y'],r['x']+w,r['y']+h))
 if r['rot']:q=q.rotate(-r['rot'],expand=True)
 o=Image.new('RGBA',(r['ow'],r['oh']));o.paste(q,(r['ox'],r['oh']-r['oy']-r['h']));return o
def load_spine(h,src=None):
 """(skeleton, atlas text, page name -> picture, old files, where to write: skeleton and atlas and page name -> texture)"""
 O,new=src or original(h);f,p,_=spine_files(O)
 if p:
  ix=pck(f);J=json.loads(get(f,ix,p));A=[q for q in ix if q.endswith('.spatlas')];stem=p.rsplit('.',1)[0];a=next((q for q in A if q.rsplit('.',1)[0]==stem),A[0] if A else None);assert a,'немає атласу Spine';W=dict(file=f,skeleton=p,atlas=a,raw=json.loads(get(f,ix,a)));a=W['raw']['atlas_data']
  def where(n):
   n=n.rsplit('/',1)[-1];i=next((q for q in ix if q.endswith('/'+n+'.import')),None);assert i,f'немає текстури {n}'
   t=re.search(r'path(?:\.\w+)?="res://([^"]+)"',get(f,ix,i).decode())[1];return t
  W['texture']=where;page=lambda n:ctex(get(f,ix,where(n)))
 else:
  J=json.loads(f.read_text(encoding='utf-8-sig'));q=next(f.parent.glob('*.atlas'));a=q.read_text(encoding='utf8');page=lambda n:Image.open(f.parent/n).convert('RGBA');W=dict(file=f,skeleton=None,atlas=q)
 return J,a,page,new,W
def spine(h,src=None,I=None):
 J,at,page,new,_=load_spine(h,src);I=I or box(h['id'])/'img';I.mkdir(exist_ok=True);warn=set();R={}
 for pg,g in atlas(at).items():
  im=page(pg)
  for n,r in g.items():R.setdefault(n,(im,r))
 W=[];ix={};bones=[]
 for b in J['bones']:
  r,sx,sy,hx,hy=(math.radians(b.get('rotation',0)),b.get('scaleX',1),b.get('scaleY',1),math.radians(b.get('shearX',0)),math.radians(b.get('shearY',0)));m=np.array([[math.cos(r+hx)*sx,-math.sin(r+hy)*sy,b.get('x',0)],[math.sin(r+hx)*sx,math.cos(r+hy)*sy,b.get('y',0)],[0,0,1]])
  if b.get('inherit',b.get('transform','normal'))!='normal':warn.add('особливе успадкування кісток')
  ix[b['name']]=len(W);W.append(W[ix[b['parent']]]@m if 'parent' in b else m);bones.append(dict(name=b['name'],label=b['name'],parent=b.get('parent',''),x=round(W[-1][0,2],2),y=round(-W[-1][1,2],2)))
 for k,n in(('ik','IK'),('transform','звʼязки кісток'),('path','рух за кривою'),('physics','фізика'),('constraints','звʼязки кісток')):
  if J.get(k):warn.add(n)
 skins=J.get('skins') or [];skins=skins if isinstance(skins,list) else [dict(name=n,attachments=a) for n,a in skins.items()]
 used={s['name']:({s['attachment']} if s.get('attachment') else set()) for s in J['slots']}
 for a in J.get('animations',{}).values():
  if a.get('attachments') or a.get('deform'):warn.add('деформація сітки')
  for s,t in a.get('slots',{}).items():used[s]|={k['name'] for k in t.get('attachment',[]) if k.get('name')}
 parts=[];mesh={}
 for s in J['slots']:
  for k in skins:
   for n,a in k.get('attachments',{}).get(s['name'],{}).items():
    if n not in used[s['name']] or f'{s["name"]}|{n}' in mesh:continue
    t=a.get('type','region')
    if t not in('region','mesh'):warn.add({'clipping':'маски','linkedmesh':'повʼязані сітки'}.get(t,t));continue
    if a.get('sequence'):warn.add('покадрові частини');continue
    q=R.get(a.get('path',a.get('name',n)))
    if not q:warn.add(f'немає картинки {n}');continue
    b=ix[s['bone']]
    if t=='region':
     r=math.radians(a.get('rotation',0));w,hh=a['width']*a.get('scaleX',1)/2,a['height']*a.get('scaleY',1)/2;V=[[[b,a.get('x',0)+x*math.cos(r)-y*math.sin(r),a.get('y',0)+x*math.sin(r)+y*math.cos(r),1]] for x,y in((-w,hh),(w,hh),(w,-hh),(-w,-hh))];uv=[0,0,1,0,1,1,0,1];T=[0,1,2,0,2,3]
    else:
     uv=a['uvs'];T=a['triangles'];v=a['vertices'];V=[]
     if len(v)==len(uv):V=[[[b,v[i],v[i+1],1]] for i in range(0,len(v),2)]
     else:
      i=0
      while i<len(v):c=int(v[i]);V.append([[int(v[i+1+4*j]),*v[i+2+4*j:i+5+4*j]] for j in range(c)]);i+=1+4*c
    img=region(*q);U=np.array(uv).reshape(-1,2);keep=(0,0,img.width,img.height)
    if t=='mesh': # one big picture for many meshes: each part gets its own piece of it
     x0,y0=np.floor(U.min(0)*img.size).astype(int);x1,y1=np.ceil(U.max(0)*img.size).astype(int);keep=(max(0,int(x0)),max(0,int(y0)),max(int(x0)+1,int(x1)),max(int(y0)+1,int(y1)))
    c=img.crop(keep);name=f'{s["name"]}|{n}';file=re.sub(r'[^\w.\-]','_',name)+'.png';c.save(I/file);px=(U*img.size-[keep[0],keep[1]]);P=np.array([sum(w*(W[i]@[x,y,1]) for i,x,y,w in q)[:2]*[1,-1] for q in V]);M=np.linalg.lstsq(np.c_[px,np.ones(len(px))],P,rcond=None)[0].T.flatten().round(5).tolist()
    mesh[name]=dict(v=V,uv=(px/[c.width,c.height]).round(6).flatten().tolist(),tri=T);parts.append(dict(name=name,slot=s['name'],att=n,label=s['name']+('' if n==s['name'] else ' / '+n),img=file,M=M,M0=M,tint=[1,1,1],bones=[s['bone']],soft=.8,show=True))
 assert parts,'у скелеті немає частин, які можна показати'
 end=lambda x:max([0]+[end(v) for v in(x.values() if isinstance(x,dict) else x) if isinstance(v,(dict,list))]+([x['time']] if isinstance(x,dict) and isinstance(x.get('time'),(int,float)) else []))
 P=dict(version=1,hero=h['id'],forms=dict(a=dict(name='Герой',cx=0,gy=0,scale=1,bones=bones,parts=parts)),clips={n:dict(clip('a',n,round(end(a),3) or 1,'loop' in n.lower() or 'idle' in n.lower()),interp='spline',base=n) for n,a in J.get('animations',{}).items()})
 if not P['clips']:P['clips']['still']=clip('a','Без руху',1,True)
 return P,dict(raw=J,mesh=mesh,warn=sorted(warn),scenes={}),new
def grow(text,im,add):
 """the first page of the atlas with more pictures under it: (text, picture)"""
 L=text.splitlines();a=next(i for i,l in enumerate(L) if l.strip());b=next((i for i in range(a,len(L)) if not L[i].strip()),len(L));z=next((i for i in range(a+1,b) if L[i].strip().startswith('size:')),None);assert z is not None,'В атласі героя немає розміру сторінки, додати малюнок не можна.'
 W=max(im.width,*(q.width+8 for _,q in add));x,y,row=4,im.height+4,0;at=[]
 for n,q in sorted(add,key=lambda v:-v[1].height):
  if x+q.width+4>W:x=4;y+=row+8;row=0
  at.append((n,q,x,y));x+=q.width+8;row=max(row,q.height)
 H=(y+row+4+3)//4*4;W=(W+3)//4*4;assert max(W,H)<=8192,'Додані малюнки не вміщаються на текстуру героя: зменш їх або прибери зайві.';o=Image.new('RGBA',(W,H));o.paste(im,(0,0));N=[]
 for n,q,x,y in at:o.paste(q,(x,y));N+=[n,f'bounds:{x},{y},{q.width},{q.height}']
 L[z]=f'size:{W},{H}';return '\n'.join(L[:b]+N+L[b:])+'\n',o
def bake_spine(h,J,P):
 A=[p for p in P['forms']['a']['parts'] if p.get('own') and p['show']];I=box(h['id'])/'img';_,text,page,_,W=load_spine(h);b=json.dumps(J,ensure_ascii=False,separators=(',',':')).encode();S={s['name'] for s in J['slots']};D=MODS/h['id'];O=box(h['id'])/'original';to=D/W['file'].relative_to(O);add=[]
 for p in A:
  assert re.fullmatch(r'studio_\w{1,40}',p['name']) and p['name'] in S and re.fullmatch(r'[\w.\-]+\.png',p['img']),'Додану деталь пошкоджено.';q=Image.open(I/p['img']).convert('RGBA');M=p['M'];k=min(1,1.3*math.sqrt(abs(M[0]*M[4]-M[1]*M[3])),1024/max(q.size))
  if k<1:q=q.resize((max(1,round(q.width*k)),max(1,round(q.height*k))),Image.LANCZOS)
  add.append((p['name'],q))
 if add:n=next(l.strip() for l in text.splitlines() if l.strip());text,im=grow(text,page(n),add)
 F={W['skeleton']:b}
 if W['skeleton'] and add:F[W['atlas']]=json.dumps(dict(W['raw'],atlas_data=text),ensure_ascii=False).encode();F[W['texture'](n)]=texture(im)
 restore(h) # always from the author's files
 if W['skeleton']:replace(W['file'],to,F)
 else:
  to.write_bytes(b)
  if add:im.save(to.parent/n);(D/W['atlas'].relative_to(O)).write_text(text,encoding='utf8')
 note(h)
# ---------- a new version of the mod: the user's changes go over to it ----------
def merge(P,U,B,skip=(),size=lambda q,p:(1,1)):
 """P: the figure of the new version, U: the user's figure over the former version, B: the former version as it was. What the user changed is kept, the rest is the author's.
 Values are taken as they stand and never added up: an author who has already taken them over changes nothing. -> (names of new parts, labels of vanished ones)"""
 new=[];lost=[];near=lambda a,b:len(a)==len(b) and np.allclose(a,b,atol=1e-3)
 for f,F in P['forms'].items():
  u,b=(X['forms'].get(f) for X in(U,B))
  if not u or not b:new+=[p['name'] for p in F['parts']];continue
  N={p['name']:p for p in F['parts']};Q={p['name']:p for p in u['parts']};O={p['name']:p for p in b['parts']};new+=[n for n in N if n not in O];lost+=[p['label'] for n,p in O.items() if n not in N]
  for k in('cx','gy','scale'):
   if u[k]!=b[k]:F[k]=u[k]
  J={x['name']:x for x in u['bones']};K={x['name']:x for x in b['bones']}
  for x in F['bones']:
   if x['name'] in J and x['name'] in K:x.update({k:J[x['name']][k] for k in('x','y','label') if J[x['name']][k]!=K[x['name']][k]})
  F['bones']+=[x for x in u['bones'] if x.get('own')];H={x['name'] for x in F['bones']}|{''};root=F['bones'][0]['name'] if F['bones'] else ''
  for x in F['bones']:
   if x.get('own') and x['parent'] not in H:x['parent']=root
  for n,p in N.items():
   if n not in Q or n not in O:continue
   q,o=Q[n],O[n]
   if not near(q['M'],o['M']):x,y=size(q['img'],p['img']) if q['img']==o['img'] else (1,1);m=q['M'];p['M']=[m[0]*x,m[1]*y,m[2],m[3]*x,m[4]*y,m[5]] # the same place when the picture has another number of pixels
   p.update({k:q[k] for k in('tint','show','label') if q.get(k)!=o.get(k)})
   if 'M0' not in p and q['img']!=o['img']:p['img']=q['img']
  def mine(p):p=dict(p);p['bones']=[x for x in p['bones'] if x in H] or [root];return p
  gone=[];known=[n for n in O if n in N];order=[p['name'] for p in u['parts'] if p['name'] in N];away={g['name']:g for g in u.get('gone',[])}
  for n in known:
   if n not in Q:gone.append(dict(N[n],under=away.get(n,{}).get('under','')))
  L=[p for p in F['parts'] if p['name'] not in {g['name'] for g in gone}]
  if order!=[n for n in known if n in Q]: # the user changed the order: their parts take the places in it
   it=iter(order);L=[N[next(it)] if p['name'] in Q else p for p in L]
  for i,p in enumerate(u['parts']):
   if p.get('own'):
    k=next((x['name'] for x in reversed(u['parts'][:i]) if any(y['name']==x['name'] for y in L)),None);L.insert(next((j+1 for j,y in enumerate(L) if y['name']==k),0 if i==0 else len(L)),mine(p))
  F['parts']=L;gone+=[mine(g) for g in u.get('gone',[]) if g.get('own')]
  if gone:F['gone']=gone
 left=[]
 for n,c in P['clips'].items():
  u,b=U['clips'].get(n),B['clips'].get(n)
  if not u or not b or u==b:continue
  if n in skip:left.append(c['label']);continue
  G=P['forms'][c['form']];H={c['form']+x['name'] for x in G['bones']}
  c.update({k:u[k] for k in('dur','interp') if u[k]!=b[k]});c['tracks']={k:v for k,v in u['tracks'].items() if k in H}
 return new,lost,left
def carry(h,P,X,old):
 """brings the user's changes over from the former version of the mod"""
 import tempfile
 B=box(h['id']);f=old/'project.json';U=json.loads(f.read_text(encoding='utf8')) if f.exists() else None;T=Path(tempfile.mkdtemp())
 try:Q,Y,_=(pieces if h['kind']=='pieces' else spine)(h,(old/'original',None),T/'img')
 finally:shutil.rmtree(T,ignore_errors=True)
 def size(q,p):
  try:v,w=(Image.open(d/n).size for d,n in((old/'img',q),(B/'img',p)));return v[0]/w[0],v[1]/w[1]
  except OSError:return 1,1
 a,b=((Z.get('raw') or {}).get('animations',{}) for Z in(Y,X));new,lost,left=merge(P,U or Q,Q,[n for n in a if a[n]!=b.get(n)],size)
 if U:
  for F in P['forms'].values():
   for p in F['parts']+F.get('gone',[]):
    if not (B/'img'/p['img']).exists():shutil.copy2(old/'img'/p['img'],B/'img'/p['img'])
  save(h,P)
 (B/'fresh.json').write_text(json.dumps(new,ensure_ascii=False),encoding='utf8');return dict(kept=bool(U),lost=lost,left=left,folder=old.name)
def fresh(i):
 try:return json.loads((box(i)/'fresh.json').read_text(encoding='utf8'))
 except Exception:return []
def looked(i,n):
 L=fresh(i)
 if n in L:L.remove(n);(box(i)/'fresh.json').write_text(json.dumps(L,ensure_ascii=False),encoding='utf8')
# ---------- for the server ----------
def load(h):
 P,X,old=(pieces if h['kind']=='pieces' else spine)(h);f=box(h['id'])/'project.json';up=None
 if old:
  try:up=carry(h,json.loads(json.dumps(P)),X,old)
  except Exception as e:up=dict(kept=False,lost=[],left=[],folder=old.name,error=str(e));f.unlink(missing_ok=True) # the author's look; the former changes stay in their folder
 names={p['name'] for F in P['forms'].values() for p in F['parts']};cur=json.loads(f.read_text(encoding='utf8')) if f.exists() else P
 try:snd=cues(h,cur['clips'])
 except Exception as e:print('sounds:',e);snd=dict(clips={},exact=False)
 return dict(project=cur,default=P,images=sorted(q.name for q in (box(h['id'])/'img').glob('*.png') if not q.name.startswith('fx_')),extra=dict(X,cues=snd,updated=up,fresh=[n for n in fresh(h['id']) if n in names]))
# ---------- sounds of the hero: read from the mod, never copied or changed ----------
SOUND={'.pcm':'audio/wav','.wav':'audio/wav','.ogg':'audio/ogg','.mp3':'audio/mpeg'}
def sound_files(h):
 """name -> (package, path in it)"""
 o={}
 for f in sorted((MODS/h['id']).glob('*.pck')):
  for p in pck(f):
   q=Path(p)
   if q.suffix in SOUND and re.fullmatch(r'[\w\-]{1,60}',q.stem) and 'sfx' in q.parts:o.setdefault(q.stem,(f,p))
 return o
def cues(h,clips):
 """when which sound plays. The mod says it itself in <Id>/sounds.json: clips: {animation: [{at, files, volume, skip, on}]}; without that file the sounds are matched with the animations by name"""
 S=sound_files(h);num=lambda v,d,a,b:min(b,max(a,float(v))) if isinstance(v,(int,float)) and not isinstance(v,bool) and math.isfinite(v) else d
 for f in sorted((MODS/h['id']).glob('*.pck')):
  ix=pck(f);p=next((p for p in ix if p.count('/')==1 and p.endswith('/sounds.json')),None)
  if not p:continue
  o={}
  for c,L in json.loads(get(f,ix,p).decode('utf-8-sig')).get('clips',{}).items():
   for q in L:
    n=[x for x in q.get('files') or [q.get('sound')] if x in S]
    if n:o.setdefault(c,[]).append(dict(at=num(q.get('at'),0,0,600),name=str(q.get('sound') or n[0]),files=n,volume=num(q.get('volume'),1,0,1),skip=num(q.get('skip'),0,0,60),on=str(q.get('on') or 'move')))
  return dict(clips=o,exact=True)
 o={}
 for c in clips:
  k=re.sub(r'(_b)?(_loop)?(_b)?$','',c);b=c.endswith('_b')
  e=k.split('_')[-1] # attack_heavy -> heavy
  for w in ([k+'b',e+'b'] if b else [])+[k,dict(die='death').get(k,k),e]:
   n=[x for x in S if re.fullmatch(re.escape(w)+r'\d*',x)]
   if n:o[c]=[dict(at=0,name=w,files=sorted(n),volume=1,skip=0,on='game' if 'loop' in c else 'move')];break
 return dict(clips=o,exact=False)
def sound(h,n):
 q=sound_files(h).get(n)
 if not q:return None
 import store;f,p=q;b=get(f,pck(f),p);e=Path(p).suffix;return (store.wav(b) if e=='.pcm' else b),SOUND[e]
def save(h,P):
 assert P.get('version')==1 and P.get('hero')==h['id'] and P['forms'],'Невідомий формат проєкту';B=box(h['id']);f=B/'project.json'
 if f.exists():(B/'backups').mkdir(exist_ok=True);shutil.copy2(f,B/'backups'/time.strftime('%Y-%m-%d_%H-%M-%S.json'))
 for old in sorted((B/'backups').glob('*.json'))[:-40]:old.unlink()
 t=f.with_suffix('.tmp');t.write_text(json.dumps(P,ensure_ascii=False,separators=(',',':')),encoding='utf8');os.replace(t,f)
def install(h,d):
 save(h,d['project']);bake_pieces(h,d['project']) if h['kind']=='pieces' else bake_spine(h,d['skeleton'],d['project'])
