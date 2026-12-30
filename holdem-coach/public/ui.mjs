import {amount as n,streets,moves} from './stats.mjs'
export const esc=v=>String(v??'').replace(/[&<>"']/g,c=>({'&':'&amp;','<':'&lt;','>':'&gt;','"':'&quot;',"'":'&#39;'}[c]))
export const card=c=>/^[2-9TJQKA][shdc]$/.test(c)?'<span class="card '+('hd'.includes(c[1])?'red':'')+'">'+(c[0]==='T'?'10':c[0])+'<b>'+({s:'♠',c:'♣',h:'♥',d:'♦'}[c[1]])+'</b></span>':'<span class="card covered" aria-label="未知牌"></span>'
export const cards=(cs=[])=>'<span class="cards">'+cs.map(card).join('')+'</span>'
export const btn=(key,text,style='link',arg='')=>'<button type="button" data-do="'+key+'" data-arg="'+esc(arg)+'" class="'+style+'">'+text+'</button>'
export const title=(text,back='library',action='')=>'<div class="titlebar">'+btn(back,'←','back')+'<strong>'+esc(text)+'</strong>'+action+'</div>'
export const row=(a,b)=>'<div class="row"><span>'+a+'</span><strong>'+b+'</strong></div>'
export const badge=(v,cls='')=>'<small class="badge '+cls+'">'+esc(v)+'</small>'
export const box=s=>'<section class="sheet">'+s+'</section>'
export const note=s=>'<p class="muted">'+s+'</p>'
export const field=(label,k,val='',desc='',type='text')=>'<label>'+label+'<input name="'+k+'" type="'+type+'" value="'+esc(val)+'" placeholder="'+esc(desc)+'"></label>'
export function select(label,k,values,value,empty='全部'){
 return '<label>'+label+'<select name="'+k+'">'+Object.entries({'':empty,...values}).map(([id,v])=>'<option value="'+esc(id)+'" '+(value===id?'selected':'')+'>'+esc(v)+'</option>').join('')+'</select></label>'
}
export const board=(h,f)=>'<div class="board"><div>我 · '+esc(h.position)+cards(h.cards)+'</div><div>公共牌 · '+esc(streets[f.street])+cards(f.board)+'</div></div>'
export const actionText=f=>(f.actor!=null?'座位 '+esc(f.actor)+'  ':'')+esc(moves[f.action]||f.action)+(f.amount>0?' '+n(f.amount)+' BB':'')


export function table(h,f,d){
 const ps=f.players.slice().sort((a,b)=>a.seat-b.seat),me=ps.findIndex(p=>p.seat===h.heroSeat)
 const seats=ps.map((p,i)=>{
  const j=(i-me+ps.length)%ps.length,a=j/ps.length*2*Math.PI
  const [x,y]=ps.length===6?[[50,91],[11,76],[11,24],[50,8],[89,24],[89,76]][j]:[50-Math.sin(a)*39,50+Math.cos(a)*41]
  const self=j===0
  const pos=esc(p.position||'#'+p.seat)
  const info=p.folded?'弃牌':p.allIn?'全下':n(p.stack)+' BB'
  return `<div class="chair${self?' mine':''}${p.folded?' folded':''}${p.seat===f.next?' acting':''}" style="left:${x}%;top:${y}%">
  ${!p.folded?cards(self?h.cards:p.cards?.length?p.cards:['?','?']):''}<div><b>${self?'我 · ':''}${pos}</b><small>${info}</small></div>${pos==='BTN'?'<i>D</i>':''}</div>`
 }).join('')
 return `<div class="oval${ps.length>6?' full':''}"><section class="baize"><div class="pot"><span class="stack"></span>底池 <b>${n(f.pot)}</b> BB</div><div class="community">${cards(f.board)}${'<span class="slot"></span>'.repeat(5-f.board.length)}</div><div class="spot">${d?'轮到我　·　'+(d.toCall?'需跟 '+n(d.toCall)+' BB':'可以过牌'):f.street==='showdown'?'摊牌结算':esc(streets[f.street])}</div></section>${seats}</div>`
}
