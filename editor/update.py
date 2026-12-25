"""The studio updates itself: studio.json in the repository names the newest version and the checksum of its exe."""
import sys,os,re,json,time,hashlib,threading,subprocess,urllib.request
from pathlib import Path
import store
BASE='https://raw.githubusercontent.com/drex123/StS-2-Character-Launcher/HEAD/'
if re.match(r'http://127\.0\.0\.1:\d+/',os.environ.get('HEROSTUDIO_UPDATE','')):BASE=os.environ['HEROSTUDIO_UPDATE'] # tests
EXE=Path(sys.executable) if getattr(sys,'frozen',False) else None;OLD=EXE and EXE.with_name(EXE.stem+'.old');NEW=EXE and EXE.with_name(EXE.stem+'.new')
now=dict(state='idle',version='',error='');lock=threading.Lock() # idle, new (found, waits for the button), load, ready (needs a restart), bad
num=lambda v:tuple(int(x) for x in re.findall(r'\d+',v)[:3])
def auto():return store.settings().get('autoupdate',True)
def get(name,limit):
 with urllib.request.urlopen(urllib.request.Request(f'{BASE}{name}?t={int(time.time())}',headers={'User-Agent':'STS2-HeroStudio'}),timeout=30) as r:
  d=r.read(limit+1);assert len(d)<=limit,'Файл оновлення завеликий.';return d
def check(version,install=None):
 """looks for a newer version; install: None follows the setting"""
 if not EXE or now['state']=='ready' or not lock.acquire(blocking=False):return
 try:
  i=json.loads(get('studio.json',10000))
  if num(i['version'])<=num(version):now.update(state='idle',version='',error='');return
  now.update(state='new',version=i['version'],error='')
  if not (auto() if install is None else install):return
  now['state']='load';assert re.fullmatch(r'[\w.\-]+\.exe',i['file']),'Неправильний опис оновлення.'
  d=get(i['file'],150_000_000);assert len(d)==i['size'] and hashlib.sha256(d).hexdigest()==i['sha256'] and d[:2]==b'MZ','Файл оновлення пошкоджено або GitHub ще не оновився. Спробуй за кілька хвилин.'
  NEW.write_bytes(d);OLD.unlink(missing_ok=True);os.replace(EXE,OLD) # a running exe may be renamed, not overwritten
  try:os.replace(NEW,EXE)
  except OSError:os.replace(OLD,EXE);raise
  now['state']='ready'
 except Exception as e:
  print('update:',repr(e));now.update(state='bad',error=str(e) if isinstance(e,AssertionError) else 'Немає зв’язку з GitHub.' if isinstance(e,urllib.error.URLError) else 'Не вдалося замінити програму. Перевір, чи можна записувати в її теку.')
 finally:
  lock.release()
  try:NEW.unlink(missing_ok=True)
  except OSError:pass
def watch(version):
 """at the start and every half an hour"""
 def work():
  for _ in range(20):
   try:OLD.unlink(missing_ok=True);break
   except OSError:time.sleep(1)
  while True:check(version);time.sleep(1800)
 if EXE:threading.Thread(target=work,daemon=True).start()
def restart():
 """starts the new exe; it waits until this one is gone"""
 subprocess.Popen([str(EXE),'--after',str(os.getppid())],cwd=EXE.parent,env=dict(os.environ,PYINSTALLER_RESET_ENVIRONMENT='1'))
def wait_for(pid):
 import ctypes
 k=ctypes.windll.kernel32;k.OpenProcess.restype=ctypes.c_void_p;h=k.OpenProcess(0x100000,False,pid)
 if h:k.WaitForSingleObject(ctypes.c_void_p(h),20000);k.CloseHandle(ctypes.c_void_p(h))
