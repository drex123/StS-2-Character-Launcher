"""python build.py [test] [game folder]  ->  bin/UkrainianLanguage.dll (goes into the launcher), bin/UkrainianFont.dll (goes into translation/ukrainian.zip), bin/stable/ the same two for the stable game (needs the .NET SDK and the game)"""
import subprocess,sys,glob
from pathlib import Path
here=Path(__file__).parent;args=[a for a in sys.argv[1:] if a!='test'];test='test' in sys.argv
game=Path(args[0] if args else r'H:\SteamLibrary\steamapps\common\Slay the Spire 2')/'data_sts2_windows_x86_64'
refs=['System.Private.CoreLib','System.Runtime','System.Collections','netstandard','sts2','0Harmony','GodotSharp','System.Linq','System.Threading','System.Threading.Tasks','System.Runtime.Extensions','System.Console','System.Reflection','System.Text.Json','System.Memory','SmartFormat','System.Collections.Concurrent','System.Reflection.Primitives','System.Reflection.Emit.ILGeneration']
csc=sorted(glob.glob(r'C:\Program Files\dotnet\sdk\*\Roslyn\bincore\csc.dll'),key=lambda p:[int(x) for x in p.split('sdk\\')[1].split('\\')[0].split('.') if x.isdigit()])[-1]
out=here/('bin-test' if test else 'bin');out.mkdir(exist_ok=True)
sys.path.insert(0,str(here.parent));import stable
def build(name,source,*more,to=out,lib={}):
 to.mkdir(exist_ok=True)
 return subprocess.call(['dotnet',csc,'/nologo','/target:library','/nostdlib+','/optimize+','/langversion:latest','/nowarn:CS8632;CS1701',f'/out:{to/(name+".dll")}']+[f'/reference:{lib.get(r,game/(r+".dll"))}' for r in refs if (game/(r+'.dll')).exists()]+[f'/resource:{here/"fonts"/f"VatraSlab3-{w}.ttf"},vatra3-{w.lower()}' for w in('Regular','Bold')]+[str(here/x) for x in source]+list(more))
def both(**k):return build('UkrainianLanguage',['Ukrainian.cs','Font.cs']+(['Check.cs'] if test else []),**k) or build('UkrainianFont',['Font.cs'],'/define:REPLACE',**k)
sys.exit(both() or (0 if test else both(to=out/'stable',lib=stable.files())))
