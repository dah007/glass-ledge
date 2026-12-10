"""Regenerates GlassLedge's icon and every brand image from code (needs Pillow: pip install pillow).

The mark is logo concept 1d, "amber shelf, glass folder": a graphite rounded square holding a glass
folder that rests on an amber shelf. MARK_SVG below is the same mark as a vector, for the website.

Writes:
- src/GlassLedge.App/Assets/app.ico + app-256.png (exe, window, tray icon and About dialog)
- installer/wizard-164x314.bmp, wizard-328x628.bmp, wizard-small-55.bmp, wizard-small-110.bmp (Inno Setup)
- packaging/msix/Assets: every package logo the MSIX manifest points at, in all scale and target-size forms
- packaging/store/art: the Microsoft Store listing images (tile icon, box art, poster art, super hero art)
- docs/favicon.ico, docs/assets/favicon.svg, apple-touch-icon.png, icon-256.png, og-image-1200x630.png (website)
- media/github-social-preview-1280x640.png (upload in the repo's Settings > Social preview)
- media/readme-banner.png (the README header)
Run from the repo root:  python build/make-brand-assets.py
"""
from pathlib import Path
from PIL import Image, ImageDraw, ImageFilter, ImageFont

ROOT = Path(__file__).resolve().parent.parent
S = 1024          # master icon size
PAD = 48          # transparent margin around the plate in the master icon
SS = 2            # the mark is drawn at 2x and scaled down, for smooth edges
AMBER = (0xFF, 0xB0, 0x20)
HAZE = (157, 189, 224)
TAGLINE = "Your favorite folders, and more, floating on your desktop"

MARK_SVG = """<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 240 240">
  <defs>
    <linearGradient id="g" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#3a3a3c"/><stop offset="1" stop-color="#1c1c1e"/></linearGradient>
    <linearGradient id="glare" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#fff" stop-opacity=".35"/><stop offset=".46" stop-color="#fff" stop-opacity="0"/></linearGradient>
  </defs>
  <rect width="240" height="240" rx="58" fill="url(#g)"/>
  <rect x="1.5" y="1.5" width="237" height="237" rx="56.5" fill="none" stroke="#fff" stroke-opacity=".14" stroke-width="3"/>
  <rect x="66" y="80" width="45" height="26" rx="7" fill="#fff" fill-opacity=".32"/>
  <rect x="66" y="94" width="108" height="66" rx="12" fill="#3a3a3c"/>
  <rect x="66" y="94" width="108" height="66" rx="12" fill="#fff" fill-opacity=".2"/>
  <rect x="66" y="94" width="108" height="66" rx="12" fill="url(#glare)"/>
  <rect x="67" y="95" width="106" height="64" rx="11" fill="none" stroke="#fff" stroke-opacity=".5" stroke-width="2"/>
  <rect x="38" y="160" width="164" height="22" rx="8" fill="#FFB020"/>
  <rect x="38" y="160" width="164" height="22" rx="8" fill="url(#glare)"/>
</svg>
"""


def lerp(a, b, t):
    return tuple(int(a[i] + (b[i] - a[i]) * t) for i in range(3))


def grad(w, h, top, bot):
    col = Image.new("RGBA", (1, h))
    for y in range(h):
        col.putpixel((0, y), lerp(top, bot, y / (h - 1)) + (255,))
    return col.resize((w, h))


def rmask(size, box, r):
    m = Image.new("L", size, 0)
    ImageDraw.Draw(m).rounded_rectangle(box, r, fill=255)
    return m


def layer(size=(S, S)):
    return Image.new("RGBA", size, (0, 0, 0, 0))


def shape(base, box, r, rgba):
    l = layer(base.size)
    ImageDraw.Draw(l).rounded_rectangle(box, r, fill=rgba)
    return Image.alpha_composite(base, l)


def stroke(base, box, r, rgba, w):
    l = layer(base.size)
    ImageDraw.Draw(l).rounded_rectangle(box, r, outline=rgba, width=w)
    return Image.alpha_composite(base, l)


