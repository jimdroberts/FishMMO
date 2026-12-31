#!/usr/bin/env python3
"""
Item icons for FishMMO: one per item template, drawn from what the item is.

Same flat vector style as the ability icons (generate_ability_icons.py, whose drawing primitives this reuses): a filled
silhouette, a dark outline around each layer, a few dark interior lines. Items are COLOURED, though: a raw material is
told apart from its siblings by colour first. Each icon is

  * a glyph chosen by the item's kind: a crafting material's Family (Herb, Crystal, Ore, Marine, Wood, Fungus, Bone) and
    keywords in its name and description (a herb may be a flower, leaves, a root, berries or moss), or the template type
    and equipment slot for gear, potions, rations, scrolls and books;
  * varied per item by a stable hash of its name (petal and leaf counts, facets, cluster layout, cap shape), so no two
    siblings are the same picture;
  * tinted by the first colour word in its name or description ("malachite-green", "lavender", "smoky-amber"), else a
    colour for its family.

    python3 generate_item_icons.py               render PNGs into Assets/Sprites/ItemIcons
    python3 generate_item_icons.py --sheet F     also write a contact sheet to F (for review)
    python3 generate_item_icons.py --only A B    render only these items (by template name); nothing written into the project
    python3 generate_item_icons.py --assign      also write sprite .meta files (stable GUIDs), register the sprites in
                                                 Client_Static_Permanent and set every item template's icon

Re-running is safe: PNGs are overwritten, an existing .meta (and so its GUID) is kept, an existing addressable entry is
left alone, a template's icon is only rewritten when it differs. Item icons are AssetReferenceSprite fields
(BaseItemTemplate.icon): written as the m_AssetGUID block. A template still holding the field's older direct-sprite form
(`icon: {fileID: ...}`, which the AssetReference cannot read) is rewritten to the block.
"""

import argparse
import colorsys
import glob
import hashlib
import importlib.util
import math
import os
import random
import re
import sys

import numpy as np
from PIL import Image, ImageDraw

SCRIPT_DIR = os.path.dirname(os.path.abspath(__file__))
_spec = importlib.util.spec_from_file_location("ability_icons", os.path.join(SCRIPT_DIR, "generate_ability_icons.py"))
ab = importlib.util.module_from_spec(_spec)
_spec.loader.exec_module(ab)

UNITY_DIR = ab.UNITY_DIR
ICON_FOLDER = "Assets/Sprites/ItemIcons"
GROUP_FILE = ab.GROUP_FILE
GROUP_LABEL = ab.GROUP_LABEL
TEMPLATE_GLOB = "Assets/FishMMO/**/*.asset"

N, SS, W = ab.N, ab.SS, ab.W
INK = ab.INK
place, S, R, T = ab.place, ab.S, ab.R, ab.T
circle_pts, star, teardrop, tapered, arc, bez, qbez, rrect, plus, sparkle = (
	ab.circle_pts, ab.star, ab.teardrop, ab.tapered, ab.arc, ab.bez, ab.qbez, ab.rrect, ab.plus, ab.sparkle)
ERASE = ab.ERASE


# =============================================================================================
# Colour
# =============================================================================================

def rgb(h):
	h = h.lstrip("#")
	return np.array([int(h[i:i + 2], 16) for i in (0, 2, 4)], dtype=np.float64)


COLOUR_WORDS = [
	# (words, colour) — first word found in the name, then in the description, wins.
	(("crimson", "scarlet", "blood", "ruby", "cinnabar", "red"), "#c8423a"),
	(("rose", "pink", "coral"), "#e0849a"),
	(("orange", "saffron", "rust", "copper-red", "tangerine"), "#e08a2c"),
	(("amber", "honey", "tawny"), "#d99a2b"),
	(("gold", "golden", "yellow", "sulphur", "sulfur", "lemon", "brass"), "#e3c33c"),
	(("lime", "chartreuse"), "#a6d14a"),
	(("emerald", "malachite", "jade", "green"), "#4aa35a"),
	(("teal", "blue-green", "turquoise", "verdigris"), "#33a3a0"),
	(("azure", "sapphire", "cobalt", "indigo", "blue"), "#3f78c9"),
	(("lavender", "lilac", "mauve"), "#a98ad6"),
	(("violet", "purple", "amethyst", "plum"), "#8b4fbf"),
	(("black", "jet", "obsidian", "soot", "charcoal"), "#3a3a44"),
	(("smoky", "dark", "umber", "brown", "bronze", "chestnut", "tan"), "#8a6040"),
	(("grey", "gray", "slate", "ash", "lead"), "#8d9299"),
	(("silver", "pewter", "steel", "tin"), "#c4ccd4"),
	(("white", "pale", "ivory", "bleached", "cream", "snow", "milky", "clear", "water-clear", "glass"), "#e8ecef"),
]

FAMILY_COLOUR = {
	"Herb": "#5aa851", "Crystal": "#9fd6e6", "Ore": "#9a8b7a", "Marine": "#e2c9a0",
	"Wood": "#9b6b42", "Fungus": "#c9a27a", "Bone": "#e6dcc4",
}


def colour_for(name, description, fallback):
	for text in (name.lower(), description.lower()):
		best = None
		for words, colour in COLOUR_WORDS:
			for w in words:
				m = re.search(r"(?<![a-z])" + re.escape(w) + r"(?![a-z])", text)
				if m and (best is None or m.start() < best[0]):
					best = (m.start(), colour)
		if best:
			return rgb(best[1])
	return rgb(fallback)


