"""Builds every MoonBlox icon file from the images render.js wrote.

    node tools/moon/icon/render.js <folder>
    python3 tools/moon/icon/pack.py <folder>
"""

import sys
from pathlib import Path

from PIL import Image

ROOT = Path(__file__).resolve().parents[3]
APP = ROOT / "src/Voidstrap.App"
SIZES = (16, 20, 24, 32, 40, 48, 64, 128, 256)


def main():
    folder = Path(sys.argv[1])
    images = [Image.open(folder / f"{size}.png").convert("RGBA") for size in SIZES]
    for target in (APP / "favicon (1).ico", APP / "Voidstrap.ico", APP / "Resources/IconVoidstrap.ico"):
        images[-1].save(target, format="ICO", sizes=[image.size for image in images], append_images=images[:-1])
    for target in (APP / "Voidstrap.png", ROOT / "assets/Images/Voidstrap.png"):
        images[-1].save(target, optimize=True)


if __name__ == "__main__":
    main()
