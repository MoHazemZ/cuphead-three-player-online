# Python 3.12 / Cuphead.exe 1.3.4 GOG x64 / Unity 2017.4.9f1. Inspect dynamic references in the two tested plugins.
from pathlib import Path
import subprocess as sp,tempfile,shutil,re,os
root=Path(__file__).resolve().parent
repo=Path.cwd().resolve()
src=repo/'tools/HookCheck'
built=src/'bin/Release/net10.0'
game=Path(os.environ['CUPHEAD_GAME_DIR']).resolve()
assert (game/'Cuphead_Data/Managed/Assembly-CSharp.dll').is_file(), 'Set CUPHEAD_GAME_DIR to the installed game directory.'
assert all((game/'BepInEx/plugins'/(name+'.dll')).is_file() for name in ('CupheadOnline3P','CupheadGogCompat'))
assert (root/'LookupTargets89.cs').is_file() and (built/'HookCheck.runtimeconfig.json').is_file(), 'Run dotnet build tools/HookCheck -c Release from the mod repository.'
dotnet=Path(shutil.which('dotnet'))
sdk=dotnet.parent/'sdk'/sp.check_output(['dotnet','--version'],text=True).strip()
ref=sorted((dotnet.parent/'packs/Microsoft.NETCore.App.Ref').glob('10.*/ref/net10.0'))[-1]
def work(cmd):
 p=sp.run(cmd,cwd=d,capture_output=True,text=True,timeout=300)
 if p.returncode:print(p.stderr,p.stdout);p.check_returncode()
 return p.stdout
with tempfile.TemporaryDirectory(dir=root,prefix='lookup89-') as td:
 d=Path(td).resolve()
 assert d.parent==root
 source=(src/'Program.cs').read_text(encoding='utf-8-sig')
 source=source.replace('{ skipped++; continue; }','{ skipped++; Console.WriteLine("dynamic " + where + " at IL_" + body[i].Offset.ToString("X4") + " " + call.Name + " " + (Producer(body, i, 1)?.Operand ?? "?")); continue; }')
 assert source.count('dynamic " + where')==2
 (d/'Program.cs').write_text(source)
 shutil.copyfile(built/'HookCheck.runtimeconfig.json',d/'Review.runtimeconfig.json')
 shutil.copyfile(built/'Mono.Cecil.dll',d/'Mono.Cecil.dll')
 def build(program,dll):
  args=['/nologo','/target:exe','/nostdlib+','/langversion:latest','/out:'+dll,'/reference:Mono.Cecil.dll']
  args+=['/reference:"'+str(p)+'"' for p in ref.glob('*.dll')]+[program]
  (d/'csc.rsp').write_text('\n'.join(args))
  print(work([dotnet,sdk/'Roslyn/bincore/csc.dll','@csc.rsp']),end='')
 build('Program.cs','Review.dll')
 output=''
 for name in ('CupheadOnline3P','CupheadGogCompat'):
  output+=work(['dotnet',d/'Review.dll',game/'BepInEx/plugins'/(name+'.dll'),game/'Cuphead_Data/Managed'])
 assert output.count('dynamic ')==13
 print(output)
 (root/'lookup89-summary.txt').write_text(output)
 if (root/'LookupTargets89.cs').exists():
  shutil.copyfile(root/'LookupTargets89.cs',d/'LookupTargets.cs')
  build('LookupTargets.cs','Review.dll')
  evidence=work(['dotnet',d/'Review.dll',game/'Cuphead_Data/Managed'])
  (root/'lookup89-details.txt').write_text(evidence)
  print(evidence)
  assert '36/36 lookup checks passed' in evidence and '29/29' in evidence
