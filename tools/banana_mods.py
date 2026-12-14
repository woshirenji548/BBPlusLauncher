#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""
banana_mods.py —— 香蕉网（GameBanana）Baldi's Basics 模组抓取 / 下载工具

给 BB+ 启动器（BBPlusLauncher）用：点一个模组就能拿到它的封面图、名字、版本、
前置模组，点下载就把 zip 拉回本地。

只用标准库，Windows 自带 Python 3.8+ 直接能跑。

用法
    python banana_mods.py list                     列出 BB+ 模组（默认第 1 页）
    python banana_mods.py list --page 2 --sort new
    python banana_mods.py list --game bbc
    python banana_mods.py detail 741206            看单个模组：图 / 版本 / 前置
    python banana_mods.py download 741206          下载（自动挑最新文件）
    python banana_mods.py download 741206 --file 1933622
    python banana_mods.py cache --pages 3          把前 3 页的详情全抓下来（含图片）
    python banana_mods.py serve                    起本地接口给启动器调用
    python banana_mods.py selftest                 联网自检

任何命令追加 --json 都输出机器可读 JSON。

数据存放（脚本同级）
    mods/mods.json          列表 + 详情缓存
    mods/images/*.jpg|png   模组封面图
    mods/downloads/*.zip    下载下来的模组包
"""

import argparse
import hashlib
import json
import os
import re
import sys
import time
import urllib.error
import urllib.parse
import urllib.request
from datetime import datetime, timezone

API = "https://gamebanana.com/apiv11"
UA = "BBPlusLauncher/1.0 (+mod browser; python-urllib)"
HERE = os.path.dirname(os.path.abspath(__file__))
DATA = os.path.join(HERE, "mods")
IMG_DIR = os.path.join(DATA, "images")
DL_DIR = os.path.join(DATA, "downloads")
INDEX = os.path.join(DATA, "mods.json")

# 香蕉网的游戏分区 ID
GAMES = {
    "bbplus": {"id": 26199, "name": "Baldi's Basics Plus", "short": "BB+"},
    "bbc": {"id": 6476, "name": "Baldi's Basics Classic", "short": "BBC"},
    "bbcr": {"id": 6476, "name": "Baldi's Basics Classic Remastered", "short": "BBCR"},
}

SORTS = ("default", "new", "popular", "updated")
CACHE_TTL = 6 * 3600  # 详情缓存 6 小时


# --------------------------------------------------------------------------- #
# 基础工具
# --------------------------------------------------------------------------- #

def _ensure_dirs():
    for d in (DATA, IMG_DIR, DL_DIR):
        os.makedirs(d, exist_ok=True)


def _now():
    return int(time.time())


def http_get(url, timeout=40, retries=3, referer=None):
    """GET 一段内容（bytes），失败重试。香蕉网偶尔握手超时。"""
    last = None
    for i in range(retries):
        try:
            headers = {"User-Agent": UA, "Accept": "*/*"}
            if referer:
                headers["Referer"] = referer
            req = urllib.request.Request(url, headers=headers)
            with urllib.request.urlopen(req, timeout=timeout) as resp:
                return resp.read()
        except Exception as exc:  # noqa: BLE001
            last = exc
            time.sleep(1.5 * (i + 1))
    raise RuntimeError("请求失败 %s：%s" % (url, last))


def api_get(path, timeout=40, retries=3):
    url = path if path.startswith("http") else API + path
    raw = http_get(url, timeout=timeout, retries=retries)
    return json.loads(raw.decode("utf-8", "replace"))


def _have_curl():
    from shutil import which
    return which("curl") is not None


