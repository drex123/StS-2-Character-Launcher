"""Projects of the editor: a folder for every hero (or for a set of edits) with project.json, rig.json, pictures and sounds."""
import json,re,os,shutil,time,sys,subprocess,threading,io
from pathlib import Path
from PIL import Image
import rig,art
SRC=Path(getattr(sys,'_MEIPASS',Path(__file__).resolve().parent));HOME=Path(os.environ.get('HEROSTUDIO_HOME') or (Path(sys.executable).parent if getattr(sys,'frozen',False) else Path(__file__).resolve().parent)/'EditorData')
PROJ,GAMEDATA,BUILDS,TRASH=(HOME/n for n in('projects','game','builds','trash'));NOWIN=getattr(subprocess,'CREATE_NO_WINDOW',0);EDITS='HeroEdits'
KINDS=('cards','relics','powers','potions')
def read(f,other=None):return json.loads(Path(f).read_text(encoding='utf-8-sig')) if Path(f).exists() else other
def write(f,d):f=Path(f);f.parent.mkdir(parents=True,exist_ok=True);t=f.with_suffix('.tmp');t.write_text(json.dumps(d,ensure_ascii=False,separators=(',',':')),encoding='utf8');os.replace(t,f)
# ---------- settings and the game ----------
def settings():return read(HOME/'settings.json',{})
def configure(**k):s=settings();s.update(k);write(HOME/'settings.json',s);return s
def good(p):return bool(p) and (Path(p)/'SlayTheSpire2.exe').exists()
def find_game():
 import winreg
 roots=[]
 for h,k,n in((winreg.HKEY_CURRENT_USER,r'Software\Valve\Steam','SteamPath'),(winreg.HKEY_LOCAL_MACHINE,r'SOFTWARE\WOW6432Node\Valve\Steam','InstallPath')):
  try:
   with winreg.OpenKey(h,k) as q:roots.append(winreg.QueryValueEx(q,n)[0])
  except OSError:pass
 for r in list(roots):
  f=Path(r)/'steamapps/libraryfolders.vdf'
  if f.exists():roots+=[m.replace('\\\\','\\') for m in re.findall(r'"path"\s+"([^"]+)"',f.read_text(encoding='utf8',errors='ignore'))]
 return next((str(p) for r in roots if good(p:=Path(r)/'steamapps/common/Slay the Spire 2')),None)
def game():
 p=os.environ.get('HEROSTUDIO_GAME') or settings().get('game')
 if not good(p):
  p=find_game()
  if p:configure(game=p)
 return Path(p) if p else None
def need_game():
 g=game();assert g and good(g),'Не знайшов гру. Вкажи її папку в налаштуваннях редактора.';return g
def running():return 'slaythespire' in subprocess.run(['tasklist'],capture_output=True,text=True,errors='ignore',creationflags=NOWIN).stdout.lower()
free=threading.Event();free.set() # cleared while the game's data is being read out of sight
def closed():free.wait(90);assert not running(),'Гра зараз запущена. Закрий її й спробуй ще раз.'
# ---------- projects ----------
def safe(i):assert re.fullmatch(r'[A-Z][A-Za-z]{1,39}',i or ''),'Неправильна назва проєкту.';return i
def box(i):return PROJ/safe(i)
def project(i):
 P=read(box(i)/'project.json');assert P,'Такого проєкту немає.';return P
def projects():
 o=[]
 for d in sorted(PROJ.iterdir()) if PROJ.exists() else []:
  P=read(d/'project.json')
  if P:o.append(dict(id=P['id'],name=P['name'],kind=P['kind'],version=P['version'],main=(P.get('hero') or {}).get('colors',{}).get('main'),n={k:len(P[k]) for k in KINDS},edits=sum(len(v) for v in P.get('edits',{}).values()),figure=(d/'rig.json').exists(),at=int((d/'project.json').stat().st_mtime)))
 return o
CLS=re.compile(r'([A-Z][a-z]+)+');NAME=re.compile(r'[A-Za-z][A-Za-z0-9]{0,30}')
def slug(n):return re.sub(r'(?<=[A-Za-z0-9])(?=[A-Z])','_',n).upper()
def check(P):
 assert P.get('format')==1 and P.get('kind') in('hero','edits'),'Невідомий формат проєкту.';safe(P['id']);seen=set()
 if P['kind']=='hero':assert CLS.fullmatch(P['hero']['cls']),'Неправильний код героя.';seen|={P['hero']['cls']+s for s in('','Cards','Relics','Potions')}
 for k in KINDS:
  for x in P[k]:
   assert CLS.fullmatch(x['id']) and len(x['id'])<60,f'Неправильний код: {x["id"]}';assert x['id'] not in seen,f'Код {x["id"]} повторюється.';seen.add(x['id']);assert (x.get('name') or '').strip(),'Є елемент без назви.'
   V={}
   for a in art.acts(x.get('play')):
    for v,n in((a.get('var'),a.get('n')),(a.get('timesVar'),a.get('times'))):
     if v:assert NAME.fullmatch(v),f'«{x["name"]}»: неправильна назва числа {v}.';assert v not in V or V[v]==n,f'«{x["name"]}»: число {v} має різні значення.';V[v]=n
 return P
