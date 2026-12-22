import math
NAVY,TEAL,YEL,RED,CREAM,GRN="#0E2A44","#2EC4B6","#FFC72C","#E8503A","#FFF6E3","#46A86B"
def house(roof=RED,body=CREAM,s=1,door=NAVY):
    return f'''<g transform="scale({s})"><rect x="38" y="-205" width="30" height="70" fill="{NAVY}"/>
<rect x="-86" y="-128" width="172" height="134" fill="{body}"/>
<path d="M-112 -118 L0 -222 L112 -118 Z" fill="{roof}" stroke="{roof}" stroke-width="22" stroke-linejoin="round"/>
<path d="M-22 6 v-62 a22 22 0 0 1 44 0 v62z" fill="{door}"/>
<rect x="-68" y="-88" width="34" height="38" rx="5" fill="{YEL}"/><rect x="34" y="-88" width="34" height="38" rx="5" fill="{YEL}"/></g>'''
def tower(s=1):
    b="".join(f'<path d="M{-40+i*3.1-0} {-i*36} L{40-i*3.1} {-i*36} L{40-(i+1)*3.1} {-(i+1)*36} L{-40+(i+1)*3.1} {-(i+1)*36}Z" fill="{RED if i%2 else CREAM}"/>' for i in range(6))
    return f'''<g transform="scale({s})"><rect x="-44" y="-6" width="88" height="14" fill="{CREAM}"/>{b}
<rect x="-34" y="-232" width="68" height="16" rx="6" fill="{NAVY}"/><rect x="-22" y="-272" width="44" height="42" fill="{YEL}"/>
<path d="M-32 -270 L0 -312 L32 -270Z" fill="{RED}" stroke="{RED}" stroke-width="8" stroke-linejoin="round"/></g>'''
def tree(s=1):
    return f'''<g transform="scale({s})"><path d="M-11 6 L-8 -90 H8 L11 6Z" fill="#6B4630"/>
<circle cx="-38" cy="-100" r="44" fill="{GRN}"/><circle cx="38" cy="-100" r="44" fill="#3A9460"/><circle cx="0" cy="-146" r="52" fill="#57BD7C"/></g>'''
def taxi(s=1):
    return f'''<g transform="scale({s})"><path d="M-104 -22 v-34 q0 -14 14 -16 l26 -4 l26 -40 q6 -9 18 -9 h48 q12 0 20 9 l30 38 l22 5 q14 3 14 16 v35 z" fill="{YEL}"/>
<path d="M-48 -78 l18 -28 h26 v28z M8 -78 v-28 h20 l24 28z" fill="{NAVY}"/><rect x="-16" y="-140" width="40" height="16" rx="5" fill="{CREAM}"/>
<g fill="{NAVY}">{"".join(f'<rect x="{-92+i*24}" y="{-62 if i%2 else -52}" width="24" height="10"/>' for i in range(8))}</g>
<circle cx="-58" cy="-20" r="24" fill="{NAVY}"/><circle cx="66" cy="-20" r="24" fill="{NAVY}"/><circle cx="-58" cy="-20" r="9" fill="{CREAM}"/><circle cx="66" cy="-20" r="9" fill="{CREAM}"/></g>'''
def wave(y,x0,x1,amp,n,w,col):
    st=(x1-x0)/n; d=f"M{x0} {y}"+"".join(f" q{st/4:.1f} {-amp} {st/2:.1f} 0 t{st/2:.1f} 0" for _ in range(n))
    return f'<path d="{d}" fill="none" stroke="{col}" stroke-width="{w}" stroke-linecap="round"/>'

def planet():
    cx,cy,r=512,664,250
    def on(a,g,rr=r+24): return f'<g transform="translate({cx},{cy}) rotate({a}) translate(0,{-rr})">{g}</g>'
    return f'''<circle cx="512" cy="560" r="408" fill="#FFE3A3"/>
{on(-46,tree(1.2))}{on(40,tower(.95))}{on(-2,house(s=1.42))}{on(80,taxi(1.08))}{on(-88,tree(.8))}
<circle cx="{cx}" cy="{cy}" r="{r+24}" fill="{NAVY}"/>
<circle cx="{cx}" cy="{cy}" r="{r}" fill="none" stroke="{CREAM}" stroke-width="7" stroke-dasharray="40 30"/>
<clipPath id="pc"><circle cx="{cx}" cy="{cy}" r="{r-24}"/></clipPath>
<g clip-path="url(#pc)"><rect width="1024" height="1024" fill="#1D9FB5"/>
<path d="M250 640 Q300 540 380 560 T520 610 T640 560 T800 640 V380 H250Z" fill="{GRN}"/>
<path d="M250 660 Q300 560 380 580 T520 630 T640 580 T800 660" fill="none" stroke="#F7E3AE" stroke-width="24"/>
{wave(735,310,714,26,3,15,CREAM)}{wave(800,380,644,26,2,15,CREAM)}</g>'''
def teaglass():
    return f'<g transform="translate(512,520) scale(1.16) translate(-512,-530)">{_tea()}</g>'
