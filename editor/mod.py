"""Project -> a mod of the game: package (.pck), library (.dll, a renamed copy of the kit) and manifest. No compiler is needed."""
import json,struct,hashlib,re,shutil,os,io,time
from pathlib import Path
from PIL import Image
import rig,art,text,store
from store import slug
KIT='HeroKit_template_name_that_the_editor_replaces'
P4=lambda *x:struct.pack('<'+'I'*len(x),*x)
class Pck:
 def __init__(s):s.f={}
 def put(s,k,d):
  if isinstance(d,str):d=d.encode()
  assert k not in s.f,k;s.f[k]=d
 def js(s,k,d):s.put(k,json.dumps(d,ensure_ascii=False,separators=(',',':')))
 def tex(s,path,q):
  b=q if isinstance(q,bytes) else store.png(q);w,h=Image.open(io.BytesIO(b)).size;d=b'PNG '+b;s.put(path,b'GST2'+P4(1,w,h,0,4294967295,0,0,0,1,w+h*65536,0,5,len(d))+d);return path
 def imp(s,n,path):s.put('images/'+n+'.png.import',f'[remap]\nimporter="texture"\ntype="CompressedTexture2D"\npath="res://{path}"\n')
 def atlas(s,n,path,z):s.put('images/atlases/'+n+'.tres',f'[gd_resource type="AtlasTexture" load_steps=2 format=3]\n[ext_resource type="CompressedTexture2D" path="res://{path}" id="1"]\n[resource]\natlas = ExtResource("1")\nregion = Rect2(0,0,{z},{z})\n')
 def write(s,file):
  with open(file,'wb') as o:
   o.write(b'GDPC'+P4(3,4,5,1,2,112,0)+bytes(80));ix=[]
   for k,d in s.f.items():ix.append((k,o.tell()-112,len(d),hashlib.md5(d).digest()));o.write(d);o.write(bytes(-len(d)%16))
   pos=o.tell();o.write(P4(len(ix)))
   for n,a,b,h in ix:n=n.encode();n+=bytes(-len(n)%4);o.write(P4(len(n))+n+struct.pack('<QQ',a,b)+h+P4(0))
   o.seek(32);o.write(struct.pack('<Q',pos))
def library(i):
 """the kit under the name of this mod: two mods of the editor can work side by side"""
 b=bytearray((store.SRC/'kit'/f'{KIT}.dll').read_bytes());new=('HK_'+i).encode();old=KIT.encode();assert len(new)<=len(old);at=b.find(old);n=0
 while at>=0:b[at:at+len(old)]=new+bytes(len(old)-len(new));n+=1;at=b.find(old,at+1)
 assert n,'Рушій редактора пошкоджено.'
 # own module id, or the runtime takes two copies for one library
 r=b.find(b'BSJB');v=struct.unpack_from('<I',b,r+12)[0];q=r+16+v;count=struct.unpack_from('<H',b,q+2)[0];q+=4
 for _ in range(count):
  off,_z=struct.unpack_from('<II',b,q);q+=8;e=b.index(0,q);name=bytes(b[q:e]).decode();q+=(e-q)//4*4+4
  if name=='#GUID':b[r+off:r+off+16]=hashlib.md5(new).digest()
 return bytes(b)
