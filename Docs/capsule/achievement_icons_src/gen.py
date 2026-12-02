import math, random, os, sys
OUT = sys.argv[1]

def gline(d, w=8):
    return (f'<path d="{d}" fill="none" stroke="#140d08" stroke-width="{w+6}" stroke-linecap="round" stroke-linejoin="round"/>'
            f'<path d="{d}" fill="none" stroke="url(#goldH)" stroke-width="{w}" stroke-linecap="round" stroke-linejoin="round"/>')

def dline(d, w=4, col="#140d08"):
    return f'<path d="{d}" fill="none" stroke="{col}" stroke-width="{w}" stroke-linecap="round" stroke-linejoin="round"/>'

def shield(cx, cy, w, h):
    return (f'<path class="g" d="M{cx-w},{cy-h} L{cx+w},{cy-h} L{cx+w},{cy} Q{cx+w},{cy+0.8*h} {cx},{cy+1.25*h} '
            f'Q{cx-w},{cy+0.8*h} {cx-w},{cy} Z"/>'
            + dline(f"M{cx-0.55*w:.1f},{cy-0.55*h:.1f} L{cx},{cy+0.05*h:.1f} L{cx+0.55*w:.1f},{cy-0.55*h:.1f}", max(4, 0.24*w), "#1b120c"))

def skull(cx, cy, r):
    return (f'<rect class="g" x="{cx-0.55*r:.1f}" y="{cy+0.35*r:.1f}" width="{1.1*r:.1f}" height="{0.75*r:.1f}" rx="{0.2*r:.1f}"/>'
            f'<circle class="g" cx="{cx}" cy="{cy}" r="{r}"/>'
            f'<circle class="d" cx="{cx-0.38*r:.1f}" cy="{cy+0.08*r:.1f}" r="{0.27*r:.1f}"/>'
            f'<circle class="d" cx="{cx+0.38*r:.1f}" cy="{cy+0.08*r:.1f}" r="{0.27*r:.1f}"/>'
            f'<polygon class="d" points="{cx},{cy+0.38*r:.1f} {cx-0.12*r:.1f},{cy+0.6*r:.1f} {cx+0.12*r:.1f},{cy+0.6*r:.1f}"/>'
            + ''.join(f'<rect class="d" x="{cx+dx*r-0.04*r:.1f}" y="{cy+0.78*r:.1f}" width="{0.09*r:.1f}" height="{0.3*r:.1f}"/>' for dx in (-0.3,-0.1,0.1,0.3)))

def gem(pts_outline, facets):
    return (f'<polygon class="gem" points="{pts_outline}"/>' + ''.join(dline(f, 2.5) for f in facets))

def laurel():
    s = ''
    for side in (-1, 1):
        for i in range(7):
            a = math.radians(100 + i * 22) if side < 0 else math.radians(80 - i * 22)
            R = 74
            x = 128 + R * math.cos(a); y = 136 + R * math.sin(a)
            ang = math.degrees(a) + 90 + (25 if side < 0 else -25)
            s += f'<ellipse class="g2" cx="{x:.1f}" cy="{y:.1f}" rx="14" ry="6.5" transform="rotate({ang:.1f} {x:.1f} {y:.1f})"/>'
    return s

S = {}
S['FIRST_STEPS'] = ('onb',
 '<g transform="rotate(-14 98 160)"><ellipse class="g" cx="98" cy="148" rx="21" ry="31"/><ellipse class="g" cx="98" cy="196" rx="15" ry="13"/>'
 '<rect class="d" x="86" y="134" width="24" height="5" rx="2"/><rect class="d" x="84" y="150" width="28" height="5" rx="2"/><rect class="d" x="90" y="194" width="16" height="4" rx="2"/></g>'
 '<g transform="rotate(14 160 98)"><ellipse class="g" cx="160" cy="86" rx="21" ry="31"/><ellipse class="g" cx="160" cy="134" rx="15" ry="13"/>'
 '<rect class="d" x="148" y="72" width="24" height="5" rx="2"/><rect class="d" x="146" y="88" width="28" height="5" rx="2"/><rect class="d" x="152" y="132" width="16" height="4" rx="2"/></g>')
