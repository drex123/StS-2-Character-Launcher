"""The table of characters in README.en.md, from catalog.json. Run it after --pack: python launcher/readme_en.py"""
import json
from pathlib import Path
R=Path(__file__).resolve().parent.parent
EN={'Kaidannyk':('The Chainbearer','A prisoner in a ragged robe. His chains either protect him or bind and tear his enemies. 91 cards, his own relics and potions.'),
 'Kotlyar':('The Boilermaker','Empty plate armor with a steam engine on its back and a gun under its arm. Pressure strengthens every hit, Rounds are spent on shots. 86 cards, 9 relics, 3 potions.'),
 'Severyn':('Severyn','A vampire nobleman with two forms. He wounds his enemies, drinks their blood and lets out the beast within. 91 cards, 9 relics, 3 potions.')}
a,b='<!-- characters -->','<!-- /characters -->';f=R/'README.en.md';t=f.read_text(encoding='utf8');i,j=t.index(a),t.index(b);rows=''
for h in json.loads((R/'catalog.json').read_text(encoding='utf-8-sig'))['characters']:
 n,d=EN.get(h['id'],(h['id'],''))
 if not d:print('no English description:',h['id'])
 rows+=f'| <img src="{h["image"]}" width="220"> | **{n}** | {h["version"]} | {d} |\n'
f.write_text(t[:i]+a+'\n| | Character | Version | Description |\n|---|---|---|---|\n'+rows+t[j:],encoding='utf8',newline='\n')
