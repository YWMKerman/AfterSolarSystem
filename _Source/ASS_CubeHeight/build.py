"""Build against a local KSP 1.12 installation; .NET SDK required, no NuGet packages."""
from pathlib import Path
import argparse, json, shutil, subprocess

parser = argparse.ArgumentParser()
parser.add_argument('--ksp-root', type=Path, required=True)
parser.add_argument('--output', type=Path, required=True, help='Output path ending in ASS_CubeHeight.dll')
args = parser.parse_args()
if args.output.name != 'ASS_CubeHeight.dll':
    raise SystemExit('Output filename must be ASS_CubeHeight.dll to preserve assembly identity.')
root = args.ksp_root.resolve()
managed = next((p for p in [root / 'KSP.app/Contents/Resources/Data/Managed', root / 'KSP_x64_Data/Managed', root / 'KSP_Data/Managed'] if (p / 'Assembly-CSharp.dll').exists()), None)
if managed is None:
    raise SystemExit('Cannot find the game Managed directory under --ksp-root.')
dotnet = shutil.which('dotnet') or '/usr/local/share/dotnet/dotnet'
sdks = subprocess.check_output([dotnet, '--list-sdks'], text=True).strip().splitlines()
sdk_version, sdk_parent = sdks[-1].split(' [', 1)
csc = Path(sdk_parent.rstrip(']')) / sdk_version / 'Roslyn/bincore/csc.dll'
references = [managed / f for f in ['mscorlib.dll', 'System.dll', 'System.Core.dll', 'Assembly-CSharp.dll', 'Assembly-CSharp-firstpass.dll', 'UnityEngine.dll', 'UnityEngine.CoreModule.dll', 'UnityEngine.PhysicsModule.dll', 'UnityEngine.UI.dll', 'UnityEngine.UIModule.dll', 'UnityEngine.AssetBundleModule.dll']]

references += [root / 'GameData/Kopernicus/Plugins' / n for n in ['Kopernicus.dll','Kopernicus.Parser.dll']]

for reference in references:
    if not reference.is_file(): raise SystemExit('Missing reference: ' + str(reference))
args.output.parent.mkdir(parents=True, exist_ok=True)
command = [dotnet, str(csc), '/nologo', '/noconfig', '/nostdlib+', '/target:library', '/platform:anycpu', '/langversion:7.3', '/optimize+', '/deterministic+', '/warnaserror+', '/out:' + str(args.output.resolve())]
command += ['/reference:' + str(p) for p in references]
command += [str(p) for p in sorted(Path(__file__).parent.glob('*.cs'))]
subprocess.run(command, check=True)
print('Built ' + str(args.output.resolve()))