S['HOMESTEAD'] = ('onb',
 '<rect class="g2" x="44" y="186" width="168" height="10" rx="4"/>'
 + gline("M128,70 L128,46", 6) +
 '<polygon class="g" points="128,46 154,54 128,63"/>'
 '<polygon class="g" points="56,188 128,68 200,188"/>'
 '<polygon class="d" points="128,112 102,188 154,188"/>'
 '<polygon class="g2" points="128,112 154,188 174,188"/>'
 + dline("M128,70 L80,160", 3, "#5e3f20") + dline("M128,70 L176,160", 3, "#5e3f20"))
S['SCOUTS_MAP'] = ('onb',
 '<polygon class="g" points="58,82 102,70 102,186 58,198"/>'
 '<polygon class="g2" points="102,70 154,82 154,198 102,186"/>'
 '<polygon class="g" points="154,82 198,70 198,186 154,198"/>'
 + dline("M80,176 C104,160 92,130 122,126 S156,112 172,98", 5).replace('stroke-linecap="round"', 'stroke-linecap="round" stroke-dasharray="9 9"')
 + dline("M162,88 L182,108", 8, "#140d08") + dline("M182,88 L162,108", 8, "#140d08")
 + dline("M162,88 L182,108", 4, "#a3402c") + dline("M182,88 L162,108", 4, "#a3402c"))
S['FIRST_BLOOD'] = ('onb',
 '<path class="g2" d="M40,208 Q128,146 216,208 Z"/>'
 + gline("M118,190 L118,56", 8) +
 '<path class="g" d="M122,58 L198,58 L178,84 L198,110 L122,110 Z"/>'
 '<circle class="d" cx="152" cy="84" r="10"/><circle class="g" cx="118" cy="52" r="7"/>')
S['SUPPLY_LINES'] = ('onb',
 '<polygon class="g" points="128,60 198,94 128,128 58,94"/>'
 '<polygon class="g2" points="58,94 128,128 128,208 58,174"/>'
 '<polygon class="g" points="128,128 198,94 198,174 128,208"/>'
 + dline("M58,121 L128,155") + dline("M58,148 L128,182") + dline("M128,155 L198,121") + dline("M128,182 L198,148")
 + dline("M93,77 L163,111", 4) + dline("M163,77 L93,111", 4))
S['FOR_HIRE'] = ('merc',
 '<path class="g" d="M80,196 L80,112 Q80,58 128,58 Q176,58 176,112 L176,196 Q128,210 80,196 Z"/>'
 '<rect class="d" x="90" y="116" width="76" height="12" rx="5"/>'
 '<rect class="d" x="124" y="128" width="8" height="50" rx="3"/>'
 + ''.join(f'<circle class="d" cx="{x}" cy="{y}" r="4.5"/>' for x in (100, 156) for y in (152, 168, 184))
 + dline("M128,62 L128,110", 4) +
 '<circle class="g" cx="186" cy="184" r="28"/><circle cx="186" cy="184" r="19" fill="none" stroke="#140d08" stroke-width="3"/>'
 '<polygon class="d" points="186,171 195,184 186,197 177,184"/>')
S['MARCH_OF_WAR'] = ('merc',
 '<path class="g" d="M90,66 L166,66 L166,194 L128,170 L90,194 Z"/>'
 + gline("M72,64 L184,64", 8) +
 '<circle class="g" cx="72" cy="64" r="8"/><circle class="g" cx="184" cy="64" r="8"/>'
 + dline("M104,122 L128,98 L152,122", 11, "#1b120c") + dline("M104,152 L128,128 L152,152", 11, "#1b120c"))
S['VETERANS'] = ('merc',
 shield(64, 150, 21, 26) + shield(192, 150, 21, 26) + shield(96, 141, 26, 32) + shield(160, 141, 26, 32) + shield(128, 130, 32, 39))
