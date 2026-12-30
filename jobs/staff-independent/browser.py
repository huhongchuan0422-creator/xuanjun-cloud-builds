from pathlib import Path
from playwright.sync_api import sync_playwright,expect
import json,hashlib,traceback
base=Path('jobs/saas-workspace-ui')
print('PIN',hashlib.sha256((base/'workspace.js').read_bytes()).hexdigest())
out=Path('evidence');out.mkdir()
records=[]
setup="""()=>{
const employee={id:'orchid',name:'核稿',role:'运营',enabled:true,revision:17,canChat:true,duties:'整理公开文本',budgetFen:3700,limitTokens:1500000,modelId:'short',users:['u'],rights:['r'],documents:[{name:'排版说明.pdf',id:'d',version:'7',status:'已索引',replaceable:true,removable:true}],memories:[{id:'memo',name:'排序',version:'4',source:'校对记录',text:'按章节编号',status:'待确认',confirmable:true}]}
window.dataQA={canManageEmployees:true,employees:[employee,{...employee,id:'second',name:'后备校对',canReceive:true},{...employee,id:'other',name:'无接收权',canReceive:false}],users:[{id:'u',name:'校对组'},{id:'u2',name:'编辑组'}],rights:[{id:'r',name:'读排版资料'},{id:'r2',name:'读校对表'}],models:[{id:'short',name:'核对模型',enabled:true},{id:'denied',name:'停用模型',enabled:false}],rooms:[{id:'q',revision:5,title:'本组会话',allowed:true,joined:6,actions:['invite'],members:[],candidates:[{kind:'human',name:'编辑甲'},{kind:'ai',name:'数字校对'}],messages:[{seq:1,text:'EARLY'},{seq:8,text:'VISIBLE',sources:[{visible:true,name:'公开参考',version:'7',location:'页四'},{visible:false,name:'HIDDEN'},{name:'UNSCOPED'}]}]},{id:'x',allowed:false,title:'FORBIDDEN'}]}
window.logQA=[]
window.replyQA='ok'
window.handlerQA=async(action,payload)=>{
 const data={...payload}
 if(data.file)data.file=data.file.name
 if(data.files)data.files=data.files.map(f=>f.name)
 logQA.push({action,data})
 if(replyQA==='hold')return new Promise(resolve=>{window.finishQA=resolve})
 if(replyQA==='deny')return {ok:false,message:'原操作未完成'}
 const v=structuredClone(dataQA),e=v.employees[0]
 if(action==='employee_edit')e.duties=data.duties
 if(action==='employee_access')Object.assign(e,{users:data.users,rights:data.rights})
 if(action==='employee_replace_document')e.documents[0].version='8'
 if(action==='employee_confirm_memory')Object.assign(e.memories[0],{status:'已确认',confirmable:false})
 if(action==='employee_disable')Object.assign(e,{enabled:false,transferCount:3})
 if(action==='employee_enable')e.enabled=true
 if(action==='employee_transfer')e.transferCount=0
 if(action==='employee_delete')v.employees.shift()
 if(action==='employee_create')v.employees.push({...e,id:'new',name:data.name})
 if(action==='invite')v.rooms[0].members.push({name:'外部校对',kind:'external',accepted:false})
 e.revision++
 window.dataQA=v
 return {ok:true,receiptId:'QA-'+logQA.length,view:v}
}
mountWorkspace(dataQA,handlerQA)
}"""
def btn(label):return p.get_by_role('button',name=label,exact=True)
def click(label):btn(label).first.click()
def shot(label):
    p.screenshot(path=str(out/f'{w}-{key}-{label}.png'),full_page=True)
    assert p.evaluate('document.documentElement.scrollWidth<=innerWidth+1'),label
def sent(action,**kw):
    tail=p.evaluate('logQA.at(-1)')
    assert tail['action']==action,tail
    for k,v in kw.items():assert tail['data'].get(k)==v,(k,tail)
def upload(name,idx=0):
    caption='更新资料' if idx else '选择文件'
    with p.expect_file_chooser() as event:p.get_by_text(caption,exact=True).click()
    assert event.value.is_multiple()==(idx==0)
    event.value.set_files(dict(name=name,mimeType='application/pdf',buffer=b'synthetic UI file'))
def create():
    click('数字员工管理')
    shot('list')
    click('创建数字员工')
    click('确认创建')
    assert p.inner_text('#error') and not p.evaluate('logQA.length')
    p.fill('#emp-name','编辑乙')
    click('运营')
    p.fill('#emp-duties','核对分段')
    assert not btn('停用模型').count()
    click('核对模型')
    upload('新说明.pdf')
    p.get_by_label('编辑组').check()
    p.get_by_label('读校对表').check()
    p.fill('#emp-cap','20.01')
    p.fill('#emp-quota','1.75')
    shot('form')
    click('确认创建')
    sent('employee_create',name='编辑乙',users=['u2'],rights=['r2'],modelId='short',budgetFen=2001,limitTokens=1750000,files=['新说明.pdf'])
    expect(p.locator('#view')).to_contain_text('编辑乙')
    click('编辑')
    p.fill('#emp-duties','按日期核对')
    p.evaluate("replyQA='deny'")
    click('保存修改')
    expect(p.locator('#emp-duties')).to_have_value('按日期核对')
    expect(p.locator('#error')).to_have_text('原操作未完成')
    shot('denied')
    p.evaluate("replyQA='ok'")
    click('保存修改')
    sent('employee_edit',id='orchid',duties='按日期核对')
    expect(p.locator('#view')).to_contain_text('按日期核对')
