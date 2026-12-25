"""Figure of a hero: parts on bones with animations -> one texture and a Spine skeleton. web/rig.js draws the preview with the same maths."""
import json,math,bisect,io,re,zipfile
from math import sin,cos
from PIL import Image,ImageChops
SHEET=2048;LEGS=[s+n for s in('near','far') for n in('thigh','shin','foot')]
def sample(k,t,interp):
 if t<=k[0][0]:return k[0][1:]
 if t>=k[-1][0]:return k[-1][1:]
 i=bisect.bisect_right([q[0] for q in k],t)-1;a,b=k[i],k[i+1];d=(b[0]-a[0]) or 1;u=(t-a[0])/d
 if interp=='linear':return [p+(q-p)*u for p,q in zip(a[1:],b[1:])]
 if interp!='spline':u=u*u*(3-2*u);return [p+(q-p)*u for p,q in zip(a[1:],b[1:])]
 n=len(k);cyc=k[0][0]==0 and k[-1][0]==1 and n>2;o=[]
 def tan(j,c):
  if 0<j<n-1:p,q,D=k[j-1],k[j+1],k[j+1][0]-k[j-1][0]
  elif cyc:p,q=k[n-2],k[1];D=q[0]+1-p[0]
  else:return 0
  return (q[c]-p[c])/(D or 1)
 for c in range(1,len(a)):
  m0,m1=tan(i,c)*d,tan(i+1,c)*d;u2,u3=u*u,u*u*u;o.append((2*u3-3*u2+1)*a[c]+(u3-2*u2+u)*m0+(3*u2-2*u3)*b[c]+(u3-u2)*m1)
 return o
def ik(pos,f,dx,dy,r,step={}):
 o={};R=math.radians(r);hx,hy=pos[f+'hip'];n=lambda v:(v+180)%360-180
 for s in('near','far'):
  A,B,C=(pos[f+s+q] for q in('thigh','shin','foot'));st=step.get(f+s+'foot',(0,0,0));side=1 if (B[0]-A[0])*(C[1]-A[1])-(B[1]-A[1])*(C[0]-A[0])<0 else -1;C0=C;C=(C[0]+st[0],C[1]+st[1]);ax,ay=A[0]-hx,A[1]-hy;ax,ay=hx+dx+ax*cos(R)-ay*sin(R),hy+dy+ax*sin(R)+ay*cos(R)
  l1,l2=math.dist(A,B) or 1e-6,math.dist(B,C) or 1e-6;d=max(1e-6,min(math.hypot(C[0]-ax,C[1]-ay),(l1+l2)*.9995));base=math.atan2(C[1]-ay,C[0]-ax)
  g=math.acos(max(-1,min(1,(l1*l1+d*d-l2*l2)/(2*l1*d))));t1=base+side*g;kx,ky=ax+l1*cos(t1),ay+l1*sin(t1);t2=math.atan2(C[1]-ky,C[0]-kx)
  r1=n(math.degrees(t1-math.atan2(B[1]-A[1],B[0]-A[0])));r2=n(math.degrees(t2-math.atan2(C0[1]-B[1],C0[0]-B[0])));o[f+s+'thigh']=n(r1-r);o[f+s+'shin']=n(r2-r1);o[f+s+'foot']=n(-r2+st[2])
 return o
def skeleton(P):
 o=[('root',None,0,0)]
 for f,F in P['forms'].items():
  o.append((f,'root',0,0));todo=list(F['bones']);done={''}
  while todo:
   k=[b for b in todo if b['parent'] in done];assert k,'Кістки утворюють коло: '+', '.join(b['label'] for b in todo)
   for b in k:o.append((f+b['name'],f+b['parent'],(b['x']-F['cx'])*F['scale'],(F['gy']-b['y'])*F['scale']));done.add(b['name']);todo.remove(b)
 return o
def weights(p,pts,soft):
 w=[1.]
 for a in range(1,len(pts)):
  bx,by=pts[a];ox,oy=pts[a-1];nx,ny=pts[a+1] if a+1<len(pts) else (2*bx-ox,2*by-oy);dx,dy=nx-ox,ny-oy;L=math.hypot(dx,dy) or 1
  u=min(1,max(0,((p[0]-bx)*dx+(p[1]-by)*dy)/L/(L*max(soft,.02))+.5));u=u*u*(3-2*u);u=min(u,w[-1]);w[-1]-=u;w.append(u)
 return w