S['STRATEGIST'] = ('merc',
 '<circle class="g" cx="84" cy="196" r="15"/><circle class="g" cx="172" cy="196" r="15"/>'
 '<circle class="d" cx="84" cy="196" r="5"/><circle class="d" cx="172" cy="196" r="5"/>'
 '<polygon class="g2" points="102,176 128,112 154,176"/><polygon class="d" points="114,170 128,136 142,170"/>'
 '<rect class="g" x="56" y="172" width="144" height="16" rx="3"/>'
 + gline("M80,152 L190,74", 10) +
 '<rect class="g" x="60" y="146" width="36" height="26" rx="3"/>'
 '<circle class="g" cx="128" cy="118" r="8"/>'
 + dline("M190,74 L200,92", 3) + '<circle class="g" cx="202" cy="98" r="11"/>')
S['HALFWAY'] = ('mid',
 '<rect class="g" x="68" y="192" width="120" height="16" rx="3"/>'
 '<path class="g2" d="M86,196 L86,98 Q86,58 128,58 Q170,58 170,98 L170,196 Z"/>'
 '<rect class="d" x="104" y="104" width="8" height="44" rx="2" transform="rotate(28 108 126)"/>'
 '<rect class="d" x="104" y="104" width="8" height="44" rx="2" transform="rotate(-28 108 126)"/>'
 '<rect class="d" x="132" y="104" width="8" height="44" rx="2"/><rect class="d" x="150" y="104" width="8" height="44" rx="2"/>'
 '<rect class="d" x="98" y="162" width="60" height="5" rx="2"/><rect class="d" x="108" y="174" width="40" height="4" rx="2"/>')
rays = ''.join(dline(f"M{128+38*math.cos(math.radians(a)):.1f},{100+38*math.sin(math.radians(a)):.1f} L{128+64*math.cos(math.radians(a)):.1f},{100+64*math.sin(math.radians(a)):.1f}", 5, "#a6cfcc") for a in range(-170, -9, 20))
S['ALTAR_HUNTER'] = ('mid',
 f'<g opacity="0.75">{rays}</g>'
 '<path class="gem" d="M128,56 C148,80 152,98 141,112 C136,119 120,119 115,112 C104,98 108,80 128,56 Z"/>'
 '<path d="M128,80 C137,92 138,102 133,108 C130,111 126,111 123,108 C118,102 119,92 128,80 Z" fill="#e6f2ee"/>'
 '<rect class="g" x="70" y="120" width="116" height="16" rx="3"/>'
 '<rect class="g2" x="86" y="136" width="84" height="42"/>'
 '<polygon class="d" points="128,146 138,157 128,168 118,157"/>'
 '<rect class="g" x="64" y="178" width="128" height="22" rx="3"/>')
S['EXECUTIONER'] = ('mid',
 gline("M66,212 L176,58", 10) +
 '<path class="g" d="M172.8,71.1 Q198.5,74.8 233.9,85.4 Q220.5,138.5 174.5,168.3 Q152.9,128.2 150.7,102.0 Z"/><path d="M214.1,82.2 Q202.4,122.5 168.1,146.4" fill="none" stroke="#120c07" stroke-width="3" stroke-linecap="round"/>'
 + skull(96, 154, 34))
S['SHOPKEEPER_FRIEND'] = ('mid',
 '<path class="g" d="M90,208 L166,208 L152,186 L104,186 Z"/>'
 '<rect class="g" x="121" y="76" width="14" height="112"/>'
 + dline("M66,96 L48,150", 3) + dline("M66,96 L86,150", 3) + dline("M190,96 L170,150", 3) + dline("M190,96 L208,150", 3) +
 '<rect class="g" x="56" y="86" width="144" height="11" rx="5"/>'
 '<circle class="g" cx="128" cy="72" r="10"/>'
 + gem("56,138 66,126 80,126 90,138 73,154", ["M56,138 L90,138", "M66,126 L70,138 L73,154", "M80,126 L76,138 L73,154"]) +
 '<path class="g" d="M40,150 L100,150 Q94,172 70,172 Q46,172 40,150 Z"/>'
 '<ellipse class="g" cx="189" cy="143" rx="15" ry="6"/><ellipse class="g" cx="189" cy="136" rx="15" ry="6"/>'
 '<path class="g" d="M158,150 L218,150 Q212,172 188,172 Q164,172 158,150 Z"/>')
