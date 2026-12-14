#!/usr/bin/env python3
"""
ARRoyale Chibi Toybox UI Asset Pipeline (Phase 4.5 Overhaul)
------------------------------------------------------------
1. Exports kingdom backdrop -> Assets/UI/Sprites/Backgrounds/bg_kingdom.png
2. Slices 32 icons from icon_library with inner-tile glyph extraction (zero cream-box-in-box)
   + generates dedicated toy-style icon_refresh.png and icon_replay.png -> Assets/UI/Sprites/Icons/*.png
3. Generates 16 glossy 3D plastic SDF 9-slice & vector primitives -> Assets/UI/Sprites/Primitives/*.png

Requires: pillow, numpy
"""

from collections import deque
from math import cos, pi, sin
from pathlib import Path
import numpy as np
from PIL import Image, ImageDraw

ROOT = Path(__file__).resolve().parent.parent
MOCKUPS_DIR = ROOT / "Docs" / "UI_Mockups"
SPRITES_DIR = ROOT / "Assets" / "UI" / "Sprites"
BG_OUT_DIR = SPRITES_DIR / "Backgrounds"
ICONS_OUT_DIR = SPRITES_DIR / "Icons"
PRIM_OUT_DIR = SPRITES_DIR / "Primitives"
RESULTS_OUT_DIR = SPRITES_DIR / "Results"

ICON_NAMES = [
    ["icon_back", "icon_battle", "icon_deck", "icon_wifi_swords", "icon_guide", "icon_settings", "icon_help", "icon_close_x"],
    ["icon_flashlight", "icon_rotate_camera", "icon_eye_view", "icon_zoom_in", "icon_zoom_out", "icon_map_pin", "icon_ar_bracket", "icon_crown_anchor"],
    ["icon_music", "icon_sfx", "icon_chat", "icon_controller", "icon_graphics", "icon_language", "icon_device", "icon_wrench"],
    ["icon_elixir", "icon_king_crown", "icon_hp", "icon_damage", "icon_speed", "icon_checkmark", "icon_pause", "icon_copy"],
]

# Icons whose glyph sits inside a closed rounded cream tile in icon_library.png
# -> crop strictly INSIDE the brown tile border so flood-fill removes the tile cleanly
TILE_TRAPPED_ICONS = {"icon_back", "icon_help", "icon_pause", "icon_zoom_in", "icon_zoom_out"}


def resolve_mockup(preferred: str, fallback: str) -> Path:
    p1 = MOCKUPS_DIR / preferred
    if p1.exists():
        return p1
    p2 = MOCKUPS_DIR / fallback
    if p2.exists():
        return p2
    raise FileNotFoundError(f"Neither {p1} nor {p2} exists.")


def export_background() -> None:
    BG_OUT_DIR.mkdir(parents=True, exist_ok=True)
    src = resolve_mockup("bg_kingdom.png", "Gemini_Generated_Image_tmel75tmel75tmel.png")
    im = Image.open(src).convert("RGBA")
    if im.size != (1920, 1080):
        im = im.resize((1920, 1080), Image.Resampling.LANCZOS)
    out_path = BG_OUT_DIR / "bg_kingdom.png"
    im.save(out_path, "PNG")
    print(f"[BG] Saved {out_path.relative_to(ROOT)} ({im.size[0]}x{im.size[1]})")


def is_cream_bg(r: int, g: int, b: int, icon_name: str = "") -> bool:
    mx = max(r, g, b)
    mn = min(r, g, b)
    if icon_name == "icon_ar_bracket":
        return r >= 232 and g >= 220 and b >= 180 and (mx - mn) <= 58
    if icon_name == "icon_device":
        # Only pure light paper outside the phone rim, never phone's gradient screen or beige chin
        return r >= 235 and g >= 224 and b >= 198 and (mx - mn) <= 38
    if icon_name in TILE_TRAPPED_ICONS:
        return r >= 200 and g >= 184 and b >= 146 and (mx - mn) <= 72
    return r >= 214 and g >= 198 and b >= 164 and (mx - mn) <= 62


def flood_clear(arr: np.ndarray, seeds: list[tuple[int, int]], name: str) -> None:
    th, tw = arr.shape[:2]
    visited = np.zeros((th, tw), dtype=bool)
    q = deque(seeds)
    while q:
        y, x = q.popleft()
        if y < 0 or y >= th or x < 0 or x >= tw or visited[y, x]:
            continue
        visited[y, x] = True
        r, g, b = int(arr[y, x, 0]), int(arr[y, x, 1]), int(arr[y, x, 2])
        if is_cream_bg(r, g, b, name):
            arr[y, x, 3] = 0
            q.append((y, x - 1))
            q.append((y, x + 1))
            q.append((y - 1, x))
            q.append((y + 1, x))


def draw_icon_refresh(size: int = 256) -> Image.Image:
    """Draws a crisp glossy Toybox circular twin-arrow refresh icon (no camera)."""
    ss = 4
    S = size * ss
    img = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    draw = ImageDraw.Draw(img)
    cx, cy = S // 2, S // 2
    r_out = int(S * 0.37)
    r_in = int(S * 0.22)
    rim_col = (18, 84, 161, 255)
    fill_col = (45, 156, 255, 255)
    hi_col = (140, 214, 255, 255)

    def arc_poly(a0_deg: float, a1_deg: float, steps: int = 36):
        pts_out, pts_in = [], []
        for k in range(steps + 1):
            a = (a0_deg + (a1_deg - a0_deg) * (k / steps)) * pi / 180.0
            pts_out.append((cx + r_out * cos(a), cy + r_out * sin(a)))
            pts_in.append((cx + r_in * cos(a), cy + r_in * sin(a)))
        pts_in.reverse()
        # Arrowhead at a1_deg
        a_tip = (a1_deg + 24.0) * pi / 180.0
        a_base = a1_deg * pi / 180.0
        r_mid = (r_out + r_in) * 0.5
        tip = (cx + r_mid * cos(a_tip), cy + r_mid * sin(a_tip))
        wing_out = (cx + (r_out + S * 0.065) * cos(a_base), cy + (r_out + S * 0.065) * sin(a_base))
        wing_in = (cx + (r_in - S * 0.065) * cos(a_base), cy + (r_in - S * 0.065) * sin(a_base))
        poly = pts_out[:-1] + [wing_out, tip, wing_in] + pts_in[1:]
        return poly

    for a0, a1 in [(205.0, 330.0), (25.0, 150.0)]:
        poly = arc_poly(a0, a1)
        draw.polygon(poly, fill=fill_col, outline=rim_col, width=7 * ss)
        # Inner bright edge highlight
        pts_hi = []
        r_hi = r_out - 5 * ss
        for k in range(28):
            a = (a0 + 6.0 + (a1 - a0 - 16.0) * (k / 27.0)) * pi / 180.0
            pts_hi.append((cx + r_hi * cos(a), cy + r_hi * sin(a)))
        draw.line(pts_hi, fill=hi_col, width=4 * ss, joint="curve")

    return img.resize((size, size), Image.Resampling.LANCZOS)


def draw_icon_pause(size: int = 256) -> Image.Image:
    """Draws two crisp glossy cream-white vertical pause bars with dark amber rim (zero yellow square)."""
    ss = 4
    S = size * ss
    img = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    draw = ImageDraw.Draw(img)
    rim = (107, 68, 12, 255)
    fill = (255, 251, 240, 255)
    for x0, x1 in [(int(S * 0.24), int(S * 0.44)), (int(S * 0.56), int(S * 0.76))]:
        draw.rounded_rectangle([x0, int(S * 0.17), x1, int(S * 0.83)], radius=18 * ss, fill=fill, outline=rim, width=8 * ss)
    return img.resize((size, size), Image.Resampling.LANCZOS)


def draw_icon_plus_minus(size: int = 256, is_plus: bool = True) -> Image.Image:
    """Draws bold Chibi white-filled + or - glyph with dark rim (white on Gold CTA, or tint PlumInk on cream rail)."""
    ss = 4
    S = size * ss
    img = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    draw = ImageDraw.Draw(img)
    rim = (42, 30, 61, 255)
    fill = (255, 255, 255, 255)
    arm = int(S * 0.31)
    thick = int(S * 0.105)
    border = 7 * ss
    cx, cy = S // 2, S // 2
    draw.rounded_rectangle([cx - arm - border, cy - thick - border, cx + arm + border, cy + thick + border], radius=thick + border, fill=rim)
    if is_plus:
        draw.rounded_rectangle([cx - thick - border, cy - arm - border, cx + thick + border, cy + arm + border], radius=thick + border, fill=rim)
    draw.rounded_rectangle([cx - arm, cy - thick, cx + arm, cy + thick], radius=thick, fill=fill)
    if is_plus:
        draw.rounded_rectangle([cx - thick, cy - arm, cx + thick, cy + arm], radius=thick, fill=fill)
    return img.resize((size, size), Image.Resampling.LANCZOS)