def dist(p,pts):
 m=1e9
 for (ax,ay),(bx,by) in zip(pts,pts[1:]):
  dx,dy=bx-ax,by-ay;u=min(1,max(0,((p[0]-ax)*dx+(p[1]-ay)*dy)/((dx*dx+dy*dy) or 1)));m=min(m,math.hypot(p[0]-ax-u*dx,p[1]-ay-u*dy))
 return m
def blend(p,pos,f,q):
 A=[f+b for b in p['bones']];a=[pos[b] for b in A];w=list(zip(A,weights(q,a,p['soft'])))
 if len(p.get('bones2') or [])<2 or len(A)<2:return w
 B=[f+b for b in p['bones2']];b=[pos[x] for x in B];d,e=dist(q,a),dist(q,b);u=(d+1e-6)/(d+e+2e-6);u=u*u*(3-2*u);o={}
 for k,W in(((1-u),w),(u,zip(B,weights(q,b,p['soft'])))):
  for n,v in W:o[n]=o.get(n,0)+k*v
 return list(o.items())
def pose(P,pos,c,t):
 o={}
 for b,k in c['tracks'].items():
  if b not in pos:continue
  r=sample(k['r'],t,c['interp'])[0] if k.get('r') else 0;x,y=sample(k['t'],t,c['interp']) if k.get('t') else (0,0);sx,sy=sample(k['s'],t,c['interp']) if k.get('s') else (1,1);o[b]=(r,x,y,sx,sy)
 f=c['form']
 if c.get('plant') and all(f+b in pos for b in ['hip']+LEGS):
  h=o.get(f+'hip',(0,0,0,1,1))
  for b,v in ik(pos,f,h[1],h[2],h[0],{b:(v[1],v[2],v[0]) for b,v in o.items() if b in(f+'nearfoot',f+'farfoot')}).items():o[b]=(v,0,0,1,1)
 return o
def seen(p,clip):return p['show'] and (not p.get('only') or clip in p['only']) and clip not in (p.get('not') or [])
# a clip the game asks for and the hero does not have is taken from another one
STAND=dict(attack='idle_loop',attack_heavy='attack',cast='attack',power='cast',hurt='idle_loop',die='hurt',low_health_loop='idle_loop',relaxed_loop='idle_loop',camp_loop='relaxed_loop',overgrowth_loop='camp_loop',hive_loop='camp_loop',glory_loop='camp_loop',select_loop='idle_loop')
def clips(P):
 C=dict(P['clips']);assert 'idle_loop' in C,'Немає анімації «Спокій»: без неї героя не показати.'
 for s in('','_b') if any(n.endswith('_b') for n in C) else ('',):
  if 'idle_loop'+s not in C:C['idle_loop_b']=C['idle_loop']
  for n,o in STAND.items():
   if n+s not in C and not(s and n in('camp_loop','overgrowth_loop','hive_loop','glory_loop','select_loop')):C[n+s]=C[o+s]
 return C
def check(P,img):
 assert P.get('forms') and set(P['forms'])<={'a','b'} and 'a' in P['forms'],'У фігури немає основної форми.'
 for f,F in P['forms'].items():
  B={b['name'] for b in F['bones']};assert B,'У фігури немає кісток.';assert len(B)==len(F['bones']),'Дві кістки мають однакову назву.'
  N=[p['name'] for p in F['parts']];assert N,'У фігури немає деталей.';assert len(set(N))==len(N),'Дві деталі мають однакову назву.'
  for p in F['parts']:
   assert p['bones'] and all(b in B or b=='' for b in p['bones']+(p.get('bones2') or [])),f'Деталь «{p["label"]}» не має кістки.'
   assert re.fullmatch(r'[\w.\-]+\.png',p['img']) and (img/p['img']).exists(),f'Немає малюнка {p["img"]}'
 for n,c in P['clips'].items():assert re.fullmatch(r'[a-z][a-z0-9_]{0,40}',n) and c['form'] in P['forms'] and .05<=c['dur']<=60,f'Неправильна анімація «{c.get("label",n)}».'
def tinted(q,t):
 if list(t)==[1,1,1]:return q
 r,g,b,a=q.split();return Image.merge('RGBA',[x.point(lambda v,k=k:min(255,int(v*k))) for x,k in zip((r,g,b),t)]+[a])
