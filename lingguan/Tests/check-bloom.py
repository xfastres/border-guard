"""Compile only the actual draft/proc/save logic with .NET 8, outside the Godot project."""
from pathlib import Path
import shutil
import subprocess
import tempfile

root = Path(__file__).resolve().parent.parent
with tempfile.TemporaryDirectory(prefix="lingguan-bloom-") as work:
    out = Path(work)
    for name in ("Bloom.cs", "BloomChecks.cs"):
        shutil.copyfile(root / "Code" / name, out / name)
    (out / "Test.csproj").write_text(
        '<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup>'
        '<TargetFramework>net8.0</TargetFramework><OutputType>Exe</OutputType>'
        '<Nullable>enable</Nullable><ImplicitUsings>enable</ImplicitUsings>'
        '</PropertyGroup></Project>', encoding="utf-8")
    (out / "Program.cs").write_text(
        'BloomChecks.Run(); Console.WriteLine("BLOOM PASS");', encoding="utf-8")
    (out / 'NuGet.Config').write_text(
        '<configuration><packageSources><clear /></packageSources></configuration>',encoding="utf-8")
    subprocess.run(["dotnet","run","--project","Test.csproj"],cwd=out,check=True)
