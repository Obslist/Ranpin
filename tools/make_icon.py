from PIL import Image, ImageDraw

S = 1024
img = Image.new("RGBA", (S, S), (0, 0, 0, 0))
d = ImageDraw.Draw(img)

# rounded square, deep slate
d.rounded_rectangle([52, 52, 972, 972], radius=232, fill=(17, 24, 39, 255), outline=(71, 85, 105, 255), width=10)

# lightning bolt, amber
bolt = [(596, 118), (292, 574), (500, 574), (420, 906), (740, 420), (528, 420)]
d.polygon(bolt, fill=(251, 191, 36, 255))

# small highlight on the bolt (subtle, keeps it flat)
d.polygon([(596, 118), (292, 574), (420, 574), (520, 330)], fill=(253, 224, 71, 255))

img.save("ranpin/src/Ranpin/Assets/ranpin.ico", format="ICO",
         sizes=[(16, 16), (20, 20), (24, 24), (32, 32), (40, 40), (48, 48), (64, 64), (128, 128), (256, 256)])
img.resize((256, 256), Image.LANCZOS).save("ranpin/src/Ranpin.ClassIsland/icon.png")
img.resize((256, 256), Image.LANCZOS).save("ranpin/tools/icon-preview.png")
print("ok")
