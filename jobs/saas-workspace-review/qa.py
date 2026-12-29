from playwright.sync_api import sync_playwright
from pathlib import Path
from hashlib import sha256
f=Path(__file__).with_name("index.html").resolve()
print("PAGE",sha256(f.read_bytes()).hexdigest())
with sync_playwright() as pw:
 b=pw.chromium.launch(channel="chrome")
 for w in (390,1366,320):
  p=b.new_page(viewport={'width':w,'height':720})
  p.set_default_timeout(4500)
  p.goto(f.as_uri()+"#tasks")
  def hit(t):
   p.get_by_role("button",name=t,exact=True).first.click()
  def body():return p.inner_text('body')
  def eq(cond):
   assert cond,body()[:420]
   assert p.evaluate("document.documentElement.scrollWidth<=innerWidth")
  hit('发布任务');p.fill('#jobtitle','用量核查');p.fill('#detail','列两项')
  hit('核对发布内容');hit('确认发布');hit('我的协作');hit('查看进度')
  hit('撤回并释放预算');eq('撤回并释放预算' not in body() and '已释放' in body())
  hit('找任务');hit('查看任务');hit('核对价格与用量');p.check('#consent');hit('确认接入')
  hit('填写成果');p.fill('#out','两项交付');hit('提交成果');eq('确认验收' not in body())
  hit('找任务');eq('已接取' in body())
  print('SUPPLIER_OK',w)
  hit('找 Token');hit('选择模型');p.fill('textarea','报价校验');hit('核对价格与用量');p.check('#consent');hit('确认接入')
  for i in (1,2):
   hit('模拟供应方交付');p.fill('#out','交付'+str(i));hit('提交成果')
   if i==1:hit('退回修改')
  eq('交付1' in body() and '交付2' in body());hit('确认验收');eq('已释放' in body())
  print('BUYER_OK',w)
  p.goto(f.as_uri()+'#employees');hit('单独对话');p.fill('#message','私聊甲');hit('发送')
  hit('邀请成员');p.get_by_label('销售 AI').check();p.get_by_label('林经理').check();p.locator('input[type=number]').fill('2')
  def confirm():
   hit('核对邀请');p.check('#grant');hit('确认并进入')
  confirm();eq('私聊甲' not in body() and '待接受' in body())
  hit('受邀人视角');hit('拒绝');eq('已拒绝' in body())
  for i in (0,1):
   hit('邀请成员');p.get_by_label('林经理').check();confirm()
   if i==0:hit('撤销邀请');eq('已撤销' in body())
  hit('受邀人视角');hit('接受邀请');hit('@销售');p.fill('#message','核对');hit('发送')
  eq(body().count('示例回复')==2)
  p.fill('#message','再发');hit('发送');eq('额度不足' in body())
  hit('管理权限');p.get_by_label('林经理').uncheck();p.get_by_label('销售 AI').uncheck();confirm()
  eq('已移除' in body() and '2 / 2' in body())
  print('INVITE_OK',w)
  p.close()
 b.close()
