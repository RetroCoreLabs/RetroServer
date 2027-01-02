#!/usr/bin/env python3
#
# SPDX-License-Identifier: MIT
# Copyright (c) 1985-2027 Ronny Hansen
# RetroCore Labs - https://github.com/RetroCoreLabs/RetroServer
# RetroServer - A server for retro machines
#
"""Makes the pictures of the README's front page from the frames FrontPagePictureTests writes.

From src:
  1. dotnet test tests/RetroAdmin.Desktop.Tests -c Release --filter "FullyQualifiedName~FrontPagePictureTests"
     The film of the disk packs reads the software archive on the internet and is run by its own name:
     --filter "FullyQualifiedName~DiskPacks_FromTheArchive"
  2. python eng/make_front_page_pictures.py <the test's output folder>/front-page docs/images/readme

Every frame is the real window, used against a real RetroServer and drawn without a screen. This script puts the title
row on it, lays a form over the window it belongs to, draws the mouse where the test pressed, and joins the frames.
Needs Pillow.
"""

import os
import sys
from PIL import Image, ImageDraw, ImageEnhance

WIDTH = 1000          # of a finished GIF
TITLE = 32            # height of the title row
ROW = (32, 35, 40)
EDGE = (70, 76, 86)
LINE = (205, 210, 218)
HERE = os.path.dirname(os.path.abspath(__file__))
ICON = os.path.join(HERE, "..", "RetroAdmin.Desktop", "Assets", "RetroAdmin-512.png")


def rounded(picture, radius=9):
    """The picture with round corners and an edge, on a transparent ground."""
    w, h = picture.size
    big = Image.new("L", (w * 4, h * 4), 0)
    ImageDraw.Draw(big).rounded_rectangle((0, 0, w * 4 - 1, h * 4 - 1), radius * 4, fill=255)
    out = picture.convert("RGBA")
    ImageDraw.Draw(out).rounded_rectangle((0, 0, w - 1, h - 1), radius, outline=EDGE, width=1)
    out.putalpha(big.resize((w, h), Image.LANCZOS))
    return out


def framed(path, whole):
    """The window under a title row: the icon and name, and the system's buttons (only the cross on a form)."""
    inner = Image.open(path).convert("RGB")
    out = Image.new("RGB", (inner.width, inner.height + TITLE), ROW)
    out.paste(inner, (0, TITLE))
    icon = Image.open(ICON).convert("RGBA").resize((18, 18), Image.LANCZOS)
    out.paste(icon, (12, 7), icon)
    draw = ImageDraw.Draw(out)
    draw.text((38, 8), "RetroAdmin", fill=(230, 233, 238), font_size=13)
    y, x = TITLE // 2, out.width - 24
    draw.line((x - 5, y - 5, x + 5, y + 5), fill=LINE)
    draw.line((x - 5, y + 5, x + 5, y - 5), fill=LINE)
    if whole:
        draw.rectangle((x - 51, y - 5, x - 41, y + 5), outline=LINE)
        draw.line((x - 97, y, x - 87, y), fill=LINE)
    return out


def mouse(picture, x, y):
    """The arrow of the mouse, with its tip at x, y."""
    shape = [(0, 0), (0, 17), (4, 13), (7, 20), (10, 19), (7, 12), (13, 12)]
    big = Image.new("RGBA", (72, 96), (0, 0, 0, 0))
    points = [(4 * px + 4, 4 * py + 4) for px, py in shape]
    draw = ImageDraw.Draw(big)
    draw.polygon(points, fill=(255, 255, 255, 255))
    draw.line(points + [points[0], points[1]], fill=(0, 0, 0, 255), width=5, joint="curve")
    arrow = big.resize((27, 36), Image.LANCZOS)
    picture.paste(arrow, (x - 1, y - 1), arrow)


def film(folder):
    """The frames of one film, and how long each is shown in milliseconds."""
    frames, times = [], []
    with open(os.path.join(folder, "steps.txt"), encoding="ascii") as steps:
        for step in steps:
            name, form, shown, x, y = step.split()
            x, y = int(x), int(y) + TITLE
            under = framed(os.path.join(folder, name), True)
            if form == "-":
                if x >= 0:
                    mouse(under, x, y)
            else:
                box = framed(os.path.join(folder, form), False)
                if x >= 0:
                    mouse(box, x, y)
                under = ImageEnhance.Brightness(under).enhance(0.5)
                shape = rounded(box)
                under.paste(shape, ((under.width - box.width) // 2, (under.height - box.height) // 2), shape)
            frames.append(under)
            times.append(int(shown))
    return frames, times


def gif(film_, target):
    """One GIF, with one set of colours for all its frames."""
    frames, times = film_
    small = []
    for frame in frames:
        size = (WIDTH, round(frame.height * WIDTH / frame.width))
        flat = Image.new("RGB", size, (30, 31, 34))
        shape = rounded(frame.resize(size, Image.LANCZOS))
        flat.paste(shape, (0, 0), shape)
        small.append(flat)
    sheet = Image.new("RGB", (WIDTH, small[0].height * len(small)))
    for i, frame in enumerate(small):
        sheet.paste(frame, (0, i * small[0].height))
    colours = sheet.quantize(255, method=Image.MEDIANCUT, dither=Image.NONE)
    flat = [frame.quantize(palette=colours, dither=Image.NONE) for frame in small]
    flat[0].save(target, save_all=True, append_images=flat[1:], duration=times, loop=0, optimize=True, disposal=1)
    print(os.path.basename(target), flat[0].size, len(flat), "frames", round(sum(times) / 1000, 1), "s",
          os.path.getsize(target) // 1024, "KB")


def main():
    frames, out = sys.argv[1], sys.argv[2]
    os.makedirs(out, exist_ok=True)
    for name in ("services", "settings", "users", "packs"):
        gif(film(os.path.join(frames, name)), os.path.join(out, name + ".gif"))

    rounded(framed(os.path.join(frames, "folders", "01.png"), True)).save(os.path.join(out, "folders.png"), optimize=True)
    whole = framed(os.path.join(frames, "overview", "01.png"), True)
    rounded(whole).save(os.path.join(out, "overview.png"), optimize=True)

    # The picture of the website: 1200 by 675, the upper part of the window.
    page = Image.new("RGB", (1200, 675), (24, 27, 33))
    shape = rounded(whole.resize((1100, round(whole.height * 1100 / whole.width)), Image.LANCZOS))
    page.paste(shape, (50, 34), shape)
    page.save(os.path.join(out, "main.png"), optimize=True)


if __name__ == "__main__":
    main()
