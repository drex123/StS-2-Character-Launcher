"""python v2.py  ->  VatraSlab2-Regular.ttf, VatraSlab2-Bold.ttf beside it (needs fontTools)
The game draws the letters of our font 16/15 larger than the steps between them (measured on screenshots at 16, 21 and 26 px: 1.065 to 1.07), so the gaps close up.
Here the steps and the kerning grow by the same 16/15 and the letters stay: in the game the line gets the proportions that Vatra Slab has in the launcher. SIL OFL 1.1, see LICENSE.txt."""
from pathlib import Path
from fontTools.ttLib import TTFont
from fontTools.ttLib.scaleUpem import scale_upem
D=Path(__file__).parent
for w in('Regular','Bold'):
 f=TTFont(D/f'VatraSlab-{w}.ttf');b=TTFont(D/f'VatraSlab-{w}.ttf');u=f['head'].unitsPerEm;scale_upem(b,round(u*16/15))
 for g,(a,l) in f['hmtx'].metrics.items():f['hmtx'][g]=(b['hmtx'][g][0],l)
 f['GPOS']=b['GPOS']
 for n in f['name'].names:
  if n.nameID in(1,3,4,6,16):n.string=n.toUnicode().replace('Vatra Slab','Vatra Slab v2').replace('VatraSlab','VatraSlabV2')
 f.save(D/f'VatraSlab2-{w}.ttf');print(w,f['name'].getDebugName(4),f['name'].getDebugName(6))
