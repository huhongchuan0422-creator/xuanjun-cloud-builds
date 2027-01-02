// Source: work/desktop-center-1219/audit-live/zh-cn_{terms,privacy}.html
(function setup(docs){
 const css=document.createElement('style');
 css.textContent='[data-xj-legal]{display:flex;align-items:center;justify-content:center;gap:18px;padding:6px 0;flex-wrap:wrap} [data-xj-legal] a{font:normal 13px/24px system-ui;color:#1452a5;text-decoration:underline}dialog#xj-reader{position:fixed;inset:0;margin:auto;width:min(92vw,520px);max-height:78vh;padding:0 18px 18px;border:none;border-radius:16px;background:white;color:#12345c;overflow:auto;box-sizing:border-box;text-align:left}#xj-reader::backdrop{background:#10244070}#xj-reader .reader-heading{display:flex;align-items:center;justify-content:space-between;position:sticky;top:0;background:white;font-size:18px;padding:8px 0}#xj-reader button{font-size:25px;min-width:42px;height:42px;border:none;background:white;color:#154370}#xj-reader p{font:normal 15px/1.7 system-ui;margin:5px 0}#xj-reader h3{font-size:16px;margin:15px 0 0}';
 document.head.append(css);
 const modal=document.createElement('dialog');modal.id='xj-reader';document.body.append(modal);
 function mount(){
  for(const slot of document.querySelectorAll('[data-xj-legal]:empty')){
   for(const doc of docs){
    const a=document.createElement('a');a.href=doc.url;a.textContent=doc.title;
    a.onclick=e=>{
     e.preventDefault();e.stopPropagation();modal.replaceChildren();modal.setAttribute('aria-label',doc.title);
     const head=document.createElement('div');head.className='reader-heading';head.textContent=doc.title;
     const x=document.createElement('button');x.type='button';x.textContent='×';x.setAttribute('aria-label','关闭');x.onclick=()=>modal.close();head.append(x);modal.append(head);
     doc.parts.forEach((text,i)=>{const el=document.createElement(i%2?'h3':'p');el.textContent=text;modal.append(el)});
     modal.showModal();modal.scrollTop=0;
    };slot.append(a)
   }
  }
 }
 mount();new MutationObserver(mount).observe(document.body,{childList:true,subtree:true});
})([{"title":"用户协议","parts":["实际服务边界以公开状态、方案、合同及验收记录为准。","交付边界","规划中或内部验证能力不自动等于生产可交付；第三方规则与权限持续适用。","费用与续费","开发、订阅、用量、第三方及维护费用分别约定；进入订阅管理不代表授权自动扣款。","用户责任","提供合法且获授权的输入，保护账号访问，核对重要输出，并遵守第三方平台规则。","停用、导出与终止","服务停用、数据导出、保留及终止以方案、合同和适用法律为准。","协议更新","重大变更标注更新日期，并依法履行通知或重新同意流程。"],"url":"https://xuanjunai.xin/zh-cn/terms"},{"title":"隐私政策","parts":["我们仅为明确目的并在授权范围内处理信息。","数据范围","所需数据取决于选定模块与接入方式；不会在普通聊天中索取凭据。","使用、保存与导出","使用、保存、导出和删除安排在交付时确认；公开共创记录不暴露客户身份、联系方式、经营数据或凭据。","用户选择与权利","你可以通过已核验咨询入口了解访问、更正、导出或删除安排，具体以法律要求和交付约定为准。","敏感信息与凭据","不要通过普通聊天发送密码、令牌、敏感访问凭据或身份证件；确有需要时使用受保护入口或官方授权流程。","政策更新","重大变更会标注更新日期，并在需要时于生效前提示。"],"url":"https://xuanjunai.xin/zh-cn/privacy"}]);