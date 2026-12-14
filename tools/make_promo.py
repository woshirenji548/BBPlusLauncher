#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""
BB+ 启动器 1.1 宣传片生成器（纯代码渲染，不用任何视频生成服务）

做法：
  1. 用 PIL 逐帧画 1920x1080 的画面（背景、真实界面截图、字幕、动效）；
  2. 用 numpy 合成一段环境音乐（和弦铺底 + 轻鼓点）；
  3. 把原始帧从管道喂给 ffmpeg，编码成 H.264 + AAC 的 mp4。

运行：
  python3 tools/make_promo.py            # 出片到 docs/promo/
"""

import math
import os
import subprocess
import sys

import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont

# --------------------------------------------------------------------------- 基本参数

W, H, FPS = 1920, 1080, 30
DUR = 46.0
ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
DOCS = os.path.join(ROOT, "docs")
OUT_DIR = os.path.join(DOCS, "promo")

FONT_BOLD = "/usr/share/fonts/opentype/noto/NotoSansCJK-Bold.ttc"
FONT_MED = "/usr/share/fonts/opentype/noto/NotoSansCJK-Medium.ttc"
FONT_REG = "/usr/share/fonts/opentype/noto/NotoSansCJK-Regular.ttc"

# 和启动器里 PCL 主题一致的色板
BLUE = (20, 90, 210)
BLUE_L = (58, 132, 246)
INK = (24, 30, 40)
GREY = (150, 160, 176)
WHITE = (246, 249, 255)

RAINBOW = [
    (228, 57, 60), (242, 109, 33), (217, 154, 0), (84, 168, 63),
    (30, 158, 142), (47, 121, 207), (122, 90, 224), (192, 90, 224),
]


def font(path, size):
    return ImageFont.truetype(path, size, index=2)  # index 2 = 简体中文


# --------------------------------------------------------------------------- 缓动


def clamp(v, a=0.0, b=1.0):
    return a if v < a else (b if v > b else v)


def ease_out(x):
    x = clamp(x)
    return 1 - (1 - x) ** 3


def ease_in_out(x):
    x = clamp(x)
    return 3 * x * x - 2 * x * x * x


def envelope(t, dur, fin=0.55, fout=0.45):
    """场景淡入淡出：返回 0..1 的透明度。"""
    return clamp(min(t / fin, (dur - t) / fout))


# --------------------------------------------------------------------------- 背景

def make_bg():
    """深色渐变底 + 一点冷光，做成贴图反复用。"""
    y = np.linspace(0, 1, H)[:, None]
    x = np.linspace(0, 1, W)[None, :]
    base = np.zeros((H, W, 3), np.float32)
    for i, (c1, c2) in enumerate(zip((16, 20, 32), (6, 8, 14))):
        base[:, :, i] = c1 + (c2 - c1) * (0.35 * y + 0.65 * y * y)
    glow = np.exp(-(((x - 0.72) ** 2) / 0.16 + ((y - 0.28) ** 2) / 0.20))
    for i, c in enumerate((26, 62, 132)):
        base[:, :, i] += glow * c
    glow2 = np.exp(-(((x - 0.12) ** 2) / 0.10 + ((y - 0.95) ** 2) / 0.10))
    for i, c in enumerate((44, 26, 96)):
        base[:, :, i] += glow2 * c
    base += np.random.RandomState(7).normal(0, 1.6, base.shape)
    return Image.fromarray(np.clip(base, 0, 255).astype(np.uint8), "RGB")


BG = make_bg()

# 一层斜向细网格，慢慢平移，给画面"活着"的感觉
GRID = Image.new("RGBA", (W * 2, H * 2), (0, 0, 0, 0))
_gd = ImageDraw.Draw(GRID)
for gx in range(0, W * 2, 64):
    _gd.line([(gx, 0), (gx + H * 2, H * 2)], fill=(255, 255, 255, 8), width=1)

# 软光斑
SPOT = Image.new("RGBA", (900, 900), (0, 0, 0, 0))
_sd = ImageDraw.Draw(SPOT)
for r in range(450, 0, -6):
    a = int(2 + 26 * (1 - r / 450) ** 2)
    _sd.ellipse([450 - r, 450 - r, 450 + r, 450 + r], fill=(120, 170, 255, a))
SPOT = SPOT.filter(ImageFilter.GaussianBlur(18))


def draw_bg(t):
    img = BG.copy()
    off = int(t * 10) % 64
    img.paste(GRID.crop((off, off, off + W, off + H)), (0, 0), GRID.crop((off, off, off + W, off + H)))
    # 两个缓慢漂移的光斑
    for cx, cy, sp, al in ((0.74, 0.30, 0.11, 1.0), (0.18, 0.82, 0.08, 0.7)):
        px = int(W * (cx + 0.04 * math.sin(t * sp * 2)))
        py = int(H * (cy + 0.05 * math.cos(t * sp * 1.7)))
        s = SPOT.copy()
        if al < 1:
            s.putalpha(s.getchannel("A").point(lambda v: int(v * al)))
        img.paste(s, (px - 450, py - 450), s)
    return img


# --------------------------------------------------------------------------- 文字工具


def text_pos(d, xy, s, f, fill, anchor="la", alpha=1.0):
    if alpha <= 0.01:
        return
    d.text(xy, s, font=f, fill=fill, anchor=anchor)


def rainbow_text(img, xy, s, f, alpha=1.0, step=1, gap=0.0):
    """一个字一个颜色（和聊天里那个效果一致）。返回整体宽度。"""
    d = ImageDraw.Draw(img)
    x, y = xy
    for i, ch in enumerate(s):
        c = RAINBOW[i % len(RAINBOW)]
        col = tuple(int(v) for v in c) + (int(255 * clamp(alpha)),)
        d.text((x, y), ch, font=f, fill=col, anchor="la")
        x += d.textlength(ch, font=f) + gap
    return x - xy[0]


def wrap(d, s, f, max_w):
    """按 token 折行：中文一个字一个 token，英文单词整体不拆开。"""
    toks, buf = [], ""
    for ch in s:
        if ch.isascii() and not ch.isspace():
            buf += ch
        else:
            if buf:
                toks.append(buf)
                buf = ""
            toks.append(ch)
    if buf:
        toks.append(buf)

    out, line = [], ""
    for tk in toks:
        if d.textlength(line + tk, font=f) > max_w and line.strip():
            out.append(line.rstrip())
            line = "" if tk == " " else tk
        else:
            line += tk
    if line.strip():
        out.append(line.rstrip())
    return out


# --------------------------------------------------------------------------- 截图卡片


_shot_cache = {}


def rounded_shot(path, width, radius=26):
    key = (path, width, radius)
    if key in _shot_cache:
        return _shot_cache[key]
    im = Image.open(path).convert("RGB")
    h = int(im.height * width / im.width)
    im = im.resize((width, h), Image.LANCZOS)
    mask = Image.new("L", (width, h), 0)
    ImageDraw.Draw(mask).rounded_rectangle([0, 0, width - 1, h - 1], radius=radius, fill=255)
    im.putalpha(mask)
    _shot_cache[key] = im
    return im


_shadow_cache = {}


def shadow_for(size, radius=26, blur=34, spread=16):
    key = (size, radius, blur, spread)
    if key in _shadow_cache:
        return _shadow_cache[key]
    w, h = size
    sh = Image.new("RGBA", (w + spread * 2, h + spread * 2), (0, 0, 0, 0))
    ImageDraw.Draw(sh).rounded_rectangle(
        [spread, spread, spread + w - 1, spread + h - 1], radius=radius, fill=(0, 0, 0, 190))
    sh = sh.filter(ImageFilter.GaussianBlur(blur))
    _shadow_cache[key] = sh
    return sh


def place_shot(img, shot, center, zoom=1.0, alpha=1.0):
    if zoom != 1.0:
        w, h = int(shot.width * zoom), int(shot.height * zoom)
        shot = shot.resize((w, h), Image.LANCZOS)
    sh = shadow_for(shot.size).copy()
    if alpha < 1:
        sh.putalpha(sh.getchannel("A").point(lambda v: int(v * alpha)))
    x = int(center[0] - shot.width / 2)
    y = int(center[1] - shot.height / 2)
    img.paste(sh, (x - 16, y - 16), sh)
    if alpha < 1:
        shot = shot.copy()
        shot.putalpha(shot.getchannel("A").point(lambda v: int(v * alpha)))
    img.paste(shot, (x, y), shot)


def caption_block(img, x, y, title, lines, alpha=1.0, accent=BLUE_L, title_size=40, line_size=24, max_w=404):
    if alpha <= 0.01:
        return
    layer = Image.new("RGBA", (max_w + 40, 720), (0, 0, 0, 0))
    d = ImageDraw.Draw(layer)
    d.rectangle([0, 6, 5, 12 + 18], fill=accent + (int(255 * alpha),))
    rainbow_text(layer, (24, 0), title, font(FONT_BOLD, title_size), alpha=alpha)
    yy = title_size + 26
    f = font(FONT_REG, line_size)
    for ln in lines:
        for sub in wrap(d, ln, f, max_w):
            d.text((24, yy), sub, font=f, fill=(206, 216, 232, int(238 * alpha)), anchor="la")
            yy += line_size + 13
        yy += 6
    img.paste(layer, (int(x), int(y)), layer)


# --------------------------------------------------------------------------- 场景


def scene_intro(img, t, dur):
    a = envelope(t, dur, 0.9, 0.7)
    d = ImageDraw.Draw(img)
    # 图标
    icon = Image.open(os.path.join(DOCS, "icon.png")).convert("RGBA").resize((132, 132), Image.LANCZOS)
    ia = int(255 * clamp(a * 1.2))
    icon.putalpha(icon.getchannel("A").point(lambda v: int(v * ia / 255)))
    img.paste(icon, (int(W / 2 - 66), int(232 - 14 * (1 - ease_out(t / 0.9)))), icon)

    # 彩虹标题，逐字上浮
    f = font(FONT_BOLD, 108)
    s = "BB+ 启动器"
    dd = ImageDraw.Draw(img)
    widths = [dd.textlength(c, font=f) + 4 for c in s]
    total = sum(widths)
    x = W / 2 - total / 2
    base_y = 400
    for i, ch in enumerate(s):
        k = clamp((t - 0.25 - i * 0.05) / 0.5)
        e = ease_out(k)
        col = RAINBOW[i % len(RAINBOW)] + (int(255 * a * e),)
        dd.text((x, base_y + 26 * (1 - e)), ch, font=f, fill=col, anchor="la")
        x += widths[i]

    f2 = font(FONT_MED, 34)
    k = clamp((t - 0.9) / 0.7)
    dd.text((W / 2, 556 + 10 * (1 - ease_out(k))), "Baldi's Basics Plus  非官方启动器",
            font=f2, fill=(214, 224, 240, int(240 * a * k)), anchor="ma")

    f3 = font(FONT_REG, 26)
    k2 = clamp((t - 1.35) / 0.7)
    dd.text((W / 2, 620), "界面不是「照着 PCL 画一遍」，是把 Plain Craft Launcher 的控件源码逐个搬过来",
            font=f3, fill=(150, 162, 182, int(235 * a * k2)), anchor="ma")

    # 版本药丸
    k3 = clamp((t - 1.8) / 0.6)
    if k3 > 0:
        pill = "1.1"
        pw = dd.textlength(pill, font=font(FONT_BOLD, 28)) + 52
        bx, by = W / 2 - pw / 2, 690
        fp = font(FONT_BOLD, 25)
        txt = "version " + pill
        pw = dd.textlength(txt, font=fp) + 58
        ph = 52
        ov = Image.new("RGBA", (int(pw) + 10, ph + 10), (0, 0, 0, 0))
        od = ImageDraw.Draw(ov)
        od.rounded_rectangle([5, 5, 5 + pw, 5 + ph], radius=ph / 2, fill=(24, 92, 214, 235),
                             outline=(96, 158, 255, 225), width=2)
        od.text((5 + pw / 2, 5 + ph / 2 + 1), txt, font=fp, fill=(255, 255, 255, 250), anchor="mm")
        ov.putalpha(ov.getchannel("A").point(lambda v: int(v * ease_out(k3))))
        img.paste(ov, (int(W / 2 - pw / 2) - 5, int(by) - 5), ov)


def scene_shot(img, t, dur, path, title, lines, inset=None, inset_title=None):
    a = envelope(t, dur, 0.55, 0.45)
    p = clamp(t / dur)
    width = 1330
    shot = rounded_shot(os.path.join(DOCS, path), width)
    zoom = 1.03 - 0.03 * ease_in_out(clamp(p * 1.4))
    cx = 60 + width / 2 + 26 * (1 - ease_out(t / 0.8))
    cy = 108 + shot.height * zoom / 2
    place_shot(img, shot, (cx, cy), zoom=zoom, alpha=a)


    caption_block(img, 1402, 152 + 20 * (1 - ease_out(t / 0.7)), title, lines, alpha=a)

    if inset:
        k = clamp((t - 0.9) / 0.7)
        ish = rounded_shot(os.path.join(DOCS, inset), 620)
        ia = a * ease_out(k)
        place_shot(img, ish, (1470, 840 + 24 * (1 - ease_out(k))), zoom=1.0, alpha=ia)
        if inset_title:
            ImageDraw.Draw(img).text((1480, 760), inset_title, font=font(FONT_MED, 22),
                                     fill=(206, 216, 232, int(235 * ia)), anchor="la")


def scene_fixes(img, t, dur):
    a = envelope(t, dur, 0.6, 0.5)
    d = ImageDraw.Draw(img)
    rainbow_text(img, (150, 150), "1.1 修好了什么", font(FONT_BOLD, 62), alpha=a)

    items = [
        ("模组页不再卡死",
         "Windows 的 python.exe 可能只是应用商店占位程序，旧版同步读它输出会把整个界面冻住。"
         "现在改成后台线程探测 + 3 秒超时 + 超时杀进程。"),
        ("认改名的主程序",
         "汉化 / 整合包常把主程序改成 BALDI.exe。现在按「记录的名字 → 名字带 baldi → "
         "旁边有同名 _Data 文件夹 → 只有一个 exe」四步找。"),
    ]
    y = 290
    for i, (head, body) in enumerate(items):
        k = clamp((t - 0.45 - i * 0.75) / 0.8)
        if k <= 0:
            continue
        e = ease_out(k)
        card = Image.new("RGBA", (1590, 250), (0, 0, 0, 0))
        cd = ImageDraw.Draw(card)
        cd.rounded_rectangle([0, 0, 1589, 249], radius=20, fill=(20, 27, 40, int(215 * a * e)),
                             outline=(60, 108, 190, int(160 * a * e)), width=2)
        cd.rounded_rectangle([28, 40, 34, 200], radius=3, fill=(58, 132, 246, int(240 * a * e)))
        cd.text((70, 40 + 10 * (1 - e)), head, font=font(FONT_BOLD, 40),
                fill=(255, 255, 255, int(250 * a * e)), anchor="la")
        f = font(FONT_REG, 26)
        yy = 118
        for sub in wrap(cd, body, f, 1450):
            cd.text((70, yy), sub, font=f, fill=(196, 208, 226, int(232 * a * e)), anchor="la")
            yy += 40
        card.putalpha(card.getchannel("A").point(lambda v: int(v * ease_out(k))))
        img.paste(card, (165, int(y + 26 * (1 - e))), card)
        y += 280


def scene_end(img, t, dur):
    a = envelope(t, dur, 0.7, 0.8)
    d = ImageDraw.Draw(img)
    k = clamp(t / 0.8)
    e = ease_out(k)

    rainbow_text(img, (W / 2 - 330, 250 + 20 * (1 - e)), "1.1 已发布", font(FONT_BOLD, 96), alpha=a)

    d.text((W / 2, 430), "双击 BBPlusLauncher.exe 就能用，不需要装 .NET",
           font=font(FONT_MED, 32), fill=(214, 224, 240, int(240 * a * e)), anchor="ma")

    # 下载卡
    k2 = clamp((t - 0.5) / 0.7)
    if k2 > 0:
        card = Image.new("RGBA", (1320, 300), (0, 0, 0, 0))
        cd = ImageDraw.Draw(card)
        cd.rounded_rectangle([0, 0, 1319, 299], radius=22, fill=(18, 25, 38, int(220 * a * k2)),
                             outline=(64, 116, 200, int(170 * a * k2)), width=2)
        cd.text((56, 34), "GitHub Release", font=font(FONT_MED, 24),
                fill=(130, 170, 240, int(240 * a * k2)), anchor="la")
        url = "github.com/woshirenji548/BBPlusLauncher/releases/latest"
        cd.text((56, 76), url, font=font(FONT_BOLD, 34),
                fill=(255, 255, 255, int(250 * a * k2)), anchor="la")
        f = font(FONT_REG, 24)
        cd.text((56, 150), "BBPlusLauncher.exe　启动器本体（约 65 MB，单文件）",
                font=f, fill=(198, 210, 230, int(235 * a * k2)), anchor="la")
        cd.text((56, 190), "python-installer.exe　模组页打不开时装这个 Python",
                font=f, fill=(198, 210, 230, int(235 * a * k2)), anchor="la")
        cd.text((56, 240), "装完重启启动器，模组页就能刷香蕉网了",
                font=font(FONT_REG, 22), fill=(120, 170, 235, int(235 * a * k2)), anchor="la")
        card.putalpha(card.getchannel("A").point(lambda v: int(v * ease_out(k2))))
        img.paste(card, (int(W / 2 - 660), int(510 + 22 * (1 - ease_out(k2)))), card)

    k3 = clamp((t - 1.3) / 0.8)
    d.text((W / 2, 880), "第三方项目，与 PCL / 龙腾猫跃 / Basically Games 无隶属关系",
           font=font(FONT_REG, 22), fill=(120, 130, 148, int(220 * a * k3)), anchor="ma")


# 时间轴
SCENES = [
    (0.0, 5.2, lambda i, t, d: scene_intro(i, t, d)),
    (5.2, 6.0, lambda i, t, d: scene_shot(
        i, t, d, "预览-控件移植版.png", "界面全抄 PCL",
        ["不是仿一个像的，是把 MyButton / MyCard / MyListItem / MyIconButton 的源码逐个翻成 C#",
         "圆角、描边、配色档位、悬停动画都按原版走"])),
    (11.2, 5.8, lambda i, t, d: scene_shot(
        i, t, d, "预览-下载页.png", "48 个旧版本",
        ["BB+ 从 0.1 到 0.14.5 的 manifest 全在表里",
         "点一下版本就出命令和模组 API，跟着下就行",
         "BBCR / BBC / 生日版 / 试玩版也在同一页"])),
    (17.0, 5.8, lambda i, t, d: scene_shot(
        i, t, d, "预览-模组详情.png", "香蕉网模组",
        ["封面墙、名字、版本、作者、前置模组全都能点",
         "点「前置模组」直接跳到那个模组的页面",
         "点下载就落到本地，路径直接告诉你"])),
    (22.8, 5.6, lambda i, t, d: scene_shot(
        i, t, d, "预览-记录页.png", "每局都留档",
        ["装记录插件后，开一局自动记开始 / 结束 / 时长",
         "近 30 次记录一列排开，能导出 CSV",
         "游戏里按 F9 随时看面板"])),
    (28.4, 5.4, lambda i, t, d: scene_shot(
        i, t, d, "预览-报错检测.png", "模组报错自己跳出来",
        ["后台盯着 BepInEx\\LogOutput.log，出 Error / Exception 就弹窗",
         "说清是哪个模组、什么原因，能一键导出报告"])),
    (33.8, 5.8, lambda i, t, d: scene_fixes(i, t, d)),
    (39.6, 6.4, lambda i, t, d: scene_end(i, t, d)),
]


# --------------------------------------------------------------------------- 音频


def make_audio(path):
    sr = 44100
    n = int(sr * DUR)
    t = np.arange(n) / sr
    out = np.zeros(n, np.float32)

    # 和弦进行：Am - F - C - G，每 4 秒一个
    chords = [
        [220.00, 261.63, 329.63],  # Am
        [174.61, 220.00, 261.63],  # F
        [196.00, 261.63, 329.63],  # C/G
        [196.00, 246.94, 293.66],  # G
    ]
    seg = 4.0
    for i in range(int(DUR / seg) + 1):
        c = chords[i % len(chords)]
        start = i * seg
        length = seg * 1.4
        tt = np.arange(int(sr * length)) / sr
        if start * sr >= n:
            break
        env = np.minimum(1, tt / 0.9) * np.exp(-tt / 2.6)
        wave = np.zeros_like(tt)
        for f0 in c:
            for h, amp in ((1, 1.0), (2, 0.22), (3, 0.09)):
                wave += amp * np.sin(2 * np.pi * f0 * h * tt + 0.4 * h)
        wave *= env * 0.09
        a = int(start * sr)
        b = min(n, a + len(wave))
        out[a:b] += wave[:b - a]

    # 铺底衬音，让低频不空
    out += 0.05 * np.sin(2 * np.pi * 55 * t) * (0.6 + 0.4 * np.sin(2 * np.pi * 0.07 * t))

    # 轻鼓点：每 0.8 秒一下
    beat = 0.8
    for i in range(int(DUR / beat)):
        s = i * beat
        ln = 0.22
        tt = np.arange(int(sr * ln)) / sr
        e = np.exp(-tt / 0.055)
        kick = np.sin(2 * np.pi * (58 + 60 * np.exp(-tt / 0.02)) * tt) * e * 0.16
        a = int(s * sr)
        b = min(n, a + len(kick))
        out[a:b] += kick[:b - a]

    # 轻微延时，听起来不那么电脑
    delay = int(0.22 * sr)
    out[delay:] += 0.22 * out[:-delay].copy()
    out /= max(1e-6, np.abs(out).max())
    out *= 0.82
    # 首尾淡入淡出
    fade = int(sr * 1.2)
    out[:fade] *= np.linspace(0, 1, fade)
    out[-fade:] *= np.linspace(1, 0, fade)

    pcm = (out * 32767).astype(np.int16)
    stereo = np.stack([pcm, pcm], axis=1)
    import wave
    with wave.open(path, "wb") as w:
        w.setnchannels(2)
        w.setsampwidth(2)
        w.setframerate(sr)
        w.writeframes(stereo.tobytes())


# --------------------------------------------------------------------------- 渲染


def main():
    os.makedirs(OUT_DIR, exist_ok=True)
    wav = os.path.join(OUT_DIR, "bgm.wav")
    print("合成音频…")
    make_audio(wav)

    silent = os.path.join(OUT_DIR, "宣传片-1.1.mp4")
    cmd = [
        "ffmpeg", "-y", "-loglevel", "error",
        "-f", "rawvideo", "-pix_fmt", "rgb24", "-s", f"{W}x{H}", "-r", str(FPS), "-i", "-",
        "-i", wav,
        "-c:v", "libx264", "-preset", "medium", "-crf", "19", "-pix_fmt", "yuv420p",
        "-c:a", "aac", "-b:a", "160k", "-shortest", "-movflags", "+faststart",
        silent,
    ]
    proc = subprocess.Popen(cmd, stdin=subprocess.PIPE)

    total = int(DUR * FPS)
    for idx in range(total):
        t = idx / FPS
        img = draw_bg(t)
        for start, dur, fn in SCENES:
            if start <= t < start + dur:
                fn(img, t - start, dur)
                break
        # 顶部一条很淡的进度线，看起来像在播放而不是幻灯片
        d = ImageDraw.Draw(img)
        p = t / DUR
        d.rectangle([0, 0, int(W * p), 3], fill=(58, 132, 246, 220))
        d.rectangle([int(W * p), 0, W, 3], fill=(30, 40, 60, 120))

        proc.stdin.write(img.convert("RGB").tobytes())
        if idx % 60 == 0:
            print(f"  {idx}/{total} 帧", flush=True)

    proc.stdin.close()
    proc.wait()
    if proc.returncode != 0:
        print("ffmpeg 失败")
        return 1

    print("完成：", silent)
    return 0


if __name__ == "__main__":
    sys.exit(main())