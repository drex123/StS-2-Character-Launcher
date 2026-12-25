"""python build.py [game folder] [test] -> the library. Only for changing the kit itself; the editor uses the ready library."""
import subprocess,sys,glob,re
from pathlib import Path
here=Path(__file__).resolve().parent;sys.path.insert(0,str(here.parent));import store;TEST='test' in sys.argv;A=[a for a in sys.argv[1:] if a!='test'];game=Path(A[0] if A else store.need_game())/'data_sts2_windows_x86_64'
h=(here/'hooks.txt').read_text(encoding='utf8');s=(here/'Hooks.cs').read_text(encoding='utf8')
for tag,me,n in(('//POWER','Owner','Amount'),('//RELIC','Me','1')):s=s.replace(tag,re.sub(r'\bAMOUNT\b',n,re.sub(r'\bME\b',me,h)))
(here/'Hooks.g.cs').write_text(s,encoding='utf8')
refs=['System.Private.CoreLib','System.Runtime','System.Collections','netstandard','sts2','0Harmony','GodotSharp','System.Linq','System.Threading','System.Threading.Tasks','System.Runtime.Extensions','System.Reflection','System.Reflection.Emit','System.Reflection.Primitives','System.Reflection.Emit.ILGeneration','System.Collections.Concurrent','System.Text.Json','System.Text.RegularExpressions','System.Memory','System.Console']
csc=sorted(glob.glob(r'C:\Program Files\dotnet\sdk\*\Roslyn\bincore\csc.dll'),key=lambda p:[int(x) for x in p.split('sdk\\')[1].split('\\')[0].split('.') if x.isdigit()])[-1]
sys.exit(subprocess.call(['dotnet',csc,'/nologo','/target:library','/nostdlib+','/optimize+','/deterministic+','/langversion:latest','/nowarn:CS8632;CS1701',f'/out:{here/("test/" if TEST else "")/"HeroKit_template_name_that_the_editor_replaces.dll"}']+[f'/reference:{game/(r+".dll")}' for r in refs if (game/(r+'.dll')).exists()]+[str(here/f) for f in('Kit.cs','Models.cs','Acts.cs','Hooks.g.cs','Look.cs','Edits.cs','Export.cs')]+([str(here/'test/Trial.cs')] if TEST else [])))
