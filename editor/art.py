"""Pictures the game needs and the author has not drawn yet: made from the hero's figure, own colours and simple shapes."""
import math
from functools import lru_cache
from PIL import Image,ImageDraw,ImageFilter,ImageChops
SIZE=dict(cards=(1000,760),relics=(256,256),powers=(256,256),potions=(256,256),select=(1920,1080),portrait=(132,195),icon=(86,86))
def rgb(h,k=1,add=0):h=h.lstrip('#');return tuple(max(0,min(255,int(int(h[i:i+2],16)*k+add))) for i in(0,2,4))
def grad(size,a,b,cx=.5,cy=.42,power=1.15):
 """soft light of colour a in the darkness of colour b"""
 w,h=120,max(8,round(120*size[1]/size[0]));m=Image.new('L',(w,h));m.putdata([int(255*max(0,1-math.hypot((x/w-cx)*1.35,(y/h-cy)*1.1)/.75)**power) for y in range(h) for x in range(w)])
 return Image.composite(Image.new('RGB',size,a),Image.new('RGB',size,b),m.resize(size,Image.BICUBIC)).convert('RGBA')
def cover(q,size):
 """fills the frame, cuts what is over"""
 k=max(size[0]/q.width,size[1]/q.height);q=q.resize((max(size[0],round(q.width*k)),max(size[1],round(q.height*k))),Image.LANCZOS);x=(q.width-size[0])//2;y=round((q.height-size[1])*.35);return q.crop((x,y,x+size[0],y+size[1]))
