import cairosvg, sys, glob
from PIL import Image
files = sys.argv[1:]
ims=[]
for fn in files:
    cairosvg.svg2png(url=fn, write_to="/tmp/_p.png", output_width=800)
    ims.append(Image.open("/tmp/_p.png").convert("RGB"))
W=1600; cols=2
rows=(len(ims)+1)//2
sheet=Image.new("RGB",(W, rows*560),"white")
for i,im in enumerate(ims):
    sheet.paste(im,((i%2)*800,(i//2)*560))
sheet.save("/tmp/sheet.png")
