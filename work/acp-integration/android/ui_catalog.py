"""Package approved Android UI copy without changing message or tenant data."""

from pathlib import Path
import json
import re
from xml.etree import ElementTree


ROOT = Path(__file__).resolve().parents[3]
LOCALE_DIR = ROOT / "work/desktop-center-1219/entitlements/enterprise-windows"
NAVIGATION = ROOT / "shared-modules/xj3/windows/languages.txt"
TABLE_NAMES = ("navigation", "account", "wallet", "cashier", "settings", "meeting", "invitation")
EQUIVALENT = {
    "返回聊天历史": "返回聊天",
    "所选时段暂无账单": "所选时段暂无账单。",
    "原账单": "原金额",
    "待付": "待付金额",
    "未付款": "待付款",
    "实收已全部退回": "已全退",
    "忘记密码？": "忘记密码",
    "重置密码": "重设密码",
    "请描述问题，不要填写密码或验证码": "请描述遇到的问题，不要填写密码或验证码。",
    "请输入邮箱地址和密码。": "请输入邮箱和密码。",
    "请求未确认，请检查网络并刷新核对。": "请求未确认，请检查连接后刷新核对。",
    "未识别到唯一注册号，请截取注册号区域重试。": "未识别到唯一注册号，请截取执照号码所在区域重试。",
    "服务端尚未支持本地保存，消息保留在本机。": "当前服务尚未支持本地保存，消息保留在本机。",
    "当前聊天附件": "聊天附件",
}


def _table(path):
    return [line.split("|") for line in path.read_text(encoding="utf-8-sig").splitlines()]


def package_catalog(res):
    nav = _table(NAVIGATION)
    locales = [row[0] for row in nav]
    catalogs = {locale: {} for locale in locales}
    resources = [LOCALE_DIR / f"enterprise-{name}-locales.txt" for name in TABLE_NAMES]
    resources.extend(Path(__file__).with_name(name) for name in ("ui-general-locales.txt", "ui-wallet-locales.txt", "ui-native-workspace-locales.txt"))
    for resource in resources:
        keys, *rows = _table(resource)
        if [row[0] for row in rows] != locales or len(set(keys)) != len(keys):
            raise ValueError(f"Incompatible Android locale table: {resource.name}")
        for row in rows:
            if len(row) != len(keys):
                raise ValueError(f"Incomplete Android locale: {resource.name}/{row[0]}")
            for key, value in zip(keys[1:], row[1:]):
                if key in ("信用额度", "可用信用"):
                    continue
                if not value.strip() or sorted(re.findall(r"\{\d+\}", key)) != sorted(re.findall(r"\{\d+\}", value)):
                    raise ValueError(f"Invalid Android copy: {resource.name}/{row[0]}/{key}")
                catalogs[row[0]].setdefault(key, value)
    for row in nav:
        catalogs[row[0]]["__xj_language_name__"] = row[1]
        for key, value in zip(nav[0][2:], row[2:]):
            catalogs[row[0]].setdefault(key, value)
    for locale, catalog in catalogs.items():
        if locale == "en":
            for label, translation in {
                "账号": "Account",
                "邮箱验证码": "Email verification code",
                "注册并登录": "Create account and sign in",
                "请输入邮箱验证码。": "Enter the email verification code.",
                "两次输入的新密码不一致。": "The new passwords do not match.",
                "请输入账号和密码。": "Enter your account and password.",
                "显示密码": "Show password",
                "隐藏密码": "Hide password",
            }.items():
                catalog.setdefault(label, translation)
        for source, canonical in EQUIVALENT.items():
            catalog.setdefault(source, source if locale == "zh-cn" else catalog[canonical])
        estimate = catalog["本期维护费预估 · 基础费 {0} · 员工席位 {1} · 可抵 {2} · 预计应付 {3}"].split(" · ")
        voucher = catalog["企业专属抵扣券 · 剩余 {0} · 长期有效"].split(" · ")
        remaining = catalog["剩余 {0} 次 · 本次提交使用 1 次"].split(" · ")
        duration = catalog["{0} 期 · {1} 天"].split(" · ")
        if list(map(len, (estimate,voucher,remaining,duration))) != [5,3,2,2]:
            raise ValueError(f"Invalid grouped billing copy: {locale}")
        catalog["本期维护费预估　基础费 {0}　员工席位 {1}"] = " · ".join(estimate[:3])
        catalog["预计抵扣 {0}　预计应付 {1}"] = " · ".join(estimate[3:]).replace("{2}", "{0}").replace("{3}", "{1}")
        catalog["企业抵扣券余额 {0}"] = " · ".join(voucher[:2])
        catalog["剩余 {0} 次"] = remaining[0]
        catalog["{0} 天"] = duration[1].replace("{1}", "{0}")
        if locale == "zh-cn":
            for key in ("本期维护费预估　基础费 {0}　员工席位 {1}", "预计抵扣 {0}　预计应付 {1}", "企业抵扣券余额 {0}"):
                catalog[key] = key
    config = res / "xml" / "xj_locales.xml"
    config.parent.mkdir(parents=True, exist_ok=True)
    namespace = "http://schemas.android.com/apk/res/android"
    ElementTree.register_namespace("android", namespace)
    tag = ElementTree.Element("locale-config")
    for locale in locales:
        ElementTree.SubElement(tag, "locale", {f"{{{namespace}}}name": {
            "zh-cn": "zh-Hans", "zh-hant": "zh-Hant",
        }.get(locale, locale)})
    ElementTree.ElementTree(tag).write(config, encoding="utf-8", xml_declaration=True)
    return json.dumps(catalogs, ensure_ascii=False, separators=(",", ":")).encode("utf-8")