def draw_icon_map_pin_light(size: int = 256) -> Image.Image:
    """High-contrast cream-white map pin with dark burgundy rim & dot for Red Re-Anchor button."""
    ss = 4
    S = size * ss
    img = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    draw = ImageDraw.Draw(img)
    cx, cy = S // 2, int(S * 0.40)
    r = int(S * 0.25)
    rim = (128, 18, 26, 255)
    cream = (255, 250, 240, 255)
    tip_y = int(S * 0.85)
    pts = []
    for k in range(41):
        a = (150.0 + 240.0 * (k / 40.0)) * pi / 180.0
        pts.append((cx + r * cos(a), cy + r * sin(a)))
    pts.append((cx, tip_y))
    draw.polygon(pts, fill=rim)
    r_in = r - 8 * ss
    pts_in = []
    for k in range(41):
        a = (150.0 + 240.0 * (k / 40.0)) * pi / 180.0
        pts_in.append((cx + r_in * cos(a), cy + r_in * sin(a)))
    pts_in.append((cx, tip_y - 10 * ss))
    draw.polygon(pts_in, fill=cream)
    hr = int(S * 0.095)
    draw.ellipse([cx - hr, cy - hr, cx + hr, cy + hr], fill=(212, 42, 48, 255), outline=rim, width=4 * ss)
    return img.resize((size, size), Image.Resampling.LANCZOS)


