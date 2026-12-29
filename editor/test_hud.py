"""python test_hud.py <folder of a mod with an interface description> : the interface editor's files, in a temporary folder, no game needed."""
import os,sys,tempfile,json,shutil,io,zipfile
from pathlib import Path
T=Path(tempfile.mkdtemp());os.environ['HEROSTUDIO_HOME']=str(T/'home');G=T/'game';(G/'mods').mkdir(parents=True);(G/'SlayTheSpire2.exe').write_bytes(b'');os.environ['HEROSTUDIO_GAME']=str(G)
import store,studio,hud,foreign
from PIL import Image
def fails(f,*a):
 try:f(*a)
 except AssertionError:return True
 return False
def main(src):
 h=Path(src).name;D=G/'mods'/h;D.mkdir()
 for f in Path(src).iterdir():
  if f.is_file() and f.suffix in('.dll','.pck','.json'):shutil.copy2(f,D/f.name)
 studio.point();before={f.name:f.read_bytes() for f in D.iterdir()};d=hud.need(h);veins=d['engine']=='blood-1';ring=d['engine']!='gauge-1';R=dict(hud.rows(d));B1,PIC,NUM,BODY,SPEED,GONE,LOST=('blood','drop','count','gold','a.swirl.speed','aura','aura') if veins else ('chain','link','count','ring','a.smoke.speed','echo','echo') if ring else ('dial','round','steam','body','a.sway.speed','stay1','plate');BX,BY=B1+'.x',B1+'.y';LOW=('count.line',0) if ring else ('round.count',1);E=dict(format=1,values={},pics={},added=[],removed=[])
 assert next(o for o in studio.others() if o['id']==h)['hud'];assert hud.data(h)['doc']['values']=={} and hud.data(h)['status']=='author'
 for k,p in R.items():assert 'color' in p or p['min']<=p['def']<=p['max'],k
 # reading: limits, unknown names, wrong kinds, other versions
 c=lambda **v:hud.clean(d,dict(E,values=v['v']))
 assert c(v={BX:1e9})[0]['values']=={BX:900} and c(v={LOW[0]:-3})[0]['values']=={LOW[0]:LOW[1]};assert c(v={BX:d_(R,BX)})==(dict(format=1,hero=d['hero'],values={},pics={},added=[],removed=[]),0)
 for v in('1',None,True,float('nan'),float('inf'),[],{}):assert c(v={BX:v})[0]['values']=={} and c(v={BX:v})[1]==1,v
 assert c(v={'nope':1,NUM+'.color':'12345'})[1]==2 and c(v={NUM+'.color':'00ff00'})[0]['values']=={NUM+'.color':'00FF00'}
 assert fails(hud.clean,d,dict(E,format=2)) and fails(hud.clean,d,dict(E,hero='Other')) and fails(hud.clean,d,[])
 # pictures
 im=Image.new('RGBA',(3000,1500));im.paste((255,0,0,255),(10,10,2000,1400));p=hud.picture(h,store.png(im));assert max(p['w'],p['h'])==hud.SIDE and not p['opaque'];assert fails(hud.picture,h,b'no') and fails(hud.picture,h,store.png(Image.new('RGBA',(9,9))))
 for i in hud.pics(d):assert Image.open(io.BytesIO(hud.author(h,i))).width>4
 assert fails(hud.author,h,'nope') and fails(hud.own,h,'../x') and fails(hud.folder,'..')
 # saving, a copy before every write, a broken file
 A=dict(E,values={BX:180,SPEED:.4},pics={PIC:p['id']});hud.save(h,A);hud.save(h,A);B=hud.box(h);assert not (B/'backups').exists();hud.save(h,dict(E,values={BX:10}));assert json.loads(next((B/'backups').glob('*current.json')).read_text(encoding='utf8'))['values'][BX]==180
 (B/'current.json').write_text('{"form',encoding='utf8');assert hud.data(h)['doc']['values']=={} and list(B.glob('broken-*'));hud.save(h,A)
 (B/'current.json').write_text(json.dumps(dict(A,pics={PIC:'0'*20})),encoding='utf8');assert hud.data(h)['doc']['pics']=={};hud.save(h,A)
 # variants
 assert list(hud.variant(h,'  Мій   вигляд ',A))==['Мій вигляд'] and fails(hud.variant,h,' ',A);assert hud.data(h)['variants']['Мій вигляд']['values']==A['values'];assert hud.variant(h,'Мій вигляд')=={} and any('variants' in f.name for f in (B/'backups').iterdir())
 # the game: put in, changed, taken out; the mod's own files stay as they are
 X=hud.apply(h,A);assert hud.status(h,X)=='same';g=json.loads((D/'interface.hud').read_text(encoding='utf8'));assert g['values']==A['values'] and g['pics']==[PIC] and Image.open(D/f'interface/{PIC}.png').width==hud.SIDE
 Y=hud.apply(h,dict(E,values={BX:50}));assert not (D/'interface').exists() and list((B/'from-game').rglob(PIC+'.png')) and hud.status(h,X)=='other' and hud.status(h,Y)=='same'
 hud.put_away(h);assert not (D/'interface.hud').exists() and hud.status(h,Y)=='author';hud.apply(h,A);hud.apply(h,E);assert not (D/'interface.hud').exists();assert {f.name:f.read_bytes() for f in D.iterdir()}==before
 # to a file and back
 b=hud.export(h,A);r=hud.unpack(h,b);assert r['doc']['values']==A['values'] and r['doc']['pics']==A['pics'] and not r['dropped'],r
 assert hud.unpack(h,json.dumps(dict(format=1,values={'x':1,BY:-70})).encode())==dict(doc=dict(format=1,hero=d['hero'],values={BY:-70},pics={},added=[],removed=[]),dropped=1)
 for bad in(b'',b'PK12',b'[]',b'{}',b.replace(b'interface.hud',b'interface.hux')):assert fails(hud.unpack,h,bad),bad[:20]
 q=io.BytesIO()
 with zipfile.ZipFile(q,'w') as z:z.writestr('interface.hud',json.dumps(dict(format=1,values={},pics=[PIC,'../../x'])));z.writestr('interface/../../evil.png',store.png(im));z.writestr(f'interface/{PIC}.png',b'broken')
 assert fails(hud.unpack,h,q.getvalue()) and not list(T.rglob('evil*'))
 # elements of one's own, author's elements taken out
 M=dict(E,values={'u1.x':5,'u1.w':1e6,'u2.value':4,'u9.x':1,'u1.nope':2},pics={'u1':p['id'],'u2':p['id']},removed=[GONE,'nope',GONE],added=[dict(id='u1',kind='pic',on=B1,name='А'*99),dict(id='u2',kind='text',text='Тиск\n#'),dict(id='u2',kind='pic'),dict(id='x1',kind='pic'),dict(id='u3',kind='zz'),dict(id='u4',kind='pic',on='nope'),7,dict(id='u5',kind='text',on='energy') if ring else dict(id='u5',kind='hose',on='rack',to='tank'),dict(id='u6',kind='pic',like=BODY)])
 X,bad=hud.clean(d,M);assert [a['id'] for a in X['added']]==['u1','u2','u5','u6'] and len(X['added'][0]['name'])==40 and X['added'][1]['text']=='Тиск#' and X['removed']==[GONE] and X['values']=={'u1.x':5,'u1.w':500,'u2.value':4} and list(X['pics'])==['u1'] and bad==5+2+2+1,(X,bad);assert hud.clean(d,X)==(X,0)
 assert len(hud.clean(d,dict(E,added=[dict(id=f'u{i}',kind='text') for i in range(1,60)]))[0]['added'])==d['add']['max'];Z=hud.apply(h,X);g=json.loads((D/'interface.hud').read_text(encoding='utf8'));assert g['added']==X['added'] and g['removed']==[GONE] and (D/'interface/u1.png').exists() and hud.status(h,Z)=='same' and hud.data(h)['doc']==Z
 r=hud.unpack(h,hud.export(h,X));assert r['doc']==X and not r['dropped'];hud.apply(h,E);assert not (D/'interface.hud').exists()
 old={k:v for k,v in d.items() if k!='add'};assert hud.clean(old,X)[0]['added']==[] and hud.clean(old,X)[0]['removed']==[] # a mod that cannot draw them
 # what is new in the mod and what has gone from it
 (B/'seen.json').unlink();hud.save(h,A);r=hud.data(h);assert set(r['fresh'])=={x['id'] for x in d['items'] if x['kind']=='stay'} and r['lost']==[]
 if not ring:hud.looked(h,r['fresh'][0]);assert hud.data(h)['fresh']==r['fresh'][1:]
 V=json.loads(json.dumps(d));V['items']=[x for x in V['items'] if x['id']!=LOST]+[dict(V['items'][-1],id='extra',name='Нове')];new,lost=hud.fresh(h,V);assert new[-1]=='extra' and lost==[next(x['name'] for x in d['items'] if x['id']==LOST)] and list(B.glob('before-*.json'));assert hud.fresh(h,V)==(new,[])
 # a mod without a description
 (G/'mods/Plain').mkdir();assert not hud.has('Plain') and fails(hud.need,'Plain')
 print('OK',len(R),'values',h)
d_=lambda R,k:R[k]['def']
if __name__=='__main__':
 try:main(sys.argv[1])
 finally:shutil.rmtree(T,ignore_errors=True)