def build(P,img):
 """-> (png bytes, (w,h), skeleton json text, clip names)"""
 S=skeleton(P);ix={b[0]:i for i,b in enumerate(S)};pos={b[0]:b[2:] for b in S};bones=[]
 for n,p,x,y in S:bones.append(dict(name=n,**({} if p is None else dict(parent=p,x=round(x-pos[p][0],2),y=round(y-pos[p][1],2)))))
 parts=[(f,F,p) for f,F in P['forms'].items() for p in F['parts'] if p['show']];assert parts,'Усі деталі приховано.';src={p['img']:Image.open(img/p['img']).convert('RGBA') for _,_,p in parts}
 for tex in(.8,.6,.52,.45,.38,.3,.24,.18):
  small={}
  for f,F,p in parts:
   q=src[p['img']];M=p['M'];k=math.sqrt(abs(M[0]*M[4]-M[1]*M[3]))*F['scale']/.49;s=min(1,tex*max(.2,k),(SHEET-8)/max(q.size));small[f+p['name']]=tinted(q.resize((max(1,round(q.width*s)),max(1,round(q.height*s))),Image.LANCZOS),p['tint'])
  X=Y=row=0;at={}
  for n in sorted(small,key=lambda n:-small[n].height):
   q=small[n]
   if X+q.width>SHEET:X=0;Y+=row+4;row=0
   at[n]=(X,Y);X+=q.width+4;row=max(row,q.height)
  H=(Y+row+3)//4*4
  if H<=SHEET:break
 else:raise AssertionError('Деталі не вміщаються на текстуру: зменш їхню кількість або розмір.')
 sheet=Image.new('RGBA',(SHEET,H))
 for n,q in small.items():sheet.paste(q,at[n])
 skin={};slots=[]
 for f,F,p in parts:
  n=f+p['name'];t=small[n];M=p['M'];W0,H0=src[p['img']].size;bs=[f+b for b in p['bones']];g=11 if len(bs)>1 else 1;vs=[];uv=[];tri=[]
  for j in range(g+1):
   for i in range(g+1):
    fx,fy=i/g,j/g;uv+=[round((at[n][0]+fx*t.width)/SHEET,6),round((at[n][1]+fy*t.height)/H,6)];u,v=fx*W0,fy*H0;q=((M[0]*u+M[1]*v+M[2]-F['cx'])*F['scale'],(F['gy']-(M[3]*u+M[4]*v+M[5]))*F['scale'])
    act=[(b,w) for b,w in blend(p,pos,f,q) if w>1e-4];vs.append(len(act))
    for b,w in act:vs+=[ix[b],round(q[0]-pos[b][0],2),round(q[1]-pos[b][1],2),round(w,4)]
    if i<g and j<g:o=j*(g+1)+i;tri+=[o,o+g+1,o+1,o+1,o+g+1,o+g+2]
  skin[n]={n:dict(type='mesh',path='body',uvs=uv,triangles=tri,vertices=vs,width=SHEET,height=H)};slots.append(dict(name=n,bone=bs[0],**({'attachment':n} if f=='a' and not p.get('only') else {})))
 anims={};part={f+p['name']:p for f,F,p in parts};C=clips(P)
 for name,c in C.items():
  T=c['dur'];N=min(90 if T<=6 else 230,max(30,math.ceil(T*30)));A=anims[name]={'slots':{},'bones':{}};f=c['form'];swap=c.get('swap')
  for s in slots:
   n=s['name'];on=n if seen(part[n],name) else None;mine=n[0]==f;e=A['slots'][n]={'attachment':[{'name':on if mine else None}] if swap is None else [{'name':None if mine else on},{'time':round(swap*T,3),'name':on if mine else None}]}
   if c.get('color'):e['rgba']=[dict(time=round(t*T,3),color=x) for t,x in c['color']]
  D=[pose(P,pos,c,i/N) for i in range(N+1)];tm=lambda i:round(i/N*T,3)
  for b in D[0]:
   B={}
   for ch,get,rest in(('rotate',lambda v:dict(value=round(v[0],2)),dict(value=0)),('translate',lambda v:dict(x=round(v[1],2),y=round(v[2],2)),dict(x=0,y=0)),('scale',lambda v:dict(x=round(v[3],3),y=round(v[4],3)),dict(x=1,y=1))):
    K=[get(d[b]) for d in D]
    if any(k!=rest for k in K):B[ch]=[dict(time=tm(i),**k) for i,k in enumerate(K)]
   if B:A['bones'][b]=B
 for n in('light_off','light_on'):anims['_tracks/'+n]=dict(slots={slots[0]['name']:{'alpha':[dict(value=1)]}}) # the game plays these when the campfire goes out
 d=dict(skeleton=dict(spine='4.2.43',x=-300,y=0,width=600,height=640),bones=bones,slots=slots,skins=[dict(name='default',attachments=skin)],animations=anims);b=io.BytesIO();sheet.save(b,'PNG')
 return b.getvalue(),sheet.size,json.dumps(d,separators=(',',':')),list(C)
