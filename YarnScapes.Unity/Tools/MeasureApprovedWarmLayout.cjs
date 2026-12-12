#!/usr/bin/env node
// node Tools/MeasureApprovedWarmLayout.cjs [--check | --output candidate.json] [--chrome /path/to/chrome]
// Requires Node, desktop Chrome and python3 with Pillow; reads the checked-in review offline.
'use strict';
const fs = require('node:fs');
const os = require('node:os');
const path = require('node:path');
const { pathToFileURL } = require('node:url');
const { spawnSync } = require('node:child_process');
const { parseArgs } = require('node:util');
const ChromePipe = require('./WarmChromePipe.cjs');
const { createHash } = require('node:crypto');

const root = path.resolve(__dirname, '..');
const design = 'Design/Reviews/2026-12-12-ui-and-levels/selected';
const approved = path.join(root, 'Design/UIFidelity/ApprovedWarm/layout.json');
const sizes = [[360,800],[376,668],[390,844],[576,768],[700,740]];
const pages = ['library', 'daily', 'collection', 'weave'];
const { values: args } = parseArgs({ options: {
  check: {type:'boolean'}, output: {type:'string'}, chrome: {type:'string'}
}});
const chrome = args.chrome || (process.platform === 'darwin'
  ? '/Applications/Google Chrome.app/Contents/MacOS/Google Chrome' : 'google-chrome');
if (args.output && args.check) throw Error('Choose --check or --output FILE');

const selectors = {
  common: '#app,.body,.shell,.weave-body,.mast,.brand,.back,.tool,.title,.footer,.footer a,.nav-art,.nav-art-halo',
  library: '.filters,.filters button,.hero,.hero-copy,.hero .label,.hero h2,.meter-line,.meter-line > span,.meter,.meter b,.primary,.hero-mat,.sectionhead,.sectionhead h2,.quiet,.grid,.piece-card,.card-mat,.card-copy,.card-title,.status',
  daily: '.calendar-empty,.calendar-empty h2,.empty-text,.secondary',
  collection: '.segment,.segment button,.pieces-count,.widecard,.piece-mat,.widecopy,.widecopy h2,.piece-bottom,.piece-bottom > span,.browse',
  weave: '.weave-main,.weave-track,.weave-track > span,.meter,.meter b,.board-frame,.board,.spool-tray,.spool-head,.spool-head h2,#selection,.spools,.spool,.spool-material,.spool-number'
};

