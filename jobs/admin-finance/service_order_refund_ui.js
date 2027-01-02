let serviceRefundDialog=null;
function closeServiceRefund(){
 const dialog=serviceRefundDialog;
 if(!dialog)return;
 serviceRefundDialog=null;
 dialog.close();dialog.remove();
}
async function openServiceRefund(order,page){
 if(busy||locked||shielded||!financeTransactions||liveFinance.hidden)return;
 const offer=order.storedRefund;
 if(!offer||typeof offer.org!=='string'||offer.reference!==order.reference||
    !Number.isSafeInteger(offer.amountFen)||offer.amountFen<=0||offer.amountFen!==order.paid||order.refunded!==0)return;
 const from=liveFinanceDates.from.value,to=liveFinanceDates.to.value;
 const active=()=>!locked&&!shielded&&financeTransactions&&!liveFinance.hidden&&
  from===liveFinanceDates.from.value&&to===liveFinanceDates.to.value;
 const request={action:'service_order_refund_read',org:offer.org,reference:offer.reference};
 let quote;
 await send(request,data=>{quote=data});
 if(!active())return;
 if(quote?.state!=='paid'||quote.org!==offer.org||quote.reference!==offer.reference||
    quote.currency!=='CNY'||quote.amountFen!==offer.amountFen||typeof quote.quoteRef!=='string'||!quote.quoteRef){
  financeStatus.textContent='退款条件已变化，请重新查询本期订单。';return;
 }
 closeServiceRefund();
 const dialog=document.createElement('dialog');
 serviceRefundDialog=dialog;
 dialog.setAttribute('aria-label','原订单退款');
 const amount=(quote.amountFen/100).toFixed(2);
 const label=order.displayNo||order.reference;
 const cancel=qButton('取消',closeServiceRefund);
 const confirm=qButton('确认全额退回储值',async()=>{
  if(busy||!active()||serviceRefundDialog!==dialog)return;
  closeServiceRefund();
  let result;
  await send({...request,action:'service_order_refund',amountFen:quote.amountFen,quoteRef:quote.quoteRef},data=>{result=data});
  if(!active())return;
  if(result?.org!==offer.org||result.reference!==offer.reference||result.state!=='refunded'||
     result.currency!=='CNY'||result.amountFen!==quote.amountFen)return;
  await fetchTransactions(page);
  if(active())financeStatus.textContent+=' · 原订单 '+label+' 已全额退回储值。';
 });
 dialog.append(create('h2','原订单退款'),create('p',order.name+' · '+label),
  create('p','全额人民币 ¥'+amount+'，退回原付款人的共用储值。'),cancel,confirm);
 dialog.onclose=()=>{if(serviceRefundDialog===dialog)closeServiceRefund()};
 document.body.append(dialog);dialog.showModal();
}
