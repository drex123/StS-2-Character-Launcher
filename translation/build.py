"""Puts a Ukrainian translation into the launcher's repository.
python translation/build.py <folder or zip> --version 1.5.0 [--game "<game folder>"] [--check] [--draft <folder>]

The folder or zip holds flat tables {"KEY": "text"} named like the game's own: cards.json, relics.json... at any depth.
Only the changed files or keys may be given: the rest is taken from the present translation/ukrainian.zip.
Our font mod (launcher/ukrainian-mod, build it first) goes with the "Заміна" way; a mod UkrainianType in the source, which does the same, is left out. LICENSE.txt is translation/LICENSE.txt.
Texts that another version of the game has different lie in builds/<from>-<below>/texts/*.json, see launcher/Builds.cs: only those keys. --stable "<folder of that game>" compares them with its English texts.
The launcher can only add to texts/, so these hold just what both games know. What the regular game lacks goes to builds/<newest game>/texts/: one unknown key can break it, as the merchant's "blitzFinishedLines" did in 1.9.3.
For that the "game" in translation.json is written with a "v": without it the launcher takes texts/ alone for the newest game. A text for a version that does not know its key is an error. The source may still be given whole, as before.
Errors stop the work; warnings do not. --check only looks. --draft writes somewhere else than the repository.
The English texts are read from the installed game for comparison and are not stored."""
import sys,json,re,io,zipfile,hashlib,argparse,collections
from pathlib import Path
HERE=Path(__file__).resolve().parent;REPO=HERE.parent;sys.path.insert(0,str(REPO/'editor'))
AUTHOR='mikroarhitektura (CC BY 4.0), зі змінами';LINK='https://github.com/mikroarhitektura/sts2-ukrainian-localization'
UA='АБВГҐДЕЄЖЗИІЇЙКЛМНОПРСТУФХЦЧШЩЬЮЯабвгґдеєжзиіїйклмнопрстуфхцчшщьюя’ʼ\'«»„“”–—…№×á'
def strict(pairs):
 d={}
 for k,v in pairs:
  if k in d:raise ValueError(f'ключ «{k}» двічі')
  d[k]=v
 return d
def table(b):
 d=json.loads(b.decode('utf-8-sig'),object_pairs_hook=strict)
 if not isinstance(d,dict) or not all(isinstance(v,str) for v in d.values()):raise ValueError('має бути простий список «ключ»: «текст»')
 return d
def files(src):
 """name inside -> bytes"""
 src=Path(src)
 if src.is_dir():return {p.relative_to(src).as_posix():p.read_bytes() for p in src.rglob('*') if p.is_file()}
 with zipfile.ZipFile(src) as z:return {n.filename.replace('\\','/'):z.read(n) for n in z.infolist() if not n.is_dir()}
def split(F):
 T,M,L,bad={},{},None,[]
 B=split.builds={}
 for n,b in sorted(F.items()):
  m=re.search(r'(?:^|/)mods/([\w.\-]+)/(.+)$',n);s=n.rsplit('/',1)[-1]
  if '..' in n.split('/'):bad.append(f'{n}: недозволений шлях');continue
  o=re.search(r'(?:^|/)builds/([\d.]+(?:-[\d.]+)?)/(?:texts/)?(\w+)\.json$',n)
  if o:
   try:B.setdefault(o[1],{})[o[2]]=table(b)
   except Exception as e:bad.append(f'{n}: файл пошкоджено, {e}')
  elif m:M[f'{m[1]}/{m[2]}']=b
  elif s.lower() in('license.txt','license.md'):L=b
  elif s.endswith('.json') and s not in('translation.json','manifest.json'):
   if s[:-5] in T:bad.append(f'{n}: таблиця {s} трапляється двічі');continue
   try:T[s[:-5]]=table(b)
   except Exception as e:bad.append(f'{n}: файл пошкоджено, {e}')
 return T,M,L,bad
def game(folder,lang):
 import foreign
 p=Path(folder)/'SlayTheSpire2.pck';ix=foreign.pck(p);ix=ix if isinstance(ix,dict) else ix[0]
 out={}
 for n in ix:
  m=re.fullmatch(rf'(?:res://)?localization/{lang}/(\w+)\.json',n)
  if m:out[m[1]]=table(foreign.get(p,ix,n))
 if not out:raise SystemExit('Не знайшов англійських текстів у грі.')
 return out
