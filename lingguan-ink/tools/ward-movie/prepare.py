"""Run only against a fresh SCRATCH copy of lingguan-ink; do not change production source."""
from pathlib import Path
import shutil,sys
prj=Path(sys.argv[1]).resolve()
f=prj/'Code/InkGame.cs'
text=f.read_text()
for anchor,append in [('        var userArgs = OS.GetCmdlineUserArgs();','\n        if(Array.IndexOf(userArgs,"--ink-ward-movie")>=0)PrepareWardMovie();'),('        if (_growthPreview >= 0) frame = GrowthPreviewInput();','\n        if(_wardMovie)frame=WardMovieFrame();'),('        _journal?.Observe(Sim);','\n        if(_wardMovie)ObserveMovieFrame();')]:
 if text.count(anchor)!=1:sys.exit('unexpected code; abort')
 text=text.replace(anchor,anchor+append.replace('if(Array.', 'if(System.Array.'))
if (prj/'Code/InkWardMovie.cs').exists():sys.exit('already prepared')
shutil.copyfile(Path(__file__).parent/'InkWardMovie.cs.txt',prj/'Code/InkWardMovie.cs')
f.write_text(text)