def _tea():
    # ince belli
    g="M330 190 H694 C690 330 610 400 612 500 C616 590 692 640 676 742 C664 812 610 834 512 834 C414 834 360 812 348 742 C332 640 408 590 412 500 C414 400 334 330 330 190Z"
    return f'''<ellipse cx="512" cy="850" rx="330" ry="66" fill="{CREAM}"/><ellipse cx="512" cy="842" rx="250" ry="40" fill="{RED}"/>
<clipPath id="gc"><path d="{g}"/></clipPath>
<g clip-path="url(#gc)"><rect width="1024" height="1024" fill="#FFE7B0"/>
<circle cx="600" cy="330" r="62" fill="{YEL}"/>
<g transform="translate(486,412)">{house(s=.86)}</g>
<path d="M330 440 Q400 385 512 392 Q620 395 700 440V520H330Z" fill="{GRN}"/>
<path d="M300 450 q26 -22 53 0 t53 0 t53 0 t53 0 t53 0 t53 0 t53 0 t53 0 V900 H300Z" fill="#C8381F"/>
<path d="M300 600 q26 -22 53 0 t53 0 t53 0 t53 0 t53 0 t53 0 t53 0 t53 0 V900 H300Z" fill="#A92A18"/></g>
<path d="{g}" fill="none" stroke="{CREAM}" stroke-width="26" stroke-linejoin="round"/>
<path d="M372 240 C384 330 440 390 446 470" fill="none" stroke="#fff" stroke-width="16" stroke-linecap="round" opacity=".75"/>
<path d="M390 700 C392 740 410 768 440 780" fill="none" stroke="#fff" stroke-width="16" stroke-linecap="round" opacity=".55"/>'''
def sign():
    h="M512 132 L880 452 V840 Q880 892 828 892 H196 Q144 892 144 840 V452Z"
    hi="M512 218 L816 482 V816 Q816 828 804 828 H220 Q208 828 208 816 V482Z"
    return f'''<path d="{h}" fill="{NAVY}" stroke="{NAVY}" stroke-width="56" stroke-linejoin="round"/>
<clipPath id="hc"><path d="{hi}"/></clipPath><g clip-path="url(#hc)">
<rect width="1024" height="1024" fill="#FF7F4A"/>
<circle cx="470" cy="556" r="176" fill="{YEL}"/>
<rect y="556" width="1024" height="500" fill="{TEAL}"/>{wave(606,150,530,22,3,15,CREAM)}
<path d="M200 712 Q340 640 520 640 Q600 560 700 560 T900 600 V840 H200Z" fill="{GRN}"/>
<g transform="translate(664,572)">{tower(.72)}</g>
<path d="M330 850 C360 740 470 760 560 724 C630 694 618 650 640 596 L690 596 C688 660 704 716 640 762 C580 800 520 790 520 850Z" fill="{NAVY}"/>
<path d="M430 838 C450 770 540 778 608 738 C656 706 652 664 664 612" fill="none" stroke="{CREAM}" stroke-width="11" stroke-dasharray="36 26"/></g>
<path d="{hi}" fill="none" stroke="{CREAM}" stroke-width="22" stroke-linejoin="round"/>
'''
CON={"1_mahalle_dunyasi":(planet,"#1BA8A0","#0B7C86"),"2_cay_bardagi":(teaglass,"#16406A","#0E2A44"),"3_ev_tabelasi":(sign,"#FFD34D","#FFB81C")}
def svg(k,bg=True,size=1024):
    f,a,b=CON[k]; r=f'<linearGradient id="bg" x2="0" y2="1"><stop stop-color="{a}"/><stop offset="1" stop-color="{b}"/></linearGradient><rect width="1024" height="1024" fill="url(#bg)"/>' if bg else ''
    return f'<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 1024 1024" width="{size}" height="{size}">{r}{f()}</svg>'

def lockup(k,tr=True,emblem=None):
    """Emblem + street-sign wordmark, transparent, 1180x420."""
    f,_,_=CON[k]
    a,b=("BİZİM","DÜNYAMIZ") if tr else ("OUR","WORLD")
    w=640 if tr else 470
    return f'''<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 {430+w} 420" width="{430+w}" height="420">
<svg x="0" y="0" width="420" height="420" viewBox="60 60 904 904">{f()}</svg>
<g transform="translate(440,96)"><rect width="{w-20}" height="228" rx="26" fill="{NAVY}"/><rect x="12" y="12" width="{w-44}" height="204" rx="16" fill="none" stroke="{CREAM}" stroke-width="6"/>
<text x="38" y="84" font-family="Sora" font-size="50" letter-spacing="6" fill="{CREAM}">{a}</text>
<text x="36" y="186" font-family="Sora" font-size="{92 if tr else 104}" textLength="{w-96}" lengthAdjust="spacingAndGlyphs" fill="{YEL}">{b}</text></g></svg>'''