// This function executes in the document. Measured rectangles retain CSS subpixel precision.
async function inspect(page, rules) {
  await document.fonts.ready;
  await Promise.all(Array.from(document.images, img => img.decode()));
  await new Promise(resolve => requestAnimationFrame(() => requestAnimationFrame(resolve)));
  if (document.querySelector('#app').dataset.view !== page) throw Error('Wrong page: '+page);
  const frame = r => [r.x, r.y, r.width, r.height].map(n => Number(n.toFixed(4)));
  const topStyle = getComputedStyle(document.documentElement);
  const tokens = Object.fromEntries(['paper','surface','mat','heading','ink','muted','accent',
    'pressed','on-accent','tint','progress-track','line'].map(key => [key,topStyle.getPropertyValue('--'+key).trim()]));
  const probe = document.createElement('div');
  probe.style.cssText = 'position:fixed;visibility:hidden;padding:env(safe-area-inset-top) env(safe-area-inset-right) env(safe-area-inset-bottom) env(safe-area-inset-left)';
  document.body.append(probe);
  const safeInsets = ['Top','Right','Bottom','Left'].map(side => parseFloat(getComputedStyle(probe)['padding'+side]));
  probe.remove();
  const nodes = {};
  const e = document.querySelectorAll([rules.common,rules[page],'img','svg.icon'].join(','));
  for (const el of e) {
    const type = el.id || el.classList[0] || el.localName;
    let key = type;
    for (let i = 2; Object.hasOwn(nodes, key); i++) key = type + ':' + i;
    const style = getComputedStyle(el);
    const appearance = {color:style.color, fill:style.backgroundColor};
    if (el instanceof SVGElement) appearance.svgFill = style.fill;
    if (style.backgroundImage !== 'none') appearance.gradient = style.backgroundImage;
    if (style.boxShadow !== 'none') appearance.shadow = style.boxShadow;
    if (parseFloat(style.borderRadius)) appearance.radius = style.borderRadius;
    if (style.borderWidth !== '0px') {
      appearance.border = [style.borderWidth,style.borderStyle,style.borderColor];
    }
    if (style.overflowX !== 'visible' || style.overflowY !== 'visible') {
      appearance.overflow = [style.overflowX,style.overflowY];
    }
    const node = {box:frame(el.getBoundingClientRect()), appearance};
    const directText = Array.from(el.childNodes).filter(n => n.nodeType === Node.TEXT_NODE && n.textContent.trim());
    if (directText.length) {
      node.text = directText.map(n => n.textContent.trim()).join(' ');
      appearance.typography = [style.fontFamily,style.fontSize,style.fontWeight,style.lineHeight,style.letterSpacing,style.textAlign];
      node.textRects = directText.flatMap(t => {
        const range = document.createRange();
        range.selectNodeContents(t);
        return [...range.getClientRects()].map(frame);
      });
      el.setAttribute('data-layout-probe', key);
    }
    if (el instanceof HTMLImageElement) {
      node.asset = el.getAttribute('src');
      node.sourceSize = [el.naturalWidth,el.naturalHeight];
      node.fit = [style.objectFit,style.objectPosition];
    }
    for (const attr of ['aria-label','aria-pressed','aria-current','href']) {
      if (el.hasAttribute(attr)) node[attr] = el.getAttribute(attr);
    }
    const pseudo = getComputedStyle(el, '::after');
    if (pseudo.content !== 'none' && pseudo.content !== 'normal') {
      node.after = {fill:pseudo.backgroundColor, width:pseudo.width, height:pseudo.height,
        left:pseudo.left, bottom:pseudo.bottom, radius:pseudo.borderRadius};
    }
    nodes[key] = node;
  }
  return {tokens, safeInsets, viewport:[innerWidth,innerHeight,devicePixelRatio], nodes};
}

async function inspectFonts(browser,node,nodes) {
  const attributes = node.attributes || [];
  const index = attributes.indexOf('data-layout-probe');
  if (index >= 0) {
    const key = attributes[index+1];
    const {fonts} = await browser.tab('CSS.getPlatformFontsForNode',{nodeId:node.nodeId});
    nodes[key].appearance.faces = fonts.map(f=>[f.familyName,f.postScriptName,f.isCustomFont]);
    if (!fonts.length) throw Error('No rendered font for '+key);
  }
  await Promise.all((node.children||[]).map(n=>inspectFonts(browser,n,nodes)));
}

// PNG and lossless WebP often have different encodings for identical RGB pixels.
function verifyGolden(png, golden) {
  const verify = `
import io, sys
from PIL import Image, ImageChops
with Image.open(sys.argv[1]) as ref, Image.open(io.BytesIO(sys.stdin.buffer.read())) as shot:
    if ref.size != shot.size or ImageChops.difference(ref.convert("RGB"),shot.convert("RGB")).getbbox():
        sys.exit("Browser pixels differ from approved file: " + sys.argv[1])
`;
  const child = spawnSync('python3',['-c',verify,golden],{input:png,encoding:'utf8'});
  if (child.error) throw child.error;
  if (child.status!==0) throw Error(child.stderr.trim() || 'Pixel verification failed');
}

