"""Bridge for an existing customer center / enterprise service.

The host supplies a per-request connection and a server-only project binding.
No credentials, price, company or entitlement are derived from the form.
"""
from http.cookies import SimpleCookie
from . import create_bid_app


def project_applications(services, db, org, result):
    """Extend only the host's previously authorized my_applications rows."""
    catalog=services.application_catalog(db)
    rows=[]
    for row in result['applications']:
        item=catalog.get(row['subject']) or {}
        if item.get('org')!=org:
            continue
        visible=dict(row)
        visible.pop('product',None)
        if item.get('product')=='bid':
            visible['product']='bid'
        rows.append(visible)
    return dict(result,applications=rows)


def mount_center(*, center, enterprise, resolve_binding, database,
                 sources=None, assistant=None, member=None):
    """center() and enterprise() supply the original request-scoped services.

    resolve_binding(channel, uid, org) must re-read the active project and
    explicit bid role assignments. Never infer submit/quote from membership.
    Returns {subject, tenant, company, project, version, roles, ...}. The
    registered customer project also carries a revision and an active grant.
    center() supplies (center, workspace, saas, mapping) from the customer
    workspace. enterprise() supplies (center, accounts, services, authority).
    """
    def session(env):
        route=env.get('SCRIPT_NAME','')+env.get('PATH_INFO','')
        if route.startswith('/customer/center/api/bid/'):
            csrf=env.get('HTTP_X_CSRF_TOKEN')
            jar=SimpleCookie()
            jar.load(env.get('HTTP_COOKIE',''))
            token=jar.get('__Host-xj_customer')
            if not token or not token.value or not csrf or env.get('HTTP_AUTHORIZATION'):
                return None
            return ('customer',token.value,csrf)
        kind,_,credential=env.get('HTTP_AUTHORIZATION','').partition(' ')
        if kind.lower()!='bearer' or not credential or len(credential)>4096:
            return None
        return ('enterprise',credential,None)

    def authorize(ctx):
        channel,token,csrf=ctx
        try:
            if channel=='customer':
                c,workspace,saas,mapping=center()
                uid=c._account_session(token,csrf,'workspace')
                scopes=workspace.customer_scope(c,token,csrf,saas)(uid)
                if len(scopes)!=1:
                    return None
                current=scopes[0]
                products=workspace.purchased(c,token,csrf,current,saas,mapping)
                if not any(p.get('key')=='bid' for p in products):
                    return None
                g=resolve_binding(channel,uid,None)
                if not g or g['subject']!='bid' or g['user']!=uid or g['active'] is not True:
                    return None
                if (current.project,current.tenant,current.revision)!=(g['project'],g['tenant'],g['revision']):
                    return None
                project,role,data=c.project(uid,g['project'],('OWNER','EDITOR','VIEWER','REVIEWER'))
                if not (project['tenant']==data['tenant']==g['tenant']
                        and project['id']==data['id']==g['project']
                        and project['revision']==g['revision']
                        and data.get('verified_entity') is True
                        and project['customer']==data['customer']==g['company']
                        and project['authority_ref']==data['contract_ref']):
                    return None
                if role in ('VIEWER','REVIEWER') and set(g['roles'])-{'read'}:
                    return None
            else:
                c,accounts,services,authority=enterprise()
                with c.tx():
                    member=accounts.current(c,accounts.digest(token.encode()))
                    if member['initial'] or c.db.execute("SELECT v FROM settings WHERE k='maintenance'").fetchone()[0]!='0':
                        return None
                    uid,org=member['id'],member['org']
                    g=resolve_binding(channel,uid,org)
                    if not g or g['user']!=uid or g['company']!=org or g['active'] is not True:
                        return None
                    subject=g['subject']
                    item=services.application_catalog(c.db).get(subject,{})
                    if item.get('org')!=org or item.get('product')!='bid':
                        return None
                    grant=services.execute(c,member,dict(action='service_application',subject=subject))
                    if grant.get('subject')!=subject:
                        return None
                route=authority.enterprise_application_mount(org,uid,subject,'bid')
                expected=dict(org=org,member=uid,subject=subject,product='bid',
                              project=g['project'],feature='bid',revision=g['revision'])
                if route!=expected or type(route['revision']) is not int or route['revision']<=0:
                    return None
            return {key:g[key] for key in ('tenant','user','company','project','version','roles')}
        except Exception:
            # Host denial, maintenance or missing enterprise/project binding.
            return None

    return create_bid_app(database=database,resolve_context=session,authorize=authorize,
                          sources=sources,assistant=assistant,member=member)
