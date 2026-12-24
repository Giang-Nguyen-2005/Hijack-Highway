// node sky_run.cjs <out> <query> [--count] [--slow N] [--shots] [--prof] [--shaders]   hidden Chrome; serves the folder Web (or ROOT); see Skyfang.md
const http=require('node:http'),fs=require('node:fs'),path=require('node:path'),cp=require('node:child_process');
const root=path.resolve(process.env.ROOT||'Web'),out=process.argv[2],query=process.argv[3]||'',has=x=>process.argv.includes(x);
const count=has('--count'),shots=has('--shots'),prof_=has('--prof'),slow=has('--slow')?+process.argv[process.argv.indexOf('--slow')+1]:1,limit=+(process.env.LIMIT||240)*1000;
const injection=`<script>(()=>{
const send=m=>fetch('/result',{method:'POST',body:m}).catch(()=>{});
const count=${count};let ph='start',B={},cur=0;
const b=()=>B[ph]||(B[ph]={busy:[],calls:0,tris:0,up:0,frames:0,gpu:[]});
let gl=null,ext=null,over=false;const px=new Uint8Array(4);
function wrap(cb){return function(...a){const o=b(),t=performance.now();cur=0;
  const r=cb.apply(this,a);const d=performance.now()-t;
  if(count&&drew&&gl){const f=gl.getParameter(gl.READ_FRAMEBUFFER_BINDING),u=performance.now();gl.bindFramebuffer(gl.READ_FRAMEBUFFER,null);gl.readPixels(0,0,1,1,gl.RGBA,gl.UNSIGNED_BYTE,px);gl.bindFramebuffer(gl.READ_FRAMEBUFFER,f);o.gpu.push(performance.now()-u);}
  if(drew){o.busy.push(d);o.frames++;}drew=false;return r;}}
let drew=false;const P=WebGL2RenderingContext.prototype;
const raf=window.requestAnimationFrame.bind(window),sto=window.setTimeout.bind(window);
window.requestAnimationFrame=cb=>raf(wrap(cb));window.setTimeout=(cb,ms,...a)=>typeof cb==='function'?sto(wrap(cb),ms,...a):sto(cb,ms,...a);
if(${has('--shaders')}){const src=new WeakMap(),parts=new WeakMap();
 {const f=P.shaderSource;P.shaderSource=function(s,x){src.set(s,x);return f.apply(this,arguments)}}
 {const f=P.attachShader;P.attachShader=function(p,s){parts.set(p,(parts.get(p)||[]).concat(s));return f.apply(this,arguments)}}
 {const f=P.getProgramParameter;P.getProgramParameter=function(p,k){const u=performance.now(),r=f.apply(this,arguments),d=performance.now()-u;
  if(k===this.LINK_STATUS&&ph!=='start'){const x=(parts.get(p)||[]).map(s=>src.get(s)||'').join(' ');
   send('LINK '+ph+' '+d.toFixed(1)+' ms len='+x.length+' '+[...new Set(x.match(/_[A-Z][A-Za-z0-9_]+|sampler2D \\w+|_[A-Z]\\w+/g)||[])].filter(n=>!n.startsWith('_Unused')&&!n.startsWith('unity_')).slice(0,30).join(','))}return r}}}
{const f=P.clear;P.clear=function(...a){drew=true;return f.apply(this,a)}}
if(count){
 const c=(k,i,inst)=>{const f=P[k];P[k]=function(...a){const o=b();o.calls++;o.tris+=a[i]/3*(inst?a[inst]:1);return f.apply(this,a)}};
 c('drawArrays',2);c('drawElements',1);c('drawArraysInstanced',2,3);c('drawElementsInstanced',1,4);c('drawRangeElements',3);
 for(const k of ['bufferData','bufferSubData']){const f=P[k];P[k]=function(...a){const d=a.find(x=>x&&x.byteLength!==undefined);b().up+=a.length>=5&&a[4]?a[4]*(d&&d.BYTES_PER_ELEMENT||1):d?d.byteLength:0;return f.apply(this,a)}}
}
const gc=HTMLCanvasElement.prototype.getContext;HTMLCanvasElement.prototype.getContext=function(t,...a){const g=gc.call(this,t,...a);if(t==='webgl2'&&g&&!gl){gl=g;ext=g.getExtension('EXT_disjoint_timer_query_webgl2');const e=g.getExtension('WEBGL_debug_renderer_info');send('Renderer '+(e?g.getParameter(e.UNMASKED_RENDERER_WEBGL):'?')+' timer='+!!ext+' isolated='+crossOriginIsolated);}return g};
const pc=(a,p)=>a.length?a[Math.max(0,Math.ceil(a.length*p)-1)]:-1;
function report(){for(const k in B){const o=B[k];if(!o.frames)continue;o.busy.sort((x,y)=>x-y);o.gpu.sort((x,y)=>x-y);const m=a=>a.reduce((x,y)=>x+y,0)/Math.max(1,a.length);
 send('JS '+k+' frames='+o.frames+' busyAvg='+m(o.busy).toFixed(2)+' p50='+pc(o.busy,.5).toFixed(2)+' p95='+pc(o.busy,.95).toFixed(2)+' max='+pc(o.busy,1).toFixed(2)+(count?' calls='+Math.round(o.calls/o.frames)+' tris='+Math.round(o.tris/o.frames)+' uploadKB='+(o.up/o.frames/1024).toFixed(1)+' gpuAvg='+m(o.gpu).toFixed(3)+' gpuP95='+pc(o.gpu,.95).toFixed(3)+' gpuN='+o.gpu.length:''));}
 if(performance.memory)send('JS heap '+Math.round(performance.memory.usedJSHeapSize/1048576)+' MB');}
for(const k of ['log','warn','error']){const orig=console[k];console[k]=function(...a){const s=a.join(' ');
 if(s.includes('[PH] ')){ph=s.split('[PH] ')[1].split(/\\s/)[0];${shots||prof_?"send('PH '+ph);":''}}
 else if(s.includes('[HH36]')){if(over){}else if(s.includes('DONE')){over=true;report();sto(()=>send(s),1500);}else send(s.split('\\n')[0]);}
 else if(/Exception|failed|error|shader|supported/i.test(s))send(s.slice(0,400));return orig.apply(this,a)}}
window.addEventListener('error',e=>send(e.message||'browser error'));window.addEventListener('unhandledrejection',e=>send(String(e.reason)));
})();</script>`;
const types={'.js':'application/javascript','.wasm':'application/wasm','.html':'text/html; charset=utf-8','.json':'application/json'};
fs.writeFileSync(out+'.log','');const t0=Date.now();const log=x=>{fs.appendFileSync(out+'.log',((Date.now()-t0)/1000).toFixed(1)+' '+x+'\n')};
let child,done=false,timer,ws,id=0,wait={},prof;
const cdp=(method,params={},sessionId)=>new Promise(r=>{const i=++id;wait[i]=r;ws.send(JSON.stringify({id:i,method,params,sessionId}))});
let sess,seen={},shot=0;
async function snap(name){if(!sess)return;const r=await cdp('Page.captureScreenshot',{format:'jpeg',quality:85},sess);if(r.result)fs.writeFileSync(`${out}_${String(shot++).padStart(2,'0')}_${name}.jpg`,Buffer.from(r.result.data,'base64'))}
let profs=[],cur='',chain=Promise.resolve();
function cut(k){chain=chain.then(async()=>{if(!sess)return;if(cur){const r=await cdp('Profiler.stop',{},sess);if(r.result)profs.push([cur,r.result.profile])}else{await cdp('Profiler.enable',{},sess);await cdp('Profiler.setSamplingInterval',{interval:500},sess)}cur=k;await cdp('Profiler.start',{},sess)})}
function finish(ok){if(prof_&&!finish.f){finish.f=1;cut('end');chain.then(()=>{fs.writeFileSync(out+'.prof.json',JSON.stringify(profs));finish(ok)});return}if(done)return;done=true;clearTimeout(timer);if(child)child.kill();server.close();setTimeout(()=>{try{fs.rmSync(prof,{recursive:true,force:true,maxRetries:5,retryDelay:300})}catch{}console.log(out,ok?'done':'TIMEOUT');process.exit(ok?0:1)},900)}
const server=http.createServer((req,res)=>{
 if(req.method==='POST'){let d='';req.on('data',x=>{if(d.length<8192)d+=x});req.on('end',()=>{res.end('ok');log(d);
   if(prof_&&d.startsWith('PH ')){cut(d.slice(3))}else if(d.startsWith('PH ')){const k=d.slice(3);seen[k]=(seen[k]||0)+1;if(seen[k]<=2){const times={shop:[1500,3500,6000,11000],drive:[3000],lobby:[2000],swoop:[400,1800],leap:[500,1100,1700],ride:[500,900,1000,1100,1200,1900,2000,2100,2200,3000],hit:[60],vault:[50,250],after:[60,250]}[k]||[80];for(const ms of times)setTimeout(()=>snap(k+'_'+ms),ms)}}
   if(d.includes('DONE'))setTimeout(()=>finish(true),500)});return}
 const url=new URL(req.url,'http://localhost').pathname,file=path.resolve(root,'.'+(url==='/'?'/index.html':url));
 if(!file.startsWith(root+path.sep)||!fs.existsSync(file)||!fs.statSync(file).isFile()){res.writeHead(404);res.end();return}
 res.setHeader('Content-Type',types[path.extname(file)]||'application/octet-stream');res.setHeader('Cross-Origin-Opener-Policy','same-origin');res.setHeader('Cross-Origin-Embedder-Policy','require-corp');
 if(file.endsWith('index.html'))res.end(fs.readFileSync(file,'utf8').replace('<head>','<head>'+injection));else fs.createReadStream(file).pipe(res);
});
server.listen(0,'127.0.0.1',()=>{const url='http://127.0.0.1:'+server.address().port+'/?'+query;prof=fs.mkdtempSync(path.resolve('chrome-'));
 child=cp.spawn('C:/Program Files/Google/Chrome/Application/chrome.exe',['--headless=new','--no-first-run','--no-default-browser-check','--disable-background-networking','--disable-extensions','--mute-audio','--disable-renderer-backgrounding','--disable-backgrounding-occluded-windows','--disable-background-timer-throttling','--disable-features=UseEcoQoSForBackgroundProcess,CalculateNativeWinOcclusion','--window-size=720,1450','--force-device-scale-factor=1','--remote-debugging-port=0','--user-data-dir='+prof,'about:blank'],{windowsHide:true,stdio:['ignore','ignore','pipe']});
 child.stderr.on('data',async d=>{const m=/ws:\/\/\S+/.exec(String(d));if(!m||ws)return;ws=new WebSocket(m[0]);ws.onmessage=e=>{const r=JSON.parse(e.data);if(wait[r.id]){wait[r.id](r);delete wait[r.id]}};
  ws.onopen=async()=>{const t=(await cdp('Target.getTargets')).result.targetInfos.find(x=>x.type==='page');sess=(await cdp('Target.attachToTarget',{targetId:t.targetId,flatten:true})).result.sessionId;
   await cdp('Emulation.setDeviceMetricsOverride',{width:720,height:1280,deviceScaleFactor:+(process.env.DSF||1),mobile:false},sess);
   if(slow>1)await cdp('Emulation.setCPUThrottlingRate',{rate:slow},sess);await cdp('Page.navigate',{url},sess);log('open slow='+slow)}});
 timer=setTimeout(()=>finish(false),limit)});