def backup(d,n):
 f=d/n
 if not f.exists():return
 b=d/'backups';b.mkdir(exist_ok=True);shutil.copy2(f,b/time.strftime(f'%Y-%m-%d_%H-%M-%S_{n}'))
 for old in sorted(b.glob('*_'+n))[:-40]:old.unlink()
def save(P):
 check(P);d=box(P['id']);f=d/'project.json'
 if read(f)!=P:backup(d,'project.json');write(f,P)
def save_rig(i,R):
 d=box(i);rig.check(R,d/'img');check_fx(R)
 if read(d/'rig.json')!=R:backup(d,'rig.json');write(d/'rig.json',R)
FXKINDS=set('slash ring glow mist drop streak bat burst gather orbit image'.split())
def check_fx(R):
 for n,L in (R.get('fx') or {}).items():
  for e in L:
   assert e.get('k') in FXKINDS,'Невідомий вид ефекту.';assert re.fullmatch(r'(#[0-9a-fA-F]{6})?',e.get('c') or ''),'Неправильний колір ефекту.'
   for k,v in e.items():assert k in('k','c','off','img','add') or isinstance(v,(int,float)) and abs(v)<=3000,f'Неправильне число в ефекті: {k}'
def remove(i):
 d=box(i);assert d.exists(),'Такого проєкту немає.';TRASH.mkdir(parents=True,exist_ok=True);shutil.move(str(d),str(TRASH/(i+time.strftime('_%Y-%m-%d_%H-%M-%S'))))
# ---------- pictures ----------
def load(data):
 try:q=Image.open(io.BytesIO(data));q.load()
 except Exception:raise AssertionError('Не вдалося відкрити малюнок. Підійдуть PNG, JPG або WebP.')
 return q.convert('RGBA')
def art_file(i,kind,name):
 assert kind in('cards','relics','powers','potions','hero') and re.fullmatch(r'[A-Za-z][A-Za-z0-9_]{0,60}',name),'Неправильна назва малюнка.';return box(i)/'art'/kind/f'{name}.png'
def put_art(i,kind,name,data):
 q=load(data);f=art_file(i,kind,name);f.parent.mkdir(parents=True,exist_ok=True)
 if kind=='hero':assert name in('select','portrait','icon');q=art.inside(q,(258,258)).resize((86,86),Image.LANCZOS) if name=='icon' else art.cover(q,art.SIZE[name])
 else:q=art.cover(q,art.SIZE['cards']) if kind=='cards' else art.inside(q,art.SIZE[kind])
 q.save(f)
_fig={}
def figure(i):
 d=box(i);f=d/'rig.json'
 if not f.exists():return None
 k=(i,f.stat().st_mtime_ns)
 if k not in _fig:_fig.clear();_fig[k]=rig.still(read(f),d/'img',900)
 return _fig[k]
def picture(i,kind,name,P=None,x=None):
 """own drawing or a ready-made one"""
 f=art_file(i,kind,name)
 if f.exists():return Image.open(f).convert('RGBA')
 P=P or project(i);col=(P.get('hero') or {}).get('colors') or dict(main='#E0375A',dark='#301018')
 if kind=='hero':
  q=figure(i);assert q or name=='select','Спершу додай фігуру героя.';return art.face(name,col,q)
 x=x or next((x for x in P[kind] if x['id']==name),None);assert x,'Такого елемента немає.';return art.default(kind,x,col,figure(i) if kind=='cards' else None)
