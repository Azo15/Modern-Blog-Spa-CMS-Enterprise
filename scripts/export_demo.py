"""Export public Razor responses from a running read-only XSPA instance."""
from html import unescape
from pathlib import Path
import re
import shutil
import sys
from urllib.parse import urlsplit
from urllib.request import urlopen

ROOT = Path(__file__).resolve().parents[1]
ASSET_DIRS = {"css", "fonts", "img", "js", "lib"}
PUBLIC_ROUTES = ("/", "/hakkimizda", "/hizmetler", "/yapilan-isler", "/gorsel-galerisi")
ATTR = re.compile(r'\b(href|src|action|data-src)="([^"]*)"')
UNAVAILABLE = """<!doctype html><html lang="tr"><meta charset="utf-8">
<meta name="viewport" content="width=device-width,initial-scale=1">
<title>XSPA Demo</title><main><h1>Bu işlem demoda kapalı</h1>
<p>Randevu, oturum, yorum yazma ve sunucu sorguları için tam sürümü yerelde çalıştırın.</p>
<a href="./">XSPA ana sayfasına dön</a> ·
<a href="https://github.com/Azo15/Modern-Blog-Spa-CMS-Enterprise#readme">Kaynak kodu</a></main></html>"""


def filename(route):
    return "index.html" if route == "/" else route.strip("/").replace("/", "-") + ".html"


def export(base, destination):
    def load(route):
        with urlopen(base + route, timeout=30) as response:
            return response.read().decode("utf-8")

    pages = {route: load(route) for route in PUBLIC_ROUTES}
    if "Salt okunur XSPA demosu" not in pages["/"]:
        raise RuntimeError("Kaynak uygulamayı Demo__ReadOnly=true ile başlatın.")
    for route in sorted(set(re.findall(r'href="(/(?:hizmetler/\d+|yapilan-isler/[a-z0-9-]+))"', "".join(pages.values())))):
        pages[route] = load(route)

    def rewrite(match):
        attr, value = match.groups()
        if value.startswith(("tel:", "mailto:", "https://wa.me/")):
            return f'{attr}="./demo-kisitlari.html"'
        if not value.startswith("/") or value.startswith("//"):
            return match[0]
        url = urlsplit(unescape(value))
        path = url.path
        prefix = path.lstrip("/").split("/")[0]
        if prefix in ASSET_DIRS or path == "/favicon.ico":
            return f'{attr}=".{value}"'
        if path == "/ana-sayfa":
            path = "/"
        name = filename(path) if path in pages and not url.query and attr != "action" else "demo-kisitlari.html"
        fragment = "#" + url.fragment if url.fragment else ""
        return f'{attr}="./{name}{fragment}"'

    destination.mkdir(parents=True, exist_ok=True)
    wwwroot = ROOT / "WebUI" / "wwwroot"
    for directory in ASSET_DIRS:
        shutil.copytree(wwwroot / directory, destination / directory, dirs_exist_ok=True)
    shutil.copyfile(wwwroot / "favicon.ico", destination / "favicon.ico")
    fonts = destination / "fonts" / "fonts.css"
    fonts.write_text(fonts.read_text(encoding="utf-8").replace("url(/fonts/", "url(./"), encoding="utf-8")
    (destination / "demo-kisitlari.html").write_text(UNAVAILABLE, encoding="utf-8")
    for route, html in pages.items():
        html = ATTR.sub(rewrite, html)
        html = re.sub(r'<meta\s+name="(?:csrf-token|request-verification-token)"[^>]*>', '', html, flags=re.I)
        html = re.sub(r'<input[^>]*name="__RequestVerificationToken"[^>]*>', '', html, flags=re.I)
        # The export is a snapshot. Visit and CSS-only interactions still work.
        html = re.sub(r'<form\b([^>]*)>(.*?)</form>', r'<form\1><fieldset disabled>\2</fieldset></form>', html, flags=re.S | re.I)
        (destination / filename(route)).write_text(html, encoding="utf-8")


if __name__ == "__main__":
    export(sys.argv[1].rstrip("/"), Path(sys.argv[2]))
