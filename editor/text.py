"""Descriptions in Ukrainian written from the blocks. A text of the author ("auto": false) is never touched."""
import re
from art import acts
def pl(v,f):return '{%s:plural(ru):%s}'%(v,f)
def word(n,f):
 a,b,c=f.split('|');n=abs(int(n));return a if n%10==1 and n%100!=11 else b if 2<=n%10<=4 and not 12<=n%100<=14 else c
# accusative one | genitive one (2-4) | genitive many
FORMS=dict(VULNERABLE_POWER='Вразливість|Вразливості|Вразливостей',WEAK_POWER='Слабкість|Слабкості|Слабкостей',STRENGTH_POWER='Силу|Сили|Сили',DEXTERITY_POWER='Спритність|Спритності|Спритності',POISON_POWER='Отруту|Отрути|Отрути',FRAIL_POWER='Крихкість|Крихкості|Крихкостей',ARTIFACT_POWER='Артефакт|Артефакти|Артефактів',FOCUS_POWER='Фокус|Фокусу|Фокусу',REGEN_POWER='Регенерацію|Регенерації|Регенерації',THORNS_POWER='Шип|Шипи|Шипів')
TYPES=dict(Attack='Атаку|Атаки|Атак',Skill='Навичку|Навички|Навичок',Power='Талант|Таланти|Талантів')
TO=dict(target='',all=' УСІМ ворогам',random=' випадковому ворогу',team=' усім гравцям',everyone=' УСІМ')
PER=dict(amount='кожен [blue]{Amount}[/blue]',hurt='кожну одиницю завданої шкоди',energyX='кожну витрачену енергію',starsX='кожну витрачену зірку',hand='кожну картку в [gold]Руці[/gold]',handAttacks='кожну Атаку в [gold]Руці[/gold]',handSkills='кожну Навичку в [gold]Руці[/gold]',drawPile='кожну картку в [gold]Доборі[/gold]',discardPile='кожну картку у [gold]Відбої[/gold]',exhaustPile='кожну спалену картку',energy='кожну вашу енергію',stars='кожну вашу зірку',enemies='кожного ворога',block='кожен ваш [gold]Блок[/gold]',targetBlock='кожен [gold]Блок[/gold] цілі',lostHp='кожне втрачене вами ОЗ',targetLostHp='кожне втрачене ціллю ОЗ',cards='кожну картку, зіграну цього ходу',attacks='кожну Атаку, зіграну цього ходу',skills='кожну Навичку, зіграну цього ходу',debuffs='кожне послаблення цілі',turn='кожен хід бою')
G=lambda s:f'[gold]{s}[/gold]'
class T:
 def __init__(s,P,G=None,static=False):
  s.G=G or {};s.static=static;s.own={}
  from store import slug
  for k in('cards','relics','powers','potions'):
   for x in P[k]:s.own[k,slug(x['id'])]=x
 def name(s,kind,i):
  x=s.own.get((kind,i))
  if x:return x['name']
  x=next((x for x in s.G.get(kind,[]) if x['id']==i),None);return x['name'] if x and x.get('name') else i or '…'
 def num(s,a,key='n',var='var'):
  v=a.get(key,1);v=v if isinstance(v,list) else [v,v];u=a.get(var)
  if u:return '{%s:diff()}'%u,('v',u)
  if v[0]==v[1]:return f'[blue]{v[0]}[/blue]',('n',v[0])
  return '{IfUpgraded:show:[green]%s[/green]|[blue]%s[/blue]}'%(v[1],v[0]),('n',v[0])
 def w(s,ref,f):return pl(ref[1],f) if ref[0]=='v' else word(ref[1],f)
 def amount(s):return '[blue]X[/blue]' if s.static else '[blue]{Amount}[/blue]'
 def count(s,a,f=None):
  """number with its word; -> (text, tail about 'for each')"""
  per=a.get('per') or '';n,ref=s.num(a);W=' '+(s.w(ref,f)) if f else ''
  one=a.get('n') in(1,[1,1]) and int(a.get('perEach') or 1)<2 and not a.get('plus')
  if per=='amount' and one:return s.amount()+(' '+(f.split('|')[2] if s.static else pl('Amount',f)) if f else ''),''
  if per in('energyX','starsX') and one:return '[blue]X[/blue]'+(' '+f.split('|')[2] if f else ''),''
  if per=='hurt' and one:return 'стільки ж'+(' '+f.split('|')[1] if f else ''),''
  if not per:return n+W,''
  what=f'кожну одиницю {G(s.name("powers",a.get("perPower")))}'+dict(myPower=' у вас',targetPower=' у цілі',allPower=' в усіх ворогів').get(per,'') if per in('myPower','targetPower','allPower') else PER.get(per,'кожну одиницю').replace('[blue]{Amount}[/blue]',f'одиницю {s.amount()}' if per=='amount' else '')
  e=int(a.get('perEach') or 1);tail=' за '+what if e<2 else f' за кожні {e}: '+re.sub(r'^\S+ ','',what);p=a.get('plus')
  if p:p=p if isinstance(p,list) else [p,p];q=f'[blue]{p[0]}[/blue]' if p[0]==p[1] else '{IfUpgraded:show:[green]%s[/green]|[blue]%s[/blue]}'%(p[1],p[0]);return f'{q} і ще {n}{W}',tail
  return n+W,tail
 def cards(s,a,f):
  how=a.get('how','choose');n,_=s.count(a,f)
  if how=='all':return 'усі картки' if f.startswith('картку') else f.split('|')[1]
  return dict(choose='',random='',top='').get(how,'')+n+dict(random=' навмання',top=' згори').get(how,'')
 def cond(s,q):
  if not q:return ''
  i=q.get('is');n=q.get('n',0);who=q.get('who')=='target';no=q.get('not');W='ціль має' if who else 'ви маєте'
  if no:W=W.replace(' має',' не має')
  p=G(s.name('powers',q.get('power')))+(f' (щонайменше {n})' if (n or 0)>1 else '')
  t=dict(power=f'{W} {p}',anyPower=f'{"жоден" if no else "хоч один"} ворог {"не " if no else ""}має {p}',hpBelow=f'{"у цілі" if who else "у вас"} {"не " if no else ""}менше ніж {n}% ОЗ',hpAbove=f'{"у цілі" if who else "у вас"} {"не " if no else ""}щонайменше {n}% ОЗ',block=f'{W} {G("Блок" if not no else "Блоку")}'+(f' (щонайменше {n})' if (n or 0)>1 else ''),killed='це не вбило ворога' if no else 'це вбило ворога',hand=f'у {G("Руці")} {"менше ніж" if no else "щонайменше"} {n} {word(n or 0,"картка|картки|карток")}',handEmpty=f'{G("Рука")} {"не " if no else ""}порожня',stars=f'ви маєте {"менше ніж" if no else "щонайменше"} {n} {word(n or 0,"зірку|зірки|зірок")}',energy=f'ви маєте {"менше ніж" if no else "щонайменше"} {n} енергії',cards=f'цього ходу зіграно {"менше ніж" if no else "щонайменше"} {n} {word(n or 0,"картку|картки|карток")}',attacks=f'цього ходу зіграно {"менше ніж" if no else "щонайменше"} {n} {word(n or 0,TYPES["Attack"])}',skills=f'цього ходу зіграно {"менше ніж" if no else "щонайменше"} {n} {word(n or 0,TYPES["Skill"])}',firstCard=f'це {"не " if no else ""}перша картка за хід',turn=f'{"ще не настав" if no else "уже настав"} {n}-й хід',enemyAttacks=f'ворог {"не " if no else ""}збирається атакувати',upgraded=f'картку {"не " if no else ""}поліпшено',chance=f'пощастить (шанс {100-(n or 0) if no else n}%)',enemies=f'ворогів {"менше ніж" if no else "щонайменше"} {n}',amount=f'накопичено {"менше ніж" if no else "щонайменше"} {n}')
  return t.get(i,'виконано умову')
 def act(s,a):
  d=a.get('do');to=a.get('to');neg=lambda k='n':(a.get(k)[0] if isinstance(a.get(k),list) else a.get(k) or 0)<0;pos=lambda:dict(a,n=[abs(v) for v in a['n']] if isinstance(a.get('n'),list) else abs(a.get('n') or 0))
  where=lambda:dict(hand=f'у {G("Руку")}',draw=f'у {G("Добір")}',discard=f'у {G("Відбій")}',exhaust='у стос спалених')[a.get('pile') or 'hand']
  if d=='damage':
   n,t=s.count(a);x='';tm=a.get('times')
   if tm not in(None,1,[1,1]) or a.get('timesPer'):
    q,ref=s.num(a,'times','timesVar');x=' '+q+' '+s.w(ref,'раз|рази|разів')
    if a.get('timesPer'):x=' [blue]X[/blue] разів' if a['timesPer'] in('energyX','starsX') and tm in(None,1,[1,1]) else ' по разу за '+PER.get(a['timesPer'],f'кожну одиницю {G(s.name("powers",a.get("perPower")))}')
   return f'Завдайте {n} шкоди{TO.get(to or "target","") if to!="self" else " собі"}{x}{t}.'
  if d=='block':n,t=s.count(a,'Блок|Блоку|Блоку');n=re.sub(r' (\{\w+:plural[^}]*\}|Блоку?)$',r' [gold]\1[/gold]',n);return (f'Отримайте {n}{t}.' if to in(None,'','self') else f'Дайте {n}{TO[to]}{t}.')
  if d=='power':
   i=a.get('power');own=s.own.get(('powers',i));f=(own or {}).get('forms') or FORMS.get(i)
   if own and own.get('single'):n,t=G(own['name']),''
   else:
    n,t=s.count(a,f)
    n=re.sub(r' (\{\w+:plural[^}]*\}|[^\s{}\[\]]+)$',r' [gold]\1[/gold]',n) if f else n+' '+G(s.name('powers',i))
   return f'Отримайте {n}{t}.' if to=='self' else f'Накладіть {n}{TO.get(to or "target","")}{t}.'
  if d=='losePower':
   if not a.get('power'):return 'Зніміть усі послаблення'+('.' if to in(None,'self') else ' із цілі.')
   return (f'Втратьте ' if to in(None,'self') else 'Зніміть із цілі ')+(s.count(a)[0]+' ' if (a.get('n') or 0) not in(0,[0,0]) else 'всю силу ефекту ')+G(s.name('powers',a['power']))+'.'
  if d=='heal':n,t=s.count(a);return f'Зціліться на {n} ОЗ{t}.' if to in(None,'self') else f'Зціліть{TO.get(to,"")} {n} ОЗ{t}.'
  if d=='loseHp':n,t=s.count(a);return f'Втратьте {n} ОЗ{t}.' if to in(None,'self') else f'{dict(target="Ціль втрачає",all="УСІ вороги втрачають",random="Випадковий ворог втрачає").get(to,"Усі втрачають")} {n} ОЗ{t}.'
  if d=='maxHp':
   if neg():n,t=s.count(pos());return f'Втратьте {n} максимального ОЗ{t}.'
   n,t=s.count(a);return f'Отримайте {n} максимального ОЗ{t}.'
  if d=='loseBlock':return f'Ціль втрачає {"весь" if (a.get("n") or 0) in(0,[0,0]) else s.count(a)[0]} {G("Блок")}.' if to!='self' else f'Втратьте {G("Блок")}.'
  if d=='stun':return f'{G("Приголомште")} {"ціль" if to in(None,"target") else "УСІХ ворогів"}.'
  if d in('gold','energy','stars'):
   f=dict(gold='золоту монету|золоті монети|золотих монет',stars='зірку|зірки|зірок').get(d);v='Втратьте' if neg() else 'Отримайте';b=pos() if neg() else a
   if d=='energy':
    n,ref=s.num(b);per=b.get('per');x='{%s:energyIcons()}'%ref[1] if ref[0]=='v' else '{energyPrefix:energyIcons(%s)}'%ref[1];_,t=s.count(b);return f'{v} {s.amount()+" енергії" if per=="amount" else x}{t}.'
   n,t=s.count(b,f);return f'{v} {n}{t}.'
  if d=='if':
   A=s.many(a.get('then'));B=s.many(a.get('else'));low=lambda x:x[:1].lower()+x[1:];return f'Якщо {s.cond(a.get("cond"))}, {low(A) or "…"}'+(f' Інакше {low(B)}' if B else '')
  if d=='repeat':n,ref=s.num(a);per=a.get('per');x=f'{n} {s.w(ref,"раз|рази|разів")}' if not per else '[blue]X[/blue] разів' if per in('energyX','starsX') else 'По разу за '+PER.get(per,'кожну одиницю ефекту');b=s.many(a.get('body'));return f'{x}: {b[:1].lower()+b[1:]}'
  if d=='draw':n,t=s.count(a,'картку|картки|карток');return f'Витягніть {n}{t}.'
  K='картку|картки|карток'
  if d=='discard':return f'Скиньте {s.cards(a,K)}.'
  if d=='exhaust':return f'{G("Спаліть")} {s.cards(a,K)}'+dict(draw=f' з {G("Добору")}',discard=f' з {G("Відбою")}').get(a.get('from'),'')+'.'
  if d=='upgrade':return f'{G("Поліпшіть")} {s.cards(a,K)}'+dict(draw=f' у {G("Доборі")}',discard=f' у {G("Відбої")}').get(a.get('from'),f' у {G("Руці")}')+' до кінця бою.'
  if d=='move':return f'Перенесіть {s.cards(a,K)} '+dict(hand=f'з {G("Руки")}',draw=f'з {G("Добору")}',exhaust='зі стосу спалених').get(a.get('from'),f'з {G("Відбою")}')+f' {where()}.'
  if d=='free':return f'Виберіть {s.cards(a,K)}: цього ходу без витрат енергії.'
  if d=='retain':return f'{G("Утримайте")} {s.cards(a,K)} цього ходу.'
  if d=='addCard':n,t=s.count(a);return f'Додайте {n} × {G(s.name("cards",a.get("card"))+("+" if a.get("plus1") else ""))} {where()}{t}.'+(' Не потребує енергії.' if a.get('free') else '')
  if d=='randomCard':n,t=s.count(a,TYPES.get(a.get('type'),K));return f'Додайте {n} навмання {where()}{t}.'+(' Цього ходу без витрат енергії.' if a.get('free') else '')
  if d=='copy':n,t=s.count(a,'копію|копії|копій');return f'Додайте {n} цієї картки {where()}{t}.'
  if d=='playTop':n,t=s.count(a,K);return f'Зіграйте {n} згори {G("Добору")}{t}.'+(f' {G("Спаліть")} їх.' if a.get('burn') else '')
  if d=='orb':n,t=s.count(a);o=next((o['name'] for o in s.G.get('orbs',[]) if o['id']==a.get('orb')),a.get('orb') or '…');return f'{G("Зарядіть")} {n} × {G(o)}{t}.'
  if d=='evoke':n,ref=s.num(a);return f'{G("Розрядіть")} наступну Сферу {n} {s.w(ref,"раз|рази|разів")}.'
  if d=='orbSlots':
   n,t=s.count(pos(),'Слот Сфер|Слоти Сфер|Слотів Сфер');return f'{"Втратьте" if neg() else "Отримайте"} {n}{t}.'
  if d=='summon':n,t=s.count(a);return f'{G("Прикличте")} {n}{t}.'
  if d=='forge':n,t=s.count(a);return f'{G("Куйте")} {n}{t}.'
  if d=='potion':return f'Отримайте зілля {G(s.name("potions",a.get("potion")))}.'
  if d=='endTurn':return 'Завершіть хід.'
  return ''
 def many(s,L,sep=' '):return sep.join(t for t in (s.act(a) for a in L or []) if t)
 WHEN=dict(combatStart='На початку бою',turnStart='На початку ходу',turnEnd='Наприкінці ходу',roundEnd='Наприкінці ходу ворогів',cardPlayed='Коли граєте картку',attacked='Коли вас атакують',hpLost='Коли втрачаєте ОЗ',dealt='Коли завдаєте шкоди Атакою',kill='Коли ворог гине',blockGained='Коли отримуєте [gold]Блок[/gold]',draw='Коли витягуєте картку',exhaust='Коли картку [gold]спалено[/gold]',discard='Коли скидаєте картку',shuffle='Коли перемішуєте [gold]Добір[/gold]',potion='Коли використовуєте зілля',starsGained='Коли отримуєте зірки',starsSpent='Коли витрачаєте зірки',powerGiven='Коли накладаєте ефект',powerGot='Коли отримуєте ефект',victory='Після перемоги в бою',rest='Коли відпочиваєте біля багаття',pickup='Коли отримуєте цю реліквію')
 def rule(s,r):
  w=s.WHEN.get(r.get('when'),'');t=r.get('type');low=lambda x:x[:1].lower()+x[1:]
  if t in TYPES:w=w.replace('картку',TYPES[t].split('|')[0])
  if r.get('power') and r.get('when') in('powerGiven','powerGot'):w=w.replace('ефект',G(s.name('powers',r['power'])))
  if (r.get('every') or 0)>1:w=f'Кожного {r["every"]}-го разу, '+low(w)
  if r.get('mine'):w+=' у свій хід'
  if r.get('cond'):w+=f', якщо {s.cond(r["cond"])}'
  L=[]
  if r.get('perTurn'):L.append(f'не більше ніж {r["perTurn"]} {word(r["perTurn"],"раз|рази|разів")} за хід')
  if r.get('perCombat'):L.append(f'не більше ніж {r["perCombat"]} {word(r["perCombat"],"раз|рази|разів")} за бій')
  b=s.many(r.get('do'));return f'{w}: {low(b) or "…"}'+(f' ({", ".join(L)}).' if L else '')
 def mod(s,m):
  w=m.get('what');n=m.get('n') or 0;mul=m.get('op')=='mul';a=f'[blue]{abs(n)}[/blue]' if not(m.get('perAmount') and abs(n)==1) else s.amount()
  if m.get('perAmount') and abs(n)!=1:a+=f' × {s.amount()}'
  v=a+('%' if mul else '');more='більше' if n>=0 else 'менше';t=TYPES.get(m.get('type'),'').split('|');c=f'Якщо {s.cond(m["cond"])}, ' if m.get('cond') else ''
  x=dict(damage=f'{"ваші "+t[1] if t[0] else "ваші Атаки"} завдають на {v} {more} шкоди',hurt=f'ви отримуєте на {v} {more} шкоди від атак',block=f'ви отримуєте на {v} {more} [gold]Блоку[/gold]',energy=f'на початку ходу ви маєте на {v} {more} енергії',handDraw=f'на початку ходу ви витягуєте на {v} {more} карток',give=f'ви накладаєте на {v} {more} '+(G(s.name('powers',m['power'])) if m.get('power') else 'кожного ефекту'),cost=f'ваші {t[1] if t[0] else "картки"} коштують на {v} {more} енергії',keepBlock='[gold]Блок[/gold] не зникає на початку вашого ходу').get(w,'')
  x=c+x;return x[:1].upper()+x[1:]+'.'
 def item(s,kind,x):
  if kind in('cards','potions'):
   o=s.many(x.get('play'),'\n')
   if x.get('need'):o=f'Можна зіграти, лише якщо {s.cond(x["need"])}.\n'+o
   return o
  o=[s.rule(r) for r in x.get('rules',[])]+[s.mod(m) for m in x.get('mods',[])];f=x.get('fade')
  if kind=='powers' and f:o.append({'one':'Зменшується на 1','half':'Зменшується вдвічі','all':'Зникає'}[f]+(' на початку ходу.' if x.get('fadeAt')=='start' else ' наприкінці ходу.'))
  if kind=='powers' and x.get('debuff'): # the owner is somebody else
   for a,b in(('втратьте','втрачає'),('отримайте','отримує'),('завдайте','завдає'),('зціліться','зцілюється'),('Ваші Атаки','Атаки власника'),('Ви отримуєте','Власник отримує'),('Ви витягуєте','Власник витягує'),('Коли вас','Коли власника'),('у вас','у власника'),('ви маєте','власник має')):o=[t.replace(a,b) for t in o]
  return '\n'.join(o)
