"""Build two standalone OFL TrueType fonts, choosing one outline per codepoint."""
from pathlib import Path
import ctypes
import hashlib
import json
import shutil
import sys

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT/'Temp/FontMergeDeps'))
import freetype
from fontTools.fontBuilder import FontBuilder
from fontTools.ttLib import TTFont
from fontTools.pens.ttGlyphPen import TTGlyphPen
from fontTools.pens.cu2quPen import Cu2QuPen
from fontTools.pens.recordingPen import DecomposingRecordingPen
from fontTools.pens.transformPen import TransformPen

INPUT = ROOT/'Temp/FontMergeInputs'
INPUT.mkdir(parents=True, exist_ok=True)
FONTS = ROOT/'Assets/ShellGF/Fonts'
INPUTS = {
    'cartoon-cn.ttf': FONTS/'CartoonChinese/ZCOOLKuaiLe-Regular.ttf',
    'cartoon-jp.ttf': FONTS/'CartoonChinese/Sources/Yomogi-Regular.ttf',
    'cartoon-kr.ttf': FONTS/'CartoonChinese/Sources/GamjaFlower-Regular.ttf',
    'cartoon-cjk.otf': FONTS/'CartoonChinese/Sources/NotoSansCJKsc-Regular.otf',
    'latin.ttf': ROOT/'Assets/TextMesh Pro/Fonts/LiberationSans.ttf',
    'pixel.ttf': FONTS/'PixelMultilingual/Sources/fusion-pixel-12px-proportional-zh_hans.ttf',
    'pixel-bmp.otf': FONTS/'PixelMultilingual/Sources/unifont-18.0.01.otf',
}
for name, path in INPUTS.items():
    if path.exists(): shutil.copy2(path, INPUT/name)
    if not (INPUT/name).exists(): raise FileNotFoundError(name)

def encoded_set(codec, leads, trails):
    result = set(range(32,127))
    for first in leads:
        for second in trails:
            try: result.update(map(ord, bytes([first,second]).decode(codec)))
            except UnicodeDecodeError: pass
    return result

required = {
    'en-ASCII': set(range(32,127)),
    'zh-GB2312': encoded_set('gb2312', range(0xa1,0xf8), range(0xa1,0xff)),
    'ja-ShiftJIS': encoded_set('shift_jis', [*range(0x81,0xa0),*range(0xe0,0xf0)], range(0x40,0xfd)) | set(range(0xff61,0xffa0)) | set(range(0x3041,0x3097)) | set(range(0x30a1,0x30fb)),
    'ko-KSX1001-and-modern-Hangul': encoded_set('euc_kr', range(0xa1,0xff), range(0xa1,0xff)) | set(range(0xac00,0xd7a4)),
}

class Source:
    def __init__(self, name, embolden=0):
        self.name = name
        self.path = INPUT/name
        self.font = TTFont(self.path)
        self.cmap = self.font.getBestCmap()
        self.upem = self.font['head'].unitsPerEm
        self.glyphs = self.font.getGlyphSet()
        self.strength = round(self.upem*embolden)
        self.face = freetype.Face(str(self.path)) if self.strength else None

    def draw(self, glyph_name, pen, scale):
        target = TransformPen(pen, (scale,0,0,scale,0,0))
        # CFF outlines are converted to TrueType quadratic curves after scaling.
        target = Cu2QuPen(target, max_err=0.5, reverse_direction='CFF ' in self.font)
        if not self.strength:
            recording = DecomposingRecordingPen(self.glyphs)
            self.glyphs[glyph_name].draw(recording)
            recording.replay(target)
            return
        self.face.load_glyph(self.font.getGlyphID(glyph_name), freetype.FT_LOAD_NO_SCALE | freetype.FT_LOAD_NO_HINTING | freetype.FT_LOAD_NO_BITMAP)
        outline = self.face.glyph.outline
        error = freetype.FT_Outline_Embolden(ctypes.byref(outline._FT_Outline), self.strength)
        if error: raise RuntimeError((self.name, glyph_name, error))
        open_contour = False
        def xy(v): return (v.x-self.strength/2, v.y-self.strength/2)
        def move(v, _):
            nonlocal open_contour
            if open_contour: target.closePath()
            target.moveTo(xy(v)); open_contour=True
        outline.decompose(move_to=move, line_to=lambda v,_:target.lineTo(xy(v)),
                          conic_to=lambda a,b,_:target.qCurveTo(xy(a),xy(b)),
                          cubic_to=lambda a,b,c,_:target.curveTo(xy(a),xy(b),xy(c)))
        if open_contour: target.closePath()

