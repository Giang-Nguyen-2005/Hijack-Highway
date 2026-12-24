"""Make a disposable P04 project. Never modifies the original project."""
from pathlib import Path
import shutil, tempfile
here=Path(__file__).resolve().parent
source=here.parents[1]
dest=Path(tempfile.mkdtemp(prefix='HH-P04-'))
print('Copy:',dest)
if dest.is_relative_to(source): raise RuntimeError('Choose a temp location outside the source tree')
for name in ('Assets','Packages','ProjectSettings'):
    shutil.copytree(source/name,dest/name)
def patch(path,old,new,expected=1):
    p=dest/path
    text=p.read_text(encoding='utf-8-sig')
    if text.count(old)!=expected: raise RuntimeError(f'Unexpected {path}: {old}')
    p.write_text(text.replace(old,new),encoding='utf8')
settings='ProjectSettings/ProjectSettings.asset'
patch(settings,'productName: HIJACK HIGHWAY','productName: HH P04 Lab')
patch(settings,'com.giangstudio.hijackhighway','com.giangstudio.hhp04lab',3)
patch(settings,'enableFrameTimingStats: 0','enableFrameTimingStats: 1')
patch('Assets/_Project/Scripts/Systems/CrashPhotos/CrashPhotoCapture.cs',
      'using var sample = captureSample.Auto();','global::P04Probe.capture = true;\n            using var sample = captureSample.Auto();')
patch('Assets/_Project/Scripts/Core/GameSessionManager.cs','AutoStartNextReload = true;',
      'global::P04Probe.retry = true;\n            AutoStartNextReload = true;')
shutil.copyfile(here/'P04Probe.cs',dest/'Assets/P04Probe.cs')
editor=dest/'Assets/Editor'
editor.mkdir(exist_ok=True)
shutil.copyfile(here/'P04BuildReport.cs',editor/'P04BuildReport.cs')
print('Ready. Open ONLY this copy in Unity:',dest)

