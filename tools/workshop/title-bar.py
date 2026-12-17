"""Draws a Workshop preview: a square crop of a screenshot, 640 x 640, with a title bar in the bottom right in the style of the Kenshi Races
previews (camouflage plate, cut corners, rivets, Exo 2 Bold). Usage: title-bar.py <screenshot> <out.png> <left,top,right,bottom> [title].
"""
import sys, numpy as np
from PIL import Image, ImageDraw, ImageFont, ImageFilter

S=4  # supersample
def font(px):
    f=ImageFont.truetype('/tmp/font/Exo2.ttf', px); f.set_variation_by_name('Bold'); return f

def camo(w,h,seed=7):
    rng=np.random.default_rng(seed)
    cell=6  # blotch cell in final px
    acc=np.zeros((h,w))
    for scale,amp in ((cell*2.4,1.0),(cell*1.1,0.55),(cell*0.6,0.18)):
        gh,gw=int(h/scale)+3,int(w/scale)+3
        g=rng.random((gh,gw))
        im=Image.fromarray((g*255).astype(np.uint8)).resize((int(gw*scale),int(gh*scale)),Image.BILINEAR)
        acc+=amp*np.asarray(im,dtype=float)[:h,:w]/255
    acc=(acc-acc.min())/(acc.max()-acc.min())
    # quantize to blocky look
    blk=Image.fromarray((acc*255).astype(np.uint8)).resize((int(w/(2.6*S)),int(h/(2.6*S))),Image.BILINEAR).resize((w,h),Image.NEAREST)
    blk=blk.filter(ImageFilter.GaussianBlur(0.7*S))
    a=np.asarray(blk,dtype=float)/255
    light=np.array([192,188,178]); mid=np.array([172,150,134]); rust=np.array([158,110,88])
    t=np.clip((a-0.44)/0.10,0,1)[...,None]
    col=rust*(1-t)+light*t
    # mid band
    m=np.exp(-((a-0.5)/0.05)**2)[...,None]*0.5
    col=col*(1-m)+mid*m
    grain=rng.normal(0,5,(h,w,1))
    return np.clip(col+grain,0,255).astype(np.uint8)

def bar(text, cap=25):
    f=font(int(cap*1.36*S))
    l,t,r,b=f.getbbox(text)
    tw=r-l
    W=int(tw/S+40); H=51
    pad=12  # room for shadow
    img=Image.new('RGBA',((W+pad)*S,(H+pad)*S),(0,0,0,0))
    c=9*S
    def poly(x0,y0,x1,y1,c):
        return [(x0+c,y0),(x1-c,y0),(x1,y0+c),(x1,y1-c),(x1-c,y1),(x0+c,y1),(x0,y1-c),(x0,y0+c)]
    # shadow
    sh=Image.new('RGBA',img.size,(0,0,0,0)); d=ImageDraw.Draw(sh)
    d.polygon(poly(4*S,5*S,(W+3)*S,(H+4)*S,c),fill=(0,0,0,150))
    sh=sh.filter(ImageFilter.GaussianBlur(3*S))
    img.alpha_composite(sh)
    # body
    body=Image.fromarray(camo(W*S,H*S)).convert('RGBA')
    mask=Image.new('L',img.size,0); ImageDraw.Draw(mask).polygon(poly(0,0,W*S-1,H*S-1,c),fill=255)
    layer=Image.new('RGBA',img.size,(0,0,0,0)); layer.paste(body,(0,0))
    img.paste(layer,(0,0),mask)
    d=ImageDraw.Draw(img)
    # bevel: light inner line, dark outline
    d.line(poly(2*S,2*S,W*S-1-2*S,H*S-1-2*S,c-S)+[(2*S+c-S,2*S)],fill=(235,228,214,170),width=S+1)
    d.line(poly(0,0,W*S-1,H*S-1,c)+[(c,0)],fill=(60,42,32,255),width=int(2*S))
    # rivets
    for x,y in ((7,7),(W-8,7),(7,H-8),(W-8,H-8)):
        x*=S;y*=S;r=int(2.2*S)
        d.ellipse((x-r-S,y-r-S,x+r+S,y+r+S),fill=(215,205,190,200))
        d.ellipse((x-r,y-r,x+r,y+r),fill=(40,30,25,255))
    # text
    tx=(W*S-tw)/2-l; ty=(H*S-(b-t))/2-t
    d.text((tx+S,ty+S),text,font=f,fill=(255,255,255,60))
    d.text((tx,ty),text,font=f,fill=(16,14,12,255))
    return img.resize((W+pad,H+pad),Image.LANCZOS), W, H

def preview(src,out,crop,size=640,text='Close Ranks'):
    im=Image.open(src).convert('RGBA')
    im=im.crop(crop).resize((size,size),Image.LANCZOS)
    b,W,H=bar(text)
    x=size-15-W; y=size-13-H
    im.alpha_composite(b,(x,y))
    im.convert('RGB').save(out,optimize=True)

if __name__=='__main__':
    preview(sys.argv[1],sys.argv[2],tuple(map(int,sys.argv[3].split(','))),text=sys.argv[4] if len(sys.argv)>4 else 'Close Ranks')
