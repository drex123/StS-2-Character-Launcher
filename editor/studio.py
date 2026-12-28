"""Студія героїв: local editor of Slay the Spire 2 heroes. A program with its own window; its pages are served to this computer only."""
import json,sys,os,re,io,time,shutil,subprocess,threading,traceback,zipfile,http.client
from http.server import ThreadingHTTPServer,BaseHTTPRequestHandler
from pathlib import Path
from urllib.parse import urlsplit,parse_qs,unquote
import store,mod,rig,art,text,foreign,update,quiet,hud
from store import HOME,GAMEDATA
VERSION='1.4.0';PORT=int(os.environ.get('HEROSTUDIO_PORT',8770));WEB=store.SRC/'web';LOCK=threading.RLock();EXPORT='HeroKitExport'
ORIGINALS=('IRONCLAD','SILENT','DEFECT','REGENT','NECROBINDER')
def point():
 g=store.game();foreign.MODS=(g/'mods') if g else HOME/'no-game';foreign.STORE=HOME/'mods'
def others():
 """heroes of installed mods that were not made here"""
 point();o=[]
 for h in foreign.heroes():
  if h['id']==foreign.OWN and not (foreign.MODS/h['id']).exists():continue
  f=foreign.MODS/h['id']/f'{h["id"]}.dll'
  if h['id'] in(EXPORT,store.EDITS) or f.exists() and mod.is_kit(f):continue
  h['hud']=hud.has(h['id']);o.append(h)
 return o
# ---------- data of the game: read once by the game itself, kept only here ----------
job=dict(state='idle',error='')
def export():
 """The engine works out of sight, so the studio stays usable and even a running game does not matter."""
 def work():
  try:
   T=HOME/'game-new'
   try:
    g=store.need_game();O=mod.build(EXPORT,True);D=g/'mods'/EXPORT;assert not D.exists() or mod.is_kit(D/f'{EXPORT}.dll') or not list(D.iterdir()),f'У грі є чужий мод «{EXPORT}». Студія його не чіпає.'
    D.mkdir(parents=True,exist_ok=True)
    for e in('dll','pck','json'):shutil.copy2(O/f'{EXPORT}.{e}',D/f'{EXPORT}.{e}')
    if T.exists():shutil.rmtree(T)
    T.mkdir(parents=True);ended=quiet.run(g,['herokit-export',T],[EXPORT])
   finally:
    for _ in range(20):
     if sweep():break
     time.sleep(.3)
    store.free.set()
   assert ended,'Гра не віддала даних за п’ять хвилин. Спробуй ще раз.'
   assert (T/'game.json').exists(),'Гра не віддала даних. Перевір, чи всі моди підходять до твоєї версії гри. Подробиці в EditorData\\game-read.log.'
   json.loads((T/'game.json').read_text(encoding='utf-8-sig'))
   with LOCK:
    if GAMEDATA.exists():shutil.rmtree(GAMEDATA)
    shutil.move(str(T),str(GAMEDATA))
   job.update(state='done')
  except Exception as e:traceback.print_exc();job.update(state='error',error=str(e) if isinstance(e,AssertionError) and str(e) else 'Не вдалося прочитати дані гри.')
 with LOCK:
  assert job['state']!='run','Дані гри вже читаються.';store.need_game();job.update(state='run',error='');store.free.clear()
 threading.Thread(target=work,daemon=True).start()
def sweep():
 """takes the reading helper out of the game; True when it is not there"""
 g=store.game();D=g/'mods'/EXPORT if g else None
 if not D or not D.exists():return True
 if not mod.is_kit(D/f'{EXPORT}.dll') and list(D.iterdir()):return True
 try:
  for e in('dll','pck','json'):(D/f'{EXPORT}.{e}').unlink(missing_ok=True)
  if not list(D.iterdir()):D.rmdir()
  return True
 except OSError:return False
def installed(i):
 g=store.game();f=g/'mods'/i/f'{i}.json' if g else None
 try:return json.loads(f.read_text(encoding='utf8')).get('version') if f and f.exists() else None
 except Exception:return None
def state():
 g=store.game();G=GAMEDATA/'game.json';return dict(version=VERSION,exe=bool(update.EXE),autoupdate=update.auto(),game=str(g) if g else '',data=int(G.stat().st_mtime) if G.exists() else 0,job=dict(job),author=store.settings().get('author',''),projects=[dict(p,installed=installed(p['id'])) for p in store.projects()],others=others(),home=str(HOME),special=bool(old_editor()))
