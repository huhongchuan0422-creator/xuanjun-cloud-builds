// The server prefixes this worker with the exact release digest. An update
// never takes over an open hand, a pending import, or a training session.
const base=new URL(self.registration.scope).pathname.replace(/\/$/,'')
const prefix='hc-shell-v2-'+encodeURIComponent(base)+'-'
const key=prefix+XJ_RELEASE
const meta='hc-coach-activation'+encodeURIComponent(base)
const marker='/.verified'
let files
const sha=async bytes=>Array.from(new Uint8Array(await crypto.subtle.digest('SHA-256',bytes)),n=>n.toString(16).padStart(2,'0')).join('')
async function request(path){
 const r=await fetch(base+path,{cache:'no-store',redirect:'error',credentials:'omit'})
 if(!r.ok||r.redirected||r.type==='opaque')throw Error('更新下载中断')
 return r
}
async function manifest(r){
 if(!r)throw Error('本版本清单缺失')
 const release=await r.json()
 if(release.version!==XJ_RELEASE||!release.files?.['/index.html']||
    await sha(new TextEncoder().encode(JSON.stringify(release.files)))!==XJ_RELEASE)throw Error('清单版本不一致')
 for(const path of Object.keys(release.files)){
  if(!/^\/(?:xj3\/)?[\w.-]+\.(?:js|mjs|css|html|webmanifest|svg|png|json)$/.test(path)||
     ['/sw.js','/version.json'].includes(path))throw Error('清单包含非静态资源')
 }
 return release.files
}
async function verified(r,hash){
 return r?.ok && await sha(await r.clone().arrayBuffer())===hash
}
async function complete(cache){
 try{
  const items=await manifest(await cache.match(marker))
  for(const [path,hash] of Object.entries(items))if(!await verified(await cache.match(path),hash))return false
  files=items
  return true
 }catch{return false}
}
async function install(){
 const target=await caches.open(key)
 // A republished previous release can reuse its retained verified cache.
 if(await complete(target))return
 const fresh=await manifest(await request('/version.json'))
 const ready=await Promise.all(Object.entries(fresh).map(async([path,hash])=>{
  const response=await request(path)
  if(!await verified(response,hash))throw Error('更新验包不一致')
  return [path,response]
 }))
 // The marker is committed last. Never treat an interrupted cache as installed.
 await target.delete(marker)
 for(const [path,response] of ready)await target.put(path,response)
 await target.put(marker,new Response(JSON.stringify({version:XJ_RELEASE,files:fresh})))
 files=fresh
}
self.addEventListener('install',event=>event.waitUntil(install()))
// Use the browser's normal waiting lifecycle, without skipWaiting or clients.claim.
// Retain precisely the previously active release, not the most recently staged one.
self.addEventListener('activate',event=>event.waitUntil((async()=>{
 const status=await caches.open(meta)
 const last=await (await status.match('/active'))?.text()
 const prior=last===key?await (await status.match('/previous'))?.text():last
 if(prior)await status.put('/previous',new Response(prior))
 await status.put('/active',new Response(key))
 for(const name of await caches.keys()){
  if(name.startsWith('hc-shell-')&&name!==key&&name!==prior)await caches.delete(name)
 }
})()))
async function asset(path){
 const cache=await caches.open(key)
 try{
  files??=await manifest(await cache.match(marker))
  const hash=files[path]
  if(!hash)return new Response('当前版本无此资源',{status:404})
  const hit=await cache.match(path)
  if(await verified(hit,hash))return hit
  // Eviction recovery may fetch only bytes belonging to this exact version.
  const fresh=await request(path)
  if(!await verified(fresh,hash))throw Error('版本不符')
  await cache.put(path,fresh.clone())
  return fresh
 }catch{return new Response('当前版本资源暂不可用，请联网后重试。',{status:503})}
}
self.addEventListener('fetch',event=>{
 const {request:r}=event,url=new URL(r.url)
 if(!url.pathname.startsWith(base+'/'))return
 const local=url.pathname.slice(base.length)
 if(r.method!=='GET'||url.origin!==location.origin||local.startsWith('/api/')||
    ['/sw.js','/version.json'].includes(local))return
 const path=local==='/'?'/index.html':local
 if(!/\.(?:js|mjs|css|html|webmanifest|svg|png|json)$/.test(path))return
 // Local development sets a test-only HttpOnly session cookie on navigation.
 // Revisit the local entry point for its cookie, never mix its bytes into this release.
 if(path==='/index.html'&&url.hostname==='127.0.0.1'&&r.mode==='navigate'){
  event.waitUntil(fetch(r,{cache:'no-store'}).catch(()=>{}))
 }
 event.respondWith(asset(path))
})

