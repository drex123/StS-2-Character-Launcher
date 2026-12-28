"""python test_figure.py <folder of a mod with a Spine figure> : adding, deleting and a new version of the mod, in a temporary folder, no game needed."""
import os,sys,tempfile,json,shutil,copy
from pathlib import Path
T=Path(tempfile.mkdtemp());os.environ['HEROSTUDIO_HOME']=str(T/'home');G=T/'game';(G/'mods').mkdir(parents=True);(G/'SlayTheSpire2.exe').write_bytes(b'');os.environ['HEROSTUDIO_GAME']=str(G)
import studio,foreign as F
from PIL import Image
def part(n,img,bones,M,**k):return dict(name=n,slot=n,att=n,own=True,label='Моя',img=img,M=M,tint=[1,1,1],bones=bones,soft=.8,show=True,**k)
def main(src):
 i=Path(src).name;D=G/'mods'/i;D.mkdir()
 for f in Path(src).iterdir():
  if f.is_file() and f.suffix in('.dll','.pck','.json'):shutil.copy2(f,D/f.name)
 studio.point();h=F.hero(i);assert h['kind']=='spine';d=F.load(h);P=d['project'];assert not d['extra']['updated'] and d['extra']['fresh']==[];N=[p['name'] for p in P['forms']['a']['parts']];J=d['extra']['raw'];many=[n.split('|')[0] for n in N];one=next(n for i,n in enumerate(N) if i>11 and many.count(many[i])==1);pk=next(D.glob('*.pck'));first=pk.read_bytes()
 # the user's own part goes into the texture and the skeleton; the author's files come back whole
 I=F.box(i)/'img';Image.new('RGBA',(300,500),(200,30,30,255)).save(I/'own1.png');A=P['forms']['a'];root=A['bones'][1]['name'];A['parts'].insert(3,part('studio_extra1','own1.png',[root],[.4,0,5,0,.4,-300]));B=copy.deepcopy(J);B['slots'].insert(3,dict(name='studio_extra1',bone=root,attachment='studio_extra1'));(B['skins'][0]['attachments'] if isinstance(B['skins'],list) else B['skins']['default'])['studio_extra1']={'studio_extra1':dict(type='mesh',path='studio_extra1',uvs=[0,0,1,0,1,1,0,1],triangles=[0,1,2,0,2,3],vertices=[1,1,0,0,1,1,1,9,0,1,1,1,9,9,1,1,1,0,9,1],hull=4)}
 for _ in range(2):F.install(h,dict(project=P,skeleton=B)) # twice: always from the author's files
 J2,at,page,_,_=F.load_spine(h,(D,None));R=F.atlas(at);pg=next(iter(R));r=R[pg]['studio_extra1'];im=page(pg);assert (r['w'],r['h'])==(156,260) and im.getpixel((r['x']+5,r['y']+5))==(200,30,30,255) and im.size==tuple(map(int,at.split('size:')[1].split('\n')[0].split(',')))
 _,at0,page0,_,_=F.load_spine(h);q=page0(pg);assert im.crop((0,0,*q.size)).tobytes()==q.tobytes() and set(R[pg])-set(F.atlas(at0)[pg])=={'studio_extra1'};ix,i0=F.pck(pk),F.pck(F.box(i)/'original'/pk.name);assert set(ix)==set(i0) and sum(F.get(pk,ix,k)!=F.get(F.box(i)/'original'/pk.name,i0,k) for k in ix)==3
 F.restore(h);assert pk.read_bytes()==first
 # a new version of the mod: one part more, one less, one animation changed; the user moved, deleted, hid, added
 m,z,s,k=(next(p for p in A['parts'] if p['name']==n) for n in(N[4],N[8],N[9],one));m['M'][2]+=33;s['show']=False;A['parts'].remove(z);A['gone']=[dict(z,under=N[7])];clips=list(P['clips']);same,other=clips[0],clips[1];tr={'a'+root:dict(r=[[0,0],[1,5]])}
 for c in(same,other):P['clips'][c]['tracks']=tr
 A['bones'].append(dict(name='studio_bone1',parent=root,x=1,y=2,label='Нова',own=True));A['parts'].append(part('studio_extra2','own1.png',['studio_bone1'],[1,0,0,0,1,0]));F.save(h,P)
 V=json.loads(json.dumps(J));dead=one.split('|')[0];V['slots']=[x for x in V['slots'] if x['name']!=dead];S=V['skins'][0]['attachments'];S.pop(dead)
 for a in V['animations'].values():a.get('slots',{}).pop(dead,None);a.pop('drawOrder',None)
 V['animations'][other]['bones'][next(iter(V['animations'][other]['bones']))]=dict(rotate=[dict(value=3)]);donor=N[4].split('|');V['slots'].append(dict(name='newthing',bone=root,attachment='new'));S['newthing']={'new':S[donor[0]][donor[1]]}
 p=max((k for k in ix if k.endswith('.spjson')),key=lambda k:('/spine/' in k,len(F.get(pk,ix,k))));F.replace(F.box(i)/'original'/pk.name,pk,{p:json.dumps(V).encode()});d=F.load(h);u=d['extra']['updated'];a=d['project']['forms']['a'];Q={p['name']:p for p in a['parts']}
 assert u['kept'] and not u.get('error') and u['left']==[P['clips'][other]['label']] and u['lost']==[k['label']] and d['extra']['fresh']==['newthing|new'],u
 assert Q[N[4]]['M']==m['M'] and Q[N[9]]['show'] is False and N[8] not in Q and [g['name'] for g in a['gone']]==[N[8]] and a['gone'][0]['under']==N[7] and one not in Q;O=[p['name'] for p in a['parts']];assert O.index('studio_extra1')==O.index(N[2])+1 and 'studio_extra2' in Q and a['bones'][-1]['name']=='studio_bone1' and (I/'own1.png').exists()
 assert d['project']['clips'][same]['tracks']==tr and d['project']['clips'][other]['tracks']=={};F.looked(i,'newthing|new');d=F.load(h);assert not d['extra']['updated'] and d['extra']['fresh']==[] and d['project']['forms']['a']['parts']==a['parts']
 # an author who has taken the user's place over: nothing is added twice
 X=copy.deepcopy(d['default']);Y=copy.deepcopy(X);Y['forms']['a']['parts'][4]['M'][2]+=50;U=copy.deepcopy(Y);F.merge(Y,U,X);assert Y['forms']['a']['parts'][4]['M'][2]==X['forms']['a']['parts'][4]['M'][2]+50
 # changes that cannot be read stay in their folder and the hero still opens
 (F.box(i)/'project.json').write_text('{"forms',encoding='utf8');F.replace(F.box(i)/'original'/pk.name,pk,{p:json.dumps(J).encode()+b' '});d=F.load(h);assert d['extra']['updated']['error'] and (F.box(i)/d['extra']['updated']['folder']/'project.json').exists() and len(d['project']['forms']['a']['parts'])==len(N)
 print('OK',len(N),'parts',i)
if __name__=='__main__':
 try:main(sys.argv[1])
 finally:shutil.rmtree(T,ignore_errors=True)