def shade(c, f):
	h, l, s = colorsys.rgb_to_hls(*(c / 255.0))
	return np.array(colorsys.hls_to_rgb(h, max(0.0, min(1.0, l * f)), s)) * 255.0


def mix(a, b, t):
	return a * (1 - t) + b * t


GREEN = rgb("#5f9e4a")
GOLD = rgb("#e8c44a")
STEEL = rgb("#b9c2cc")
LEATHER = rgb("#9a6a40")
GLASS = rgb("#cfe6ee")
PARCHMENT = rgb("#e8d8b0")


# =============================================================================================
# A coloured icon: every layer carries its own fill colour
# =============================================================================================

class ColourIcon(ab.Icon):
	def __init__(self, colour):
		self.colours = []
		self.default = colour
		super().__init__()

	def layer(self, colour=None):
		super().layer()
		self.colours.append(colour if colour is not None else self.default)
		return self


def render(icon):
	rgbf = np.zeros((W, W, 3), dtype=np.float64)
	alpha = np.zeros((W, W), dtype=np.float64)
	r = int(round(ab.OUTLINE * SS))
	# A soft top-to-bottom light, so a flat fill reads as a solid thing.
	light = np.linspace(1.12, 0.84, W)[:, None, None]
	for (fill, cut, _, _), colour in zip(icon.layers, icon.colours):
		F = np.asarray(fill) > 127
		if not F.any():
			continue
		C = np.asarray(cut) > 127
		O = ab.dilate(F, r).astype(np.float64)
		body = (F & ~C).astype(np.float64)
		col = np.clip(colour[None, None, :] * light, 0, 255)
		lrgb = INK[None, None, :] * (O - body)[..., None] + col * body[..., None]
		rgbf = lrgb + rgbf * (1 - O)[..., None]
		alpha = O + alpha * (1 - O)
	rgbf = rgbf.reshape(N, SS, N, SS, 3).mean(axis=(1, 3))
	alpha = alpha.reshape(N, SS, N, SS).mean(axis=(1, 3))
	safe = np.where(alpha > 1e-6, alpha, 1.0)
	out = np.dstack([rgbf / safe[..., None], alpha * 255.0])
	return Image.fromarray(np.clip(out, 0, 255).astype(np.uint8), "RGBA")


# =============================================================================================
# Glyphs (128-unit frame, y down). Each takes (g, rng, colour).
# =============================================================================================

def leaf(g, x, y, length, angle, width=0.42):
	tip = (x + length * math.cos(math.radians(angle)), y + length * math.sin(math.radians(angle)))
	nx, ny = -math.sin(math.radians(angle)), math.cos(math.radians(angle))
	w = length * width
	mid = ((x + tip[0]) / 2, (y + tip[1]) / 2)
	pts = qbez((x, y), (mid[0] + nx * w, mid[1] + ny * w), tip, 14) + qbez(tip, (mid[0] - nx * w, mid[1] - ny * w), (x, y), 14)
	g.poly(pts)
	g.cutline([(x, y), (mid[0], mid[1])])


def g_flower(g, rng, c):
	g.layer(GREEN)
	g.line(qbez((64, 120), (60 + rng.uniform(-10, 10), 92), (64, 64)), 7)
	for side in (-1, 1):
		leaf(g, 62, 100 - rng.uniform(0, 10), 26, 180 + 35 if side < 0 else -35)
	g.layer(c)
	n = rng.choice((5, 5, 6, 7, 8))
	rot = rng.uniform(0, 360)
	plen = rng.uniform(26, 34)
	for k in range(n):
		a = rot + k * 360 / n
		x, y = 64 + 8 * math.cos(math.radians(a)), 48 + 8 * math.sin(math.radians(a))
		leaf(g, x, y, plen, a, width=rng.uniform(0.4, 0.6))
	g.layer(GOLD if np.linalg.norm(c - GOLD) > 60 else rgb("#b86b2a"))
	g.circle(64, 48, rng.uniform(9, 13))


def g_leaves(g, rng, c):
	g.layer(c)
	bend = rng.uniform(-30, 30)
	stem = qbez((44 + rng.uniform(-8, 8), 118), (64 + bend, 70), (80 + rng.uniform(-14, 10), 14), 20)
	g.line(stem, rng.uniform(4, 6))
	k = rng.randint(3, 8)
	width = rng.choice((0.22, 0.32, 0.45, 0.6))
	length = rng.uniform(20, 36)
	paired = rng.random() < 0.35
	for i in range(k):
		t = 0.18 + 0.78 * i / max(1, k - 1)
		x, y = stem[int(t * (len(stem) - 1))]
		sides = (-1, 1) if paired else ((1 if i % 2 else -1),)
		for side in sides:
			ang = -90 + side * rng.uniform(35, 75)
			leaf(g, x, y, length * (1.15 - 0.5 * t), ang, width)


def g_root(g, rng, c):
	g.layer(GREEN)
	for k in range(3):
		leaf(g, 64, 40, rng.uniform(22, 30), -90 + (k - 1) * 30, 0.35)
	g.layer(c)
	bulb = teardrop(64, 72, rng.uniform(22, 28), 64, 40)
	g.poly(bulb)
	for k in range(rng.randint(3, 5)):
		a = 70 + k * 12 + rng.uniform(-6, 6)
		g.line(qbez((64 + (k - 2) * 6, 92), (64 + (k - 2) * 12, 108), (64 + 40 * math.cos(math.radians(a)) * (1 if k % 2 else -1) * 0.6, 122)), 4)
	g.cutline(arc(64, 72, 14, 200, 330))


