"""Fight interface of a hero whose mod describes it: a file interface.json inside the package names every element, number and limit.
The user's look is kept in EditorData/mods/<id>/interface and goes to the game as interface.hud with pictures beside the mod. The mod itself is not changed."""
import json,re,io,os,time,math,shutil,hashlib,zipfile
from pathlib import Path
import foreign,store
ENGINES=('gauge-1','ring-1','blood-1');ID=re.compile(r'[a-z][a-z0-9]{0,20}');HEX=re.compile(r'[0-9A-Fa-f]{6}');SIDE=1024;KEEP=120
def folder(h):
 D=foreign.MODS/h;assert re.fullmatch(r'[\w\-. ]{1,60}',h) and '..' not in h and D.is_dir(),'Цього мода в грі немає.';return D
def package(h):
 """(package, its index, path of the description) or None"""
 for f in sorted(folder(h).glob('*.pck')):
  try:ix=foreign.pck(f)
  except Exception:continue
  p=next((p for p in ix if p.count('/')==1 and p.endswith('/interface.json') and ix[p][2]<1<<20),None)
  if p:return f,ix,p
seen={}
def describe(h):
 q=package(h)
 if not q:return None
 f,ix,p=q;k=(str(f),f.stat().st_mtime_ns,f.stat().st_size)
 if seen.get(h,(0,))[0]!=k:
  d=json.loads(foreign.get(f,ix,p))
  if d.get('engine') not in ENGINES or d.get('format')!=1:return None
  assert all(ID.fullmatch(x['id']) for x in d['items']+d['anims']) and d['file']=='interface.hud' and d['folder']=='interface','Опис інтерфейсу в моді пошкоджено.'
  seen[h]=(k,d)
 return seen[h][1]
def has(h):
 try:return describe(h) is not None
 except Exception:return False
def need(h):d=describe(h);assert d,'У цього героя немає інтерфейсу, який можна змінити.';return d
def rows(d):
 for g,pre in((d['items'],''),(d['anims'],'a.')):
  for x in g:
   for p in x['props']:yield f'{pre}{x["id"]}.{p["key"]}',p
def pics(d):return {x['id']:x['pic'] for x in d['items'] if x.get('pic')}
# ---------- elements added by the user and author's elements taken out ----------
MINE=re.compile(r'u[1-9][0-9]{0,2}')
def words(s,n):return ''.join(c for c in s if c.isprintable() and ord(c)<0x10000)[:n] if isinstance(s,str) else ''
def added(d,X):
 """(the user's elements that the mod can draw, how many cannot be read)"""
 A=d.get('add');L=X.get('added');L=L if isinstance(L,list) else []
 if not A:return [],len(L)
 K={k['id'] for k in A['kinds']};B={''}|{x['id'] for x in d['items'] if x['kind']=='box'};N=pics(d);o=[];bad=0
 for a in L:
  if not isinstance(a,dict) or not isinstance(a.get('id'),str) or not MINE.fullmatch(a['id']) or a.get('kind') not in K or a.get('on','') not in B or a.get('to','') not in B or any(q['id']==a['id'] for q in o) or len(o)>=A['max']:bad+=1;continue
  q=dict(id=a['id'],kind=a['kind'],name=words(a.get('name'),40).strip() or 'Елемент',on=a.get('on',''))
  if a['kind']=='hose':q['to']=a.get('to','')
  if a['kind']=='pic' and a.get('like') in N:q['like']=a['like']
  if a['kind']=='text':q['text']=words(a.get('text'),A['text'])
  o.append(q)
 return o,bad
def removed(d,X):
 L=X.get('removed');L=L if isinstance(L,list) else [];N={x['id'] for x in d['items']} if d.get('add') else set();o=[i for i in dict.fromkeys(x for x in L if isinstance(x,str)) if i in N];return o,len(L)-len(o)
