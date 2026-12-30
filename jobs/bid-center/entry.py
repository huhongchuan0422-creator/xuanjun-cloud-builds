"""Public customer-center integration. The caller supplies the existing host."""
from copy import copy
from contextlib import nullcontext
from pathlib import Path
from urllib.parse import urlsplit

from bid.customer_host import applications, handle
from bid_provider import BidDirectory, RegisteredPilot, attach


def connect(app, *, query, active_member, **options):
    """Compose the existing center listener from its live directory callbacks."""
    return bind(app, directory=BidDirectory(query, active_member), **options)


def connect_registered(app, *, policy_path, isolated_root, **options):
    """Use the controlled directory export without writing account or order records."""
    policy = RegisteredPilot(app.factory, policy_path)
    if Path(isolated_root).resolve() in policy.path.resolve().parents:
        raise ValueError('Operator policy must be outside the writable bid directory')
    return connect_limited(app, query=policy.query, active_member=policy.active_member,
                           allowed=policy.allowed, isolated_root=isolated_root,
                           request_scope=policy.using, **options)


def connect_limited(app, *, query, active_member, allowed, isolated_root, **options):
    """The host supplies a private data directory and live account assignments."""
    root = Path(isolated_root)
    if not root.is_absolute() or root.resolve() != root or not root.is_dir():
        raise ValueError('Independent data directory required')
    database = root / 'bid-pilot.sqlite3'
    if database.is_symlink() or (database.exists() and database.stat().st_nlink != 1):
        raise ValueError('Independent database required')

    def member(tenant, company, project, user):
        key = (tenant, company, project, user)
        return allowed(*key) is True and active_member(*key) is True

    return bind(app, directory=BidDirectory(query, member), limited=True,
                database=str(database), **options)


def bind(app, *, full_profile, workspace, accounts, services, directory,
         database, sources=None, assistant=None, enterprise_path='/customer/center/api/enterprise',
         limited=False, request_scope=nullcontext):
    """Return (request handler, detach). Call before the existing listener starts."""
    base = app.handler()
    if app.deployment_profile != full_profile:
        return base, lambda: None
    detach = attach(app.providers, directory=directory, database=database,
                    sources=sources, assistant=assistant)
    config = app.providers.bid_configuration
    config['request_scope'] = request_scope
    if limited:
        config['limited_directory'] = directory
    def handler(host, parent):
        return _handler(host, parent, config, workspace, accounts, services, enterprise_path)

    sources_for_host = getattr(app, 'workspace_sources', {})
    make_saas = sources_for_host.get('customer_saas')
    if (make_saas is None or sources_for_host.get('saas_factory') is not None
            or not getattr(workspace, 'PATH', None)):
        return handler(app, base), detach

    def connection(request, address, server):
        host = copy(app)
        host.workspace_sources = dict(sources_for_host)

        def factory():
            center = app.factory()
            try:
                if sources_for_host.get('saas') is not None:
                    raise PermissionError()
                service = make_saas(center)
                if getattr(service, 'center', None) is not center:
                    raise PermissionError()
                host.workspace_sources = dict(sources_for_host, saas=service)
                del host.workspace_sources['customer_saas']
                return center
            except Exception:
                center.db.close()
                raise

        parent = host.handler()
        class ScopedHandler(handler(host, parent)):
            def execute(self):
                host.factory = factory if self.path == workspace.PATH else app.factory
                host.workspace_sources = dict(sources_for_host)
                return super().execute()
        return ScopedHandler(request, address, server)

    return connection, detach


def _handler(app, base, config, workspace, accounts, services, enterprise_path):
    limited = config.get('limited_directory')

    def assignment(channel, user, company=None):
        if getattr(app.providers, 'bid_configuration', None) is not config:
            return None
        try:
            return limited.resolve(channel, user, company)
        except Exception:
            # A directory outage must not take unrelated applications offline.
            return None

    def enterprise_rows(center, token, value):
        with config['request_scope'](center), center.tx():
            member = accounts.current(center, accounts.digest(token.encode()))
            grant = None if member['initial'] else assignment('enterprise', member['id'], member['org'])
            catalog = services.application_catalog(center.db)
            rows = []
            for row in value['applications']:
                item = catalog.get(row.get('subject')) or {}
                if item.get('product') == 'bid':
                    if grant and item.get('org') == member['org'] and grant['subject'] == row['subject']:
                        rows.append(dict(row, product='bid'))
                elif row.get('product') != 'bid':
                    rows.append(row)
            return dict(value, applications=rows)

    class BidHandler(base):
        def end_headers(self):
            # Rejections can precede reading the POST body. Match the center's
            # one-request connection lifecycle even on persistent HTTP hosts.
            if getattr(self, '_bid_request', False):
                self.close_connection = True
                if not getattr(self, '_bid_close_sent', False):
                    self.send_header('Connection', 'close')
            return super().end_headers()

        def send_header(self, key, value):
            if key.lower() == 'connection' and str(value).lower() == 'close':
                self._bid_close_sent = True
            return super().send_header(key, value)

        def execute(self):
            if not self.path.startswith(('/api/bid/', '/customer/center/api/bid/')):
                return super().execute()
            self._bid_request = True
            if getattr(app.providers, 'bid_configuration', None) is not config:
                return super().reply(503, {'error': '投标服务已停用。'})
            self.connection.settimeout(30)
            if self.command != 'POST' or self.headers.get_all('Origin', []) != [app.origin]:
                return super().reply(403, {'error': '请从原工作区办理。'})
            if self.headers.get_all('Host', []) != [urlsplit(app.origin).netloc]:
                return super().reply(403, {'error': '工作区不匹配。'})
            center = app.factory()
            try:
                with config['request_scope'](center):
                    return handle(self, app, center, workspace, accounts, services, config)
            except PermissionError:
                return super().reply(403, {'error': '请重新核对项目授权。'})
            except (ValueError, KeyError, TypeError):
                return super().reply(400, {'error': '请核对请求。'})
            finally:
                try:
                    if getattr(center, '_saas_request', None) is not None:
                        from scripts.saas_controlled_factory import release
                        release(center)
                finally:
                    center.db.close()

        def reply(self, status, value, *args, **kwargs):
            if (limited and self.path == getattr(workspace, 'PATH', '/customer/center/api/workspace')
                    and status == 200 and isinstance(value, dict)
                    and isinstance(value.get('purchases'), list)
                    and any(p.get('key') == 'bid' for p in value['purchases'])):
                grant = assignment('customer', value.get('user_id'))
                if not grant or not any(p.get('id') == grant['project'] and
                                        p.get('revision') == grant['revision']
                                        for p in value.get('projects', [])):
                    value = dict(value, purchases=[p for p in value['purchases'] if p.get('key') != 'bid'])
            # Only extend the original authenticated list; never add an app.
            if (self.path == enterprise_path and self.command == 'POST' and status == 200
                    and isinstance(value, dict) and isinstance(value.get('applications'), list)
                    and (limited or getattr(app.providers, 'bid_configuration', None) is config)):
                scheme, _, token = self.headers.get('Authorization', '').partition(' ')
                if scheme.lower() != 'bearer' or not token:
                    return super().reply(403, {'error': '请重新登录企业。'})
                center = app.factory()
                try:
                    value = (enterprise_rows(center, token, value) if limited else
                             applications(center, accounts, services, token, value))
                finally:
                    center.db.close()
            return super().reply(status, value, *args, **kwargs)

    return BidHandler