ITEM=dict(cards='id hero secret cost costUp costX star starUp starX type rarity target kw kwAdd kwDel tags mp anim play need glow',relics='id hero rarity rules mods',powers='id debuff single fade fadeAt form rules mods',potions='id hero rarity target play')
def problems(P,G=None):
 """what would break or spoil the game: (stops the build, text)"""
 o=[];G=G or {};own={k:{slug(x['id']) for x in P[k]} for k in store.KINDS};known={k:own[k]|{x['id'] for x in G.get(k,[])} for k in store.KINDS}
 def look(name,L):
  for a in art.acts(L):
   for f,k,w in(('power','powers','ефект'),('card','cards','картка'),('potion','potions','зілля'),('perPower','powers','ефект')):
    need=f in a or a.get('do')==dict(power='power',card='addCard',potion='potion').get(f)
    if need and not a.get(f) and not(f=='power' and a.get('do')=='losePower') and f!='perPower':o.append((True,f'«{name}»: у блоці не вибрано, що це за {w}.'))
    elif a.get(f) and G and a[f] not in known[k]:o.append((True,f'«{name}»: {w} {a[f]} не існує.'))
 for k in store.KINDS:
  for x in P[k]:
   look(x['name'],x.get('play'))
   for r in x.get('rules',[]):look(x['name'],r.get('do'))
   if k in('cards','potions') and not x.get('play'):o.append((False,f'«{x["name"]}» нічого не робить: немає жодного блока.'))
   if k in('relics','powers') and not x.get('rules') and not x.get('mods') and not x.get('form'):o.append((False,f'«{x["name"]}» нічого не робить: немає жодного правила.'))
 H=P.get('hero')
 if H:
  C=[c for c in P['cards'] if not c.get('hero') and not c.get('secret') and not c.get('mp') and c['rarity'] in('Common','Uncommon','Rare')];n=lambda **q:sum(all(c[k]==v for k,v in q.items()) for c in C)
  for t,m,w in(('Attack',3,'Атаки'),('Skill',3,'Навички'),('Power',2,'Таланти')):
   if n(type=t)<m:o.append((True,f'Крамниці потрібні щонайменше {m} {w} у нагородах, а є {n(type=t)}.'))
  for r,w in(('Common','звичайних'),('Uncommon','незвичайних'),('Rare','рідкісних')):
   if n(rarity=r)<3:o.append((True,f'Для нагород потрібно щонайменше 3 картки {w}, а є {n(rarity=r)}.'))
  if not sum(d['n'] for d in H['deck']):o.append((True,'Стартова колода порожня.'))
  for d in H['deck']:
   if d['id'] not in known['cards'] and G:o.append((True,f'У стартовій колоді немає картки {d["id"]}.'))
  if not H['relics']:o.append((False,'У героя немає стартової реліквії.'))
  if not (store.box(P['id'])/'rig.json').exists():o.append((True,'Немає фігури героя: додай малюнок у вкладці «Фігура».'))
 return o