# ---------- Severyn on the author's computer: his own editor does the work, this one shows it ----------
helper=dict(p=None,port=0)
def old_editor():
 p=store.settings().get('severyn');return Path(p) if p and (Path(p)/'server.py').exists() else None
def proxy(h,method,path,body=None):
 D=old_editor()
 with LOCK:
  if not helper['p'] or helper['p'].poll() is not None:
   import socket
   with socket.socket() as s:s.bind(('127.0.0.1',0));port=s.getsockname()[1]
   py=shutil.which('python') or sys.executable;helper.update(port=port,p=subprocess.Popen([py,'-X','utf8','server.py','--quiet'],cwd=D,env=dict(os.environ,UPYR_PORT=str(port)),creationflags=store.NOWIN))
   for _ in range(60):
    try:
     with socket.create_connection(('127.0.0.1',port),.3):break
    except OSError:time.sleep(.15)
 c=http.client.HTTPConnection('127.0.0.1',helper['port'],timeout=180);c.request(method,path,body,{'X-Upyr':'1','Host':f'127.0.0.1:{helper["port"]}'});r=c.getresponse();h.out(r.status,r.read(),r.getheader('Content-Type') or 'application/octet-stream')
SCENES=dict(shop=[.77,564,766],camp1=[.4484,604.64,813.66],camp2=[.4484,604.64,813.66],camp3=[.4484,604.64,813.66],fight=[.48,480,740])
class H(BaseHTTPRequestHandler):
 protocol_version='HTTP/1.1'
 def log_message(self,*a):pass
 def out(self,code,data,kind='application/json; charset=utf-8',name=None):
  if not isinstance(data,bytes):data=json.dumps(data,ensure_ascii=False).encode()
  self.send_response(code);self.send_header('Content-Type',kind);self.send_header('Content-Length',str(len(data)));self.send_header('Cache-Control','no-store');self.send_header('X-Content-Type-Options','nosniff')
  if name:self.send_header('Content-Disposition','attachment; filename="%s"'%name)
  self.end_headers();self.wfile.write(data)
 def file(self,f,kind):
  if not Path(f).exists():return self.out(404,dict(error='Немає файлу.'))
  self.out(200,Path(f).read_bytes(),kind)
 def local(self):return self.headers.get('Host') in(f'127.0.0.1:{PORT}',f'localhost:{PORT}')
 def go(self,f):
  if not self.local():return self.out(403,dict(error='Лише з цього комп’ютера.'))
  u=urlsplit(self.path);self.q={k:v[0] for k,v in parse_qs(u.query).items()};self.p=unquote(u.path)
  try:f()
  except (ConnectionError,TimeoutError):pass
  except AssertionError as e:self.out(400,dict(error=str(e) or 'Не вдалося.'))
  except Exception as e:traceback.print_exc();self.out(400,dict(error=f'Не вдалося: {e}'))
 def do_GET(self):self.go(self.get)
 def do_POST(self):
  n=int(self.headers.get('Content-Length') or 0)
  if self.headers.get('X-Studio')!='1' or n>90<<20:self.close_connection=True;return self.out(403,dict(error='Запит відхилено.'))
  self.body=self.rfile.read(n);self.go(self.post)
 def get(self):
  p,q=self.p,self.q;KIND=dict(html='text/html; charset=utf-8',js='text/javascript; charset=utf-8',css='text/css; charset=utf-8',png='image/png',jpg='image/jpeg',svg='image/svg+xml')
  if p=='/':p='/index.html'
  if re.fullmatch(r'/[\w\-]+\.(html|js|css|svg|png)',p) and (WEB/p[1:]).exists():return self.file(WEB/p[1:],KIND[p.rsplit('.',1)[1]])
  if p=='/api/state':return self.out(200,state())
  if p=='/api/game':return self.file(GAMEDATA/'game.json','application/json; charset=utf-8') if (GAMEDATA/'game.json').exists() else self.out(200,dict(cards=[],relics=[],potions=[],powers=[],heroes=[],orbs=[]))
  m=re.fullmatch(r'/game/((?:cards|items)/[A-Za-z0-9_]+\.(png|jpg))',p)
  if m:return self.file(GAMEDATA/m[1],KIND[m[2]])
  if p=='/api/project':
   P=store.edits() if q['id']==store.EDITS else store.project(q['id']);return self.out(200,dict(project=P,problems=self.bad(P),sounds=store.sounds(P['id']),art=self.arts(P['id']),installed=installed(P['id']),clips=[[n,c['label']] for n,c in (store.read(store.box(P['id'])/'rig.json') or {}).get('clips',{}).items() if not n.endswith(('_loop','_b'))]))
  m=re.fullmatch(r'/art/(\w+)/(\w+)/(\w+)',p)
  if m:
   i=store.safe(m[1]);im=store.picture(i,m[2],m[3]);z=int(q.get('z',0))
   if z:im=im.copy();im.thumbnail((z,z))
   return self.out(200,store.png(im),'image/png')
  m=re.fullmatch(r'/figure/(\w+)',p)
  if m:
   im=store.figure(m[1]);assert im,'Фігури ще немає.';return self.out(200,store.png(im),'image/png')
  m=re.fullmatch(r'/sound/(\w+)/(\w+)',p)
  if m:f=store.sound_file(m[1],m[2]);assert f.exists(),'Немає звуку.';return self.out(200,store.wav(f.read_bytes()),'audio/wav')
  if p.startswith('/rig/'):return self.rig_get(p[4:])
  if p.startswith('/hud/'):return self.hud_get(p[4:])
  self.out(404,dict(error='Немає такої сторінки.'))
 def bad(self,P):return [dict(stop=a,text=b) for a,b in mod.problems(P,store.read(GAMEDATA/'game.json'))]
 def arts(self,i):return [f'{f.parent.name}/{f.stem}' for f in (store.box(i)/'art').rglob('*.png')]
 def keep(self,data,name):
  """a file for the user: asks where to put it; without a window the page gets the bytes"""
  if not shell['w']:return self.out(200,data,'application/zip',name)
  import webview
  f=shell['w'].create_file_dialog(webview.FileDialog.SAVE,save_filename=name,file_types=('ZIP (*.zip)',))
  f=f[0] if isinstance(f,(list,tuple)) and f else f
  if f:Path(f).write_bytes(data)
  self.out(200,dict(saved=str(f or '')))
 def js(self):return json.loads(self.body or b'{}')
 def post(self):
  p,q=self.p,self.q
  if p.startswith('/rig/'):return self.rig_post(p[4:])
  if p.startswith('/hud/'):return self.hud_post(p[4:])
  with LOCK:
   if p=='/api/create':
    d=self.js()
    if d.get('author'):store.configure(author=d['author'])
    P=store.create(d['id'],d['name'],d['colors'],d.get('base','IRONCLAD'),d.get('author',''),d.get('gender','Neutral'));return self.out(200,dict(id=P['id']))
   if p=='/api/save':P=self.js();assert store.box(P['id']).exists(),'Проєкту вже немає.';store.save(P);return self.out(200,dict(problems=self.bad(P)))
   if p=='/api/describe':
    d=self.js();P=d['project'];K=d['kind'];X=d['item'];G=store.read(GAMEDATA/'game.json');return self.out(200,dict(text=text.T(P,G).many(X.get('play'),'\n') if K=='edit' else text.describe(P,K,X,G)))
   if p=='/api/describeall':
    P=self.js();G=store.read(GAMEDATA/'game.json');return self.out(200,{k:{x['id']:text.describe(P,k,x,G) for x in P[k] if x.get('auto')} for k in store.KINDS})
   if p=='/api/art':store.put_art(q['id'],q['kind'],q['name'],self.body);return self.out(200,{})
   if p=='/api/artdel':
    f=store.art_file(q['id'],q['kind'],q['name'])
    if f.exists():T=store.TRASH/'art';T.mkdir(parents=True,exist_ok=True);shutil.move(str(f),str(T/time.strftime(f'%Y-%m-%d_%H-%M-%S_{f.name}')))
    return self.out(200,{})
   if p=='/api/figure':store.set_figure(q['id'],q['how'],self.body);return self.out(200,{})
   if p=='/api/second':
    d=store.box(q['id']);R=store.read(d/'rig.json');assert R,'Спершу додай фігуру героя.';rig.second(R,store.load(self.body),d/'img');store.save_rig(q['id'],R);store.write(d/'rig-first.json',R);return self.out(200,{})
   if p=='/api/sound':
    f=store.sound_file(q['id'],q['name']);assert 200<len(self.body)<44100*2*20 and len(self.body)%2==0,'Звук має тривати не довше ніж 20 секунд.';f.parent.mkdir(exist_ok=True);f.write_bytes(self.body);return self.out(200,store.sounds(q['id']))
   if p=='/api/sounddel':store.sound_file(q['id'],q['name']).unlink(missing_ok=True);return self.out(200,store.sounds(q['id']))
   if p=='/api/export':export();return self.out(200,{})
   if p=='/api/install':D=mod.install(store.safe(q['id']));return self.out(200,dict(folder=str(D)))
   if p=='/api/uninstall':mod.uninstall(q['id']);return self.out(200,{})
   if p=='/api/delete':store.remove(q['id']);return self.out(200,{})
   if p=='/api/pack':
    O=mod.build(store.safe(q['id']));b=io.BytesIO()
    with zipfile.ZipFile(b,'w',zipfile.ZIP_DEFLATED) as z:
     for f in O.iterdir():z.write(f,f'{q["id"]}/{f.name}')
    P=store.project(q['id']);return self.keep(b.getvalue(),f'{q["id"]}-{P["version"]}.zip')
   if p=='/api/backup':
    b=io.BytesIO();d=store.box(q['id']);assert d.exists(),'Такого проєкту немає.'
    with zipfile.ZipFile(b,'w',zipfile.ZIP_DEFLATED) as z:
     for f in d.rglob('*'):
      if f.is_file() and 'backups' not in f.relative_to(d).parts:z.write(f,f'{q["id"]}/{f.relative_to(d).as_posix()}')
    return self.keep(b.getvalue(),f'{q["id"]}-project.zip')
   if p=='/api/import':return self.out(200,dict(id=self.unpack()))
   if p=='/api/show':
    if shell['w']:shell['w'].restore();shell['w'].show()
    return self.out(200,dict(studio=VERSION))
   if p=='/api/unsaved':shell['unsaved']=bool(self.js().get('unsaved'));return self.out(200,{})
   if p=='/api/update':
    d=self.js()
    if d.get('install') or d.get('check'):threading.Thread(target=update.check,args=(VERSION,True if d.get('install') else None),daemon=True).start();time.sleep(.2)
    return self.out(200,update.now)
   if p=='/api/restart':
    assert update.now['state']=='ready','Оновлення ще не готове.';assert job['state']!='run','Студія зараз читає гру. Спробуй, коли закінчить.'
    self.out(200,{});update.restart();shell['unsaved']=False;threading.Timer(.2,shell['w'].destroy).start();return
   if p=='/api/settings':
    d=self.js()
    if 'game' in d:
     g=d['game'].strip().strip('"');assert store.good(g),'У цій папці немає SlayTheSpire2.exe.';store.configure(game=g)
    if 'severyn' in d:store.configure(severyn=d['severyn'].strip().strip('"'))
    if 'autoupdate' in d:store.configure(autoupdate=bool(d['autoupdate']))
    if 'author' in d:store.configure(author=d['author'].strip())
    return self.out(200,state())
  self.out(404,dict(error='Немає такої дії.'))
 def unpack(self):
  """a project saved by somebody else: only known kinds of files, checked before use"""
  try:z=zipfile.ZipFile(io.BytesIO(self.body))
  except Exception:raise AssertionError('Це не архів проєкту.')
  N=[n for n in z.infolist() if not n.is_dir()];assert N and sum(n.file_size for n in N)<400<<20,'Архів порожній або завеликий.';i=store.safe(N[0].filename.split('/')[0]);assert not store.box(i).exists(),'Проєкт із таким кодом уже є.'
  for n in N:assert re.fullmatch(re.escape(i)+r'/(project\.json|rig(-first)?\.json|img/[\w\-.]+\.png|art/\w+/\w+\.png|sfx/[a-z0-9_]+\.pcm)',n.filename),f'Зайвий файл в архіві: {n.filename}'
  D=store.box(i)
  try:
   for n in N:f=store.PROJ/n.filename;f.parent.mkdir(parents=True,exist_ok=True);f.write_bytes(z.read(n))
   P=store.check(store.project(i));assert P['id']==i,'Код проєкту не збігається з архівом.';R=store.read(D/'rig.json')
   if R:rig.check(R,D/'img');store.check_fx(R)
   for f in D.rglob('*.png'):store.load(f.read_bytes())
  except Exception:shutil.rmtree(D,ignore_errors=True);raise
  return i
 # ---------- figure editor: one page for own heroes (p:Id), heroes of other mods and Severyn ----------
 def rig_get(self,p):
  h=self.q.get('hero','')
  m=re.fullmatch(r'/fxart/([\w\-]+)',p)
  if m and not(h==foreign.OWN and old_editor()):
   if m[1].startswith('own_') and h.startswith('p:'):return self.file(store.box(h[2:])/'img'/f'{m[1][4:]}.png','image/png')
   return self.file(store.SRC/'assets/fx'/f'{m[1]}.png','image/png')
  m=re.fullmatch(r'/plate/([\w\-]+)',p)
  if m:
   D=old_editor();return self.file((D.parent if D else HOME)/'plates'/f'{m[1]}.png','image/png')
  if h==foreign.OWN and old_editor():
   if p=='/data':
    return proxy(self,'GET','/data?hero='+h)
   return proxy(self,'GET',p+'?hero='+h)
  if h.startswith('p:'):
   i=h[2:];d=store.box(i);P=store.project(i)
   if p=='/data':
    R=store.read(d/'rig.json');assert R,'У героя ще немає фігури.';D=old_editor();pl=(D.parent if D else HOME)/'plates';S={k:v for k,v in SCENES.items() if (pl/f'{k}.png').exists()};k=P['hero']
    for n in S:
     if n=='fight':S[n]=[k.get('scale',.48),480,740]
     elif n=='shop':S[n]=[.77*k['shop']['k']/.77,564+k['shop']['x'],766+k['shop']['y']]
     else:S[n]=[.4484*k['camp']['k']/1.18,604.64+(k['camp']['x']+122)*.95,813.66+(k['camp']['y']-257)*.95]
    return self.out(200,dict(hero=dict(id=h,name=P['name'],kind='kit'),heroes=[],project=R,default=store.read(d/'rig-first.json',R),images=sorted(f.name for f in (d/'img').glob('*.png')),extra=dict(scenes={f:S for f in R['forms']},fire=dict(images=[],colors={}),sounds=[s['name'] for s in store.sounds(i)])))
   m=re.fullmatch(r'/img/([\w\-.]+\.png)',p)
   if m:return self.file(d/'img'/m[1],'image/png')
   m=re.fullmatch(r'/sfx/([\w]+)',p)
   if m:f=store.sound_file(i,m[1]);return self.out(200,store.wav(f.read_bytes()),'audio/wav') if f.exists() else self.out(404,{})
  else:
   point()
   if p=='/data':
    with LOCK:H_=foreign.hero(h);return self.out(200,dict(foreign.load(H_),hero=H_,heroes=[]))
   m=re.fullmatch(r'/img/([^/]+)/([\w\-. ]+\.png)',p)
   if m:return self.file(foreign.box(m[1])/'img'/m[2],'image/png')
   m=re.fullmatch(r'/sfx/([\w\-]+)',p)
   if m:q=foreign.sound(foreign.hero(h),m[1]);return self.out(200,*q) if q else self.out(404,{})
  self.out(404,dict(error='Немає файлу.'))
 def rig_post(self,p):
  h=self.q.get('hero','')
  if h==foreign.OWN and old_editor():return proxy(self,'POST',p+'?hero='+h,self.body)
  with LOCK:
   if p=='/image':
    q=store.load(self.body);opaque=q.getchannel('A').getextrema()[0]==255;b=q.getchannel('A').getbbox();assert b,'Малюнок порожній.';keep=self.q.get('sheet');q=q if keep else q.crop(b)
    if max(q.size)>(4096 if keep else 1600):q.thumbnail(((4096,4096) if keep else (1600,1600)),art.Image.LANCZOS)
    D=store.box(h[2:])/'img' if h.startswith('p:') else foreign.box(h)/'img';n=1
    while (D/f'own{n}.png').exists():n+=1
    q.save(D/f'own{n}.png');return self.out(200,dict(name=f'own{n}.png',opaque=opaque))
   if h.startswith('p:'):
    i=h[2:]
    if p=='/save':store.save_rig(i,self.js());return self.out(200,{})
    if p=='/install':store.save_rig(i,self.js());mod.install(i);return self.out(200,{})
   else:
    if p=='/seen':foreign.looked(h,self.q.get('name',''));return self.out(200,{})
    point();H_=foreign.hero(h)
    if p=='/save':foreign.save(H_,self.js());return self.out(200,{})
    store.closed()
    if p=='/install':foreign.install(H_,self.js());foreign.note(H_);return self.out(200,{})
    if p=='/restore':foreign.restore(H_);return self.out(200,{})
  self.out(404,dict(error='Немає такої дії.'))
 # ---------- fight interface ----------
 def hud_get(self,p):
  point();h=self.q.get('hero','')
  if p=='/data':
   with LOCK:return self.out(200,hud.data(h))
  m=re.fullmatch(r'/(pic|own)/([a-z0-9]+)',p)
  if m:return self.out(200,hud.author(h,m[2]),'image/png') if m[1]=='pic' else self.file(hud.own(h,m[2]),'image/png')
  self.out(404,dict(error='Немає файлу.'))
 def hud_post(self,p):
  with LOCK:
   point();h=self.q.get('hero','')
   if p=='/pic':return self.out(200,hud.picture(h,self.body))
   if p=='/import':return self.out(200,hud.unpack(h,self.body))
   if p=='/seen':hud.looked(h,self.q.get('id',''));return self.out(200,{})
   X=self.js()
   if p=='/save':X=hud.save(h,X);return self.out(200,dict(status=hud.status(h,X)))
   if p=='/variant':return self.out(200,hud.variant(h,self.q['name'],X))
   if p=='/variantdel':return self.out(200,hud.variant(h,self.q['name']))
   if p=='/apply':X=hud.apply(h,X);return self.out(200,dict(status=hud.status(h,X)))
   if p=='/restore':hud.put_away(h);X=hud.save(h,X);return self.out(200,dict(status=hud.status(h,X)))
   if p=='/export':b=hud.export(h,X)
   else:return self.out(404,dict(error='Немає такої дії.'))
  self.keep(b,f'{h}-interface.zip')
