import re,base64,os,sys
src=open(sys.argv[1],encoding='utf-8').read(); out=sys.argv[2]
def block(name):
    i=src.index('const %s = {'%name); depth=0
    for j in range(i,len(src)):
        if src[j]=='{': depth+=1
        elif src[j]=='}':
            depth-=1
            if depth==0: return src[i:j+1]
def dump(name, folder, prefix=''):
    b=block(name); os.makedirs(os.path.join(out,folder),exist_ok=True); n=0
    for m in re.finditer(r"['\"]?([A-Za-z0-9_]+)['\"]?\s*:\s*(?:\(\(\) => \{[^']*)?'data:image/png;base64,([A-Za-z0-9+/=]+)'",b):
        open(os.path.join(out,folder,prefix+m.group(1)+'.png'),'wb').write(base64.b64decode(m.group(2))); n+=1
    print(name,n)
dump('ITEM_IMAGES','Items'); dump('ITEM_IMAGES_VERTICAL','Items','v_')
dump('STAGE_BG_IMAGES','Side'); dump('ENEMY_SPRITES','Enemies','en_')
dump('PLAYER_DEATH_SPRITES','Death'); dump('ACTION_ICONS','Icons')
m=re.search(r"const ZOMBIE_SPRITE = .*?'data:image/png;base64,([A-Za-z0-9+/=]+)'",src)
open(os.path.join(out,'Enemies','en_normal.png'),'wb').write(base64.b64decode(m.group(1)))
m=re.search(r"const INLINE_ICONS = \{ '💰': 'data:image/png;base64,([A-Za-z0-9+/=]+)'",src)
open(os.path.join(out,'Icons','gold.png'),'wb').write(base64.b64decode(m.group(1)))
