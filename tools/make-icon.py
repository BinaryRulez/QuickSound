"""Draws assets/QuickSound.ico and assets/icon.png: the same loudspeaker as UI/SpeakerIcon.cs."""
import math
from pathlib import Path
from PIL import Image, ImageDraw

YELLOW = (255, 214, 0, 255)


def speaker(size, zoom=8):
    n = size * zoom
    u = n / 16
    image = Image.new("RGBA", (n, n), (255, 214, 0, 0))
    draw = ImageDraw.Draw(image)
    draw.polygon([(x * u, y * u) for x, y in [(0.5, 5.5), (3.5, 5.5), (7.5, 2), (7.5, 14), (3.5, 10.5), (0.5, 10.5)]], fill=YELLOW)
    pen = 1.5
    for radius in (2.6, 5.1, 7.6):
        outer = radius + pen / 2
        box = [(7.3 - outer) * u, (8 - outer) * u, (7.3 + outer) * u, (8 + outer) * u]
        draw.arc(box, -42, 42, fill=YELLOW, width=round(pen * u))
        for angle in (-42, 42):
            x, y = 7.3 + radius * math.cos(math.radians(angle)), 8 + radius * math.sin(math.radians(angle))
            draw.ellipse([(x - pen / 2) * u, (y - pen / 2) * u, (x + pen / 2) * u, (y + pen / 2) * u], fill=YELLOW)
    return image.resize((size, size), Image.LANCZOS)


assets = Path(__file__).resolve().parent.parent / "assets"
sizes = [16, 20, 24, 32, 40, 48, 64, 128, 256]
pictures = [speaker(s) for s in sizes]
pictures[-1].save(assets / "QuickSound.ico", sizes=[(s, s) for s in sizes], append_images=pictures[:-1])
speaker(256).save(assets / "icon.png")