def make_ar_reticle_corner(size: int = 160) -> Image.Image:
    """Glossy golden 3D AR corner bracket (top-left orientation) with warm outer glow."""
    ss = 3
    S = size * ss
    img = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    glow = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    gd = ImageDraw.Draw(glow)
    from PIL import ImageFilter
    t = 22 * ss
    arm = 112 * ss
    pad = 24 * ss
    gd.rounded_rectangle([pad - 4 * ss, pad - 4 * ss, pad + arm + 4 * ss, pad + t + 4 * ss], radius=t // 2, fill=(255, 224, 110, 210))
    gd.rounded_rectangle([pad - 4 * ss, pad - 4 * ss, pad + t + 4 * ss, pad + arm + 4 * ss], radius=t // 2, fill=(255, 224, 110, 210))
    glow = glow.filter(ImageFilter.GaussianBlur(radius=9 * ss))

    draw = ImageDraw.Draw(img)
    rim = (181, 98, 0, 255)
    fill = (255, 198, 52, 255)
    hi = (255, 240, 165, 255)
    draw.rounded_rectangle([pad, pad, pad + arm, pad + t], radius=t // 2, fill=fill, outline=rim, width=3 * ss)
    draw.rounded_rectangle([pad, pad, pad + t, pad + arm], radius=t // 2, fill=fill, outline=rim, width=3 * ss)
    # Clean corner join without inner stroke seam + top highlight
    draw.rounded_rectangle([pad + 3 * ss, pad + 3 * ss, pad + arm - 3 * ss, pad + t - 3 * ss], radius=t // 2 - 2 * ss, fill=fill)
    draw.rounded_rectangle([pad + 3 * ss, pad + 3 * ss, pad + t - 3 * ss, pad + arm - 3 * ss], radius=t // 2 - 2 * ss, fill=fill)
    draw.rounded_rectangle([pad + 8 * ss, pad + 5 * ss, pad + arm - 10 * ss, pad + 10 * ss], radius=3 * ss, fill=hi)
    draw.rounded_rectangle([pad + 5 * ss, pad + 8 * ss, pad + 10 * ss, pad + arm - 10 * ss], radius=3 * ss, fill=hi)
    out = Image.alpha_composite(glow, img)
    return out.resize((size, size), Image.Resampling.LANCZOS)


def make_speech_tail(w: int = 44, h: int = 24) -> Image.Image:
    """Downward cream speech pointer triangle matching panel_cream_9slice."""
    ss = 4
    W, H = w * ss, h * ss
    img = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    draw = ImageDraw.Draw(img)
    pts = [(4 * ss, 0), (W - 4 * ss, 0), (W // 2, H - 4 * ss)]
    draw.polygon(pts, fill=(247, 234, 212, 255))
    draw.line([(4 * ss, 0), (W // 2, H - 4 * ss), (W - 4 * ss, 0)], fill=(212, 188, 150, 255), width=3 * ss)
    return img.resize((w, h), Image.Resampling.LANCZOS)


def draw_icon_replay(size: int = 256) -> Image.Image:
    """Draws a crisp glossy Chibi rewind-play badge icon distinct from AR camera."""
    ss = 4
    S = size * ss
    img = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    draw = ImageDraw.Draw(img)
    cx, cy = S // 2, S // 2

    # Chunky amber-gold rounded circle badge with dark outline + play triangle & rewind arc
    rim_col = (122, 62, 10, 255)
    lip_col = (204, 114, 0, 255)
    body_col = (255, 184, 46, 255)
    hi_col = (255, 228, 132, 255)

    r = int(S * 0.39)
    draw.ellipse([cx - r, cy - r + 6 * ss, cx + r, cy + r + 6 * ss], fill=lip_col, outline=rim_col, width=6 * ss)
    draw.ellipse([cx - r, cy - r - 2 * ss, cx + r, cy + r - 2 * ss], fill=body_col, outline=rim_col, width=6 * ss)
    draw.arc([cx - r + 14 * ss, cy - r + 8 * ss, cx + r - 14 * ss, cy + r - 24 * ss], start=200, end=340, fill=hi_col, width=7 * ss)

    # White outlined play triangle in center
    p0 = (cx - 14 * ss, cy - 26 * ss)
    p1 = (cx - 14 * ss, cy + 22 * ss)
    p2 = (cx + 28 * ss, cy - 2 * ss)
    draw.polygon([p0, p1, p2], fill=(255, 252, 244, 255), outline=(42, 30, 61, 255), width=5 * ss)
    return img.resize((size, size), Image.Resampling.LANCZOS)


def slice_icons() -> None:
    ICONS_OUT_DIR.mkdir(parents=True, exist_ok=True)
    src = resolve_mockup("icon_library.png", "Gemini_Generated_Image_9oer7g9oer7g9oer.png")
    sheet = Image.open(src).convert("RGBA")
    W, H = sheet.size

    xs_frac = [(79.0 + 87.0 * c) / 768.0 for c in range(8)]
    ys_frac = [288.0 / 1024.0, 497.0 / 1024.0, 712.0 / 1024.0, 923.0 / 1024.0]

    for r_idx, row_names in enumerate(ICON_NAMES):
        cy = int(round(ys_frac[r_idx] * H))
        for c_idx, name in enumerate(row_names):
            cx = int(round(xs_frac[c_idx] * W))
            if name in TILE_TRAPPED_ICONS:
                # Strictly inside the cream button tile's dark brown frame (avoid bottom bevel edge)
                crop_sz = int(round((34.0 / 768.0) * W))
                cy_use = cy - int(round(0.002 * H))
            elif name == "icon_device":
                crop_sz = int(round((53.5 / 768.0) * W))
                cy_use = cy
            else:
                crop_sz = int(round((52.0 / 768.0) * W))
                cy_use = cy

            half = crop_sz // 2
            tile = sheet.crop((cx - half, cy_use - half, cx + half, cy_use + half)).convert("RGBA")
            arr = np.array(tile, dtype=np.uint8)
            th, tw = arr.shape[:2]

            seeds = []
            for x in range(tw):
                seeds.append((0, x))
                seeds.append((th - 1, x))
            for y in range(th):
                seeds.append((y, 0))
                seeds.append((y, tw - 1))

            if name == "icon_battle":
                for sy in (0.30, 0.36, 0.42, 0.48):
                    for sx in (0.14, 0.19, 0.24, 0.76, 0.81, 0.86):
                        seeds.append((int(th * sy), int(tw * sx)))
            elif name == "icon_ar_bracket":
                for sx in (0.28, 0.72):
                    for sy in (0.28, 0.72):
                        seeds.append((int(th * sy), int(tw * sx)))
            elif name == "icon_help":
                # Keep subtle closed inner loop/dot spacing clean
                seeds.append((int(th * 0.50), int(tw * 0.50)))
                seeds.append((int(th * 0.25), int(tw * 0.25)))

            flood_clear(arr, seeds, name)

            # Soft anti-alias 1px cream fringe adjacent to transparency
            alpha = arr[:, :, 3].copy()
            for y in range(1, th - 1):
                for x in range(1, tw - 1):
                    if alpha[y, x] == 0:
                        continue
                    if alpha[y - 1, x] == 0 or alpha[y + 1, x] == 0 or alpha[y, x - 1] == 0 or alpha[y, x + 1] == 0:
                        r, g, b = int(arr[y, x, 0]), int(arr[y, x, 1]), int(arr[y, x, 2])
                        if r > 198 and g > 184 and b > 148:
                            arr[y, x, 3] = 64

            ys_nz, xs_nz = np.where(arr[:, :, 3] > 24)
            if len(xs_nz) > 0 and len(ys_nz) > 0:
                x0, x1 = int(xs_nz.min()), int(xs_nz.max()) + 1
                y0, y1 = int(ys_nz.min()), int(ys_nz.max()) + 1
                trimmed = Image.fromarray(arr[y0:y1, x0:x1], mode="RGBA")
            else:
                trimmed = Image.fromarray(arr, mode="RGBA")

            tw0, th0 = trimmed.size
            max_target = 220
            scale = min(max_target / tw0, max_target / th0)
            nw, nh = max(1, int(round(tw0 * scale))), max(1, int(round(th0 * scale)))
            resized = trimmed.resize((nw, nh), Image.Resampling.LANCZOS)

            canvas = Image.new("RGBA", (256, 256), (0, 0, 0, 0))
            canvas.paste(resized, ((256 - nw) // 2, (256 - nh) // 2), resized)
            canvas.save(ICONS_OUT_DIR / f"{name}.png", "PNG")

    draw_icon_refresh(256).save(ICONS_OUT_DIR / "icon_refresh.png", "PNG")
    draw_icon_replay(256).save(ICONS_OUT_DIR / "icon_replay.png", "PNG")
    draw_icon_pause(256).save(ICONS_OUT_DIR / "icon_pause.png", "PNG")
    draw_icon_plus_minus(256, is_plus=True).save(ICONS_OUT_DIR / "icon_plus.png", "PNG")
    draw_icon_plus_minus(256, is_plus=False).save(ICONS_OUT_DIR / "icon_minus.png", "PNG")
    draw_icon_map_pin_light(256).save(ICONS_OUT_DIR / "icon_map_pin_light.png", "PNG")
    print(f"[ICONS] Exported 37 crisp 256x256 PNGs to {ICONS_OUT_DIR.relative_to(ROOT)}")


# =====================================================================
# SDF 9-SLICE VECTOR PRIMITIVE GENERATOR
# =====================================================================

def hex_rgb(s: str) -> np.ndarray:
    s = s.lstrip("#")
    return np.array([int(s[0:2], 16), int(s[2:4], 16), int(s[4:6], 16)], dtype=np.float32)


def rounded_box_sdf(w: int, h: int, pad_x: float, pad_top: float, pad_bot: float, radius: float):
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    cx = (w - 1) * 0.5
    cy = pad_top + ((h - pad_top - pad_bot) - 1) * 0.5
    half_w = (w - 2.0 * pad_x) * 0.5 - radius
    half_h = (h - pad_top - pad_bot) * 0.5 - radius
    qx = np.abs(xx - cx) - half_w
    qy = np.abs(yy - cy) - half_h
    dist = np.sqrt(np.maximum(qx, 0.0) ** 2 + np.maximum(qy, 0.0) ** 2) + np.minimum(np.maximum(qx, qy), 0.0) - radius
    v_norm = np.clip((yy - pad_top) / max(1.0, h - pad_top - pad_bot), 0.0, 1.0)
    return dist, xx, yy, v_norm


def smoothstep(edge0: float, edge1: float, x: np.ndarray) -> np.ndarray:
    t = np.clip((x - edge0) / (edge1 - edge0), 0.0, 1.0)
    return t * t * (3.0 - 2.0 * t)


def make_toy_rect(
    w: int,
    h: int,
    radius: float,
    top_hex: str,
    mid_hex: str,
    bot_hex: str,
    border_hex: str,
    lip_hex: str,
    lip_px: float = 11.0,
    border_px: float = 3.5,
    gloss_strength: float = 0.28,
    shadow_alpha: float = 0.24,
    pad: float = 10.0,
    candy_glaze: bool = False,
    corner_reflection: bool = False,
) -> Image.Image:
    dist, xx, yy, v = rounded_box_sdf(w, h, pad, pad - 2.0, pad + 6.0, radius)
    sh_dist, _, _, _ = rounded_box_sdf(w, h, pad, pad + 5.0, pad - 1.0, radius)
    sh_a = (1.0 - smoothstep(-2.0, 7.5, sh_dist)) * shadow_alpha

    c_top = hex_rgb(top_hex)
    c_mid = hex_rgb(mid_hex)
    c_bot = hex_rgb(bot_hex)
    t1 = np.clip(v / 0.50, 0.0, 1.0)[..., None]
    t2 = np.clip((v - 0.50) / 0.50, 0.0, 1.0)[..., None]
    fill = np.where(v[..., None] < 0.50, c_top * (1.0 - t1) + c_mid * t1, c_mid * (1.0 - t2) + c_bot * t2)

    # Candy upper-half glaze matching SOLO vs AI button style
    if candy_glaze:
        inner_pad = pad + border_px + 2.0
        glaze_dist, _, _, gv = rounded_box_sdf(
            w, h, inner_pad, (pad - 2.0) + border_px + 2.0, (pad + 6.0) + lip_px + border_px + 4.0, max(4.0, radius - 5.0)
        )
        in_inner = 1.0 - smoothstep(-1.2, 1.2, glaze_dist)
        upper_band = (1.0 - smoothstep(0.42, 0.54, gv)) * smoothstep(0.0, 0.04, gv)
        glaze_alpha = in_inner * upper_band * (gloss_strength * 0.78)
        fill = fill + (255.0 - fill) * glaze_alpha[..., None]
        # Crisp top edge rim gleam
        top_gleam = in_inner * smoothstep(0.0, 0.03, gv) * (1.0 - smoothstep(0.06, 0.14, gv)) * (gloss_strength * 0.65)
        fill = fill + (255.0 - fill) * top_gleam[..., None]
    elif gloss_strength > 0.0:
        inner_pad = pad + border_px + 6.0
        gloss_dist, _, _, gv = rounded_box_sdf(
            w, h, inner_pad, (pad - 2.0) + border_px + 5.0, (pad + 6.0) + lip_px + border_px + 14.0, max(4.0, radius - 8.0)
        )
        in_gloss_pill = 1.0 - smoothstep(-1.5, 1.5, gloss_dist)
        fade_v = (1.0 - smoothstep(0.08, 0.42, gv)) * smoothstep(0.0, 0.06, gv)
        gloss_alpha = in_gloss_pill * fade_v * gloss_strength
        fill = fill + (255.0 - fill) * gloss_alpha[..., None]

    # Thick solid 3D plastic bottom lip clearly separated above rim border
    bottom_y = h - (pad + 6.0)
    in_lip = smoothstep(bottom_y - lip_px - border_px, bottom_y - lip_px - border_px + 1.8, yy)
    c_lip = hex_rgb(lip_hex)
    fill = fill * (1.0 - in_lip[..., None]) + c_lip * in_lip[..., None]

    # Crisp candy-plastic top-left corner capsule reflection (strictly inside unstretched 9-slice corner)
    if corner_reflection:
        cx_r = pad + border_px + 12.5
        cy_r = (pad - 2.0) + border_px + 11.5
        ang = -0.68
        dx = xx - cx_r
        dy = yy - cy_r
        rx = dx * cos(ang) + dy * sin(ang)
        ry = -dx * sin(ang) + dy * cos(ang)
        hl_len = 6.2
        hl_rad = 3.6
        qx_h = np.maximum(np.abs(rx) - hl_len, 0.0)
        pill_d = np.sqrt(qx_h * qx_h + ry * ry) - hl_rad
        pill_a = (1.0 - smoothstep(-0.9, 1.1, pill_d)) * 0.95
        dot_d = np.sqrt((xx - (cx_r + 13.0)) ** 2 + (yy - (cy_r - 4.8)) ** 2) - 2.8
        dot_a = (1.0 - smoothstep(-0.8, 1.0, dot_d)) * 0.85
        refl_a = np.maximum(pill_a, dot_a)
        fill = fill + (255.0 - fill) * refl_a[..., None]

    # Outer crisp color-matched rim border
    b_mask = smoothstep(-border_px - 1.0, -border_px, dist) * (1.0 - smoothstep(-0.7, 0.7, dist))
    c_border = hex_rgb(border_hex)
    rgb = fill * (1.0 - b_mask[..., None]) + c_border * b_mask[..., None]

    fg_a = 1.0 - smoothstep(-0.8, 0.8, dist)

    sh_rgb = np.array([32.0, 22.0, 26.0], dtype=np.float32)
    out_a = fg_a + sh_a * (1.0 - fg_a)
    safe_a = np.maximum(out_a, 1e-4)
    out_rgb = (rgb * fg_a[..., None] + sh_rgb * (sh_a * (1.0 - fg_a))[..., None]) / safe_a[..., None]

    rgba = np.zeros((h, w, 4), dtype=np.uint8)
    rgba[:, :, :3] = np.clip(out_rgb, 0, 255).astype(np.uint8)
    rgba[:, :, 3] = np.clip(out_a * 255.0, 0, 255).astype(np.uint8)
    return Image.fromarray(rgba, mode="RGBA")


def make_circle_asset(
    size: int,
    top_hex: str,
    bot_hex: str,
    lip_hex: str,
    rim_hex: str,
    lip_px: float = 8.0,
    corner_reflection: bool = True,
) -> Image.Image:
    yy, xx = np.mgrid[0:size, 0:size].astype(np.float32)
    cx = (size - 1) * 0.5
    cy = (size - 1) * 0.5 - 2.0
    rad = size * 0.5 - 10.0
    dist = np.sqrt((xx - cx) ** 2 + (yy - cy) ** 2) - rad
    sh_dist = np.sqrt((xx - cx) ** 2 + (yy - (cy + 5.0)) ** 2) - rad
    sh_a = (1.0 - smoothstep(-1.0, 7.0, sh_dist)) * 0.25

    v = np.clip((yy - (cy - rad)) / (2.0 * rad), 0.0, 1.0)
    c_top, c_bot, c_lip, c_rim = hex_rgb(top_hex), hex_rgb(bot_hex), hex_rgb(lip_hex), hex_rgb(rim_hex)
    fill = c_top * (1.0 - v[..., None]) + c_bot * v[..., None]

    upper_circle = np.sqrt((xx - cx) ** 2 + (yy - (cy - lip_px)) ** 2) - rad
    in_lip = smoothstep(-1.0, 1.2, upper_circle) * smoothstep(0.55, 0.72, v)
    fill = fill * (1.0 - in_lip[..., None]) + c_lip * in_lip[..., None]

    sp = np.sqrt(((xx - cx) / 0.85) ** 2 + ((yy - (cy - rad * 0.36)) / 0.45) ** 2) - rad * 0.38
    sp_a = (1.0 - smoothstep(-3.0, 3.0, sp)) * 0.34
    fill = fill + (255.0 - fill) * sp_a[..., None]

    if corner_reflection:
        cx_r = cx - rad * 0.54
        cy_r = cy - rad * 0.50
        ang = -0.72
        dx = xx - cx_r
        dy = yy - cy_r
        rx = dx * cos(ang) + dy * sin(ang)
        ry = -dx * sin(ang) + dy * cos(ang)
        qx_h = np.maximum(np.abs(rx) - (rad * 0.08), 0.0)
        pill_d = np.sqrt(qx_h * qx_h + ry * ry) - max(2.2, rad * 0.055)
        pill_a = (1.0 - smoothstep(-0.9, 1.1, pill_d)) * 0.88
        fill = fill + (255.0 - fill) * pill_a[..., None]

    rim_a = smoothstep(-4.4, -3.2, dist) * (1.0 - smoothstep(-0.7, 0.7, dist))
    rgb = fill * (1.0 - rim_a[..., None]) + c_rim * rim_a[..., None]

    fg_a = 1.0 - smoothstep(-0.8, 0.8, dist)
    sh_rgb = np.array([32.0, 22.0, 26.0], dtype=np.float32)
    out_a = fg_a + sh_a * (1.0 - fg_a)
    safe_a = np.maximum(out_a, 1e-4)
    out_rgb = (rgb * fg_a[..., None] + sh_rgb * (sh_a * (1.0 - fg_a))[..., None]) / safe_a[..., None]

    rgba = np.zeros((size, size, 4), dtype=np.uint8)
    rgba[:, :, :3] = np.clip(out_rgb, 0, 255).astype(np.uint8)
    rgba[:, :, 3] = np.clip(out_a * 255.0, 0, 255).astype(np.uint8)
    return Image.fromarray(rgba, mode="RGBA")


def make_ribbon(w: int, h: int, top_hex: str, bot_hex: str, fold_hex: str, rim_hex: str) -> Image.Image:
    """Chunky festive Toybox ribbon with top+bottom gold stripes and fixed-aspect folded tails."""
    ss = 4
    W, H = w * ss, h * ss
    img = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    draw = ImageDraw.Draw(img)

    gold = (250, 206, 78, 255)
    gold_rim = (196, 134, 24, 255)
    fold_rgb = tuple(int(c) for c in hex_rgb(fold_hex)) + (255,)
    rim_rgb = tuple(int(c) for c in hex_rgb(rim_hex)) + (255,)

    wing_w = 78 * ss
    wing_top = 26 * ss
    wing_bot = H - 8 * ss
    notch = 24 * ss

    left_pts = [(10 * ss, wing_top), (wing_w + 22 * ss, wing_top), (wing_w + 22 * ss, wing_bot), (10 * ss, wing_bot), (10 * ss + notch, (wing_top + wing_bot) // 2)]
    right_pts = [(W - 10 * ss, wing_top), (W - wing_w - 22 * ss, wing_top), (W - wing_w - 22 * ss, wing_bot), (W - 10 * ss, wing_bot), (W - 10 * ss - notch, (wing_top + wing_bot) // 2)]
    draw.polygon(left_pts, fill=fold_rgb, outline=gold_rim, width=4 * ss)
    draw.polygon(right_pts, fill=fold_rgb, outline=gold_rim, width=4 * ss)

    # Chunky central flat-stretchable band
    bx0, by0, bx1, by1 = 72 * ss, 8 * ss, W - 72 * ss, H - 22 * ss
    band_h = by1 - by0
    band_w = bx1 - bx0
    c_top = hex_rgb(top_hex)
    c_bot = hex_rgb(bot_hex)
    t = np.linspace(0.0, 1.0, band_h, dtype=np.float32)[:, None, None]
    grad = (c_top * (1.0 - t) + c_bot * t).astype(np.uint8)
    grad_img = Image.fromarray(np.broadcast_to(grad, (band_h, band_w, 3)).copy(), mode="RGB").convert("RGBA")

    mask = Image.new("L", (band_w, band_h), 0)
    md = ImageDraw.Draw(mask)
    md.rounded_rectangle([0, 0, band_w - 1, band_h - 1], radius=16 * ss, fill=255)
    img.paste(grad_img, (bx0, by0), mask)

    # Crisp outer rim + top & bottom inner gold trim stripes + alpha-composited silk sheen
    draw.rounded_rectangle([bx0, by0, bx1 - 1, by1 - 1], radius=16 * ss, outline=rim_rgb, width=4 * ss)
    draw.rounded_rectangle([bx0 + 3 * ss, by0 + 3 * ss, bx1 - 4 * ss, by1 - 4 * ss], radius=14 * ss, outline=gold, width=4 * ss)
    gloss_layer = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    gd = ImageDraw.Draw(gloss_layer)
    gd.rounded_rectangle([bx0 + 18 * ss, by0 + 9 * ss, bx1 - 18 * ss, by0 + 18 * ss], radius=4 * ss, fill=(255, 255, 255, 48))
    img = Image.alpha_composite(img, gloss_layer)

    return img.resize((w, h), Image.Resampling.LANCZOS)


def make_dashed_ticket(w: int = 736, h: int = 168) -> Image.Image:
    """Renders uniform perforation dashes directly at exact 736x168 ticket proportions (no uneven 9-slice dash stretch)."""
    ss = 2
    W, H = w * ss, h * ss
    img = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    draw = ImageDraw.Draw(img)
    pad = 6 * ss
    rad = 22 * ss
    draw.rounded_rectangle([pad, pad, W - pad, H - pad], radius=rad, fill=(255, 252, 245, 255), outline=(228, 212, 186, 255), width=2 * ss)

    dash_col = (196, 173, 138, 255)
    thick = 3 * ss
    inset = pad + 11 * ss
    step = 26 * ss
    dash_len = 13 * ss
    for x in range(inset + 14 * ss, W - inset - 14 * ss, step):
        x2 = min(x + dash_len, W - inset - 14 * ss)
        draw.line([(x, inset), (x2, inset)], fill=dash_col, width=thick)
        draw.line([(x, H - inset), (x2, H - inset)], fill=dash_col, width=thick)
    for y in range(inset + 18 * ss, H - inset - 22 * ss, step):
        y2 = min(y + dash_len, H - inset - 18 * ss)
        if y2 - y >= 6 * ss:
            draw.line([(inset, y), (inset, y2)], fill=dash_col, width=thick)
            draw.line([(W - inset, y), (W - inset, y2)], fill=dash_col, width=thick)

    return img.resize((w, h), Image.Resampling.LANCZOS)


def generate_primitives() -> None:
    PRIM_OUT_DIR.mkdir(parents=True, exist_ok=True)
    specs = [
        ("panel_cream_9slice.png", make_toy_rect(256, 256, 30.0, "#FFFDF8", "#FFF8EC", "#F5E7CE", "#D4BC96", "#DFC9A4", lip_px=8.0, border_px=3.5, gloss_strength=0.22)),
        ("slot_inset_9slice.png", make_toy_rect(192, 192, 20.0, "#EFE0C6", "#F5E8D0", "#F8EFE0", "#D6C09D", "#F5E8D0", lip_px=0.0, border_px=2.8, gloss_strength=0.0, shadow_alpha=0.04)),
        ("ticket_dashed_9slice.png", make_dashed_ticket(736, 168)),
        ("btn_blue_9slice.png", make_toy_rect(256, 160, 24.0, "#68C4FF", "#2D9CFF", "#1B7DE2", "#1254A1", "#145EB8", lip_px=11.0, border_px=3.8, gloss_strength=0.34, candy_glaze=True, corner_reflection=True)),
        ("btn_green_9slice.png", make_toy_rect(256, 160, 24.0, "#74EB8D", "#38C958", "#23A23F", "#17732D", "#1D8736", lip_px=11.0, border_px=3.8, gloss_strength=0.34, candy_glaze=True, corner_reflection=True)),
        ("btn_gold_9slice.png", make_toy_rect(256, 160, 24.0, "#FFE37A", "#FFB82E", "#ED900A", "#B56200", "#CA7100", lip_px=11.0, border_px=3.8, gloss_strength=0.36, candy_glaze=True, corner_reflection=True)),
        ("btn_cream_9slice.png", make_toy_rect(256, 160, 22.0, "#FFFDF9", "#FFF6E6", "#F0DFC1", "#C9B28F", "#D5BD98", lip_px=9.0, border_px=3.5, gloss_strength=0.28, candy_glaze=True, corner_reflection=True)),
        ("btn_red_9slice.png", make_toy_rect(256, 160, 24.0, "#FF8083", "#F2484B", "#D12B32", "#8F141C", "#B51F28", lip_px=11.0, border_px=3.8, gloss_strength=0.34, candy_glaze=True, corner_reflection=True)),
        ("btn_red_circle.png", make_circle_asset(160, "#FF7376", "#F2484B", "#B51F28", "#8F141C", lip_px=9.0, corner_reflection=True)),
        ("ar_reticle_corner.png", make_ar_reticle_corner(160)),
        ("speech_tail.png", make_speech_tail(44, 24)),
        ("ribbon_red_9slice.png", make_ribbon(512, 124, "#F2484B", "#C6222B", "#8F161D", "#8F141C")),
        ("ribbon_blue_9slice.png", make_ribbon(512, 124, "#4BA8F0", "#2272C4", "#154782", "#12427A")),
        ("pill_track_9slice.png", make_toy_rect(160, 80, 32.0, "#FFFFFF", "#F8F8F8", "#EFEFEF", "#D6D0DE", "#EFEFEF", lip_px=0.0, border_px=2.2, gloss_strength=0.14, shadow_alpha=0.04, pad=6.0)),
        ("pill_badge_9slice.png", make_toy_rect(160, 80, 32.0, "#FFFFFF", "#F8F8F8", "#ECECEF", "#D4CEDC", "#ECECEF", lip_px=0.0, border_px=2.2, gloss_strength=0.26, shadow_alpha=0.10, pad=6.0, candy_glaze=True, corner_reflection=True)),
        ("slider_fill_blue_9slice.png", make_toy_rect(192, 64, 22.0, "#6EC4FF", "#2D9CFF", "#1B78DB", "#1254A1", "#1B78DB", lip_px=0.0, border_px=1.8, gloss_strength=0.26, shadow_alpha=0.0, pad=4.0)),
        ("slider_knob_gold.png", make_circle_asset(96, "#FFDF75", "#FFB82E", "#D67E00", "#B56200", lip_px=5.0, corner_reflection=True)),
        ("elixir_pip.png", make_toy_rect(96, 96, 16.0, "#FA74FF", "#D642FF", "#AF20DB", "#7D10A8", "#8F12BA", lip_px=5.0, border_px=2.2, gloss_strength=0.32, shadow_alpha=0.08, pad=4.0)),
        ("elixir_pip_candy.png", make_toy_rect(96, 96, 22.0, "#FF99FF", "#DE3BFF", "#B41CE0", "#6B0B91", "#8C10B8", lip_px=10.0, border_px=3.2, gloss_strength=0.38, shadow_alpha=0.14, pad=4.0, candy_glaze=True, corner_reflection=False)),
        ("elixir_track_9slice.png", make_toy_rect(192, 64, 18.0, "#381B4D", "#42225B", "#4B2A66", "#251036", "#251036", lip_px=0.0, border_px=2.8, gloss_strength=0.05, shadow_alpha=0.08, pad=5.0)),
        ("hp_bar_fill.png", make_toy_rect(160, 80, 32.0, "#FFFFFF", "#F7F7F7", "#E6E6E6", "#D6D6DC", "#E6E6E6", lip_px=0.0, border_px=1.5, gloss_strength=0.24, shadow_alpha=0.06, pad=6.0)),
        ("scoreboard_silver_9slice.png", make_toy_rect(256, 128, 20.0, "#DCE5F2", "#C7D4E6", "#A9BAD3", "#64748E", "#7B8CA8", lip_px=6.0, border_px=3.0, gloss_strength=0.26, shadow_alpha=0.14, candy_glaze=True)),
    ]

    for fname, im in specs:
        im.save(PRIM_OUT_DIR / fname, "PNG")
    print(f"[PRIMITIVES] Generated {len(specs)} 9-slice & widget sprites in {PRIM_OUT_DIR.relative_to(ROOT)}")


def extract_cream_sprite(sheet: Image.Image, box_norm: tuple[float, float, float, float], target_size: int = 384, pad_margin: int = 16, bg_thresh: tuple[int, int, int, int] = (205, 192, 164, 58)) -> Image.Image:
    """Crops a sprite sitting on uniform cream panel paper and removes cream via edge flood-fill."""
    W, H = sheet.size
    x0 = max(0, int(round(box_norm[0] * W)))
    y0 = max(0, int(round(box_norm[1] * H)))
    x1 = min(W, int(round(box_norm[2] * W)))
    y1 = min(H, int(round(box_norm[3] * H)))
    crop = sheet.crop((x0, y0, x1, y1)).convert("RGBA")
    arr = np.array(crop, dtype=np.uint8)
    ch, cw = arr.shape[:2]
    visited = np.zeros((ch, cw), dtype=bool)
    q = deque()
    for x in range(cw):
        q.append((0, x))
        q.append((ch - 1, x))
    for y in range(ch):
        q.append((y, 0))
        q.append((y, cw - 1))

    r_min, g_min, b_min, d_max = bg_thresh
    while q:
        y, x = q.popleft()
        if y < 0 or y >= ch or x < 0 or x >= cw or visited[y, x]:
            continue
        visited[y, x] = True
        r, g, b = int(arr[y, x, 0]), int(arr[y, x, 1]), int(arr[y, x, 2])
        if r >= r_min and g >= g_min and b >= b_min and (max(r, g, b) - min(r, g, b)) <= d_max:
            arr[y, x, 3] = 0
            q.append((y, x - 1))
            q.append((y, x + 1))
            q.append((y - 1, x))
            q.append((y + 1, x))

    # Feather 1px cream edge pixels adjacent to transparency
    alpha = arr[:, :, 3].copy()
    for y in range(1, ch - 1):
        for x in range(1, cw - 1):
            if alpha[y, x] == 0:
                continue
            if alpha[y - 1, x] == 0 or alpha[y + 1, x] == 0 or alpha[y, x - 1] == 0 or alpha[y, x + 1] == 0:
                r, g, b = int(arr[y, x, 0]), int(arr[y, x, 1]), int(arr[y, x, 2])
                if r >= r_min - 8 and g >= g_min - 8 and b >= b_min - 8:
                    arr[y, x, 3] = 64

    ys_nz, xs_nz = np.where(arr[:, :, 3] > 28)
    if len(xs_nz) > 0 and len(ys_nz) > 0:
        crop2 = Image.fromarray(arr[int(ys_nz.min()):int(ys_nz.max()) + 1, int(xs_nz.min()):int(xs_nz.max()) + 1], mode="RGBA")
    else:
        crop2 = Image.fromarray(arr, mode="RGBA")

    tw0, th0 = crop2.size
    inner = max(32, target_size - 2 * pad_margin)
    scale = min(inner / tw0, inner / th0)
    nw, nh = max(1, int(round(tw0 * scale))), max(1, int(round(th0 * scale)))
    resized = crop2.resize((nw, nh), Image.Resampling.LANCZOS)
    canvas = Image.new("RGBA", (target_size, target_size), (0, 0, 0, 0))
    canvas.paste(resized, ((target_size - nw) // 2, (target_size - nh) // 2), resized)
    return canvas


def draw_arched_ribbon(w: int, h: int, top_hex: str, bot_hex: str, trim_hex: str, rim_hex: str, fold_hex: str, is_victory: bool) -> Image.Image:
    """Chunky arched festive Victory/Defeat banner with stars & folded ribbon tails."""
    ss = 3
    W, H = w * ss, h * ss
    img = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    draw = ImageDraw.Draw(img)

    rim_col = tuple(int(c) for c in hex_rgb(rim_hex)) + (255,)
    trim_col = tuple(int(c) for c in hex_rgb(trim_hex)) + (255,)
    fold_col = tuple(int(c) for c in hex_rgb(fold_hex)) + (255,)

    # Back folded tails
    tw = 110 * ss
    ty0, ty1 = int(H * 0.34), int(H * 0.90)
    l_tail = [(18 * ss, ty0), (tw + 38 * ss, ty0), (tw + 38 * ss, ty1), (18 * ss, ty1), (46 * ss, (ty0 + ty1) // 2)]
    r_tail = [(W - 18 * ss, ty0), (W - tw - 38 * ss, ty0), (W - tw - 38 * ss, ty1), (W - 18 * ss, ty1), (W - 46 * ss, (ty0 + ty1) // 2)]
    draw.polygon(l_tail, fill=fold_col, outline=rim_col, width=5 * ss)
    draw.polygon(r_tail, fill=fold_col, outline=rim_col, width=5 * ss)

    # Arched main ribbon body rendered via signed vertical arch
    c_top = hex_rgb(top_hex)
    c_bot = hex_rgb(bot_hex)
    bx0, bx1 = 92 * ss, W - 92 * ss
    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
    xn = (xx - W * 0.5) / ((bx1 - bx0) * 0.5)
    arch = 24.0 * ss * (1.0 - np.clip(xn * xn, 0.0, 1.0))
    top_y = int(H * 0.14) + (24.0 * ss - arch)
    bot_y = int(H * 0.78) + (24.0 * ss - arch)
    in_x = (xx >= bx0) & (xx <= bx1)
    # Rounded end taper
    v_rel = (yy - top_y) / np.maximum(1.0, bot_y - top_y)
    d_edge = np.maximum(np.maximum(bx0 - xx, xx - bx1), np.maximum(top_y - yy, yy - bot_y))
    alpha_band = 1.0 - smoothstep(-1.5, 1.5, d_edge)

    t = np.clip(v_rel, 0.0, 1.0)[..., None]
    band_rgb = c_top * (1.0 - t) + c_bot * t
    # Gloss shine strip near top of ribbon
    shine = smoothstep(0.08, 0.14, v_rel) * (1.0 - smoothstep(0.24, 0.34, v_rel)) * 0.25
    band_rgb = band_rgb + (255.0 - band_rgb) * shine[..., None]

    # Gold/silver trim bands top & bottom + outer rim
    in_trim = ((v_rel >= 0.04) & (v_rel <= 0.10)) | ((v_rel >= 0.90) & (v_rel <= 0.96))
    in_rim = (d_edge > -4.5 * ss) & (d_edge <= 0.5)
    c_tr = np.array(trim_col[:3], dtype=np.float32)
    c_rm = np.array(rim_col[:3], dtype=np.float32)
    band_rgb = np.where(in_trim[..., None], c_tr, band_rgb)
    band_rgb = np.where(in_rim[..., None] & in_x[..., None], c_rm, band_rgb)

    band_rgba = np.zeros((H, W, 4), dtype=np.uint8)
    band_rgba[:, :, :3] = np.clip(band_rgb, 0, 255).astype(np.uint8)
    band_rgba[:, :, 3] = np.clip(alpha_band * 255.0, 0, 255).astype(np.uint8)
    band_img = Image.fromarray(band_rgba, mode="RGBA")
    img = Image.alpha_composite(img, band_img)
    draw = ImageDraw.Draw(img)

    # Decorative corner stars on ribbon
    star_fill = (255, 224, 92, 255) if is_victory else (246, 248, 255, 255)
    star_rim = (182, 108, 12, 255) if is_victory else (74, 86, 134, 255)

    def paint_star(cx_s, cy_s, r_out, r_in):
        pts = []
        for k in range(10):
            a = (-90 + k * 36) * pi / 180.0
            r = r_out if k % 2 == 0 else r_in
            pts.append((cx_s + r * cos(a), cy_s + r * sin(a)))
        draw.polygon(pts, fill=star_fill, outline=star_rim, width=3 * ss)

    paint_star(int(W * 0.18), int(H * 0.34), 22 * ss, 10 * ss)
    paint_star(int(W * 0.14), int(H * 0.56), 13 * ss, 6 * ss)
    paint_star(int(W * 0.82), int(H * 0.34), 22 * ss, 10 * ss)
    paint_star(int(W * 0.85), int(H * 0.64), 17 * ss, 8 * ss)

    return img.resize((w, h), Image.Resampling.LANCZOS)


def draw_chest_golden_toy(size: int = 256) -> Image.Image:
    """Chunky glossy Chibi Golden Rewards Chest with wood planks, gold bands & sparkle clasp."""
    ss = 4
    S = size * ss
    img = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    rim = (64, 34, 20, 255)
    wood_hi = (168, 96, 48, 255)
    wood_dk = (122, 66, 30, 255)
    gold_hi = (255, 224, 102, 255)
    gold_md = (242, 174, 34, 255)
    gold_dk = (186, 106, 12, 255)

    # Lower chest body
    d.rounded_rectangle([int(S * 0.14), int(S * 0.44), int(S * 0.86), int(S * 0.86)], radius=18 * ss, fill=wood_dk, outline=rim, width=6 * ss)
    # Domed lid
    d.rounded_rectangle([int(S * 0.12), int(S * 0.22), int(S * 0.88), int(S * 0.52)], radius=24 * ss, fill=wood_hi, outline=rim, width=6 * ss)
    # Gold side & center trim straps
    for sx0, sx1 in [(int(S * 0.16), int(S * 0.27)), (int(S * 0.73), int(S * 0.84))]:
        d.rounded_rectangle([sx0, int(S * 0.24), sx1, int(S * 0.84)], radius=8 * ss, fill=gold_md, outline=rim, width=4 * ss)
        d.rectangle([sx0 + 3 * ss, int(S * 0.28), sx1 - 3 * ss, int(S * 0.39)], fill=gold_hi)
    # Golden center rim & lid seam
    d.rounded_rectangle([int(S * 0.12), int(S * 0.44), int(S * 0.88), int(S * 0.54)], radius=6 * ss, fill=gold_md, outline=rim, width=5 * ss)
    # Center glowing clasp lock
    cx, cy = S // 2, int(S * 0.54)
    d.rounded_rectangle([cx - 18 * ss, cy - 16 * ss, cx + 18 * ss, cy + 20 * ss], radius=9 * ss, fill=gold_hi, outline=rim, width=5 * ss)
    d.ellipse([cx - 6 * ss, cy - 4 * ss, cx + 6 * ss, cy + 8 * ss], fill=rim)
    # Lid top jewel emblem
    d.rounded_rectangle([cx - 22 * ss, int(S * 0.26), cx + 22 * ss, int(S * 0.40)], radius=10 * ss, fill=gold_hi, outline=gold_dk, width=4 * ss)
    return img.resize((size, size), Image.Resampling.LANCZOS)


def draw_elixir_shard(size: int = 256) -> Image.Image:
    """Glowing faceted Chibi Elixir Purple crystal shard."""
    ss = 4
    S = size * ss
    img = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    cx, cy = S // 2, S // 2
    rim = (84, 16, 128, 255)
    outer = [(cx, int(S * 0.10)), (int(S * 0.78), int(S * 0.38)), (int(S * 0.68), int(S * 0.84)), (cx, int(S * 0.92)), (int(S * 0.32), int(S * 0.84)), (int(S * 0.22), int(S * 0.38))]
    d.polygon(outer, fill=(196, 52, 245, 255), outline=rim, width=6 * ss)
    # Facets
    d.polygon([(cx, int(S * 0.10)), (int(S * 0.22), int(S * 0.38)), (cx, int(S * 0.52))], fill=(252, 162, 255, 255))
    d.polygon([(cx, int(S * 0.10)), (int(S * 0.78), int(S * 0.38)), (cx, int(S * 0.52))], fill=(224, 92, 255, 255))
    d.polygon([(cx, int(S * 0.52)), (int(S * 0.78), int(S * 0.38)), (int(S * 0.68), int(S * 0.84)), (cx, int(S * 0.92))], fill=(154, 24, 206, 255))
    d.polygon(outer, outline=rim, width=6 * ss)
    return img.resize((size, size), Image.Resampling.LANCZOS)


def draw_icon_share(size: int = 256) -> Image.Image:
    """Clean white/plum Share tray + outward curved arrow for Victory SHARE button."""
    ss = 4
    S = size * ss
    img = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    rim = (18, 84, 161, 255)
    fill = (255, 255, 255, 255)
    d.rounded_rectangle([int(S * 0.18), int(S * 0.34), int(S * 0.72), int(S * 0.82)], radius=16 * ss, outline=fill, width=14 * ss)
    # Curved arrow pointing top-right
    d.line([(int(S * 0.44), int(S * 0.58)), (int(S * 0.56), int(S * 0.34)), (int(S * 0.82), int(S * 0.34))], fill=fill, width=16 * ss, joint="curve")
    d.polygon([(int(S * 0.66), int(S * 0.18)), (int(S * 0.90), int(S * 0.34)), (int(S * 0.66), int(S * 0.50))], fill=fill, outline=rim, width=3 * ss)
    return img.resize((size, size), Image.Resampling.LANCZOS)


def draw_icon_arrow_right(size: int = 256) -> Image.Image:
    """Chunky rounded white right arrow for CLAIM & CONTINUE / CONTINUE buttons."""
    ss = 4
    S = size * ss
    img = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    rim = (26, 62, 42, 255)
    fill = (255, 255, 255, 255)
    d.rounded_rectangle([int(S * 0.14), int(S * 0.41), int(S * 0.62), int(S * 0.59)], radius=9 * ss, fill=fill, outline=rim, width=4 * ss)
    d.polygon([(int(S * 0.50), int(S * 0.22)), (int(S * 0.88), int(S * 0.50)), (int(S * 0.50), int(S * 0.78))], fill=fill, outline=rim, width=4 * ss)
    return img.resize((size, size), Image.Resampling.LANCZOS)


def draw_sunbeam_burst(size: int = 512) -> Image.Image:
    """Radial warm golden sunbeams behind the Victory modal."""
    yy, xx = np.mgrid[0:size, 0:size].astype(np.float32)
    cx = (size - 1) * 0.5
    cy = (size - 1) * 0.5
    dx = xx - cx
    dy = yy - cy
    r = np.sqrt(dx * dx + dy * dy) / (size * 0.5)
    ang = np.arctan2(dy, dx)
    rays = 0.5 + 0.5 * np.cos(ang * 12.0)
    rays = np.power(rays, 2.2)
    falloff = (1.0 - smoothstep(0.18, 0.98, r))
    core = (1.0 - smoothstep(0.0, 0.55, r)) * 0.55
    alpha = np.clip((rays * 0.48 + core) * falloff, 0.0, 0.82)
    rgba = np.zeros((size, size, 4), dtype=np.uint8)
    rgba[:, :, 0] = 255
    rgba[:, :, 1] = 228
    rgba[:, :, 2] = 136
    rgba[:, :, 3] = (alpha * 255.0).astype(np.uint8)
    return Image.fromarray(rgba, mode="RGBA")


def draw_sparkle_star(size: int = 96) -> Image.Image:
    """Crisp 4-point golden sparkle glint for confetti & victory sparkles."""
    ss = 4
    S = size * ss
    img = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    cx = S // 2
    pts = [
        (cx, 6 * ss), (cx + 10 * ss, cx - 10 * ss),
        (S - 6 * ss, cx), (cx + 10 * ss, cx + 10 * ss),
        (cx, S - 6 * ss), (cx - 10 * ss, cx + 10 * ss),
        (6 * ss, cx), (cx - 10 * ss, cx - 10 * ss),
    ]
    d.polygon(pts, fill=(255, 242, 168, 255), outline=(245, 186, 42, 255), width=2 * ss)
    return img.resize((size, size), Image.Resampling.LANCZOS)


def draw_blue_pedestal(w: int = 720, h: int = 160) -> Image.Image:
    """Draws an ornate Chibi gold-trimmed royal blue velvet 3-crown pedestal with zero baked text."""
    ss = 3
    W, H = w * ss, h * ss
    img = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    gold_rim = (146, 86, 12, 255)
    gold_lip = (196, 128, 22, 255)
    gold_face = (242, 184, 52, 255)
    gold_hi = (255, 224, 118, 255)
    velvet_dk = (28, 74, 148, 255)
    velvet_md = (45, 108, 198, 255)
    velvet_hi = (78, 146, 232, 255)

    # Bottom golden plinth lip & body
    d.rounded_rectangle([14 * ss, 42 * ss, W - 14 * ss, H - 8 * ss], radius=24 * ss, fill=gold_lip, outline=gold_rim, width=5 * ss)
    d.rounded_rectangle([14 * ss, 30 * ss, W - 14 * ss, H - 22 * ss], radius=24 * ss, fill=gold_face, outline=gold_rim, width=5 * ss)
    # Lush blue velvet cushion
    d.rounded_rectangle([28 * ss, 16 * ss, W - 28 * ss, H - 36 * ss], radius=20 * ss, fill=velvet_dk, outline=gold_rim, width=4 * ss)
    d.rounded_rectangle([34 * ss, 18 * ss, W - 34 * ss, H - 52 * ss], radius=16 * ss, fill=velvet_md)
    d.rounded_rectangle([54 * ss, 22 * ss, W - 54 * ss, 48 * ss], radius=10 * ss, fill=velvet_hi)
    # Gold corner rivets & sparkles
    for sx, sy in [(62 * ss, 66 * ss), (W - 62 * ss, 66 * ss)]:
        d.ellipse([sx - 9 * ss, sy - 9 * ss, sx + 9 * ss, sy + 9 * ss], fill=gold_hi, outline=gold_rim, width=3 * ss)
    return img.resize((w, h), Image.Resampling.LANCZOS)


def draw_crown_victory_top(size: int = 220) -> Image.Image:
    """Draws the cute kawaii golden Chibi crown mascot for the top of the Victory banner."""
    ss = 4
    S = size * ss
    img = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    rim = (118, 62, 8, 255)
    gold_dk = (212, 134, 18, 255)
    gold_md = (255, 198, 52, 255)
    gold_hi = (255, 232, 130, 255)
    # Crown body polygon (3 spikes)
    poly = [
        (int(S * 0.22), int(S * 0.72)),
        (int(S * 0.14), int(S * 0.32)),
        (int(S * 0.34), int(S * 0.50)),
        (int(S * 0.50), int(S * 0.22)),
        (int(S * 0.66), int(S * 0.50)),
        (int(S * 0.86), int(S * 0.32)),
        (int(S * 0.78), int(S * 0.72)),
    ]
    d.polygon(poly, fill=gold_md, outline=rim, width=6 * ss)
    d.rounded_rectangle([int(S * 0.20), int(S * 0.68), int(S * 0.80), int(S * 0.82)], radius=12 * ss, fill=gold_dk, outline=rim, width=6 * ss)
    for px, py, r in [(0.14, 0.30, 0.065), (0.50, 0.20, 0.075), (0.86, 0.30, 0.065)]:
        cx, cy, rr = int(S * px), int(S * py), int(S * r)
        d.ellipse([cx - rr, cy - rr, cx + rr, cy + rr], fill=gold_hi, outline=rim, width=5 * ss)
    # Kawaii eyes & happy smile
    for ex in (0.41, 0.59):
        cx, cy = int(S * ex), int(S * 0.54)
        d.ellipse([cx - 6 * ss, cy - 8 * ss, cx + 6 * ss, cy + 8 * ss], fill=(42, 30, 61, 255))
        d.ellipse([cx - 3 * ss, cy - 5 * ss, cx + 1 * ss, cy - 1 * ss], fill=(255, 255, 255, 255))
    d.arc([int(S * 0.45), int(S * 0.54), int(S * 0.55), int(S * 0.64)], start=10, end=170, fill=(42, 30, 61, 255), width=4 * ss)
    return img.resize((size, size), Image.Resampling.LANCZOS)


def extract_cream_or_blue_crown(vic_sheet: Image.Image) -> Image.Image:
    """Extracts the ornate golden 3D crown while stripping both cream panel AND blue velvet pixels around the base."""
    W, H = vic_sheet.size
    crop = vic_sheet.crop((int(0.456 * W), int(0.294 * H), int(0.542 * W), int(0.415 * H))).convert("RGBA")
    arr = np.array(crop, dtype=np.uint8)
    ch, cw = arr.shape[:2]
    visited = np.zeros((ch, cw), dtype=bool)
    q = deque()
    for x in range(cw):
        q.append((0, x))
        q.append((ch - 1, x))
    for y in range(ch):
        q.append((y, 0))
        q.append((y, cw - 1))
    while q:
        y, x = q.popleft()
        if y < 0 or y >= ch or x < 0 or x >= cw or visited[y, x]:
            continue
        visited[y, x] = True
        r, g, b = int(arr[y, x, 0]), int(arr[y, x, 1]), int(arr[y, x, 2])
        is_cream = r >= 205 and g >= 192 and b >= 164 and (max(r, g, b) - min(r, g, b)) <= 58
        is_blue = b >= r + 24 and b >= g + 8
        if is_cream or is_blue:
            arr[y, x, 3] = 0
            q.append((y, x - 1))
            q.append((y, x + 1))
            q.append((y - 1, x))
            q.append((y + 1, x))
    ys_nz, xs_nz = np.where(arr[:, :, 3] > 28)
    if len(xs_nz) > 0 and len(ys_nz) > 0:
        crop2 = Image.fromarray(arr[int(ys_nz.min()):int(ys_nz.max()) + 1, int(xs_nz.min()):int(xs_nz.max()) + 1], mode="RGBA")
    else:
        crop2 = Image.fromarray(arr, mode="RGBA")
    tw0, th0 = crop2.size
    scale = min(228 / tw0, 228 / th0)
    nw, nh = max(1, int(round(tw0 * scale))), max(1, int(round(th0 * scale)))
    canvas = Image.new("RGBA", (256, 256), (0, 0, 0, 0))
    canvas.paste(crop2.resize((nw, nh), Image.Resampling.LANCZOS), ((256 - nw) // 2, (256 - nh) // 2))
    return canvas


def generate_phase7_results() -> None:
    RESULTS_OUT_DIR.mkdir(parents=True, exist_ok=True)
    ICONS_OUT_DIR.mkdir(parents=True, exist_ok=True)

    vic_src = resolve_mockup("screen_victory.png", "Gemini_Generated_Image_1yjjqo1yjjqo1yjj.png")
    def_src = resolve_mockup("screen_defeat.png", "Gemini_Generated_Image_jadlijjadlijjadl.png")
    vic_im = Image.open(vic_src).convert("RGBA")
    def_im = Image.open(def_src).convert("RGBA")

    # Mascots & Crown Props from Victory/Defeat Mockups
    extract_cream_sprite(vic_im, (0.240, 0.335, 0.352, 0.562), 384).save(RESULTS_OUT_DIR / "chibi_king_victory.png", "PNG")
    extract_cream_sprite(vic_im, (0.650, 0.338, 0.752, 0.562), 384).save(RESULTS_OUT_DIR / "chibi_knight_victory.png", "PNG")
    extract_cream_or_blue_crown(vic_im).save(RESULTS_OUT_DIR / "crown_gold_3d.png", "PNG")
    extract_cream_sprite(vic_im, (0.520, 0.473, 0.565, 0.533), 160).save(RESULTS_OUT_DIR / "icon_crown_silver.png", "PNG")
    draw_crown_victory_top(220).save(RESULTS_OUT_DIR / "crown_victory_top.png", "PNG")
    draw_blue_pedestal(720, 160).save(RESULTS_OUT_DIR / "pedestal_blue_velvet.png", "PNG")

    extract_cream_sprite(def_im, (0.252, 0.300, 0.355, 0.482), 384).save(RESULTS_OUT_DIR / "chibi_knight_defeat_dizzy.png", "PNG")
    extract_cream_sprite(def_im, (0.646, 0.308, 0.742, 0.490), 384).save(RESULTS_OUT_DIR / "chibi_king_comfort.png", "PNG")
    extract_cream_sprite(def_im, (0.362, 0.598, 0.402, 0.664), 256).save(ICONS_OUT_DIR / "icon_trophy_loss.png", "PNG")
    extract_cream_sprite(def_im, (0.506, 0.600, 0.548, 0.662), 256).save(ICONS_OUT_DIR / "icon_coin_stack.png", "PNG")
    extract_cream_sprite(def_im, (0.592, 0.600, 0.630, 0.662), 256).save(ICONS_OUT_DIR / "icon_xp_star.png", "PNG")

    gold_trophy_src = ICONS_OUT_DIR / "icon_battle.png"
    if gold_trophy_src.exists():
        Image.open(gold_trophy_src).convert("RGBA").save(ICONS_OUT_DIR / "icon_trophy_gold.png", "PNG")

    draw_arched_ribbon(920, 260, "#F54C4F", "#B81925", "#FFD24C", "#8F141C", "#8D141C", is_victory=True).save(RESULTS_OUT_DIR / "ribbon_victory_red.png", "PNG")
    draw_arched_ribbon(920, 260, "#667EEA", "#3B4EA8", "#D7E1F2", "#2D3876", "#313F8B", is_victory=False).save(RESULTS_OUT_DIR / "ribbon_defeat_blue.png", "PNG")
    draw_chest_golden_toy(256).save(RESULTS_OUT_DIR / "chest_golden_toy.png", "PNG")
    draw_elixir_shard(256).save(ICONS_OUT_DIR / "icon_elixir_shard.png", "PNG")
    draw_icon_share(256).save(ICONS_OUT_DIR / "icon_share.png", "PNG")
    draw_icon_arrow_right(256).save(ICONS_OUT_DIR / "icon_arrow_right.png", "PNG")
    draw_sunbeam_burst(512).save(RESULTS_OUT_DIR / "sunbeam_burst.png", "PNG")
    draw_sparkle_star(96).save(RESULTS_OUT_DIR / "sparkle_star.png", "PNG")
    make_toy_rect(64, 36, 6.0, "#FFFFFF", "#F8F8F8", "#E6E6E6", "#D2D2D2", "#E0E0E0", lip_px=0.0, border_px=1.0, gloss_strength=0.20, shadow_alpha=0.0, pad=2.0).save(RESULTS_OUT_DIR / "confetti_piece.png", "PNG")
    print(f"[PHASE7] Exported result mascots, ribbons, props & reward icons to {RESULTS_OUT_DIR.relative_to(ROOT)}")


def main() -> None:
    export_background()
    slice_icons()
    generate_primitives()
    generate_phase7_results()
    print("[prepare_ui_assets] Complete.")


if __name__ == "__main__":
    main()
