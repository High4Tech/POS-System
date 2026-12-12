import {createRemoteJWKSet,createLocalJWKSet,jwtVerify} from 'jose';
import {sha,sameSecret} from './crypto.mjs';
const resolvers=new Map();
export function localDevelopment(request,env){const url=new URL(request.url);return env.ENVIRONMENT==='development'&&url.protocol==='http:'&&['localhost','127.0.0.1','[::1]'].includes(url.hostname);}
export async function adminIdentity(request,env){
 const development=localDevelopment(request,env);
 if(development&&env.ADMIN_TOKEN?.length>=32&&await sameSecret(request.headers.get('authorization'),'Bearer '+env.ADMIN_TOKEN))return {subject:'local-test-admin',email:'local-test-admin',session:'local-test'};
 if(development&&env.ADMIN_TOKEN&&!env.ACCESS_ISSUER)throw Error('AUTH');
 if(!/^https:\/\/[a-z0-9-]+\.cloudflareaccess\.com$/.test(env.ACCESS_ISSUER||'')||!env.ACCESS_AUDIENCE||!env.ADMIN_EMAILS)throw Error('ADMIN_SETUP');
 const token=request.headers.get('cf-access-jwt-assertion');if(!token||token.length>16000)throw Error('AUTH');
 let keys;
 if(development&&env.TEST_ACCESS_JWKS)keys=createLocalJWKSet(JSON.parse(env.TEST_ACCESS_JWKS));
 else {keys=resolvers.get(env.ACCESS_ISSUER);if(!keys){keys=createRemoteJWKSet(new URL(env.ACCESS_ISSUER+'/cdn-cgi/access/certs'));resolvers.set(env.ACCESS_ISSUER,keys);}}
 let claims;try{claims=(await jwtVerify(token,keys,{issuer:env.ACCESS_ISSUER,audience:env.ACCESS_AUDIENCE,algorithms:['RS256'],requiredClaims:['exp','iat','sub','email']})).payload;}catch{throw Error('AUTH');}
 if(claims.iat>Math.floor(Date.now()/1000)+30||claims.exp<=claims.iat)throw Error('AUTH');
 const email=String(claims.email).toLowerCase();if(!env.ADMIN_EMAILS.split(',').map(s=>s.trim().toLowerCase()).includes(email))throw Error('AUTH');
 const session=await sha(token),expires=new Date(claims.exp*1000).toISOString();
 const record=await env.DB.prepare('SELECT revoked FROM admin_sessions WHERE id=?').bind(session).first();if(record?.revoked)throw Error('AUTH');
 if(!record){
  const date=new Date().toISOString();
  await env.DB.batch([
   env.DB.prepare('INSERT INTO administrators(subject,email,created,last_login) VALUES(?,?,?,?) ON CONFLICT(subject) DO UPDATE SET last_login=excluded.last_login').bind(claims.sub,email,date,date),
   env.DB.prepare('INSERT OR IGNORE INTO admin_sessions(id,subject,expires) VALUES(?,?,?)').bind(session,claims.sub,expires),
   env.DB.prepare('INSERT INTO audit VALUES(?,?,?,?,?)').bind(crypto.randomUUID(),email,'admin.authenticated',claims.sub,date)
  ]);
 }
 return {subject:claims.sub,email,session};
}
export function requireSameOrigin(request,env){
 if(request.method!=='POST')return;
 if(localDevelopment(request,env)&&request.headers.has('authorization'))return;
 if(request.headers.get('origin')!==new URL(request.url).origin||!request.headers.get('content-type')?.startsWith('application/json'))throw Error('AUTH');
}