S['PERFECT_DODGE'] = ('mid',
 '<g opacity="0.8">' + dline("M30,182 L84,182", 6, "#b8925a") + dline("M42,198 L92,198", 6, "#b8925a") + '</g>'
 '<path class="g" d="M104,74 L140,74 L140,140 Q140,152 154,156 L196,166 Q212,170 212,186 L212,196 L98,196 L98,150 Q94,112 104,74 Z"/>'
 '<rect class="g2" x="94" y="192" width="122" height="12" rx="4"/>'
 '<rect class="g" x="98" y="62" width="48" height="16" rx="5"/>'
 '<path class="g" d="M106,96 C78,76 54,70 34,76 C54,92 80,102 106,110 Z"/>'
 '<path class="g" d="M106,112 C80,104 58,106 40,118 C60,126 84,126 106,126 Z"/>'
 '<path class="g" d="M106,128 C86,128 68,134 56,146 C76,148 92,144 106,140 Z"/>')
S['STACK_15'] = ('mid',
 skull(128, 92, 21) + skull(105, 134, 21) + skull(151, 134, 21) + skull(82, 176, 21) + skull(128, 176, 21) + skull(174, 176, 21))
S['CITY_SIEGE'] = ('end',
 '<rect class="g2" x="100" y="114" width="56" height="92"/>'
 + ''.join(f'<rect class="g2" x="{x}" y="102" width="12" height="14"/>' for x in (104, 122, 140)) +
 '<rect class="g" x="58" y="86" width="44" height="120"/><rect class="g" x="154" y="86" width="44" height="120"/>'
 + ''.join(f'<rect class="g" x="{x}" y="72" width="12" height="16"/>' for x in (58, 74, 90, 154, 170, 186)) +
 '<rect class="d" x="76" y="112" width="8" height="18" rx="3"/><rect class="d" x="172" y="112" width="8" height="18" rx="3"/>'
 '<path class="d" d="M112,206 L112,166 Q128,144 144,166 L144,206 Z"/>'
 + dline("M131,104 L121,120 L135,134 L125,150", 9, "#140d08") + dline("M131,104 L121,120 L135,134 L125,150", 4, "#d0692e"))
S['THRONE_TAKEN'] = ('end',
 '<path class="g" d="M88,184 L88,104 L95,78 L108,96 L128,58 L148,96 L161,78 L168,104 L168,184 Z"/>'
 '<rect class="d" x="102" y="108" width="52" height="40" rx="4"/>'
 '<path class="g" d="M110,142 L110,122 L119,132 L128,116 L137,132 L146,122 L146,142 Z"/>'
 '<rect class="g" x="82" y="166" width="14" height="38"/><rect class="g" x="160" y="166" width="14" height="38"/>'
 '<rect class="g" x="68" y="128" width="24" height="30" rx="6"/><rect class="g" x="164" y="128" width="24" height="30" rx="6"/>'
 '<rect class="g" x="74" y="150" width="108" height="20" rx="4"/>')
S['FULL_MAP'] = ('end',
 laurel() +
 '<path class="g" d="M84,152 L78,96 L104,122 L128,84 L152,122 L178,96 L172,152 Z"/>'
 '<rect class="g" x="82" y="148" width="92" height="20" rx="3"/>'
 '<circle class="g" cx="78" cy="94" r="7.5"/><circle class="g" cx="128" cy="80" r="8"/><circle class="g" cx="178" cy="94" r="7.5"/>'
 '<circle class="gem" cx="104" cy="158" r="5"/><circle class="gem" cx="128" cy="158" r="6"/><circle class="gem" cx="152" cy="158" r="5"/>')
