#!/usr/bin/env python3
"""Create a self-contained comparison of native Bootstrap frames, golden stills and interactive prototype exports."""
import argparse
import json
from pathlib import Path
import shutil

from PIL import Image, ImageChops, ImageDraw, ImageFont
from ReviewApprovedWarmGallery import physical_box
from VerifyApprovedWarmUI import LOCK, LOCK_SHA256, PROJECT, baseline_errors, compare_pixels, inspect_case, sha

PAGES = {
    "library":"图库","daily":"每日","collection":"收藏 · 已完成","weave":"编织",
    "settings":"设置","complete":"作品详情 / 完成","collection-ongoing":"收藏 · 进行中","game-settings":"编织设置",
    "calendar":"日历展开","collection-empty":"收藏 · 空态","replay-confirm":"重玩确认",
    "exit-confirm":"退出确认","save-error":"保存失败","unavailable":"作品不可用","finished-now":"刚刚完成","startup":"启动品牌页"}
MAIN = list(PAGES)[:4]
SUPPLEMENT = list(PAGES)[4:8]
REGIONS = {"library":["filters","hero","grid","footer"],"daily":["calendar-empty","secondary","footer"],
           "collection":["segment","widecard","secondary","footer"],"weave":["weave-track","board","spool-tray"]}
EXPECTED_CHECKS = {"bootstrap","settings-entry","persist-Music","persist-Sound","persist-AutoColor","persist-ShowCompleted",
                  "exit-dialog","cancel-exit","daily-empty","calendar-months","collection-in-progress","collection-completed",
                  "camera-detail","camera-category","cancel-replay","restore-sunflower","spool-live-label","game-settings-persist","save-error","persist-availability","unavailable-artwork","detail-settings-return","detail-collection-return","game-persist-Sound","game-persist-AutoColor",
                  "stitch-saved-retry","replay-resets-selected-piece","last-stitch-completes","next-artwork","return-library"}

def read(path):
    return json.loads(path.read_text())

def write(path, value):
    path.write_text(json.dumps(value, ensure_ascii=False, indent=2) + "\n")

def measure(a, b):
    diff=ImageChops.difference(a.convert("RGBA"),b.convert("RGBA"))
    maximum=diff.getchannel(0)
    for channel in diff.split()[1:]:
        maximum = ImageChops.lighter(maximum,channel)
    total=a.width*a.height
    changed=total-maximum.histogram()[0]
    return {"pixels":total,"differentPixels":changed,"maxChannelDelta":maximum.getextrema()[1]}