def build(style, sources, output):
    primary=sources[0]
    requested=set(primary.cmap) | set().union(*required.values()) | set(range(0x3400,0xa000)) | set(range(0x3000,0x3200))
    requested={cp for cp in requested if cp>=32 and not 0xd800<=cp<=0xdfff}
    missing=[]; chosen={}
    for cp in sorted(requested):
        for index, src in enumerate(sources):
            if cp in src.cmap and src.cmap[cp] != '.notdef': chosen[cp]=(index,src.cmap[cp]); break
        else: missing.append(cp)
    essential=set().union(*required.values())
    if essential-set(chosen): raise RuntimeError(('Missing required repertoire', sorted(essential-set(chosen))))
    builder=FontBuilder(primary.upem,isTTF=True)
    glyphs={'.notdef':TTGlyphPen(None).glyph()}; metrics={'.notdef':(primary.upem//2,0)}
    order=['.notdef']; cmap={}; built={}; counts={src.name:0 for src in sources}
    for cp,key in chosen.items():
        if key not in built:
            index,glyph_name=key; src=sources[index]
            name=f'g{len(order):05d}'
            pen=TTGlyphPen(None); scale=primary.upem/src.upem
            src.draw(glyph_name,pen,scale)
            glyph=pen.glyph(); glyph.recalcBounds(None)
            glyphs[name]=glyph
            metrics[name]=(round(src.font['hmtx'].metrics[glyph_name][0]*scale),getattr(glyph,'xMin',0))
            order.append(name); built[key]=name
        cmap[cp]=built[key]; counts[sources[key[0]].name]+=1
    if len(order)>=65535: raise RuntimeError('TrueType glyph limit exceeded')
    builder.setupGlyphOrder(order); builder.setupCharacterMap(cmap); builder.setupGlyf(glyphs)
    builder.setupHorizontalMetrics(metrics)
    hhea=primary.font['hhea']; os2=primary.font['OS/2']
    builder.setupHorizontalHeader(ascent=hhea.ascent,descent=hhea.descent,lineGap=hhea.lineGap)
    family=f'ShellGF {style} CJK'
    copyrights='\n'.join(dict.fromkeys(src.font['name'].getDebugName(0) or src.name for src in sources))
    builder.setupNameTable({'familyName':family,'styleName':'Regular','fullName':family+' Regular',
        'psName':'ShellGF'+style+'CJK-Regular','uniqueFontIdentifier':family+' 1.000',
        'version':'Version 1.000','copyright':copyrights,
        'description':'Derived glyph merge for Chinese, English, Japanese and Korean. One outline per codepoint. Upstream authors and OFL notices retained in Licenses.',
        'licenseDescription':'SIL Open Font License, Version 1.1. See accompanying Licenses.',
        'licenseInfoURL':'https://openfontlicense.org'})
    ymax=max(getattr(g,'yMax',0) for g in glyphs.values()); ymin=min(getattr(g,'yMin',0) for g in glyphs.values())
    builder.setupOS2(sTypoAscender=os2.sTypoAscender,sTypoDescender=os2.sTypoDescender,sTypoLineGap=os2.sTypoLineGap,
        usWinAscent=max(ymax,0),usWinDescent=max(-ymin,0),fsSelection=0x40)
    builder.setupPost(); builder.setupMaxp()
    builder.save(output)
    verified=TTFont(output); actual=set(verified.getBestCmap())
    checks=[{'repertoire':name,'required':len(cps),'missing':[f'U+{cp:04X}' for cp in sorted(cps-actual)]} for name,cps in required.items()]
    if any(c['missing'] for c in checks): raise RuntimeError(checks)
    result={'style':style,'file':str(output.relative_to(ROOT)).replace('\\','/'),'codepoints':len(actual),'glyphs':len(order),
        'bytes':output.stat().st_size,'sha256':hashlib.sha256(output.read_bytes()).hexdigest(),
        'source_selection':counts,'checks':checks,'optional_unavailable_codepoints':[f'U+{cp:04X}' for cp in missing]}
    print(json.dumps({k:v for k,v in result.items() if k not in ('optional_unavailable_codepoints','checks')},ensure_ascii=False),flush=True)
    return result

report={'method':'Physical outline merge into standalone TrueType files. No runtime fallback fonts.',
        'inputs':[{'name':name,'sha256':hashlib.sha256((INPUT/name).read_bytes()).hexdigest()} for name in INPUTS],
        'fonts':[]}
report['fonts'].append(build('Cartoon',[Source('cartoon-cn.ttf'),Source('cartoon-jp.ttf',.04),Source('cartoon-kr.ttf',.024),Source('cartoon-cjk.otf'),Source('latin.ttf')],FONTS/'Cartoon/CartoonCJK.ttf'))
report['fonts'].append(build('Pixel',[Source('pixel.ttf'),Source('pixel-bmp.otf')],FONTS/'Pixel/PixelCJK.ttf'))
(FONTS/'MergeReport.json').write_text(json.dumps(report,ensure_ascii=False,indent=2),encoding='utf-8')
