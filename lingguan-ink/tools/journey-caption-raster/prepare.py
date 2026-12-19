"""Inject a caption-only test switch into a disposable projection of a pinned commit."""
from pathlib import Path
import hashlib, json, shutil, subprocess, sys

HERE=Path(__file__).resolve().parent
LOCK_PATH=HERE/"source.lock.json"
LOCK=json.loads(LOCK_PATH.read_text(encoding="utf-8"))
REMOTE=LOCK["revision"]
MIRROR=LOCK["mirror"]
ROOT="lingguan-ink/"
PATHS=[ROOT+n for n in ("Code","Main.tscn","project.godot","LingguanInk.csproj","LingguanInk.sln",
       "tools/ward-contact-clip/prepare.py","tools/ward-contact-clip/InkWardContactClip.cs.txt",
       "tools/ward-movie/InkWardMovie.cs.txt")]

def validate_source(repo,ref):
    resolved=subprocess.check_output(["git","-C",str(repo),"rev-parse","--verify","--end-of-options",ref+"^{commit}"],text=True).strip()
    if resolved not in (REMOTE,MIRROR):
        raise ValueError(f"source must be exact R6 {REMOTE} or verified local mirror {MIRROR}; got {resolved}")
    raw=subprocess.check_output(["git","-C",str(repo),"ls-tree","-r","-z","--full-tree",resolved,"--",*PATHS])
    assets={}
    for row in raw.split(b"\0"):
        if not row: continue
        info,path=row.decode("utf-8").split("\t",1)
        mode,kind,sha=info.split()
        if kind!="blob" or mode not in ("100644","100755"):
            raise ValueError(f"not a regular pinned source blob: {path}")
        assets[path]=(mode,sha)
    expected={item["path"]:(item["mode"],item["sha"]) for item in LOCK["files"]}
    if assets!=expected:
        wrong=sorted(path for path in set(assets)|set(expected) if assets.get(path)!=expected.get(path))
        raise ValueError("R6 archived projection differs: "+", ".join(wrong))
    return resolved

def check_export(stage):
    # Do not let worktree attributes/export substitution or local bytes stand
    # in for the verified Git objects. Verify actual archived bytes before edits.
    for item in LOCK["files"]:
        path=stage/item["path"]
        raw=path.read_bytes()
        blob=hashlib.sha1(f"blob {len(raw)}\0".encode()+raw).hexdigest()
        if path.is_symlink() or blob!=item["sha"]:
            raise ValueError("R6 extracted bytes differ: "+item["path"])

def prepare(repo,stage,ref):
    # Verify the immutable projection before creating or modifying any scratch copy.
    exact=validate_source(repo,ref)
    if stage.exists() or stage == repo or repo in stage.parents:
        raise ValueError("create a fresh scratch directory outside the source repo")
    stage.mkdir(parents=True)
    payload=subprocess.check_output(["git","-C",str(repo),"archive",exact,*PATHS])
    subprocess.run(["tar","-xf","-","-C",str(stage)],input=payload,check=True)
    check_export(stage)
    prj=stage/"lingguan-ink"
    def edit(path,old,new):
        s=path.read_text(encoding="utf-8")
        if s.count(old)!=1:
            raise ValueError(f"pinned source anchor moved: {path.name}: {old[:110]!r}")
        path.write_text(s.replace(old,new),encoding="utf-8")
    code=prj/"Code"
    subprocess.run([sys.executable,str(prj/"tools/ward-contact-clip/prepare.py"),str(prj)],check=True)
    edit(code/"InkGame.cs","        PrepareR5ContactClip(userArgs);",
         "        InitR6Caption(userArgs);\n        PrepareR5ContactClip(userArgs);\n        PrepareR6CaptionOutput();")
    edit(code/"InkGame.cs","        _hud.Refresh();\n        if (_shot >= 0)",
         "        _hud.Refresh();\n        QueueR6Caption();\n        if (_shot >= 0)")
    # Exact R6 is still unmodified. This is the only treatment condition, injected
    # in the disposable game, and the old/mask arms restore the original behavior.
    edit(code/"CombatSimulation.cs",'        AddCallout(spawnPos + new Vector2(0, -82), "关底首领 · 墨渊镇关将 现身！", new Color(1.0f, 0.38f, 0.34f), 1.5f);',
         '        if (Journey == null || R6RestoreWorldIntro)\n            AddCallout(spawnPos + new Vector2(0, -82), "关底首领 · 墨渊镇关将 现身！", new Color(1.0f, 0.38f, 0.34f), 1.5f);')
    # Only the test-mask arm suppresses background draws. Keep both public A/B scenes
    # and all their other captions intact; share exactly the original glyph drawing.
    actor=code/"InkActorRenderer.cs"
    s=actor.read_text(encoding="utf-8")
    anchor="        // 9. Crisp floating callouts"
    start=s.index("            float life",s.index(anchor))
    end=s.index("\n        }\n",start)
    method=s[start:end]
    if method.count("DrawString(")!=2 or "22 * c.Scale" not in method:
        raise ValueError("expected unchanged callout raster body")
    s=s[:start]+"            DrawR6OriginalCallout(c);"+s[end:]
    early="        if (_world == null) return;"
    if s.count(early)!=1:
        raise ValueError("expected one actor draw guard")
    s=s.replace(early,early+"""
        if(InkGame.R6CaptionMaskOnly)
        {
            if(InkGame.R6CaptionMaskDraw)
                foreach(var c in _world.Callouts)
                    if(c.Text==InkGame.R6IntroLine)DrawR6OriginalCallout(c);
            return;
        }
""")
    last=s.rfind("}")
    s=s[:last]+"\n    private void DrawR6OriginalCallout(FloatingCallout c)\n    {\n"+\
        "\n".join(line[4:] for line in method.splitlines())+"\n    }\n"+s[last:]
    actor.write_text(s,encoding="utf-8")
    src=(prj/"tools/ward-movie/InkWardMovie.cs.txt").read_text(encoding="utf-8")
    pilot=src[src.index('    private static InputFrame MovieHand('):src.index('    private void PrepareWardMovie()')]
    (code/"InkR6NaturalPilot.cs").write_text(
        "using Godot;\nusing System;\nusing System.Linq;\nnamespace LingguanInk;\npublic partial class InkGame\n{\n"+pilot+"}\n",
        encoding="utf-8")
    shutil.copy2(HERE/"InkR6CaptionRaster.cs.txt",code/"InkR6CaptionRaster.cs")
    return prj

if __name__=="__main__":
    print(prepare(Path(sys.argv[1]).resolve(),Path(sys.argv[2]).resolve(),sys.argv[3] if len(sys.argv)>3 else REMOTE))