def scene(p,path,s):p.put('scenes/'+path+'.tscn','[gd_scene load_steps=3 format=3]\n'+s)
def build(i,export=False):
 """-> folder with the ready mod"""
 p=Pck()
 if export:P=dict(id=i,name='Hero Studio',author='',version='1.0.0',description='');K=dict(export=True);H=None
 else:
  P=store.check(store.project(i));G=store.read(store.GAMEDATA/'game.json');bad=[t for stop,t in problems(P,G) if stop];assert not bad,'\n'.join(bad[:8]);H=P.get('hero');K={k:[{f:x[f] for f in ITEM[k].split() if x.get(f) not in(None,'',[],{},False)} for x in P[k]] for k in store.KINDS}
  for lang in('eng','rus'):
   for n,t in text.texts(P,G).items():p.js(f'{i}/localization/{lang}/{n}.json',t)
  E={k:{n:{f:v for f,v in e.items() if f not in('name','desc','flavor','description')} for n,e in D.items()} for k,D in (P.get('edits') or {}).items()}
  for k,D in E.items():
   for n,e in D.items():
    if e.get('art') and k in store.KINDS:p.tex(f'{i}/art/{n}.ctex',store.picture(i,k,n,P,dict(id=n)))
  K['edits']=E;fig=store.figure(i) if H else None
  for c in P['cards']:p.tex(f'{i}/art/{c["id"]}.ctex',store.picture(i,'cards',c['id'],P,c))
  for k,one in(('powers','power'),('relics','relic'),('potions','potion')):
   for x in P[k]:
    n=slug(x['id']).lower();q=store.picture(i,k,x['id'],P,x);path=p.tex(f'{i}/{one}/{n}.ctex',q);p.atlas(f'{one}_atlas.sprites/{n}',path,256);p.imp({'power':'powers/','relic':'relics/','potion':'potions/large/'}[one]+n,path)
    if one!='power':p.atlas(f'{one}_outline_atlas.sprites/{n}',p.tex(f'{i}/{one}/o_{n}.ctex',art.outline(q)),256)
  for s in store.sounds(i):p.put(f'{i}/sfx/{s["name"]}.pcm',store.sound_file(i,s['name']).read_bytes())
 if H:
  d=store.box(i);R=store.read(d/'rig.json');png,size,J,C=rig.build(R,d/'img');low=slug(H['cls']).lower();K['clips']=C;K['hero']=dict({k:v for k,v in H.items() if k!='texts'},id=slug(H['cls']))
  face={k:store.picture(i,'hero',k,P) for k in('select','portrait','icon')};T={k:p.tex(f'{i}/tex/{k}.ctex',q) for k,q in dict(face,locked=art.locked(face['portrait']),outline=art.outline(face['icon'],5),marker=art.inside(face['icon'],(49,64),0)).items()}
  for k,v in {'ui/top_panel/character_icon_'+low:'icon','ui/top_panel/character_icon_'+low+'_outline':'outline','packed/character_select/char_select_'+low:'portrait','packed/character_select/char_select_'+low+'_locked':'locked','packed/map/icons/map_marker_'+low:'marker'}.items():p.imp(k,T[v])
  S=H.get('select') or {};fg=f'''[node name="Figure" type="SpineSprite" parent="."]
skeleton_data_res = ExtResource("2")
position = Vector2({float(S.get('x',1230))},{float(S.get('y',960))})
scale = Vector2({float(S.get('k',1.35))},{float(S.get('k',1.35))})
''' if S.get('show') else ''
  for path,image,mode,extra in(('screens/char_select/char_select_bg_'+low,'select',6,fg),('ui/character_icons/'+low+'_icon','icon',5,'')):
   scene(p,path,f'[ext_resource type="CompressedTexture2D" path="res://{T[image]}" id="1"]\n'+(f'[ext_resource type="SpineSkeletonDataResource" path="res://{i}/spine/body.tres" id="2"]\n' if extra else '')+f'''[node name="Hero" type="TextureRect"]
anchors_preset = 15
anchor_right = 1.0
anchor_bottom = 1.0
mouse_filter = 2
texture = ExtResource("1")
expand_mode = 1
stretch_mode = {mode}
'''+extra)
  k=float(H.get('scale',.48));hh=round(540*k)
  scene(p,'creature_visuals/'+low,f'''[ext_resource type="Script" path="res://src/Core/Nodes/Combat/NCreatureVisuals.cs" id="1"]
[ext_resource type="SpineSkeletonDataResource" path="res://{i}/spine/body.tres" id="2"]
[node name="Hero" type="Node2D"]
script = ExtResource("1")
[node name="Visuals" type="SpineSprite" parent="."]
unique_name_in_owner = true
skeleton_data_res = ExtResource("2")
scale = Vector2({k},{k})
[node name="Bounds" type="Control" parent="."]
unique_name_in_owner = true
offset_left = -110.0
offset_top = -{hh+16}.0
offset_right = 110.0
mouse_filter = 2
[node name="IntentPos" type="Marker2D" parent="."]
unique_name_in_owner = true
position = Vector2(0,-{hh+46})
[node name="CenterPos" type="Marker2D" parent="."]
unique_name_in_owner = true
position = Vector2(0,-{hh//2+10})
[node name="FormVfx" type="Control" parent="."]
unique_name_in_owner = true
mouse_filter = 2
''')
  p.imp(f'{i}/body',p.tex(f'{i}/spine/body.ctex',png));p.js(f'{i}/spine/body.spatlas',dict(atlas_data='body.png\nsize:%d,%d\nfilter:Linear,Linear\nbody\nbounds:0,0,%d,%d\n'%(size*2),normal_texture_prefix='n',source_path=f'res://images/{i}/body.atlas',specular_texture_prefix='s'));p.put(f'{i}/spine/body.spjson',J)
  mix=[(a,'idle_loop'+s,.14) for a in C if not a.endswith('_loop') and not a.endswith('_loop_b') and a!='die' and a!='die_b' for s in(('_b',) if a.endswith('_b') or a=='enter' else ('',)) if 'idle_loop'+s in C]+[('idle_loop'+s,'hurt'+s,.04) for s in('','_b') if 'hurt'+s in C]
  p.put(f'{i}/spine/body.tres',f'[gd_resource type="SpineSkeletonDataResource" load_steps={len(mix)+3} format=3]\n[ext_resource type="SpineAtlasResource" path="res://{i}/spine/body.spatlas" id="1"]\n[ext_resource type="SpineSkeletonFileResource" path="res://{i}/spine/body.spjson" id="2"]\n'+''.join(f'[sub_resource type="SpineAnimationMix" id="m{j}"]\nfrom = "{a}"\nto = "{b}"\nmix = {t}\n' for j,(a,b,t) in enumerate(mix))+'[resource]\natlas_res = ExtResource("1")\nskeleton_file_res = ExtResource("2")\ndefault_mix = 0.08\nanimation_mixes = ['+','.join(f'SubResource("m{j}")' for j in range(len(mix)))+']\n')
  FX={n:[e for e in L if not e.get('off')] for n,L in (R.get('fx') or {}).items()};p.js(f'{i}/fx.json',FX);used={e.get('img') for L in FX.values() for e in L if e['k']=='image' and e.get('img')}
  for f in sorted((store.SRC/'assets/fx').glob('*.png')):p.tex(f'{i}/tex/fx_{f.stem}.ctex',f.read_bytes())
  for n in used:
   f=d/'img'/n;assert re.fullmatch(r'[\w\-]+\.png',n) and f.exists(),f'Немає малюнка ефекту {n}';p.tex(f'{i}/tex/fx_own_{f.stem}.ctex',f.read_bytes())
  if used:p.f[f'{i}/fx.json']=json.dumps({n:[dict(e,img=e['img'][:-4]) if e['k']=='image' and e.get('img') else e for e in L if e['k']!='image' or e.get('img')] for n,L in FX.items()}).encode()
 p.js(f'{i}/kit.json',K);O=store.BUILDS/i
 if O.exists():shutil.rmtree(O)
 O.mkdir(parents=True);p.write(O/f'{i}.pck');(O/f'{i}.dll').write_bytes(library(i))
 (O/f'{i}.json').write_text(json.dumps(dict(id=i,name=P['name'],author=P['author'] or 'Hero Studio',version=P['version'],description=P['description'],has_dll=True,has_pck=True,affects_gameplay=not export,min_game_version='0.115.0'),ensure_ascii=False),encoding='utf8');return O
def is_kit(f):
 try:return b'HeroKitContent' in f.read_bytes() or 'HeroKitContent.'.encode('utf-16le') in f.read_bytes()
 except OSError:return False
def install(i,export=False):
 g=store.need_game();store.closed();O=build(i,export);D=g/'mods'/i
 if D.exists():assert is_kit(D/f'{i}.dll') or not list(D.iterdir()),f'У грі є чужий мод «{i}». Редактор його не чіпає.'
 D.mkdir(parents=True,exist_ok=True)
 for e in('dll','pck','json'):shutil.copy2(O/f'{i}.{e}',D/f'{i}.{e}');assert (D/f'{i}.{e}').stat().st_size==(O/f'{i}.{e}').stat().st_size
 return D
def uninstall(i):
 g=store.need_game();store.closed();D=g/'mods'/store.safe(i)
 if not D.exists():return
 assert is_kit(D/f'{i}.dll'),'Це не мод редактора.'
 for e in('dll','pck','json'):(D/f'{i}.{e}').unlink(missing_ok=True)
 if not list(D.iterdir()):D.rmdir()