def g_berries(g, rng, c):
	g.layer(GREEN)
	g.line(qbez((64, 10), (70, 30), (64, 46)), 5)
	leaf(g, 66, 28, 30, -20, 0.45)
	g.layer(c)
	n = rng.randint(5, 9)
	pts = []
	for i in range(n):
		row = int(math.sqrt(i * 2))
		x = 64 + (i - row * (row + 1) / 2 - row / 2) * 20 + rng.uniform(-3, 3)
		y = 54 + row * 18 + rng.uniform(-3, 3)
		pts.append((x, y))
	for x, y in pts:
		g.circle(x, y, rng.uniform(11, 14))
	for x, y in pts:
		g.cutline(arc(x - 3, y - 3, 5, 200, 290))


def g_moss(g, rng, c):
	g.layer(c)
	base = []
	k = rng.randint(5, 8)
	for i in range(k + 1):
		x = 14 + 100 * i / k
		base.append((x, 104 - rng.uniform(20, 46) * math.sin(math.pi * i / k) - rng.uniform(0, 10)))
	pts = [(14, 112)] + [p for p in base] + [(114, 112)]
	g.poly(qbez(pts[0], (64, 30), pts[-1], 30) if False else pts)
	for i in range(1, k):
		x, y = base[i]
		g.cutline([(x, y + 6), (x + rng.uniform(-6, 6), 104)])


def crystal_prism(g, cx, base, h, w, ang):
	with g.at(R(ang, cx, base)):
		g.poly([(cx - w, base), (cx - w, base - h), (cx, base - h - w * 1.2), (cx + w, base - h), (cx + w, base)])
		g.cutline([(cx, base - h - w * 1.2), (cx, base)])