async function measure() {
  const profile = fs.mkdtempSync(path.join(os.tmpdir(),'yarn-layout-'));
  const browser = new ChromePipe(profile,chrome);
  const output = {
    schema:1, source:design+'/friendly.html', fixtureId:'warm-sunflower-240-v1',
    units:{box:'[x,y,width,height] top-left layout viewport, logical CSS pixels',
      textRects:'Text range rectangles, not glyph ink bounds', safeInsets:'[top,right,bottom,left] logical CSS pixels',
      typography:'[CSS font-family, font-size, weight, line-height, letter-spacing, align]',
      faces:'[actual family, actual PostScript name, web font] reported by Chrome for visible text nodes',
      pixelMapping:'Multiply CSS coordinates by viewport DPR; retain fractional values during layout'},
    fonts:{Rubik:{files:['Assets/Resources/Fonts/Rubik-Regular.ttf','Assets/Resources/Fonts/Rubik-Medium.ttf','Assets/Resources/Fonts/Rubik-Bold.ttf'],license:design+'/assets/Rubik-OFL.txt'},
      headings:{css:'Baskerville, "Baskerville Old Face", Georgia, serif',coverage:'Host font; no bundled Baskerville asset in this Unity project. Confirm redistribution rights or approve and rebaseline a different face before cross-platform fidelity sign-off.'}},
    goldens:'20 warm-*.webp stills, English, DPR 2, default scroll position, zero safe-area insets. Other scales, notch insets, locales and dynamic states need separate captures.',
    symbols:{standard:design+'/friendly.html#paths',footer:design+'/friendly-nav.js'},
    fixture:{library:'All; in-progress Sunflower 33%; Ginger Kitten, Pocket Camera, River Otter, Lotus Mandala',
      weave:'Sunflower 240 / 720 stitches; selected spool 4 of 6',collection:'Completed; one finished Pocket Camera',daily:'No artwork scheduled'},
    styleTable:{}, screens:{}
  };
  try {
    await browser.start();
    output.browser = (await browser.send('Browser.getVersion')).product;
    for (const [width,height] of sizes) {
      await browser.tab('Emulation.setDeviceMetricsOverride',{width,height,deviceScaleFactor:2,mobile:true,screenWidth:width,screenHeight:height});
      for (const page of pages) {
        const location = pathToFileURL(path.join(root,output.source)).href+'?view='+page;
        const result = await browser.tab('Page.navigate',{url:location});
        if (result.errorText) throw Error(result.errorText);
        const expr = '('+inspect.toString()+')('+JSON.stringify(page)+','+JSON.stringify(selectors)+')';
        const read = await browser.tab('Runtime.evaluate',{expression:expr,returnByValue:true,awaitPromise:true});
        if (read.exceptionDetails) throw Error(read.exceptionDetails.exception?.description || read.exceptionDetails.text);
        const {tokens,safeInsets,viewport,nodes} = read.result.value;
        if (viewport.join()!==[width,height,2].join() || safeInsets.some(Boolean)) throw Error('Viewport differs');
        if (!output.tokens) output.tokens=tokens;
        const {root:doc} = await browser.tab('DOM.getDocument',{depth:-1});
        await inspectFonts(browser,doc,nodes);
        for (const node of Object.values(nodes)) {
          const style = node.appearance;
          const id = createHash('sha256').update(JSON.stringify(style)).digest('hex').slice(0,12);
          output.styleTable[id]=style;
          node.appearance=id;
        }
        const shot = await browser.tab('Page.captureScreenshot',{format:'png',fromSurface:true,captureBeyondViewport:false});
        const file = path.join(root, design, 'friendly-review/screens', 'warm-'+page+'-'+width+'.webp');
        verifyGolden(Buffer.from(shot.data,'base64'),file);
        output.screens[page+'-'+width]={viewport,safeInsets,nodes};
      }
    }
    return output;
  } finally {
    await browser.stop();
    fs.rmSync(profile,{recursive:true,force:true});
  }
}

measure().then(data=>{
  // Compact each simple array so coordinate values stay together on a single line.
  const json=JSON.stringify(data,null,2).replace(/\[\s*(?:-?\d+(?:\.\d+)?,\s*)*-?\d+(?:\.\d+)?\s*\]/g,
    array=>'['+JSON.parse(array).join(', ')+']')+'\n';
  if (args.output) {
    const dest=path.resolve(args.output);
    fs.mkdirSync(path.dirname(dest),{recursive:true});
    fs.writeFileSync(dest,json);
  } else if (fs.readFileSync(approved,'utf8')!==json) {
    throw Error('Layout differs from the committed contract; use --output candidate.json to inspect.');
  }
  console.log('Verified 20 browser images against their approved pixels and measured '+Object.keys(data.styleTable).length+' distinct styles.');
}).catch(err=>{console.error(err.message);process.exitCode=1;});
