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
def replace(src,dst,path,data):
 """copy of the package where one file has new contents (added at the end, its record points there)"""
 ix=pck(src);at,_,_,base=ix[path];tmp=Path(str(dst)+'.new');shutil.copyfile(src,tmp)
 with open(tmp,'r+b') as h:
  h.seek(0,2);h.write(bytes(-h.tell()%16));pos=h.tell();h.write(data);h.seek(at);h.write(struct.pack('<QQ',pos-base,len(data))+hashlib.md5(data).digest())
 assert get(tmp,pck(tmp),path)==data;os.replace(tmp,dst)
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
 """copies the author's files once; a new version of the mod starts afresh. Returns (folder, True when the mod was updated)"""
 B=box(h['id']);S=B/'state.json';now=digest(h);st=json.loads(S.read_text(encoding='utf8')) if S.exists() else None;D=MODS/h['id']
 if st and now in(st['original'],st.get('installed')):return B/'original',False
 if st: # updated by the author or the launcher
  old=B/time.strftime('before-%Y-%m-%d_%H-%M-%S');old.mkdir(parents=True)
  for n in('original','project.json','img'):
   if (B/n).exists():shutil.move(str(B/n),str(old/n))
 for f in watched(h):t=B/'original'/f.relative_to(D);t.parent.mkdir(parents=True,exist_ok=True);shutil.copy2(f,t)
 S.write_text(json.dumps(dict(original=now)),encoding='utf8');return B/'original',bool(st)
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
def pieces(h):
 O,new=original(h);R=O/'rig';I=box(h['id'])/'img';I.mkdir(exist_ok=True);wolf=h['id']=='WolfOpera';parts=[]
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
 O,_=original(h);base,_,_=pieces(h);D=MODS/h['id']/'rig';I=box(h['id'])/'img';rows=[];files={}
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
  g=P['forms'][f];p=g['parts'][0];b=base['forms'][f];M=S(p['M'],g,b);M0=B[p['name']]['M']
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
def load_spine(h):
 O,new=original(h);D=MODS/h['id'];f,p,_=spine_files(D);f=O/f.relative_to(D)
 if p:
  ix=pck(f);J=json.loads(get(f,ix,p));A=[q for q in ix if q.endswith('.spatlas')];stem=p.rsplit('.',1)[0];a=next((q for q in A if q.rsplit('.',1)[0]==stem),A[0] if A else None);assert a,'немає атласу Spine';a=json.loads(get(f,ix,a))['atlas_data']
  def page(n):
   n=n.rsplit('/',1)[-1];i=next((q for q in ix if q.endswith('/'+n+'.import')),None);assert i,f'немає текстури {n}'
   t=re.search(r'path(?:\.\w+)?="res://([^"]+)"',get(f,ix,i).decode())[1];return ctex(get(f,ix,t))
 else:
  J=json.loads(f.read_text(encoding='utf-8-sig'));a=next(f.parent.glob('*.atlas')).read_text(encoding='utf8');page=lambda n:Image.open(f.parent/n).convert('RGBA')
 return J,a,page,new
def spine(h):
 J,at,page,new=load_spine(h);I=box(h['id'])/'img';I.mkdir(exist_ok=True);warn=set();R={}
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
def bake_spine(h,J):
 restore(h);D=MODS/h['id'];f,p,_=spine_files(D);b=json.dumps(J,ensure_ascii=False,separators=(',',':')).encode()
 replace(box(h['id'])/'original'/f.relative_to(D),f,p,b) if p else f.write_bytes(b);note(h)
# ---------- for the server ----------
def load(h):
 P,X,new=(pieces if h['kind']=='pieces' else spine)(h);f=box(h['id'])/'project.json';cur=json.loads(f.read_text(encoding='utf8')) if f.exists() else P
 return dict(project=cur,default=P,images=sorted(q.name for q in (box(h['id'])/'img').glob('*.png') if not q.name.startswith('fx_')),extra=dict(X,updated=new))
def save(h,P):
 assert P.get('version')==1 and P.get('hero')==h['id'] and P['forms'],'Невідомий формат проєкту';B=box(h['id']);f=B/'project.json'
 if f.exists():(B/'backups').mkdir(exist_ok=True);shutil.copy2(f,B/'backups'/time.strftime('%Y-%m-%d_%H-%M-%S.json'))
 for old in sorted((B/'backups').glob('*.json'))[:-40]:old.unlink()
 t=f.with_suffix('.tmp');t.write_text(json.dumps(P,ensure_ascii=False,separators=(',',':')),encoding='utf8');os.replace(t,f)
def install(h,d):
 save(h,d['project']);bake_pieces(h,d['project']) if h['kind']=='pieces' else bake_spine(h,d['skeleton'])
