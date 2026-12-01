#!/usr/bin/env python3
"""play-tv.py: the Google Play Android TV graphics, into StoreAssets/out/play/tv.

  python3 StoreAssets/screenshots/play-tv.py

  tv-banner-1280x720.png   the wide lockup on black, the same drawing as the app's TV banner (docs/appicon/make_icons.py)
  01..08-*.jpg             the Apple TV store screenshots (out/screenshots/appletv) at 1920x1080
"""
import pathlib
from PIL import Image

root = pathlib.Path(__file__).resolve().parents[2]
out = root / 'StoreAssets/out/play/tv'
out.mkdir(parents=True, exist_ok=True)

# The drawing helpers of make_icons.py, without running its writes into Assets.
src = (root / 'docs/appicon/make_icons.py').read_text()
ns = {'__file__': str(root / 'docs/appicon/make_icons.py')}
exec(src[:src.index("app = root / ")], ns)
ns['flat'](ns['render'](1280, 720, ns['LOCKUP'], int(1280 * 0.62), True)).save(out / 'tv-banner-1280x720.png')

shots = sorted((root / 'StoreAssets/out/screenshots/appletv').glob('*.png'))[:8]
for f in shots:
    Image.open(f).convert('RGB').resize((1920, 1080), Image.LANCZOS).save(out / (f.stem + '.jpg'), quality=92)
print('wrote', out, len(shots) + 1, 'files')