def docs():
    click('数字员工管理')
    click('知识库')
    click('上传资料')
    assert not p.evaluate('logQA.length')
    upload('新文件.pdf')
    shot('upload')
    click('上传资料')
    sent('employee_upload',id='orchid',revision=17,files=['新文件.pdf'])
    click('知识库')
    upload('替换.pdf',1)
    sent('employee_replace_document',id='orchid',recordId='d',version='7',file='替换.pdf')
    click('知识库')
    expect(p.locator('#view')).to_contain_text('8')
    shot('v8')
    click('移除资料')
    click('确认移除')
    sent('employee_remove_document',recordId='d',version='8')
    click('工作记忆')
    shot('memory')
    click('确认经验')
    sent('employee_confirm_memory',recordId='memo',version='4')
    click('工作记忆')
    expect(p.locator('#view')).to_contain_text('已确认')
    assert not btn('确认经验').count()
def permissions():
    click('数字员工管理')
    click('权限配置')
    p.get_by_label('校对组').uncheck()
    p.get_by_label('编辑组').check()
    p.get_by_label('读排版资料').uncheck()
    p.get_by_label('读校对表').check()
    shot('modify')
    click('保存修改')
    sent('employee_access',users=['u2'],rights=['r2'],id='orchid',revision=17)
    click('权限配置')
    expect(p.get_by_label('编辑组')).to_be_checked()
    expect(p.get_by_label('校对组')).not_to_be_checked()
    p.evaluate("replyQA='hold'")
    click('保存修改')
    p.evaluate("()=>{mountWorkspace({canManageEmployees:false,employees:[]},handlerQA);finishQA({ok:true,view:dataQA,receiptId:'late'})}")
    click('数字员工')
    assert not btn('数字员工管理').count() and '核稿' not in p.inner_text('#view')
    shot('revoked')
def lifecycle():
    click('数字员工管理')
    click('删除')
    assert not p.locator('#confirmDelete').count()
    click('先停用')
    click('确认停用')
    sent('employee_disable',id='orchid')
    click('恢复')
    click('确认恢复')
    sent('employee_enable',id='orchid')
    click('停用')
    click('确认停用')
    click('删除')
    assert not p.locator('#confirmDelete').count() and not btn('无接收权').count()
    click('后备校对')
    shot('transfer')
    click('确认移交')
    sent('employee_transfer',recipient='second',id='orchid')
    click('删除')
    n=p.evaluate('logQA.length')
    click('确认删除')
    assert p.evaluate('logQA.length')==n
    p.check('#confirmDelete')
    shot('confirm')
    click('确认删除')
    sent('employee_delete',id='orchid')
    assert '核稿' not in p.inner_text('#view')
def external():
    click('我的对话')
    assert 'FORBIDDEN' not in p.inner_text('#view')
    click('打开')
    body=p.inner_text('#view')
    assert all(v not in body for v in ['EARLY','HIDDEN','UNSCOPED'])
    assert all(v in body for v in ['VISIBLE','公开参考','页四'])
    shot('sources')
    click('邀请与权限')
    click('本企业成员')
    assert btn('编辑甲').count() and not btn('数字校对').count()
    click('外部专家')
    click('＋')
    p.get_by_label('外部邮箱1').fill('guest@example.invalid')
    p.get_by_label('外部邮箱2').fill('Guest@example.invalid')
    click('确认邀请')
    assert '重复' in p.inner_text('#error') and not p.evaluate('logQA.length')
    click('−')
    shot('external')
    click('确认邀请')
    sent('invite',kind='external',scope='room_after_join',id='q',emails=['guest@example.invalid'])
    click('邀请与权限')
    expect(p.locator('#view')).to_contain_text('待接受')
with sync_playwright() as pw:
    browser=pw.chromium.launch(channel='chrome')
    for w,h in [(1060,740),(390,844),(320,720)]:
        for fn in [create,docs,permissions,lifecycle,external]:
            key=fn.__name__
            p=browser.new_page(viewport=dict(width=w,height=h))
            p.set_default_timeout(3200)
            errors=[]
            p.on('pageerror',lambda e:errors.append(str(e)[:110]))
            p.route('**/*',lambda r:r.continue_() if r.request.url.startswith('file:') else r.abort())
            try:
                p.goto((base/'index.html').resolve().as_uri()+'#employee-admin')
                expect(btn('创建数字员工')).to_be_visible()
                p.evaluate(setup)
                fn()
                assert not errors,errors
                row=dict(width=w,case=key,passed=True)
            except Exception as e:
                p.screenshot(path=str(out/f'{w}-{key}-error.png'))
                row=dict(width=w,case=key,passed=False,error=str(e)[:240],js=errors)
                traceback.print_exc(limit=2)
            print('RESULT',json.dumps(row,ensure_ascii=False),flush=True)
            records.append(row)
            p.close()
            (out/'checks.json').write_text(json.dumps(records,ensure_ascii=False,indent=2),encoding='utf8')
    browser.close()
assert all(r['passed'] for r in records)
