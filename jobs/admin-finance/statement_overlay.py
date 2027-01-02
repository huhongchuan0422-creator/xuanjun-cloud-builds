from pathlib import Path
import service_order_refund_delta as original
HERE = Path(__file__).resolve().parent

def replace(raw, before, after):
    source = raw.decode('utf-8')
    newline = '\r\n' if '\r\n' in source else '\n'
    before, after = (part.replace('\n',newline) for part in (before,after))
    if source.count(before) != 1:
        raise ValueError('Owner credit read source changed')
    return source.replace(before,after).encode('utf-8')


def assets(base):
    back, web = base
    back, web = dict(back),dict(web)
    source = 'scripts/service_order_refund.py'
    if source in back:
        raise ValueError('Stored service refund is already projected')
    back[source] = (HERE/'service_order_refund_live_source.py').read_bytes()

    host = 'scripts/stored_service_payment.py'
    back[host] = original.refund_host(back[host])

    admin = 'scripts/admin_step.py'
    for old, new in (
        ("WRITES={'pool_account'", "WRITES={'service_order_refund','pool_account'"),
        ("    if body['action']=='enterprise_account_status':\n        from scripts import account_status\n        account_status.validate",
         "    if body['action']=='service_order_refund':\n"
         "        from scripts import service_order_refund\n"
         "        service_order_refund.check(c,uid,body)\n"
         "    if body['action']=='enterprise_account_status':\n        from scripts import account_status\n        account_status.validate"),
        ("        if body['action']=='enterprise_account_status':\n            from scripts import account_status\n            guard",
         "        if body['action']=='service_order_refund':\n"
         "            from scripts import service_order_refund\n"
         "            guard(c,uid,auth)\n"
         "            return service_order_refund.post(c,uid,body)\n"
         "        if body['action']=='enterprise_account_status':\n            from scripts import account_status\n            guard"),
        ("    if payload['action']=='owner_credit_lookup':",
         "    if payload['action']=='service_order_refund_read':\n"
         "        from scripts import service_order_refund\n"
         "        return service_order_refund.read(c,uid,payload,auth)\n"
         "    if payload['action']=='owner_credit_lookup':"),
    ):
        back[admin] = replace(back[admin], old, new)
    finance = 'scripts/finance_inputs.py'
    back[finance] = replace(back[finance],
        "        item = transaction_target(c, uid, scope)\n        for key in ('org', 'reference'):",
        "        item = transaction_target(c, uid, scope)\n"
        "        from scripts import service_order_refund\n"
        "        if service_order_refund.available(c, uid, item):\n"
        "            item['serviceRefundAvailable'] = True\n"
        "        for key in ('org', 'reference'):")
    for name in (source,host,admin,finance):
        compile(back[name],name,'exec')

    ui = web['app.js']
    helper = (HERE/'service_order_refund_live_ui.js').read_text('utf-8')
    ui = replace(ui, 'function closeFinanceOrder(){', helper+'\nfunction closeFinanceOrder(){')
    ui = replace(ui, "  if(operation.action==='enterprise_finance_inputs'){",
        "  if(operation.action==='service_order_refund'){\n"
        "   heading.textContent='原订单退款验证';\n"
        "   desc.textContent=serviceRefundSummary.get(operation)||'核对后全额退回原付款人的共用储值。';\n"
        "  }\n"
        "  if(operation.action==='enterprise_finance_inputs'){")
    ui = replace(ui, "'enterprise_bank_receipt','enterprise_finance_summary'].includes(body.action)",
        "'enterprise_bank_receipt','enterprise_finance_summary','service_order_refund_read'].includes(body.action)")
    ui = replace(ui,
        "'owner_credit','owner_credit_reverse','pool_policy_set','pool_general_set','pool_exception_set'].includes(body.action)&&!locked&&!data",
        "'owner_credit','owner_credit_reverse','pool_policy_set','pool_general_set','pool_exception_set','service_order_refund'].includes(body.action)&&!locked&&!data")
    ui = replace(ui, " dialog.append(create('h2','原单只读详情'),detail,reconcile,close,status,related);",
        " dialog.append(create('h2','原单只读详情'),detail,reconcile,close,status,related);\n"
        " if(row.serviceRefundAvailable===true && row.paid>0 && row.refunded===0){\n"
        "  dialog.setAttribute('aria-label','原单详情');\n"
        "  dialog.querySelector('h2').textContent='原单详情';\n"
        "  dialog.append(financeRefundAction(financeLink,row,label,page,()=>active()&&financeOrderDialog===dialog));\n"
        " }")
    ui = replace(ui,
        " if(!received&&!locked&&financeTransactions)financeStatus.textContent='交易记录未读回，请重新查询。';",
        " if(!received&&!locked&&financeTransactions)financeStatus.textContent='交易记录未读回，请重新查询。';\n"
        " return received;")
    web['app.js'] = ui
    return back,web