def _progress(done, total):
    if total:
        pct = min(99, done * 100 // total)
        sys.stderr.write("\r  下载中 %d%%  %.1f / %.1f MB" % (
            pct, done / 1048576, total / 1048576))
    else:
        sys.stderr.write("\r  下载中 %.1f MB" % (done / 1048576))
    sys.stderr.flush()


def _curl_download(url, dest, referer=None, expected=None, progress=True):
    """用系统 curl 下载，断了就 -C - 续传（香蕉网对 python 的 TLS 会卡，curl 稳一些）。"""
    import subprocess
    tmp = dest + ".part"
    last = None
    for attempt in range(8):
        have = os.path.getsize(tmp) if os.path.exists(tmp) else 0
        if expected and have >= expected:
            break
        cmd = ["curl", "-sSL", "--connect-timeout", "20", "--max-time", "900",
               "-A", UA, "-e", referer or "https://gamebanana.com/", "-o", tmp]
        if have:
            cmd += ["-C", "-"]
        cmd.append(url)
        code = 0
        try:
            proc = subprocess.run(cmd, timeout=950)
            code = proc.returncode
        except Exception as exc:  # noqa: BLE001
            last = exc
            code = -1
        size = os.path.getsize(tmp) if os.path.exists(tmp) else 0
        if code == 33 and size:          # 服务器不支持续传：清空重下
            os.remove(tmp)
            last = "服务器不支持续传，整包重下"
            continue
        if code == 0 and (not expected or size >= expected):
            os.replace(tmp, dest)
            return dest, size
        if code == 0 and expected and size < expected:
            last = "只拿到 %s / %s" % (human_size(size), human_size(expected))
        else:
            last = "curl 退出码 %s（已下 %s）" % (code, human_size(size))
        if progress:
            sys.stderr.write("\r  第 %d 次中断：%s，续传\n" % (attempt + 1, last))
        time.sleep(1.5 * (attempt % 3 + 1))
    size = os.path.getsize(tmp) if os.path.exists(tmp) else 0
    if expected and size < expected:
        raise RuntimeError("curl 下载失败：%s" % last)
    if os.path.exists(tmp):
        os.replace(tmp, dest)
    return dest, size


def _urllib_download(url, dest, referer=None, expected=None, progress=True):
    """纯标准库下载，拿不全就整包重来。"""
    tmp = dest + ".part"
    last = None
    for attempt in range(2):
        if os.path.exists(tmp):
            os.remove(tmp)
        headers = {"User-Agent": UA, "Referer": referer or "https://gamebanana.com/",
                   "Accept": "*/*", "Accept-Encoding": "identity"}
        try:
            req = urllib.request.Request(url, headers=headers)
            with urllib.request.urlopen(req, timeout=30) as resp, open(tmp, "wb") as fh:
                length = int(resp.headers.get("Content-Length") or 0) or (expected or 0)
                done = 0
                while True:
                    chunk = resp.read(262144)
                    if not chunk:
                        break
                    fh.write(chunk)
                    done += len(chunk)
                    if progress:
                        _progress(done, length)
            if progress:
                sys.stderr.write("\r" + " " * 64 + "\r")
        except Exception as exc:  # noqa: BLE001
            last = exc
            continue
        size = os.path.getsize(tmp) if os.path.exists(tmp) else 0
        if expected and size < expected:
            last = "只拿到 %s / %s" % (human_size(size), human_size(expected))
            continue
        os.replace(tmp, dest)
        return dest, size
    raise RuntimeError("标准库下载失败：%s" % last)


def download_file(url, dest, referer=None, expected=None, progress=True):
    """有 curl 就先用 curl（香蕉网对 python 的 TLS 会卡），没有再用标准库。"""
    errors = []
    if _have_curl():
        try:
            return _curl_download(url, dest, referer=referer, expected=expected, progress=progress)
        except Exception as exc:  # noqa: BLE001
            errors.append("curl: %s" % exc)
    try:
        return _urllib_download(url, dest, referer=referer, expected=expected, progress=progress)
    except Exception as exc:  # noqa: BLE001
        errors.append("urllib: %s" % exc)
    raise RuntimeError("下载失败（%s）" % "；".join(errors))


# --------------------------------------------------------------------------- #
# 本地索引 / 小工具
# --------------------------------------------------------------------------- #

def _load_index():
    if not os.path.exists(INDEX):
        return {"lists": {}, "details": {}}
    try:
        with open(INDEX, "r", encoding="utf-8") as fh:
            data = json.load(fh)
        data.setdefault("lists", {})
        data.setdefault("details", {})
        return data
    except Exception:  # noqa: BLE001
        return {"lists": {}, "details": {}}


def _save_index(index):
    _ensure_dirs()
    tmp = INDEX + ".tmp"
    with open(tmp, "w", encoding="utf-8") as fh:
        json.dump(index, fh, ensure_ascii=False, indent=2)
    os.replace(tmp, INDEX)


def human_size(num):
    if not num:
        return "?"
    num = float(num)
    for unit in ("B", "KB", "MB", "GB"):
        if num < 1024 or unit == "GB":
            return ("%.0f %s" % (num, unit)) if unit == "B" else ("%.1f %s" % (num, unit))
        num /= 1024.0
    return "?"


def strip_html(text, limit=400):
    if not text:
        return ""
    text = re.sub(r"<br\s*/?>", "\n", str(text))
    text = re.sub(r"<[^>]+>", "", text)
    text = (text.replace("&nbsp;", " ").replace("&amp;", "&")
                .replace("&quot;", '"').replace("&#39;", "'")
                .replace("&lt;", "<").replace("&gt;", ">"))
    text = re.sub(r"\n{3,}", "\n\n", text).strip()
    return text[:limit]


# --------------------------------------------------------------------------- #
# 图片
# --------------------------------------------------------------------------- #

def _image_urls(media):
    """从 _aPreviewMedia 里拿大图（取前 4 张）。"""
    urls = []
    for img in (media or {}).get("_aImages") or []:
        base = img.get("_sBaseUrl")
        name = img.get("_sFile")
        if base and name:
            urls.append("%s/%s" % (base.rstrip("/"), name))
    return urls[:4]


def cache_image(url, mod_id):
    """把封面图落到本地，返回本地路径。"""
    if not url:
        return None
    _ensure_dirs()
    ext = os.path.splitext(urllib.parse.urlparse(url).path)[1] or ".jpg"
    if ext.lower() not in (".jpg", ".jpeg", ".png", ".gif", ".webp"):
        ext = ".jpg"
    name = "%s_%s%s" % (mod_id, hashlib.md5(url.encode()).hexdigest()[:10], ext)
    path = os.path.join(IMG_DIR, name)
    if os.path.exists(path) and os.path.getsize(path) > 1024:
        return path
    try:
        download_file(url, path, referer="https://gamebanana.com/", progress=False)
        if os.path.getsize(path) < 512:
            os.remove(path)
            return None
        return path
    except Exception:  # noqa: BLE001
        return None


# --------------------------------------------------------------------------- #
# 列表 / 详情
# --------------------------------------------------------------------------- #

def fetch_list(game="bbplus", page=1, sort="default", per_page=20, use_cache=True):
    game = game.lower()
    if game not in GAMES:
        raise SystemExit("不认识的游戏：%s（可选 %s）" % (game, ", ".join(GAMES)))
    if sort not in SORTS:
        sort = "default"

    key = "%s|%s|%s" % (game, sort, page)
    index = _load_index()
    cached = index["lists"].get(key)
    if use_cache and cached and _now() - cached.get("_ts", 0) < CACHE_TTL:
        return cached["items"]

    gid = GAMES[game]["id"]
    url = ("%s/Game/%d/Subfeed?_nPage=%d&_sSort=%s&_csvModelInclusions=Mod&_nPerpage=%d"
           % (API, gid, page, sort, per_page))
    data = api_get(url)

    items = []
    for rec in data.get("_aRecords") or []:
        if rec.get("_sModelName") != "Mod":
            continue
        imgs = _image_urls(rec.get("_aPreviewMedia"))
        items.append({
            "id": rec.get("_idRow"),
            "name": rec.get("_sName"),
            "version": (rec.get("_sVersion") or "").strip(),
            "url": rec.get("_sProfileUrl"),
            "thumb": imgs[0] if imgs else None,
            "image": imgs[0] if imgs else None,
            "like": rec.get("_nLikeCount") or 0,
            "views": rec.get("_nViewCount") or 0,
            "date": rec.get("_tsDateUpdated") or rec.get("_tsDateAdded"),
            "has_files": rec.get("_bHasFiles"),
            "submitter": ((rec.get("_aSubmitter") or {}).get("_sName") or "").strip(),
            "category": ((rec.get("_aRootCategory") or {}).get("_sName") or "").strip(),
        })

    index["lists"][key] = {"_ts": _now(), "items": items}
    _save_index(index)
    return items


def search_mods(keyword, with_version=False, limit=8):
    """按关键字在香蕉网里搜模组。启动器的「更新」按钮用它查最新版本。"""
    keyword = (keyword or "").strip()
    if not keyword:
        return []
    query = urllib.parse.urlencode({
        "_sSearchString": keyword,
        "_sModelName": "Mod",
        "_nPerPage": limit,
    })
    data = api_get("%s/Util/Search/Results?%s" % (API, query))

    items = []
    for rec in data.get("_aRecords") or []:
        if rec.get("_sModelName") != "Mod":
            continue
        mod_id = rec.get("_idRow")
        items.append({
            "id": mod_id,
            "name": rec.get("_sName"),
            "version": (rec.get("_sVersion") or "").strip(),
            "url": rec.get("_sProfileUrl") or ("https://gamebanana.com/mods/%s" % mod_id),
            "game": ((rec.get("_aGame") or {}).get("_sName") or "").strip(),
            "submitter": ((rec.get("_aSubmitter") or {}).get("_sName") or "").strip(),
        })

    if with_version:
        for it in items[:3]:
            if it.get("version"):
                continue
            try:
                detail = fetch_detail(it["id"], download_images=False)
                it["version"] = (detail.get("version") or "").strip()
            except Exception:  # noqa: BLE001
                pass

    return items


def fetch_detail(mod_id, download_images=True, use_cache=True, max_age=CACHE_TTL):
    mod_id = int(mod_id)
    index = _load_index()
    cached = index["details"].get(str(mod_id))
    if use_cache and cached and _now() - cached.get("_ts", 0) < max_age:
        # 本地图片被删过就重新抓，别把死路径交给界面
        locals_ = (cached["data"].get("local_images") or [])
        if not locals_ or all(os.path.exists(x) for x in locals_):
            return cached["data"]

    data = api_get("/Mod/%d/ProfilePage" % mod_id)

    imgs = _image_urls(data.get("_aPreviewMedia"))
    local_imgs = []
    if download_images:
        for url in imgs:
            path = cache_image(url, mod_id)
            if path:
                local_imgs.append(path)

    files = []
    for fh in data.get("_aFiles") or []:
        if fh.get("_bIsArchived"):
            continue
        files.append({
            "id": fh.get("_idRow"),
            "name": fh.get("_sFile"),
            "version": (fh.get("_sVersion") or "").strip(),
            "size": fh.get("_nFilesize") or 0,
            "download_url": fh.get("_sDownloadUrl"),
            "note": strip_html(fh.get("_sDescription") or "", 120),
        })
    archived = []
    for fh in data.get("_aArchivedFiles") or []:
        archived.append({"id": fh.get("_idRow"), "name": fh.get("_sFile"),
                         "version": (fh.get("_sVersion") or "").strip()})

    # 前置模组：香蕉网的 _aRequirements 一般是 [[名字, 链接], ...]
    requires = []
    for req in data.get("_aRequirements") or []:
        name, url = None, None
        if isinstance(req, (list, tuple)) and len(req) >= 1:
            name = str(req[0])
            url = str(req[1]) if len(req) > 1 else None
        elif isinstance(req, dict):
            name = req.get("_sName") or req.get("name")
            url = req.get("_sUrl") or req.get("url")
        if not name:
            continue
        rid = None
        if url:
            m = re.search(r"/mods/(\d+)", url)
            if m:
                rid = int(m.group(1))
        requires.append({"name": name, "url": url, "id": rid})

    credits = []
    for group in data.get("_aCredits") or []:
        for author in group.get("_aAuthors") or []:
            credits.append({"name": author.get("_sName"),
                            "role": author.get("_sRole"),
                            "avatar": author.get("_sAvatarUrl")})

    text = strip_html(data.get("_sText") or "", 1200)

    version = (data.get("_sVersion") or "").strip()
    if not version and files:
        version = files[0].get("version") or ""

    detail = {
        "id": mod_id,
        "name": data.get("_sName"),
        "version": version,
        "url": data.get("_sProfileUrl"),
        "game": (data.get("_aGame") or {}).get("_sName"),
        "category": (((data.get("_aCategory") or {}).get("_sName")) or "").strip(),
        "submitter": ((data.get("_aSubmitter") or {}).get("_sName") or "").strip(),
        "images": imgs,
        "local_images": local_imgs,
        "requires": requires,
        "advanced_requirements": bool(data.get("_bAdvancedRequirementsExist")),
        "files": files,
        "archived_files": archived,
        "download_url": data.get("_sDownloadUrl"),
        "downloads": data.get("_nDownloadCount") or 0,
        "like": data.get("_nLikeCount") or 0,
        "views": data.get("_nViewCount") or 0,
        "credits": credits,
        "text": text,
        "modified": data.get("_tsDateModified"),
    }

    index["details"][str(mod_id)] = {"_ts": _now(), "data": detail}
    _save_index(index)
    return detail


# --------------------------------------------------------------------------- #
# 下载
# --------------------------------------------------------------------------- #

def safe_filename(name, fallback):
    name = name or fallback
    name = re.sub(r"[\\/:*?\"<>|]+", "_", name).strip() or fallback
    return name


def download_mod(mod_id, file_id=None, out_dir=None, quiet=False):
    detail = fetch_detail(mod_id, download_images=False)
    files = detail.get("files") or []
    if not files:
        raise SystemExit("这个模组没有可下载文件（%s）" % detail.get("url"))

    chosen = None
    if file_id:
        for fh in files:
            if int(fh["id"]) == int(file_id):
                chosen = fh
                break
        if chosen is None:
            raise SystemExit("模组里没有文件 id %s" % file_id)
    else:
        chosen = files[0]

    dest_dir = out_dir or DL_DIR
    os.makedirs(dest_dir, exist_ok=True)
    fname = safe_filename(chosen.get("name"), "mod_%s.zip" % mod_id)
    dest = os.path.join(dest_dir, fname)

    url = chosen.get("download_url") or "https://gamebanana.com/mods/download/%d" % int(mod_id)
    if not quiet:
        print("下载 %s（%s，%s）" % (detail["name"], chosen.get("version") or "无版本号",
                                 human_size(chosen.get("size"))))
    path, size = download_file(url, dest, referer=detail.get("url"),
                                expected=chosen.get("size"), progress=not quiet)
    if not quiet:
        print("已保存：%s（%s）" % (path, human_size(size)))
    return {"path": path, "size": size, "file": chosen, "mod": {"id": mod_id, "name": detail["name"]}}


# --------------------------------------------------------------------------- #
# 批量缓存 / 本地接口
# --------------------------------------------------------------------------- #

def cache_pages(game="bbplus", pages=1, sort="default", with_images=True):
    total = 0
    for page in range(1, pages + 1):
        items = fetch_list(game=game, page=page, sort=sort)
        print("第 %d 页：%d 个模组" % (page, len(items)))
        for it in items:
            try:
                fetch_detail(it["id"], download_images=with_images)
                total += 1
            except Exception as exc:  # noqa: BLE001
                print("  跳过 %s：%s" % (it["id"], exc))
    print("详情缓存完成，共 %d 个。" % total)
    return total


def serve(port=8777, host="127.0.0.1"):
    """给启动器用的本地接口（只读，GET 即可）。"""
    from http.server import ThreadingHTTPServer, BaseHTTPRequestHandler

    class Handler(BaseHTTPRequestHandler):
        server_version = "BananaMods/1.0"

        def _json(self, payload, code=200):
            body = json.dumps(payload, ensure_ascii=False).encode("utf-8")
            self.send_response(code)
            self.send_header("Content-Type", "application/json; charset=utf-8")
            self.send_header("Access-Control-Allow-Origin", "*")
            self.send_header("Content-Length", str(len(body)))
            self.end_headers()
            self.wfile.write(body)

        def _file(self, path):
            if not os.path.exists(path):
                self._json({"error": "not found"}, 404)
                return
            ext = os.path.splitext(path)[1].lower()
            ctype = {".png": "image/png", ".gif": "image/gif",
                     ".webp": "image/webp"}.get(ext, "image/jpeg")
            with open(path, "rb") as fh:
                body = fh.read()
            self.send_response(200)
            self.send_header("Content-Type", ctype)
            self.send_header("Cache-Control", "max-age=86400")
            self.send_header("Access-Control-Allow-Origin", "*")
            self.send_header("Content-Length", str(len(body)))
            self.end_headers()
            self.wfile.write(body)

        def do_GET(self):  # noqa: N802
            parsed = urllib.parse.urlparse(self.path)
            query = urllib.parse.parse_qs(parsed.query)
            path = parsed.path

            try:
                if path == "/api/mods":
                    game = (query.get("game") or ["bbplus"])[0]
                    page = int((query.get("page") or ["1"])[0])
                    sort = (query.get("sort") or ["default"])[0]
                    items = fetch_list(game=game, page=page, sort=sort)
                    for it in items:      # 顺手把缩略图落到本地，界面直接读 /img/
                        it["thumb_local"] = None
                        if it.get("thumb"):
                            path = cache_image(it["thumb"], it["id"])
                            it["thumb_local"] = os.path.basename(path) if path else None
                    self._json({"game": game, "page": page, "items": items})
                    return

                m = re.match(r"^/api/mod/(\d+)$", path)
                if m:
                    self._json(fetch_detail(int(m.group(1))))
                    return

                if path == "/api/search":
                    kw = (query.get("q") or [""])[0].strip()
                    want_detail = (query.get("detail") or ["0"])[0] == "1"
                    self._json({"items": search_mods(kw, with_version=want_detail)})
                    return

                m = re.match(r"^/img/(.+)$", path)
                if m:
                    self._file(os.path.join(IMG_DIR, os.path.basename(m.group(1))))
                    return

                m = re.match(r"^/api/download/(\d+)$", path)
                if m:
                    fid = (query.get("file") or [None])[0]
                    result = download_mod(int(m.group(1)), file_id=fid, quiet=True)
                    self._json(result)
                    return

                if path == "/":
                    self._json({
                        "name": "banana_mods local api",
                        "endpoints": [
                            "/api/mods?game=bbplus&page=1&sort=default",
                            "/api/mod/<mod_id>",
                            "/api/download/<mod_id>[?file=<file_id>]",
                            "/img/<cached image>",
                        ],
                    })
                    return

                self._json({"error": "unknown endpoint"}, 404)
            except Exception as exc:  # noqa: BLE001
                self._json({"error": str(exc)}, 500)

    httpd = ThreadingHTTPServer((host, port), Handler)
    print("香蕉网模组接口已启动：http://%s:%d/api/mods?game=bbplus" % (host, port))
    print("按 Ctrl+C 退出。")
    try:
        httpd.serve_forever()
    except KeyboardInterrupt:
        print("\n已停止。")


# --------------------------------------------------------------------------- #
# 输出
# --------------------------------------------------------------------------- #

def print_list(items, game):
    print("%s —— %d 个模组" % (GAMES[game]["name"], len(items)))
    print("-" * 72)
    for i, it in enumerate(items, 1):
        print("%2d. %s" % (i, it["name"]))
        meta = []
        if it["version"]:
            meta.append("v" + it["version"])
        if it["category"]:
            meta.append(it["category"])
        if it["submitter"]:
            meta.append("by " + it["submitter"])
        meta.append("❤ %d" % it["like"])
        print("    %s  ·  id %s" % (" | ".join(meta), it["id"]))
        if it["thumb"]:
            print("    %s" % it["thumb"])


def print_detail(d):
    print("=" * 72)
    print(d["name"])
    print("=" * 72)
    print("版本：%s     id：%s" % (d["version"] or "未标注", d["id"]))
    print("分区：%s / %s    作者：%s" % (d.get("game") or "?", d.get("category") or "?",
                                     d.get("submitter") or "?"))
    print("数据：❤ %d   下载 %d   浏览 %d" % (d["like"], d["downloads"], d["views"]))
    print("页面：%s" % d["url"])

    print("\n图片（%d 张）" % len(d["images"]))
    for url, local in zip(d["images"], d["local_images"] + [None] * len(d["images"])):
        print("  - %s" % (local or url))

    print("\n前置模组：", end="")
    if d["requires"]:
        print()
        for req in d["requires"]:
            print("  · %s%s" % (req["name"], ("  " + req["url"]) if req["url"] else ""))
    else:
        print("无（香蕉网没登记依赖，可能有软依赖，装完进游戏看看）")

    print("\n文件（%d 个）" % len(d["files"]))
    for fh in d["files"]:
        print("  · %s  %s  %s" % (fh["name"], "v" + fh["version"] if fh["version"] else "",
                                 human_size(fh["size"])))
        print("    下载：%s" % fh["download_url"])

    if d["archived_files"]:
        print("历史版本：%d 个（默认跳过）" % len(d["archived_files"]))

    if d["credits"]:
        print("\n作者：")
        for c in d["credits"][:6]:
            print("  · %s（%s）" % (c["name"], c["role"] or "—"))

    if d["text"]:
        print("\n简介：")
        for line in d["text"].splitlines()[:12]:
            print("  " + line)

    print("\n下载命令：python banana_mods.py download %s" % d["id"])


# --------------------------------------------------------------------------- #
# 自检
# --------------------------------------------------------------------------- #

def selftest():
    ok = True

    def check(label, cond, extra=""):
        nonlocal ok
        print(("  [ok]   " if cond else "  [FAIL] ") + label + (("  " + str(extra)) if extra else ""))
        if not cond:
            ok = False

    print("1) 列表接口")
    try:
        items = fetch_list(game="bbplus", page=1)
        check("取到模组", len(items) > 0, "%d 个" % len(items))
        check("字段完整", all(it.get("id") and it.get("name") for it in items))
    except Exception as exc:  # noqa: BLE001
        check("列表可用", False, exc)
        return False

    print("2) 详情 + 图片")
    target = None
    for it in items:
        if it.get("has_files"):
            target = it
            break
    target = target or items[0]
    try:
        d = fetch_detail(target["id"])
        check("名字", bool(d["name"]), d["name"])
        check("版本或文件版本", bool(d["version"]), d["version"])
        check("图片", len(d["images"]) > 0, "%d 张" % len(d["images"]))
        check("本地图片落盘", len(d["local_images"]) > 0)
        check("可下载文件", len(d["files"]) > 0, "%d 个" % len(d["files"]))
        check("前置字段存在", "requires" in d, "%d 个前置" % len(d["requires"]))
    except Exception as exc:  # noqa: BLE001
        check("详情可用", False, exc)
        ok = False

    print("3) 索引文件")
    check("mods.json 存在", os.path.exists(INDEX))

    print("\n结果：%s" % ("全部通过" if ok else "有失败项"))
    return ok


# --------------------------------------------------------------------------- #
# main
# --------------------------------------------------------------------------- #

def main(argv=None):
    parser = argparse.ArgumentParser(description="香蕉网（GameBanana）Baldi's Basics 模组工具")
    sub = parser.add_subparsers(dest="cmd")

    p_list = sub.add_parser("list", help="列模组")
    p_list.add_argument("--game", default="bbplus", choices=list(GAMES))
    p_list.add_argument("--page", type=int, default=1)
    p_list.add_argument("--sort", default="default", choices=list(SORTS))
    p_list.add_argument("--json", action="store_true")
    p_list.add_argument("--no-cache", action="store_true")

    p_detail = sub.add_parser("detail", help="看一个模组")
    p_detail.add_argument("mod_id", type=int)
    p_detail.add_argument("--json", action="store_true")
    p_detail.add_argument("--no-images", action="store_true")
    p_detail.add_argument("--refresh", action="store_true")

    p_dl = sub.add_parser("download", help="下载模组")
    p_dl.add_argument("mod_id", type=int)
    p_dl.add_argument("--file", type=int, default=None)
    p_dl.add_argument("--out", default=None)
    p_dl.add_argument("--json", action="store_true")

    p_cache = sub.add_parser("cache", help="批量抓详情")
    p_cache.add_argument("--game", default="bbplus", choices=list(GAMES))
    p_cache.add_argument("--pages", type=int, default=1)
    p_cache.add_argument("--sort", default="default", choices=list(SORTS))
    p_cache.add_argument("--no-images", action="store_true")

    p_serve = sub.add_parser("serve", help="起本地接口")
    p_serve.add_argument("--port", type=int, default=8777)
    p_serve.add_argument("--host", default="127.0.0.1")

    sub.add_parser("selftest", help="联网自检")

    args = parser.parse_args(argv)
    if not args.cmd:
        parser.print_help()
        return 0

    _ensure_dirs()

    if args.cmd == "list":
        items = fetch_list(game=args.game, page=args.page, sort=args.sort,
                           use_cache=not args.no_cache)
        if args.json:
            print(json.dumps({"game": args.game, "page": args.page, "items": items},
                             ensure_ascii=False, indent=2))
        else:
            print_list(items, args.game)
        return 0

    if args.cmd == "detail":
        data = fetch_detail(args.mod_id, download_images=not args.no_images,
                            use_cache=not args.refresh)
        if args.json:
            print(json.dumps(data, ensure_ascii=False, indent=2))
        else:
            print_detail(data)
        return 0

    if args.cmd == "download":
        result = download_mod(args.mod_id, file_id=args.file, out_dir=args.out)
        if args.json:
            print(json.dumps(result, ensure_ascii=False, indent=2))
        return 0

    if args.cmd == "cache":
        cache_pages(game=args.game, pages=args.pages, sort=args.sort,
                    with_images=not args.no_images)
        return 0

    if args.cmd == "serve":
        serve(port=args.port, host=args.host)
        return 0

    if args.cmd == "selftest":
        return 0 if selftest() else 1

    return 0


if __name__ == "__main__":
    sys.exit(main())
