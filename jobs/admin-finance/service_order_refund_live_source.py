"""Full original-payer refund through the stored-service ledger."""

from hmac import compare_digest
import json
import re

from scripts import enterprise_accounts, finance_inputs, stored_service_payment
from scripts.pr122_customer_core import Conflict, Denied, Unavailable, canonical

ROLE = 'enterprise_service_refund_v1:'
READ = 'service_order_refund_read'
WRITE = 'service_order_refund'


def _scope(c, actor):
    if not c.db.in_transaction or not enterprise_accounts.authorized(c, actor):
        raise Denied('SERVICE_REFUND_REQUIRED')
    row = c.db.execute('SELECT v FROM settings WHERE k=?', (ROLE + actor,)).fetchone()
    try:
        grant = json.loads(row[0]) if row else None
    except (TypeError, ValueError):
        grant = None
    if (type(grant) is not dict or set(grant) != {'orgs', 'generation'}
            or type(grant['generation']) is not str or not re.fullmatch('[a-f0-9]{32}', grant['generation'])
            or type(grant['orgs']) is not list or any(type(org) is not str for org in grant['orgs'])):
        raise Denied('SERVICE_REFUND_REQUIRED')
    return grant


def _payment(c, target, grant):
    if target['org'] not in grant['orgs']:
        raise Denied('SERVICE_REFUND_REQUIRED')
    if not c.db.execute(
            "SELECT 1 FROM sqlite_master WHERE type='table' AND name='enterprise_stored_payments'").fetchone():
        raise Denied('STORED_PAYMENT_REQUIRED')
    payment = stored_service_payment.payment(c, target['org'], target['reference'])
    if payment is None or not payment['paid'] == target['paid'] == target['billed']:
        raise Denied('STORED_PAYMENT_REQUIRED')
    return payment, stored_service_payment._result(c, payment)


def available(c, actor, item):
    if item['refunded'] or item['paid'] <= 0 or item['paid'] != item['billed']:
        return False
    try:
        _, status = _payment(c, item, _scope(c, actor))
        return status['state'] == 'paid'
    except (Denied, Conflict, Unavailable):
        return False


def _lookup(c, actor, body, action):
    fields = {'action', 'financeLink'}
    if action == WRITE:
        fields |= {'amountFen', 'quoteRef'}
    if set(body) != fields or body['action'] != action:
        raise ValueError('INVALID_SERVICE_REFUND')
    grant = _scope(c, actor)
    link = body['financeLink']
    payment, status = _payment(c, finance_inputs.transaction_target(c, actor, link), grant)
    fingerprint = c.idx(canonical(['service-order-refund', actor, grant['generation'], link['statementRef'],
                                   payment['org'], payment['reference'], payment['uid'],
                                   payment['debit'], payment['paid']]).decode())
    return payment, status, fingerprint


def read(c, actor, body, auth):
    from scripts import admin_step
    with c.tx():
        admin_step.guard(c, actor, auth)
        payment, status, quote = _lookup(c, actor, body, READ)
        return dict(statementRef=body['financeLink']['statementRef'], currency='CNY',
                    amountFen=payment['paid'], state=status['state'], quoteRef=quote)


def check(c, actor, body):
    paid, status, quote = _lookup(c, actor, body, WRITE)
    if (type(body['amountFen']) is not int or type(body['quoteRef']) is not str
            or not re.fullmatch('[0-9a-f]{64}', body['quoteRef'])):
        raise ValueError('INVALID_SERVICE_REFUND')
    if body['amountFen'] != paid['paid'] or not compare_digest(body['quoteRef'], quote):
        raise Conflict('SERVICE_REFUND_QUOTE_CHANGED')
    return paid, status


def post(c, actor, body):
    payment, status = check(c, actor, body)
    if status['state'] != 'refunded':
        status = stored_service_payment._refund_in_transaction(
            c, payment['org'], payment['reference'], original_uid=payment['uid'], amount=payment['paid'])
        c.audit('', actor, 'SERVICE_ORDER_STORED_REFUND', body['quoteRef'])
    return dict(statementRef=body['financeLink']['statementRef'], currency='CNY',
                amountFen=status['storedRefunded'], state=status['state'])
