'use strict';
const http=require('node:http'),fs=require('node:fs'),path=require('node:path'),crypto=require('node:crypto');
const L=require('./world.js');
const port=Number(process.env.PORT||8787),host=process.env.HOST||'127.0.0.1';
const file=path.resolve(process.env.STATE_FILE||path.join(__dirname,'data','world.json'));
fs.mkdirSync(path.dirname(file),{recursive:true});
let store=fs.existsSync(file)?JSON.parse(fs.readFileSync(file,'utf8')):{world:L.make(),tokens:{}};
let w=L.restore(store.world),tokens=store.tokens,lastSave=0;
w.shared=true;
// Independent of arrival order. Persist this one-off draw with the world.
w.kitDraw??=crypto.randomInt(0x100000000)/0x100000000;
function save(){const tmp=file+'.tmp';const fd=fs.openSync(tmp,'w',0o600);try{fs.writeFileSync(fd,JSON.stringify({world:w,tokens}));fs.fsyncSync(fd);}finally{fs.closeSync(fd);}fs.renameSync(tmp,file);try{const d=fs.openSync(path.dirname(file),'r');try{fs.fsyncSync(d);}finally{fs.closeSync(d);}}catch(e){if(process.platform!=='win32')throw e;}w.dirty=false;lastSave=w.t;}
function safeSave(){try{save();}catch(e){console.error('Persistence failed; stop rather than acknowledge unsaved mutation:',e.message);process.exit(1);}}
safeSave();
const json=(res,status,obj)=>{res.writeHead(status,{'Content-Type':'application/json; charset=utf-8','Cache-Control':'no-store','X-Content-Type-Options':'nosniff'});res.end(JSON.stringify(obj));};
const staticFiles={'/':'index.html','/index.html':'index.html','/combat.js':'combat.js','/world.js':'world.js','/view.js':'view.js','/client.js':'client.js','/playtest.js':'playtest.js','/style.css':'style.css'};
function body(req){return new Promise((resolve,reject)=>{let bytes=0,chunks=[];req.on('data',c=>{bytes+=c.length;if(bytes>4096){reject(Error('large'));req.destroy();}else chunks.push(c);});req.on('end',()=>{try{const b=JSON.parse(Buffer.concat(chunks).toString('utf8'));if(!b||typeof b!=='object'||Array.isArray(b))throw Error('object');resolve(b);}catch(e){reject(e);}});req.on('error',reject);});}
const rates=new Map();function limited(id){let now=Date.now(),r=rates.get(id);if(!r||now-r.t>=1000){rates.set(id,{t:now,n:1});return false;}return ++r.n>40;}
const app=http.createServer(async(req,res)=>{try{const u=new URL(req.url,'http://localhost'),p=u.pathname;
  if(req.method==='GET'&&staticFiles[p]){const n=staticFiles[p],f=path.join(__dirname,n);res.writeHead(200,{'Content-Type':n.endsWith('.js')?'text/javascript; charset=utf-8':n.endsWith('.css')?'text/css; charset=utf-8':'text/html; charset=utf-8','Cache-Control':'no-store','X-Content-Type-Options':'nosniff'});return fs.createReadStream(f).pipe(res);}
  if(req.method==='GET'&&p==='/api/health')return json(res,200,{ok:true,mode:'server',revision:w.rev,online:Object.values(w.players).filter(x=>x.online).length});
  if(req.method==='POST'&&p==='/api/join'){const b=await body(req);let token=typeof b.token==='string'?b.token:'',id=Object.hasOwn(tokens,token)?tokens[token]:null;if(token&&!id)return json(res,401,{error:'Token tidak dikenal; gunakan karakter baru.'});if(!id){if(Object.keys(w.players).length>=64)return json(res,503,{error:'Batas 64 akun uji, bukan kapasitas pemain serentak.'});id=String(w.next++);token=crypto.randomBytes(24).toString('hex');tokens[token]=id;L.newPlayer(w,typeof b.name==='string'?b.name:'Penjelajah',id);}else L.connect(w,id);safeSave();return json(res,200,{token,state:L.snapshot(w,id)});}
  if(p==='/api/cmd'&&req.method==='POST'){const token=(req.headers.authorization||'').replace(/^Bearer /,'');const id=Object.hasOwn(tokens,token)?tokens[token]:null;if(!id)return json(res,401,{error:'Token diperlukan'});if(limited(id))return json(res,429,{error:'Terlalu banyak permintaan'});const b=await body(req);const me=w.players[id],r=L.command(w,me,b);if(w.dirty)safeSave();return json(res,r.ok?200:409,{...r,state:L.snapshot(w,id)});}
  if(p==='/api/state'&&req.method==='GET'){const token=(req.headers.authorization||'').replace(/^Bearer /,'');const id=Object.hasOwn(tokens,token)?tokens[token]:null;if(!id)return json(res,401,{error:'Token diperlukan'});return json(res,200,L.snapshot(w,id));}
  return json(res,404,{error:'Not found'});
}catch(e){if(!res.headersSent&&!res.destroyed)json(res,400,{error:'Permintaan tidak valid'});}});
let last=process.hrtime.bigint(),acc=0;const timer=setInterval(()=>{let now=process.hrtime.bigint();acc+=Math.min(.15,Number(now-last)/1e9);last=now;while(acc>=L.DT){L.tick(w,L.DT);acc-=L.DT;}if(w.dirty||w.t-lastSave>=1)safeSave();},10);
function stop(){clearInterval(timer);safeSave();app.close(()=>process.exit(0));setTimeout(()=>process.exit(0),500).unref();}
process.on('SIGINT',stop);process.on('SIGTERM',stop);
app.listen(port,host,()=>console.log('RAVELDIS_SERVER '+JSON.stringify(app.address())+' state='+file));
