"""Full stored-value order refund via the original Center ledger. Registers no roles."""
import hmac
import json
import re
from scripts import enterprise_accounts, stored_service_payment
from scripts.pr122_customer_core import Conflict, Denied, Unavailable, canonical

ROLE='enterprise_service_refund_v1:'
READ='service_order_refund_read'
WRITE='service_order_refund'


def _scope(c,actor,org):
    if not c.db.in_transaction or not enterprise_accounts.authorized(c,actor):
        raise Denied('SERVICE_REFUND_REQUIRED')
    row=c.db.execute('SELECT v FROM settings WHERE k=?',(ROLE+actor,)).fetchone()
    try:
        grant=json.loads(row[0]) if row else None
    except ValueError:
        grant=None
    if (type(grant) is not dict or set(grant)!={'orgs','generation'}
            or type(grant['generation']) is not str or not re.fullmatch('[a-f0-9]{32}',grant['generation'])
            or type(grant['orgs']) is not list or any(type(k) is not str for k in grant['orgs'])
            or org not in grant['orgs']):
        raise Denied('SERVICE_REFUND_REQUIRED')
    return grant['generation']


def _lookup(c,actor,body,action):
    fields={'action','org','reference'}|({'amountFen','quoteRef'} if action==WRITE else set())
    if (set(body)!=fields or body['action']!=action
            or any(type(body[k]) is not str or not 0<len(body[k])<=180 or body[k]!=body[k].strip()
                   or not body[k].isprintable() for k in ('org','reference'))):
        raise ValueError('INVALID_SERVICE_REFUND')
    org,ref=body['org'],body['reference']
    generation=_scope(c,actor,org)
    if not c.db.execute("SELECT 1 FROM sqlite_master WHERE type='table' AND name='enterprise_stored_payments'").fetchone():
        raise Denied('STORED_PAYMENT_REQUIRED')
    payment=stored_service_payment.payment(c,org,ref)
    if payment is None:
        raise Denied('STORED_PAYMENT_REQUIRED')
    status=stored_service_payment._result(c,payment)
    fingerprint=c.idx(canonical(['service-order-refund',actor,generation,org,ref,payment['uid'],
                                payment['debit'],payment['paid']]).decode())
    return payment,status,fingerprint


def read(c,actor,body,auth):
    from scripts import admin_step
    with c.tx():
        admin_step.guard(c,actor,auth)
        payment,status,quote=_lookup(c,actor,body,READ)
        admin_step.guard(c,actor,auth)
        return dict(org=payment['org'],reference=payment['reference'],currency='CNY',
                    amountFen=payment['paid'],state=status['state'],quoteRef=quote)


def annotate(c,actor,org,items):
    """Add an action pointer only on a currently authorized, unreversed stored order."""
    for row in items:
        if row['refunded']!=0 or row['paid']<=0:
            continue
        try:
            payment,status,_=_lookup(c,actor,dict(action=READ,org=org,reference=row['reference']),READ)
        except (Denied,Conflict,Unavailable,ValueError):
            continue
        if status['state']=='paid' and payment['paid']==row['paid']==row['billed']:
            row['storedRefund']=dict(org=org,reference=row['reference'],amountFen=payment['paid'])


def check(c,actor,body):
    payment,status,quote=_lookup(c,actor,body,WRITE)
    if (type(body['amountFen']) is not int or type(body['quoteRef']) is not str
            or not body['quoteRef'].isascii()):
        raise ValueError('INVALID_SERVICE_REFUND')
    if body['amountFen']!=payment['paid'] or not hmac.compare_digest(body['quoteRef'],quote):
        raise Conflict('SERVICE_REFUND_QUOTE_CHANGED')
    return payment,status


def post(c,actor,body):
    payment,status=check(c,actor,body)
    if status['state']!='refunded':
        status=stored_service_payment._refund_in_transaction(c,payment['org'],payment['reference'],
                                                             original_uid=payment['uid'],amount=payment['paid'])
        c.audit('',actor,'SERVICE_ORDER_STORED_REFUND',body['quoteRef'])
    return dict(org=payment['org'],reference=payment['reference'],currency='CNY',
                amountFen=status['storedRefunded'],state=status['state'])