def inside(q,size,pad=.04):
 b=q.getchannel('A').getbbox();q=q.crop(b) if b else q;w,h=(round(v*(1-2*pad)) for v in size);k=min(w/q.width,h/q.height);q=q.resize((max(1,round(q.width*k)),max(1,round(q.height*k))),Image.LANCZOS);o=Image.new('RGBA',size);o.alpha_composite(q,((size[0]-q.width)//2,(size[1]-q.height)//2));return o
def outline(q,r=7):a=q.getchannel('A').filter(ImageFilter.MaxFilter(r));o=Image.new('RGBA',a.size,'white');o.putalpha(a);return o
def glyph(name,size,col):
 """white-ish drawing in the middle: what the thing does"""
 S=512;q=Image.new('RGBA',(S,S));d=ImageDraw.Draw(q);c=col+(255,);D=tuple(int(v*.45) for v in col)+(255,);W=(255,250,244,255)
 P=lambda pts,f:d.polygon([(x*S,y*S) for x,y in pts],fill=f)
 if name=='damage':
  for i,o in enumerate((-.16,0,.16)):P([(.2+o*.6+.12,.84+o*.3),(.52+o,.42+o*.5),(.86+o*.3,.14+o*.5),(.6+o,.56+o*.5)],c if i!=1 else W)
 elif name=='block':P([(.5,.08),(.84,.2),(.81,.56),(.5,.93),(.19,.56),(.16,.2)],D);P([(.5,.15),(.77,.25),(.745,.53),(.5,.84),(.255,.53),(.23,.25)],c);P([(.5,.15),(.5,.84),(.255,.53),(.23,.25)],W)
 elif name=='heal':d.rounded_rectangle((.4*S,.14*S,.6*S,.86*S),30,fill=c);d.rounded_rectangle((.14*S,.4*S,.86*S,.6*S),30,fill=c)
 elif name=='draw':
  for i,(x,f) in enumerate(((.2,D),(.3,c),(.4,W))):d.rounded_rectangle((x*S,(.14+.05*i)*S,(x+.38)*S,(.74+.05*i)*S),24,fill=f)
 elif name=='energy':P([(.58,.06),(.22,.56),(.47,.56),(.4,.94),(.78,.42),(.53,.42)],W)
 elif name=='potion':d.rectangle((.42*S,.1*S,.58*S,.36*S),fill=W);d.ellipse((.2*S,.3*S,.8*S,.9*S),fill=W);d.pieslice((.25*S,.35*S,.75*S,.85*S),-10,190,fill=c);d.rounded_rectangle((.38*S,.05*S,.62*S,.15*S),10,fill=D)
 elif name=='relic':P([(.5,.06),(.85,.36),(.5,.94),(.15,.36)],D);P([(.5,.13),(.77,.36),(.5,.84),(.23,.36)],c);P([(.5,.13),(.62,.36),(.5,.84),(.38,.36)],W)
 elif name=='debuff':
  P([(.12,.3),(.88,.3),(.5,.92)],D);P([(.22,.36),(.78,.36),(.5,.82)],c);d.rectangle((.47*S,.42*S,.53*S,.6*S),fill=W);d.ellipse((.465*S,.63*S,.535*S,.7*S),fill=W)
 else: # power
  p=[(.5+(.44 if i%2==0 else .19)*math.sin(i*math.pi/5),.52-(.44 if i%2==0 else .19)*math.cos(i*math.pi/5)) for i in range(10)];P(p,c);P([(.5+(x-.5)*.55,.52+(y-.52)*.55) for x,y in p],W)
 return q.resize((size,size),Image.LANCZOS)
def acts(L):
 for a in L or []:
  yield a
  for k in('then','else','body'):yield from acts(a.get(k))
def symbol(kind,x):
 if kind=='relics':return 'relic'
 if kind=='potions':return 'potion'
 if kind=='powers':return 'debuff' if x.get('debuff') else 'power'
 K={a.get('do') for a in acts(x.get('play'))}
 return next((g for g,s in(('damage',{'damage'}),('block',{'block'}),('heal',{'heal'}),('draw',{'draw','addCard','randomCard'}),('energy',{'energy','stars'}),('debuff',{'losePower','loseBlock'})) if K&s),'power')
def default(kind,x,colors,figure=None):
 main,dark=rgb(colors.get('main','#E0375A')),rgb(colors.get('dark','#301018'));size=SIZE[kind];g=symbol(kind,x)
 if kind!='cards':return glyph(g,256,main) if kind!='powers' else inside(glyph(g,256,main),size,.06)
 n=sum(map(ord,x.get('id','')));o=grad(size,rgb(colors.get('main','#E0375A'),.85),rgb(colors.get('dark','#301018'),.7),.35+n%30/100,.4);d=Image.new('RGBA',size);D=ImageDraw.Draw(d)
 for i in range(9):a=(n*37+i*40)%360/57.3;r=1200;D.polygon([(500,320),(500+r*math.cos(a),320+r*math.sin(a)),(500+r*math.cos(a+.13),320+r*math.sin(a+.13))],fill=main+(26,))
 o.alpha_composite(d.filter(ImageFilter.GaussianBlur(5)))
 if figure is not None:
  q=figure;k=820/q.height;q=q.resize((max(1,round(q.width*k)),820),Image.LANCZOS)
  if n%2:q=q.transpose(Image.FLIP_LEFT_RIGHT)
  s=Image.new('RGBA',q.size,(0,0,0,0));s.putalpha(q.getchannel('A').point(lambda v:v*2//3));at=(round(300+n%5*18-q.width/2),70);L=Image.new('RGBA',size);L.paste(s,(at[0]+14,at[1]+10),s);o.alpha_composite(L.filter(ImageFilter.GaussianBlur(12)));L=Image.new('RGBA',size);L.paste(q,at,q);o.alpha_composite(L);t=glyph(g,340,main);at=(600,190)
 else:t=glyph(g,460,main);at=(270,120)
 L=Image.new('RGBA',size);L.paste(t,at,t);w=Image.new('RGBA',size,main+(0,));w.putalpha(L.getchannel('A').filter(ImageFilter.GaussianBlur(26)).point(lambda v:v*3//4));o.alpha_composite(w);o.alpha_composite(L);return o
def head(fig):
 """the upper part of the figure as a square"""
 h=fig.height;a=fig.crop((0,0,fig.width,max(1,round(h*.2)))).getchannel('A').getbbox();cx=(a[0]+a[2])/2 if a else fig.width/2;s=round(h*.34);o=Image.new('RGBA',(s,s));o.paste(fig,(round(s/2-cx),round(s*.04)));return o
def face(kind,colors,fig):
 """portrait, icon or background of the select screen from the figure"""
 size=SIZE[kind];main,dark=colors.get('main','#E0375A'),colors.get('dark','#301018')
 if kind=='select':
  o=grad(size,rgb(main,.62),rgb(dark,.42),.66,.44,1.3);d=Image.new('RGBA',size);D=ImageDraw.Draw(d)
  for i in range(14):a=(i*26+9)/57.3;D.polygon([(1230,480),(1230+1900*math.cos(a),480+1900*math.sin(a)),(1230+1900*math.cos(a+.14),480+1900*math.sin(a+.14))],fill=rgb(main)+(20,))
  o.alpha_composite(d.filter(ImageFilter.GaussianBlur(9)));f=Image.new('RGBA',size);ImageDraw.Draw(f).ellipse((760,890,1700,1040),fill=(0,0,0,130));o.alpha_composite(f.filter(ImageFilter.GaussianBlur(22)));return o
 H=head(fig)
 if kind=='portrait':
  o=grad(size,rgb(main,.9),rgb(dark,.8),.5,.35);h=fig.height;a=fig.crop((0,0,fig.width,max(1,round(h*.2)))).getchannel('A').getbbox();cx=(a[0]+a[2])/2 if a else fig.width/2;k=195/(h*.6);q=fig.resize((max(1,round(fig.width*k)),max(1,round(h*k))),Image.LANCZOS);L=Image.new('RGBA',size);L.paste(q,(round(66-cx*k),12));o.alpha_composite(L);return o
 o=Image.new('RGBA',(344,344));D=ImageDraw.Draw(o);D.ellipse((12,12,332,332),fill=rgb(dark)+(255,),outline=rgb(main)+(255,),width=16);m=Image.new('L',(344,344));ImageDraw.Draw(m).ellipse((28,28,316,316),fill=255);L=Image.new('RGBA',(344,344));L.paste(H.resize((300,300),Image.LANCZOS),(22,30));L.putalpha(ImageChops.multiply(L.getchannel('A'),m));o.alpha_composite(L);return o.resize(size,Image.LANCZOS)
def locked(q):g=q.convert('L').point(lambda v:v*2//5).convert('RGBA');g.putalpha(q.getchannel('A'));return g