def glare(base, box, r):
    """White sheen fading from 35% at the top edge to nothing 46% of the way down, clipped to the shape."""
    x0, y0, x1, y1 = (round(v) for v in box)
    h = y1 - y0 + 1
    col = Image.new("L", (1, h))
    for y in range(h):
        t = y / (h - 1)
        col.putpixel((0, y), round(255 * 0.35 * max(0.0, 1 - t / 0.46)))
    alpha = Image.new("L", base.size, 0)
    alpha.paste(col.resize((x1 - x0 + 1, h)), (x0, y0))
    clip = rmask(base.size, box, r)
    sheen = Image.new("RGBA", base.size, (255, 255, 255, 0))
    sheen.putalpha(Image.composite(alpha, Image.new("L", base.size, 0), clip))
    return Image.alpha_composite(base, sheen)


def icon() -> Image.Image:
    """Logo 1d on a transparent S x S canvas: graphite plate, glass folder, amber shelf."""
    n, pad = S * SS, PAD * SS
    k = (n - 2 * pad) / 240  # one unit of the 240-unit design grid in pixels

    def box(x, y, w, h):
        return (pad + x * k, pad + y * k, pad + (x + w) * k - 1, pad + (y + h) * k - 1)

    size = (n, n)
    base = layer(size)
    plate = box(0, 0, 240, 240)
    side = n - 2 * pad
    base.paste(grad(side, side, (0x3A, 0x3A, 0x3C), (0x1C, 0x1C, 0x1E)), (pad, pad),
               rmask((side, side), (0, 0, side - 1, side - 1), 58 * k))
    base = stroke(base, plate, 58 * k, (255, 255, 255, 36), round(3 * k))
    base = shape(base, box(66, 80, 45, 26), 7 * k, (255, 255, 255, 82))            # folder tab
    body = box(66, 94, 108, 66)
    base = shape(base, body, 12 * k, (0x3A, 0x3A, 0x3C, 255))                       # glass folder
    base = shape(base, body, 12 * k, (255, 255, 255, 51))
    base = glare(base, body, 12 * k)
    base = stroke(base, body, 12 * k, (255, 255, 255, 128), round(2 * k))
    shelf = box(38, 160, 164, 22)
    base = shape(base, shelf, 8 * k, AMBER + (255,))                                # amber shelf
    base = glare(base, shelf, 8 * k)
    return base.resize((S, S), Image.LANCZOS)


def mark(ic: Image.Image, px: int) -> Image.Image:
    """The icon trimmed of its transparent margin and scaled to a square."""
    return ic.crop((PAD, PAD, S - PAD, S - PAD)).resize((px, px), Image.LANCZOS)


def bold_font(size: int):
    for name in ("DejaVuSans-Bold.ttf", "arialbd.ttf", "segoeuib.ttf"):
        try:
            return ImageFont.truetype(name, size)
        except OSError:
            continue
    return ImageFont.load_default()


def regular_font(size: int):
    for name in ("DejaVuSans.ttf", "arial.ttf", "segoeui.ttf"):
        try:
            return ImageFont.truetype(name, size)
        except OSError:
            continue
    return ImageFont.load_default()


def fit_font(text: str, max_width: float, start: int, bold: bool = True):
    """The largest font, no bigger than `start`, that draws `text` within `max_width`."""
    probe = ImageDraw.Draw(Image.new("RGB", (1, 1)))
    size = start
    while size > 8:
        font = bold_font(size) if bold else regular_font(size)
        if probe.textlength(text, font=font) <= max_width:
            return font
        size -= 2
    return bold_font(8)