# ---------- ready-made motion: works with any figure that has the bones base, body and head ----------
def motion(body='body',head='head'):
 """clips for form a; body and head may be other bones of an imported figure"""
 B,O,H='abase','a'+body,'a'+head
 def C(label,dur,loop,interp='ease',color=None,**t):return dict(form='a',label=label,dur=dur,loop=loop,swap=None,color=color,interp=interp,plant=False,tracks={{'base':B,'body':O,'head':H}[k]:v for k,v in t.items()})
 breathe=lambda a:dict(base=dict(s=[[0,1,1],[.5,1+a*.35,1-a],[1,1,1]]),body=dict(r=[[0,0],[.5,-a*70],[1,0]]),head=dict(r=[[0,0],[.35,a*60],[.75,-a*45],[1,0]]))
 return dict(idle_loop=C('Спокій',3.2,True,'spline',**breathe(.014)),low_health_loop=C('Мало здоров’я',2.2,True,'spline',base=dict(s=[[0,1,.97],[.5,1.012,.945],[1,1,.97]]),body=dict(r=[[0,-5],[.5,-7.5],[1,-5]]),head=dict(r=[[0,-6],[.5,-9],[1,-6]])),relaxed_loop=C('Відпочинок',4.2,True,'spline',**breathe(.009)),
  attack=C('Атака',.62,False,base=dict(t=[[0,0,0],[.22,-26,0],[.42,92,0],[.6,80,0],[1,0,0]],r=[[0,0],[.22,5],[.42,-11],[.62,-8],[1,0]],s=[[0,1,1],[.22,1.05,.95],[.42,.95,1.04],[1,1,1]]),body=dict(r=[[0,0],[.22,7],[.44,-12],[1,0]]),head=dict(r=[[0,0],[.24,4],[.46,-8],[1,0]])),
  attack_heavy=C('Сильна атака',.86,False,base=dict(t=[[0,0,0],[.34,-42,0],[.48,30,58],[.6,124,0],[.74,112,0],[1,0,0]],r=[[0,0],[.34,8],[.6,-15],[.76,-10],[1,0]],s=[[0,1,1],[.34,1.09,.9],[.48,.94,1.08],[.6,1.07,.93],[.72,1,1],[1,1,1]]),body=dict(r=[[0,0],[.34,12],[.6,-17],[1,0]]),head=dict(r=[[0,0],[.36,8],[.62,-10],[1,0]])),
  cast=C('Навичка',.7,False,base=dict(t=[[0,0,0],[.35,-10,14],[.6,8,6],[1,0,0]],s=[[0,1,1],[.18,1.04,.95],[.42,.97,1.05],[1,1,1]]),body=dict(r=[[0,0],[.35,6],[.62,-6],[1,0]]),head=dict(r=[[0,0],[.35,9],[.65,-4],[1,0]])),
  power=C('Талант',1.05,False,base=dict(t=[[0,0,0],[.2,0,-4],[.45,0,34],[.7,0,26],[1,0,0]],s=[[0,1,1],[.2,1.07,.92],[.45,.96,1.07],[.72,.99,1.02],[1,1,1]]),body=dict(r=[[0,0],[.45,8],[.72,5],[1,0]]),head=dict(r=[[0,0],[.45,11],[.72,7],[1,0]])),
  hurt=C('Отримує удар',.42,False,color=[[0,'ffffffff'],[.1,'ff8a8aff'],[.5,'ffffffff']],base=dict(t=[[0,0,0],[.22,-44,0],[1,0,0]],r=[[0,0],[.22,9],[1,0]],s=[[0,1,1],[.18,.94,1.03],[1,1,1]]),body=dict(r=[[0,0],[.22,9],[1,0]]),head=dict(r=[[0,0],[.26,-10],[1,0]])),
  die=C('Загибель',1.3,False,color=[[0,'ffffffff'],[.62,'b8a0a8ff'],[1,'60505800']],base=dict(t=[[0,0,0],[.18,-30,0],[.75,-70,0],[1,-74,0]],r=[[0,0],[.18,8],[.62,74],[.7,68],[.78,74],[1,74]]),body=dict(r=[[0,0],[.4,12],[.75,4],[1,4]]),head=dict(r=[[0,0],[.35,-14],[.72,8],[1,8]])))