def clean(d,X):
 """only known names, numbers inside the limits, nothing equal to the default. Returns (document, how much was dropped)"""
 assert isinstance(X,dict) and X.get('format')==1,'Невідомий формат файлу інтерфейсу.';assert X.get('hero') in(None,d['hero']),'Цей інтерфейс для іншого героя.'
 R=dict(rows(d));A,bad=added(d,X);G,n=removed(d,X);bad+=n;o={};V=X.get('values') if isinstance(X.get('values'),dict) else {}
 for a in A:R.update({f'{a["id"]}.{p["key"]}':p for k in d['add']['kinds'] if k['id']==a['kind'] for p in k['props']})
 for k,v in V.items():
  p=R.get(k)
  if p and 'color' in p and isinstance(v,str) and HEX.fullmatch(v):
   if v.upper()!=p['color']:o[k]=v.upper()
  elif p and 'color' not in p and isinstance(v,(int,float)) and not isinstance(v,bool) and math.isfinite(v):
   v=round(min(p['max'],max(p['min'],v)),4)
   if v!=p['def']:o[k]=int(v) if v==int(v) else v
  else:bad+=1
 P=X.get('pics') if isinstance(X.get('pics'),dict) else {};N=set(pics(d))|{a['id'] for a in A if a['kind']=='pic'};q={}
 for k,v in P.items():
  if k in N and isinstance(v,str) and re.fullmatch(r'[0-9a-f]{20}',v):q[k]=v
  else:bad+=1
 return dict(format=1,hero=d['hero'],values=o,pics=q,added=A,removed=G),bad
# ---------- the user's look, kept by the studio ----------
def box(h):return foreign.box(h)/'interface'
def own(h,x):assert re.fullmatch(r'[0-9a-f]{20}',x),'Немає малюнка.';return box(h)/'img'/f'{x}.png'
def write(h,name,X):
 B=box(h);f=B/name;B.mkdir(parents=True,exist_ok=True)
 try:
  if store.read(f)==X:return
 except ValueError:pass # a broken file is copied like any other
 if f.exists():
  b=B/'backups';b.mkdir(exist_ok=True);t=time.strftime('%Y-%m-%d_%H-%M-%S');n=1
  while (b/f'{t}-{n:03}_{name}').exists():n+=1
  shutil.copy2(f,b/f'{t}-{n:03}_{name}')
  for old in sorted(b.glob('*_'+name))[:-KEEP]:old.unlink()
 store.write(f,X)
def current(h,d):
 f=box(h)/'current.json'
 try:X=clean(d,store.read(f) or dict(format=1))[0]
 except Exception:
  shutil.copy2(f,f.with_name(time.strftime('broken-%Y-%m-%d_%H-%M-%S.json')));X=clean(d,dict(format=1))[0]
 X['pics']={k:v for k,v in X['pics'].items() if own(h,v).exists()};return X
def fresh(h,d):
 """(elements the mod has got since the user looked last, names of those it has lost)"""
 f=box(h)/'seen.json';now={**{x['id']:x['name'] for x in d['items']},**{'a.'+x['id']:x['name'] for x in d['anims']}}
 try:S=store.read(f);old=dict(S['known']);new=[i for i in S['fresh'] if i in now]
 except Exception: # the first versions kept no list; a look saved by them was made when there were no supports yet
  old={k:v for k,v in now.items() if not((box(h)/'current.json').exists() and any(x['id']==k and x['kind']=='stay' for x in d['items']))};new=[]
 lost=[v for k,v in old.items() if k not in now];new+=[i for i in now if i not in old and i not in new]
 if lost and (box(h)/'current.json').exists():shutil.copy2(box(h)/'current.json',box(h)/time.strftime('before-%Y-%m-%d_%H-%M-%S.json'))
 S=dict(known=now,fresh=new)
 if not f.exists() or store.read(f)!=S:box(h).mkdir(parents=True,exist_ok=True);store.write(f,S)
 return new,lost
def looked(h,i):
 f=box(h)/'seen.json';S=store.read(f)
 if S and i in S['fresh']:S['fresh'].remove(i);store.write(f,S)
def save(h,X):d=need(h);X,_=clean(d,X);write(h,'current.json',X);return X
def variants(h,d):
 try:return {n:clean(d,v)[0] for n,v in (store.read(box(h)/'variants.json') or {}).items()}
 except Exception:return {}
def variant(h,name,X=None):
 d=need(h);name=re.sub(r'\s+',' ',name).strip();assert 0<len(name)<=60,'Дай назву до 60 знаків.';V=variants(h,d)
 if X is None:V.pop(name,None)
 else:assert name in V or len(V)<60,'Забагато варіантів. Видали якийсь.';V[name]=clean(d,X)[0]
 write(h,'variants.json',V);return V
def picture(h,b):
 """keeps the user's picture; the mod takes pictures up to 2048 px"""
 im=store.load(b);assert im.getchannel('A').getbbox(),'Малюнок порожній.';opaque=im.getchannel('A').getextrema()[0]==255
 if max(im.size)>SIDE:im.thumbnail((SIDE,SIDE),store.Image.LANCZOS)
 b=store.png(im);x=hashlib.sha256(b).hexdigest()[:20];f=own(h,x);f.parent.mkdir(parents=True,exist_ok=True)
 if not f.exists():f.write_bytes(b)
 return dict(id=x,w=im.width,h=im.height,opaque=opaque)