def g_cluster(g, rng, c):
	g.layer(shade(c, 0.6))
	g.poly([(22, 118), (106, 118), (98, 104), (30, 104)])
	k = rng.randint(2, 4)
	angs = sorted(rng.uniform(-35, 35) for _ in range(k))
	for i, a in enumerate(angs):
		g.layer(c if i != k // 2 else shade(c, 1.15))
		crystal_prism(g, 64 + (i - (k - 1) / 2) * 16, 110, rng.uniform(42, 76) * (1.0 if i == k // 2 else 0.8), rng.uniform(9, 13), a)


def g_gem(g, rng, c):
	g.layer(c)
	n = rng.choice((6, 8))
	outer = [(64 + 48 * math.cos(math.radians(360 / n * k - 90)), 66 + 40 * math.sin(math.radians(360 / n * k - 90))) for k in range(n)]
	g.poly(outer)
	inner = [(64 + 24 * math.cos(math.radians(360 / n * k - 90)), 60 + 18 * math.sin(math.radians(360 / n * k - 90))) for k in range(n)]
	g.cutline(inner, closed=True)
	for a, b in zip(inner, outer):
		g.cutline([a, b])


def g_nodule(g, rng, c):
	g.layer(shade(c, 0.75))
	pts = [(64 + 46 * (1 + 0.12 * math.sin(k * 1.7 + rng.uniform(0, 1))) * math.cos(math.radians(k * 30)),
			66 + 40 * (1 + 0.12 * math.cos(k * 2.3)) * math.sin(math.radians(k * 30))) for k in range(12)]
	g.poly(pts)
	g.layer(c)
	g.circle(64, 66, 26, ry=22)
	g.circle(64 + rng.uniform(-6, 6), 64, 8, mode=ERASE)


def g_ice(g, rng, c):
	g.layer(c)
	g.poly([(24, 50), (64, 30), (104, 50), (104, 96), (64, 116), (24, 96)])
	g.cutline([(24, 50), (64, 70), (104, 50)])
	g.cutline([(64, 70), (64, 116)])
	for k in range(2):
		g.cutline([(40 + k * 30, 80), (48 + k * 30, 92)])


def g_meteor(g, rng, c):
	g.layer(rgb("#3a3a44"))
	pts = [(64 + 44 * (1 + rng.uniform(-0.18, 0.12)) * math.cos(math.radians(k * 36)), 66 + 38 * (1 + rng.uniform(-0.18, 0.12)) * math.sin(math.radians(k * 36))) for k in range(10)]
	g.poly(pts)
	g.layer(c)
	for k in range(rng.randint(3, 5)):
		g.poly(star(rng.uniform(40, 88), rng.uniform(46, 86), 9, 3, 4))


def rock(g, rng, cx=64, cy=70, rx=48, ry=40, k=9):
	return [(cx + rx * (1 + rng.uniform(-0.2, 0.1)) * math.cos(math.radians(i * 360 / k + rng.uniform(-8, 8))),
			 cy + ry * (1 + rng.uniform(-0.2, 0.1)) * math.sin(math.radians(i * 360 / k + rng.uniform(-8, 8)))) for i in range(k)]


def g_ore(g, rng, c):
	g.layer(rgb("#7d7a76"))
	pts = rock(g, rng)
	g.poly(pts)
	g.cutline([pts[2], (64, 70), pts[6]])
	g.layer(c)
	for _ in range(rng.randint(4, 7)):
		x, y = rng.uniform(34, 94), rng.uniform(44, 96)
		g.poly([(x - 7, y), (x, y - 9), (x + 8, y - 1), (x + 2, y + 8)])


def g_nugget(g, rng, c):
	g.layer(c)
	pts = rock(g, rng, rx=40, ry=30, k=11)
	g.poly(pts)
	g.cutline(arc(56, 62, 14, 200, 300))
	g.cutline(arc(76, 78, 10, 20, 120))


def g_salt(g, rng, c):
	for i in range(rng.randint(3, 5)):
		g.layer(c if i % 2 == 0 else shade(c, 0.85))
		x, y, s = rng.uniform(28, 92), rng.uniform(40, 96), rng.uniform(14, 22)
		g.poly([(x - s, y), (x, y - s * 0.6), (x + s, y), (x, y + s * 0.6)])
		g.poly([(x - s, y), (x - s, y + s * 0.8), (x, y + s * 1.4), (x, y + s * 0.6)])
		g.poly([(x + s, y), (x + s, y + s * 0.8), (x, y + s * 1.4), (x, y + s * 0.6)])


def g_heap(g, rng, c):
	g.layer(c)
	g.poly(qbez((12, 112), (64, rng.uniform(10, 30)), (116, 112), 30))
	for k in range(4):
		x = 34 + k * 20 + rng.uniform(-4, 4)
		g.cutline([(x, 104), (x + 6, 90)])


def g_shell(g, rng, c):
	g.layer(c)
	if rng.random() < 0.5:  # scallop
		ribs = rng.randint(6, 9)
		pts = [(64, 110)] + arc(64, 70, 50, 200, 340) + [(64, 110)]
		g.poly(pts)
		g.poly([(46, 110), (82, 110), (72, 98), (56, 98)])
		for k in range(1, ribs):
			a = 200 + 140 * k / ribs
			g.cutline([(64, 104), (64 + 46 * math.cos(math.radians(a)), 70 + 46 * math.sin(math.radians(a)))])
	else:  # spiral whelk
		pts = []
		for i in range(60):
			t = i / 59
			r = 8 + 44 * t
			a = 720 * (1 - t) * math.pi / 180
			pts.append((64 + r * math.cos(a), 64 + r * math.sin(a) * 0.9))
		g.poly(pts + [(64, 64)])
		g.cutline(pts[:40])


def g_coral(g, rng, c):
	g.layer(c)
	def branch(x, y, a, l, d):
		x2, y2 = x + l * math.cos(math.radians(a)), y + l * math.sin(math.radians(a))
		g.line([(x, y), (x2, y2)], 9 - d * 2)
		if d < 2:
			for s in (-1, 1):
				branch(x2, y2, a + s * rng.uniform(20, 40), l * 0.7, d + 1)
	branch(64, 120, -90, 40, 0)


def g_sponge(g, rng, c):
	g.layer(c)
	g.poly(rrect(30, 22, 98, 118, 24))
	for _ in range(rng.randint(5, 8)):
		g.circle(rng.uniform(42, 86), rng.uniform(36, 104), rng.uniform(4, 7), mode=ERASE)


def g_kelp(g, rng, c):
	g.layer(c)
	for k in range(3):
		x0 = 40 + k * 24
		pts = [(x0 + 10 * math.sin(i * 0.5 + k), 120 - i * 7) for i in range(15)]
		g.poly(tapered(pts, 12, 4))


def g_pearl(g, rng, c):
	g.layer(rgb("#cdb38f"))
	g.poly(arc(64, 74, 50, 0, 180) + [(14, 74)])
	g.layer(c)
	g.circle(64, 60, 28)
	g.cutline(arc(56, 52, 12, 200, 280))


def g_fish(g, rng, c):
	g.layer(c)
	g.poly(arc(60, 64, 42, -150, 150, ry=24) + [(104, 64)])
	g.poly([(96, 64), (122, 40), (116, 64), (122, 88)])
	g.circle(36, 58, 5, mode=ERASE)
	g.cutline(arc(50, 64, 20, -60, 60))


def g_lump(g, rng, c):
	g.layer(c)
	g.poly(rock(g, rng, rx=46, ry=34, k=10))
	g.cutline(arc(58, 66, 18, 190, 300))


def g_log(g, rng, c):
	angle = rng.uniform(-28, 12)
	length = rng.uniform(70, 92)
	rings = rng.randint(1, 3)
	with g.at(R(angle)):
		g.layer(shade(c, 0.8))
		g.poly(rrect(108 - length, 48, 100, 96, 8))
		for k in range(rng.randint(2, 4)):
			x = 116 - length + k * (length - 20) / 4
			g.cutline([(x, 56 + rng.uniform(0, 6)), (x + 12, 56 + rng.uniform(0, 6))])
		if rng.random() < 0.5:
			g.circle(108 - length * 0.55, 84, 5, mode=ERASE)
		g.layer(shade(c, 1.25))
		g.circle(98, 72, 26, ry=26)
		for r in range(rings):
			g.cutline(circle_pts(98, 72, 6 + r * 7), closed=True)


def g_plank(g, rng, c):
	k = rng.randint(2, 3)
	for i in range(k):
		g.layer(shade(c, 1.0 + 0.1 * i))
		with g.at(R(-20 + i * 8)):
			g.poly(rrect(14, 44 + i * 18, 114, 62 + i * 18, 3))
			g.cutline([(30, 53 + i * 18), (60, 51 + i * 18)])


def g_bark(g, rng, c):
	g.layer(c)
	pts = qbez((20, 30), (64, 10), (108, 34), 20) + qbez((108, 34), (118, 70), (100, 110), 14) + qbez((100, 110), (60, 124), (24, 104), 20) + qbez((24, 104), (10, 70), (20, 30), 14)
	g.poly(pts)
	for k in range(4):
		x = 34 + k * 20
		g.cutline(qbez((x, 34), (x + rng.uniform(-8, 8), 70), (x + rng.uniform(-6, 6), 106)))


def g_bamboo(g, rng, c):
	for k in range(rng.randint(2, 3)):
		g.layer(shade(c, 1.0 + 0.08 * k))
		x = 44 + k * 22
		g.poly(rrect(x - 8, 12 + k * 6, x + 8, 120, 6))
		for y in (40 + k * 4, 74 + k * 4):
			g.cutline([(x - 8, y), (x + 8, y)])


def g_resin(g, rng, c):
	g.layer(c)
	g.poly(teardrop(64, 76, 34, 64, 16))
	g.cutline(arc(54, 70, 14, 190, 260))


def g_mushroom(g, rng, c):
	k = rng.choice((1, 1, 2, 3))
	for i in range(k):
		s = 1.0 if i == 0 else 0.62
		cx = 64 + (0 if i == 0 else (-30 if i == 1 else 32))
		with g.at(place(cx, 64 + (0 if i == 0 else 22), s)):
			g.layer(rgb("#efe3c8"))
			g.poly(rrect(52, 58, 76, 120, 8))
			g.layer(c)
			shape = rng.choice(("dome", "flat", "cone"))
			if shape == "dome":
				g.poly(arc(64, 62, 48, 180, 360, ry=38) + [(16, 62)])
			elif shape == "flat":
				g.poly(arc(64, 64, 52, 190, 350, ry=20) + [(116, 70), (12, 70)])
			else:
				g.poly([(18, 66), (64, 6), (110, 66)])
			for _ in range(rng.randint(0, 4)):
				g.circle(rng.uniform(36, 92), rng.uniform(34, 56), rng.uniform(4, 6), mode=ERASE)


def g_horn(g, rng, c):
	g.layer(c)
	pts = [(30 + 70 * t + 10 * math.sin(t * 3), 112 - 96 * t ** 0.9 + 20 * math.sin(t * math.pi)) for t in [i / 20 for i in range(21)]]
	g.poly(tapered(pts, 30, 3))
	for i in range(3, 17, 4):
		x, y = pts[i]
		g.cutline([(x - 8, y - 6), (x + 8, y + 6)])


def g_bone(g, rng, c):
	g.layer(c)
	with g.at(R(-40)):
		g.poly(rrect(34, 56, 94, 72, 6))
		for x in (32, 96):
			for dy in (-9, 9):
				g.circle(x, 64 + dy, 12)


def g_tooth(g, rng, c):
	g.layer(c)
	g.poly(qbez((40, 20), (64, 4), (88, 20), 10) + qbez((88, 20), (86, 80), (66, 122), 14) + qbez((66, 122), (44, 80), (40, 20), 14))
	g.cutline([(52, 30), (64, 26), (76, 30)])


def g_potion(g, rng, c):
	g.layer(GLASS)
	g.poly(arc(64, 82, 36, 0, 360))
	g.poly(rrect(52, 18, 76, 56, 4))
	g.layer(rgb("#8a6040"))
	g.poly(rrect(50, 10, 78, 24, 4))
	g.layer(c)
	g.poly(arc(64, 82, 30, -10, 190) + [(36, 82)])
	g.cutline(arc(54, 74, 12, 200, 260))


def g_ration(g, rng, c):
	g.layer(rgb("#c99a5a"))
	g.poly(arc(64, 74, 50, 180, 360, ry=34) + [(14, 74), (14, 96), (114, 96), (114, 74)])
	for k in range(3):
		g.cutline(qbez((38 + k * 26, 52), (46 + k * 26, 62), (40 + k * 26, 74)))
	g.layer(rgb("#e8d8b0"))
	g.poly(rrect(22, 92, 106, 108, 4))


def g_scroll(g, rng, c, emblem=None):
	g.layer(PARCHMENT)
	g.poly(rrect(26, 26, 102, 102, 4))
	for y in (26, 102):
		g.layer(shade(PARCHMENT, 0.8))
		g.poly(rrect(18, y - 10, 110, y + 10, 10))
	g.layer(c)
	g.poly(rrect(56, 90, 72, 120, 3))
	if emblem in ab.GLYPHS:
		g.layer(rgb("#5a4a3a"))
		with g.at(place(64, 62, 0.42)):
			ab.GLYPHS[emblem](g)
	else:
		for y in (46, 60, 74):
			g.cutline([(40, y), (88, y)])


def g_book(g, rng, c, emblem=None):
	g.layer(shade(c, 0.7))
	g.poly(rrect(20, 18, 108, 112, 6))
	g.layer(PARCHMENT)
	g.poly(rrect(28, 100, 104, 116, 3))
	g.layer(c)
	g.poly(rrect(24, 14, 104, 104, 6))
	g.layer(GOLD)
	if emblem in ab.GLYPHS:
		with g.at(place(64, 58, 0.44)):
			ab.GLYPHS[emblem](g)
	else:
		g.circle(64, 58, 18)


def g_sword(g, rng, c):
	g.layer(c)
	ab.sword(g, (24, 104), (108, 20))


def g_shield(g, rng, c):
	g.layer(c)
	ab.shield(g)


def g_cuirass(g, rng, c):
	g.layer(c)
	ab.cuirass(g)


def g_boot(g, rng, c):
	g.layer(c)
	ab.boot(g)


def g_glove(g, rng, c):
	g.layer(c)
	g.poly(rrect(36, 50, 92, 116, 10))
	for k in range(4):
		g.poly(rrect(36 + k * 14, 18 + abs(1.5 - k) * 8, 48 + k * 14, 60, 6))
	g.poly(teardrop(32, 74, 12, 14, 52))
	g.cutline([(36, 98), (92, 98)])


def g_helm(g, rng, c):
	g.layer(c)
	g.poly(arc(64, 70, 46, 180, 360, ry=52) + [(110, 70), (110, 108), (18, 108), (18, 70)])
	g.poly(rrect(14, 104, 114, 116, 4))
	g.cutline([(36, 74), (92, 74)])
	g.cutline([(64, 74), (64, 100)])


def g_legs(g, rng, c):
	g.layer(c)
	g.poly([(30, 14), (98, 14), (104, 116), (76, 116), (64, 54), (52, 116), (24, 116)])
	g.cutline([(30, 30), (98, 30)])


def g_candlestick(g, rng, c):
	# A silver stick with three arms, one candle gone.
	g.line(arc(64, 44, 34, 0, 180), 7)
	for x, y in ((30, 44), (64, 38), (98, 44)):
		g.poly(rrect(x - 10, y - 6, x + 10, y + 3, 3))
	g.poly(rrect(59, 40, 69, 104, 4))
	g.circle(64, 82, 9)
	g.poly([(38, 116), (46, 102), (82, 102), (90, 116)])
	g.cutline([(46, 109), (82, 109)])
	g.layer(PARCHMENT)
	g.poly(rrect(24, 16, 36, 40, 3))
	g.poly(rrect(58, 8, 70, 34, 3))


def g_seed_lantern(g, rng, c):
	# A seed pod in a silver rim, hanging from its ring; the light in it is out.
	g.line(arc(64, 20, 9, 0, 360), 4, closed=True)
	g.line([(64, 29), (64, 40)], 5)
	g.poly(rrect(44, 38, 84, 47, 4))
	g.poly(rrect(48, 104, 80, 112, 4))
	g.layer(rgb("#36594f"))
	g.poly(qbez((48, 47), (22, 78), (50, 104)) + qbez((78, 104), (106, 78), (80, 47)))
	g.cutline(qbez((64, 48), (54, 76), (64, 103)))
	g.cutline(qbez((54, 48), (34, 77), (55, 103)))
	g.cutline(qbez((74, 48), (94, 77), (73, 103)))


def g_signet(g, rng, c):
	# A heavy ring seen from the front, a broken chain link cut into its face.
	g.line(arc(64, 78, 32, 0, 360), 13, closed=True)
	g.poly([(38, 24), (90, 24), (98, 40), (84, 60), (44, 60), (30, 40)])
	g.cutline([(46, 41), (58, 41)])
	g.cutline([(70, 41), (82, 41)])
	g.cutline([(60, 34), (68, 48)])


def g_saddle(g, rng, c):
	# A riding saddle in profile (issue #109): the seat dipping between the pommel and the cantle, the skirt below, a
	# stirrup hanging from its leather.
	g.layer(c)
	g.poly(qbez((14, 40), (24, 64), (52, 62)) + qbez((52, 62), (80, 60), (106, 30)) +
		   [(114, 34), (108, 66), (92, 80), (30, 80), (18, 66)])
	g.layer(shade(c, 0.75))
	g.poly([(34, 78), (86, 78), (80, 100), (40, 100)])
	g.layer(STEEL)
	g.line([(60, 80), (60, 104)], 4)
	g.line(arc(60, 112, 9, 180, 360) + [(69, 118), (51, 118)], 5, closed=True)
	g.cutline(qbez((26, 66), (60, 72), (100, 52)))


# =============================================================================================
# Classification
# =============================================================================================

def has(text, *words):
	return any(re.search(r"(?<![a-z])" + re.escape(w), text) for w in words)


def classify(item):
	"""(glyph function, fallback colour hex, extra kwargs) for one item."""
	name, desc, kind, family, slot = item["name"], item["desc"], item["kind"], item["family"], item["slot"]
	text = (name + " " + desc).lower()
	n = name.lower()
	if kind == "ArmorTemplate" or kind == "WeaponTemplate":
		metal = "#b9c2cc" if not has(text, "leather", "cloth", "linen", "wool") else "#9a6a40"
		return {"Chest": (g_cuirass, metal), "Feet": (g_boot, "#9a6a40"), "Hands": (g_glove, "#9a6a40"), "Head": (g_helm, metal),
				"Legs": (g_legs, metal), "Primary": (g_sword, "#c4ccd4"), "Secondary": (g_shield, "#8a6a4a")}.get(
			slot, (g_sword, "#c4ccd4")) + ({},)
	if "candlestick" in n:
		return g_candlestick, "#c4ccd4", {}
	if "seed lantern" in n:
		return g_seed_lantern, "#c4ccd4", {}
	if "signet" in n:
		return g_signet, "#b98a3a", {}
	if kind == "SaddleTemplate":
		# Tinted by the mount it names (issue #109).
		tint = {"cow": "#9a6a40", "llama": "#c9a27a", "horse": "#7a4a2a", "frog": "#5a8a3a", "dragon": "#8a2a22"}
		return g_saddle, next((v for k, v in tint.items() if k in n), "#8a5a34"), {}
	if kind == "KnowledgeScrollTemplate":
		emblem = "Fireball" if "fireball" in n else "Flame" if "flame" in n and "impact" not in n else "Bolt" if "projectile" in n else "Nova" if "impact" in n else None
		if has(n, "codex", "tome", "book"):
			return g_book, "#7a3a3a", {"emblem": "Fireball" if "sphere" in n or "fire" in n else emblem}
		return g_scroll, "#a83a3a", {"emblem": emblem}
	if kind == "ResourceConsumableTemplate":
		if has(text, "ration", "bread", "food", "meal", "jerky"):
			return g_ration, "#c99a5a", {}
		return g_potion, ("#c8423a" if has(text, "heal", "health") else "#3f78c9" if has(text, "mana") else "#33a3a0"), {}
	fam = family or "Ore"
	if fam == "Herb":
		if has(text, "root", "tuber", "bulb", "rhizome", "salep", "ginseng"):
			return g_root, "#c9a27a", {}
		if has(text, "berry", "berries", "fruit", "seed", "pod", "grape", "nut", "cone", "hips"):
			return g_berries, "#8b3fb0", {}
		if has(text, "moss", "lichen", "mat", "algae", "liverwort"):
			return g_moss, "#6f9a3a", {}
		if has(text, "petal", "flower", "bloom", "blossom", "rose", "lily", "crocus", "orchid", "daisy", "chamomile", "poppy",
			   "bergamot", "pompom", "rosette", "saffron", "violet", "iris", "aster", "thistle"):
			return g_flower, "#d8a0c8", {}
		return g_leaves, "#5aa851", {}
	if fam == "Crystal":
		if has(text, "ice"):
			return g_ice, "#bfe2f2", {}
		if has(text, "meteor", "star-stone", "fusion crust"):
			return g_meteor, "#d8d8e8", {}
		if has(text, "nodule", "geode", "chalcedony", "agate", "eye", "knob"):
			return g_nodule, "#b9a07a", {}
		if has(text, "gem", "cabochon", "opal", "moonstone", "tabular", "stone"):
			return g_gem, "#cfe0f0", {}
		return g_cluster, "#9fd6e6", {}
	if fam == "Ore":
		if has(text, "nugget"):
			return g_nugget, "#e3c33c", {}
		if has(text, "salt", "natron", "borax", "alum"):
			return g_salt, "#e8ecef", {}
		if has(text, "clay", "sand", "silt", "ochre", "earth", "pigment", "ash", "soil", "loess"):
			return g_heap, "#b98a5a", {}
		return g_ore, "#9a8b7a", {}
	if fam == "Marine":
		if has(text, "pearl"):
			return g_pearl, "#f0ece6", {}
		if has(text, "coral"):
			return g_coral, "#e0849a", {}
		if has(text, "sponge", "spicule"):
			return g_sponge, "#d9c27a", {}
		if has(text, "kelp", "weed", "wrack", "laver", "dulse", "algae"):
			return g_kelp, "#6f8a3a", {}
		if has(text, "fish", "eel", "roe", "cod", "herring"):
			return g_fish, "#9fb0c0", {}
		if has(text, "shell", "cockle", "whelk", "conch", "scallop", "oyster", "clam", "snail", "mussel", "limpet", "cowrie"):
			return g_shell, "#e2c9a0", {}
		if has(text, "baleen", "bone", "whalebone"):
			return g_bone, "#e6dcc4", {}
		return g_lump, "#d9c8a8", {}
	if fam == "Wood":
		if has(n, "plank", "stave", "board", "cork", "shingle", "splint", "pole"):
			return g_plank, "#b98a5a", {}
		if has(text, "bamboo", "culm", "cane", "reed"):
			return g_bamboo, "#c9c27a", {}
		if has(text, "resin", "sap", "gum", "amber", "pitch", "balsam"):
			return g_resin, "#d99a2b", {}
		if has(text, "bark"):
			return g_bark, "#8a6040", {}
		if has(text, "plank", "stave", "board", "cork", "shingle", "splint"):
			return g_plank, "#b98a5a", {}
		return g_log, "#9b6b42", {}
	if fam == "Fungus":
		return g_mushroom, "#c9a27a", {}
	if fam == "Bone":
		if has(text, "horn", "antler"):
			return g_horn, "#e6d4a8", {}
		if has(text, "tooth", "tusk", "fang", "ivory"):
			return g_tooth, "#efe6d0", {}
		return g_bone, "#e6dcc4", {}
	return g_lump, FAMILY_COLOUR.get(fam, "#9a8b7a"), {}


# =============================================================================================
# Templates
# =============================================================================================

def find_items():
	"""Every item template: path, name, description, script class, family, equipment slot."""
	scripts = {}
	for meta in glob.glob(os.path.join(UNITY_DIR, "Assets/FishMMO/**/*.cs.meta"), recursive=True):
		m = re.search(r"guid: (\w+)", open(meta, encoding="utf-8", errors="ignore").read(200))
		if m:
			scripts[m.group(1)] = os.path.basename(meta)[:-8]
	items = []
	for path in glob.glob(os.path.join(UNITY_DIR, TEMPLATE_GLOB), recursive=True):
		with open(path, encoding="utf-8", errors="ignore") as f:
			text = f.read()
		if "MaxStackSize" not in text:
			continue
		m = re.search(r"m_Script: \{fileID: \d+, guid: (\w+)", text)
		kind = scripts.get(m.group(1), "") if m else ""
		if not kind.endswith("Template"):
			continue
		desc = re.search(r"\n  Description: (.*)", text)
		family = re.search(r"\n  Family: (.*)", text)
		rel = os.path.relpath(path, UNITY_DIR).replace(os.sep, "/")
		slot = rel.split("/Templates/")[1].split("/")[0] if "/Templates/" in rel else ""
		items.append({"path": path, "name": os.path.basename(path)[:-6],
					  "desc": (desc.group(1) if desc else "").strip("'\" "), "kind": kind,
					  "family": (family.group(1).strip() if family else ""), "slot": slot})
	return sorted(items, key=lambda i: i["name"])


def icon_name(item):
	return "Item_" + re.sub(r"[^A-Za-z0-9]+", "", item["name"])


def draw(item):
	fn, fallback, kw = classify(item)
	rng = random.Random(int(hashlib.md5(item["name"].encode()).hexdigest()[:8], 16))
	colour = colour_for(item["name"], item["desc"], fallback)
	g = ColourIcon(colour)
	fn(g, rng, colour, **kw)
	return render(g)


def stable_guid(name):
	return hashlib.md5(("FishMMO.ItemIcon/" + name).encode()).hexdigest()


def assign(items, names):
	guids = {}
	for item, name in zip(items, names):
		png = os.path.join(UNITY_DIR, ICON_FOLDER, name + ".png")
		meta = png + ".meta"
		if not os.path.exists(meta):
			sprite_id = hashlib.md5(("FishMMO.ItemIcon.Sprite/" + name).encode()).hexdigest()
			with open(meta, "w", encoding="utf-8", newline="\n") as f:
				f.write(ab.META_TEMPLATE.format(guid=stable_guid(name), sprite_id=sprite_id))
		guids[name] = ab.read_guid(meta)
	folder_meta = os.path.join(UNITY_DIR, ICON_FOLDER) + ".meta"
	if not os.path.exists(folder_meta):
		with open(folder_meta, "w", encoding="utf-8", newline="\n") as f:
			f.write("fileFormatVersion: 2\nguid: {}\nfolderAsset: yes\nDefaultImporter:\n  externalObjects: {{}}\n"
				"  userData: \n  assetBundleName: \n  assetBundleVariant: \n".format(stable_guid("<folder>")))

	group_path = os.path.join(UNITY_DIR, GROUP_FILE)
	with open(group_path, encoding="utf-8") as f:
		group = f.read()
	block, added = "", 0
	for name in names:
		if "m_GUID: " + guids[name] in group:
			continue
		block += ("  - m_GUID: {}\n    m_Address: {}\n    m_ReadOnly: 0\n    m_SerializedLabels:\n    - {}\n"
			"    FlaggedDuringContentUpdateRestriction: 0\n    m_FolderGuid: \n").format(guids[name], "ItemIcon_" + name[5:], GROUP_LABEL)
		added += 1
	if block:
		anchor = "  m_SerializeEntries:\n"
		if anchor not in group:
			sys.exit("Could not find m_SerializeEntries in " + GROUP_FILE)
		group = group.replace(anchor, anchor + block, 1)
		with open(group_path, "w", encoding="utf-8", newline="\n") as f:
			f.write(group)

	block_re = re.compile(r"(\n  icon:\n    m_AssetGUID: )([0-9a-f]*)(\n)")
	direct_re = re.compile(r"\n  icon: \{fileID: [^\n]*\}\n")
	changed, missing = 0, []
	for item, name in zip(items, names):
		with open(item["path"], encoding="utf-8") as f:
			text = f.read()
		new, n = block_re.subn(lambda m: m.group(1) + guids[name] + m.group(3), text, count=1)
		if n == 0:
			new, n = direct_re.subn("\n  icon:\n    m_AssetGUID: {}\n    m_SubObjectName: \n    m_SubObjectType: \n"
				"    m_SubObjectGUID: \n    m_EditorAssetChanged: 0\n".format(guids[name]), text, count=1)
		if n == 0:
			missing.append(item["name"])
			continue
		if new != text:
			with open(item["path"], "w", encoding="utf-8", newline="\n") as f:
				f.write(new)
			changed += 1
	print("assign: {} addressable entries added, {} templates updated".format(added, changed))
	for m in missing:
		print("  no icon field: " + m)


def contact_sheet(images, labels, path, cell=150, cols=12):
	rows = (len(images) + cols - 1) // cols
	sheet = Image.new("RGB", (cols * cell, rows * cell), (40, 44, 52))
	d = ImageDraw.Draw(sheet)
	for i, (im, label) in enumerate(zip(images, labels)):
		x, y = (i % cols) * cell, (i // cols) * cell
		sheet.paste(im, (x + (cell - N) // 2, y + 4), im)
		d.text((x + 4, y + cell - 14), label[:22], fill=(220, 220, 220))
	sheet.save(path)


def main():
	ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
	ap.add_argument("--sheet", help="write a contact sheet PNG here")
	ap.add_argument("--only", nargs="*", help="render only these items (template names); nothing written into the project")
	ap.add_argument("--assign", action="store_true", help="write metas, addressable entries and template icons")
	args = ap.parse_args()

	items = find_items()
	if args.only:
		wanted = set(args.only)
		items = [i for i in items if i["name"] in wanted]
	names = [icon_name(i) for i in items]
	images = [draw(i) for i in items]
	if args.sheet:
		contact_sheet(images, [i["name"] for i in items], args.sheet)
	if args.only:
		return
	out = os.path.join(UNITY_DIR, ICON_FOLDER)
	os.makedirs(out, exist_ok=True)
	for name, im in zip(names, images):
		im.save(os.path.join(out, name + ".png"), optimize=True)
	print("wrote {} item icons to {}".format(len(images), ICON_FOLDER))
	if args.assign:
		assign(items, names)


if __name__ == "__main__":
	main()
