/* One soft travelling fold in an image of any shape. Geometry and optics use
   local canvas units. The caller draws its normal still at progress 0 and 1. */
(() => {
  'use strict';
  const cache = new WeakMap();
  const clamp = x => Math.max(0, Math.min(1, x));
  const diagonalY = .92, firstPeak = .25, travel = .50;
  function smoother(x) { x = clamp(x); return x*x*x*(x*(x*6-15)+10); }
  function pulse(age) { return age <= 0 ? smoother(1+age/.245) : 1-smoother(age/.221); }
  function canvas(w,h) { const c=document.createElement('canvas'); c.width=w; c.height=h; return c; }

  function silhouette(pixels,sw,sh,fx,fy,w,h,scale) {
    const full={x:0,y:0,w,h,near:0,far:w+diagonalY*h,threshold:0,paint:[0,0,w,h]};
    if(!pixels)return full;
    let maxAlpha=0;
    for(let k=3;k<pixels.length;k+=4)maxAlpha=Math.max(maxAlpha,pixels[k]);
    if(!maxAlpha)return null;
    const threshold=Math.max(1,Math.round(maxAlpha*.08));
    let right=0,bottom=0,left=sw,top=sh,near=Infinity,far=-Infinity;
    let faintLeft=sw,faintRight=0,faintTop=sh,faintBottom=0;
    for(let y=0,k=3;y<sh;y++)for(let x=0;x<sw;x++,k+=4){
      if(!pixels[k])continue;
      faintLeft=Math.min(faintLeft,x);faintRight=Math.max(faintRight,x);
      faintTop=Math.min(faintTop,y);faintBottom=Math.max(faintBottom,y);
      if(pixels[k]<threshold)continue;
      left=Math.min(left,x);right=Math.max(right,x);top=Math.min(top,y);bottom=Math.max(bottom,y);
      const phase=x+.5+diagonalY*(y+.5);
      near=Math.min(near,phase);far=Math.max(far,phase);
    }
    return {x:Math.max(0,(left-fx)/scale),y:Math.max(0,(top-fy)/scale),
      w:Math.min(w,(right-left+1)/scale),h:Math.min(h,(bottom-top+1)/scale),
      near:(near-fx-diagonalY*fy)/scale,far:(far-fx-diagonalY*fy)/scale,threshold,
      paint:[Math.max(0,(faintLeft-1-fx)/scale),Math.max(0,(faintTop-1-fy)/scale),
        Math.min(w,(faintRight+2-fx)/scale),Math.min(h,(faintBottom+2-fy)/scale)]};
  }

  // Distance to the alpha contour, including cutouts and holes. Padded grid
  // borders supply the four real edges for unmasked/opaque images as well.
  function measureEdges(r) {
    const {cols,rows,vertices,pixels,sw,sh,bounds}=r,stride=cols+1;
    const [x0,y0,x1,y1]=bounds.paint;
    const cellX=(x1-x0)/cols,cellY=(y1-y0)/rows,across=Math.hypot(cellX,cellY);
    const spread=Math.max(.01,.23*Math.min(bounds.w,bounds.h));
    for(let j=0,k=0;j<=rows;j++)for(let i=0;i<=cols;i++,k++){
      const a=vertices[k],x=Math.min(sw-1,Math.max(0,Math.round(a.baseU))),y=Math.min(sh-1,Math.max(0,Math.round(a.baseV)));
      a.distance=Math.min(i*cellX,(cols-i)*cellX,j*cellY,(rows-j)*cellY);
      if(pixels && pixels[(y*sw+x)*4+3]<bounds.threshold)a.distance=0;
      if(i)a.distance=Math.min(a.distance,vertices[k-1].distance+cellX);
      if(j)a.distance=Math.min(a.distance,vertices[k-stride].distance+cellY);
      if(i&&j)a.distance=Math.min(a.distance,vertices[k-stride-1].distance+across);
      if(i<cols&&j)a.distance=Math.min(a.distance,vertices[k-stride+1].distance+across);
    }
    for(let j=rows;j>=0;j--)for(let i=cols;i>=0;i--){
      const k=j*stride+i,a=vertices[k];
      if(i<cols)a.distance=Math.min(a.distance,vertices[k+1].distance+cellX);
      if(j<rows)a.distance=Math.min(a.distance,vertices[k+stride].distance+cellY);
      if(i<cols&&j<rows)a.distance=Math.min(a.distance,vertices[k+stride+1].distance+across);
      if(i&&j<rows)a.distance=Math.min(a.distance,vertices[k+stride-1].distance+across);
      a.rim=1-smoother(a.distance/spread);
    }
  }

  function prepare(ctx,image,box,matrix) {
    const w=box.width,h=box.height;
    const deviceX=Math.hypot(matrix.a,matrix.b),deviceY=Math.hypot(matrix.c,matrix.d);
    const scale=Math.min(Math.max(deviceX,deviceY),2.5,Math.sqrt(480000/(w*h)),1800/Math.max(w,h));
    const aligned=matrix.a===scale&&matrix.d===scale&&!matrix.b&&!matrix.c;
    const left=matrix.a*box.x+matrix.e,top=matrix.d*box.y+matrix.f;
    const fx=aligned?left-Math.floor(left):0,fy=aligned?top-Math.floor(top):0;
    const src=image.currentSrc || image.src || '';
    const key=[w,h,scale,fx,fy,image.naturalWidth||image.width,image.naturalHeight||image.height,
      ctx.imageSmoothingEnabled,ctx.imageSmoothingQuality].join('|');
    const entries=cache.get(image)||[],hit=entries.find(entry=>entry.key===key&&entry.src===src);
    if(hit)return hit;

    const sw=Math.max(1,Math.ceil(w*scale+fx)),sh=Math.max(1,Math.ceil(h*scale+fy));
    const source=canvas(sw,sh),sc=source.getContext('2d',{willReadFrequently:true});
    sc.imageSmoothingEnabled=ctx.imageSmoothingEnabled; sc.imageSmoothingQuality=ctx.imageSmoothingQuality;
    sc.drawImage(image,fx,fy,w*scale,h*scale);
    let pixels=null;
    try { pixels=sc.getImageData(0,0,sw,sh).data; } catch(_) { /* Cross-origin sources retain a drawable mesh. */ }
    const bounds=silhouette(pixels,sw,sh,fx,fy,w,h,scale);
    const r={key,src,w,h,fx,fy,scale,source,pixels,sw,sh,bounds};
    if(bounds) {
      const small=Math.min(bounds.w,bounds.h),long=Math.max(bounds.w,bounds.h);
      // Cloth bending depends on its visible size; transparent border adds no mass.
      r.lift=Math.min(18,.0435*(.77*small+.23*Math.sqrt(small*long)));
      const cellSize=Math.max(small/32,long/60,.1);
      const [x0,y0,x1,y1]=bounds.paint;
      r.cols=Math.max(3,Math.min(94,Math.ceil((x1-x0)/cellSize)));
      r.rows=Math.max(3,Math.min(94,Math.ceil((y1-y0)/cellSize)));
      r.margin=Math.ceil((2*r.lift+4)*scale)+2;
      const width=sw+2*r.margin,height=sh+2*r.margin;
      r.surface=canvas(width,height);r.target=r.surface.getContext('2d');
      r.frame=pixels?r.target.createImageData(width,height):null;
      r.mask=canvas(Math.max(2,Math.ceil(width/2)),Math.max(2,Math.ceil(height/2)));
      r.maskCtx=r.mask.getContext('2d');
      r.air=canvas(width,height);r.airCtx=r.air.getContext('2d');
      r.vertices=[];
      const span=Math.max(1/scale,bounds.far-bounds.near);
      for(let j=0;j<=r.rows;j++)for(let i=0;i<=r.cols;i++){
        const x=x0+(x1-x0)*i/r.cols,y=y0+(y1-y0)*j/r.rows;
        r.vertices.push({x0:x,y0:y,baseU:fx+x*scale-.5,baseV:fy+y*scale-.5,
          phase:clamp((x+diagonalY*y-bounds.near)/span),x:0,y:0,z:0,light:1});
      }
      measureEdges(r);
    }
    entries.unshift(r); if(entries.length>2)entries.pop();cache.set(image,entries);
    return r;
  }

  function pose(r,progress,refract){
    const {bounds,scale,cols,rows,vertices}=r,stride=cols+1;
    const middleX=bounds.x+bounds.w/2,middleY=bounds.y+bounds.h/2;
    const focal=4.1*Math.max(bounds.w,bounds.h);
    for(const a of vertices){
      const age=progress-(firstPeak+travel*a.phase);
      const raised=pulse(age),amp=r.lift*(1+.47*a.rim);
      a.z=amp*raised;
      // A small amount of in-plane slack follows the rising ridge. Perspective
      // is applied with the camera fixed above the original cloth plane.
      const trail=(pulse(age-.024)-raised)*amp*.17;
      const parallax=a.z/focal;
      const dx=-.205*a.z+.69*trail+(a.x0-middleX)*parallax;
      const dy=-.595*a.z+.73*trail+(a.y0-middleY)*parallax;
      a.x=r.margin+r.fx+(a.x0+dx)*scale;a.y=r.margin+r.fy+(a.y0+dy)*scale;
    }
    for(let j=0;j<=rows;j++)for(let i=0;i<=cols;i++){
      const k=j*stride+i,a=vertices[k],l=vertices[i?k-1:k],rr=vertices[i<cols?k+1:k];
      const up=vertices[j?k-stride:k],down=vertices[j<rows?k+stride:k];
      const ux=(rr.x-l.x)/scale,uy=(rr.y-l.y)/scale,uz=rr.z-l.z;
      const vx=(down.x-up.x)/scale,vy=(down.y-up.y)/scale,vz=down.z-up.z;
      const nx=uy*vz-uz*vy,ny=uz*vx-ux*vz,nz=ux*vy-uy*vx,n=Math.max(.0001,Math.hypot(nx,ny,nz));
      const incident=(-.46*nx-.47*ny+.75*nz)/n;
      a.light=Math.max(.968,Math.min(1.027,1+.46*(incident-.75)));
      // Optical displacement follows the local depth gradient. A textured
      // surface shifts a fraction of a pixel even on featureless backing paper.
      const bend=refract?Math.max(-.21,Math.min(.21,(-nx-ny)/n*.94))*Math.min(1,r.lift/6):0;
      a.sx=a.baseU+bend*.71*scale;a.sy=a.baseV+bend*.70*scale;
    }
  }

  // Scan one connected, textured surface. Shared edges use the same pixel-centre
  // rule, and alpha is sampled premultiplied at the transparent silhouette.
  function raster(r,a,b,c){
    if(a.y>b.y)[a,b]=[b,a];if(b.y>c.y)[b,c]=[c,b];if(a.y>b.y)[a,b]=[b,a];
    const ay=a.y,by=b.y,cy=c.y;
    if(cy-ay<.0001)return;
    const bx=b.x-a.x,cx=c.x-a.x,bhy=by-ay,chy=cy-ay,det=bx*chy-cx*bhy;
    if(Math.abs(det)<.001)return;
    const dux=((b.sx-a.sx)*chy-(c.sx-a.sx)*bhy)/det;
    const duy=(bx*(c.sx-a.sx)-cx*(b.sx-a.sx))/det;
    const dvx=((b.sy-a.sy)*chy-(c.sy-a.sy)*bhy)/det;
    const dvy=(bx*(c.sy-a.sy)-cx*(b.sy-a.sy))/det;
    const dlx=((b.light-a.light)*chy-(c.light-a.light)*bhy)/det;
    const dly=(bx*(c.light-a.light)-cx*(b.light-a.light))/det;
    const {sw,sh,pixels,frame,surface}=r,out=frame.data;
    for(let y=Math.max(0,Math.ceil(ay-.5));y<Math.min(surface.height,Math.ceil(cy-.5));y++){
      const py=y+.5;
      const xl=a.x+cx*((py-ay)/chy);
      const xr=py<by?a.x+bx*((py-ay)/bhy):b.x+(c.x-b.x)*((py-by)/(cy-by));
      const lo=Math.max(0,Math.ceil(Math.min(xl,xr)-.5)),hi=Math.min(surface.width,Math.ceil(Math.max(xl,xr)-.5));
      let u=a.sx+(lo+.5-a.x)*dux+(py-ay)*duy, v=a.sy+(lo+.5-a.x)*dvx+(py-ay)*dvy;
      let light=a.light+(lo+.5-a.x)*dlx+(py-ay)*dly, index=(y*surface.width+lo)*4;
      for(let x=lo;x<hi;x++,index+=4,u+=dux,v+=dvx,light+=dlx){
        const su=Math.min(sw-1,Math.max(0,u)),sv=Math.min(sh-1,Math.max(0,v));
        const iu=su|0,iv=sv|0,fu=su-iu,fv=sv-iv;
        const p0=(iv*sw+iu)*4,p1=p0+(iu<sw-1?4:0);
        const p2=p0+(iv<sh-1?sw*4:0),p3=p2+(p1-p0);
        const w0=(1-fu)*(1-fv),w1=fu*(1-fv),w2=(1-fu)*fv,w3=fu*fv;
        let wA=w0,wB=w1,wC=w2,wD=w3;
        if((pixels[p0+3]&pixels[p1+3]&pixels[p2+3]&pixels[p3+3])===255){
          out[index+3]=255;
        } else {
          wA*=pixels[p0+3];wB*=pixels[p1+3];wC*=pixels[p2+3];wD*=pixels[p3+3];
          const alpha=wA+wB+wC+wD;if(alpha<.5)continue;
          out[index+3]=alpha;wA/=alpha;wB/=alpha;wC/=alpha;wD/=alpha;
        }
        for(let k=0;k<3;k++)out[index+k]=light*(wA*pixels[p0+k]+wB*pixels[p1+k]+wC*pixels[p2+k]+wD*pixels[p3+k]);
      }
    }
  }

  // File:// images can be drawn even when pixel reads are disabled by the browser.
  function nativeTriangle(r,a,b,c){
    const d=r.target,su=b.sx-a.sx,sv=b.sy-a.sy,tu=c.sx-a.sx,tv=c.sy-a.sy,det=su*tv-sv*tu;
    const m00=((b.x-a.x)*tv-(c.x-a.x)*sv)/det,m01=((c.x-a.x)*su-(b.x-a.x)*tu)/det;
    const m10=((b.y-a.y)*tv-(c.y-a.y)*sv)/det,m11=((c.y-a.y)*su-(b.y-a.y)*tu)/det;
    const mx=(a.x+b.x+c.x)/3,my=(a.y+b.y+c.y)/3;
    d.save();d.beginPath();
    for(const [i,n] of [a,b,c].entries()){
      const dx=n.x-mx,dy=n.y-my,extend=.65/Math.max(1,Math.hypot(dx,dy));
      if(i)d.lineTo(n.x+dx*extend,n.y+dy*extend);else d.moveTo(n.x+dx*extend,n.y+dy*extend);
    }
    d.closePath();d.clip();
    d.transform(m00,m10,m01,m11,a.x-(a.sx+.5)*m00-(a.sy+.5)*m01,a.y-(a.sx+.5)*m10-(a.sy+.5)*m11);
    d.drawImage(r.source,0,0);
    const l=(a.light+b.light+c.light)/3;
    d.globalCompositeOperation='source-atop';
    d.fillStyle=l<1?'rgba(24,14,9,'+(1-l)+')':'rgba(255,237,207,'+Math.min(.42,(l-1)*1.65)+')';
    d.fillRect(0,0,r.sw,r.sh);d.restore();
  }

  function makeProjection(r,progress) {
    const c=r.maskCtx,w=r.mask.width,h=r.mask.height;
    const mx=w/r.surface.width,my=h/r.surface.height;
    c.clearRect(0,0,w,h);
    c.save();
    c.filter='blur('+Math.max(.45,Math.min(3,r.lift*.22)*r.scale*mx)+'px)';
    c.drawImage(r.surface,0,0,w,h);c.filter='none';
    c.globalCompositeOperation='source-in';c.fillStyle='#503b2f';c.fillRect(0,0,w,h);
    const baseX=(r.margin+r.fx)*mx,baseY=(r.margin+r.fy)*my,denom=1+diagonalY*diagonalY;
    const low=r.bounds.near/denom,high=Math.max(low+.01,r.bounds.far/denom);
    const gradient=c.createLinearGradient(baseX+low*r.scale*mx,baseY+low*diagonalY*r.scale*my,
      baseX+high*r.scale*mx,baseY+high*diagonalY*r.scale*my);
    for(let i=0;i<=20;i++){
      const q=i/20;
      gradient.addColorStop(q,'rgba(0,0,0,'+pulse(progress-firstPeak-travel*q)+')');
    }
    c.globalCompositeOperation='destination-in';c.fillStyle=gradient;c.fillRect(0,0,w,h);c.restore();
  }

  function bendBackground(ctx,r,matrix,x,y,w,h) {
    const c=r.airCtx,inv=matrix.inverse(),s=r.scale;
    const bend=Math.min(1.25,r.lift*.13);
    c.clearRect(0,0,r.air.width,r.air.height);
    // Read the already-painted background through a displaced ray. Inverse CTM
    // handles translated, rotated, mirrored and nonuniformly scaled canvases.
    // A feathered mask limits the displaced sample to air touching the crest.
    c.save();
    c.setTransform(s*inv.a,s*inv.b,s*inv.c,s*inv.d,s*(inv.e-x+.88*bend),s*(inv.f-y+.47*bend));
    c.drawImage(ctx.canvas,0,0);c.restore();
    c.save();c.globalCompositeOperation='destination-in';c.drawImage(r.mask,0,0,r.air.width,r.air.height);c.restore();
    ctx.save();ctx.globalCompositeOperation='source-atop';ctx.globalAlpha*=.58;
    ctx.drawImage(r.air,x,y,w,h);ctx.restore();
  }

  /** Draw a still image, bitmap or source canvas on a CanvasRenderingContext2D.
   * box = {x,y,width,height} in the caller's local coordinates (top left).
   * Pass normalized progress 0..1. At either endpoint this returns false;
   * the caller draws its original still. Refraction defaults to true.
   * After repainting a source canvas in place, call ClothWave.invalidate(image).
   */
  function draw(ctx,image,box,progress,options) {
    if(!ctx || !image || !box || !(progress>0&&progress<1) || !(box.width>0&&box.height>0) ||
      ![box.x,box.y,box.width,box.height].every(Number.isFinite))return false;
    if(image.complete===false || image.naturalWidth===0 || image.width===0 || image.height===0)return false;
    const matrix=ctx.getTransform();
    if(!Number.isFinite(matrix.a*matrix.d-matrix.b*matrix.c) || Math.abs(matrix.a*matrix.d-matrix.b*matrix.c)<1e-10)return false;
    if(progress<=firstPeak-.245 || progress>=firstPeak+travel+.221+.024) {
      ctx.drawImage(image,box.x,box.y,box.width,box.height);return true;
    }
    const r=prepare(ctx,image,box,matrix);if(!r.bounds)return true;
    const refract=options?.refraction!==false;
    pose(r,progress,refract);
    if(r.pixels)r.frame.data.fill(0);else r.target.clearRect(0,0,r.surface.width,r.surface.height);
    const triangle=r.pixels?raster:nativeTriangle,stride=r.cols+1,vs=r.vertices;
    for(let j=0;j<r.rows;j++)for(let i=0;i<r.cols;i++){
      const k=j*stride+i,a=vs[k],b=vs[k+1],c=vs[k+stride],e=vs[k+stride+1];
      triangle(r,a,b,c);triangle(r,b,e,c);
    }
    if(r.pixels)r.target.putImageData(r.frame,0,0);
    const x=box.x-(r.margin+r.fx)/r.scale,y=box.y-(r.margin+r.fy)/r.scale;
    const w=r.surface.width/r.scale,h=r.surface.height/r.scale;
    makeProjection(r,progress);
    if(refract)bendBackground(ctx,r,matrix,x,y,w,h);
    ctx.save();ctx.globalAlpha*=.135;
    ctx.drawImage(r.mask,x+r.lift*.48,y+r.lift*.87,w,h);ctx.restore();
    ctx.drawImage(r.surface,x,y,w,h);
    return true;
  }

  // Call invalidate after repainting an existing source canvas in place.
  window.ClothWave={draw,invalidate:image=>cache.delete(image)};
})();