shell=dict(w=None,unsaved=False)
class Server(ThreadingHTTPServer):allow_reuse_address=False;daemon_threads=True
def message(t,ask=False):
 import ctypes;return ctypes.windll.user32.MessageBoxW(None,t,'Студія героїв',0x40000|(0x34 if ask else 0x30))==6
def serve():
 """-> server; None when a studio is already open (its window comes to the front)"""
 global PORT
 try:return Server(('127.0.0.1',PORT),H)
 except OSError:pass
 try:
  c=http.client.HTTPConnection('127.0.0.1',PORT,timeout=3);c.request('POST','/api/show',b'',{'X-Studio':'1'})
  if b'"studio"' in c.getresponse().read():return None
 except Exception:pass
 s=Server(('127.0.0.1',0),H);PORT=s.server_address[1];return s
def window(url):
 import webview
 webview.settings['ALLOW_DOWNLOADS']=True;webview.settings['OPEN_DEVTOOLS_IN_DEBUG']=False
 w=shell['w']=webview.create_window('Студія героїв',url,width=1480,height=920,min_size=(1080,680),background_color='#0D0B11',text_select=True,maximized='--big' in sys.argv)
 def closing():
  if shell['unsaved'] and not message('Є незбережені зміни. Закрити без збереження?',True):return False
 def dark():
  try:
   import ctypes;h=w.native.Handle.ToInt32()
   for k,v in((20,1),(35,0x150D10),(34,0x39292E)):x=ctypes.c_int(v);ctypes.windll.dwmapi.DwmSetWindowAttribute(h,k,ctypes.byref(x),4)
  except Exception:pass
 w.events.closing+=closing;w.events.before_show+=dark
 webview.start(gui='edgechromium',private_mode=False,storage_path=str(HOME/'window'),icon=str(store.SRC/'icon.ico'))
def main():
 HOME.mkdir(parents=True,exist_ok=True)
 if sys.stderr is None:sys.stdout=sys.stderr=open(HOME/'studio.log','w',encoding='utf8',buffering=1)
 if '--after' in sys.argv:update.wait_for(int(sys.argv[sys.argv.index('--after')+1]))
 s=serve()
 if not s:return
 sweep()
 url=f'http://127.0.0.1:{PORT}/'
 try:
  if '--server' in sys.argv:print(url,flush=True);s.serve_forever();return
  threading.Thread(target=s.serve_forever,daemon=True).start()
  update.watch(VERSION)
  try:window(url)
  except Exception:
   traceback.print_exc();message('Не вдалося відкрити вікно. Студії потрібен Microsoft Edge WebView2 Runtime: у Windows 11 він уже є, а для Windows 10 його можна безкоштовно встановити з сайту Microsoft.')
 except KeyboardInterrupt:pass
 finally:
  if helper['p']:helper['p'].terminate()
  if quiet.stop():
   for _ in range(20):
    if sweep():break
    time.sleep(.2)
if __name__=='__main__':main()
