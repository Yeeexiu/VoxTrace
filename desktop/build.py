from pathlib import Path
from zipfile import ZipFile, ZIP_DEFLATED
import hashlib, os, shutil, subprocess, sys, urllib.request

src=Path(__file__).resolve().parents[1]
desktop=src/'desktop'
cache=Path(sys.argv[1]).resolve() if len(sys.argv)>1 else src/'.kits'
cache.mkdir(exist_ok=True)
out=src/'dist'
out.mkdir(exist_ok=True)
root=out/'VoxTrace'
if root.exists():
    raise SystemExit("Move the previous dist/VoxTrace build before rebuilding.")
app=root/'desktop'
engine=root/'breeze-tts'
runtime=root/'runtime'

def kit(name,url,digest):
    f=cache/name
    if not f.exists():
        urllib.request.urlretrieve(url,f)
    if hashlib.sha256(f.read_bytes()).hexdigest()!=digest.lower():
        raise ValueError("Unexpected SHA-256: "+name)
    return ZipFile(f)

py=kit('python.zip','https://www.python.org/ftp/python/3.12.10/python-3.12.10-embed-amd64.zip','4ACBED6DD1C744B0376E3B1CF57CE906F9DC9E95E68824584C8099A63025A3C3')
pip=kit('installer.whl','https://files.pythonhosted.org/packages/c9/bc/b7db44f5f39f9d0494071bddae6880eb645970366d0a200022a1a93d57f5/pip-25.0.1-py3-none-any.whl','C46EFD13B6AA8279F33F2864459C8CE587EA6A1A59EE20DE055868D8F7688F7F')
wv=kit('webview.zip','https://api.nuget.org/v3-flatcontainer/microsoft.web.webview2/1.0.2903.40/microsoft.web.webview2.1.0.2903.40.nupkg','EF128016DD1E51C59178C827ED5B8AA3322C57AFA8675D930F8109505542AD74')
sox=cache/'sox-1.5.0-py3-none-any.whl'
if not sox.exists():
    subprocess.run([sys.executable,'-m','pip','wheel','--no-deps','sox==1.5.0','-w',str(cache)],check=True)
app.mkdir(parents=True)
py.extractall(runtime)
pip.extractall(runtime/'installer')
(runtime/'python312._pth').write_text('python312.zip\n.\npackages\ninstaller\nimport site\n',encoding='ascii')
shutil.copy(sox,app)
for role in (desktop/'presets').iterdir():
    if not role.is_dir() or len(role.name)!=32:
        continue
    dest=app/'presets'/role.name
    dest.mkdir(parents=True)
    for name in ['role.json','voice.wav']:
        shutil.copy(role/name,dest/name)
for f in ['lib/net462/Microsoft.Web.WebView2.Core.dll','lib/net462/Microsoft.Web.WebView2.WinForms.dll','runtimes/win-x64/native/WebView2Loader.dll','LICENSE.txt','NOTICE.txt']:
    (app/Path(f).name).write_bytes(wv.read(f))
for f in ['server.py','windows.txt','MODEL-LICENSE.txt']:
    shutil.copy(desktop/f,app)
shutil.copy(desktop/'VoxTrace.exe.config',root/'VoxTrace.exe.config')
for f in ['LICENSE','NOTICE','WINDOWS.md']:
    shutil.copy(src/f,root)
for folder in ['breeze_infer','models','configs']:
    for f in (src/folder).rglob('*'):
        if f.suffix in ['.py','.html','.json'] and '__pycache__' not in f.parts:
            dest=engine/f.relative_to(src)
            dest.parent.mkdir(parents=True,exist_ok=True)
            shutil.copy(f,dest)
# Publish the actual project address only when building from its own repository.
import re
repo=os.getenv('VOXTRACE_REPOSITORY') or os.getenv('GITHUB_REPOSITORY','')
if not repo and (src/'.git').exists():
    remote=subprocess.run(['git','remote','get-url','origin'],cwd=src,capture_output=True,text=True)
    repo=re.sub(r'^(https://github.com/|git@github.com:)', '',remote.stdout.strip()).removesuffix('.git')
if re.fullmatch(r'[a-zA-Z0-9-]+/[a-zA-Z0-9_][a-zA-Z0-9_.-]*',repo) and repo.lower()!='breezeblue-ai/breeze-tts':
    html=engine/'breeze_infer/web.html'
    page=html.read_text(encoding='utf-8')
    (app/'repository.txt').write_text(repo,encoding='ascii')
    link=f'https://github.com/{repo}'
    page=page.replace('<div class="terms">',f'<p>项目主页<br><a href="{link}" target="_blank" rel="noopener" style="overflow-wrap:anywhere">{link}</a></p><div class="terms">',1)
    html.write_text(page,encoding='utf-8')
elif os.getenv('GITHUB_EVENT_NAME')=='release':
    raise ValueError('Missing VoxTrace GitHub project address')
csc=Path(os.environ['WINDIR'])/'Microsoft.NET/Framework64/v4.0.30319/csc.exe'
subprocess.run([str(csc),'/nologo','/target:winexe','/platform:x64','/codepage:65001','/win32icon:'+str(desktop/'voxtrace.ico'),'/out:VoxTrace.exe','/r:System.Net.Http.dll','/r:System.Web.Extensions.dll','/r:desktop/Microsoft.Web.WebView2.Core.dll','/r:desktop/Microsoft.Web.WebView2.WinForms.dll',str(desktop/'Studio.cs')],cwd=root,check=True)
with ZipFile(out/'VoxTrace-Windows-x64.zip','w',ZIP_DEFLATED) as z:
    for f in root.rglob('*'):
        if f.is_file():
            z.write(f,f.relative_to(out))
