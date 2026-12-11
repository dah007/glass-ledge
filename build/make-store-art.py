"""Draws the GlassLedge Store listing art from the Ledge icon (Shelf) in the Orbit 3a palette.

The mark: a glass folder pane (2x2 grid, one coral cell) and a clock pane resting on a coral ledge,
on an indigo-night rounded square. Colours come from src/GlassLedge.Core/Models/BrandPalette.cs.

Writes packaging/store/art:
- tile-icon-300x300.png, tile-icon-150x150.png, tile-icon-71x71.png  (Store logos, 1:1 app tile icon)
- box-art-1080x1080.png        (1:1 box art)
- poster-art-720x1080.png      (9:16 poster art)
- super-hero-1920x1080.png     (16:9 super hero art)

Run from the repo root:  python build/make-store-art.py   (needs Pillow)
"""
import math
from pathlib import Path
from PIL import Image, ImageDraw, ImageFilter, ImageFont

ROOT = Path(__file__).resolve().parent.parent
OUT = ROOT / "packaging/store/art"

NIGHT = (0x13, 0x15, 0x3D)
INDIGO = (0x2B, 0x30, 0x80)
PERIWINKLE = (0x94, 0x9F, 0xE3)
CORAL = (0xFF, 0x6F, 0x5E)
WHITE = (255, 255, 255)
SOFT = (0xEC, 0xEE, 0xF8)

PANES_LINE = "Folder, clock and search panes"
DESKTOP_LINE = "for your Windows 11 desktop"
TAGLINE = "Your favorite folders, and more, floating on your desktop"


# --- drawing helpers ---------------------------------------------------------
def vgrad(w, h, top, bot):
    g = Image.new("RGBA", (1, h))
    for y in range(h):
        t = y / max(1, h - 1)
        g.putpixel((0, y), tuple(round(a + (b - a) * t) for a, b in zip(top, bot)) + (255,))
    return g.resize((w, h))


def over(base, draw_fn):
    """Draw on a transparent layer and composite it, so alpha fills blend instead of replacing."""
    layer = Image.new("RGBA", base.size, (0, 0, 0, 0))
    draw_fn(ImageDraw.Draw(layer))
    return Image.alpha_composite(base, layer)


# --- the mark ----------------------------------------------------------------
def shelf_icon(px: int) -> Image.Image:
    """The Ledge icon (Shelf) on a transparent px x px canvas. Geometry is on a 600 grid, drawn at 4x."""
    S = px * 4 if px < 600 else px * 2
    k = S / 600

    def b(x0, y0, x1, y1):
        return (x0 * k, y0 * k, x1 * k, y1 * k)

    plate = vgrad(S, S, (0x4A, 0x4E, 0x94), (0x12, 0x14, 0x3B))
    mask = Image.new("L", (S, S), 0)
    ImageDraw.Draw(mask).rounded_rectangle((0, 0, S - 1, S - 1), 135 * k, fill=255)
    img = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    img.paste(plate, (0, 0), mask)

    # folder pane: frosted glass with a light rim
    img = over(img, lambda d: d.rounded_rectangle(b(87, 182, 342, 437), 50 * k, fill=WHITE + (26,)))
    img = over(img, lambda d: d.rounded_rectangle(b(87, 182, 342, 437), 50 * k, outline=WHITE + (110,), width=round(6 * k)))
    cells = [(130, 225), (225, 225), (130, 320), (225, 320)]
    for i, (x, y) in enumerate(cells):
        fill = CORAL + (255,) if i == 0 else WHITE + (105,)
        img = over(img, lambda d, x=x, y=y, fill=fill: d.rounded_rectangle(b(x, y, x + 75, y + 75), 15 * k, fill=fill))

    # clock pane
    cx, cy, r = 450, 355, 83
    img = over(img, lambda d: d.ellipse(b(cx - r, cy - r, cx + r, cy + r), fill=WHITE + (26,)))
    img = over(img, lambda d: d.ellipse(b(cx - r, cy - r, cx + r, cy + r), outline=WHITE + (110,), width=round(6 * k)))
    fr = 48
    img = over(img, lambda d: d.ellipse(b(cx - fr, cy - fr, cx + fr, cy + fr), outline=WHITE + (255,), width=round(12 * k)))

    def hands(d):
        w = round(11 * k)
        for (x0, y0, x1, y1) in [(cx, cy, cx, cy - 28), (cx, cy, cx + 18, cy + 20)]:
            d.line(b(x0, y0, x1, y1), fill=WHITE + (255,), width=w)
            for (x, y) in [(x0, y0), (x1, y1)]:
                d.ellipse(b(x - 5.5, y - 5.5, x + 5.5, y + 5.5), fill=WHITE + (255,))
    img = over(img, hands)

    # coral ledge
    img = over(img, lambda d: d.rounded_rectangle(b(75, 455, 525, 490), 17.5 * k, fill=CORAL + (255,)))
    return img.resize((px, px), Image.LANCZOS)


