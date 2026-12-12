import {sha,verify} from './crypto.mjs';
import {adminHtml,adminJs} from './admin.mjs';
import {adminIdentity,requireSameOrigin,localDevelopment} from './auth.mjs';
import {activation,licensingAdmin,publicKeys} from './licensing.mjs';
const now=()=>new Date().toISOString(),uuid=()=>crypto.randomUUID();
const json=(body,status=200)=>new Response(JSON.stringify(body),{status,headers:{'content-type':'application/json','cache-control':'no-store','x-content-type-options':'nosniff'}});
function text(v,max=200){if(typeof v!=='string'||v.length>max||/[\x00-\x08\x0b\x0c\x0e-\x1f]/.test(v))throw Error('INPUT');return v.trim();}
async function body(r){
 if(Number(r.headers.get('content-length'))>65536||!r.body)throw Error('INPUT');
 const reader=r.body.getReader(),chunks=[];let size=0;
 try{while(true){const {done,value}=await reader.read();if(done)break;size+=value.byteLength;if(size>65536){await reader.cancel();throw Error('INPUT');}chunks.push(value);}}
 finally{reader.releaseLock();}
 const bytes=new Uint8Array(size);let offset=0;for(const chunk of chunks){bytes.set(chunk,offset);offset+=chunk.length;}
 return JSON.parse(new TextDecoder('utf-8',{fatal:true}).decode(bytes));
}
async function audit(db,actor,action,target){await db.prepare('INSERT INTO audit VALUES(?,?,?,?,?)').bind(uuid(),actor,action,target,now()).run();}
async function authorizeCertificate(env,envelope){
 const c=await verify(envelope,publicKeys(env));
 if(![1,2].includes(c.schema)||c.product!=='supermarketpos'||c.kind==='trial'&&Date.parse(c.expiresAt)<=Date.now())throw Error('AUTH');
 const record=await env.DB.prepare("SELECT a.id,l.* FROM activations a JOIN licenses l ON l.id=a.license_id WHERE a.id=? AND a.device=? AND a.license_id=? AND a.status='active' AND l.status='active' AND l.revoked_at IS NULL").bind(c.activationId,c.device,c.licenseId).first();
 if(!record)throw Error('AUTH');return {c,record};
}
async function rate(request,env){
 const minute=Math.floor(Date.now()/60000),id=await sha((request.headers.get('cf-connecting-ip')||'local')+':'+minute);
 const row=await env.DB.prepare('INSERT INTO rate_limits VALUES(?,1,?) ON CONFLICT(id) DO UPDATE SET count=count+1 RETURNING count').bind(id,minute+2).first();
 if(crypto.getRandomValues(new Uint8Array(1))[0]<3)await env.DB.prepare('DELETE FROM rate_limits WHERE expires<?').bind(minute).run();
 return row.count<=30;
}
function eligible(r,claims,channel,current){
 const ver=s=>/^\d+\.\d+\.\d+$/.test(s)?s.split('.').map(Number):null;
 const a=ver(r.version),b=ver(current),min=ver(r.minimumVersion); if(!a||!b||!min)return false;
 const cmp=(x,y)=>x[0]-y[0]||x[1]-y[1]||x[2]-y[2];
 return r.schema===1&&r.product==='supermarketpos'&&r.channel===channel&&r.edition===claims.edition&&a[0]<=claims.major&&cmp(a,b)>0&&cmp(b,min)>=0&&new Date(r.publishedAt)<=new Date(claims.updatesUntil);
}
export default {async fetch(request,env){
 try{
  const url=new URL(request.url),p=url.pathname,method=request.method;
  if(env.ENVIRONMENT==='development'&&!localDevelopment(request,env))env={...env,ENVIRONMENT:'production'};
  if(url.protocol!=='https:'&&env.ENVIRONMENT!=='development')return json({error:'HTTPS required'},400);
  if(p==='/health'||p==='/v1/health')return json({ok:true,environment:env.ENVIRONMENT,service:'high4tech-pos-licensing',schema:2});
  if(!await rate(request,env))return json({error:'Try again later'},429);
  if(p==='/admin'||p.startsWith('/admin/')){
   const actor=await adminIdentity(request,env);requireSameOrigin(request,env);
   if(p==='/admin'||p==='/admin/app.js')return new Response(p==='/admin'?adminHtml:adminJs,{headers:{'content-type':p==='/admin'?'text/html;charset=utf-8':'text/javascript','cache-control':'no-store','content-security-policy':"default-src 'none'; script-src 'self'; style-src 'unsafe-inline'; connect-src 'self'; frame-ancestors 'none'; base-uri 'none'; form-action 'self'",'x-content-type-options':'nosniff','referrer-policy':'no-referrer'}});
   const managed=await licensingAdmin(request,env,actor,body);if(managed)return managed;
   const b=await body(request);
   if(p==='/admin/releases'&&method==='POST'){
    const r=await verify(b.envelope,publicKeys(env));
    if(r.schema!==1||r.product!=='supermarketpos'||!['stable','testing','development'].includes(r.channel)||r.fileName!==b.objectKey||!/^[-A-Za-z0-9_.]+-full\.nupkg$/.test(r.fileName)||!Number.isSafeInteger(r.size)||r.size<=0||r.size>2000000000||!/^[a-fA-F0-9]{64}$/.test(r.sha256)||!/^(?:[a-fA-F0-9]{40}|[a-fA-F0-9]{64})$/.test(r.publisherThumbprint)||!/^\d+\.\d+\.\d+$/.test(r.version)||!/^\d+\.\d+\.\d+$/.test(r.minimumVersion)||!Number.isFinite(Date.parse(r.publishedAt))||!['security','bugfix','minor','major'].includes(r.kind)||typeof(r.notes||'')!=='string'||(r.notes||'').length>8000)throw Error('INPUT');
    const id=uuid();await env.DB.prepare('INSERT INTO releases VALUES(?,?,?,?,?,?,?)').bind(id,r.version,r.edition,r.channel,JSON.stringify(b.envelope),r.fileName,now()).run();await audit(env.DB,actor.email,'release.published',id);return json({id},201);
   }
   if(p==='/admin/reports'&&method==='POST'){
    if(!['Open','Investigating','Resolved'].includes(b.status))throw Error('INPUT');
    await env.DB.prepare('UPDATE reports SET status=?,fixed_release=? WHERE id=?').bind(b.status,b.fixedRelease||null,text(b.id)).run();await audit(env.DB,actor.email,'report.updated',b.id);return json({ok:true});
   }
   return json({error:'Not found'},404);
  }
  if(p==='/v1/activate'&&method==='POST'){const b=await body(request);return json(await activation(env,b.key,b.device,b.label,b));}
  if(method!=='POST')return json({error:'Not found'},404);
  const b=await body(request),{c,record}=await authorizeCertificate(env,b.certificate);
  if(p==='/v1/status'){await env.DB.prepare("UPDATE activations SET last_seen=?,last_mode='online' WHERE id=?").bind(now(),c.activationId).run();return json({valid:true,updatesUntil:record.updates_until,perpetual:record.kind==='perpetual'});}
  if(p==='/v1/transfer-request'){
   await env.DB.prepare('INSERT OR IGNORE INTO transfers(id,activation_id,created) VALUES(?,?,?)').bind(uuid(),c.activationId,now()).run();return json({status:'pending'});
  }
  if(p==='/v1/updates'){
   if(!['stable','testing','development'].includes(b.channel))throw Error('INPUT');
   const rows=(await env.DB.prepare('SELECT * FROM releases WHERE edition=? AND channel=?').bind(c.edition,b.channel).all()).results;
   const results=[];for(const row of rows){const r=await verify(JSON.parse(row.envelope),publicKeys(env));if(eligible(r,c,b.channel,text(b.current,40)))results.push({envelope:JSON.parse(row.envelope),version:r.version,id:row.id});}
   results.sort((a,b)=>b.version.localeCompare(a.version,undefined,{numeric:true}));return json(results[0]||null);
  }
  if(p==='/v1/download'){
   const row=await env.DB.prepare('SELECT * FROM releases WHERE id=?').bind(text(b.releaseId)).first();
   if(!row||!env.RELEASES)return json({error:'Release storage not configured'},503);
   const release=await verify(JSON.parse(row.envelope),publicKeys(env));
   if(!eligible(release,c,text(b.channel,20),text(b.current,40)))throw Error('AUTH');
   const object=await env.RELEASES.get(row.object_key);if(!object)return json({error:'Unavailable'},404);
   return new Response(object.body,{headers:{'content-type':'application/octet-stream','cache-control':'private,no-store','x-content-type-options':'nosniff'}});
  }
  if(p==='/v1/reports'){
   // Explicit allow-list. No arbitrary attached files, databases, catalog or FBR fields accepted.
   const d=b.diagnostics;if(!d||Object.keys(d).some(k=>!['appVersion','os','category','module','frames','at'].includes(k))||b.consent!==true)throw Error('INPUT');
   const diagnostic={appVersion:text(d.appVersion,40),os:text(d.os,100),category:text(d.category,100),module:text(d.module,100),frames:text(d.frames,12000),at:text(d.at,50)};
   const id=uuid();await env.DB.prepare('INSERT INTO reports(id,activation_id,version,category,summary,diagnostics,created) VALUES(?,?,?,?,?,?,?)').bind(id,c.activationId,diagnostic.appVersion,diagnostic.category,text(b.description,2000),JSON.stringify(diagnostic),now()).run();return json({id},201);
  }
  return json({error:'Not found'},404);
 }catch(e){const status=e.message==='AUTH'?401:['ADMIN_SETUP','SIGNING_SETUP'].includes(e.message)?503:400;return json({error:status===401?'Unauthorized':status===503?'Service setup pending':['INPUT','SIGNATURE'].includes(e.message)?'Invalid request':'Request could not be completed'},status);}
}};
