"""Makes STS2-HeroStudio.exe next to the launcher. Needs: pip install pyinstaller pywebview pillow numpy
python build_exe.py [folder for the exe]"""
import sys,re,tempfile,subprocess,shutil
from pathlib import Path
E=Path(__file__).resolve().parent;OUT=Path(sys.argv[1] if len(sys.argv)>1 else E.parent).resolve();W=Path(tempfile.mkdtemp());V=re.search(r"VERSION='([\d.]+)'",(E/'studio.py').read_text(encoding='utf8'))[1];n=tuple(map(int,(V+'.0').split('.')))
(W/'version.txt').write_text(f"VSVersionInfo(ffi=FixedFileInfo(filevers={n},prodvers={n}),kids=[StringFileInfo([StringTable('040904B0',[StringStruct('FileDescription','Slay the Spire 2 Hero Studio'),StringStruct('ProductName','STS2 Hero Studio'),StringStruct('FileVersion','{V}'),StringStruct('ProductVersion','{V}')])]),VarFileInfo([VarStruct('Translation',[1033,1200])])])",encoding='utf8')
D=W/'data';(D/'kit').mkdir(parents=True);shutil.copytree(E/'web',D/'web');shutil.copytree(E/'assets',D/'assets');shutil.copy2(E/'icon.ico',D)
for f in (E/'kit').glob('*.dll'):shutil.copy2(f,D/'kit')
for f in E.glob('*.py'):
 if not f.name.startswith(('test_','build_')):shutil.copy2(f,W)
a=[sys.executable,'-m','PyInstaller','--noconfirm','--clean','--onefile','--windowed','--name','STS2-HeroStudio','--icon',str(D/'icon.ico'),'--version-file',str(W/'version.txt'),'--distpath',str(OUT),'--workpath',str(W/'build'),'--specpath',str(W),'--paths',str(W)]
for d in('web','assets','kit'):a+=['--add-data',f'{D/d};{d}']
a+=['--add-data',f'{D/"icon.ico"};.']
for m in('tkinter','unittest','pydoc_data','PyQt5','PyQt6','PySide6','qtpy','gi','cefpython3','PIL.ImageTk','PIL._avif'):a+=['--exclude-module',m]
subprocess.run(a+[str(W/'studio.py')],check=True,cwd=W);shutil.rmtree(W,ignore_errors=True);f=OUT/'STS2-HeroStudio.exe'
import json,hashlib;(OUT/'studio.json').write_text(json.dumps(dict(version=V,file=f.name,sha256=hashlib.sha256(f.read_bytes()).hexdigest(),size=f.stat().st_size),indent=2)+'\n',encoding='utf8') # studios learn about the update from it
print(V,round(f.stat().st_size/1e6,1),'MB')
