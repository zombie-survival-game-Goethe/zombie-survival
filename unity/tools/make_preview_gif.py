import sys, glob
from PIL import Image
d='/tmp/claude-tool-results/dacd9b28-8267-5b9c-83a2-f4482be97832/'
out=sys.argv[1]; ids=sys.argv[2].split(',')
frames=[]
for i in ids:
    f=glob.glob(d+f'*-{i}-*.jpg')[0]
    frames.append(Image.open(f).convert('RGB'))
import os; dur=[int(os.environ.get("MS","200"))]*len(frames); dur[-1]=900
frames[0].save(out, save_all=True, append_images=frames[1:], duration=dur, loop=0, optimize=False)
print(out, len(frames), frames[0].size)