def review(folder):
    spec=read(LOCK)
    problems=baseline_errors(spec,PROJECT)
    if sha(LOCK)!=LOCK_SHA256 or problems: raise ValueError("Golden lock failed: "+str(problems))
    layout=read(LOCK.with_name("layout.json"))
    proto=read(folder/"prototype/source.json")
    if sha(PROJECT/proto["source"]) != proto["sourceSha256"]: raise ValueError("Prototype source mismatch")
    proto_sha={entry["file"]:entry["sha256"] for entry in proto["frames"]}
    cases=[]; flows=[]; build_ids=set()
    for sub in ("reference","difference"):
        (folder/sub).mkdir(exist_ok=True)
    for view in spec["viewports"]:
        w,h=view["width"],view["height"]
        flow=read(folder/"actual"/f"flow-{w}.json")
        if flow["scene"]!="Bootstrap" or (flow["logicalWidth"],flow["logicalHeight"])!=(w,h):
            raise ValueError(f"Interaction metadata {w}")
        checks={item["id"] for item in flow["checks"] if item["passed"]}
        if not EXPECTED_CHECKS.issubset(checks) or len(checks)!=len(flow["checks"]):
            raise ValueError(f"Missing checks {w}: {EXPECTED_CHECKS-checks}")
        flows.append({"width":w,"height":h,"passed":len(checks),"report":f"actual/flow-{w}.json"})
        for page,title in PAGES.items():
            id=f"{page}-{w}"; file=id+".png"; image=folder/"actual"/file
            side=read(image.with_suffix(".json"))
            if (side["source"]!="unity-bootstrap" or side["scene"]!="Bootstrap" or side["captureMethod"]!="ScreenCapture.CaptureScreenshotAsTexture" or
                side["referenceOverlayVisible"] or side["page"]!=page or side["sha256"]!=sha(image) or side["buildGUID"]!=flow["buildGUID"] or
                (side["logicalWidth"],side["logicalHeight"],side["pixelWidth"],side["pixelHeight"],side["dpr"])!=(w,h,2*w,2*h,2)):
                raise ValueError(f"Native provenance {id}")
            build_ids.add(side["buildGUID"])
            row={"id":id,"page":page,"title":title,"width":w,"height":h,"actual":"actual/"+file,"sidecar":"actual/"+id+".json",
                 "basis":"无独立原稿","screen":side["state"]["screen"],"regions":{}}
            with Image.open(image) as actual:
                if actual.format!="PNG" or actual.size!=(2*w,2*h): raise ValueError(id)
                if page in MAIN:
                    compared=inspect_case(spec,PROJECT,folder/"actual",folder/"difference",page,view)
                    errors=[issue for issue in compared["errors"] if issue!="pixels differ"]
                    if errors: raise ValueError(f"{id} {errors}")
                    source=PROJECT/spec["screens"][id]["path"]
                    target=folder/"reference"/source.name
                    shutil.copyfile(source,target)
                    row.update(basis="原确认图",reference="reference/"+target.name,evidence="strict")
                    row.update({k:compared[k] for k in ("pixels","differentPixels","maxChannelDelta")})
                    if compared.get("difference"): row["diff"]="difference/"+compared["difference"]
                    with Image.open(target) as design:
                        for name in REGIONS[page]:
                            box=physical_box(layout["screens"][id]["nodes"][name]["box"],2)
                            clip=(max(0,box[0]),max(0,box[1]),min(actual.width,box[2]),min(actual.height,box[3]))
                            if clip[2]>clip[0] and clip[3]>clip[1]:
                                row["regions"][name]=dict(box=clip,**measure(design.crop(clip),actual.crop(clip)))
                        earlier = PROJECT/"Acceptance/2026-12-12"/("warm-library-game" if page=="library" else "approved-warm-scaffold")/"actual"/file
                        if earlier.is_file():
                            with Image.open(earlier) as old:
                                row["priorDifferentPixels"]=measure(design,old)["differentPixels"]
                                if page=="library":
                                    row["previousGalleryDifferentPixels"]=measure(old,actual)["differentPixels"]
                                    if row["previousGalleryDifferentPixels"]: raise ValueError(f"Existing production library changed {id}")
                elif page in SUPPLEMENT:
                    reference=folder/"prototype"/file
                    if sha(reference)!=proto_sha[file]: raise ValueError("Prototype "+id)
                    row.update(basis="补充原型导出",reference="prototype/"+file,evidence="prototype")
                    with Image.open(reference) as design:
                        if design.size!=actual.size: raise ValueError("Prototype resolution "+id)
                        out=compare_pixels(design,actual,folder/"difference"/(id+".diff.png"))
                        row.update({k:out[k] for k in ("pixels","differentPixels","maxChannelDelta")})
                        if out.get("difference"): row["diff"]="difference/"+out["difference"]
            cases.append(row)
    if len(build_ids)!=1: raise ValueError("Multiple player builds")
    result={"buildGUID":next(iter(build_ids)),"unityVersion":side["unityVersion"],"graphics":side["graphicsDevice"],
            "fontMode":"本机预览" if side["localFontPreviewBuild"] else "发行配置","cases":cases,"flows":flows,
            "strictIdentical":sum(r.get("differentPixels")==0 for r in cases if r["page"] in MAIN),
            "strictTotal":len(MAIN)*len(flows),"prototypeTotal":len(SUPPLEMENT)*len(flows),"referenceLock":LOCK_SHA256}
    write(folder/"result.json",result)
    return result

