"""Audit pacing in an isolated Godot C# checkout; no production command or user profile."""
import argparse
import os
from pathlib import Path
import shutil
import subprocess

HERE = Path(__file__).resolve().parent
FLAG = "--ink-arrival-probe"
ANCHOR = "        var userArgs = OS.GetCmdlineUserArgs();"


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("project", type=Path, help="the source lingguan-ink directory")
    parser.add_argument("out", type=Path, help="new directory outside project for output and disposable copy")
    parser.add_argument("--godot", default=os.environ.get("GODOT_MONO", "godot"))
    args, probe_args = parser.parse_known_args()
    if probe_args[:1] == ["--"]:
        probe_args = probe_args[1:]
    for arg in probe_args:
        if not arg.startswith(("--seconds=", "--profiles=", "--seeds=", "--schools=", "--views=", "--low=", "--verify=")):
            parser.error(f"unsupported probe option {arg}")
    project = args.project.resolve()
    out = args.out.resolve()
    if out == project or project in out.parents:
        parser.error("write outside the source project")
    if not (project / "project.godot").is_file() or not (project / "Code" / "InkGame.cs").is_file():
        parser.error("the project is not a Lingguan Ink working checkout")
    godot = shutil.which(args.godot) or str(Path(args.godot).resolve())
    version = subprocess.check_output([godot, "--version"], text=True).strip()
    if not version.startswith("4.7.2.") or ".mono." not in version:
        parser.error(f"requires Godot 4.7.2 Mono, found {version}")
    out.mkdir(parents=True, exist_ok=False)
    copy = out / "lingguan-ink"
    copy.mkdir()
    for name in ("Code", "Main.tscn", "LingguanInk.csproj", "LingguanInk.sln", "project.godot"):
        source = project / name
        if source.is_dir():
            shutil.copytree(source, copy / name)
        else:
            shutil.copy2(source, copy / name)
    shutil.copy2(HERE / "ArrivalProbe.cs.txt", copy / "Code" / "ArrivalProbe.cs")
    entry = copy / "Code" / "InkGame.cs"
    code = entry.read_text(encoding="utf-8")
    if code.count(ANCHOR) != 1:
        parser.error("the game tooling entry moved; no patch applied")
    entry.write_text(
        code.replace(ANCHOR, ANCHOR + f'\n        if (System.Array.IndexOf(userArgs,"{FLAG}")>=0) RunBatch(ArrivalProbe.Run);'),
        encoding="utf-8",
    )
    dotnet = os.environ.get("DOTNET_EXE", "dotnet")
    build = [dotnet, "build", "LingguanInk.csproj", "-p:NuGetAudit=false"]
    if "GODOT_FEED" in os.environ:
        build += ["--source", os.environ["GODOT_FEED"]]
    with (out / "build.log").open("w", encoding="utf-8") as log:
        subprocess.run(build, cwd=copy, stdout=log, stderr=subprocess.STDOUT, check=True)
    profile = str(out / "disposable-profile")
    environment = {**os.environ, "XDG_DATA_HOME": profile, "APPDATA": profile, "LOCALAPPDATA": profile}
    with (out / "run.log").open("w", encoding="utf-8") as log:
        subprocess.run([godot, "--headless", "--path", str(copy), "--", FLAG, *probe_args],
                       cwd=copy, stdout=log, stderr=subprocess.STDOUT, check=True, env=environment)
    receipt = (out / "run.log").read_text(encoding="utf-8")
    if not any(marker in receipt for marker in ("INK ARRIVAL REGRESSION PASS", "INK ARRIVAL PROBE COMPLETE")):
        parser.error("the probe did not complete; see run.log")
    print(out)


if __name__ == "__main__":
    main()