def brand_sky(w: int, h: int) -> Image.Image:
    """Dusk gradient with a warm amber glow near the top: the background for Store art and banners."""
    bg = grad(w, h, (0x3A, 0x3F, 0x6B), (0x1B, 0x1F, 0x36))
    glow = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    ImageDraw.Draw(glow).ellipse((w * 0.15, -h * 0.3, w * 1.2, h * 0.25), fill=(255, 176, 32, 62))
    return Image.alpha_composite(bg, glow.filter(ImageFilter.GaussianBlur(max(w, h) // 14)))


def centered_text(img: Image.Image, text: str, y: int, font, fill) -> None:
    d = ImageDraw.Draw(img)
    d.text(((img.width - d.textlength(text, font=font)) / 2, y), text, font=font, fill=fill)


def place(img: Image.Image, ic: Image.Image, side: int, xy) -> None:
    """Put the mark on a dark background with a soft haze behind it, so the graphite plate stands out."""
    x, y = xy
    spread = max(4, side // 6)
    halo = Image.new("RGBA", img.size, (0, 0, 0, 0))
    ImageDraw.Draw(halo).rounded_rectangle((x, y, x + side, y + side), side * 0.24, fill=HAZE + (70,))
    img.alpha_composite(halo.filter(ImageFilter.GaussianBlur(spread)))
    img.alpha_composite(mark(ic, side), (x, y))


def banner(ic: Image.Image, w: int, h: int, mark_frac: float, margin_frac: float, tagline: str) -> Image.Image:
    """Mark on the left, wordmark and tagline beside it, the pair centred: for wide banners and share images."""
    img = brand_sky(w, h)
    side = round(h * mark_frac)
    gap = round(side * 0.18)
    margin = round(w * margin_frac)
    text_w = w - 2 * margin - side - gap
    name = fit_font("GlassLedge", text_w, round(side * 0.42))
    tag = fit_font(tagline, text_w, round(side * 0.17), bold=False)
    d = ImageDraw.Draw(img)
    block_w = side + gap + max(d.textlength("GlassLedge", font=name), d.textlength(tagline, font=tag))
    x = round((w - block_w) / 2)
    place(img, ic, side, (x, (h - side) // 2))
    tx = x + side + gap
    name_h = name.getbbox("GlassLedge")[3]
    tag_h = tag.getbbox(tagline)[3]
    space = round(side * 0.08)
    ty = (h - (name_h + space + tag_h)) // 2
    d.text((tx, ty), "GlassLedge", font=name, fill=(255, 255, 255, 255))
    d.text((tx + round(side * 0.01), ty + name_h + space), tagline, font=tag, fill=(236, 239, 244, 255))
    return img


def app_icons(ic: Image.Image) -> None:
    ic256 = ic.resize((256, 256), Image.LANCZOS)
    ic256.save(ROOT / "src/GlassLedge.App/Assets/app-256.png")
    sizes = [(s, s) for s in (16, 20, 24, 32, 40, 48, 64, 128, 256)]
    ic.save(ROOT / "src/GlassLedge.App/Assets/app.ico", sizes=sizes)


def wizard(ic: Image.Image, w=328, h=628) -> Image.Image:
    """Tall installer banner: Dusk sky with an amber glow, a glass pane holding the icon, the wordmark."""
    bg = grad(w, h, (0x3A, 0x3F, 0x6B), (0x1B, 0x1F, 0x36))
    glow = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    ImageDraw.Draw(glow).ellipse((w * 0.2, -h * 0.18, w * 1.3, h * 0.2), fill=(255, 176, 32, 70))
    bg = Image.alpha_composite(bg, glow.filter(ImageFilter.GaussianBlur(50)))
    pane = (28, 140, w - 28, 460)
    bg = shape(bg, pane, 64, (255, 255, 255, 34))
    bg = stroke(bg, pane, 64, HAZE + (150,), 2)
    side = 180
    bg.alpha_composite(mark(ic, side), ((w - side) // 2, 210))
    centered_text(bg, "GlassLedge", 500, bold_font(40), (255, 255, 255, 255))
    return bg.convert("RGB")


def installer_images(ic: Image.Image) -> None:
    big = wizard(ic)
    big.save(ROOT / "installer/wizard-328x628.bmp")
    big.resize((164, 314), Image.LANCZOS).save(ROOT / "installer/wizard-164x314.bmp")
    for px in (110, 55):
        flat = Image.new("RGBA", (px, px), (255, 255, 255, 255))  # the wizard header is white
        inner = round(px * 0.74)  # Setup draws this image flush to the window's top-right, so leave a margin
        offset = (px - inner) // 2
        flat.alpha_composite(mark(ic, inner), (offset, offset))
        flat.convert("RGB").save(ROOT / f"installer/wizard-small-{px}.bmp")


def store_package_logos(ic: Image.Image) -> None:
    """Logos the MSIX manifest points at, in the scale and target-size forms Windows picks from."""
    out = ROOT / "packaging/msix/Assets"
    out.mkdir(parents=True, exist_ok=True)

    def save(name: str, im: Image.Image) -> None:
        im.save(out / name)

    for scale in (100, 125, 150, 200, 400):
        k = scale / 100
        for name, base in (("Square44x44Logo", 44), ("Square71x71Logo", 71), ("Square150x150Logo", 150),
                           ("Square310x310Logo", 310), ("StoreLogo", 50)):
            save(f"{name}.scale-{scale}.png", mark(ic, round(base * k)))
        w, h = round(310 * k), round(150 * k)
        wide = brand_sky(w, h)
        side = round(h * 0.7)
        place(wide, ic, side, (round(h * 0.18), (h - side) // 2))
        text_x = round(h * 0.18) + side + round(h * 0.12)
        label = fit_font("GlassLedge", w - text_x - round(h * 0.1), round(h * 0.2))
        ImageDraw.Draw(wide).text((text_x, round(h * 0.38)), "GlassLedge", font=label, fill=(255, 255, 255, 255))
        save(f"Wide310x150Logo.scale-{scale}.png", wide.convert("RGBA"))
    # Taskbar, Start, Alt+Tab and File Explorer pick these by pixel size. The plate carries its own
    # background, so the same image works unplated and on light or dark themes.
    for size in (16, 20, 24, 30, 32, 36, 40, 48, 60, 64, 72, 80, 96, 256):
        im = mark(ic, size)
        save(f"Square44x44Logo.targetsize-{size}.png", im)
        save(f"Square44x44Logo.altform-unplated_targetsize-{size}.png", im)
        save(f"Square44x44Logo.altform-lightunplated_targetsize-{size}.png", im)


def store_listing_art(ic: Image.Image) -> None:
    """Optional Store listing images: 1:1 tile icon, 1:1 box art, 2:3 poster art, 16:9 super hero art."""
    out = ROOT / "packaging/store/art"
    out.mkdir(parents=True, exist_ok=True)
    tagline = "Your favorite folders, floating on your desktop"

    for px in (71, 150, 300):
        mark(ic, px).save(out / f"tile-icon-{px}x{px}.png")

    box = brand_sky(1080, 1080)
    place(box, ic, 640, (220, 150))
    centered_text(box, "GlassLedge", 830, bold_font(96), (255, 255, 255, 255))
    box.convert("RGB").save(out / "box-art-1080x1080.png")

    poster = brand_sky(720, 1080)
    place(poster, ic, 480, (120, 190))
    centered_text(poster, "GlassLedge", 730, bold_font(76), (255, 255, 255, 255))
    centered_text(poster, "Glass folder widgets", 840, regular_font(34), (236, 239, 244, 255))
    centered_text(poster, "for your Windows 11 desktop", 888, regular_font(34), (236, 239, 244, 255))
    poster.convert("RGB").save(out / "poster-art-720x1080.png")

    hero = brand_sky(1920, 1080)
    place(hero, ic, 520, (230, 280))
    d = ImageDraw.Draw(hero)
    d.text((860, 380), "GlassLedge", font=fit_font("GlassLedge", 1000, 150), fill=(255, 255, 255, 255))
    d.text((866, 590), tagline, font=fit_font(tagline, 1920 - 866 - 90, 48, bold=False), fill=(236, 239, 244, 255))
    hero.convert("RGB").save(out / "super-hero-1920x1080.png")


def website_images(ic: Image.Image) -> None:
    assets = ROOT / "docs/assets"
    assets.mkdir(parents=True, exist_ok=True)
    ic.resize((256, 256), Image.LANCZOS).save(assets / "icon-256.png")
    mark(ic, 256).save(ROOT / "docs/favicon.ico", sizes=[(16, 16), (32, 32), (48, 48)])
    (assets / "favicon.svg").write_text(MARK_SVG, encoding="utf-8")
    # iOS rounds the corners itself and fills transparency with black, so give it a full square.
    touch = grad(180, 180, (0x3A, 0x3A, 0x3C), (0x1C, 0x1C, 0x1E))
    touch.alpha_composite(mark(ic, 180))
    touch.convert("RGB").save(assets / "apple-touch-icon.png")
    banner(ic, 1200, 630, 0.42, 0.07, TAGLINE).convert("RGB").save(assets / "og-image-1200x630.png")


def repo_images(ic: Image.Image) -> None:
    media = ROOT / "media"
    media.mkdir(parents=True, exist_ok=True)
    # GitHub crops nothing but recommends a 40px safe margin; the mark and text stay well inside it.
    banner(ic, 1280, 640, 0.40, 0.08, TAGLINE).convert("RGB").save(media / "github-social-preview-1280x640.png")
    readme = banner(ic, 1600, 400, 0.56, 0.06, TAGLINE)
    readme.putalpha(rmask(readme.size, (0, 0, 1599, 399), 36))
    readme.save(media / "readme-banner.png")


def main() -> None:
    ic = icon()
    app_icons(ic)
    installer_images(ic)
    store_package_logos(ic)
    store_listing_art(ic)
    website_images(ic)
    repo_images(ic)


if __name__ == "__main__":
    main()
