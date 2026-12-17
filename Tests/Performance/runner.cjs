const http = require('node:http'), fs = require('node:fs'), path = require('node:path'), cp = require('node:child_process');
const root=path.resolve(process.argv[2]||'Web36');
const out=process.argv[3]||'browser';
const measureDraws=process.argv.includes('--draws');
const injection = `<script>
(()=>{
const send=msg=>fetch('/result',{method:'POST',body:msg}).catch(()=>{});
const draws=${measureDraws};
let calls=0,frames=0,sum=0;
if(draws){
 for(const key of ['drawArrays','drawElements','drawArraysInstanced','drawElementsInstanced','drawRangeElements']){
  const fn=WebGL2RenderingContext.prototype[key];if(!fn)continue;
  WebGL2RenderingContext.prototype[key]=function(...a){calls++;return fn.apply(this,a)};
 }
 function sample(){if(calls){frames++;sum+=calls;}calls=0;requestAnimationFrame(sample);}
 requestAnimationFrame(sample);
}
for(const k of ['log','warn','error']){
 const orig=console[k];console[k]=function(...a){
 const str=a.join(' ');
 if(str.includes('[HH36]')){
 send(str+(draws?' GLdraws='+Math.round(sum/Math.max(frames,1))+' sampledFrames='+frames:''));
 frames=sum=0;
 }else if(/Exception|failed|error|shader|supported/i.test(str))send(str.slice(0,500));
 return orig.apply(this,a);
 }}
window.addEventListener('error',e=>send(e.message||'browser error'));
window.addEventListener('unhandledrejection',e=>send(String(e.reason)));
window.addEventListener('load',()=>setTimeout(()=>{
 const gl=document.querySelector('canvas').getContext('webgl2');
 if(gl){const ext=gl.getExtension('WEBGL_debug_renderer_info');send('Renderer '+(ext?gl.getParameter(ext.UNMASKED_RENDERER_WEBGL):gl.getParameter(gl.RENDERER))+' '+navigator.userAgent);}
},6000));
})();
</script>`;
const types={'.js':'application/javascript','.wasm':'application/wasm','.html':'text/html; charset=utf-8','.json':'application/json'};
const log=(x)=>{console.log(x);fs.appendFileSync(out+'.log',x+'\n')};
let child,done=false, timer;
function finish(ok){
 if(done)return; done=true; clearTimeout(timer);
 if(child)child.kill();
 server.close();setTimeout(()=>process.exit(ok?0:1),400);
}
const server=http.createServer((req,res)=>{
 if(req.method==='POST'&&req.url==='/result'){
 let data='';req.on('data',x=>{if(data.length<4096)data+=x});req.on('end',()=>{
 log(data);res.end('ok');if(data.includes('[HH36] DONE'))setTimeout(()=>finish(true),800);});return;}
 const url=new URL(req.url,'http://localhost').pathname;
 const file=path.resolve(root,'.'+(url==='/'?'/index.html':url));
 if(!file.startsWith(root+path.sep)||!fs.existsSync(file)||!fs.statSync(file).isFile()){res.writeHead(404);res.end();return;}
 res.setHeader('Content-Type',types[path.extname(file)]||'application/octet-stream');
 if(file.endsWith('index.html'))res.end(fs.readFileSync(file,'utf8').replace('<head>','<head>'+injection));
 else fs.createReadStream(file).pipe(res);
});
server.listen(0,'127.0.0.1',()=>{
 const url='http://127.0.0.1:'+server.address().port+'/';
 const args=['--headless=new','--no-first-run','--no-default-browser-check','--disable-background-networking','--disable-extensions','--window-size=720,1450','--force-device-scale-factor=1','--user-data-dir='+fs.mkdtempSync(path.resolve('hh36-chrome-')),url];
 child=cp.spawn(process.env.CHROME_PATH||'C:/Program Files/Google/Chrome/Application/chrome.exe',args,{windowsHide:true,stdio:['ignore','ignore','pipe']});
 child.stderr.on('data',d=>{if(/webgl|gpu process|context lost/i.test(String(d)))log(String(d).slice(0,250))});
 timer=setTimeout(()=>finish(false),120000);
});


