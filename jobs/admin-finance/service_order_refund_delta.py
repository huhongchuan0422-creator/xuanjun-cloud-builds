"""Project only the independently scoped stored-order refund routes."""
from pathlib import Path
import ast
import textwrap


def refund_host(raw):
    """Expose the existing ledger body for an enclosing verified transaction."""
    text=raw.decode('utf8')
    nodes=[node for node in ast.parse(text).body
           if isinstance(node,ast.FunctionDef) and node.name=='refund']
    if len(nodes)!=1:
        raise ValueError('Unexpected stored refund host')
    node=nodes[0]
    block=node.body[-1]
    if len(node.body)!=2 or not isinstance(block,ast.With) or ast.unparse(block.items[0])!='c.tx()':
        raise ValueError('Unexpected stored refund transaction')
    lines=text.splitlines(keepends=True)
    newline='\r\n' if '\r\n' in text else '\n'
    old_body=textwrap.dedent(''.join(lines[block.lineno:node.end_lineno]))
    body=''.join('    '+line if line.strip() else line for line in old_body.splitlines(keepends=True))
    additions=[
        '        return _refund_in_transaction(c,org,reference,original_uid=original_uid,amount=amount)',
        '', '',
        'def _refund_in_transaction(c, org, reference, *, original_uid, amount):',
        '    enterprise_offer.require_tx(c)',
    ]
    return (''.join(lines[:block.lineno])+newline.join(additions)+newline+body+
            ''.join(lines[node.end_lineno:])).encode()


def apply(files):
    key='scripts/admin_step.py'
    data=files[key]
    newline=b'\r\n' if b'\r\n' in data else b'\n'
    raw=data.decode('utf8').replace('\r\n','\n')
    edits=(
        ("WRITES={'pool_account'", "WRITES={'service_order_refund','pool_account'"),
        ("    if payload['action']=='owner_credit_lookup':",
         "    if payload['action']=='service_order_refund_read':\n"
         "        from scripts import service_order_refund\n"
         "        return service_order_refund.read(c,uid,payload,auth)\n"
         "    if payload['action']=='owner_credit_lookup':"),
        ("        if body['action']=='owner_credit':\n            from scripts import owner_credit\n            owner_credit.check",
         "        if body['action']=='service_order_refund':\n"
         "            from scripts import service_order_refund\n"
         "            service_order_refund.check(c,uid,body)\n"
         "        if body['action']=='owner_credit':\n            from scripts import owner_credit\n            owner_credit.check"),
        ("        if body['action']=='owner_credit':\n            from scripts import owner_credit\n            guard",
         "        if body['action']=='service_order_refund':\n"
         "            from scripts import service_order_refund\n"
         "            guard(c,uid,auth)\n"
         "            return service_order_refund.post(c,uid,body)\n"
         "        if body['action']=='owner_credit':\n            from scripts import owner_credit\n            guard"),
    )
    for old,new in edits:
        if raw.count(old)!=1:
            raise ValueError('Unexpected original service refund anchor')
        raw=raw.replace(old,new)
    host='scripts/stored_service_payment.py'
    result={**files,key:raw.encode().replace(b'\n',newline),host:refund_host(files[host]),
            'scripts/service_order_refund.py':Path(__file__).with_name('service_order_refund.py').read_bytes()}
    for name in (key,host,'scripts/service_order_refund.py'):
        compile(result[name],name,'exec')
    return result


def finance_projection(files):
    key='scripts/finance_inputs.py'
    content=files[key]
    nl=b'\r\n' if b'\r\n' in content else b'\n'
    raw=content.decode('utf8').replace('\r\n','\n')
    for old,new in (
        ('def transactions(db, body):','def transactions(db, body, *, refund_scope=None):'),
        ('            enterprise_order_numbers.annotate(db,org,dict(items=group))',
         '            enterprise_order_numbers.annotate(db,org,dict(items=group))\n'
         '            if refund_scope is not None:\n'
         '                from scripts import service_order_refund\n'
         '                service_order_refund.annotate(*refund_scope,org,group)'),
        ('        return transactions(c.db, body)', '        return transactions(c.db, body, refund_scope=(c,uid))'),
    ):
        if raw.count(old)!=1:
            raise ValueError('Unexpected finance refund projection anchor')
        raw=raw.replace(old,new)
    compile(raw,key,'exec')
    return {**files,key:raw.encode().replace(b'\n',nl)}


def frontend(files):
    key='app.js'; content=files[key]
    nl=b'\r\n' if b'\r\n' in content else b'\n'
    raw=content.decode('utf8').replace('\r\n','\n')
    component=Path(__file__).with_name('service_order_refund_ui.js').read_text('utf-8-sig').rstrip()
    row="  if(rows.length)financeResult.append(financeTable(['时间','原单','企业','业务','应收','实收','退款','净实收'],rows));"
    detail_anchor = "   const bodyRows=table.querySelector('tbody').rows;"
    existing_details = (detail_anchor in raw and 'openFinanceOrder(row,page,detail)' in raw)
    for old,new in (
        ("'enterprise_bank_receipt','enterprise_finance_summary'].includes(body.action)",
         "'enterprise_bank_receipt','enterprise_finance_summary','service_order_refund_read'].includes(body.action)"),
        ('async function fetchTransactions(page){',component+'\nasync function fetchTransactions(page){'),
        ('function resetLiveFinance(){','function resetLiveFinance(){\n closeServiceRefund();'),
        (row,'''  if(rows.length){
   const table=financeTable(['时间','原单','企业','业务','应收','实收','退款','净实收'],rows);
   const items=table.querySelectorAll('tbody tr');
   data.items.forEach((row,index)=>{
    if(!row.storedRefund||row.refunded!==0)return;
    const button=qButton('原单详情',()=>openServiceRefund(row,page));
    button.setAttribute('aria-label','原单详情 '+(row.displayNo||row.reference));
    items[index].cells[1].append(document.createTextNode(' '),button);
   });
   financeResult.append(table);
  }'''),
    ):
        if old == row and existing_details:
            # Keep the statement action independent of refund eligibility.
            old = detail_anchor
            new = detail_anchor + """
   data.items.forEach((row,index)=>{
    if(!row.storedRefund||row.refunded!==0)return;
    const button=qButton('原单详情',()=>openServiceRefund(row,page));
    button.setAttribute('aria-label','原单详情 '+(row.displayNo||row.reference));
    bodyRows[index].cells[1].append(document.createTextNode(' '),button);
   });"""
        if raw.count(old)!=1:
            raise ValueError('Unexpected management finance UI anchor '+old[:40])
        raw=raw.replace(old,new)
    return {**files,key:raw.encode().replace(b'\n',nl)}