EFFECTS=dict(attack=[dict(k='streak',n=4,d=.13,dr=.05,x=10,y=-120,h=70,a=.4),dict(k='slash',d=.2,x=120,y=-125,z=170,turn=.1,flip=0,t=.24,c='#ffffff',a=1)],attack_heavy=[dict(k='slash',d=.42,x=130,y=-125,z=250,turn=-.3,flip=1,t=.28,c='#ffffff',a=1),dict(k='ring',d=.5,x=70,y=2,z=320,a=.7,c='#ffffff')],
 cast=[dict(k='glow',d=.16,t=.5,x=50,y=-190,z=200,a=.55,back=0,c='#ffffff')],power=[dict(k='glow',d=.12,t=1,x=0,y=-140,z=390,a=.5,back=1,c='#ffffff'),dict(k='ring',d=.34,x=0,y=2,z=340,a=.7,c='#ffffff')],hurt=[dict(k='mist',n=2,d=0,x=0,y=-130,w=20,h=30,dx=-50,dy=-10,z=100,zr=20,a=.45,t=.45,c='#ffffff')])
def effects(color):return {n:[dict(e,c=color) if e['k']!='streak' else dict(e) for e in L] for n,L in EFFECTS.items()}
def bone(n,l,p,x,y):return dict(name=n,label=l,parent=p,x=round(x,2),y=round(y,2))
def crop(q):
 q=q.convert('RGBA');b=q.getchannel('A').point(lambda v:255*(v>10)).getbbox();assert b,'Малюнок порожній.';return q.crop(b)
def figure(q,img,name='figure'):
 """a figure of one picture"""
 q=crop(q);q.thumbnail((1500,1500),Image.LANCZOS);q.save(img/f'{name}.png');w,h=q.size;foot=q.crop((0,int(h*.9),w,h)).getchannel('A').getbbox();cx=(foot[0]+foot[2])/2 if foot else w/2
 F=dict(name='Герой',cx=round(cx,1),gy=h,scale=round(540/h,4),bones=[bone('base','Опора на землі','',cx,h),bone('hip','Таз','base',cx,h*.56),bone('body','Тулуб','hip',cx,h*.38),bone('head','Голова','body',cx,h*.2)],
  parts=[dict(name='figure',label='Уся фігура',img=f'{name}.png',M=[1,0,0,0,1,0],tint=[1,1,1],bones=['base','hip','body','head'],soft=.9,show=True)])
 return dict(version=1,forms=dict(a=F),clips=motion())
def spine_zip(data,img):
 """layers of a Spine archive (Ludo and others: skeleton .json and images/) on their own bones"""
 z=zipfile.ZipFile(io.BytesIO(data));names=[i for i in z.infolist() if not i.is_dir()];assert len(names)<400 and sum(i.file_size for i in names)<400_000_000,'Архів завеликий.'
 js=[i.filename for i in names if i.filename.endswith('.json')];J=None
 for n in js:
  try:d=json.loads(z.read(n))
  except ValueError:continue
  if isinstance(d,dict) and 'bones' in d and 'slots' in d:J=d;break
 assert J,'В архіві немає скелета Spine (.json з bones і slots).';pic={i.filename.rsplit('/',1)[-1].rsplit('.',1)[0]:i.filename for i in names if i.filename.lower().endswith('.png')};W={};B=[]
 safe=lambda s,used:next(x for x in (re.sub(r'\W','_',s.lower())[:30]+t for t in ['']+[f'_{i}' for i in range(2,99)]) if x not in used)
 ids={}
 for b in J['bones']:
  r=math.radians(b.get('rotation',0));m=(cos(r),-sin(r),b.get('x',0),sin(r),cos(r),b.get('y',0))
  if 'parent' in b:q=W[b['parent']];m=(q[0]*m[0]+q[1]*m[3],q[0]*m[1]+q[1]*m[4],q[0]*m[2]+q[1]*m[5]+q[2],q[3]*m[0]+q[4]*m[3],q[3]*m[1]+q[4]*m[4],q[3]*m[2]+q[4]*m[5]+q[5])
  W[b['name']]=m;ids[b['name']]=safe(b['name'],set(ids.values())|{'base','a','b'})
 skins=J.get('skins') or [];skins=[k.get('attachments',{}) for k in skins] if isinstance(skins,list) else list(skins.values());parts=[];x0=y0=1e9;x1=y1=-1e9
 for s in J['slots']:
  a=None
  for k in skins:
   L=k.get(s['name'],{});n=s.get('attachment') or next(iter(L),None)
   if n in L:a=L[n];break
  if not a or a.get('type','region')!='region':continue
  f=pic.get(a.get('path',a.get('name',n)).rsplit('/',1)[-1])
  if not f:continue
  q=Image.open(io.BytesIO(z.read(f))).convert('RGBA');bb=q.getchannel('A').point(lambda v:255*(v>8)).getbbox()
  if not bb:continue
  m=W[s['bone']];r=math.radians(a.get('rotation',0));c,d=cos(r),sin(r);kx,ky=a['width']*a.get('scaleX',1)/q.width,a['height']*a.get('scaleY',1)/q.height
  def at(u,v):
   x,y=(u-q.width/2)*kx,(q.height/2-v)*ky;x,y=a.get('x',0)+x*c-y*d,a.get('y',0)+x*d+y*c;return m[0]*x+m[1]*y+m[2],-(m[3]*x+m[4]*y+m[5])
  o,e,g=at(bb[0],bb[1]),at(bb[0]+1,bb[1]),at(bb[0],bb[1]+1);n=safe(s['name'],{p['name'] for p in parts});q.crop(bb).save(img/f'{n}.png')
  parts.append(dict(name=n,label=s['name'].replace('_',' '),img=f'{n}.png',M=[round(v,5) for v in(e[0]-o[0],g[0]-o[0],o[0],e[1]-o[1],g[1]-o[1],o[1])],tint=[1,1,1],bones=[ids[s['bone']]],soft=.8,show=True))
  for p in(at(bb[0],bb[1]),at(bb[2],bb[3]),at(bb[0],bb[3]),at(bb[2],bb[1])):x0=min(x0,p[0]);x1=max(x1,p[0]);y0=min(y0,p[1]);y1=max(y1,p[1])
 assert parts,'В архіві немає деталей, які можна показати.';h=y1-y0;cx=(x0+x1)/2
 B=[bone('base','Опора на землі','',cx,y1)]+[bone(ids[b['name']],b['name'].replace('_',' '),ids[b['parent']] if 'parent' in b else 'base',W[b['name']][2],-W[b['name']][5]) for b in J['bones']]
 low=[b['name'] for b in B];body=next((n for k in('torso','body','chest','spine') for n in low if k in n),low[1]);head=next((n for n in low if 'head' in n),body);C=motion(body,head)
 return dict(version=1,forms=dict(a=dict(name='Герой',cx=round(cx,1),gy=round(y1,1),scale=round(540/h,4),bones=B,parts=parts)),clips=C)
