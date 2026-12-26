// Takes the numbers a test build sends over the home Wi-Fi. node phone_receiver.cjs <port> <log> [stop after this many quiet minutes]
// Only two things are answered: the page with the start button, and lines of numbers sent to /m.
const http=require('http'),fs=require('fs'),os=require('os');const port=+process.argv[2]||8017,log=process.argv[3]||'perf.log',quiet=(+process.argv[4]||6)*60000;
const mine=Object.entries(os.networkInterfaces()).flatMap(([n,a])=>a.filter(x=>x.family==='IPv4'&&!x.internal).map(x=>x.address+' '+n));
let last=0,lines=0,now='';
const page=h=>`<!doctype html><meta charset=utf-8><meta name=viewport content="width=device-width,initial-scale=1"><title>Đo hiệu năng</title><style>body{font:18px/1.5 -apple-system,system-ui,sans-serif;margin:0;padding:28px 22px;background:#141833;color:#fff}a{display:block;margin:26px 0;padding:22px;border-radius:14px;background:#ffc526;color:#141833;font-weight:800;font-size:24px;text-align:center;text-decoration:none}li{margin:8px 0}b{color:#ffc526}</style>
<h2>Đo HIJACK HIGHWAY</h2><a href="hijackhighway://measure?to=${h}">BẮT ĐẦU ĐO</a><ol><li>Rút sạc, tắt Chế độ nguồn điện thấp.</li><li>Bấm nút trên, chọn <b>Mở</b>. Nếu máy hỏi quyền <b>Mạng cục bộ</b> thì chọn <b>Cho phép</b>.</li><li>Góc dưới bên trái hiện ô REC màu xanh là số đang về laptop.</li><li>Chơi khoảng 10 phút như bình thường.</li></ol><p id=n>${lines?`Đã nhận ${lines} dòng. ${now}`:'Chưa nhận được số nào.'}</p><script>setInterval(async()=>{try{document.getElementById('n').textContent=await(await fetch('/n')).text()}catch{}},3000)</script>`;
http.createServer((q,r)=>{const c={'Access-Control-Allow-Origin':'*','Access-Control-Allow-Headers':'content-type'};
 if(q.method==='OPTIONS')return r.writeHead(204,c).end();
 if(q.method==='POST'&&q.url==='/m'){let b='';q.on('data',x=>{b+=x;if(b.length>400000)q.destroy()});q.on('end',()=>{const ok=b.split('\n').filter(l=>{try{return typeof JSON.parse(l).k==='string'}catch{return false}});
  if(ok.length){const t=new Date().toLocaleTimeString('en-GB');fs.appendFileSync(log,ok.map(l=>t+' '+l).join('\n')+'\n');if(!lines)console.log('first numbers',t);lines+=ok.length;last=Date.now();const f=ok.map(l=>JSON.parse(l)).reverse().find(x=>x.k==='fps');if(f)now=`FPS ${f.fps}, ${f.in}`}
  r.writeHead(204,c).end()});return}
 if(q.url==='/n')return r.writeHead(200,{'Content-Type':'text/plain; charset=utf-8'}).end(lines?`Đã nhận ${lines} dòng. ${now}`:'Chưa nhận được số nào.');
 if(q.method==='GET'&&q.url==='/')return r.writeHead(200,{'Content-Type':'text/html; charset=utf-8','Cache-Control':'no-store'}).end(page(String(q.headers.host||'').replace(/[^\w.:-]/g,'')));
 r.writeHead(404).end()}).listen(port,'0.0.0.0',()=>console.log('ready',port,mine.join(' | ')));
setInterval(()=>{if(last&&Date.now()-last>quiet){console.log('quiet, lines',lines);process.exit(0)}},5000);
