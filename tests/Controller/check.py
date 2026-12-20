# Python 3.10+, Cuphead.exe GOG 1.3.4 x64, Unity 2017.4.9f1 controller tests on .NET 10.
"""Compile the production wire and edge logic without loading the game or Rewired."""
from pathlib import Path
import subprocess
import tempfile

tests = Path(__file__).resolve().parent
source = tests.parent.parent / "src"
text = (source / "Sync/RemoteInput.cs").read_text(encoding="utf-8-sig")
# The next class owns Unity and Rewired integrations. Fail visibly if the boundary changes.
boundary = text.index("    public static class RemoteInput")
end = text.rindex("\n    }", 0, boundary) + len("\n    }")
controller = text[:end].replace("using HarmonyLib;", "") + "\n}\n"
for name in ("PadState", "VirtualPad"):
    if controller.count("public sealed class " + name) != 1:
        raise ValueError(f"Missing the production {name} type")

with tempfile.TemporaryDirectory(prefix="cuphead-input-") as temp:
    root = Path(temp)
    (root / "Controller.cs").write_text(controller, encoding="utf-8")
    (root / "Program.cs").write_bytes((tests / "Program.cs").read_bytes())
    (root / "Protocol.cs").write_bytes((source / "Net/Protocol.cs").read_bytes())
    (root / "Controller.csproj").write_text("""<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <OutputType>Exe</OutputType>
    <TargetFramework>net10.0</TargetFramework>
    <LangVersion>7.3</LangVersion>
    <ImplicitUsings>disable</ImplicitUsings>
    <Nullable>disable</Nullable>
  </PropertyGroup>
</Project>
""", encoding="utf-8")
    subprocess.run(["dotnet", "run", "-c", "Release", "--project", "Controller.csproj"],
                   cwd=root, check=True, timeout=150)
