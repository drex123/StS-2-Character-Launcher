"""python roboto.py <folder with the original RobotoSlab-Regular.ttf and RobotoSlab-Bold.ttf>  ->  the files beside this one (needs fontTools)
Roboto Slab (Apache 2.0) drawn at 94 %: at its own size it is larger and a fifth wider than Kreon and Vatra Slab, and long texts leave their frames."""
import sys
from pathlib import Path
from fontTools.ttLib import TTFont
from fontTools.ttLib.scaleUpem import scale_upem
for w in('Regular','Bold'):
 f=TTFont(Path(sys.argv[1])/f'RobotoSlab-{w}.ttf');u=f['head'].unitsPerEm
 for t in('fpgm','prep','cvt ','gasp','hdmx','VDMX','LTSH','DSIG'):
  if t in f:del f[t]
 for g in f['glyf'].glyphs:f['glyf'][g].removeHinting()
 scale_upem(f,round(u*.94));f['head'].unitsPerEm=u;f.save(Path(__file__).with_name(f'RobotoSlab-{w}.ttf'))
