from pathlib import Path

from PIL import Image, ImageDraw, ImageFont


ROOT = Path(__file__).resolve().parent
OUTPUT = ROOT / "assets" / "portal-manager.ico"

SIZE = 512
image = Image.new("RGBA", (SIZE, SIZE), (0, 0, 0, 0))
draw = ImageDraw.Draw(image)

# Soft shadow and modern rounded app tile.
draw.rounded_rectangle((35, 45, 477, 487), radius=112, fill=(10, 20, 43, 55))
draw.rounded_rectangle((25, 25, 467, 467), radius=108, fill=(16, 28, 56, 255))

# Archive layers.
draw.rounded_rectangle((102, 114, 404, 357), radius=38, fill=(49, 95, 244, 255))
draw.rounded_rectangle((129, 89, 377, 137), radius=24, fill=(65, 201, 189, 255))
draw.rounded_rectangle((121, 167, 391, 381), radius=32, fill=(23, 40, 76, 255))

# Lime document tab.
draw.rounded_rectangle((279, 143, 366, 192), radius=16, fill=(217, 255, 112, 255))

font_path = Path(r"C:\Windows\Fonts\segoeuib.ttf")
if not font_path.exists():
    font_path = Path(r"C:\Windows\Fonts\arialbd.ttf")
font = ImageFont.truetype(str(font_path), 184)
draw.text((150, 154), "F", font=font, fill=(245, 247, 251, 255), stroke_width=0)

# Status dot.
draw.ellipse((359, 357, 429, 427), fill=(217, 255, 112, 255))
draw.ellipse((376, 374, 412, 410), fill=(37, 166, 132, 255))

OUTPUT.parent.mkdir(parents=True, exist_ok=True)
image.save(
    OUTPUT,
    format="ICO",
    sizes=[(16, 16), (24, 24), (32, 32), (48, 48), (64, 64), (128, 128), (256, 256)],
)
print(OUTPUT)
