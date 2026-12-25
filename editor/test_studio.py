"""python test_studio.py : builds a sample hero and edits in a temporary folder, no game needed."""
import os,sys,tempfile,json,struct,hashlib,math
os.environ.setdefault('HEROSTUDIO_HOME',tempfile.mkdtemp())
import store,mod,rig,text,art
from PIL import Image,ImageDraw
def puppet():
 q=Image.new('RGBA',(700,1100));d=ImageDraw.Draw(q);I=(70,150,190,255);D=(24,40,58,255)
 d.polygon([(350,250),(560,1000),(140,1000)],fill=D);d.polygon([(350,250),(480,960),(220,960)],fill=I);d.ellipse((250,70,450,290),fill=(238,214,190,255),outline=D,width=10);d.polygon([(235,150),(350,10),(465,150),(400,110),(300,110)],fill=I,outline=D)
 d.line([(440,380),(620,560)],fill=D,width=54);d.line([(620,300),(620,1040)],fill=(140,96,60,255),width=22);d.ellipse((580,230,660,310),fill=(180,240,255,255));d.rectangle((250,960,320,1060),fill=D);d.rectangle((380,960,450,1060),fill=D);return q
def entries(f):
 import foreign;return foreign.pck(f)
def main():
 i='Frostmage'
 if store.box(i).exists():store.remove(i)
 P=store.create(i,'Крижана чаклунка',dict(main='#4AA8D8',dark='#12283C'),'REGENT','Тест','Feminine');store.set_figure(i,'picture',store.png(puppet()))
 P['cards'].append(dict(id='FrostmageShard',name='Крижаний уламок',auto=True,cost=0,costUp=0,type='Attack',rarity='Token',target='AnyEnemy',kw=['Exhaust'],kwAdd=[],kwDel=[],tags=[],play=[dict(do='damage',n=[4,6],var='Damage',to='target')]))
 P['cards'].append(dict(id='FrostmageBlizzard',name='Заметіль',auto=True,cost=0,costUp=0,costX=True,type='Attack',rarity='Rare',target='AllEnemies',kw=[],kwAdd=[],kwDel=[],tags=[],play=[dict(do='repeat',n=[1,1],per='energyX',body=[dict(do='damage',n=[5,8],var='Damage',to='all'),dict(do='power',power='FROSTMAGE_CHILL',n=[1,1],var='Chill',to='all')]),dict(do='addCard',card='FROSTMAGE_SHARD',n=[1,2],var='Shards',pile='hand')]))
 P['powers'].append(dict(id='FrostmageChill',name='Мороз',forms='Мороз|Морозу|Морозу',auto=True,debuff=True,single=False,fade='one',rules=[dict(when='turnStart',do=[dict(do='loseHp',n=[1,1],per='amount',to='self')])],mods=[dict(what='damage',op='mul',n=-10)]))
 store.save(P);T=text.texts(P);bad=mod.problems(P);assert not bad,bad
 for k in('cards','powers','relics','potions'):
  for n,v in T[k].items():
   if n.endswith('escription'):print(n,'|',v.replace('\n',' / '));assert '…' not in v and 'None' not in v,v
 O=mod.build(i);f=O/f'{i}.pck';E=entries(f)
 with open(f,'rb') as h:
  for n,(at,a,s,b) in E.items():
   h.seek(at+16);m=h.read(16);h.seek(a);assert hashlib.md5(h.read(s)).digest()==m,n
 b=(O/f'{i}.dll').read_bytes();assert b'HK_Frostmage' in b and mod.KIT.encode() not in b;assert mod.is_kit(O/f'{i}.dll')
 J=json.loads(open(f,'rb').read()[E[f'{i}/spine/body.spjson'][1]:][:E[f'{i}/spine/body.spjson'][2]]);assert {'idle_loop','attack','die','overgrowth_loop','_tracks/light_on'}<=set(J['animations'])
 Q=store.edits();Q['edits']=dict(cards=dict(BASH=dict(cost=1,costUp=0,vars=dict(Damage=[9,12]),name='Гатило',desc='Завдайте {Damage:diff()} шкоди.')),heroes=dict(IRONCLAD=dict(hp=85)));Q['cards']=[dict(id='HeroEditsTide',hero='IRONCLAD',name='Припливний удар',auto=True,cost=1,costUp=1,type='Attack',rarity='Common',target='AnyEnemy',play=[dict(do='damage',n=[9,12],var='Damage')])];store.save(Q);mod.build(store.EDITS)
 for bad in(dict(id='x'),dict(id='FrostmageStrike')):
  R=json.loads(json.dumps(P));R['cards'].append(dict(P['cards'][0],**bad))
  try:store.save(R);raise SystemExit('bad id accepted')
  except AssertionError:pass
 print('OK',len(E),'files',f.stat().st_size>>10,'KB')
if __name__=='__main__':main()