def author(h,item):
 d=need(h);f,ix,_=package(h);n=pics(d).get(item);assert n and re.fullmatch(r'\w+',n),'Немає малюнка.';return store.png(foreign.ctex(foreign.get(f,ix,f'{d["tex"]}{n}.ctex')))
# ---------- the game ----------
def files(h,X):return json.dumps(dict(format=1,hero=X['hero'],values=X['values'],pics=sorted(X['pics']),**{k:X[k] for k in('added','removed') if X.get(k)}),ensure_ascii=False,indent=1).encode(),{k:own(h,v).read_bytes() for k,v in X['pics'].items()}
def installed(h):
 D=folder(h);f=D/'interface.hud'
 return (f.read_bytes(),{q.stem:q.read_bytes() for q in (D/'interface').glob('*.png')} if (D/'interface').is_dir() else {}) if f.exists() else None
def status(h,X):
 """what the game shows now: author, same (as in the studio), other"""
 g=installed(h)
 if not g:return 'author'
 a=files(h,X);return 'same' if g[0]==a[0] and all(g[1].get(k)==v for k,v in a[1].items()) else 'other'
def put_away(h):
 """copies what lies beside the mod now, then takes it out"""
 D=folder(h);F=[f for f in[D/'interface.hud',*(D/'interface').glob('*.png')] if f.is_file()]
 if not F:return
 B=box(h)/'from-game'/time.strftime('%Y-%m-%d_%H-%M-%S');n=1
 while B.exists():n+=1;B=B.with_name(B.name.split('~')[0]+f'~{n}')
 for f in F:t=B/f.relative_to(D);t.parent.mkdir(parents=True,exist_ok=True);shutil.copy2(f,t);assert t.read_bytes()==f.read_bytes()
 for f in F:f.unlink()
 if (D/'interface').is_dir() and not any((D/'interface').iterdir()):(D/'interface').rmdir()
def apply(h,X):
 d=need(h);X=save(h,X);a=files(h,X);D=folder(h)
 if status(h,X)=='same':return X
 put_away(h)
 if not any(X[k] for k in('values','pics','added','removed')):return X
 if a[1]:(D/'interface').mkdir(exist_ok=True)
 for k,v in a[1].items():(D/'interface'/f'{k}.png').write_bytes(v)
 t=D/'interface.new';t.write_bytes(a[0]);os.replace(t,D/'interface.hud');return X # last: until then the mod shows the author's look
def export(h,X):
 X,_=clean(need(h),X);a=files(h,X);b=io.BytesIO()
 with zipfile.ZipFile(b,'w',zipfile.ZIP_DEFLATED) as z:
  z.writestr('interface.hud',a[0])
  for k,v in a[1].items():z.writestr(f'interface/{k}.png',v)
 return b.getvalue()
def unpack(h,b):
 """a look saved by somebody else: every name and picture is checked"""
 d=need(h);P={}
 if b[:2]==b'PK':
  try:z=zipfile.ZipFile(io.BytesIO(b));N=[n for n in z.infolist() if not n.is_dir()]
  except Exception:raise AssertionError('Архів пошкоджено.')
  assert len(N)<80 and sum(n.file_size for n in N)<100<<20,'Архів завеликий.';t=next((n for n in N if n.filename=='interface.hud'),None);assert t and t.file_size<1<<18,'У архіві немає файлу interface.hud.';text=z.read(t)
  try:mine={a['id'] for a in added(d,json.loads(text))[0]}
  except Exception:mine=set()
  for n in N:
   m=re.fullmatch(r'interface/([a-z0-9]+)\.png',n.filename)
   if m and (m[1] in pics(d) or m[1] in mine):P[m[1]]=picture(h,z.read(n))['id']
 else:text=b
 try:X=json.loads(text)
 except Exception:raise AssertionError('Це не файл інтерфейсу.')
 assert isinstance(X,dict),'Це не файл інтерфейсу.';want=X.get('pics') if isinstance(X.get('pics'),list) else [];X['pics']={k:P[k] for k in want if isinstance(k,str) and k in P};X,bad=clean(d,X);return dict(doc=X,dropped=bad+len(want)-len(X['pics']))
def data(h):d=need(h);new,lost=fresh(h,d);X=current(h,d);return dict(desc=d,doc=X,fresh=new,lost=lost,variants=variants(h,d),status=status(h,X))