def png(q):b=io.BytesIO();q.save(b,'PNG');return b.getvalue()
# ---------- a new hero ----------
def dmg(a,b,**k):return dict(dict(do='damage',n=[a,b],var='Damage',to='target'),**k)
def blk(a,b,**k):return dict(dict(do='block',n=[a,b],var='Block',to='self'),**k)
def pw(p,a,b,var,**k):return dict(dict(do='power',power=p,n=[a,b],var=var,to='target'),**k)
def draw(a,b):return dict(do='draw',n=[a,b],var='Cards')
def starter(c):
 """a small honest set in the numbers of the original heroes: enough for rewards and shops, meant to be changed"""
 A,S,W='Attack','Skill','Power';E,M,AL='AnyEnemy','Self','AllEnemies';m=c+'Focus'
 L=[('Strike','Удар',1,A,'Basic',E,[dmg(6,9)],dict(tags=['Strike'])),('Defend','Захист',1,S,'Basic',M,[blk(5,8)],dict(tags=['Defend'])),('Lunge','Випад',1,A,'Basic',E,[dmg(8,10),pw('VULNERABLE_POWER',1,2,'VulnerablePower')],{}),
 ('Slash','Розмах',1,A,'Common',AL,[dmg(6,9,to='all')],{}),('Flurry','Швидкі удари',1,A,'Common',E,[dmg(4,5,times=[2,2])],{}),('Probe','Пробний удар',1,A,'Common',E,[dmg(7,10),draw(1,1)],{}),('Crush','Важкий удар',2,A,'Common',E,[dmg(14,18)],{}),('Trip','Підніжка',0,A,'Common',E,[dmg(4,6),pw('WEAK_POWER',1,1,'WeakPower')],{}),
 ('Guard','Глухий захист',1,S,'Common',M,[blk(8,11)],{}),('Step','Крок убік',1,S,'Common',M,[blk(6,8),draw(1,1)],{}),('Shout','Окрик',1,S,'Common',AL,[pw('WEAK_POWER',1,2,'WeakPower',to='all'),blk(5,6)],{}),('Plan','Задум',1,S,'Common',M,[draw(2,3)],{}),
 ('Whirl','Вихор',2,A,'Uncommon',AL,[dmg(8,10,to='all',times=[2,2])],{}),('Finish','Добивання',1,A,'Uncommon',E,[dict(do='if',cond=dict(**{'is':'hpBelow'},who='target',n=50),then=[dmg(16,21)],**{'else':[dmg(9,12,var='Low')]})],{}),('Reckless','Відчайдушний удар',1,A,'Uncommon',E,[dict(do='loseHp',n=[2,2],var='HpLoss',to='self'),dmg(15,20)],{}),
 ('Rush','Порив',0,S,'Uncommon',M,[dict(do='energy',n=[1,2],var='Energy')],dict(kw=['Exhaust'])),('Bastion','Оплот',2,S,'Uncommon',M,[blk(15,20)],{}),('Sweep','Викрити слабину',1,S,'Uncommon',AL,[pw('VULNERABLE_POWER',2,3,'VulnerablePower',to='all')],{}),('Training','Загартування',1,W,'Uncommon',M,[pw('STRENGTH_POWER',2,3,'StrengthPower',to='self')],{}),('Gathering','Зосередження',1,W,'Uncommon',M,[pw(slug(m),2,3,'Focus',to='self')],{}),
 ('Verdict','Вирок',2,A,'Rare',E,[dmg(24,32)],{}),('Second','Друге дихання',1,S,'Rare',M,[dict(do='heal',n=[6,9],var='Heal',to='self'),draw(1,2)],dict(kw=['Exhaust'])),('Mastery','Майстерність',2,W,'Rare',M,[pw('STRENGTH_POWER',2,3,'StrengthPower',to='self'),pw('DEXTERITY_POWER',2,3,'DexterityPower',to='self')],{})]
 cards=[dict(dict(id=c+i,name=n,auto=True,cost=k,costUp=k,type=t,rarity=r,target=g,kw=[],kwAdd=[],kwDel=[],tags=[],play=p),**x) for i,n,k,t,r,g,p,x in L]
 powers=[dict(id=m,name='Зосередження',auto=True,debuff=False,single=False,fade='',rules=[dict(when='turnStart',do=[dict(do='block',n=[1,1],per='amount',pure=True,to='self')])],mods=[])]
 relics=[dict(id=c+'Charm',name='Оберіг',flavor='Перша річ, узята в дорогу.',auto=True,rarity='Starter',rules=[dict(when='combatStart',do=[dict(do='block',n=[6,6],pure=True,to='self')])],mods=[])]
 potions=[dict(id=c+'Flask',name='Фляга сили',auto=True,rarity='Common',target='Self',play=[pw('STRENGTH_POWER',2,2,'StrengthPower',to='self')])]
 return cards,relics,powers,potions