S['LORE_MASTER'] = ('meta',
 '<rect class="g2" x="70" y="76" width="112" height="114"/>'
 + ''.join(f'<rect class="d" x="86" y="{y}" width="{w}" height="5" rx="2" opacity="0.85"/>' for y, w in ((98, 80), (114, 68), (130, 76), (146, 58), (162, 72))) +
 '<rect class="g" x="58" y="64" width="136" height="20" rx="10"/><rect class="g" x="58" y="182" width="136" height="20" rx="10"/>'
 '<path class="g" d="M212,50 C186,70 166,108 156,150 L166,153 C180,116 200,82 212,50 Z"/>'
 + dline("M212,50 L150,200", 3))
S['DEEP_POCKETS'] = ('meta',
 '<path class="g" d="M98,98 C70,122 60,170 80,194 C98,212 158,212 176,194 C196,170 186,122 158,98 Z"/>'
 '<path class="g" d="M108,84 L98,62 L118,74 L128,58 L138,74 L158,62 L148,84 Z"/>'
 '<rect class="g2" x="94" y="84" width="68" height="14" rx="7"/>'
 + gem("102,142 116,126 140,126 154,142 128,178", ["M102,142 L154,142", "M116,126 L124,142 L128,178", "M140,126 L132,142 L128,178"])
 + gem("176,200 184,190 194,190 202,200 189,212", ["M176,200 L202,200"])
 + gem("54,204 61,195 70,195 77,204 65.5,214", ["M54,204 L77,204"]))

TINT = {'onb': ('#2f3945', '#151a20'), 'merc': ('#2b3a33', '#131a16'), 'mid': ('#30324a', '#15151d'),
        'end': ('#45272a', '#1c1011'), 'meta': ('#3a3042', '#18131c')}

def svg(key, cat, body, seed):
    hi, mid = TINT[cat]
    return f"""<svg xmlns="http://www.w3.org/2000/svg" width="256" height="256" viewBox="0 0 256 256" id="{key}">
<defs>
 <radialGradient id="bg{key}" cx="50%" cy="44%" r="72%"><stop offset="0" stop-color="{hi}"/><stop offset="0.6" stop-color="{mid}"/><stop offset="1" stop-color="#080909"/></radialGradient>
 <linearGradient id="gold" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#dcb677"/><stop offset="1" stop-color="#b3864b"/></linearGradient>
 <linearGradient id="goldH" x1="0" y1="0" x2="1" y2="1"><stop offset="0" stop-color="#d4ad6c"/><stop offset="1" stop-color="#b08249"/></linearGradient>
 <pattern id="gold2" width="6" height="6" patternUnits="userSpaceOnUse" patternTransform="rotate(40)"><rect width="6" height="6" fill="#94703f"/><rect width="2.2" height="6" fill="#5c4122"/></pattern>
 <linearGradient id="gem" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#a9d3d0"/><stop offset="1" stop-color="#4a8086"/></linearGradient>
 <radialGradient id="vig{key}" cx="50%" cy="50%" r="72%"><stop offset="0.55" stop-color="#000" stop-opacity="0"/><stop offset="1" stop-color="#000" stop-opacity="0.6"/></radialGradient>
 <filter id="mottle{key}" x="0" y="0" width="100%" height="100%"><feTurbulence type="fractalNoise" baseFrequency="0.028" numOctaves="3" seed="{seed}"/><feColorMatrix type="matrix" values="0 0 0 0 0  0 0 0 0 0  0 0 0 0 0  1.5 0 0 0 -0.55"/></filter>
 <filter id="grain{key}" x="0" y="0" width="100%" height="100%"><feTurbulence type="fractalNoise" baseFrequency="0.85" numOctaves="2" seed="{seed+5}"/><feColorMatrix type="matrix" values="0 0 0 0 1  0 0 0 0 0.92  0 0 0 0 0.8  1.6 0 0 0 -0.78"/></filter>
 <filter id="glow" x="-20%" y="-20%" width="140%" height="140%">
  <feTurbulence type="fractalNoise" baseFrequency="0.045" numOctaves="2" seed="{seed+9}" result="n"/>
  <feDisplacementMap in="SourceGraphic" in2="n" scale="3.4" xChannelSelector="R" yChannelSelector="G" result="r"/>
  <feTurbulence type="fractalNoise" baseFrequency="0.35" numOctaves="3" seed="{seed+13}" result="w"/>
  <feColorMatrix in="w" type="matrix" values="0 0 0 0 0  0 0 0 0 0  0 0 0 0 0  -6 0 0 0 5.05" result="wm"/>
  <feComposite in="r" in2="wm" operator="in" result="worn"/>
  <feGaussianBlur in="SourceAlpha" stdDeviation="2.2" result="b"/><feOffset in="b" dy="3" result="o"/>
  <feComponentTransfer in="o" result="sh"><feFuncA type="linear" slope="0.75"/></feComponentTransfer>
  <feMerge><feMergeNode in="sh"/><feMergeNode in="worn"/></feMerge>
 </filter>
 <style>
  .g{{fill:url(#gold);stroke:#120c07;stroke-width:5;stroke-linejoin:round;paint-order:stroke fill}}
  .g2{{fill:url(#gold2);stroke:#120c07;stroke-width:5;stroke-linejoin:round;paint-order:stroke fill}}
  .gem{{fill:url(#gem);stroke:#0d1619;stroke-width:4;stroke-linejoin:round;paint-order:stroke fill}}
  .d{{fill:#1a120b}}
 </style>
</defs>
<rect width="256" height="256" fill="url(#bg{key})"/>
<rect width="256" height="256" filter="url(#mottle{key})" opacity="0.45"/>
<g filter="url(#glow)">{body}</g>
<rect width="256" height="256" fill="url(#vig{key})"/>
<rect width="256" height="256" filter="url(#grain{key})" opacity="0.10"/>
<rect x="4" y="4" width="248" height="248" rx="6" fill="none" stroke="#0a0806" stroke-width="8"/>
<rect x="11" y="11" width="234" height="234" rx="3" fill="none" stroke="#c9a061" stroke-opacity="0.32" stroke-width="1.5"/>
</svg>"""

