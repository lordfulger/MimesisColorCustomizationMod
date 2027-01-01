"""Writes the names onto the preview pictures: label_previews.py folder. Run tests/dump first."""
import sys, pathlib
from PIL import Image, ImageDraw, ImageFont
folder = pathlib.Path(sys.argv[1])
hats, patterns = [part.split('\n') for part in (folder / 'names.txt').read_text().split('\n--\n')]
font = ImageFont.load_default(size=15)
for file, names, columns, w, h in (('preview-hats.png', hats, 10, 190, 190), ('preview-patterns.png', patterns, 8, 230, 330)):
    image = Image.open(folder / file).convert('RGB')
    draw = ImageDraw.Draw(image)
    for i, name in enumerate(names):
        draw.text((i % columns * w + w / 2, i // columns * h + h - 6), name, fill=(226, 190, 120), anchor='ms', font=font)
    image.save(folder / file, optimize=True)