def create(i,name,colors,base='IRONCLAD',author='',gender='Neutral'):
 safe(i);assert CLS.fullmatch(i),'Код героя має складатися з латинських літер і починатися з великої.';assert name.strip(),'Дай героєві ім’я.';assert not box(i).exists() and i not in(EDITS,'LauncherOptions'),'Проєкт із таким кодом уже є.'
 g=game()
 assert not(g and (g/'mods'/i).exists()),'У грі вже є мод із таким кодом. Вибери інший.'
 G=read(GAMEDATA/'game.json') or {};taken={h['id'] for h in G.get('heroes',[])}|{'IRONCLAD','SILENT','DEFECT','REGENT','NECROBINDER','DEPRIVED'};assert slug(i) not in taken,'Герой із таким кодом уже є в грі.'
 cards,relics,powers,potions=starter(i)
 P=dict(format=1,kind='hero',id=i,name=name.strip(),author=author.strip(),version='0.1.0',description=f'{name.strip()}: новий герой.',hero=dict(cls=i,base=base,gender=gender,colors=dict(colors,card=colors['main']),hp=75,gold=99,energy=3,orbs=0,stars=False,deck=[dict(id=slug(i+'Strike'),n=4),dict(id=slug(i+'Defend'),n=4),dict(id=slug(i+'Lunge'),n=1)],relics=[slug(i+'Charm')],attackDelay=.17,castDelay=.21,camp=dict(k=1.18,x=-122,y=257),shop=dict(k=.77,x=0,y=0),select=dict(k=1.35,x=1590,y=960,show=True),
  texts=dict(titleObject=name.strip(),description=f'{name.strip()} вирушає до Вежі.',bestiaryQuote='Цікаво.',bestiaryKillQuote='Готово.',eventDeathPrevention='Ще не час.',goldMonologue='Золото стане в пригоді.',aromaPrinciple='Я пам’ятаю, навіщо прийшов сюди.',endTurnPing='Ходімо далі!',architect='Я дійшов до вершини.')),cards=cards,relics=relics,powers=powers,potions=potions,edits={})
 write(box(i)/'project.json',check(P));set_figure(i,'mannequin',b'');return P
def edits():
 if not (box(EDITS)/'project.json').exists():write(box(EDITS)/'project.json',dict(format=1,kind='edits',id=EDITS,name='Мої зміни',author='',version='0.1.0',description='Зміни карток, реліквій і героїв, зроблені в редакторі.',hero=None,cards=[],relics=[],powers=[],potions=[],edits={}))
 return project(EDITS)
def set_figure(i,how,data):
 """how: picture, spine (archive) or copy (id of another project)"""
 P=project(i);assert P['kind']=='hero';d=box(i);tmp=d/'img-new'
 if tmp.exists():shutil.rmtree(tmp)
 tmp.mkdir()
 try:
  if how=='picture':R=rig.figure(load(data),tmp)
  elif how=='spine':R=rig.spine_zip(data,tmp)
  elif how=='mannequin':R=rig.mannequin(P['hero']['colors'],tmp)
  elif how=='copy':
   s=box(data.decode());R=read(s/'rig.json');assert R,'У того героя ще немає фігури.'
   for f in (s/'img').glob('*.png'):shutil.copy2(f,tmp)
  else:raise AssertionError('Невідомий спосіб.')
  R.setdefault('fx',rig.effects(P['hero']['colors']['main']));R['version']=1;rig.check(R,tmp)
  if (d/'rig.json').exists():backup(d,'rig.json');old=d/'backups'/time.strftime('img_%Y-%m-%d_%H-%M-%S');old.parent.mkdir(exist_ok=True);shutil.move(str(d/'img'),str(old))
  elif (d/'img').exists():shutil.rmtree(d/'img')
  shutil.move(str(tmp),str(d/'img'));write(d/'rig.json',R);write(d/'rig-first.json',R)
 finally:
  if tmp.exists():shutil.rmtree(tmp)
 return R
# ---------- sounds: 16-bit mono 44.1 kHz ----------
def sounds(i):return sorted((dict(name=f.stem,sec=round(f.stat().st_size/88200,2)) for f in (box(i)/'sfx').glob('*.pcm')),key=lambda s:s['name'])
def sound_file(i,n):assert re.fullmatch(r'[a-z][a-z0-9_]{0,30}',n),'Назва звуку: малі латинські літери й цифри.';return box(i)/'sfx'/f'{n}.pcm'
def wav(b):import struct;return b'RIFF'+struct.pack('<I',36+len(b))+b'WAVEfmt '+struct.pack('<IHHIIHH',16,1,1,44100,88200,2,16)+b'data'+struct.pack('<I',len(b))+b
