"""Build v3 from launcher faces. Tracking measured on the two lines and title of Роздерти."""
from pathlib import Path
import unicodedata
from fontTools.ttLib import TTFont

root = Path(__file__).parent
for style, spacing in [('Regular', 27), ('Bold', 24)]:
    src = root / f'VatraSlab-{style}.ttf'
    dest = root / f'VatraSlab3-{style}.ttf'
    f = TTFont(src, recalcTimestamp=False, recalcBBoxes=False)
    assert f['head'].unitsPerEm == 1000
    glyphs = {g for cp, g in f.getBestCmap().items()
              if unicodedata.category(chr(cp))[0] not in 'MC'}
    metrics = f['hmtx'].metrics
    for glyph in glyphs:
        advance, bearing = metrics[glyph]
        if advance > 0:
            metrics[glyph] = advance + spacing, bearing
    f['hhea'].advanceWidthMax = max(w for w, _ in metrics.values())
    f['hhea'].minRightSideBearing = min(w - lsb - (getattr(f['glyf'][g], 'xMax', 0) - getattr(f['glyf'][g], 'xMin', 0))
                                          for g, (w, lsb) in metrics.items() if f['glyf'][g].numberOfContours)
    f['OS/2'].recalcAvgCharWidth(f)
    for rec in f['name'].names:
        if rec.nameID in (1, 3, 4, 6, 16):
            value = rec.toUnicode().replace('Vatra Slab', 'Vatra Slab v3').replace('VatraSlab-', 'VatraSlab3-')
            rec.string = value.encode(rec.getEncoding())
    # Eliminate internal seams and blunt the narrow ink traps before MSDF generation.
    from fontTools.ttLib.removeOverlaps import removeOverlaps
    from fontTools.ttLib.tables._g_l_y_f import GlyphCoordinates
    names = {c:f.getBestCmap()[ord(c)] for c in 'ДдГгМм'}
    removeOverlaps(f, [names[c] for c in 'ДдГг'])
    for c, name in names.items():
        g = f['glyf'][name]
        assert g.numberOfContours == (2 if c in 'Дд' else 1)
        if c in 'Гг':
            continue
        points, flags, ends = [], bytearray(), []
        for i, (x,y) in enumerate(g.coordinates):
            if c in 'Мм' and i in (18,21):
                # Follow both sides of the diagonal to a flat, printable join.
                dx,dy=g.coordinates[19 if i==18 else 20]
                depth=95 if c=='М' else 72
                pair=[(x,y-depth),(round(x+(dx-x)*depth/(y-dy)),y-depth)]
                points.extend(pair if i==18 else pair[::-1])
                flags.extend([1,1])
            elif c in 'Дд' and 120<x<165 and 400<y<630:
                # Small radius beneath the left serif, with a continuous top edge.
                points.extend([(x-1,y-14),(x,y),(x-14,y)])
                flags.extend([1,0,1])
            else:
                points.append((x,y))
                flags.append(g.flags[i] & 1)
            if i in g.endPtsOfContours:
                ends.append(len(points)-1)
        g.coordinates, g.flags, g.endPtsOfContours = GlyphCoordinates(points), flags, ends
    # Unify intersecting strokes before distance-field generation.
    cleanup = [f.getBestCmap()[ord(ch)] for ch in 'ҐЄЖИЙЛПЦЧШЩЬґєжийлнптцчшщьgs*']
    removeOverlaps(f, cleanup)
    # A nearly vertical, sub-unit reversal below the hook produces a false
    # distance-field edge through and beyond the dot. Preserve the dot itself.
    q = f['glyf']['question']
    assert q.endPtsOfContours == [36, 48] and q.flags[36] & 1
    q.coordinates = GlyphCoordinates(list(q.coordinates[:33]) + list(q.coordinates[36:]))
    q.flags = q.flags[:33] + q.flags[36:]
    q.endPtsOfContours = [33,45]
    changed = set(names.values()) | set(cleanup) | {'question'}
    f.save(dest)
    old, new = TTFont(src), TTFont(dest)
    assert all(old['glyf'][k].compile(old['glyf']) == new['glyf'][k].compile(new['glyf']) for k in old.getGlyphOrder() if k not in changed)
    assert all(old.getTableData(k) == new.getTableData(k) for k in ('GPOS','kern','GSUB') if k in old)
    for c in 'Роздерти Завдайте 5 шкоди. Накладіть 3 Кровотечі.':
        g = new.getBestCmap()[ord(c)]
        assert new['hmtx'][g][0] - old['hmtx'][g][0] == spacing
    print(style, new['name'].getDebugName(1), spacing)
