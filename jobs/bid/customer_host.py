"""Bind the existing center handler to bid without a separate login or listener.

Use handle() from the original HTTP dispatcher after request target validation.
Use applications() only after the original my_applications permission check.
The original handler owns the database lifetime and response headers.
"""
from types import SimpleNamespace
from urllib.parse import urlsplit
from .center import mount_center, project_applications


def applications(center, accounts, services, bearer, rows):
    with center.tx():
        member=accounts.current(center,accounts.digest(bearer.encode()))
        if member['initial']:
            raise PermissionError()
        return project_applications(services,center.db,member['org'],rows)


def customer_context(center,workspace,host):
    """Resolve only the active host's own SaaS service and verified workspace."""
    factory=host.get('customer_saas')
    saas=host.get('saas')
    if factory is not None and saas is not None:
        raise PermissionError()
    if factory is not None:
        saas=factory(center)
    if saas is None or saas.center is not center or not host.get('mapping'):
        raise PermissionError()
    resolver=host.get('resolve')
    if resolver is None:
        if not callable(getattr(workspace,'customer_scope',None)):
            raise PermissionError()
        return center,workspace,saas,host['mapping']

    def original_scope(current, token, csrf, service):
        def resolve(uid):
            if current is not center or service is not saas or current._account_session(token,csrf,'workspace')!=uid:
                raise PermissionError()
            raw=resolver(uid)
            scopes=(raw,) if type(raw) is workspace.Scope else raw
            if type(scopes) not in (list,tuple) or not scopes:
                raise PermissionError()
            if any(type(row) is not workspace.Scope or row.user_id!=uid or
                   not row.tenant or not row.workspace or not row.project or
                   type(row.revision) is not int or row.revision<=0 for row in scopes):
                raise PermissionError()
            first=scopes[0]
            if (any((row.tenant,row.workspace)!=(first.tenant,first.workspace) for row in scopes)
                    or len({row.project for row in scopes})!=len(scopes)):
                raise PermissionError()
            grant=service.grants.get(first.workspace)
            if not grant or grant.get('role')!='CUSTOMER' or (
                grant.get('tenant'),grant.get('user_id')
            )!=(first.tenant,uid):
                raise PermissionError()
            selected=[row for row in scopes if row.project==grant.get('project')]
            if len(selected)!=1:
                raise PermissionError()
            return selected
        return resolve

    adapter=SimpleNamespace(customer_scope=original_scope,purchased=workspace.purchased)
    return center,adapter,saas,host['mapping']


def handle(handler,app,center,workspace,accounts,services,configuration):
    """Bridge same-origin POST only. configuration is supplied by the server."""
    denied={'error':'请从已授权的工作区打开投标项目。'}
    def reject(code):
        return handler.reply(code,denied)
    if not configuration:
        return reject(503)
    parsed=urlsplit(handler.path)
    if (handler.command!='POST' or parsed.path!=handler.path or
        not parsed.path.startswith(('/customer/center/api/bid/','/api/bid/'))):
        return reject(404)
    customer=parsed.path.startswith('/customer/')
    headers=handler.headers
    required=['Host','Origin','Content-Length','Content-Type']
    required+=['Cookie','X-CSRF-Token'] if customer else ['Authorization']
    for key in required:
        if len(headers.get_all(key,[]))!=1:
            return reject(403)
    if (headers.get_all('Transfer-Encoding',[]) or headers.get_all('Content-Encoding',[])
        or headers.get('Origin')!=app.origin or len(headers.get_all('Sec-Fetch-Site',[]))>1
        or customer and headers.get_all('Authorization',[])):
        return reject(403)
    # Use the server's original proxy peer check, never forwarded identity.
    app.source_identity(handler.connection,headers)
    env={'REQUEST_METHOD':'POST','PATH_INFO':parsed.path,
         'CONTENT_LENGTH':headers['Content-Length'],'CONTENT_TYPE':headers['Content-Type'],
         'HTTP_HOST':headers['Host'],'HTTP_ORIGIN':headers['Origin'],
         'HTTP_SEC_FETCH_SITE':headers.get('Sec-Fetch-Site','same-origin'),
         'bid.origin':app.origin,'wsgi.input':handler.rfile}
    if customer:
        env.update(HTTP_COOKIE=headers['Cookie'],HTTP_X_CSRF_TOKEN=headers['X-CSRF-Token'])
    else:
        env['HTTP_AUTHORIZATION']=headers['Authorization']
    request_services={}
    def customer_factory():
        if 'customer' not in request_services:
            sources=app.workspace_sources
            if sources.get('saas_factory') is not None:
                if sources.get('saas') is not None or sources.get('customer_saas') is not None:
                    raise PermissionError()
                sources=app.bound_workspace_sources(center)
                if not sources.get('saas') or not callable(sources.get('resolve')):
                    raise PermissionError()
            request_services['customer']=customer_context(center,workspace,sources)
        return request_services['customer']
    def binding(channel,uid,org):
        # Each lookup revalidates the current grant, including changes mid-request.
        return configuration['binding'](center,channel,uid,org)
    member=configuration.get('member')
    service=mount_center(
        center=customer_factory,enterprise=lambda:(center,accounts,services,app.providers),
        resolve_binding=binding,database=configuration['database'],
        sources=configuration.get('sources'),assistant=configuration.get('assistant'),
        member=(lambda scope,uid: member(center,scope,uid)) if member else None)
    status=[]
    payload=service(env,lambda line,_headers:status.append(int(line.split()[0])))
    return handler.reply(status[0],b''.join(payload))
