"""WSGI mount for the authenticated workspace.

Use trusted server configuration for SERVER_NAME, SERVER_PORT and wsgi.url_scheme
or set environ['bid.origin'] to the canonical external origin in host middleware.
Never populate that value from Host, Origin, or forwarded headers. The resolver
must return the host's authenticated session context, not browser identity claims.
"""
from http import HTTPStatus
import json
import math
import re

from .store import StoreError


class Problem(Exception):
    def __init__(self, status, message):
        self.status = status
        self.message = message


def _origin(env):
    expected = env.get("bid.origin")
    if expected is None:
        scheme = env.get("wsgi.url_scheme")
        name, port = env.get("SERVER_NAME"), env.get("SERVER_PORT")
        if scheme not in ("http", "https") or not name or not port:
            return False
        if ":" in name and not name.startswith("["):
            name = f"[{name}]"
        standard = "443" if scheme == "https" else "80"
        expected = f"{scheme}://{name}" + ("" if port == standard else ":" + port)
    if not re.fullmatch(r"https?://[a-zA-Z0-9.\-:\[\]]+", expected):
        return False
    scheme, authority = expected.split("://")
    host = env.get("HTTP_HOST", authority).lower()
    default = ":443" if scheme == "https" else ":80"
    return (host in (authority, authority + default)
            and env.get("HTTP_ORIGIN") == expected
            and env.get("HTTP_SEC_FETCH_SITE", "same-origin") == "same-origin")


def _object(pairs):
    result = dict(pairs)
    if len(result) != len(pairs):
        raise ValueError()
    return result


def _finite(value):
    n = float(value)
    if not math.isfinite(n):
        raise ValueError()
    return n


def _request(env, action):
    if not re.fullmatch(r'application/json(?:\s*;\s*charset\s*=\s*(?:utf-8|"utf-8"))?',
                        env.get("CONTENT_TYPE", "").strip(), re.I):
        raise Problem(415, "请使用 UTF-8 JSON 请求。")
    if env.get("HTTP_CONTENT_ENCODING") or env.get("HTTP_TRANSFER_ENCODING"):
        raise Problem(415, "不支持此传输编码。")
    raw_size = env.get("CONTENT_LENGTH", "")
    if not raw_size:
        raise Problem(411, "缺少请求长度。")
    if not re.fullmatch(r"[0-9]{1,12}", raw_size):
        raise Problem(400, "请求长度无效。")
    size = int(raw_size)
    # The 32 MiB file reader accepts base64 within the JSON envelope.
    if size > (45 * 1024**2 if action == "readFile" else 2_000_000):
        raise Problem(413, "内容过大，请分册办理。")
    raw = env["wsgi.input"].read(size)
    if len(raw) != size:
        raise Problem(400, "请求内容不完整。")
    data = json.loads(raw.decode("utf-8"), object_pairs_hook=_object,
                      parse_float=_finite, parse_constant=_finite)
    if not isinstance(data, dict):
        raise Problem(400, "请求需要一个 JSON 对象。")
    if data.keys() & {"tenant", "company", "project", "roles", "user",
                      "version", "scope", "context", "session"}:
        raise Problem(403, "请从已授权的项目办理。")
    return data


_ERRORS = {
    "conflict": "记录已更新，请核对差异后再保存。",
    "profile_changed": "公司资料已更新，请重新核对后再审标。",
    "locked": "当前版本已锁定，请查询回执或另建修订。",
    "request_reused": "操作编号已使用，请重新读取进度。",
    "save_before_approval": "请先保存修改，再确认定稿。",
    "approval_required": "请先完成审标定稿。",
    "evidence_required": "请补充原平台或纸质签收凭证依据。",
    "not_found": "未找到本版本，请返回项目列表。",
    "forbidden": "无权办理此项操作。",
    "storage_unavailable": "存储暂不可用，请稍后重新读取原记录。",
}


def make_app(service, resolve_context):
    def handle(env):
        # Support both an intact PATH_INFO and a standard WSGI prefix mount.
        path = env.get("SCRIPT_NAME", "") + env.get("PATH_INFO", "")
        match = re.fullmatch(r"(?:/customer/center)?/api/bid/([A-Za-z][A-Za-z0-9_.-]{0,63})", path)
        if not match or env.get("QUERY_STRING"):
            raise Problem(404, "未找到投标入口。")
        if env.get("REQUEST_METHOD") != "POST":
            raise Problem(405, "仅支持 POST。")
        if not _origin(env):
            raise Problem(403, "请从当前工作区重新打开投标页面。")
        context = resolve_context(env)
        if not context:
            raise Problem(401, "登录状态已失效，请重新打开工作区。")
        action = match[1]
        data = _request(env, action)
        return service.invoke(context, action, data)

    def app(environ, start_response):
        try:
            result = handle(environ)
            status = 200
        except Problem as exc:
            status, result = exc.status, {"error": exc.message}
        except StoreError as exc:
            status = exc.status
            result = {"error": _ERRORS.get(exc.code, "请核对投标资料和当前步骤。"),
                      "code": exc.code}
            if status == 409 and exc.current is not None:
                result["detail"] = exc.current
        except PermissionError:
            status, result = 403, {"error": "授权不足或已变化，请重新打开项目。"}
        except (ValueError, TypeError, KeyError, AttributeError, RecursionError, ArithmeticError):
            status, result = 400, {"error": "请核对请求格式、资料、文件大小和当前版本。"}
        except Exception:
            status, result = 500, {"error": "投标服务暂不可用，请先核对原记录。"}
        try:
            payload = json.dumps(result, allow_nan=False, separators=(",", ":")).encode()
        except (TypeError, ValueError, RecursionError):
            status, payload = 500, b'{"error":"response_unavailable"}'
        headers = [("Content-Type", "application/json; charset=utf-8"),
                   ("Content-Length", str(len(payload))),
                   ("Cache-Control", "private, no-store"),
                   ("X-Content-Type-Options", "nosniff"),
                   ("Cross-Origin-Resource-Policy", "same-origin")]
        if status == 405:
            headers.append(("Allow", "POST"))
        start_response(f"{status} {HTTPStatus(status).phrase}", headers)
        return [payload]

    return app
