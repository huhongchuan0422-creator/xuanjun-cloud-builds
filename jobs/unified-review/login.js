function generalLogin(root, enter, go, step) {
  const nav = (items) => items.map(([id, key, name]) =>
    '<button data-p="'+id+'">'+(key==='apps'?'':icon(key))+name+'</button>').join('');
  root.innerHTML = `<style>
  .u-auth{height:100dvh;overflow:auto;background:#f3f7ff;color:#112747;font:13px/1.5 "Microsoft YaHei",sans-serif;display:grid;grid-template:60px minmax(0,1fr)/220px minmax(0,1fr)}
  .u-head{grid-column:1/-1;display:flex;align-items:center;gap:12px;padding:0 16px 0 34px;background:white}
  .u-head img{width:82px;margin-right:auto}
  .u-auth button:not(.u-rail button){color:#1452a5;border-radius:0;font-size:13px}
  .u-head .u-gift{background:linear-gradient(120deg,#ff931c,#dd2516);border-radius:15px;color:white;font-weight:600;font-size:14px;line-height:20px;padding:5px 20px;gap:12px}
  .u-gift svg{width:36px;height:36px;stroke:#ffdc7d}
  .u-rail{font:14px/1.55 "Microsoft YaHei UI","Microsoft YaHei",system-ui,sans-serif;color:#163456}
  .u-rail b{margin:17px 8px}.u-rail span{margin:4px auto auto 4px;color:#526783;padding-bottom:25px}
  .u-work{overflow:auto;padding:20px 30px;display:flex;flex-direction:column}
  @media(min-width:761px){.u-work:before{content:"";flex:1;min-height:36px}.u-work .u-box{width:100%;max-width:1100px;margin:0 auto}.u-work .u-legal{flex:1;align-items:end;min-height:36px}}
  .u-box{display:grid;grid-template-columns:44% 1fr;border:1px solid #d8e6fa;border-radius:20px;overflow:hidden;background:white;min-height:382px;flex:none;margin-bottom:22px}
  .u-art{position:relative;background:linear-gradient(#fff 17%,#c9e1ff);padding:12px 22px;overflow:hidden}
  .u-brand{width:42%;max-width:165px}
  .u-brand img{width:100%;display:block;mix-blend-mode:multiply}
  .u-brand div{text-align:justify;text-align-last:justify;font-size:18px;font-weight:700;margin:2px 6%}
  .u-letter{position:absolute;bottom:2%;width:85%;height:60%;left:7.5%;object-fit:contain}
  .u-form{align-self:center;justify-self:center;width:min(308px,90%);display:flex;flex-direction:column}
  .u-form form,.u-form form label{display:grid;gap:8px}@media(min-width:761px){
  .u-auth .u-form button:is(.primary,[data-reset-back]){width:100%;min-height:38px;height:auto;line-height:1.5;white-space:normal;padding:8px 14px;box-sizing:border-box}
  .u-auth .u-form button.primary{background:#2056db;color:#fff}
  .u-auth .u-form button[data-reset-back]{background:#fff;color:#1452a5;border:1px solid #98b8e3}
  .u-auth .u-form button[data-reset-back]:hover{background:#edf5ff}
  }.u-form small{margin-top:10px;color:#526783}
  .u-form h1{font-size:20px;margin:0 4px 7px}
  .u-form label{color:#526783;margin:0 4px 4px}
  .u-form input{height:35px;border-radius:0;border-color:#a6aeba;padding:6px;margin-bottom:6px}
  .u-form input::placeholder{color:transparent}
  .u-form #login{order:1;background:#2056db;color:white;margin:26px 4px 8px;min-height:34px}
  .u-links{order:2;display:flex;gap:8px;justify-content:center}
  .u-links button,.u-head button[data-focus]{border:1px solid #d6e4fa;padding:8px 14px}
  .u-legal{margin-top:auto;display:flex;justify-content:center;gap:18px;padding:6px 0}
  .u-legal a{color:#1452a5;font:13px/24px system-ui}
  .u-phone{display:none}
  @media(max-width:760px){
    .u-auth,.u-work,.u-box{display:block;padding:0;border:none;border-radius:0;background:#f3f7ff;margin:0;container-type:inline-size}
    .u-auth{padding-bottom:24px}.u-head,.u-rail,.u-work>h1,.u-links [data-account=forgot]{display:none}
    .u-art{height:clamp(150px,28svh,284px);display:flex;align-items:center;justify-content:center;background:linear-gradient(174deg,#fff 12%,#e0eeff 66%,#f3f7ff);padding:0}
    .u-brand{max-width:190px}.u-brand div{margin:6px 6.3% 0 7.1%;font-size:clamp(16px,4.65cqw,21px);font-weight:600}
    .u-letter{position:static;width:49%;height:auto;max-width:270px;margin-top:8%}
    .u-form{width:auto;justify-self:stretch;margin:26px 16px 0;padding:clamp(16px,5.7cqw,24px);border-radius:18px;border:1px solid #d8e6fa;background:linear-gradient(#f7faff,#fff);box-shadow:0 14px 36px #1a4a9510}
    .u-phone{display:block}.u-form h1{font-size:25px;margin:6px 0 9px}.u-form p{font-size:13px;color:#526783;margin-bottom:23px}
    .u-form label{font-size:14px;font-weight:600;margin:0 0 8px;color:#112747}
    .u-form input{font-size:15px;height:49px;border-radius:10px;padding:12px;border-color:#cadbf0;margin:0}
    .u-form input::placeholder{color:#757575}.u-form input[type=email]{margin-bottom:17px}
    .u-secret{position:relative}.u-secret input{padding-right:46px}
    .u-secret button{position:absolute;right:1px;top:1px;height:47px;width:46px;background:transparent}
    .u-secret svg{stroke:#587296}
    .u-form [data-account]{color:#1759d2;font-size:14px;font-weight:600;border:none;padding:0;min-height:0}
    .u-form button.u-phone[data-account]{text-align:right;padding:9px 0 20px}
    .u-form #login{margin:0;height:50px;border-radius:10px;font-size:16px;font-weight:600}
    .u-links{margin:23px 0 6px;font-size:14px;color:#53647e;gap:4px}
    .u-legal{order:3}
  }</style>
  <div class="u-auth">
    <div class="u-head"><img src="${logo}" alt="玄钧AI新">
      ${packCard('data-p="p8"')}
      <button data-p="p6">钱包</button><button data-p="p20">我的权益</button><button data-focus>登录</button><button data-p="p9">简体中文</button>
    </div>
    <aside class="u-rail side">${nav([['p3','home','工作台'],['p4','center','调度中心'],['p13','tasks','任务协作'],['p14','ops','经营助手'],['p15','shop','SaaS超市'],['p17','apps','我的应用']])}
      <b>我的项目</b><span>登录后按授权显示</span>
      ${nav([['p22','settings','个性化服务'],['p7','share','共建共享'],['p21','settings','设置']])}
    </aside>
    <div class="u-work"><div class="u-box">
      <div class="u-art"><div class="u-brand"><img src="${logo}" alt="玄钧AI新"><div>连接你的未来</div></div>
        <img class="u-letter" src="../../work/acp-integration/family/shared-modules/xj3/windows/login-letter.png" alt=""></div>
      <div class="u-form">
        <h1>登录</h1><p class="u-phone">使用邮箱登录，继续你的工作。</p>
        <label for="u-mail">邮箱</label><input id="u-mail" type="email" autocomplete="off" placeholder="请输入邮箱地址">
        <label for="u-pass">密码</label><div class="u-secret"><input id="u-pass" type="password" autocomplete="new-password" placeholder="请输入密码，至少 8 位"><button class="u-phone" aria-label="显示密码" aria-pressed="false"><svg viewBox="0 0 24 24"><path d="M2 12Q12 -3 22 12Q12 27 2 12Z"/><circle cx="12" cy="12" r="3"/></svg></button></div>
        <button class="u-phone" data-account="forgot">忘记密码？</button>
        <div role="alert" style="color:#b2252c"></div><button id="login">登录</button>
        <div class="u-links"><span class="u-phone">还没有账号？</span><button data-account="register">注册账号</button><button data-account="forgot">忘记密码</button></div>
      </div></div>
      <div class="u-legal"><a target="_blank" rel="noopener noreferrer" href="https://xuanjunai.xin/zh-cn/terms">用户协议</a><a target="_blank" rel="noopener noreferrer" href="https://xuanjunai.xin/zh-cn/privacy">隐私政策</a></div>
    </div>
  </div>`;
  const panel=root.querySelector('.u-auth'), secret=panel.querySelector('#u-pass');
  const letter=panel.querySelector('.u-letter');
  letter.onerror=()=>{
    letter.outerHTML='<svg class="u-letter" viewBox="0 0 300 185" style="stroke:none" aria-hidden="true"><g transform="rotate(-9 150 90)"><path fill="#659fff" d="M56 73L147 7L230 73V166H56Z"/><rect x="77" y="27" width="133" height="110" fill="white" rx="9"/><path stroke="#a2c7ff" stroke-width="5" d="M92 48H174M92 61H192M92 74H160"/><path fill="#4c89fb" d="M56 73L143 128L230 73V166H56Z"/><path fill="#2965d9" d="M56 166L143 112L230 166Z"/></g><path fill="#518cfb" d="M230 37L290 16L263 60L256 39L285 20L248 43Z"/></svg>';
  };
  if(letter.complete&&!letter.naturalWidth)letter.onerror();
  const legal=panel.querySelector('.u-legal'),mobile=matchMedia('(max-width:760px)');
  function place(){panel.querySelector(mobile.matches?'.u-form':'.u-work').append(legal)}
  place();
  const observer=new ResizeObserver(()=>{if(!panel.isConnected)observer.disconnect();else place()});
  observer.observe(panel);
  const box=panel.querySelector('.u-form');
  let address='';
  function recovery(key){
    if(key==='login'){observer.disconnect();return generalLogin(root,enter,go)}
    const brand='',link=(label,dest)=>'<button type="button" data-reset-back="'+dest+'">'+label+'</button>';
    const pages=[
['reset','忘记密码',brand+'<h2>忘记密码</h2><form class="form" data-reset-next="reset-code"><label>注册邮箱<input type="email" required placeholder="输入注册邮箱"></label><button class="primary" type="submit">继续，获取验证码</button>'+link('返回登录','login')+'</form>'],
['reset-code','验证邮箱',brand+'<h2>验证邮箱</h2><p id="reset-address" class="muted"></p><form class="form" data-reset-next="reset-new"><label>邮箱验证码<input inputmode="numeric" autocomplete="one-time-code" required pattern="[0-9]{6}" maxlength="6" placeholder="输入六位验证码"></label><button class="primary" type="submit">验证并继续</button>'+link('返回修改邮箱','reset')+'</form>'],
['reset-new','重设密码',brand+'<h2>重设密码</h2><form class="form" data-reset-next="reset-done"><label>新密码<input type="password" required minlength="12"></label><label>确认新密码<input type="password" required minlength="12"></label><button class="primary" type="submit">确认重设</button><p class="note" data-reset-error hidden>两次密码不一致。</p></form>'],
['reset-done','重设完成',brand+'<h2>密码重设完成</h2>'+link('返回登录','login',true)]];
    box.innerHTML=pages.find(row=>row[0]===key)[2]+'<small>仅预览，不发送邮件或修改密码。请勿输入真实凭据。</small>';
    markPage('enterprise-desktop'+key);
    const form=box.querySelector('form');
    if(!form)return;
    const inputs=form.querySelectorAll('input');
    if(key==='reset')inputs[0].value=address;
    if(key==='reset-code')box.querySelector('#reset-address').textContent=address;
    form.onsubmit=e=>{
      e.preventDefault();
      if(key==='reset')address=inputs[0].value;
      if(key==='reset-new'&&inputs[0].value!==inputs[1].value){form.querySelector('[data-reset-error]').hidden=false;return}
      recovery(form.dataset.resetNext)
    }
  }
  if(step)recovery(step);
  panel.onkeydown=e=>{if(e.key==='Enter'&&e.target.matches('input')&&!e.target.form)panel.querySelector('#login,[data-code]').click()};
  panel.onclick=e=>{
    const b=e.target.closest('button');
    if(!b)return;
    e.stopPropagation();
    if(b.dataset.resetBack)return recovery(b.dataset.resetBack);
    if(b.closest('[data-reset-next]'))return;
    if(b.dataset.account==='forgot'&&!mobile.matches)return recovery('reset');
    if(b.id==='login'){
      const mail=panel.querySelector('#u-mail'),error=panel.querySelector('[role=alert]');
      if(!mail.value.trim()||!mail.validity.valid){error.textContent='请输入有效的邮箱地址';return mail.focus()}
      if(secret.value.length<8){error.textContent='请输入至少 8 位密码';return secret.focus()}
      secret.value='';observer.disconnect();return enter()
    }
    if(b.dataset.p)return go('general-desktop',b.dataset.p);
    if(b.dataset.account){
      if(mobile.matches)return go('general-app',b.dataset.account);
      const register=b.dataset.account==='register',form=panel.querySelector('.u-form');
      form.innerHTML='<h1>'+(register?'注册账号':'忘记密码')+'</h1><label for="u-mail">邮箱</label><input id="u-mail" type="email" required autocomplete="off">'+(register?'<label for="u-reg">密码</label><input id="u-reg" type="password" autocomplete="new-password" placeholder="至少 8 位">':'')+'<div role="alert"></div><button data-code class="main">发送验证码</button><button data-back>返回登录</button>';
      return
    }
    if(b.hasAttribute('data-back')){observer.disconnect();return generalLogin(root,enter,go)}
    if(b.hasAttribute('data-code')){
      panel.querySelector('[role=alert]').textContent=!panel.querySelector('#u-mail').validity.valid?'请输入有效的邮箱地址':(panel.querySelector('#u-reg')?.value.length<8?'请输入至少 8 位密码':'预览中不发送验证码');return
    }
    if(b.hasAttribute('data-focus'))return panel.querySelector('input')?.focus();
    const visible=secret.type==='password';
    secret.type=visible?'text':'password';
    b.setAttribute('aria-label',visible?'隐藏密码':'显示密码');
    b.setAttribute('aria-pressed',String(visible));
  };
}
