"""Server-only glue for the existing, authenticated customer center.

Pass the current project directory's query, never a snapshot from a client.
The source owns membership and grant changes. This module cannot issue grants.
"""
import json
import re
from contextlib import contextmanager
from contextvars import ContextVar
from dataclasses import dataclass
from pathlib import Path
from typing import Callable


class RegisteredPilot:
    """Read the operator's limited rollout and recheck live project membership."""
    def __init__(self, factory, policy_path):
        self.factory = factory
        self._current = ContextVar('bid_request_center', default=None)
        self.path = Path(policy_path)
        if not self.path.is_absolute():
            raise ValueError('A server-managed policy path is required')

    @contextmanager
    def using(self, center):
        token = self._current.set(center)
        try:
            yield
        finally:
            self._current.reset(token)

    def _rows(self):
        if not self.path.is_file() or self.path.resolve() != self.path:
            return []
        try:
            policy = json.loads(self.path.read_bytes())
            allowed = policy['allowed']
            rows = policy['bindings']
            if not isinstance(allowed, list) or not isinstance(rows, list):
                return []
            keys = ('channel', 'user', 'tenant', 'company', 'project')
            return [r for r in rows if r['active'] is True and r['product'] == 'bid'
                    and r['channel'] in ('customer', 'enterprise')
                    and {k: r[k] for k in keys} in allowed]
        except (OSError, ValueError, TypeError, KeyError):
            return []

    def query(self, channel, user, company):
        return [r for r in self._rows() if r['channel'] == channel and r['user'] == user
                and (company is None or r['company'] == company)]

    def allowed(self, tenant, company, project, user):
        return any((r['tenant'], r['company'], r['project'], r['user']) ==
                   (tenant, company, project, user) for r in self._rows())

    def active_member(self, tenant, company, project, user):
        rows = [r for r in self._rows() if (r['tenant'], r['company'], r['project'], r['user'])
                == (tenant, company, project, user)]
        if len(rows) != 1:
            return False
        row = rows[0]
        center = self._current.get()
        owned = center is None
        if owned:
            center = self.factory()
        try:
            owner = user
            if row['channel'] == 'enterprise':
                linked = center.db.execute(
                    'SELECT l.account FROM enterprise_account_links l '
                    'JOIN enterprise_members m ON m.id=l.member '
                    'WHERE m.org=? AND m.id=? AND m.enabled=1 AND m.initial=0',
                    (company, user)).fetchall()
                if len(linked) != 1 or linked[0][0] != row.get('account'):
                    return False
                owner = linked[0][0]
            p, role, doc = center.project(owner, project, ('OWNER','EDITOR','VIEWER','REVIEWER'))
            return (p['id'] == doc['id'] == project and p['tenant'] == doc['tenant'] == tenant
                    and p['customer'] == doc['customer'] == company and doc['verified_entity'] is True
                    and p['authority_ref'] == doc['contract_ref'] and p['revision'] == row['revision']
                    and (role in ('OWNER','EDITOR') or set(row['roles']) == {'read'}))
        except Exception:
            return False
        finally:
            if owned:
                center.db.close()


@dataclass(frozen=True)
class BidDirectory:
    # query(channel, user, company) returns current server-side assignments;
    # customer assignments are resolved by user before workspace reconciliation.
    query: Callable
    # active_member(tenant, company, project, user) checks the project roster.
    active_member: Callable

    def resolve(self, channel, user, company):
        if channel not in ('enterprise','customer') or not user:
            raise PermissionError()
        if channel=='enterprise' and not company:
            raise PermissionError()
        grants=[]
        for row in self.query(channel,user,company):
            if (row.get('active') is not True or row.get('product')!='bid'
                    or row.get('user')!=user or row.get('channel')!=channel):
                continue
            if company is not None and row.get('company')!=company:
                continue
            if channel=='customer' and row.get('subject')!='bid':
                continue
            if any(not isinstance(row.get(k),str) or not row[k].strip()
                   for k in ('subject','tenant','company','project','user')):
                raise PermissionError()
            if type(row.get('revision')) is not int or not 0<row['revision']<2**53:
                raise PermissionError()
            if channel=='enterprise' and not re.fullmatch(r'[A-Za-z0-9_-]{1,100}',row['project']):
                raise PermissionError()
            epoch=row.get('version')
            if not ((type(epoch) is int and epoch>0) or
                    (isinstance(epoch,str) and epoch.strip())):
                raise PermissionError()
            roles=row.get('roles')
            if not isinstance(roles,(tuple,list)) or not roles or not set(roles)<={
                    'read','edit','submit','quote','admin'}:
                raise PermissionError()
            grants.append(dict(row,roles=sorted(set(roles))))
        if len(grants)!=1:
            raise PermissionError()
        grant=grants[0]
        if not self.member(None,grant,user):
            raise PermissionError()
        return grant

    def binding(self,center,channel,user,company):
        return self.resolve(channel,user,company)

    def member(self,center,scope,user):
        return self.active_member(scope['tenant'],scope['company'],scope['project'],user) is True

    def route(self,org,user,subject,product):
        grant=self.resolve('enterprise',user,org)
        if grant['subject']!=subject or product!='bid':
            raise PermissionError()
        return dict(org=org,member=user,subject=subject,product=product,
                    project=grant['project'],feature='bid',revision=grant['revision'])


def attach(providers, *, directory, database, sources=None, assistant=None):
    """Attach once during service composition. Return a rollback callable."""
    if getattr(providers,'bid_configuration',None) is not None:
        raise ValueError('bid provider already attached')
    if not isinstance(directory,BidDirectory) or not database or str(database)==':memory:':
        raise ValueError('a persistent database and authorized project directory are required')
    original=getattr(providers,'enterprise_application_mount',None)
    def mount(org,user,subject,product):
        if product!='bid':
            if not callable(original):
                raise PermissionError()
            return original(org,user,subject,product)
        route=directory.route(org,user,subject,product)
        if callable(original) and original(org,user,subject,product)!=route:
            raise PermissionError()
        return route
    cfg=dict(binding=directory.binding,member=directory.member,database=database,
             sources=sources,assistant=assistant)
    previous={k:vars(providers)[k] for k in ('enterprise_application_mount','bid_configuration')
              if k in vars(providers)}
    providers.enterprise_application_mount=mount
    providers.bid_configuration=cfg
    def undo():
        for key,value in [('bid_configuration',cfg),('enterprise_application_mount',mount)]:
            if getattr(providers,key,None) is value:
                if key in previous:
                    setattr(providers,key,previous[key])
                else:
                    delattr(providers,key)
    return undo
