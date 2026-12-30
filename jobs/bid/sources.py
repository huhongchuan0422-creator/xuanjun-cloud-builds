"""Read only operator-approved public feeds. Never load configuration from a request.

BidService(..., sources=build_sources({
    "站点": {"url": "https://feed.example.org/public", "format": "json",
             "hosts": ["feed.example.org", "notice.example.org"]}
}))
JSON accepts an array or {"items": [...]}. RSS 2.0 uses link and pubDate.
No cookies, redirects, proxy environment, customer identifiers or query parameters
from the caller are forwarded. An unavailable feed raises, never returns zero hits.
"""
import http.client
import ipaddress
import json
import re
import socket
import ssl
import time
from urllib.parse import urlsplit

_BYTES = 2_000_000
_NAME = re.compile(r"(?:[a-z0-9](?:[a-z0-9-]{0,61}[a-z0-9])?\.)+[a-z]{2,63}")
_FIELDS = ("title", "issuer", "code", "lot", "url", "date", "revision", "region", "category")


def _domain(name):
    if (not isinstance(name, str) or len(name) > 253 or not _NAME.fullmatch(name)
            or name.endswith((".localhost", ".local", ".internal", ".arpa", ".lan"))):
        raise ValueError("来源必须是明确的公网域名。")
    return name


def _url(value, hosts):
    if (not isinstance(value, str) or not value or len(value) > 1000
            or re.search(r"[^!-~]|\\", value)):
        raise ValueError("公告地址格式无效。")
    u = urlsplit(value)
    if u.scheme != "https" or u.netloc not in hosts or u.fragment or u.path.startswith("//"):
        raise ValueError("地址不在授权 HTTPS 来源内。")
    return u


def _resolve(host):
    # Resolve once, reject mixed public/private responses, then connect to the
    # numeric sockaddr directly. SNI and certificate checks still use the name.
    answers = socket.getaddrinfo(host, 443, type=socket.SOCK_STREAM,
                                 proto=socket.IPPROTO_TCP)
    if not answers:
        raise ValueError("来源域名无法解析。")
    for family, _, _, _, address in answers:
        ip = ipaddress.ip_address(address[0])
        if (not ip.is_global or ip.is_multicast or ip.is_reserved or ip.is_loopback
                or ip.is_link_local or ip.is_unspecified or ip.is_private
                or family not in (socket.AF_INET, socket.AF_INET6)
                or (ip.version == 6 and (ip.ipv4_mapped or ip.sixtofour or ip.teredo
                                         or ip not in ipaddress.ip_network("2000::/3")))):
            raise ValueError("公告来源指向非公网地址。")
    return answers


class _Pinned(http.client.HTTPSConnection):
    def connect(self):
        for family, kind, proto, _, address in _resolve(self.host)[:4]:
            sock = socket.socket(family, kind, proto)
            try:
                sock.settimeout(self.timeout)
                sock.connect(address)
            except OSError:
                sock.close()
                continue
            try:
                self.sock = self._context.wrap_socket(sock, server_hostname=self.host)
            except Exception:
                sock.close()
                raise
            return
        raise ConnectionError("公告来源无法连接。")


def _read(endpoint):
    conn = _Pinned(endpoint.hostname, timeout=5, context=ssl.create_default_context())
    try:
        path = (endpoint.path or "/") + ("?" + endpoint.query if endpoint.query else "")
        conn.request("GET", path, headers={"Accept": "application/json, application/rss+xml, application/xml",
                                           "Accept-Encoding": "identity", "Connection": "close"})
        with conn.getresponse() as response:
            if response.status != 200 or response.getheader("Content-Encoding", "identity") != "identity":
                raise ValueError("公告来源未返回可用正文。")
            length = response.length
            if length is not None and length > _BYTES:
                raise ValueError("公告源正文过大。")
            body = bytearray()
            deadline = time.monotonic() + 12
            while chunk := response.read1(65536):
                body.extend(chunk)
                if len(body) > _BYTES or time.monotonic() > deadline:
                    raise ValueError("公告源超时或正文过大。")
            if length is not None and len(body) != length:
                raise ValueError("公告正文不完整。")
            return bytes(body)
    finally:
        conn.close()


def _parse(body, fmt):
    if fmt == "json":
        payload = json.loads(body)
        if isinstance(payload, dict):
            if payload.get("error") or payload.get("success") is False:
                raise ValueError("来源报告业务异常。")
            payload = payload["items"]
        if not isinstance(payload, list):
            raise ValueError("公告列表格式错误。")
        return payload
    from defusedxml import ElementTree
    root = ElementTree.fromstring(body, forbid_dtd=True)
    if root.tag != "rss" or root.find("channel") is None:
        raise ValueError("需要 RSS 2.0 公告源。")
    return [{"title": item.findtext("title"), "url": item.findtext("link"),
             "issuer": item.findtext("issuer") or item.findtext("author"),
             "date": item.findtext("pubDate"), "code": item.findtext("code"),
             "lot": item.findtext("lot"), "revision": item.findtext("revision"),
             "region": item.findtext("region"), "category": item.findtext("category")}
            for item in root.findall("channel/item")]


def _adapter(config):
    hosts = frozenset(_domain(h) for h in config["hosts"])
    endpoint = _url(config["url"], hosts)
    fmt = config["format"]
    if fmt not in ("json", "rss") or len(hosts) > 16:
        raise ValueError("公告源格式或域名数量不受支持。")

    def fetch(scope, query):
        terms = str(query)[:180].casefold().split()
        hits = []
        checked = {endpoint.hostname}
        try:
            rows = _parse(_read(endpoint), fmt)
            if len(rows) > 5000:
                raise ValueError("请缩小公告源范围。")
            for row in rows:
                if not isinstance(row, dict):
                    raise ValueError("公告格式错误。")
                item = {}
                for field in _FIELDS:
                    value = row.get(field)
                    if value is not None and type(value) not in (str, int):
                        raise ValueError("公告字段类型错误。")
                    item[field] = "" if value is None else str(value).strip()
                    if len(item[field]) > 1000:
                        raise ValueError("公告字段过长。")
                if not item["title"]:
                    raise ValueError("缺少公告名称。")
                target = _url(item["url"], hosts)
                if target.hostname not in checked:
                    _resolve(target.hostname)
                    checked.add(target.hostname)
                region = item.pop("region").casefold()
                category = item.pop("category").casefold()
                text = " ".join((category, item["title"], item["issuer"], item["code"], item["lot"])).casefold()
                places = (region, re.sub(r"[省市区县]$", "", region))
                if all(term in text or term in region or
                       any(len(place) >= 2 and term.startswith(place) and term[len(place):] in text
                           for place in places) for term in terms):
                    hits.append(item)
            return hits
        except Exception:
            raise ValueError("公告来源暂不可用，请核对授权、网络和数据格式。") from None
    return fetch


def build_sources(config: dict) -> dict:
    """Call once at startup with trusted operator configuration only."""
    return {site: _adapter(settings) for site, settings in config.items()}
