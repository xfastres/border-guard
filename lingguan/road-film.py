"""Old wrapper name. Only accepts a current 60 Hz FrostRoad tape."""
from pathlib import Path
import runpy
if __name__=='__main__':
    runpy.run_path(str(Path(__file__).resolve().with_name('loom-film.py')),run_name='__main__')
