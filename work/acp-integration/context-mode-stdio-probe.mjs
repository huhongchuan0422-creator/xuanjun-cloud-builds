import { spawn } from 'node:child_process'
import { createInterface } from 'node:readline'

const [command, ...args] = process.argv.slice(2)
if (!command) throw Error('CONTEXT_MODE_STDIO_COMMAND_REQUIRED')

const server = spawn(command, args, { stdio: ['pipe', 'pipe', 'pipe'], windowsHide: true })
const lines = createInterface({ input: server.stdout })
let diagnostics = ''
server.stderr.setEncoding('utf8')
server.stderr.on('data', chunk => { diagnostics = (diagnostics + chunk).slice(-1200) })
const pending = new Map()
function fail(error) {
  for (const { reject } of pending.values()) reject(error)
  pending.clear()
}
server.once('error', fail)
server.once('exit', () => fail(Error('CONTEXT_MODE_EXITED')))
server.stdin.on('error', fail)
lines.on('line', line => {
  let message
  try { message = JSON.parse(line) } catch { return }
  const request = pending.get(message.id)
  if (!request) return
  pending.delete(message.id)
  if (message.error) request.reject(Error('CONTEXT_MODE_RPC_ERROR'))
  else request.resolve(message.result)
})
function send(message) {
  server.stdin.write(JSON.stringify({ jsonrpc: '2.0', ...message }) + '\n')
}
function request(id, method, params = {}) {
  return new Promise((resolve, reject) => {
    pending.set(id, { resolve, reject })
    send({ id, method, params })
  })
}
const timer = setTimeout(() => fail(Error('CONTEXT_MODE_PROBE_TIMEOUT')), 10000)
try {
  const init = await request(1, 'initialize', { protocolVersion: '2024-11-05',
    capabilities: {}, clientInfo: { name: 'xuanjun-desktop-no-model-probe', version: '1' } })
  if (!init?.serverInfo || !/^context[- ]mode$/i.test(init.serverInfo.name)) {
    throw Error('CONTEXT_MODE_IDENTITY_MISMATCH')
  }
  send({ method: 'notifications/initialized' })
  const list = await request(2, 'tools/list')
  const count = list?.tools?.filter(tool => typeof tool.name === 'string' && tool.name.startsWith('ctx_')).length
  if (!count) throw Error('CONTEXT_MODE_TOOLS_MISSING')
  if (process.env.XJ_CONTEXT_ROUNDTRIP === '1') {
    const marker = 'xjprobe' + Date.now()
    const indexed = await request(3, 'tools/call', {name:'ctx_index',
      arguments:{source:'installer-test',content:marker+' verified checkpoint'}})
    if (indexed.isError) throw Error('CONTEXT_MODE_INDEX_FAILED '+indexed.content[0].text.slice(0,300))
    const found = await request(4, 'tools/call', {name:'ctx_search',
      arguments:{queries:[marker],source:'installer-test'}})
    if (found.isError || !found.content.some(item=>item.text?.includes('verified checkpoint')))
      throw Error('CONTEXT_MODE_READBACK_FAILED')
  }
  console.log(JSON.stringify({ server: init.serverInfo.name, version: init.serverInfo.version,
    contextTools: count, modelCalls: 0 }))
} catch (error) {
  if (diagnostics) console.error(diagnostics)
  throw error
} finally {
  clearTimeout(timer)
  lines.close()
  if (server.exitCode === null && server.signalCode === null) {
    const closed = new Promise(resolve => server.once('close',resolve))
    server.kill()
    await closed
  }
}
