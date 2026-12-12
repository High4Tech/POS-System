import test,{before,after} from 'node:test';
import assert from 'node:assert/strict';
import {readFile,readdir,writeFile,mkdir} from 'node:fs/promises';
import {getPlatformProxy} from 'wrangler';
import {generateKeyPair,exportJWK,SignJWT} from 'jose';
import worker from '../src/worker.mjs';
import {b64,verify,sha,sign} from '../src/crypto.mjs';
let proxy,env,customer,license,pair,jwtPair,accessToken,certificate;
const adminToken='local-admin-'+crypto.randomUUID(),email='owner@example.test';
async function api(path,data,admin=false,extra={},runtime=env){
 const headers={'content-type':'application/json','cf-connecting-ip':crypto.randomUUID(),...(admin?{authorization:'Bearer '+adminToken}:{}),...extra};
 const response=await worker.fetch(new Request('http://localhost'+path,{method:data===undefined?'GET':'POST',headers,body:data===undefined?undefined:JSON.stringify(data)}),runtime);
 return {status:response.status,data:response.headers.get('content-type')?.includes('json')?await response.json():await response.text()};
}
async function issue(extra={}){return api('/admin/licenses',{customerId:customer.id,edition:'main',seats:1,major:1,updatesUntil:'2020-01-01T00:00:00Z',modules:['sales','inventory'],...extra},true);}
const request=(key,device='d'.repeat(64),nonce=crypto.randomUUID().replaceAll('-','').repeat(2))=>({schema:2,product:'supermarketpos',key,device,label:'Counter 1',nonce});
before(async()=>{
 proxy=await getPlatformProxy({configPath:'wrangler.test.jsonc',persist:false});
 for(const migration of (await readdir(new URL('../migrations/',import.meta.url))).filter(f=>f.endsWith('.sql')).sort()){
  const sql=await readFile(new URL('../migrations/'+migration,import.meta.url),'utf8');
  for(const statement of sql.split(/;\s*(?=(?:CREATE|PRAGMA|ALTER)\b|$)/).map(s=>s.trim()).filter(Boolean))await proxy.env.DB.prepare(statement).run();
 }
 pair=await crypto.subtle.generateKey({name:'ECDSA',namedCurve:'P-256'},true,['sign','verify']);
 const pem=async(type,key,format)=>'-----BEGIN '+type+'-----\n'+b64(await crypto.subtle.exportKey(format,key))+'\n-----END '+type+'-----';
 env={...proxy.env,ENVIRONMENT:'development',ADMIN_TOKEN:adminToken,SIGNING_KEY_ID:'test-2026',SIGNING_PRIVATE_KEY:await pem('PRIVATE KEY',pair.privateKey,'pkcs8'),SIGNING_PUBLIC_KEY:await pem('PUBLIC KEY',pair.publicKey,'spki')};
 env.VERIFICATION_KEYS=JSON.stringify({'test-2026':env.SIGNING_PUBLIC_KEY,legacy:env.SIGNING_PUBLIC_KEY});
 customer=(await api('/admin/customers',{business:'Controlled QA store',contact:'Test owner',phone:'03001234567',email:'owner@example.test',businessType:'retail',region:'Lahore'},true)).data;
 license=(await issue()).data;
 jwtPair=await generateKeyPair('RS256');const jwk=await exportJWK(jwtPair.publicKey);jwk.kid='access-test';jwk.alg='RS256';
 env.ACCESS_ISSUER='https://test-team.cloudflareaccess.com';env.ACCESS_AUDIENCE='test-audience';env.ADMIN_EMAILS=email;env.TEST_ACCESS_JWKS=JSON.stringify({keys:[jwk]});
 accessToken=await new SignJWT({email}).setProtectedHeader({alg:'RS256',kid:'access-test'}).setSubject('owner-subject').setIssuer(env.ACCESS_ISSUER).setAudience(env.ACCESS_AUDIENCE).setIssuedAt().setExpirationTime('1h').sign(jwtPair.privateKey);
});
after(async()=>{if(certificate){await mkdir(new URL('../../engineering/qa-data/',import.meta.url),{recursive:true});await writeFile(new URL('../../engineering/qa-data/worker-signed-v2-fixture.json',import.meta.url),JSON.stringify({publicKeys:JSON.parse(env.VERIFICATION_KEYS),certificate,device:'d'.repeat(64)}));}await proxy?.dispose();});
test('Access verifies issuer, audience, expiry, signature and administrator allow-list',async()=>{
 assert.equal((await api('/admin/data')).status,401);
 const headers={'cf-access-jwt-assertion':accessToken,origin:'http://localhost'};
 assert.equal((await api('/admin/data',undefined,false,headers)).status,200);
 for(const claims of [{email:'outsider@example.test'},{email,aud:'wrong'},{email,iss:'https://wrong.cloudflareaccess.com'},{email,exp:1}]){
  const token=await new SignJWT({iss:env.ACCESS_ISSUER,aud:env.ACCESS_AUDIENCE,sub:'owner-subject',iat:Math.floor(Date.now()/1000),exp:Math.floor(Date.now()/1000)+3600,...claims}).setProtectedHeader({alg:'RS256',kid:'access-test'}).sign(jwtPair.privateKey);
  assert.equal((await api('/admin/data',undefined,false,{'cf-access-jwt-assertion':token})).status,401);
 }
 assert.equal((await api('/admin/customers',{business:'CSRF'},false,{...headers,origin:'https://outsider.test'})).status,401);
 assert.equal((await api('/admin/data',undefined,false,{'cf-access-jwt-assertion':accessToken.slice(0,-5)+'wrong'})).status,401);
 assert.equal((await api('/admin/logout',{},false,headers)).status,200);
 assert.equal((await api('/admin/data',undefined,false,headers)).status,401);
});
test('admin retries preserve one customer and one license, and filtered lists preserve global totals', async () => {
 const customerRequest = {requestId:crypto.randomUUID(), business:'Retry QA Pharmacy', email:'retry-qa@example.test'};
 const customerWrites = await Promise.all([1, 2].map(() => api('/admin/customers', customerRequest, true)));
 assert.deepEqual(customerWrites.map(r => r.status).sort(), [200, 201]);
 assert.ok(customerWrites.every(r => r.data.id === customerRequest.requestId));
 const licenseRequest = {requestId:crypto.randomUUID(), customerId:customerRequest.requestId, seats:2};
 const licenseWrites = await Promise.all([1, 2].map(() => issue(licenseRequest)));
 assert.deepEqual(licenseWrites.map(r => r.status).sort(), [200, 201]);
 assert.equal(licenseWrites.filter(r => r.data.key).length, 1);
 assert.ok(licenseWrites.every(r => r.data.id === licenseRequest.requestId));
 const all = (await api('/admin/data', undefined, true)).data;
 const filtered = (await api('/admin/data?q=RETRY-QA%40example.test&licenseStatus=active', undefined, true)).data;
 assert.deepEqual(filtered.customers.map(r => r.id), [customerRequest.requestId]);
 assert.deepEqual(filtered.licenses.map(r => [r.id,r.business]), [[licenseRequest.requestId,customerRequest.business]]);
 assert.deepEqual(filtered.metrics, all.metrics);
 assert.deepEqual((await api('/admin/data?q=Retry%20QA&licenseStatus=revoked', undefined, true)).data.licenses, []);
 assert.equal(await env.DB.prepare('SELECT count(*) AS n FROM audit WHERE target=?').bind(licenseRequest.requestId).first('n'), 1);
});
test('one online request wins the final seat and offline issuance respects capacity', async () => {
 const issued = (await issue({seats:2})).data;
 const first = request(issued.key, '4'.repeat(64));
 assert.equal((await api('/admin/offline-activate', first, true)).status, 200);
 const attempts = await Promise.all(['5','6'].map(d => api('/v1/activate', request(issued.key, d.repeat(64)))));
 assert.deepEqual(attempts.map(r => r.status).sort(), [200, 400]);
 assert.equal((await api('/admin/offline-activate', request(issued.key, '7'.repeat(64)), true)).status, 400);
 assert.equal((await api('/admin/offline-activate', first, true)).status, 200);
 assert.equal(await env.DB.prepare("SELECT count(*) AS n FROM activations WHERE license_id=? AND status='active'").bind(issued.id).first('n'), 2);
});
test('versioned activation signs server-owned perpetual claims and does not expire with updates',async()=>{
 const challenge=request(license.key),result=await api('/v1/activate',{...challenge,modules:['purchases'],seats:99,edition:'forged'});
 assert.equal(result.status,200);certificate=result.data;
 const claims=await verify(certificate,JSON.parse(env.VERIFICATION_KEYS));assert.equal(claims.schema,2);assert.equal(claims.kind,'perpetual');assert.equal(claims.expiresAt,null);assert.deepEqual(claims.modules,['sales','inventory']);assert.equal(claims.edition,'main');assert.equal(claims.challenge,challenge.nonce);assert.equal(claims.licenseReference,await sha(license.key));assert.equal(claims.keyId,'test-2026');
 assert.equal((await api('/v1/status',{certificate})).status,200);
 const retry=await api('/v1/activate',request(license.key));assert.equal((await verify(retry.data,JSON.parse(env.VERIFICATION_KEYS))).activationId,claims.activationId);
 assert.equal((await api('/v1/activate',request(license.key,'e'.repeat(64)))).status,400);
});
test('simultaneous retries for one device allocate one seat and reject additional devices',async()=>{
 const issued=(await issue()).data;const results=await Promise.all(Array.from({length:8},()=>api('/v1/activate',request(issued.key,'f'.repeat(64)))));assert.equal(results.filter(r=>r.status===200).length,8);
 const claims=await Promise.all(results.map(r=>verify(r.data,JSON.parse(env.VERIFICATION_KEYS))));assert.equal(new Set(claims.map(c=>c.activationId)).size,1);
 assert.equal((await api('/v1/activate',request(issued.key,'a'.repeat(64)))).status,400);
 const seats=await env.DB.prepare("SELECT count(*) n FROM activations WHERE license_id=? AND status='active'").bind(issued.id).first();assert.equal(seats.n,1);
});
test('offline requests are validated and conflicting nonce replay rolls back seat allocation',async()=>{
 const issued=(await issue({seats:2})).data,challenge=request(issued.key,'b'.repeat(64));
 assert.equal((await api('/admin/offline-activate',challenge)).status,401);
 const response=await api('/admin/offline-activate',challenge,true);assert.equal(response.status,200);
 assert.equal((await api('/admin/offline-activate',challenge,true)).status,200);
 assert.equal((await api('/admin/offline-activate',{...challenge,device:'c'.repeat(64)},true)).status,400);
 assert.equal((await env.DB.prepare('SELECT count(*) n FROM activations WHERE license_id=?').bind(issued.id).first()).n,1);
 assert.equal((await api('/admin/offline-activate',{...challenge,product:'wrong'},true)).status,400);
 assert.equal((await api('/admin/offline-activate',{...challenge,nonce:'bad'},true)).status,400);
});
test('transfers and entitlement changes are authenticated, audited and cannot inflate seats',async()=>{
 const issued=(await issue()).data,first=await api('/v1/activate',request(issued.key,'1'.repeat(64))),claims=await verify(first.data,JSON.parse(env.VERIFICATION_KEYS));
 assert.equal((await api('/admin/license',{id:issued.id,status:'suspended',updatesUntil:'2020-01-01'},true)).status,200);
 assert.equal((await api('/v1/activate',request(issued.key,'2'.repeat(64)))).status,400);
 assert.equal((await api('/admin/license',{id:issued.id,status:'active',modules:['sales']},true)).status,200);
 assert.equal((await api('/admin/release-seat',{activationId:claims.activationId,reason:'Broken computer'},true)).status,200);
 assert.equal((await api('/v1/activate',request(issued.key,'1'.repeat(64)))).status,400);
 assert.equal((await api('/v1/activate',request(issued.key,'2'.repeat(64)))).status,200);
 const transfer=await env.DB.prepare('SELECT * FROM transfers WHERE activation_id=?').bind(claims.activationId).first();assert.equal(transfer.reason,'Broken computer');assert.ok(transfer.approved_by);
 const output=await api('/admin/data',undefined,true);assert.ok(output.data.metrics.customers>0);assert.ok(!JSON.stringify(output.data).includes(issued.key));assert.ok(!JSON.stringify(output.data).includes('key_hash'));
});
test('key rotation retains historical signatures and never accepts unknown key IDs',async()=>{
 const trusted=JSON.parse(env.VERIFICATION_KEYS);assert.equal((await verify(certificate,trusted)).keyId,'test-2026');
 const other=await crypto.subtle.generateKey({name:'ECDSA',namedCurve:'P-256'},true,['sign','verify']);trusted['future-key']='-----BEGIN PUBLIC KEY-----\n'+b64(await crypto.subtle.exportKey('spki',other.publicKey))+'\n-----END PUBLIC KEY-----';
 assert.equal((await verify(certificate,trusted)).kind,'perpetual');await assert.rejects(()=>verify({...certificate,keyId:'unknown'},trusted));
 assert.equal((await api('/admin/signing-key',{},true)).status,200);assert.ok((await api('/admin/data',undefined,true)).data.signing_keys.length>0);
});
test('trials, module identifiers, request bounds and production setup are strict',async()=>{
 assert.equal((await issue({kind:'trial'})).status,400);assert.equal((await issue({kind:'perpetual',expiresAt:'2030-01-01'})).status,400);assert.equal((await issue({modules:['made-up-module']})).status,400);assert.equal((await issue({seats:0})).status,400);
 assert.equal((await api('/admin/customers',{business:'x'.repeat(201)},true)).status,400);
 assert.equal((await api('/v1/activate',{...request(license.key),label:'x'.repeat(101)})).status,400);
 const response=await worker.fetch(new Request('https://example.test/admin',{headers:{authorization:'Bearer '+adminToken,'cf-connecting-ip':crypto.randomUUID()}}),{...env,ENVIRONMENT:'production',ACCESS_ISSUER:''});assert.equal(response.status,503);
 const bodyTooLarge=new Request('http://localhost/v1/activate',{method:'POST',body:'x'.repeat(65537),headers:{'cf-connecting-ip':crypto.randomUUID()}});assert.equal((await worker.fetch(bodyTooLarge,env)).status,400);
});
test('production, preview and alternate hosts never enable local authentication bypasses',async()=>{
 for(const hostname of ['high4tech-pos-license-api.high4tech360.workers.dev','preview-high4tech-pos-license-api.high4tech360.workers.dev','alternate.example.test']){
  for(const path of ['/admin','/admin/app.js','/admin/data','/admin/licenses']){
   const response=await worker.fetch(new Request('https://'+hostname+path,{headers:{authorization:'Bearer '+adminToken,'cf-connecting-ip':crypto.randomUUID()}}),{...env,ACCESS_ISSUER:''});assert.equal(response.status,503);
  }
 }
 for(const path of ['/admin.js','/api/admin/data','/ADMIN','/admin%2fdata'])assert.equal((await api(path,undefined,true)).status,404);
});
