"""Public customer-center integration. The caller supplies the existing host."""
from urllib.parse import urlsplit

from bid.customer_host import applications, handle
from bid_provider import attach


def bind(app, *, full_profile, workspace, accounts, services, directory,
         database, sources=None, assistant=None, enterprise_path='/customer/center/api/enterprise'):
    """Return (HTTP handler class, detach). Call before the existing listener starts."""
    base = app.handler()
    if app.deployment_profile != full_profile:
        return base, lambda: None
    detach = attach(app.providers, directory=directory, database=database,
                    sources=sources, assistant=assistant)
    config = app.providers.bid_configuration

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
                return handle(self, app, center, workspace, accounts, services, config)
            except PermissionError:
                return super().reply(403, {'error': '请重新核对项目授权。'})
            except (ValueError, KeyError, TypeError):
                return super().reply(400, {'error': '请核对请求。'})
            finally:
                center.db.close()

        def reply(self, status, value, *args, **kwargs):
            # Only extend the original authenticated list; never add an app.
            if (self.path == enterprise_path and self.command == 'POST' and status == 200
                    and isinstance(value, dict) and isinstance(value.get('applications'), list)
                    and getattr(app.providers, 'bid_configuration', None) is config):
                scheme, _, token = self.headers.get('Authorization', '').partition(' ')
                if scheme.lower() != 'bearer' or not token:
                    return super().reply(403, {'error': '请重新登录企业。'})
                center = app.factory()
                try:
                    value = applications(center, accounts, services, token, value)
                finally:
                    center.db.close()
            return super().reply(status, value, *args, **kwargs)

    return BidHandler, detach
