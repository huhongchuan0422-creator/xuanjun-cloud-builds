import {createServer} from 'node:http'
import {createHash,randomUUID} from 'node:crypto'
import {readFileSync,readdirSync,mkdirSync,existsSync} from 'node:fs'
import {join,resolve,extname,dirname} from 'node:path'
import {homedir} from 'node:os'
import {fileURLToPath} from 'node:url'
import {database,fail} from './store.mjs'
import {createXjServices} from './xj-services.mjs'
const root=dirname(fileURLToPath(import.meta.url))
const mime={'.mjs':'text/javascript','.js':'text/javascript','.css':'text/css','.html':'text/html','.png':'image/png','.svg':'image/svg+xml','.json':'application/json','.webmanifest':'application/manifest+json'}
function assets(){
 const map=new Map()
 function add(route,file){
  const data=readFileSync(file),type=mime[extname(file)]
  if(type)map.set(route,{data,type,sha:createHash('sha256').update(data).digest('hex')})
 }
 for(const name of readdirSync(join(root,'public')))if(mime[extname(name)])add('/'+name,join(root,'public',name))
 for(const name of ['account-workspace.css','account-workspace.js','project-router.js','navigation.json','core.js'])add('/xj3/'+name,join(root,'../shared-modules/xj3',name))
 add('/brand.png',join(root,'../shared-modules/brand/xuanjun-ai-xin.png'))
 const legalFile=join(root,'../outputs/app-review-shared/legal.js')
 if(existsSync(legalFile)){
  const data=Buffer.from(JSON.stringify(JSON.parse(readFileSync(legalFile,'utf8').split('})(').at(-1).trim().replace(/\);$/,''))))
  map.set('/legal.json',{data,type:'application/json',sha:createHash('sha256').update(data).digest('hex')})
 }
 // The browser compares worker bytes on update. Bind those bytes to every
 // public release without making the worker's own digest self-referential.
 const files=Object.fromEntries(Array.from(map,([k,v])=>[k,v.sha]).filter(([k])=>k!=='/sw.js'))
 const version=createHash('sha256').update(JSON.stringify(files)).digest('hex')
 const worker=map.get('/sw.js')
 if(worker)worker.data=Buffer.concat([Buffer.from('const XJ_RELEASE='+JSON.stringify(version)+';\n'),worker.data])
 return {map,files,version}
}
async function read(req){
 const parts=[];let n=0
 for await(const part of req){n+=part.length;if(n>6000000)fail(413,'文件过大，请按场次拆分');parts.push(part)}
 try{const data=JSON.parse(Buffer.concat(parts).toString('utf8'));if(data&&typeof data==='object'&&!Array.isArray(data))return data}catch{}
 fail(400,'请求格式有误')
}
function publicIdentity({tenant,user,sessionRef,grantVersion,localTest}){return {tenant,user,sessionRef,grantVersion,localTest}}
export function makeServer({file=':memory:',authenticate,logout,local=false,origin,mountPath="",peerDirectory,xj=createXjServices()}={}){
 if(!local&&(!authenticate||!logout||!origin?.startsWith('https://')))throw Error('必须接入宿主身份及 HTTPS 站点')
 const db=database(file),tokens=new Map(),clients=new Set()
 let peers
 const localAuth=req=>tokens.get(req.headers.cookie?.match(/(?:^|; )hc=([\w-]+)/)?.[1])
 const check=async req=>{
  const a=local?localAuth(req):await authenticate(req,'holdem-coach')
  if(!a?.tenant||!a.user||!a.sessionRef||!a.grantVersion||a.revoked||a.project!=='holdem-coach')fail(401,'已退出或项目权限已失效')
  return a
 }
 const server=createServer(async(req,res)=>{
  res.setHeader('Cache-Control','private,no-store')
  res.setHeader('X-Content-Type-Options','nosniff')
  res.setHeader('Referrer-Policy','no-referrer')
  res.setHeader('Content-Security-Policy',"default-src 'self'; style-src 'self' 'unsafe-inline'; img-src 'self' data: blob:; frame-ancestors 'none'; object-src 'none'; base-uri 'none'; form-action 'self'")
  function send(status,data,type='application/json'){
   res.writeHead(status,{'Content-Type':type+'; charset=utf-8'});res.end(Buffer.isBuffer(data)?data:JSON.stringify(data))
  }
  try{
   const expected=local?'http://127.0.0.1:'+server.address().port:origin
   if(local&&(req.socket.remoteAddress!=='127.0.0.1'||req.headers.host!==new URL(expected).host))fail(403,'仅限本机测试')
   if(req.headers.origin&&req.headers.origin!==expected||req.headers['sec-fetch-site']==='cross-site')fail(403,'来源无效')
   const url=new URL(req.url,expected)
   if(url.origin!==expected||!url.pathname.startsWith(mountPath+'/'))fail(404,'资源不存在')
   const path=url.pathname.slice(mountPath.length)
   const post=req.method==='POST'
   if(!post&&req.method!=='GET')fail(405,'方法不支持')
   if(!post&&!path.startsWith('/api/')){
    const {map,files,version}=assets()
    if(path==='/version.json')return send(200,{version,files})
    const asset=map.get(path==='/'?'/index.html':path)
    if(!asset)fail(404,'资源不存在')
    if(local&&(path==='/'||path==='/index.html')&&!localAuth(req)){
     const id=randomUUID()
     tokens.set(id,{tenant:'development',user:'local-coach-tester',sessionRef:randomUUID(),project:'holdem-coach',grantVersion:'test-1',localTest:true})
     res.setHeader('Set-Cookie','hc='+id+'; HttpOnly; SameSite=Strict; Path=/')
    }
    return send(200,asset.data,asset.type)
   }
   if(!path.startsWith('/api/')||req.headers['x-coach']!=='1'||post&&(!req.headers['content-type']?.startsWith('application/json')||req.headers.origin!==expected))fail(403,'需要同源工作区')
   const op=path.slice(5)
   const before=await check(req)
   const b=post?await read(req):Object.fromEntries(url.searchParams)
   const session=await check(req)
   const binding=JSON.stringify(publicIdentity(session))
   if(binding!==JSON.stringify(publicIdentity(before))||op!=='session'&&req.headers['x-session']!==encodeURIComponent(binding))fail(401,'授权已变更')
   if(op==='session'&&!post)return send(200,publicIdentity(session))
   if(session.readOnly&&post&&op!=='logout')fail(403,'此角色仅可查阅个人牌谱')
   if(op==='logout'&&post){
    if(local){for(const [id,t] of tokens)if(t===session)tokens.delete(id);res.setHeader('Set-Cookie','hc=; Max-Age=0; Path=/; HttpOnly; SameSite=Strict')}
    else await logout(req)
    peers?.disconnect(session)
    for(const c of clients)if(c.binding===binding)c.end()
    return send(200,{ok:true})
   }
   if(op==='watch'&&!post){
    res.writeHead(200,{'Content-Type':'text/event-stream','X-Accel-Buffering':'no'});res.write(': connected\n\n')
    const c={binding,end:()=>res.end('data: revoked\n\n')};clients.add(c)
    const timer=setInterval(async()=>{try{if(binding!==JSON.stringify(publicIdentity(await check(req))))c.end();else res.write(': ok\n\n')}catch{c.end()}},15000)
    res.on('close',()=>{clearInterval(timer);clients.delete(c)});return
   }
   if(op==='peer'&&post){
    if(!peerDirectory)fail(503,'当前工作区未连接个人会话服务')
    const {createPeerService}=await import('./peer-service.mjs')
    peers??=createPeerService(peerDirectory)
    const result=await peers(session,b)
    if(binding!==JSON.stringify(publicIdentity(await check(req))))fail(401,'授权已变更')
    return send(200,result)
   }
   if(op.startsWith('xj/')){
    const result=await xj({path:op,method:req.method,body:b,session})
    if(binding!==JSON.stringify(publicIdentity(await check(req))))fail(401,'授权已变更')
    return send(200,result)
   }
   send(200,db.request(session,op,b,post))
  }catch(e){
   if(res.headersSent)return res.end()
   const status=Number.isInteger(e.status)&&e.status>=400&&e.status<600?e.status:500
   send(status,{error:status===500?'操作未完成，数据未提交':e.message})
  }
 })
 server.on('close',()=>{peers?.close();db.close()})
 return server
}
if(resolve(process.argv[1]||'')===fileURLToPath(import.meta.url)){
 const dir=join(homedir(),'.xuanjun','holdem-coach-test');mkdirSync(dir,{recursive:true})
 const port=Number(process.env.COACH_PORT||18746)
 makeServer({local:true,file:join(dir,'test.sqlite')}).listen(port,'127.0.0.1',()=>console.log('德州私教 · 隔离测试 http://127.0.0.1:'+port+'/'))
}
