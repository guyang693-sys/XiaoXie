# SPDX-License-Identifier: GPL-3.0-only
from pathlib import Path
import sys

from PIL import Image, ImageDraw


def render(source: Image.Image, size: int) -> Image.Image:
    return source.resize((size, size), Image.Resampling.LANCZOS)


def main() -> None:
    target = Path(sys.argv[1])
    target.parent.mkdir(parents=True, exist_ok=True)
    source = Image.new("RGBA", (512, 512), (0, 0, 0, 0))
    draw = ImageDraw.Draw(source)
    draw.rounded_rectangle((12, 12, 500, 500), radius=112, fill=(22, 94, 82, 255))
    draw.ellipse((343, 76, 450, 183), fill=(244, 180, 106, 255))
    draw.rounded_rectangle((158, 139, 224, 375), radius=33, fill=(255, 248, 232, 255))
    draw.rounded_rectangle((288, 139, 354, 375), radius=33, fill=(255, 248, 232, 255))
    sizes = [16, 20, 24, 32, 40, 48, 64, 128, 256]
    frames = [render(source, size) for size in sizes]
    frames[-1].save(target, format="ICO", append_images=frames[:-1], sizes=[(s, s) for s in sizes], bitmap_format="bmp")


if __name__ == "__main__":
    main()
