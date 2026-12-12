import {sha,sign,verify} from './crypto.mjs';
export const modules=['sales','inventory','purchases','pharmacy','tech-retail','warehousing','customers','reports','scanner','digital-services'];
const date=()=>new Date().toISOString(),id=()=>crypto.randomUUID();
const json=(data,status=200)=>new Response(JSON.stringify(data),{status,headers:{'content-type':'application/json','cache-control':'no-store','x-content-type-options':'nosniff'}});
export function text(value,max=200,required=false){if(typeof value!=='string'||value.length>max||/[\x00-\x1f\x7f]/.test(value)||required&&!value.trim())throw Error('INPUT');return value.trim();}
function iso(value,optional=false){if(optional&&(value===null||value===''))return null;if(typeof value!=='string'||!Number.isFinite(Date.parse(value)))throw Error('INPUT');return new Date(value).toISOString();}
function entitled(value){if(!Array.isArray(value)||value.length>modules.length||new Set(value).size!==value.length||value.some(m=>!modules.includes(m)))throw Error('INPUT');return JSON.stringify(value);}
function creationId(value) {
 if (value === undefined) return id();
 if (typeof value !== 'string' || !/^[a-f0-9]{8}-[a-f0-9]{4}-4[a-f0-9]{3}-[89ab][a-f0-9]{3}-[a-f0-9]{12}$/.test(value)) throw Error('INPUT');
 return value;
}
export function publicKeys(env){return env.VERIFICATION_KEYS?JSON.parse(env.VERIFICATION_KEYS):env.SIGNING_PUBLIC_KEY;}
async function audit(db,actor,action,target){return db.prepare('INSERT INTO audit VALUES(?,?,?,?,?)').bind(id(),actor,action,target,date()).run();}
export async function activation(env,key,device,label,request=null,offline=false,actor='activation'){
 key=text(key,128,true);device=text(device,64,true);label=text(label,100,true);
 if(!/^POS-[a-fA-F0-9]{48}$/.test(key)||!/^[0-9a-f]{64}$/.test(device))throw Error('ACTIVATION');
 const modern=request?.schema===2;
 if((env.ENVIRONMENT!=='development'||request?.schema!==undefined)&&( !modern||request.product!=='supermarketpos'||!/^[0-9a-f]{64}$/.test(request.nonce||'')))throw Error('ACTIVATION');
 const reference=await sha(key),license=await env.DB.prepare("SELECT l.*,c.business FROM licenses l JOIN customers c ON c.id=l.customer_id WHERE key_hash=? AND l.status='active' AND revoked_at IS NULL").bind(reference).first();
 if(!license||license.kind==='trial'&&(!license.expires_at||Date.parse(license.expires_at)<=Date.now()))throw Error('ACTIVATION');
 const timestamp=date(),newId=id();
 try{
  const writes=[env.DB.prepare("INSERT INTO activations(id,license_id,device,label,created,last_seen,last_mode) SELECT ?,?,?,?,?,?,? WHERE NOT EXISTS(SELECT 1 FROM activations WHERE license_id=? AND device=?)").bind(newId,license.id,device,label,timestamp,timestamp,offline?'offline':'online',license.id,device)];
  if(offline&&modern){
   const nonceHash=await sha(request.nonce),requestHash=await sha(JSON.stringify({reference,device,label,nonce:request.nonce}));
   writes.push(env.DB.prepare("INSERT INTO offline_requests(id,license_id,activation_id,device,nonce_hash,request_hash,created) SELECT ?,?,a.id,?,?,?,? FROM activations a WHERE a.license_id=? AND a.device=? AND a.status='active' ON CONFLICT(nonce_hash) DO UPDATE SET request_hash=CASE WHEN offline_requests.request_hash=excluded.request_hash THEN offline_requests.request_hash ELSE NULL END").bind(id(),license.id,device,nonceHash,requestHash,timestamp,license.id,device));
  }
  await env.DB.batch(writes);
 }catch{throw Error('ACTIVATION');}
 const active=await env.DB.prepare('SELECT * FROM activations WHERE license_id=? AND device=?').bind(license.id,device).first();
 if(active?.status!=='active')throw Error('ACTIVATION');
 if(!offline)await env.DB.prepare("UPDATE activations SET last_seen=?,last_mode='online' WHERE id=? AND status='active'").bind(timestamp,active.id).run();
 if(active.id===newId||offline)await audit(env.DB,actor,offline?'activation.offline-issued':'device.activated',active.id);
 const claims={schema:modern?2:1,product:'supermarketpos',licenseId:license.id,activationId:active.id,device,edition:license.edition,major:license.major,updatesUntil:license.updates_until,issuedAt:active.created};
 if(modern)Object.assign(claims,{kind:license.kind,expiresAt:license.expires_at,modules:license.modules?JSON.parse(license.modules):modules,business:license.business,deviceLabel:label,challenge:request.nonce,licenseReference:reference,keyId:env.SIGNING_KEY_ID});
 if(modern&&!env.SIGNING_KEY_ID)throw Error('SIGNING_SETUP');
 return sign(claims,env.SIGNING_PRIVATE_KEY,modern?env.SIGNING_KEY_ID:undefined);
}
export async function licensingAdmin(request,env,actor,body){
 const url=new URL(request.url),path=url.pathname,db=env.DB;
 if(path==='/admin/logout'&&request.method==='POST'){
  await db.prepare('UPDATE admin_sessions SET revoked=1 WHERE id=?').bind(actor.session).run();await audit(db,actor.email,'admin.logout',actor.subject);return json({ok:true});
 }
 if(path==='/admin/data'&&request.method==='GET'){
  const offset=Number(url.searchParams.get('offset')||0);if(!Number.isSafeInteger(offset)||offset<0||offset>10000000)throw Error('INPUT');
  const result={modules,offset,pageSize:50};
  const query = text(url.searchParams.get('q') || '', 100).toLowerCase();
  const status = url.searchParams.get('licenseStatus') || '';
  if (!['', 'active', 'suspended', 'revoked'].includes(status)) throw Error('INPUT');
  result.customers = (await db.prepare(`SELECT * FROM customers
    WHERE instr(lower(business||' '||contact||' '||email||' '||phone||' '||business_type||' '||region), ?) > 0
    ORDER BY rowid DESC LIMIT 50 OFFSET ?`).bind(query, offset).all()).results;
  result.licenses = (await db.prepare(`SELECT l.id,l.customer_id,l.edition,l.seats,l.major,l.updates_until,l.created,
    l.status,l.test,l.kind,l.expires_at,l.purchased_at,l.notes,l.modules,l.revoked_at,c.business
    FROM licenses l JOIN customers c ON c.id=l.customer_id
    WHERE instr(lower(c.business||' '||c.contact||' '||c.email||' '||c.phone||' '||c.business_type||' '||c.region||' '||l.edition||' '||l.id), ?) > 0
      AND (?='' OR CASE WHEN l.revoked_at IS NOT NULL THEN 'revoked' ELSE l.status END = ?)
    ORDER BY l.rowid DESC LIMIT 50 OFFSET ?`).bind(query, status, status, offset).all()).results;
  for(const [name,fields] of Object.entries({activations:'id,license_id,device,label,created,CASE WHEN last_mode=\'online\' THEN last_seen ELSE NULL END AS last_online,status,last_mode',transfers:'*',audit:'*',signing_keys:'*'}))result[name]=(await db.prepare(`SELECT ${fields} FROM ${name} ORDER BY rowid DESC LIMIT 50 OFFSET ?`).bind(offset).all()).results;
  result.releases=(await db.prepare('SELECT * FROM releases ORDER BY rowid DESC LIMIT 50 OFFSET ?').bind(offset).all()).results;
  const version=text(url.searchParams.get('version')||'',40),category=text(url.searchParams.get('category')||'',100);
  result.reports=(await db.prepare("SELECT * FROM reports WHERE (?='' OR version=?) AND (?='' OR category=?) ORDER BY rowid DESC LIMIT 50 OFFSET ?").bind(version,version,category,category,offset).all()).results;
  result.metrics=await db.prepare("SELECT (SELECT count(*) FROM customers) customers,(SELECT count(*) FROM licenses) licenses,(SELECT count(*) FROM activations WHERE status='active') activeDevices,(SELECT coalesce(sum(max(0,seats-(SELECT count(*) FROM activations WHERE license_id=licenses.id AND status='active'))),0) FROM licenses WHERE status='active' AND revoked_at IS NULL) availableSeats,(SELECT count(*) FROM licenses WHERE status='suspended' OR revoked_at IS NOT NULL) restrictedLicenses").first();
  return json(result);
 }
 if(request.method!=='POST')return null;
 if(!['/admin/customers','/admin/licenses','/admin/license','/admin/offline-activate','/admin/release-seat','/admin/signing-key'].includes(path))return null;
 const b=await body(request);
 if(path==='/admin/customers'){
  const customerId=b.id?text(b.id,100,true):creationId(b.requestId),values=[text(b.business,200,true),text(b.contact||'',200),text(b.phone||'',30),text(b.email||'',254),text(b.businessType||'',50),text(b.region||'',200),text(b.notes||'',2000)];
  if(values[3]&&!/^[^\s@]+@[^\s@]+\.[^\s@]+$/.test(values[3]))throw Error('INPUT');
  if(b.id){const change=await db.prepare('UPDATE customers SET business=?,contact=?,phone=?,email=?,business_type=?,region=?,notes=? WHERE id=?').bind(...values,customerId).run();if(!change.meta.changes)return json({error:'Not found'},404);}
  else {
   const inserted = await db.prepare('INSERT INTO customers(business,contact,phone,email,business_type,region,notes,id,created) VALUES(?,?,?,?,?,?,?,?,?) ON CONFLICT(id) DO NOTHING').bind(...values,customerId,date()).run();
   if (!inserted.meta.changes) return json({id:customerId, alreadySaved:true});
  }
  await audit(db,actor.email,b.id?'customer.updated':'customer.created',customerId);return json({id:customerId},b.id?200:201);
 }
 if(path==='/admin/licenses'){
  if(!Number.isInteger(b.seats)||b.seats<1||b.seats>100||!Number.isInteger(b.major)||b.major<1||b.major>1000)throw Error('INPUT');
  const kind=b.kind||'perpetual';if(!['perpetual','trial'].includes(kind)||kind==='perpetual'&&b.expiresAt)throw Error('INPUT');
  const expires=kind==='trial'?iso(b.expiresAt):null;if(expires&&Date.parse(expires)<=Date.now())throw Error('INPUT');
  const enabled=entitled(b.modules??(env.ENVIRONMENT==='development'?modules:null)),edition=text(b.edition,50,true);if(!/^[a-z0-9-]+$/.test(edition))throw Error('INPUT');
  const licenseId=creationId(b.requestId),key='POS-'+[...crypto.getRandomValues(new Uint8Array(24))].map(n=>n.toString(16).padStart(2,'0')).join('');
  const inserted = await db.prepare('INSERT INTO licenses(id,customer_id,key_hash,edition,seats,major,updates_until,created,test,kind,expires_at,purchased_at,notes,modules) VALUES(?,?,?,?,?,?,?,?,?,?,?,?,?,?) ON CONFLICT(id) DO NOTHING').bind(licenseId,text(b.customerId,100,true),await sha(key),edition,b.seats,b.major,iso(b.updatesUntil||'1970-01-01T00:00:00Z'),date(),b.test===true?1:0,kind,expires,iso(b.purchasedAt||null,true),text(b.notes||'',2000),enabled).run();
  if (!inserted.meta.changes) return json({id:licenseId, alreadyIssued:true});
  await audit(db,actor.email,'license.created',licenseId);return json({id:licenseId,key},201);
 }
 if(path==='/admin/license'){
  if(!['active','suspended','revoked'].includes(b.status))throw Error('INPUT');
  const current=await db.prepare('SELECT * FROM licenses WHERE id=?').bind(text(b.id,100,true)).first();if(!current)return json({error:'Not found'},404);
  const seats=b.seats??current.seats;if(!Number.isInteger(seats)||seats<1||seats>100)throw Error('INPUT');
  await db.prepare('UPDATE licenses SET updates_until=?,status=?,revoked_at=?,seats=?,modules=?,notes=? WHERE id=?').bind(iso(b.updatesUntil??current.updates_until),b.status==='active'?'active':'suspended',b.status==='revoked'?date():null,seats,b.modules===undefined?current.modules:entitled(b.modules),text(b.notes??current.notes,2000),current.id).run();
  await audit(db,actor.email,'license.entitlements-updated',current.id);return json({ok:true,offlineNotice:'Already issued perpetual certificates remain valid offline.'});
 }
 if(path==='/admin/offline-activate')return json(await activation(env,b.key,b.device,b.label,b,true,actor.email));
 if(path==='/admin/release-seat'){
  const activationId=text(b.activationId,100,true),reason=text(b.reason??(env.ENVIRONMENT==='development'?'Local test transfer':''),500,true);
  const active=await db.prepare("SELECT * FROM activations WHERE id=? AND status='active'").bind(activationId).first();if(!active)return json({error:'Active assignment not found'},404);
  const replacement=text(b.replacementDevice||'',64);if(replacement&&!/^[a-f0-9]{64}$/.test(replacement))throw Error('INPUT');
  await db.batch([
   db.prepare("INSERT INTO transfers(id,activation_id,created,status,reason,approved_by,approved_at,replacement_device) VALUES(?,?,?,'approved',?,?,?,?)").bind(id(),activationId,date(),reason,actor.email,date(),replacement||null),
   db.prepare("UPDATE transfers SET status='approved',reason=?,approved_by=?,approved_at=? WHERE activation_id=? AND status='pending'").bind(reason,actor.email,date(),activationId),
   db.prepare("UPDATE activations SET status='revoked' WHERE id=?").bind(activationId),
   db.prepare('INSERT INTO audit VALUES(?,?,?,?,?)').bind(id(),actor.email,'device.transfer-authorized',activationId,date())
  ]);return json({ok:true,offlineNotice:'The old offline computer cannot be remotely disabled. It cannot activate again.'});
 }
 if(path==='/admin/signing-key'){
  const keys=publicKeys(env),key=typeof keys==='string'?keys:keys[env.SIGNING_KEY_ID];if(!key||!env.SIGNING_KEY_ID)throw Error('SIGNING_SETUP');
  await db.batch([db.prepare("UPDATE signing_keys SET status='verification-only' WHERE id<>?").bind(env.SIGNING_KEY_ID),db.prepare("INSERT INTO signing_keys(id,public_key,created) VALUES(?,?,?) ON CONFLICT(id) DO UPDATE SET status='active'").bind(env.SIGNING_KEY_ID,key,date())]);await audit(db,actor.email,'signing-key.registered',env.SIGNING_KEY_ID);return json({ok:true});
 }
 return null;
}