HTML="""<!doctype html><html lang="zh-CN"><meta charset="UTF-8"><meta name="viewport" content="width=device-width,initial-scale=1">
<title>游戏全界面 · 实屏验收</title><style>
:root{color-scheme:light;font:16px/1.5 system-ui,sans-serif;background:#f7f4ef;color:#302f27}body{max-width:1200px;margin:0 auto;padding:24px}h1{font-size:clamp(26px,4vw,42px);margin:0}a{color:#246548}p{max-width:960px}.controls{display:flex;gap:18px;flex-wrap:wrap;align-items:end;margin:24px 0 12px}label{display:grid;gap:3px;font-weight:650}select{font:inherit;border:1px solid #a9b4a4;border-radius:6px;background:#fff;padding:6px 10px}button{font:inherit}figure{margin:0;min-width:0}figcaption{font-weight:650;margin-bottom:8px}.frames{display:grid;grid-template-columns:repeat(auto-fit,minmax(210px,1fr));gap:18px}.frames figure[hidden]{display:none}.frames img{display:block;width:100%;height:61vh;max-height:680px;object-fit:contain;object-position:top center;background:#e7e5dd;border-radius:6px}.mild{color:#59594f}table{border-collapse:collapse;font-variant-numeric:tabular-nums}td,th{padding:5px 16px 5px 0;text-align:left;border-bottom:1px solid #ccc}summary{cursor:pointer;font-weight:650;margin:18px 0 5px}small{display:block;margin:16px 0}@media(max-width:650px){body{padding:14px}.frames{grid-template-columns:repeat(auto-fit,minmax(120px,1fr));gap:6px}.frames img{height:auto}figcaption{font-size:13px}}
</style><h1>游戏全界面 · 实屏验收</h1><p id="lead"></p><div class="controls"><label>界面<select id="page"></select></label>
<label>逻辑尺寸<select id="viewport"></select></label><label><span>像素差</span><input type="checkbox" id="showDiff"></label></div>
<p id="metric"></p><div class="frames"><figure id="gold"><figcaption id="basis"></figcaption><a><img alt="所选界面的设计对照"></a></figure><figure><figcaption>Unity · Bootstrap 实屏</figcaption><a><img id="actual" alt="所选尺寸的完整游戏实屏"></a></figure><figure id="delta" hidden><figcaption>差异 ×4</figcaption><a><img alt="RGBA 差异热图"></a></figure></div><small id="links"></small>
<details><summary>查看此页局部与五档尺寸</summary><div id="coverage"></div></details><p class="mild">编织区和缩略图来自游戏实际针脚与存档。比较使用完整原始尺寸的 RGBA 四通道，每个通道的任何变化都会记作一个不同像素。黑色差异图代表一致。</p><p><a href="daily-five.png">每日五屏并排</a> · <a href="collection-five.png">收藏五屏并排</a> · <a href="weave-five.png">编织五屏并排</a></p><p><a href="result.json">原始测量 JSON</a> · <a href="README.md">复跑说明及范围</a> · <a href="runtime-checks.json">发行与高分辨率回归</a> · <a href="repeatability.json">独立进程复拍</a></p>
<script>const DATA=__DATA__, pages=__PAGES__, $=id=>document.getElementById(id);
for(const [id,title] of Object.entries(pages))$('page').add(new Option(title,id));
for(const f of DATA.flows)$('viewport').add(new Option(f.width+' × '+f.height, f.width));
const query=new URLSearchParams(location.search);$('page').value=query.get('page') in pages?query.get('page'):'daily';
$('viewport').value=DATA.flows.some(f=>String(f.width)===query.get('width'))?query.get('width'):'390';
$('lead').textContent='五种比例，'+DATA.cases.length+' 张独立游戏实屏，'+DATA.flows.reduce((n,f)=>n+f.passed,0)+' 项交互检查通过。原确认图整页零差异 '+DATA.strictIdentical+'/'+DATA.strictTotal+'。';
function image(fig,url){fig.hidden=!url;if(url){fig.querySelector('img').src=url;fig.querySelector('a').href=url}}
function render(){const page=$('page').value, w=Number($('viewport').value);const c=DATA.cases.find(c=>c.page===page&&c.width===w);
const totals='不同像素 '+c.differentPixels?.toLocaleString()+' / '+c.pixels?.toLocaleString()+'（'+(100*c.differentPixels/c.pixels).toFixed(2)+'%）';
$('metric').textContent=c.reference?c.basis+' · '+totals+(c.basis==='补充原型导出'?'。该视图由同一可点击设计源本次导出。':'。'):'此状态没有独立设计原稿。显示原生游戏实屏及交互证据。';
$('basis').textContent=c.basis;image($('gold'),c.reference);image($('actual').closest('figure'),c.actual);image($('delta'),$('showDiff').checked?c.diff:null);$('showDiff').disabled=!c.diff;
const f=DATA.flows.find(f=>f.width===w);$('links').innerHTML='<a href="'+c.actual+'">打开原尺寸实屏</a> · <a href="'+c.sidecar+'">截图元信息</a> · <a href="'+f.report+'">本尺寸 '+f.passed+' 项交互</a>';
let rows=DATA.cases.filter(c=>c.page===page).map(r=>'<tr><td>'+r.width+' × '+r.height+'</td><td>'+(r.pixels?(100*r.differentPixels/r.pixels).toFixed(2)+'%':'无原稿')+'</td><td>'+Object.entries(r.regions).map(([n,v])=>n+' '+(100*v.differentPixels/v.pixels).toFixed(1)+'%').join(' · ')+'</td></tr>').join('');
$('coverage').innerHTML='<table><tr><th>尺寸</th><th>整页不同</th><th>局部不同像素比例</th></tr>'+rows+'</table>';}
for(const id of ['page','viewport','showDiff'])$(id).addEventListener('change',render);render();</script></html>"""

