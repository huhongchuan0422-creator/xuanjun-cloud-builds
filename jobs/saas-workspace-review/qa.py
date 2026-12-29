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
  p.goto(f.as_uri()+'#employees');hit('单独对话')
  def say(t):
   p.fill('#message',t);hit('发送')
  def change(add):
   hit('管理权限');p.get_by_label('林经理').set_checked(add);hit('核对邀请');p.check('#grant');hit('确认并进入')
   if add:hit('受邀人视角');hit('接受邀请')
  say('私下沟通甲');change(True);say('参会消息乙')
  hit('查看成员视角');eq('参会消息乙' in body() and '私下沟通甲' not in body());hit('返回管理视角')
  change(False);hit('查看成员视角');eq('无权查看' in body() and '参会消息乙' not in body());hit('返回管理视角')
  say('离群消息丙');change(True);hit('查看成员视角');eq('暂无新消息' in body() and '消息丙' not in body() and '消息乙' not in body())
  hit('返回管理视角');say('新消息丁');hit('查看成员视角')
  eq('新消息丁' in body() and '消息丙' not in body() and '消息乙' not in body())
  hit('返回管理视角');eq(all(t in body() for t in ['参会消息乙','离群消息丙','新消息丁']))
  print('HISTORY_OK',w);p.close()
 b.close()
