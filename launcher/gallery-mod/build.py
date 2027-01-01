"""python build.py [test] [game folder]  ->  bin/LauncherGallery.dll for the beta, bin/stable/LauncherGallery.dll for the stable game (needs the .NET SDK and the game)"""
import subprocess,sys,glob
from pathlib import Path
here=Path(__file__).parent;args=[a for a in sys.argv[1:] if a!='test'];test='test' in sys.argv
game=Path(args[0] if args else r'H:\SteamLibrary\steamapps\common\Slay the Spire 2')/'data_sts2_windows_x86_64'
refs=['System.Private.CoreLib','System.Runtime','System.Collections','netstandard','sts2','0Harmony','GodotSharp','System.Linq','System.Threading','System.Threading.Tasks','System.Runtime.Extensions','System.Console','System.Reflection','System.Collections.Concurrent','System.Text.RegularExpressions','System.Reflection.Primitives','System.Reflection.Emit.ILGeneration']
csc=sorted(glob.glob(r'C:\Program Files\dotnet\sdk\*\Roslyn\bincore\csc.dll'),key=lambda p:[int(x) for x in p.split('sdk\\')[1].split('\\')[0].split('.') if x.isdigit()])[-1]
out=here/('bin-test' if test else 'bin');out.mkdir(exist_ok=True)
sys.path.insert(0,str(here.parent));import stable
def build(to,lib,*more):
 to.mkdir(exist_ok=True)
 return subprocess.call(['dotnet',csc,'/nologo','/target:library','/nostdlib+','/optimize+','/langversion:latest','/nowarn:CS8632;CS1701',f'/out:{to/"LauncherGallery.dll"}']+[f'/reference:{lib.get(r,game/(r+".dll"))}' for r in refs if (game/(r+'.dll')).exists()]+list(more)+[str(here/'Gallery.cs')]+([str(here/'Check.cs')] if test else []))
sys.exit(build(out,{}) or (0 if test else build(out/'stable',stable.files(),'/define:STABLE')))
