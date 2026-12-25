"""python test_game.py prepare|clean  - puts the sample hero (test build) and the edits into the real game; every block has a card with the expected result."""
import sys,json,shutil,test_studio as T,store,mod
def prepare():
 for i in('Frostmage',store.EDITS):mod.uninstall(i)
 T.main();i='Frostmage';P=store.project(i);n=[0]
 def c(play,want=None,**k):
  n[0]+=1;s='';q=n[0]
  while q:q-=1;s=chr(97+q%26)+s;q//=26
  P['cards'].append(dict(dict(id='FrostmageTest'+s.capitalize()+'x',name='Проба '+str(n[0]),auto=True,secret=True,cost=0,costUp=0,type='Skill',rarity='Common',target='AnyEnemy',kw=[],kwAdd=[],kwDel=[],tags=[],play=play),**k,want=want or {}))
 d=lambda n,**k:dict(do='damage',n=[n,n+1],var=k.pop('var','Damage'),to='target',**k)
 c([d(5)],dict(dmg=[5,6]),type='Attack');c([d(5,pure=True)],dict(dmg=[5,6]));c([d(3,times=[3,3])],dict(dmg=[9,12]));c([d(2,per='energy')],dict(dmg=[6,9]));c([d(2,per='hand',plus=[1,1])]);c([d(1,times=[1,1],timesPer='stars')],dict(dmg=[5,10]))
 c([dict(do='block',n=[7,9],var='Block',to='self')],dict(block=[7,9]));c([dict(do='heal',n=[4,5],var='Heal',to='self')],dict(hp=[4,5]));c([dict(do='loseHp',n=[4,5],var='HpLoss',to='self')],dict(hp=[-4,-5]));c([dict(do='maxHp',n=[2,2],to='self')]);c([dict(do='gold',n=[5,6])])
 c([dict(do='energy',n=[2,3],var='Energy')],dict(energy=[5,6]));c([dict(do='stars',n=[2,3])],dict(stars=[7,8]));c([dict(do='draw',n=[2,3],var='Cards')],dict(hand=[2,3]))
 c([dict(do='power',power='STRENGTH_POWER',n=[2,3],to='self',var='StrengthPower'),d(5)],dict(STRENGTH_POWER=[2,3],dmg=[7,9]));c([dict(do='power',power='FROSTMAGE_CHILL',n=[3,4],to='target',var='Chill')],{'foe:FROSTMAGE_CHILL':[3,4]});c([dict(do='power',power='WEAK_POWER',n=[2,2],to='self'),dict(do='losePower',power='',n=0,to='self')],dict(WEAK_POWER=[0,0]))
 c([{'do':'if','cond':{'is':'hpBelow','who':'self','n':1},'then':[d(50)],'else':[d(3,var='Low')]}],dict(dmg=[3,4]));c([{'do':'if','cond':{'is':'hand','n':2},'then':[d(8)],'else':[]}],dict(dmg=[8,9]));c([dict(do='repeat',n=[2,3],body=[d(2)])],dict(dmg=[4,9]))
 for a in('discard','exhaust'):
  for h in('choose','random','top'):c([dict(do=a,n=[1,1],how=h)],dict(hand=[-1,-1]))
 c([dict(do='discard',how='all')],{});c([dict(do='upgrade',n=[1,1],how='random')],dict(hand=[0,0]));c([dict(do='move',n=[1,1],how='choose',**{'from':'discard'},pile='hand')],dict(hand=[1,1]));c([dict(do='free',n=[1,1],how='choose')]);c([dict(do='retain',n=[1,1],how='choose')])
 c([dict(do='addCard',card='FROSTMAGE_SHARD',n=[2,3],pile='hand',plus1=True,free=True)],dict(hand=[2,3]));c([dict(do='randomCard',type='Attack',n=[1,2],pile='hand',free=True)],dict(hand=[1,2]));c([dict(do='copy',n=[1,1],pile='discard')]);c([dict(do='playTop',n=[1,1])])
 c([dict(do='orbSlots',n=[2,2]),dict(do='orb',orb='LIGHTNING_ORB',n=[1,1]),dict(do='evoke',n=[1,1])]);c([dict(do='stun',to='target')]);c([dict(do='forge',n=[3,3])]);c([dict(do='anim',clip='power',time=.2),dict(do='fx',clip='cast'),dict(do='sound',clip='cast'),dict(do='wait',time=.1),d(1)],dict(dmg=[1,2]))
 c([d(4)],dict(dmg=[4,5],energy=[0,1]),cost=3,costUp=2);c([d(4)],dict(stars=[2,3]),cost=0,star=3,starUp=2)
 P['powers'].append(dict(id='FrostmageGuise',name='Подоба',auto=True,debuff=False,single=True,form=True,fade='',rules=[dict(when='cardPlayed',type='Attack',perTurn=1,do=[dict(do='block',n=[3,3],to='self')])],mods=[dict(what='damage',op='add',n=2)]))
 c([dict(do='power',power='FROSTMAGE_GUISE',n=[1,1],to='self'),d(5)],dict(FROSTMAGE_GUISE=[1,1]),type='Attack')
 import rig;q=T.puppet().transpose(0);R=store.read(store.box(i)/'rig.json');rig.second(R,q,store.box(i)/'img');store.save_rig(i,R);store.save(P)
 mod.ITEM['cards']+=' want';A=store.SRC;old=(A/'kit/test'/f'{mod.KIT}.dll').read_bytes();mod.library.__globals__['_test']=old
 real=store.Path.read_bytes
 import pathlib;pathlib.Path.read_bytes=lambda s:old if s.name==f'{mod.KIT}.dll' else real(s)
 print(mod.install(i));pathlib.Path.read_bytes=real;print(mod.install(store.EDITS))
def clean():
 for i in('Frostmage',store.EDITS):mod.uninstall(i)
 print(sorted(p.name for p in(store.need_game()/'mods').iterdir()))
{'prepare':prepare,'clean':clean}[sys.argv[1]]()