def still(P,img,size=900,form='a'):
 """picture of the resting figure on a clear background"""
 F=P['forms'][form];box=[1e9,1e9,-1e9,-1e9];L=[]
 for p in F['parts']:
  if not p['show'] or p.get('only'):continue
  q=Image.open(img/p['img']).convert('RGBA');M=p['M'];C=[(M[0]*u+M[1]*v+M[2],M[3]*u+M[4]*v+M[5]) for u in(0,q.width) for v in(0,q.height)];box=[min([box[0]]+[c[0] for c in C]),min([box[1]]+[c[1] for c in C]),max([box[2]]+[c[0] for c in C]),max([box[3]]+[c[1] for c in C])];L.append((q,M,p))
 assert L,'Немає видимих деталей.';k=size/max(box[2]-box[0],box[3]-box[1]);w,h=math.ceil((box[2]-box[0])*k),math.ceil((box[3]-box[1])*k);o=Image.new('RGBA',(w,h))
 for q,M,p in L:
  a,b,c,d,e,f=M[0]*k,M[1]*k,(M[2]-box[0])*k,M[3]*k,M[4]*k,(M[5]-box[1])*k;D=a*e-b*d
  if abs(D)<1e-9:continue
  z=max(1,int(1/math.sqrt(abs(D))))
  if z>1:q=q.resize((max(1,q.width//z),max(1,q.height//z)),Image.BOX);sx,sy=Image.open(img/p['img']).width/q.width,Image.open(img/p['img']).height/q.height;a*=sx;d*=sx;b*=sy;e*=sy;D=a*e-b*d
  o.alpha_composite(tinted(q,p['tint']).transform((w,h),Image.AFFINE,(e/D,-b/D,(b*f-e*c)/D,-d/D,a/D,(d*c-a*f)/D),Image.BICUBIC))
 return o
def second(P,q,img):
 """adds a second look of one picture with its own copies of the clips and the change between the two"""
 n=1
 while (img/f'second{n}.png').exists():n+=1
 R=figure(q,img,f'second{n}');F=R['forms']['a'];F['name']='Друга форма';P['forms']['b']=F
 for k in[k for k,c in P['clips'].items() if c['form']=='b' or k in('enter','exit')]:del P['clips'][k]
 for k,c in motion().items():P['clips'][k+'_b']=dict(c,form='b',tracks={'b'+t[1:]:v for t,v in c['tracks'].items()})
 for k,f,o in(('enter','b','a'),('exit','a','b')):P['clips'][k]=dict(form=f,label='Перетворення' if f=='b' else 'Повернення',dur=.9,loop=False,swap=.45,color=[[0,'ffffffff'],[.42,'ffb0b0ff'],[.6,'ffffffff']],interp='ease',plant=False,tracks={o+'base':dict(s=[[0,1,1],[.2,1.08,.9],[.45,.55,1.15],[1,1,1]]),f+'base':dict(s=[[0,1,1],[.45,.6,1.12],[.62,1.12,.94],[1,1,1]])})
 fx=P.setdefault('fx',{})
 for k in list(fx):
  if k in('attack','attack_heavy','cast','power','hurt'):fx.setdefault(k+'_b',json.loads(json.dumps(fx[k])))
 for k in('enter','exit'):fx.setdefault(k,[dict(k='mist',n=10,gap=.02,w=60,y=-130,h=100,dw=90,dy=-30,dh=40,z=145,zr=35,a=.6,t=.78,tr=.17,back=3),dict(k='ring',d=.32,x=0,y=2,z=420,a=.8)])
 return P
def mannequin(colors,img):
 """a jointed figure in the hero's colours: animations can be made before there is any art"""
 from PIL import ImageDraw
 import art
 K=3;main,dark=art.rgb(colors['main']),art.rgb(colors['dark']);ink=art.rgb(colors['dark'],.45);far=tuple((a*2+b*3)//5 for a,b in zip(main,dark));skin=(233,206,180);Q=[]
 J=dict(base=(200,540),hip=(200,306),body=(200,290),head=(204,150),neararm=(186,176),nearhand=(178,242),fararm=(222,176),farhand=(230,242),nearthigh=(188,312),nearshin=(192,416),nearfoot=(184,514),farthigh=(214,312),farshin=(220,416),farfoot=(212,514))
 def part(n,l,b,fn,soft=.35):
  q=Image.new('RGBA',(400*K,580*K));fn(ImageDraw.Draw(q));o=art.outline(q,2*K+1);o=Image.composite(Image.new('RGBA',q.size,ink+(255,)),Image.new('RGBA',q.size),o.getchannel('A'));o.alpha_composite(q);bb=o.getchannel('A').getbbox();o.crop(bb).save(img/f'{n}.png');Q.append(dict(name=n,label=l,img=f'{n}.png',M=[round(1/K,5),0,round(bb[0]/K,3),0,round(1/K,5),round(bb[1]/K,3)],tint=[1,1,1],bones=b,soft=soft,show=True))
 S=lambda *p:[(x*K,y*K) for x,y in p]
 def limb(a,b,c,w,col,end=None):
  def f(d):
   for (p,q),(u,v) in zip(((a,b),(b,c)),((w,w*.86),(w*.86,w*.66))):
    n=24
    for i in range(n+1):
     t=i/n;x,y,r=p[0]+(q[0]-p[0])*t,p[1]+(q[1]-p[1])*t,(u+(v-u)*t)/2;d.ellipse([(x-r)*K,(y-r)*K,(x+r)*K,(y+r)*K],fill=col)
   if end=='hand':d.ellipse([(c[0]-13)*K,(c[1]-9)*K,(c[0]+13)*K,(c[1]+19)*K],fill=skin)
  return f
 def foot(c,col):return lambda d:(d.rounded_rectangle([(c[0]-14)*K,(c[1]-8)*K,(c[0]+36)*K,540*K],12*K,fill=col),d.rectangle([(c[0]-14)*K,(c[1]+16)*K,(c[0]+36)*K,540*K],fill=col))
 hand=lambda s:(J[s+'hand'][0]+(8 if s=='near' else 12),302)
 part('fararm','Дальня рука',['fararm','farhand'],limb(J['fararm'],J['farhand'],hand('far'),30,far,'hand'))
 for s,l,c in(('far','Дальня',far),('near','Ближня',tuple(int(v*.8) for v in main))):part(s+'leg',l+' нога',[s+'thigh',s+'shin'],limb(J[s+'thigh'],J[s+'shin'],J[s+'foot'],46,c));part(s+'foot',l+' ступня',[s+'foot'],foot(J[s+'foot'],dark))
 part('torso','Тулуб',['hip','body'],lambda d:(d.polygon(S((158,172),(244,172),(238,262),(244,336),(158,336),(166,262)),fill=main),d.ellipse([158*K,150*K,244*K,196*K],fill=main),d.rectangle([163*K,284*K,241*K,300*K],fill=dark)),.5)
 part('head','Голова',['head'],lambda d:(d.rounded_rectangle([190*K,128*K,216*K,168*K],10*K,fill=skin),d.ellipse([160*K,36*K,252*K,142*K],fill=skin),d.pieslice([156*K,30*K,250*K,138*K],150,318,fill=dark),d.ellipse([222*K,84*K,232*K,98*K],fill=ink)))
 part('neararm','Ближня рука',['neararm','nearhand'],limb(J['neararm'],J['nearhand'],hand('near'),34,tuple(min(255,v+22) for v in main),'hand'))
 up=dict(base='',hip='base',body='hip',head='body',neararm='body',fararm='body',nearhand='neararm',farhand='fararm',nearthigh='hip',farthigh='hip',nearshin='nearthigh',farshin='farthigh',nearfoot='nearshin',farfoot='farshin')
 L=dict(base='Опора на землі',hip='Таз',body='Тулуб',head='Голова',neararm='Ближнє плече',fararm='Дальнє плече',nearhand='Ближній лікоть',farhand='Дальній лікоть',nearthigh='Ближнє стегно',farthigh='Дальнє стегно',nearshin='Ближнє коліно',farshin='Дальнє коліно',nearfoot='Ближня ступня',farfoot='Дальня ступня')
 C=motion()
 for n,T in dict(idle_loop=dict(neararm=[[0,4],[.5,8],[1,4]],nearhand=[[0,14],[.5,20],[1,14]],fararm=[[0,2],[.5,-2],[1,2]],farhand=[[0,12],[.5,17],[1,12]]),low_health_loop=dict(neararm=[[0,14],[.5,18],[1,14]],nearhand=[[0,34],[.5,38],[1,34]],farhand=[[0,20],[1,20]]),relaxed_loop=dict(neararm=[[0,2],[.5,5],[1,2]],nearhand=[[0,8],[.5,12],[1,8]],farhand=[[0,8],[1,8]]),
  attack=dict(neararm=[[0,4],[.22,-58],[.42,104],[.62,92],[1,4]],nearhand=[[0,14],[.22,84],[.42,4],[1,14]],fararm=[[0,2],[.42,-44],[1,2]],farhand=[[0,12],[.42,40],[1,12]],nearthigh=[[0,0],[.42,-24],[.62,-20],[1,0]],nearshin=[[0,0],[.42,-12],[1,0]],farthigh=[[0,0],[.42,34],[.62,28],[1,0]],farshin=[[0,0],[.42,-26],[1,0]]),
  attack_heavy=dict(neararm=[[0,4],[.34,168],[.48,176],[.6,64],[.76,58],[1,4]],nearhand=[[0,14],[.34,42],[.6,4],[1,14]],fararm=[[0,2],[.34,150],[.48,160],[.6,58],[1,2]],farhand=[[0,12],[.34,40],[.6,6],[1,12]],nearthigh=[[0,0],[.48,-30],[.62,-22],[1,0]],nearshin=[[0,0],[.48,-50],[.62,-10],[1,0]],farthigh=[[0,0],[.48,40],[.62,36],[1,0]],farshin=[[0,0],[.48,-60],[.62,-28],[1,0]]),
  cast=dict(neararm=[[0,4],[.35,128],[.6,112],[1,4]],nearhand=[[0,14],[.35,30],[.6,4],[1,14]],farhand=[[0,12],[.35,50],[1,12]]),power=dict(neararm=[[0,4],[.2,-14],[.45,-52],[.72,-46],[1,4]],nearhand=[[0,14],[.45,-8],[1,14]],fararm=[[0,2],[.45,52],[.72,46],[1,2]],farhand=[[0,12],[.45,24],[1,12]]),
  hurt=dict(neararm=[[0,4],[.22,62],[1,4]],nearhand=[[0,14],[.22,70],[1,14]],fararm=[[0,2],[.22,48],[1,2]]),die=dict(neararm=[[0,4],[.3,60],[.75,20],[1,20]],nearhand=[[0,14],[.75,6],[1,6]],fararm=[[0,2],[.3,-40],[.75,-10],[1,-10]])).items():
  for b,k in T.items():C[n]['tracks']['a'+b]=dict(r=k)
 for n in('idle_loop','low_health_loop','relaxed_loop'):C[n]['tracks'].pop('abase');C[n]['tracks']['ahip']=dict(t=[[0,0,-1],[.5,0,-6],[1,0,-1]]);C[n]['plant']=True
 return dict(version=1,forms=dict(a=dict(name='Герой',cx=200,gy=540,scale=1,bones=[bone(n,L[n],p,*J[n]) for n,p in up.items()],parts=Q)),clips=C)