# --- backgrounds and text ----------------------------------------------------
def night_sky(w: int, h: int) -> Image.Image:
    """Indigo night with a periwinkle haze up top and a faint coral glow along the bottom."""
    bg = vgrad(w, h, (0x26, 0x2A, 0x6E), NIGHT)
    glow = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    d = ImageDraw.Draw(glow)
    d.ellipse((-w * 0.2, -h * 0.45, w * 0.75, h * 0.3), fill=PERIWINKLE + (60,))
    d.ellipse((w * 0.1, h * 0.82, w * 0.9, h * 1.25), fill=CORAL + (40,))
    return Image.alpha_composite(bg, glow.filter(ImageFilter.GaussianBlur(max(w, h) // 9)))


def font(size: int, bold: bool):
    names = ("DejaVuSans-Bold.ttf", "segoeuib.ttf", "arialbd.ttf") if bold else ("DejaVuSans.ttf", "segoeui.ttf", "arial.ttf")
    for n in names:
        try:
            return ImageFont.truetype(n, size)
        except OSError:
            pass
    return ImageFont.load_default()


def place_icon(img: Image.Image, side: int, x: int, y: int) -> None:
    """The icon with a soft periwinkle halo behind it, so it lifts off the night sky."""
    halo = Image.new("RGBA", img.size, (0, 0, 0, 0))
    ImageDraw.Draw(halo).rounded_rectangle((x, y + side * 0.04, x + side, y + side * 1.04), side * 0.225, fill=PERIWINKLE + (80,))
    img.alpha_composite(halo.filter(ImageFilter.GaussianBlur(side // 7)))
    img.alpha_composite(shelf_icon(side), (x, y))


def centered(img, text, y, f, fill):
    d = ImageDraw.Draw(img)
    d.text(((img.width - d.textlength(text, font=f)) / 2, y), text, font=f, fill=fill)


def ledge_rule(img, cx, y, w, h):
    """A short coral ledge under the wordmark, echoing the icon."""
    ImageDraw.Draw(img).rounded_rectangle((cx - w / 2, y, cx + w / 2, y + h), h / 2, fill=CORAL + (255,))


# --- the art -----------------------------------------------------------------
def main() -> None:
    OUT.mkdir(parents=True, exist_ok=True)

    for px in (300, 150, 71):
        shelf_icon(px).save(OUT / f"tile-icon-{px}x{px}.png")

    box = night_sky(1080, 1080)
    place_icon(box, 560, 260, 150)
    centered(box, "GlassLedge", 780, font(104, True), WHITE + (255,))
    ledge_rule(box, 540, 920, 220, 14)
    box.convert("RGB").save(OUT / "box-art-1080x1080.png")

    poster = night_sky(720, 1080)
    place_icon(poster, 440, 140, 170)
    centered(poster, "GlassLedge", 680, font(84, True), WHITE + (255,))
    ledge_rule(poster, 360, 800, 160, 12)
    centered(poster, PANES_LINE, 850, font(34, False), SOFT + (255,))
    centered(poster, DESKTOP_LINE, 898, font(34, False), SOFT + (255,))
    poster.convert("RGB").save(OUT / "poster-art-720x1080.png")

    hero = night_sky(1920, 1080)
    side = 460
    name_f, tag_f = font(130, True), font(38, False)
    d = ImageDraw.Draw(hero)
    gap = 80
    text_w = max(d.textlength("GlassLedge", font=name_f), d.textlength(TAGLINE, font=tag_f))
    x = round((1920 - (side + gap + text_w)) / 2)
    place_icon(hero, side, x, (1080 - side) // 2)
    tx = x + side + gap
    name_h = name_f.getbbox("GlassLedge")[3]
    ty = 1080 // 2 - name_h - 20
    d = ImageDraw.Draw(hero)
    d.text((tx, ty), "GlassLedge", font=name_f, fill=WHITE + (255,))
    d.rounded_rectangle((tx + 4, ty + name_h + 28, tx + 4 + 240, ty + name_h + 44), 8, fill=CORAL + (255,))
    d.text((tx + 4, ty + name_h + 80), TAGLINE, font=tag_f, fill=SOFT + (255,))
    hero.convert("RGB").save(OUT / "super-hero-1920x1080.png")

    for f in sorted(OUT.glob("*.png")):
        print(f.relative_to(ROOT))


if __name__ == "__main__":
    main()
