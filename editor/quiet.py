"""Asks the game's own engine for data without showing the game: no window, no sound, no Steam, and nothing of the player's saves is opened for writing."""
import json,os,shutil,subprocess,time,tempfile
from pathlib import Path
import store
def mine(mods):
 """a private folder in place of %APPDATA%: a copy of the player's settings and of the translation, without any saves"""
 A=Path(os.environ['APPDATA'])/'SlayTheSpire2';T=Path(tempfile.mkdtemp(prefix='sts2-read-'));U=T/'SlayTheSpire2'
 S=sorted([*A.glob('steam/*/settings.save'),*A.glob('default/*/settings.save')],key=lambda f:(f.parent.parent.name=='steam',f.stat().st_mtime));s={}
 for f in reversed(S):
  try:s=json.loads(f.read_text(encoding='utf-8-sig'));break
  except Exception:pass
 s.update(seen_ea_disclaimer=True,skip_intro_logo=True,fullscreen=False,volume_master=0,volume_bgm=0,volume_sfx=0,volume_ambience=0,vsync='off',fps_limit=500,limit_fps_in_background=False);s.setdefault('schema_version',8)
 s['mod_settings']=dict(mods_enabled=True,mod_list=[m for m in ((s.get('mod_settings') or {}).get('mod_list') or []) if m.get('id') not in mods])
 (U/'default/1').mkdir(parents=True);(U/'default/1/settings.save').write_text(json.dumps(s,ensure_ascii=False),encoding='utf8')
 if (A/'localization_override').is_dir():shutil.copytree(A/'localization_override',U/'localization_override')
 return T
now=dict(p=None,t=None)
def stop():
 """the studio is closing: ends the engine; True when there was one"""
 p=now["p"]
 if not p or p.poll() is not None:return False
 p.kill();p.wait(10)
 for _ in range(10):
  shutil.rmtree(now["t"],ignore_errors=True)
  if not now["t"].exists():break
  time.sleep(.2)
 return True
def run(game,words,mods,limit=300):
 """Starts the engine without a display and waits for its end. False: it had to be stopped."""
 T=mine(mods);env=dict(os.environ,APPDATA=str(T))
 for k in('SteamAppId','SteamGameId'):env.pop(k,None)
 try:
  p=subprocess.Popen([str(Path(game)/'SlayTheSpire2.exe'),'--headless','--force-steam=off','--',*map(str,words)],cwd=game,env=env,stdin=subprocess.DEVNULL,stdout=subprocess.DEVNULL,stderr=subprocess.DEVNULL,creationflags=store.NOWIN|getattr(subprocess,'BELOW_NORMAL_PRIORITY_CLASS',0));now.update(p=p,t=T)
  try:p.wait(limit);return True
  except subprocess.TimeoutExpired:p.kill();p.wait();return False
 finally:
  L=T/'SlayTheSpire2/logs/godot.log'
  if L.exists():shutil.copy2(L,store.HOME/'game-read.log')
  for _ in range(10):
   shutil.rmtree(T,ignore_errors=True)
   if not T.exists():break
   time.sleep(.3)
