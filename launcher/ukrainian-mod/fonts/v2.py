"""python v2.py  ->  VatraSlab2-Regular.ttf, VatraSlab2-Bold.ttf beside it (needs fontTools)
The game draws the letters of our font larger than the steps between them, so the gaps close up: Regular 16/15 times, Bold 1.081 times (measured in the running game on menus, settings, cards, tips and the shop, 16 to 32 px).
Here the steps and the kerning grow by the same factor and the letters stay: in the game the line gets the proportions that Vatra Slab has in the launcher. Bold steps get 16/1000 em more: its strokes are thicker and mostly outlined, so with equal steps it looks tighter than Regular. SIL OFL 1.1, see LICENSE.txt."""
from pathlib import Path
from fontTools.ttLib import TTFont
from fontTools.ttLib.scaleUpem import scale_upem
D=Path(__file__).parent
for w,k,more in(('Regular',16/15,0),('Bold',1.081,.016)):
 f=TTFont(D/f'VatraSlab-{w}.ttf');b=TTFont(D/f'VatraSlab-{w}.ttf');u=f['head'].unitsPerEm;scale_upem(b,round(u*k))
 for g,(a,l) in f['hmtx'].metrics.items():f['hmtx'][g]=(b['hmtx'][g][0]+round(more*u)*(a>0),l)
 f['GPOS']=b['GPOS']
 for n in f['name'].names:
  if n.nameID in(1,3,4,6,16):n.string=n.toUnicode().replace('Vatra Slab','Vatra Slab v2').replace('VatraSlab','VatraSlabV2')
 f.save(D/f'VatraSlab2-{w}.ttf');print(w,f['name'].getDebugName(4),f['name'].getDebugName(6))