def describe(P,kind,x,G=None):return T(P,G).item(kind,x)
def texts(P,G=None):
 """fills every automatic description; -> tables of the game"""
 from store import slug
 t={k:{} for k in('cards','relics','powers','potions','characters','card_selection','ancients')};A,B=T(P,G),T(P,G,True)
 for k in('cards','relics','powers','potions'):
  for x in P[k]:
   i=slug(x['id']);d=A.item(k,x) if x.get('auto') else x.get('desc','');t[k][i+'.title']=x['name'];t[k][i+'.description']=d
   if k=='relics':t[k][i+'.flavor']=x.get('flavor') or ' '
   if k=='powers':t[k][i+'.smartDescription']=d;t[k][i+'.description']=B.item(k,x) if x.get('auto') else re.sub(r'\{Amount:plural\(ru\):([^|}]*)\|[^}]*\}',r'\1',d).replace('{Amount}','X')
 for k,E in (P.get('edits') or {}).items():
  if k=='heroes':
   for i,e in E.items():
    for a,b in(('name','title'),('description','description')):
     if e.get(a):t['characters'][f'{i}.{b}']=e[a]
   continue
  for i,e in E.items():
   if e.get('name'):t[k][i+'.title']=e['name']
   d=e.get('desc')
   if d is None and e.get('play') is not None:d=A.many(e['play'],'\n')
   if d is not None:
    t[k][i+'.description']=d
    if k=='powers':t[k][i+'.smartDescription']=d
   if e.get('flavor'):t[k][i+'.flavor']=e['flavor']
 t['card_selection']['HEROKIT_PICK']='Оберіть картку'
 H=P.get('hero')
 if H:
  i=slug(H['cls']);x=H['texts'];g=dict(Masculine=('він','його','його'),Feminine=('вона','її','її')).get(H.get('gender'),('вони','їх','їхнє'));n=P['name'];s=lambda v:f'[sine]{v}[/sine]'
  t['characters'].update({i+'.'+k:v for k,v in dict(title=n,shortTitle=n,titleObject=x.get('titleObject') or n,description=x.get('description') or n,bestiaryQuote=x.get('bestiaryQuote') or '...',bestiaryKillQuote=x.get('bestiaryKillQuote') or '...',cardsModifierTitle=f'Картки: {n}',cardsModifierDescription=f'Картки героя {n} тепер з’являтимуться в нагородах і крамницях.',eventDeathPrevention=x.get('eventDeathPrevention') or '...',unlockText='Доступний одразу.',pronounSubject=g[0],pronounObject=g[1],pronounPossessive=g[2],possessiveAdjective=g[2],goldMonologue=s(x.get('goldMonologue') or '...'),aromaPrinciple=s(x.get('aromaPrinciple') or '...')).items()})
  t['characters'][i+'.banter.alive.endTurnPing']=x.get('endTurnPing') or '...';t['characters'][i+'.banter.dead.endTurnPing']='...'
  if x.get('architect'):t['ancients'][f'THE_ARCHITECT.talk.{i}.0-0r.char']=x['architect']
 return {k:v for k,v in t.items() if v}
