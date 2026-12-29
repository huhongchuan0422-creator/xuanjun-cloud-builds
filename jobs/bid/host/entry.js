import {mountBid} from '../bid.js'

// Install in the authenticated workspace's mount slot. The host, not this
// feature, projects the catalog and owns revocation, session and project scope.
export const bidFeature = Object.freeze({id:'bid', area:'投标办理', name:'智能投标'})

async function post(path, data, {signal}) {
  const res = await fetch(new URL(path, location.origin), {
    method:'POST', mode:'same-origin', credentials:'same-origin',
    redirect:'error', cache:'no-store', signal,
    headers:{'Content-Type':'application/json', Accept:'application/json'},
    body:JSON.stringify(data)
  })
  if (!res.ok) {
    const error = new Error('投标服务暂不可用，请核对原记录')
    error.status = res.status
    try {
      const problem = await res.json()
      if (typeof problem.error === 'string') error.message = problem.error
      error.detail = problem.detail
    } catch {}
    throw error
  }
  return res.json()
}

export function withBid({mount, authorize, request = post, onDenied}) {
  return (view, scope, call, initial) => {
    if (scope.feature !== bidFeature.id) return mount(view, scope, call, initial)
    let screen, closed = false
    const pending = new Set()
    function dispose() {
      if (closed) return
      closed = true
      for (const c of pending) c.abort()
      pending.clear()
      try { screen?.dispose?.() } finally { view.replaceChildren() }
    }
    function deny() {
      if (closed) return
      dispose()
      ;(view.shadowRoot || view).textContent='授权已变化，请从工作区重新打开项目。'
      onDenied?.(scope)
    }
    function check() {
      if (!closed) {
        try { if (authorize(scope) === true) return } catch {}
        deny()
      }
      throw new DOMException('请重新打开已授权的项目','AbortError')
    }
    async function bridge(action, data = {}, {signal} = {}) {
      check()
      if (typeof action !== 'string' || !/^[A-Za-z][A-Za-z0-9_.-]{0,63}$/.test(action))
        throw new TypeError('未知的投标操作')
      const c = new AbortController()
      const abort = () => c.abort()
      if (signal?.aborted) abort()
      signal?.addEventListener('abort',abort,{once:true})
      pending.add(c)
      try {
        if (c.signal.aborted) throw new DOMException('已取消','AbortError')
        const result = await request('/api/bid/' + action, data, {signal:c.signal})
        if (c.signal.aborted) throw new DOMException('已取消','AbortError')
        check()
        if (action === 'context' && (result?.project !== scope.project ||
            String(result?.version) !== scope.version)) {
          deny()
          throw new DOMException('授权已变化','AbortError')
        }
        return result
      } catch (e) {
        if (!c.signal.aborted && [401,403].includes(e?.status)) deny()
        throw e
      } finally {
        signal?.removeEventListener('abort', abort)
        pending.delete(c)
      }
    }
    check()
    try {
      screen = mountBid(view,scope,call,initial,bridge)
      if (!screen || typeof screen.then === 'function') throw new TypeError('需同步挂载投标视图')
      // No personal data, file contents or prices in the router's text cache.
      return {dispose}
    } catch (e) { dispose(); throw e }
  }
}
