// Isolated loopback-only dashboard/desktop integration fixture. Never uses production keys or D1.
import {createServer} from 'node:http';
import {mkdir,writeFile} from 'node:fs/promises';
import {resolve,join} from 'node:path';
import {getPlatformProxy} from 'wrangler';
import {readFile,readdir} from 'node:fs/promises';
import worker from '../src/worker.mjs';
import {b64} from '../src/crypto.mjs';
import {modules} from '../src/licensing.mjs';
const output=resolve(process.argv[2]||'local-secrets/preview');await mkdir(output,{recursive:true});
const proxy=await getPlatformProxy({configPath:'wrangler.test.jsonc',persist:false});
for(const migration of (await readdir(new URL('../migrations/',import.meta.url))).filter(f=>f.endsWith('.sql')).sort()){
 const sql=await readFile(new URL('../migrations/'+migration,import.meta.url),'utf8');for(const statement of sql.split(/;\s*(?=(?:CREATE|PRAGMA|ALTER)\b|$)/).map(s=>s.trim()).filter(Boolean))await proxy.env.DB.prepare(statement).run();
}
const pair=await crypto.subtle.generateKey({name:'ECDSA',namedCurve:'P-256'},true,['sign','verify']);
const pem=async(type,key,format)=>'-----BEGIN '+type+'-----\n'+b64(await crypto.subtle.exportKey(format,key))+'\n-----END '+type+'-----';
const env={...proxy.env,ENVIRONMENT:'development',ADMIN_TOKEN:'preview-'+crypto.randomUUID(),SIGNING_KEY_ID:'preview-only',SIGNING_PRIVATE_KEY:await pem('PRIVATE KEY',pair.privateKey,'pkcs8'),SIGNING_PUBLIC_KEY:await pem('PUBLIC KEY',pair.publicKey,'spki')};
env.VERIFICATION_KEYS=JSON.stringify({'preview-only':env.SIGNING_PUBLIC_KEY});
async function seed(path,body){const response=await worker.fetch(new Request('http://localhost'+path,{method:'POST',headers:{authorization:'Bearer '+env.ADMIN_TOKEN,'content-type':'application/json','cf-connecting-ip':crypto.randomUUID()},body:JSON.stringify(body)}),env);if(!response.ok)throw Error('Preview fixture failed');return response.json();}
const customer=await seed('/admin/customers',{business:'High4Tech isolated QA shop',contact:'QA operator',region:'Lahore'});
const online=await seed('/admin/licenses',{customerId:customer.id,edition:'main',seats:1,major:1,modules,updatesUntil:'2020-01-01',test:true});
const offline=await seed('/admin/licenses',{customerId:customer.id,edition:'main',seats:1,major:1,modules,updatesUntil:'2020-01-01',test:true});
let origin;
const server=createServer(async(req,res)=>{
 try{
  if(req.headers.origin&&req.headers.origin!==origin){res.writeHead(403);res.end();return;}
  const chunks=[];let size=0;for await(const chunk of req){size+=chunk.length;if(size>65536){res.writeHead(413);res.end();return;}chunks.push(chunk);}
  const headers=new Headers(req.headers);headers.set('cf-connecting-ip',crypto.randomUUID());if(req.url.startsWith('/admin'))headers.set('authorization','Bearer '+env.ADMIN_TOKEN);
  const response=await worker.fetch(new Request(origin+req.url,{method:req.method,headers,body:['GET','HEAD'].includes(req.method)?undefined:Buffer.concat(chunks)}),env);
  res.writeHead(response.status,Object.fromEntries(response.headers));res.end(Buffer.from(await response.arrayBuffer()));
 }catch{res.writeHead(500);res.end('Isolated preview failed');}
});
server.listen(0,'127.0.0.1',async()=>{origin='http://127.0.0.1:'+server.address().port;await writeFile(join(output,'preview-info.json'),JSON.stringify({origin,publicKeys:JSON.parse(env.VERIFICATION_KEYS),onlineKey:online.key,offlineKey:offline.key}));console.log('Isolated dashboard: '+origin+'/admin');console.log('Integration fixture: '+join(output,'preview-info.json'));});
async function close(){server.close();await proxy.dispose();process.exit(0);}process.once('SIGINT',close);process.once('SIGTERM',close);
