import test from 'node:test';
import assert from 'node:assert/strict';
import {readFile} from 'node:fs/promises';
import {getPlatformProxy} from 'wrangler';
test('licensing migration preserves pre-existing customers, licenses and device assignments',async()=>{
 const proxy=await getPlatformProxy({configPath:'wrangler.test.jsonc',persist:false});
 try{
  const db=proxy.env.DB,apply=async name=>{for(const statement of (await readFile(new URL('../migrations/'+name,import.meta.url),'utf8')).split(/;\s*(?=(?:CREATE|PRAGMA|ALTER)\b|$)/).map(s=>s.trim()).filter(Boolean))await db.prepare(statement).run();};
  await apply('0001_publisher.sql');
  await db.batch([db.prepare("INSERT INTO customers(id,business,contact,created) VALUES('legacy-customer','Existing shop','Existing owner','2026-01-01')"),db.prepare("INSERT INTO licenses(id,customer_id,key_hash,edition,seats,major,updates_until,created) VALUES('legacy-license','legacy-customer','test-hash','retail',1,1,'2020-01-01','2026-01-01')"),db.prepare("INSERT INTO activations(id,license_id,device,label,created,last_seen) VALUES('legacy-seat','legacy-license','hashed-device','Counter','2026-01-01','2026-01-01')")]);
  const before=await db.prepare('SELECT c.business,c.contact,l.key_hash,l.edition,l.seats,l.updates_until,a.device,a.status FROM customers c JOIN licenses l ON l.customer_id=c.id JOIN activations a ON a.license_id=l.id').first();
  await apply('0002_perpetual_licensing.sql');
  const after=await db.prepare('SELECT c.business,c.contact,l.key_hash,l.edition,l.seats,l.updates_until,a.device,a.status FROM customers c JOIN licenses l ON l.customer_id=c.id JOIN activations a ON a.license_id=l.id').first();assert.deepEqual(after,before);
  const license=await db.prepare("SELECT kind,expires_at,modules FROM licenses WHERE id='legacy-license'").first();assert.equal(license.kind,'perpetual');assert.equal(license.expires_at,null);assert.equal(license.modules,null);
  assert.deepEqual((await db.prepare('PRAGMA foreign_key_check').all()).results,[]);assert.equal(Object.values(await db.prepare('PRAGMA quick_check').first())[0],'ok');
 }finally{await proxy.dispose();}
});