def parts(s):
 """(names of the values, tags, forms of the plurals, problem)"""
 V,P,st,prob=set(),[],[],''
 for i,c in enumerate(s):
  if i and s[i-1]=='\\':continue
  if c=='{':st.append(i)
  elif c=='}':
   if not st:prob='зайва дужка }';break
   a=st.pop();x=s[a+1:i];n=re.match(r'[\w.]*',x)[0]
   if n:V.add(n)
   m=re.match(r'[\w.]*:plural(?:\((\w+)\))?:',x)
   if m:
    d=0;k=1
    for c2 in x[m.end():]:d+=(c2=='{')-(c2=='}');k+=c2=='|' and d==0
    P.append((m[1],k))
 if st and not prob:prob='не закрито дужку {'
 bare=re.sub(r'\{[^{}]*\}','',s);T=collections.Counter(re.findall(r'\[(/?[a-zA-Z_]+)(?:[ =][^\]]*)?\]',bare));return V,T,P,prob
def check(T,E,near=()):
 """near: other languages of the game drawn with the same fonts"""
 err,warn=[],[];known={g for t in E.values() for v in t.values() for g in parts(v)[1]};letters=set(UA)|{c for X in(E,*near) for t in X.values() for v in t.values() for c in v}|set(map(chr,range(32,127)))|{'\n'}
 for t in sorted(T):
  if t not in E:warn.append(f'{t}: такої таблиці в грі немає');continue
  for k,v in T[t].items():
   at=f'{t}/{k}';e=E[t].get(k)
   if e is None:
    if not k.startswith('EXTENSION.'):warn.append(f'{at}: такого ключа в грі немає')
    continue
   if not v.strip() and e.strip():err.append(f'{at}: порожній текст');continue
   V,G,P,p=parts(v);V0,G0,_,p0=parts(e)
   if p and not p0:err.append(f'{at}: {p}')
   if V-V0:err.append(f'{at}: невідомі значення {{{", ".join(sorted(V-V0))}}}')
   if V0-V:warn.append(f'{at}: немає значень {{{", ".join(sorted(V0-V))}}}')
   for g in set(G)-known:err.append(f'{at}: гра не знає тега [{g}]')
   for g in {x.strip('/') for x in G}:
    if G[g]!=G['/'+g] and G0[g]==G0['/'+g]:err.append(f'{at}: тег [{g}] не закрито або закрито двічі')
   for lang,n in P:
    if lang=='ru' and n!=3 or lang=='en' and n!=2 or lang is None and n not in(2,3,4):err.append(f'{at}: форм множини {n}, треба {3 if lang=="ru" else 2}')
   odd={c for c in v if c not in letters and not 0xE000<=ord(c)<=0xF8FF}
   if odd:warn.append(f'{at}: можливо, шрифт не має знаків {" ".join(sorted(odd))}')
   if re.search('[ыэъёЫЭЪЁ]',v):warn.append(f'{at}: російські літери')
 miss=[f'{t}/{k}' for t in E for k in E[t] if k not in T.get(t,{})]
 return err,warn,miss
def foreign_keys(name,T,E):
 """texts the game has no key for: it may pick its lines by the beginning of a key and stop at one it does not know"""
 return [f'{name}: зайвий ключ {t}/{k}, у цій версії гри його немає' for t in sorted(T) for k in T[t] if k not in E.get(t,()) and not k.startswith('EXTENSION.')]
