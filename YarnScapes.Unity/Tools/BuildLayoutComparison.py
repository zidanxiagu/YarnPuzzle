#!/usr/bin/env python3
"""Create a portable comparison from untouched reference and production PNGs."""
import argparse,base64,json
from pathlib import Path

ROOT=Path(__file__).resolve().parents[1]

def data_url(path):return 'data:image/png;base64,'+base64.b64encode(path.read_bytes()).decode()

def main():
    parser=argparse.ArgumentParser();parser.add_argument('capture',type=Path);parser.add_argument('--output',type=Path,required=True);args=parser.parse_args()
    report=json.loads((args.capture/'layout-report.json').read_text())
    pages=[]
    for page in report['pages']:
        page['reference']=data_url(ROOT/'Assets/Editor/UIFidelity/References'/(page['page']+'.png'))
        page['actual']=data_url(args.capture/'native'/(page['page']+'.png'))
        pages.append(page)
    html='''<!doctype html><html lang="zh-CN"><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
<title>YarnScapes · 参考图与实际游戏叠图</title><style>
*{box-sizing:border-box}body{margin:0;background:#f1f5fa;color:#142342;font:15px/1.55 system-ui,sans-serif}header{padding:24px 28px 12px;background:white}h1{font-size:24px;margin:0 0 8px}p{margin:6px 0;color:#526078}button,select{font:inherit;border:1px solid #b7c9db;background:white;border-radius:9px;padding:8px 14px;cursor:pointer}button.active{background:#00afda;color:white;border-color:#008eba}nav,.controls{display:flex;gap:10px;flex-wrap:wrap;align-items:center}.controls{padding:14px 28px;background:#e6edf6;position:sticky;top:0;z-index:5}input{width:190px;accent-color:#e94c37}.hint{font-size:13px}main{padding:20px 28px}.stage{display:flex;gap:22px;align-items:flex-start;justify-content:center;overflow:auto}.shot{flex:0 0 auto;width:var(--size,470.5px);position:relative}.shot img{display:block;width:100%;height:auto}.shot .actual{position:absolute;left:0;top:0;opacity:.5}.caption{font-size:13px;background:#13234b;color:white;padding:6px 10px;position:absolute;top:0;left:0;z-index:2;border-radius:0 0 6px 0}.focus{position:absolute;border:2px solid #ff29ab;pointer-events:none;z-index:3;display:none;background:#ff29ab15}h2{font-size:18px;margin:26px 0 10px}table{border-collapse:collapse;background:white;width:100%;font-size:13px}th,td{text-align:left;padding:8px 12px;border-bottom:1px solid #e4ebf4}tbody tr{cursor:pointer}tbody tr:hover{background:#fff3c9}code{font-size:12px}details{margin:20px 0}summary{cursor:pointer;font-weight:600}.good{color:#067869;font-weight:600}.note{background:#fff7d9;border-radius:9px;padding:12px 16px;margin:12px 0}#dimensions{font-weight:600}#aside{display:none}@media(max-width:700px){header,main,.controls{padding-left:14px;padding-right:14px}.shot{max-width:100%}.stage{justify-content:flex-start}h1{font-size:21px}}
</style><header><h1>第 7 轮指定效果图 · Unity 实际页面 v4</h1><p>唯一参考：aigc/market-study-2026-11-17/round-7-selected-ui。原生 941 × 1672 截图。拖动透明度可检查控件边缘、文字尺寸、基线与间距；图片未经缩放处理或合成。</p><nav id="tabs"></nav><p class="hint">实际画面来自 Bootstrap 正式页面与真实关卡，使用隔离验收存档。不同关卡插画、动态标题与统计没有替换成效果图内容。</p></header>
<div class="controls"><select id="mode" aria-label="对比模式"><option value="overlay">叠图</option><option value="reference">只看参考图</option><option value="actual">只看实际游戏</option><option value="side">左右对照</option></select><label>实际图 <input id="opacity" aria-label="实际图透明度" type="range" min="0" max="100" value="50"> <span id="amount">50%</span></label><select id="zoom" aria-label="显示比例"><option value="470.5">50% 显示</option><option value="941">100% 原始像素</option><option value="329.35">35% 显示</option></select><button id="clear">清除定位框</button></div>
<main><div id="dimensions"></div><div class="stage"><div class="shot" id="primary"><img id="reference" alt="参考效果图"><img id="actual" class="actual" alt="实际 Unity 游戏"><span class="caption" id="caption">参考 + 实际叠图</span><div class="focus"></div></div><div class="shot" id="aside"><img id="sideActual" alt="实际游戏"><span class="caption">实际游戏</span><div class="focus"></div></div></div>
<p class="note">固定文案和图标已使用原图前景轮廓；表中同时检验字形重叠率，避免只看外框。动态关卡文字仍为字体排印，作品内容、Logo、皮肤高光及毛线材质仍存在差异，不能据此认定整页逐像素一致。点击下方行可定位到画面。</p>
<h2>同文案的可见字形</h2><table><thead><tr><th>文字 / 节点</th><th>参考 [x, y, 宽, 高]</th><th>实际</th><th>最大偏差</th><th>字形前景 IoU</th></tr></thead><tbody id="textRows"></tbody></table>
<h2>珊瑚按钮可见边缘</h2><table><thead><tr><th>按钮</th><th>参考可见区域</th><th>实际可见区域</th><th>最大偏差</th></tr></thead><tbody id="bodyRows"></tbody></table>
<details><summary>控件框测量（点击展开）</summary><table><thead><tr><th>节点</th><th>参考矩形</th><th>实际矩形</th><th>最大偏差</th></tr></thead><tbody id="rectRows"></tbody></table></details></main>
<script>const pages=__PAGES__;const titles={home:'首页',gameplay:'游戏页',collection:'收藏页'};let current=0;const $=id=>document.getElementById(id);const format=a=>a.map(n=>Math.round(n*100)/100).join(', ');
function focus(r){document.querySelectorAll('.focus').forEach(el=>{el.style.cssText=`display:block;left:${r[0]/941*100}%;top:${r[1]/1672*100}%;width:${r[2]/941*100}%;height:${r[3]/1672*100}%`});$('primary').scrollIntoView({behavior:'smooth',block:'center'})}
function rows(id,items,fields){$(id).replaceChildren();items.forEach(item=>{const tr=document.createElement('tr');fields(item).forEach(value=>{const td=document.createElement('td');td.textContent=value;tr.append(td)});tr.onclick=()=>focus(item.expected);$(id).append(tr)})}
function select(index){current=index;const p=pages[index];$('reference').src=p.reference;$('actual').src=$('sideActual').src=p.actual;document.querySelectorAll('#tabs button').forEach((b,i)=>b.classList.toggle('active',i===index));document.querySelectorAll('.focus').forEach(e=>e.style.display='none');const shared=p.text.filter(t=>t.same_caption);$('dimensions').textContent=`${titles[p.page]} · ${p.rects.length} 个控件框 · ${shared.length} 段相同文案 · 941 × 1672`;
rows('textRows',shared,t=>[t.reference_text+' / '+t.id,format(t.expected),format(t.pixels),t.max_pixel_delta+' px',(t.foreground_iou*100).toFixed(1)+'%']);rows('bodyRows',p.button_bodies,t=>[t.id,format(t.expected),format(t.actual),t.max_delta+' px']);rows('rectRows',p.rects,t=>[t.id,format(t.expected),format(t.actual),Math.round(t.max_delta*1000)/1000+' px']);mode()}
function mode(){const value=$('mode').value;const alpha=$('opacity').value/100;$('actual').style.opacity=value==='actual'?1:value==='reference'||value==='side'?0:alpha;$('aside').style.display=value==='side'?'block':'none';$('caption').textContent=value==='actual'?'实际游戏':value==='overlay'?'参考 + 实际叠图':'参考图';$('amount').textContent=$('opacity').value+'%'}
pages.forEach((p,i)=>{const b=document.createElement('button');b.textContent=titles[p.page];b.onclick=()=>select(i);$('tabs').append(b)});$('opacity').oninput=mode;$('mode').onchange=mode;$('zoom').onchange=()=>document.documentElement.style.setProperty('--size',$('zoom').value+'px');$('clear').onclick=()=>document.querySelectorAll('.focus').forEach(e=>e.style.display='none');select(0);</script></html>'''
    args.output.write_text(html.replace('__PAGES__',json.dumps(pages,ensure_ascii=False)),encoding='utf-8')
    print(args.output)

if __name__=='__main__':main()
