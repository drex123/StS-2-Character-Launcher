"""The stable game for the compiler: what its libraries contain, without code (package Book.StS2.RefLib from nuget.org). The installed game is the beta.
Used by options-mod, gallery-mod and the heroes' compile.py: a library for RANGE is built with /define:STABLE against FILES."""
import hashlib,io,urllib.request,zipfile
from pathlib import Path
VERSION='0.111.1';RANGE='0.111.1-0.113.0' # from this game version and below that one; the folder name in builds/, see Builds.cs
NEWEST='0.115.0'
SHA='b018b2d881767298abc98dc3b797a0b14af30f3c229f47545e60a1dcf1b676ef'
def files(): # {library name: path}
 to=Path(__file__).resolve().parent/'bin'/('stable-game-'+VERSION)
 if not (to/'GodotSharp.dll').exists():
  d=urllib.request.urlopen(f'https://api.nuget.org/v3-flatcontainer/book.sts2.reflib/{VERSION}/book.sts2.reflib.{VERSION}.nupkg',timeout=120).read()
  assert hashlib.sha256(d).hexdigest()==SHA,'the package is not the one that was checked'
  to.mkdir(parents=True,exist_ok=True);z=zipfile.ZipFile(io.BytesIO(d))
  for n in('sts2','0Harmony','GodotSharp'):(to/(n+'.dll')).write_bytes(z.read(f'ref/net9.0/{n}.dll'))
 return {n:to/(n+'.dll') for n in('sts2','0Harmony','GodotSharp')}
