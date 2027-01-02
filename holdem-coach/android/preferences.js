(()=>{
  window.addEventListener('message',async event=>{
    const port=event.ports[0]
    if(!port)return
    const send=(state,result)=>port.postMessage(JSON.stringify({state,result}))
    const require=(ok,reason='invalid')=>{if(!ok)throw Error(reason)}
    const id=s=>typeof s==='string'&&/^[a-f0-9]{64}$/.test(s)
    const label=s=>typeof s==='string'&&s.trim()&&[...s].length<=96&&!/[\u0000-\u001f\u007f\u202a-\u202e\u2066-\u2069]/.test(s)
    try{
      const {uid,body}=JSON.parse(event.data)
      const {capability,change}=body
      require(body.kind==='preferences'&&typeof uid==='string'&&uid&&['chat','speech','backup'].includes(capability))
      const backup=capability==='backup'
      if(change!==undefined)require(change&&change.confirmed===true&&id(change.stamp)&&(change.choice===null||id(change.choice)))
      const request=async(data,csrf)=>{
        const headers=data?{'X-Desktop-Account':uid,'X-CSRF-Token':csrf,'Content-Type':'application/json'}:{'X-XJ-Settings':'1'}
        const response=await fetch('/customer/center/api/workspace',{mode:'same-origin',credentials:'same-origin',cache:'no-store',redirect:'error',headers,...(data?{method:'POST',body:JSON.stringify(data)}:{})})
        require(response.ok,[401,403].includes(response.status)?'denied':response.status===409?'changed':'offline')
        const view=await response.json()
        require(view.user_id===uid&&Array.isArray(view.projects),'denied')
        const current=view.projects.filter(p=>p.id==='holdem-coach')
        require(current.length===1&&id(current[0].draft_scope)&&Number.isSafeInteger(current[0].revision)&&current[0].revision>0,'denied')
        const rows=(view.settings||[]).filter(s=>s.capability===capability&&s.group===(backup?'backup':'models'))
        require(rows.length===1,'unavailable')
        const row=rows[0], projects=new Map(view.projects.map(p=>[p.id,p]))
        require(projects.size===view.projects.length&&Array.isArray(row.uses)&&row.uses.some(s=>s.project==='holdem-coach'),'unavailable')
        const scope=row.uses.map(s=>{
          const p=projects.get(s.project)
          require(p&&String(p.revision)===String(s.revision)&&id(p.draft_scope),'denied')
          require(Number.isSafeInteger(s.configured)&&Number.isSafeInteger(s.required)&&s.required>0&&s.configured>=0&&s.configured<=s.required)
          return p.draft_scope
        }).sort()
        require(new Set(scope).size===scope.length)
        const choices=(row.choices||[]).map(c=>{
          require(id(c.id)&&label(c.label)&&(!backup||!/[\/\\:@]/.test(c.label)))
          return {id:c.id,label:c.label}
        })
        require(choices.length<=100&&new Set(choices.map(c=>c.id)).size===choices.length)
        require(new Set(choices.map(c=>c.label)).size===choices.length)
        const selected=row.selected??null,overridden=row.overridden===true
        require(selected===null||overridden&&choices.some(c=>c.id===selected))
        require(!(choices.length||overridden)||id(row.stamp))
        const own=row.uses.find(s=>s.project==='holdem-coach')
        const result={capability,stamp:row.stamp||'',selected,overridden,choices,configured:own.configured,required:own.required,
          projects:row.uses.map(s=>{const name=projects.get(s.project).title;return label(name)?name:'授权项目'})}
        return {result,token:view.csrf,scope:JSON.stringify(scope)}
      }
      const before=await request()
      if(!change){send('ok',before.result);return}
      const {stamp,choice}=change
      require(typeof before.token==='string'&&before.token.length>0,'denied')
      require(stamp===before.result.stamp,'changed')
      require(choice===null?before.result.overridden:before.result.choices.some(c=>c.id===choice))
      const saved=await request({capability,stamp,choice,...(backup?{confirmed:true}:{})},before.token)
      require(before.scope===saved.scope,'changed')
      const after=await request()
      require(after.scope===before.scope&&after.result.selected===choice&&after.result.overridden===(choice!==null),'changed')
      send('ok',after.result)
    }catch(e){send(['denied','changed','invalid','unavailable'].includes(e.message)?e.message:'offline')}
  },{once:true})
  return true
})()