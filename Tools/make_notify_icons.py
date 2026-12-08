#!/usr/bin/env python3
"""Android notification icons (GAME_DESIGN.md §13e, Core/Reminder.cs).

The small icon must be white on transparent (Android draws it as a mask): the game's star, the currency the daily gift
pays. The large icon is the app icon. ProjectBuilder registers both with the notifications package as icon_small and
icon_large.

    python3 Tools/make_notify_icons.py
"""
from pathlib import Path

from PIL import Image

ROOT = Path(__file__).resolve().parent.parent
STAR = ROOT / "Assets/Resources/Art/star_full.png"
APP_ICON = ROOT / "Assets/Art/Reference/app_icon.png"
OUT = ROOT / "Assets/Art/Notify"
SMALL, LARGE = 96, 256        # xxxhdpi small icon is 96 px; Android scales it down for other densities
ALPHA_CUT = 128               # half-transparent edge pixels become solid or clear: a mask has no soft halo
MARGIN = 0.1                  # air round the star on each side: Android draws small icons edge to edge


def small_icon() -> Image.Image:
    star = Image.open(STAR).convert("RGBA")
    alpha = star.getchannel("A").point(lambda a: 255 if a >= ALPHA_CUT else 0)
    white = Image.new("RGBA", star.size, (255, 255, 255, 0))
    white.putalpha(alpha)
    side = round(max(star.size) * (1 + 2 * MARGIN))
    square = Image.new("RGBA", (side, side), (255, 255, 255, 0))
    square.paste(white, ((side - star.width) // 2, (side - star.height) // 2))
    return square.resize((SMALL, SMALL), Image.LANCZOS)


def main() -> None:
    OUT.mkdir(parents=True, exist_ok=True)
    small_icon().save(OUT / "notify_small.png")
    Image.open(APP_ICON).convert("RGBA").resize((LARGE, LARGE), Image.LANCZOS).save(OUT / "notify_large.png")
    print(f"wrote {OUT / 'notify_small.png'} and {OUT / 'notify_large.png'}")


if __name__ == "__main__":
    main()
