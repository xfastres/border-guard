# Third-party notices

## PixelFX Hit spark

`Code/InkVfxRenderer.cs` adapts the asymmetric flare and short cooling cue
from [PixelFX Hit spark](https://github.com/patch-gg/pixelfx/blob/5294518ce7c72e48b6100a744596e0acf57f2826/src/fx/impacts/hit-spark.js).
PixelFX is copyright © 2026 Patch, with portions copyright © 2026 Hugo Duprez;
see the [retained MIT license](licenses/PixelFX-MIT.txt). The effect's upstream
header credits Hugo Duprez's [Sprite Fusion Impact](https://www.spritefusion.com/pixel-art-vfx/impact).

## PixelFX Whirlpool

`Code/InkWindAshLayer.cs` adapts the winding of the foam arms in
[PixelFX Whirlpool](https://github.com/patch-gg/pixelfx/blob/5294518ce7c72e48b6100a744596e0acf57f2826/src/fx/water/whirlpool.js)
to a two-arm sword wind shader. The upstream header credits Hugo Duprez's
[Sprite Fusion Black Hole](https://www.spritefusion.com/pixel-art-vfx/black-hole).
The same [MIT license and copyright notices](licenses/PixelFX-MIT.txt) apply.

Both effects use Godot-native rendering. The game does not include the upstream
JavaScript engine, particle simulation, lights, character rigs, fonts, or sprite sheets.
