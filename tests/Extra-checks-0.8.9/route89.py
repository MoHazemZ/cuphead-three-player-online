# Python 3.12 / Cuphead.exe GOG 1.3.4 x64 / Unity 2017.4.9f1. Exercise the actual UDP session sources without a game launch.
from pathlib import Path
import subprocess as sp,tempfile,shutil,sys,json
root=Path(__file__).resolve().parent
repo=Path.cwd().resolve()
dotnet=Path(shutil.which('dotnet'))
sdk=dotnet.parent/'sdk'/sp.check_output(['dotnet','--version'],text=True).strip()
ref=sorted((dotnet.parent/'packs/Microsoft.NETCore.App.Ref').glob('10.*/ref/net10.0'))[-1]
with tempfile.TemporaryDirectory(dir=root,prefix='route89-') as td:
 d=Path(td).resolve()
 assert d.parent==root
 t=(repo/'src/Net/Transport.cs').read_text(encoding='utf-8-sig')
 body=t[:t.index('    /// <summary>Steam P2P')].replace('using Steamworks;', '')+'}\n'
 (d/'Udp.cs').write_text(body,encoding='utf-8')
 s=(repo/'tests/Session/GameStubs.cs').read_text(encoding='utf-8-sig')
 (d/'Stub.cs').write_text(s[:s.index('    public interface IDatagramTransport')]+s[s.index('    public static class SteamSupport'):],encoding='utf-8')
 def run(cmd,timeout):
  result=sp.run(cmd,cwd=d,timeout=timeout,stderr=sp.STDOUT)
  if result.returncode:sys.exit(1)
 def build(kind,dll,sources):
  args=['/nologo','/nostdlib+','/langversion:7.3','/optimize+','/target:'+kind,'/out:'+dll]
  args+=['/reference:"'+str(p)+'"' for p in ref.glob('*.dll')]+['"'+str(f)+'"' for f in sources]
  (d/'csc.rsp').write_text('\n'.join(args),encoding='utf-8')
  run([dotnet,sdk/'Roslyn/bincore/csc.dll','@csc.rsp'],260)
 build('library','SeatPeer.dll',[repo/'src/Net'/n for n in ['Protocol.cs','PathProbe.cs','Connection.cs','LinkHealth.cs','Intermission.cs','RoomAccess.cs','Session.cs']]+['Udp.cs','Stub.cs',root/'SeatPeer89.cs'])
 build('exe','SeatRun.dll',[root/'SeatRun89.cs'])
 (d/'SeatRun.runtimeconfig.json').write_text(json.dumps({'runtimeOptions':{'tfm':'net10.0','framework':{'name':'Microsoft.NETCore.App','version':'10.0.0'}}}),encoding='utf-8')
 run([dotnet,d/'SeatRun.dll'],235)