order = ["FIRST_STEPS","HOMESTEAD","SCOUTS_MAP","FIRST_BLOOD","SUPPLY_LINES","FOR_HIRE","MARCH_OF_WAR","VETERANS","STRATEGIST","HALFWAY","ALTAR_HUNTER","EXECUTIONER","SHOPKEEPER_FRIEND","PERFECT_DODGE","STACK_15","CITY_SIEGE","THRONE_TAKEN","FULL_MAP","LORE_MASTER","DEEP_POCKETS"]
assert set(order) == set(S), set(order) ^ set(S)
html = '<!doctype html><html><head><meta charset="utf-8"><style>body{margin:0;background:#000}svg{display:block}</style></head><body>'
for i, k in enumerate(order):
    cat, body = S[k]
    # every gradient id must be unique per document: suffix them
    s = svg(k, cat, body, i * 7 + 3)
    for gid in ('gold2', 'goldH', 'gold', 'gem', 'rim', 'glow'):
        pass
    html += s
html += '</body></html>'
# make ids unique per svg
out = []
for i, k in enumerate(order):
    cat, body = S[k]
    s = svg(k, cat, body, i * 7 + 3)
    for gid in ('gold2', 'goldH', 'gem', 'glow', 'gold'):
        s = s.replace(f'url(#{gid})', f'url(#{gid}_{k})').replace(f'id="{gid}"', f'id="{gid}_{k}"')
    out.append(s)
html = '<!doctype html><html><head><meta charset="utf-8"><style>body{margin:0;background:#000}svg{display:block}</style></head><body>' + ''.join(out) + '</body></html>'
open(os.path.join(OUT, 'icons.html'), 'w').write(html)
open(os.path.join(OUT, 'order.txt'), 'w').write('\n'.join(order))
print('ok', len(order))