def overview(folder,r):
    groups=[("daily","每日"),("collection","收藏"),("weave","编织")]
    fontpath=Path("/System/Library/Fonts/Hiragino Sans GB.ttc")
    font=ImageFont.truetype(str(fontpath),22) if fontpath.is_file() else ImageFont.load_default()
    ink=(55,58,48)
    canvas=Image.new("RGB",(1140,612),"#f6f2eb"); draw=ImageDraw.Draw(canvas)
    for j,(page,label) in enumerate(groups):
        row=next(c for c in r["cases"] if c["width"]==390 and c["page"]==page)
        for offset,(key,name) in enumerate((("reference","确认图"),("actual","游戏"))):
            with Image.open(folder/row[key]) as raw:
                im=raw.convert("RGB"); im.thumbnail((179,535),Image.Resampling.LANCZOS)
            x=j*380+offset*182+6
            draw.text((x,18),label+" · "+name,font=font,fill=ink)
            canvas.paste(im,(x,66))
    canvas.crop((0,0,1140,475)).save(folder/"overview-390.png")
    for page,title in groups:
        sheet=Image.new("RGB",(1200,906),"#f6f2eb")
        captions=ImageDraw.Draw(sheet)
        for n,row in enumerate(c for c in r["cases"] if c["page"]==page):
            x=240*n
            captions.text((x+8,9),title+"  "+str(row["width"])+"×"+str(row["height"]),font=font,fill=ink)
            for index,(key,label) in enumerate((("reference","确认稿"),("actual","游戏实屏"))):
                y=44+index*428
                captions.text((x+8,y),label,font=font,fill=ink)
                with Image.open(folder/row[key]) as raw:
                    thumb=raw.convert("RGB"); thumb.thumbnail((227,386),Image.Resampling.LANCZOS)
                sheet.paste(thumb,(x+(240-thumb.width)//2,y+32))
        sheet.save(folder/(page+"-five.png"))

def verify_repeat(folder, repeat, result):
    frames=[]
    for row in result["cases"]:
        name=row["id"]+".png"
        earlier=folder/row["actual"]
        newer=repeat/name
        meta=read(newer.with_suffix(".json"))
        match=sha(earlier)==sha(newer)
        if meta["buildGUID"]!=result["buildGUID"] or meta["sha256"]!=sha(newer) or meta["referenceOverlayVisible"]:
            raise ValueError("Repeat provenance "+name)
        with Image.open(earlier) as a, Image.open(newer) as b:
            if a.size!=b.size: raise ValueError("Repeat native size "+name)
            delta={"differentPixels":0,"pixels":a.width*a.height} if match else measure(a,b)
        entry={"id":row["id"],"firstSHA256":sha(earlier),"secondSHA256":sha(newer),**delta}
        if delta["differentPixels"]:
            dest=folder/"repeat-outliers";dest.mkdir(exist_ok=True)
            shutil.copyfile(newer,dest/name)
            shutil.copyfile(newer.with_suffix(".json"),dest/newer.with_suffix(".json").name)
            entry["secondFrame"]="repeat-outliers/"+name
        frames.append(entry)
    checks=[]
    for flow in result["flows"]:
        name="flow-"+str(flow["width"])+".json"
        again=read(repeat/name)
        first=read(folder/"actual"/name)
        if again["buildGUID"]!=result["buildGUID"] or [c["id"] for c in again["checks"]]!=[c["id"] for c in first["checks"]] or not all(c["passed"] for c in again["checks"]):
            raise ValueError("Repeat interaction failure "+name)
        checks.append({"width":flow["width"],"passed":len(again["checks"])})
    write(folder/"repeatability.json",{"buildGUID":result["buildGUID"],"method":"Two isolated saves and separate native Player launches",
        "identicalPixels":sum(e["differentPixels"]==0 for e in frames),"frames":frames,"flows":checks})


def main():
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument("archive",type=Path)
    parser.add_argument("--repeat",type=Path,help="Independent second native capture of the same build")
    args=parser.parse_args();folder=args.archive
    result=review(folder)
    html=HTML.replace("__DATA__",json.dumps(result,ensure_ascii=False)).replace("__PAGES__",json.dumps(PAGES,ensure_ascii=False))
    (folder/"index.html").write_text(html)
    overview(folder,result)
    if args.repeat:
        verify_repeat(folder,args.repeat,result)
    print(f"{len(result['cases'])} frames, {sum(f['passed'] for f in result['flows'])} checks, {result['strictIdentical']}/{result['strictTotal']} perfect full-screen matches")
if __name__=="__main__": main()
