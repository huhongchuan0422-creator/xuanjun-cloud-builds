const serviceRefundSummary = new WeakMap();

function financeRefundAction(financeLink, row, label, page, active) {
 const section = create('section','');
 const status = create('p','');
 status.setAttribute('role','status');
 const begin = qButton('原订单退款', async () => {
  if (busy || !active()) return;
  begin.disabled = true;
  status.textContent = '正在核对原付款和可退金额…';
  let quote;
  await send({action:'service_order_refund_read',financeLink}, data => { quote = data; });
  if (!active()) return;
  begin.disabled = false;
  if (quote?.statementRef !== financeLink.statementRef || quote.currency !== 'CNY'
      || quote.state !== 'paid' || quote.amountFen !== row.paid
      || !/^[0-9a-f]{64}$/.test(quote.quoteRef || '')) {
   status.textContent = '未能确认可退金额，请重新查询原单。';
   return;
  }
  const amount = '人民币 ¥' + (quote.amountFen / 100).toFixed(2);
  const request = {action:'service_order_refund',financeLink,amountFen:quote.amountFen,quoteRef:quote.quoteRef};
  serviceRefundSummary.set(request, '原单 ' + label + ' · ' + amount + ' · 退回原付款人的共用储值');
  const cancel = qButton('取消退款', () => {
   status.textContent = '';
   section.replaceChildren(begin,status);
   begin.focus();
  });
  const confirm = qButton('确认全额退回储值', async () => {
   if (busy || !active()) return;
   confirm.disabled = true;
   cancel.disabled = true;
   let receipt;
   const outcome = await send(request, data => { receipt = data; });
   if (!active()) return;
   confirm.disabled = false;
   cancel.disabled = false;
   if (outcome === 'cancelled') return;
   if (receipt?.statementRef !== financeLink.statementRef || receipt.currency !== 'CNY'
       || receipt.amountFen !== quote.amountFen || receipt.state !== 'refunded') {
    status.textContent = '请刷新原账单核对退款结果。';
    return;
   }
   closeFinanceOrder();
   await fetchTransactions(page);
   if (financeTransactions && liveFinanceDates.from.value === financeLink.from
       && liveFinanceDates.to.value === financeLink.to) {
    financeStatus.textContent += ' · 原订单 ' + label + ' 已全额退回储值。';
   }
  });
  status.textContent = amount + '将退回原付款人的共用储值。';
  section.replaceChildren(status,cancel,confirm);
  cancel.focus();
 });
 section.append(begin,status);
 return section;
}