def main():
 a=argparse.ArgumentParser(description=__doc__,formatter_class=argparse.RawDescriptionHelpFormatter);a.add_argument('source');a.add_argument('--version');a.add_argument('--game',default=r'H:\SteamLibrary\steamapps\common\Slay the Spire 2');a.add_argument('--stable');a.add_argument('--check',action='store_true');a.add_argument('--draft');a=a.parse_args()
 out=Path(a.draft) if a.draft else REPO;old=(out if a.draft else REPO)/'translation/ukrainian.zip'
 T,M,L,bad=split(files(a.source));own=split.builds
 for r in [r for r in own if '-' not in r]: # the newest game's own part: one whole table to work with, divided again at the end
  for t,x in own.pop(r).items():T.setdefault(t,{}).update(x)
 split.builds={};B=split(files(old))[:3] if old.exists() else ({},{},None);before=split.builds
 late={(t,k) for r in before if '-' not in r for t in before[r] for k in before[r][t]}
 whole=bool(before) and not any('-' not in r for r in before)
 for r in {*own,*before}:own[r]={t:{**before.get(r,{}).get(t,{}),**own.get(r,{}).get(t,{})} for t in {*before.get(r,{}),*own.get(r,{})}}
 stale=[f'{r}: {t}/{k}' for r in own for t in own[r] for k,v in own[r][t].items() if T.get(t,{}).get(k,B[0].get(t,{}).get(k))!=B[0].get(t,{}).get(k) and before.get(r,{}).get(t,{}).get(k)==v]
 for r in [r for r in own if '-' not in r]:
  for t,x in own.pop(r).items():B[0].setdefault(t,{}).update(x)
 common={(t,k) for t in B[0] for k in B[0][t]}-late
 given=sum(map(len,T.values()))+sum(len(x) for r in own.values() for x in r.values());changed=sum(B[0].get(t,{}).get(k)!=v for t in T for k,v in T[t].items())
 for t in B[0]:T[t]={**B[0][t],**T.get(t,{})}
 for k in [k for k,v in T.get('rich_presence',{}).items() if '{#%' in v]:del T['rich_presence'][k] # the game's check of replaced texts does not know Steam's own signs and shows an error at every start
 M={n:x for n,x in M.items() if not n.startswith('UkrainianType/')};L=(HERE/'LICENSE.txt').read_bytes();font=REPO/'launcher/ukrainian-mod'
 for n,p in(('.dll',font/'bin/UkrainianFont.dll'),('.json',font/'UkrainianFont.json')):M['UkrainianFont/UkrainianFont'+n]=p.read_bytes()
 M['UkrainianFont/LICENSE.txt']=(font/'fonts/LICENSE.txt').read_bytes();E=game(a.game,'eng');err,warn,miss=check(T,E,[game(a.game,l) for l in('rus','pol')]);err=bad+err
 err+=foreign_keys('гра',T,E);keep=lambda t,k:(t,k) in common
 if a.stable:
  E2=game(a.stable,'eng');v2=json.loads((Path(a.stable)/'release_info.json').read_text(encoding='utf8'))['version'].lstrip('v')
  keep=lambda t,k:k in E2.get(t,())
  for r in own:
   V={t:{**{k:v for k,v in T.get(t,{}).items() if keep(t,k)},**own[r].get(t,{})} for t in {*T,*own[r]}};err+=foreign_keys(f'{r} ({v2})',V,E2)
   e2,_,m2=check(V,E2,[game(a.stable,l) for l in('rus','pol')]);err+=[f'{r} ({v2}): {x}' for x in e2];print(f'{r}, гра {v2}: своїх текстів {sum(map(len,own[r].values()))}, без перекладу {len(m2)}');[print('  '+x) for x in m2]
 elif own:
  print('Тексти для іншої версії гри не перевірено: немає --stable. Нові ключі вважаю невідомими їй.')
  if whole:err.append('тексти ще не поділено між версіями гри, додай --stable')
 if stale:print('Загальний текст змінено, а окремий для іншої версії гри ні, переглянь його:');[print('  '+x) for x in stale]
 g=json.loads((Path(a.game)/'release_info.json').read_text(encoding='utf8'))['version'].lstrip('v');total=sum(map(len,E.values()))
 for name,l in(('ПОМИЛКИ',err),('Попередження',warn),('Немає перекладу (буде англійською або російською)',miss)):
  print(f'{name}: {len(l)}');[print('  '+x) for x in l[:200]]
 print(f'У файлі {given} текстів, з них нових або змінених {changed}. Перекладено {total-len(miss)} із {total} для гри {g}.')
 if err or not given:print('Нічого не записано.');return 1
 if a.check:return 0
 if not a.version or not re.fullmatch(r'\d+(\.\d+){1,2}',a.version):print('Додай --version, наприклад 1.5.0');return 1
 z=io.BytesIO()
 with zipfile.ZipFile(z,'w',zipfile.ZIP_DEFLATED,compresslevel=9) as f:
  def put(n,b):i=zipfile.ZipInfo(n,(2026,1,1,0,0,0));i.compress_type=zipfile.ZIP_DEFLATED;f.writestr(i,b)
  if own:newest={t:x for t in T if (x:={k:v for k,v in T[t].items() if not keep(t,k)})}
  else:newest={}
  if newest:own[g]=newest
  for t in sorted(T):put(f'texts/{t}.json',json.dumps({k:v for k,v in T[t].items() if k not in newest.get(t,())},ensure_ascii=False,indent=1))
  for r in sorted(own):
   for t in sorted(own[r]):put(f'builds/{r}/texts/{t}.json',json.dumps(own[r][t],ensure_ascii=False,indent=1))
  for n in sorted(M):put('mods/'+n,M[n])
  if L:put('LICENSE.txt',L)
 b=z.getvalue();(out/'translation').mkdir(parents=True,exist_ok=True);(out/'translation/ukrainian.zip').write_bytes(b)
 (out/'translation.json').write_text(json.dumps(dict(format=1,version=a.version,game='v'+g if newest else g,file='translation/ukrainian.zip',sha256=hashlib.sha256(b).hexdigest(),size=len(b),author=AUTHOR,link=LINK),ensure_ascii=False,indent=2)+'\n',encoding='utf8',newline='\n')
 if newest:print(f'Лише для гри {g}: {sum(map(len,newest.values()))} текстів, '+', '.join(f'{t} {len(newest[t])}' for t in sorted(newest)))
 print(f'Записано переклад {a.version}: {len(b)//1024} КБ, {out/"translation"/"ukrainian.zip"}');return 0
if __name__=='__main__':sys.stdout.reconfigure(encoding='utf-8');sys.exit(main())
