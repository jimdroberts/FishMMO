#!/usr/bin/env python3
"""
Ability, buff and debuff icons for FishMMO.

Draws every icon as flat vector shapes in the style of the nameplate standing marks
(FishMMO-Unity/Assets/FishMMO/Client/GUI/Nameplates/Icons): a white silhouette, a dark outline around
it, and a few dark interior lines. Shapes are drawn in a 128-unit frame at 8x supersampling, each
layer outlined on its own so an overlapping part keeps its outline (as the crossed swords do), then
box-filtered down to 128 px.

    python3 generate_ability_icons.py            render the PNGs into Assets/Sprites/AbilityIcons
    python3 generate_ability_icons.py --sheet F  also write a contact sheet to F (for review)
    python3 generate_ability_icons.py --assign   also write sprite .meta files (stable GUIDs), register
                                                 the sprites in Client_Static_Permanent and set the
                                                 icon of every template in TEMPLATE_ICONS

Re-running is safe: PNGs are overwritten in place, an existing .meta (and so its GUID) is kept, an
existing addressable entry is left alone, and a template's icon is only rewritten when it differs.
"""

import argparse
import hashlib
import math
import os
import re
import sys
from contextlib import contextmanager

import numpy as np
from PIL import Image, ImageDraw

SCRIPT_DIR = os.path.dirname(os.path.abspath(__file__))
UNITY_DIR = os.path.normpath(os.path.join(SCRIPT_DIR, "..", "..", "FishMMO-Unity"))
ICON_FOLDER = "Assets/Sprites/AbilityIcons"
GROUP_FILE = "Assets/AddressableAssetsData/AssetGroups/Client_Static_Permanent.asset"
GROUP_LABEL = "Client_Static_Permanent"
TEMPLATE_ROOT = "Assets/FishMMO/Templates/Entity"
# Template folders that moved into their modules: a TEMPLATE_ICONS key under the first part resolves under the
# second. Keys keep their old form so the table reads as before.
MODULE_TEMPLATE_ROOTS = [
	("Abilities/Premade/", "Assets/FishMMO/Modules/Commerce/Templates/Premade/"),
	("Abilities/", "Assets/FishMMO/Modules/Abilities/Templates/"),
	("Achievements/", "Assets/FishMMO/Modules/Achievements/Templates/"),
	("Buffs/", "Assets/FishMMO/Modules/Buffs/Templates/"),
	("Items/", "Assets/FishMMO/Modules/Items/Templates/"),
	("Mounts/", "Assets/FishMMO/Modules/Mounts/Templates/"),
	("Travel/", "Assets/FishMMO/Modules/Travel/Templates/"),
]


def template_path(rel):
	"""The template asset a TEMPLATE_ICONS key names, wherever its folder now lives."""
	for old, new in MODULE_TEMPLATE_ROOTS:
		if rel.startswith(old):
			return os.path.join(UNITY_DIR, new + rel[len(old):] + ".asset")
	return os.path.join(UNITY_DIR, TEMPLATE_ROOT, rel + ".asset")

N = 128                # output size, px
SS = 8                 # supersampling factor
W = N * SS
OUTLINE = 4.0          # outline width, output px
CUT = 2.6              # interior line width, output px
INK = np.array([18, 20, 26], dtype=np.float64)
PAPER = np.array([255, 255, 255], dtype=np.float64)


# =============================================================================================
# Geometry
# =============================================================================================

class Affine:
	"""x' = a x + b y + c ; y' = d x + e y + f"""

	def __init__(self, a=1.0, b=0.0, c=0.0, d=0.0, e=1.0, f=0.0):
		self.m = (a, b, c, d, e, f)

	def __matmul__(self, o):
		a, b, c, d, e, f = self.m
		A, B, C, D, E, F = o.m
		return Affine(a * A + b * D, a * B + b * E, a * C + b * F + c,
			d * A + e * D, d * B + e * E, d * C + e * F + f)

	def apply(self, x, y):
		a, b, c, d, e, f = self.m
		return a * x + b * y + c, d * x + e * y + f

	@property
	def scale(self):
		a, b, c, d, e, f = self.m
		return math.sqrt(abs(a * e - b * d))


def T(dx, dy):
	return Affine(1, 0, dx, 0, 1, dy)


def S(s, cx=64.0, cy=64.0):
	return T(cx, cy) @ Affine(s, 0, 0, 0, s, 0) @ T(-cx, -cy)


def R(deg, cx=64.0, cy=64.0):
	r = math.radians(deg)
	co, si = math.cos(r), math.sin(r)
	return T(cx, cy) @ Affine(co, -si, 0, si, co, 0) @ T(-cx, -cy)


def place(cx, cy, s=1.0, deg=0.0):
	"""Moves the canonical glyph (centred on 64,64) to (cx, cy), scaled and turned about its centre."""
	return T(cx - 64, cy - 64) @ S(s) @ R(deg)


def lerp(a, b, t):
	return (a[0] + (b[0] - a[0]) * t, a[1] + (b[1] - a[1]) * t)


def bez(p0, p1, p2, p3, n=32):
	pts = []
	for i in range(n + 1):
		t = i / n
		u = 1 - t
		pts.append((u * u * u * p0[0] + 3 * u * u * t * p1[0] + 3 * u * t * t * p2[0] + t * t * t * p3[0],
			u * u * u * p0[1] + 3 * u * u * t * p1[1] + 3 * u * t * t * p2[1] + t * t * t * p3[1]))
	return pts


def qbez(p0, p1, p2, n=24):
	pts = []
	for i in range(n + 1):
		t = i / n
		u = 1 - t
		pts.append((u * u * p0[0] + 2 * u * t * p1[0] + t * t * p2[0], u * u * p0[1] + 2 * u * t * p1[1] + t * t * p2[1]))
	return pts


def arc(cx, cy, r, a0, a1, n=None, ry=None):
	"""Points on an arc; degrees, 0 = +x, 90 = +y (down)."""
	ry = r if ry is None else ry
	n = n or max(8, int(abs(a1 - a0) / 4))
	return [(cx + r * math.cos(math.radians(a0 + (a1 - a0) * i / n)),
		cy + ry * math.sin(math.radians(a0 + (a1 - a0) * i / n))) for i in range(n + 1)]


def circle_pts(cx, cy, r, ry=None):
	return arc(cx, cy, r, 0, 360, 96, ry)[:-1]


def rrect(x0, y0, x1, y1, r):
	r = min(r, (x1 - x0) / 2, (y1 - y0) / 2)
	if r <= 0:
		return [(x0, y0), (x1, y0), (x1, y1), (x0, y1)]
	return (arc(x1 - r, y0 + r, r, -90, 0, 8) + arc(x1 - r, y1 - r, r, 0, 90, 8)
		+ arc(x0 + r, y1 - r, r, 90, 180, 8) + arc(x0 + r, y0 + r, r, 180, 270, 8))


def star(cx, cy, ro, ri, n, rot=-90.0):
	pts = []
	for i in range(n * 2):
		r = ro if i % 2 == 0 else ri
		a = math.radians(rot + i * 180.0 / n)
		pts.append((cx + r * math.cos(a), cy + r * math.sin(a)))
	return pts


def sparkle(cx, cy, ro, ri, rot=-90.0, n=4):
	"""A star with concave sides: each edge bows in through the inner radius."""
	pts = []
	for i in range(n):
		a0 = math.radians(rot + i * 360.0 / n)
		a1 = math.radians(rot + (i + 1) * 360.0 / n)
		am = (a0 + a1) / 2
		p0 = (cx + ro * math.cos(a0), cy + ro * math.sin(a0))
		p1 = (cx + ro * math.cos(a1), cy + ro * math.sin(a1))
		c = (cx + ri * math.cos(am), cy + ri * math.sin(am))
		pts += qbez(p0, c, p1, 16)[:-1]
	return pts


def plus(cx, cy, length, width):
	h, w = length / 2, width / 2
	return [(cx - w, cy - h), (cx + w, cy - h), (cx + w, cy - w), (cx + h, cy - w), (cx + h, cy + w), (cx + w, cy + w),
		(cx + w, cy + h), (cx - w, cy + h), (cx - w, cy + w), (cx - h, cy + w), (cx - h, cy - w), (cx - w, cy - w)]


def teardrop(cx, cy, r, tx, ty, bend=0.0):
	"""A round body at (cx, cy) drawn out to a point at (tx, ty); bend curves the point sideways."""
	dx, dy = tx - cx, ty - cy
	d = math.hypot(dx, dy)
	th = math.atan2(dy, dx)
	a = math.acos(min(1.0, r / d))
	a1, a2 = th + a, th - a + 2 * math.pi
	A = (cx + r * math.cos(a1), cy + r * math.sin(a1))
	B = (cx + r * math.cos(a2), cy + r * math.sin(a2))
	px, py = -math.sin(th), math.cos(th)
	tip = (tx, ty)
	mA = lerp(tip, A, 0.5)
	mB = lerp(B, tip, 0.5)
	pts = qbez(tip, (mA[0] + px * bend, mA[1] + py * bend), A)[:-1]
	pts += arc(cx, cy, r, math.degrees(a1), math.degrees(a2), 48)[:-1]
	pts += qbez(B, (mB[0] + px * bend, mB[1] + py * bend), tip)[:-1]
	return pts


def tapered(path, w0, w1):
	"""A closed outline around a polyline whose width runs from w0 to w1 (round start)."""
	n = len(path)
	left, right = [], []
	for i, (x, y) in enumerate(path):
		if i == 0:
			dx, dy = path[1][0] - x, path[1][1] - y
		elif i == n - 1:
			dx, dy = x - path[i - 1][0], y - path[i - 1][1]
		else:
			dx, dy = path[i + 1][0] - path[i - 1][0], path[i + 1][1] - path[i - 1][1]
		l = math.hypot(dx, dy) or 1.0
		nx, ny = -dy / l, dx / l
		w = (w0 + (w1 - w0) * i / (n - 1)) / 2
		left.append((x + nx * w, y + ny * w))
		right.append((x - nx * w, y - ny * w))
	return left + right[::-1]


def arrowhead(tip, direction_deg, length, width):
	a = math.radians(direction_deg)
	ux, uy = math.cos(a), math.sin(a)
	bx, by = tip[0] - ux * length, tip[1] - uy * length
	return [tip, (bx - uy * width / 2, by + ux * width / 2), (bx + uy * width / 2, by - ux * width / 2)]


def angle(p, q):
	return math.degrees(math.atan2(q[1] - p[1], q[0] - p[0]))


# =============================================================================================
# Canvas
# =============================================================================================

FILL, ERASE, CUT_MODE = "fill", "erase", "cut"


class Icon:
	def __init__(self):
		self.layers = []
		self.stack = [Affine()]
		self.layer()

	def layer(self):
		fill = Image.new("L", (W, W), 0)
		cut = Image.new("L", (W, W), 0)
		self.layers.append((fill, cut, ImageDraw.Draw(fill), ImageDraw.Draw(cut)))
		return self

	@contextmanager
	def at(self, aff):
		self.stack.append(self.stack[-1] @ aff)
		try:
			yield self
		finally:
			self.stack.pop()

	def _p(self, pts):
		xf = self.stack[-1]
		out = []
		for x, y in pts:
			X, Y = xf.apply(x, y)
			out.append((X * SS, Y * SS))
		return out

	def _draw(self, mode):
		fill, cut, df, dc = self.layers[-1]
		if mode == CUT_MODE:
			return dc, 255
		return df, (0 if mode == ERASE else 255)

	def poly(self, pts, mode=FILL):
		d, v = self._draw(mode)
		d.polygon(self._p(pts), fill=v)

	def circle(self, cx, cy, r, mode=FILL, ry=None):
		self.poly(circle_pts(cx, cy, r, ry), mode)

	def line(self, pts, w, mode=FILL, closed=False):
		"""A stroke with round joints and caps."""
		d, v = self._draw(mode)
		P = self._p(pts)
		if closed:
			P = P + [P[0]]
		hw = w * self.stack[-1].scale * SS / 2
		for (x0, y0), (x1, y1) in zip(P, P[1:]):
			dx, dy = x1 - x0, y1 - y0
			l = math.hypot(dx, dy)
			if l < 1e-6:
				continue
			nx, ny = -dy / l * hw, dx / l * hw
			d.polygon([(x0 + nx, y0 + ny), (x1 + nx, y1 + ny), (x1 - nx, y1 - ny), (x0 - nx, y0 - ny)], fill=v)
		for x, y in P:
			d.ellipse([x - hw, y - hw, x + hw, y + hw], fill=v)

	def cutline(self, pts, w=CUT, closed=False):
		"""An interior line. Its width does not shrink with the glyph, so it stays legible."""
		s = self.stack[-1].scale
		self.line(pts, w / s if s > 0 else w, CUT_MODE, closed)


def dilate(mask, r):
	"""Binary dilation by a disc of radius r (pixels)."""
	h, w = mask.shape
	cs = np.zeros((h, w + 1), dtype=np.int32)
	np.cumsum(mask, axis=1, out=cs[:, 1:])
	idx = np.arange(w)
	rows = {}
	out = np.zeros_like(mask)
	for dy in range(-r, r + 1):
		hw = int(math.floor(math.sqrt(r * r - dy * dy)))
		if hw not in rows:
			lo = np.clip(idx - hw, 0, w)
			hi = np.clip(idx + hw + 1, 0, w)
			rows[hw] = (cs[:, hi] - cs[:, lo]) > 0
		row = rows[hw]
		if dy >= 0:
			out[dy:, :] |= row[:h - dy, :]
		else:
			out[:h + dy, :] |= row[-dy:, :]
	return out


def render(icon):
	rgb = np.zeros((W, W, 3), dtype=np.float64)   # premultiplied
	alpha = np.zeros((W, W), dtype=np.float64)
	r = int(round(OUTLINE * SS))
	for fill, cut, _, _ in icon.layers:
		F = np.asarray(fill) > 127
		if not F.any():
			continue
		C = np.asarray(cut) > 127
		O = dilate(F, r).astype(np.float64)
		white = (F & ~C).astype(np.float64)
		lrgb = INK[None, None, :] * (O - white)[..., None] + PAPER[None, None, :] * white[..., None]
		rgb = lrgb + rgb * (1 - O)[..., None]
		alpha = O + alpha * (1 - O)
	rgb = rgb.reshape(N, SS, N, SS, 3).mean(axis=(1, 3))
	alpha = alpha.reshape(N, SS, N, SS).mean(axis=(1, 3))
	safe = np.where(alpha > 1e-6, alpha, 1.0)
	col = np.clip(rgb / safe[..., None], 0, 255)
	out = np.dstack([col, alpha[..., None] * 255]).round().astype(np.uint8)
	return Image.fromarray(out, "RGBA")


# =============================================================================================
# Shared parts (canonical: centred on 64,64 inside 8..120)
# =============================================================================================

def flame(g, inner=True):
	g.poly(teardrop(64, 84, 28, 60, 10, -10))
	g.poly(teardrop(45, 88, 14, 24, 46, 8))
	g.poly(teardrop(83, 86, 15, 102, 38, -8))
	if inner:
		g.cutline(teardrop(64, 92, 12, 66, 58, 5), closed=True)


def cross(g, cut=True):
	g.poly(plus(64, 64, 96, 32))
	if cut:
		g.cutline(plus(64, 64, 78, 15), closed=True)


def heater_shield(g):
	top = 18
	pts = [(26, top + 4)] + qbez((26, top + 4), (64, top - 8), (102, top + 4))[1:]
	pts += bez((102, top + 4), (104, 70), (88, 98), (64, 116))[1:]
	pts += bez((64, 116), (40, 98), (24, 70), (26, top + 4))[1:-1]
	return pts


def shield(g, boss=True):
	g.poly(heater_shield(g))
	inner = [(x * 0.8 + 64 * 0.2, y * 0.8 + 64 * 0.2 + 1) for x, y in heater_shield(g)]
	g.cutline(inner, closed=True)
	if boss:
		g.cutline(circle_pts(64, 58, 10), closed=True)


def cuirass(g):
	pts = [(28, 26), (46, 16)]
	pts += qbez((46, 16), (64, 34), (82, 16))[1:]
	pts += [(100, 26), (104, 42)]
	pts += qbez((104, 42), (92, 42), (86, 54))[1:]
	pts += [(84, 92), (94, 108)]
	pts += qbez((94, 108), (64, 118), (34, 108))[1:]
	pts += [(44, 92), (42, 54)]
	pts += qbez((42, 54), (36, 42), (24, 42))[1:]
	g.poly(pts)
	g.cutline([(64, 34), (64, 104)])
	g.cutline(qbez((44, 84), (64, 92), (84, 84)))
	g.cutline(qbez((40, 98), (64, 108), (88, 98)))


def boot(g):
	pts = [(40, 14), (76, 14), (76, 60)]
	pts += qbez((76, 60), (88, 62), (102, 72))[1:]
	pts += qbez((102, 72), (116, 80), (114, 94))[1:]
	pts += [(112, 102), (36, 102), (34, 92)]
	pts += qbez((34, 92), (34, 70), (38, 54))[1:]
	g.poly(pts)
	g.cutline([(38, 26), (77, 26)])
	g.cutline([(36, 92), (113, 92)])


def wing(g):
	g.poly(teardrop(44, 34, 9, 8, 14, 4))
	g.poly(teardrop(44, 46, 9, 6, 40, 3))
	g.poly(teardrop(44, 58, 8, 12, 66, 2))


def sword(g, p0, p1, blade=13, guard=34, cut=True):
	"""Pommel at p0, point at p1."""
	a = math.radians(angle(p0, p1))
	ux, uy = math.cos(a), math.sin(a)
	vx, vy = -uy, ux
	L = math.hypot(p1[0] - p0[0], p1[1] - p0[1])
	grip = L * 0.2
	g0 = (p0[0] + ux * grip, p0[1] + uy * grip)
	g.line([p0, g0], 8)
	g.circle(p0[0], p0[1], 6.5)
	hw = guard / 2
	g.line([(g0[0] + vx * hw, g0[1] + vy * hw), (g0[0] - vx * hw, g0[1] - vy * hw)], 8)
	b = blade / 2
	shoulder = (g0[0] + ux * 3, g0[1] + uy * 3)
	neck = (p1[0] - ux * blade * 1.2, p1[1] - uy * blade * 1.2)
	g.poly([(shoulder[0] + vx * b, shoulder[1] + vy * b), (neck[0] + vx * b, neck[1] + vy * b), p1,
		(neck[0] - vx * b, neck[1] - vy * b), (shoulder[0] - vx * b, shoulder[1] - vy * b)])
	if cut:
		g.cutline([(shoulder[0] + ux * 6, shoulder[1] + uy * 6), (neck[0] - ux * 2, neck[1] - uy * 2)])


def arrow(g, p0, p1, w=7, head=24, headw=24, fletch=True):
	d = angle(p0, p1)
	a = math.radians(d)
	ux, uy = math.cos(a), math.sin(a)
	g.line([p0, (p1[0] - ux * head * 0.8, p1[1] - uy * head * 0.8)], w)
	g.poly(arrowhead(p1, d, head, headw))
	if fletch:
		vx, vy = -uy, ux
		for s in (1, -1):
			g.poly([(p0[0] + ux * 4, p0[1] + uy * 4), (p0[0] + ux * 20, p0[1] + uy * 20),
				(p0[0] + ux * 12 + vx * 11 * s, p0[1] + uy * 12 + vy * 11 * s),
				(p0[0] - ux * 3 + vx * 11 * s, p0[1] - uy * 3 + vy * 11 * s)])


def bolt_shape():
	return [(76, 6), (34, 68), (60, 68), (44, 122), (96, 52), (68, 52), (90, 6)]


def hourglass(g):
	g.line([(36, 18), (92, 18)], 12)
	g.line([(36, 110), (92, 110)], 12)
	g.poly([(42, 22), (86, 22), (68, 64), (86, 106), (42, 106), (60, 64)])


def self_ring(g):
	g.line(arc(64, 64, 52, -40, 215), 8)
	end = arc(64, 64, 52, 215, 215, 1)[0]
	g.poly(arrowhead((end[0] + 6 * math.cos(math.radians(305)), end[1] + 6 * math.sin(math.radians(305))), 305, 22, 24))


def area_ring(g):
	for k in range(8):
		g.line(arc(64, 64, 54, k * 45 + 8, k * 45 + 37), 7)


def badge(g, draw, s=0.46):
	g.layer()
	with g.at(place(97, 97, s)):
		draw(g)


def main_with_badge(g, draw):
	with g.at(place(58, 58, 0.86)):
		draw(g)


def droplet(g, cx=64, cy=76, r=34):
	g.poly(teardrop(cx, cy, r, cx, cy - r * 1.9))


def snowflake(g, w=8):
	for k in range(6):
		a = math.radians(k * 60 - 90)
		ux, uy = math.cos(a), math.sin(a)
		g.line([(64, 64), (64 + ux * 52, 64 + uy * 52)], w)
		for t, l in ((0.55, 16), (0.8, 10)):
			bx, by = 64 + ux * 52 * t, 64 + uy * 52 * t
			for s in (1, -1):
				b = a + s * math.radians(55)
				g.line([(bx, by), (bx + math.cos(b) * l, by + math.sin(b) * l)], w)


def campfire_logs(g):
	g.poly(rrect(14, 92, 114, 110, 9))
	with g.at(R(-16, 64, 100)):
		g.poly(rrect(18, 92, 110, 108, 8))
	with g.at(R(16, 64, 100)):
		g.poly(rrect(18, 92, 110, 108, 8))


def orb_with_trail(g, cx, cy, r, tail_to, lines=3):
	d = angle((cx, cy), tail_to)
	a = math.radians(d)
	vx, vy = -math.sin(a), math.cos(a)
	for i, off in enumerate((-0.55, 0.0, 0.55)[:lines] if lines == 3 else (0,)):
		s = (cx + vx * r * off + math.cos(a) * r * 0.6, cy + vy * r * off + math.sin(a) * r * 0.6)
		L = 1.0 if off == 0 else 0.7
		e = (s[0] + (tail_to[0] - cx) * L, s[1] + (tail_to[1] - cy) * L)
		g.poly(tapered([s, e], 9 if off == 0 else 7, 2))


# =============================================================================================
# Glyphs
# =============================================================================================

GLYPHS = {}


def glyph(name):
	def deco(fn):
		GLYPHS[name] = fn
		return fn
	return deco


# ---- fire ---------------------------------------------------------------------------------

@glyph("Flame")
def _flame(g):
	flame(g)


@glyph("Fireball")
def _fireball(g):
	g.poly(teardrop(76, 52, 30, 10, 118, 8))
	g.poly(teardrop(74, 60, 18, 14, 82, -6))
	g.poly(teardrop(84, 64, 18, 48, 120, 6))
	g.cutline(circle_pts(76, 52, 15), closed=True)


@glyph("Firebolt")
def _firebolt(g):
	g.poly(teardrop(88, 40, 26, 30, 98, 0))
	g.poly(teardrop(80, 34, 15, 26, 50, -10))
	g.poly(teardrop(94, 48, 15, 78, 102, 10))
	g.layer()
	arrow(g, (14, 114), (114, 14), w=8, head=28, headw=28)


@glyph("FlameJet")
def _flame_jet(g):
	for cx, cy, s in ((26, 98, 0.34), (50, 78, 0.5), (84, 50, 0.72)):
		g.layer()
		with g.at(place(cx, cy, s, 45)):
			flame(g, inner=s > 0.6)


@glyph("FireRing")
def _fire_ring(g):
	for k in range(6):
		a = math.radians(k * 60 - 90)
		g.layer()
		with g.at(place(64 + math.cos(a) * 40, 66 + math.sin(a) * 40, 0.36)):
			flame(g, inner=False)


def elemental(g, s, arms):
	g.line(arc(64, 112, 44 * s + 6, 0, 360, 72, ry=9), 6)
	g.layer()
	with g.at(place(64, 60 + (1 - s) * 30, s)):
		if arms:
			g.poly(teardrop(30, 82, 10, 12, 50, 6))
			g.poly(teardrop(98, 82, 10, 116, 50, -6))
		flame(g, inner=False)
		with g.at(R(14, 52, 82)):
			g.circle(52, 82, 7, CUT_MODE, ry=4.5)
		with g.at(R(-14, 76, 82)):
			g.circle(76, 82, 7, CUT_MODE, ry=4.5)


@glyph("FireElemental")
def _fire_elemental(g):
	elemental(g, 0.9, True)


@glyph("LesserFireElemental")
def _lesser_fire_elemental(g):
	elemental(g, 0.72, False)


@glyph("Campfire")
def _campfire(g):
	campfire_logs(g)
	g.layer()
	with g.at(place(64, 52, 0.66)):
		flame(g)


# ---- physical ------------------------------------------------------------------------------

@glyph("Fist")
def _fist(g):
	for x0 in (24, 43, 62, 81):
		g.poly(rrect(x0, 22, x0 + 21, 64, 9))
	g.poly(rrect(24, 44, 102, 100, 14))
	g.poly(rrect(40, 92, 88, 118, 4))
	for x in (44, 63, 82):
		g.cutline([(x, 28), (x, 52)])
	g.layer()
	g.poly(rrect(28, 56, 82, 78, 11))


@glyph("Slam")
def _slam(g):
	for a in (200, 235, 270):
		r = math.radians(a)
		g.line([(40 + math.cos(r) * 26, 104 + math.sin(r) * 26), (40 + math.cos(r) * 38, 104 + math.sin(r) * 38)], 6)
	g.line([(10, 116), (118, 116)], 6)
	g.layer()
	g.line([(104, 12), (66, 74)], 10)
	g.layer()
	with g.at(R(31.5, 60, 84)):
		g.poly(rrect(30, 70, 90, 98, 5))
		g.cutline([(40, 70), (40, 98)])
		g.cutline([(80, 70), (80, 98)])


@glyph("WarHorn")
def _war_horn(g):
	path = bez((12, 34), (14, 100), (70, 112), (84, 62), 40)
	g.poly(tapered(path, 7, 30))
	bell = angle(path[-2], path[-1])
	with g.at(R(bell + 90, 84, 60)):
		g.circle(84, 60, 21, ry=10)
		g.cutline(circle_pts(84, 60, 14, ry=4.5), closed=True)
	for t in (0.45, 0.68):
		i = int(t * 40)
		p, q = path[i - 1], path[i + 1]
		a = math.radians(angle(p, q) + 90)
		w = (8 + 28 * t) / 2
		c = path[i]
		g.cutline([(c[0] + math.cos(a) * w, c[1] + math.sin(a) * w), (c[0] - math.cos(a) * w, c[1] - math.sin(a) * w)])
	g.layer()
	for r in (34, 46):
		g.line(arc(84, 60, r, -100, -30), 6)


@glyph("Sword")
def _sword(g):
	sword(g, (22, 106), (110, 18))


@glyph("ClawStrike")
def _claw(g):
	for off in (-22, 0, 22):
		o = off * 0.7071
		path = qbez((26 + o, 100 + o), (54 + o + 6, 62 + o + 6), (100 + o, 26 + o))
		g.poly(tapered(path, 2, 14))


@glyph("Lance")
def _lance(g):
	g.line([(14, 114), (76, 52)], 11)
	with g.at(R(-45, 72, 56)):
		g.poly([(72, 56)] + qbez((72, 56), (94, 38), (128, 56))[1:] + qbez((128, 56), (94, 74), (72, 56))[1:-1])
	g.cutline([(82, 46), (104, 24)])


@glyph("BleedingDagger")
def _bleeding_dagger(g):
	sword(g, (64, 10), (64, 86), blade=16, guard=40)
	g.layer()
	droplet(g, 64, 108, 8)


@glyph("Charge")
def _charge(g):
	for y, x0 in ((40, 8), (64, 4), (88, 8)):
		g.line([(x0, y), (x0 + 22, y)], 7)
	g.layer()
	g.poly([(38, 50), (78, 50), (78, 28), (118, 64), (78, 100), (78, 78), (38, 78)])
	g.cutline([(48, 64), (88, 64)])


@glyph("KnockbackBurst")
def _knockback_burst(g):
	g.poly(star(64, 64, 22, 11, 8, -90))
	for d in (-135, -45, 45, 135):
		a = math.radians(d)
		p0 = (64 + math.cos(a) * 28, 64 + math.sin(a) * 28)
		p1 = (64 + math.cos(a) * 60, 64 + math.sin(a) * 60)
		g.line([p0, lerp(p0, p1, 0.6)], 8)
		g.poly(arrowhead(p1, d, 20, 22))


# ---- movement -----------------------------------------------------------------------------

@glyph("WingedBoot")
def _winged_boot(g):
	wing(g)
	g.layer()
	boot(g)


@glyph("Teleport")
def _teleport(g):
	g.poly(sparkle(22, 106, 16, 4))
	for (x, y), r in (((40, 88), 5), ((54, 74), 6.5), ((68, 60), 8)):
		g.circle(x, y, r)
	g.layer()
	g.line([(78, 50), (96, 32)], 9)
	g.poly(arrowhead((116, 12), -45, 30, 32))


@glyph("Shadowstep")
def _shadowstep(g):
	g.circle(52, 64, 18)
	g.circle(52, 64, 7, CUT_MODE)
	g.layer()
	path = bez((14, 112), (70, 126), (116, 100), (100, 34), 40)
	g.poly(tapered(path, 4, 10))
	g.poly(arrowhead((84, 22), angle((104, 48), (84, 22)), 24, 26))


@glyph("BlinkBolt")
def _blink_bolt(g):
	g.poly(tapered([(70, 60), (14, 116)], 12, 3))
	g.poly(tapered([(66, 46), (16, 82)], 8, 2))
	g.poly(tapered([(84, 64), (48, 114)], 8, 2))
	g.layer()
	g.poly(sparkle(82, 46, 36, 9))


# ---- control -------------------------------------------------------------------------------

@glyph("Roots")
def _roots(g):
	g.poly(tapered(bez((30, 108), (20, 76), (8, 46), (34, 24)), 18, 4))
	g.poly(tapered(bez((64, 108), (70, 78), (52, 50), (66, 14)), 20, 4))
	g.poly(tapered(bez((98, 108), (108, 80), (122, 52), (92, 30)), 18, 4))
	g.poly(tapered(bez((34, 84), (40, 74), (46, 70), (50, 58)), 7, 2))
	g.poly(tapered(bez((94, 82), (88, 72), (84, 66), (80, 54)), 7, 2))
	g.layer()
	g.poly(rrect(10, 102, 118, 118, 6))


@glyph("Stun")
def _stun(g):
	g.line(arc(64, 74, 50, 0, 360, 72, ry=18), 6)
	g.layer()
	for (x, y), s in (((24, 70), 13), ((64, 96), 16), ((104, 62), 13)):
		g.poly(star(x, y, s, s * 0.45, 5))
	g.layer()
	g.poly(star(64, 36, 22, 10, 5))


@glyph("Snail")
def _snail(g):
	g.poly(tapered(bez((12, 108), (40, 112), (90, 112), (106, 92), 30), 10, 18))
	g.line([(100, 88), (96, 52)], 5)
	g.line([(106, 90), (116, 58)], 5)
	g.circle(96, 50, 6)
	g.circle(117, 56, 6)
	g.layer()
	g.circle(58, 64, 36)
	spiral = []
	for i in range(80):
		t = i / 79
		a = math.radians(-90 + t * 540)
		r = 28 * (1 - t) + 4
		spiral.append((60 + math.cos(a) * r, 66 + math.sin(a) * r))
	g.cutline(spiral)


@glyph("Interrupt")
def _interrupt(g):
	g.poly(sparkle(64, 64, 40, 10))
	g.layer()
	g.line(arc(64, 64, 50, 0, 360, 90), 12)
	g.line([(64 - 35, 64 - 35), (64 + 35, 64 + 35)], 12)


@glyph("Taunt")
def _taunt(g):
	g.poly(heater_shield(g))
	for r in (34, 21):
		g.cutline(circle_pts(64, 64, r), closed=True)
	g.circle(64, 64, 8, CUT_MODE)


@glyph("ThreatPulse")
def _threat(g):
	for r in (24, 42):
		g.line(arc(64, 64, r + 12, -50, 50), 7)
		g.line(arc(64, 64, r + 12, 130, 230), 7)
	g.layer()
	g.poly(rrect(56, 22, 72, 80, 8))
	g.circle(64, 100, 9)


# ---- defence -------------------------------------------------------------------------------

@glyph("Shield")
def _shield(g):
	shield(g)


@glyph("Deflect")
def _deflect(g):
	with g.at(place(48, 66, 0.82)):
		shield(g)
	g.layer()
	arrow(g, (120, 108), (88, 84), w=6, head=20, headw=20, fletch=False)
	g.layer()
	arrow(g, (84, 56), (114, 16), w=6, head=20, headw=20, fletch=False)


@glyph("AbsorbBubble")
def _absorb(g):
	g.line(arc(64, 64, 50, 0, 360, 90), 8)
	g.line(arc(64, 64, 38, 200, 250), 5)
	g.layer()
	with g.at(place(64, 66, 0.52)):
		shield(g, boss=False)


@glyph("Cuirass")
def _cuirass(g):
	cuirass(g)


def _plus_badge(g):
	g.poly(plus(64, 64, 100, 36))


def _up_badge(g):
	g.poly([(64, 8), (114, 62), (84, 62), (84, 118), (44, 118), (44, 62), (14, 62)])


@glyph("CuirassPlus")
def _cuirass_plus(g):
	main_with_badge(g, cuirass)
	badge(g, _plus_badge)


@glyph("CuirassRising")
def _cuirass_rising(g):
	main_with_badge(g, cuirass)
	badge(g, _up_badge)


@glyph("CuirassArea")
def _cuirass_area(g):
	area_ring(g)
	g.layer()
	with g.at(S(0.6)):
		cuirass(g)


@glyph("WingedBootArea")
def _winged_boot_area(g):
	area_ring(g)
	g.layer()
	with g.at(S(0.6)):
		wing(g)
		g.layer()
		boot(g)


# ---- healing -------------------------------------------------------------------------------

@glyph("Cross")
def _cross(g):
	cross(g)


@glyph("HealMote")
def _heal_mote(g):
	orb_with_trail(g, 76, 52, 30, (16, 112))
	g.layer()
	g.circle(76, 52, 30)
	g.poly(plus(76, 52, 38, 13), ERASE)


@glyph("HealSelf")
def _heal_self(g):
	self_ring(g)
	g.layer()
	with g.at(S(0.56)):
		cross(g)


@glyph("HealArea")
def _heal_area(g):
	area_ring(g)
	g.layer()
	with g.at(S(0.56)):
		cross(g)


@glyph("HeartHeal")
def _heart(g):
	pts = []
	for i in range(120):
		t = i / 120 * 2 * math.pi
		x = 16 * math.sin(t) ** 3
		y = 13 * math.cos(t) - 5 * math.cos(2 * t) - 2 * math.cos(3 * t) - math.cos(4 * t)
		pts.append((64 + x * 3.3, 60 - y * 3.3))
	g.poly(pts)
	g.poly(plus(64, 58, 40, 13), ERASE)


@glyph("HealTrio")
def _heal_trio(g):
	for x, y in ((64, 32), (34, 88), (94, 88)):
		g.layer()
		with g.at(place(x, y, 0.44)):
			cross(g, cut=False)


@glyph("HealOverTime")
def _hot(g):
	main_with_badge(g, cross)
	badge(g, hourglass)


@glyph("Potion")
def _potion(g):
	g.circle(64, 80, 34)
	g.poly(rrect(52, 24, 76, 52, 3))
	g.poly(rrect(44, 14, 84, 28, 5))
	g.poly(plus(64, 82, 34, 11), ERASE)
	g.cutline(arc(64, 80, 24, 200, 250))


# ---- dispel --------------------------------------------------------------------------------

@glyph("Shatter")
def _shatter(g):
	crack = [(-10, 140), (40, 92), (58, 76), (52, 64), (72, 52), (66, 40), (140, -10)]
	g.poly(sparkle(64, 64, 54, 13))
	g.poly(crack + [(140, 140)], ERASE)
	g.layer()
	with g.at(T(8, 8)):
		g.poly(sparkle(64, 64, 54, 13))
		g.poly(crack + [(-10, -10)], ERASE)


@glyph("ShatterSelf")
def _shatter_self(g):
	self_ring(g)
	g.layer()
	with g.at(S(0.58)):
		g.poly(sparkle(64, 64, 54, 13))
		g.circle(64, 64, 8, CUT_MODE)


@glyph("Strip")
def _strip(g):
	g.poly(sparkle(64, 64, 54, 13))
	g.layer()
	g.line([(20, 108), (108, 20)], 12)


@glyph("Cleanse")
def _cleanse(g):
	g.poly(sparkle(64, 46, 36, 9))
	g.layer()
	for y in (94, 112):
		pts = [(20 + i, y + math.sin(i / 88 * 2 * math.pi * 1.5) * 6) for i in range(0, 89, 2)]
		g.line(pts, 7)


# ---- targeting and projectiles -----------------------------------------------------------

@glyph("Reticle")
def _reticle(g):
	g.line(arc(64, 64, 40, 0, 360, 90), 8)
	for a in (0, 90, 180, 270):
		r = math.radians(a)
		g.line([(64 + math.cos(r) * 26, 64 + math.sin(r) * 26), (64 + math.cos(r) * 58, 64 + math.sin(r) * 58)], 8)
	g.circle(64, 64, 7)


@glyph("Nova")
def _nova(g):
	g.circle(64, 64, 18)
	for k in range(10):
		a = math.radians(k * 36 - 90)
		g.poly(arrowhead((64 + math.cos(a) * 60, 64 + math.sin(a) * 60), k * 36 - 90, 28, 14))


@glyph("Cone")
def _cone(g):
	o = (14, 114)
	g.poly([o] + arc(o[0], o[1], 102, -82, -8))
	for r in (40, 70):
		g.cutline(arc(o[0], o[1], r, -78, -12))


@glyph("ChainLightning")
def _chain(g):
	nodes = [(18, 30), (62, 96), (110, 34)]
	g.line([nodes[0], (44, 52), (32, 64), nodes[1]], 7)
	g.line([nodes[1], (82, 58), (94, 72), nodes[2]], 7)
	g.layer()
	for x, y in nodes:
		g.circle(x, y, 11)


@glyph("Beam")
def _beam(g):
	g.line([(34, 94), (112, 16)], 18)
	g.cutline([(46, 82), (108, 20)])
	g.layer()
	for off in (-20, 20):
		o = off * 0.7071
		g.line([(62 + o, 66 + o), (100 + o, 28 + o)], 5)
	g.layer()
	g.circle(30, 98, 22)
	g.cutline(circle_pts(30, 98, 11), closed=True)


@glyph("Bolt")
def _bolt(g):
	arrow(g, (22, 106), (112, 16))
	g.layer()
	for o in (-14, 14):
		g.line([(56 + o, 72 + o), (34 + o, 94 + o)], 6)


@glyph("Pierce")
def _pierce(g):
	g.line(arc(64, 64, 30, 0, 360, 80), 10)
	g.layer()
	arrow(g, (14, 114), (114, 14))


@glyph("Fork")
def _fork(g):
	g.line([(12, 116), (56, 72)], 8)
	for end in ((114, 14), (118, 70), (58, 10)):
		g.line([(56, 72), lerp((56, 72), end, 0.7)], 7)
		g.poly(arrowhead(end, angle((56, 72), end), 22, 22))
	g.circle(56, 72, 8)


@glyph("Spread")
def _spread(g):
	for end in ((60, 20), (92, 36), (108, 68)):
		g.layer()
		d = angle((16, 112), end)
		a = math.radians(d)
		tail = (end[0] - math.cos(a) * 52, end[1] - math.sin(a) * 52)
		g.poly(tapered([tail, end], 2, 14))
		g.circle(end[0], end[1], 12)


@glyph("RandomBolts")
def _random_bolts(g):
	for x, y, s, d in ((36, 42, 0.42, -10), (90, 34, 0.38, 12), (64, 92, 0.46, 4)):
		g.layer()
		with g.at(place(x, y, s, d)):
			g.poly(bolt_shape())


@glyph("ChargedShot")
def _charged_shot(g):
	for r, n in ((48, 6), (34, 4)):
		for k in range(n):
			step = 360 / n
			g.line(arc(64, 64, r, k * step + step * 0.18, k * step + step * 0.82), 6)
	g.layer()
	g.circle(64, 64, 18)
	g.poly(sparkle(64, 64, 12, 3), CUT_MODE)


@glyph("KnockbackOrb")
def _knock_orb(g):
	for y, x0 in ((48, 6), (80, 6)):
		g.line([(x0, y), (x0 + 16, y)], 6)
	g.layer()
	g.circle(44, 64, 22)
	g.layer()
	for x in (78, 100):
		g.line([(x, 36), (x + 18, 64), (x, 92)], 10)


@glyph("PulseTrap")
def _pulse_trap(g):
	g.line(arc(64, 100, 50, 0, 360, 80, ry=16), 7)
	g.poly([(64, 90), (80, 100), (64, 110), (48, 100)])
	g.layer()
	for r in (18, 34):
		g.line(arc(64, 72, r, -150, -30), 6)
	g.poly(sparkle(64, 40, 18, 4))


@glyph("Lightning")
def _lightning(g):
	g.poly(bolt_shape())


# ---- control, over time, projectile behaviour --------------------------------

@glyph("FrostBolt")
def _frost_bolt(g):
	# A shard of ice in flight: a snowflake head on a short tail.
	orb_with_trail(g, 78, 50, 26, (14, 114))
	g.layer()
	with g.at(place(78, 50, 0.62)):
		snowflake(g, w=11)


@glyph("Mesmerize")
def _mesmerize(g):
	# An eye with a spiral for a pupil: a will bent.
	g.poly(qbez((6, 64), (64, 6), (122, 64)) + qbez((122, 64), (64, 122), (6, 64)))
	g.circle(64, 64, 34, ERASE)
	g.layer()
	spiral = []
	for i in range(90):
		t = i / 89
		a = math.radians(-90 + t * 720)
		r = 30 * (1 - t) + 2
		spiral.append((64 + math.cos(a) * r, 64 + math.sin(a) * r))
	g.line(spiral, 6)


@glyph("Ignite")
def _ignite(g):
	# A flame over a smouldering ember: set alight, and burning on.
	with g.at(place(64, 52, 0.8)):
		flame(g)
	g.layer()
	g.poly(rrect(26, 100, 102, 116, 8))
	for x in (44, 64, 84):
		g.circle(x, 108, 3, ERASE)


@glyph("HealOverTimeSelf")
def _hot_self(g):
	self_ring(g)
	g.layer()
	with g.at(place(64, 58, 0.5)):
		cross(g)
	badge(g, hourglass, s=0.38)


@glyph("Dagger")
def _dagger(g):
	sword(g, (24, 104), (108, 20), blade=16, guard=38)


@glyph("Invisible")
def _invisible(g):
	# A figure drawn only in broken outline: there, but not to be seen.
	for k in range(8):
		g.line(arc(64, 30, 18, k * 45 + 6, k * 45 + 30), 6)
	body = qbez((24, 118), (24, 56), (64, 56)) + qbez((64, 56), (104, 56), (104, 118))
	for k in range(0, len(body) - 3, 4):
		g.line(body[k:k + 3], 6)


# ---- mounts (issue #109) -----------------------------------------------------

@glyph("Horseshoe")
def _horseshoe(g):
	# The Mount ability: a horseshoe, open end down, nail holes along it.
	g.line(arc(64, 58, 36, 140, 400), 20)
	g.poly(rrect(16, 82, 34, 96, 3))
	g.poly(rrect(94, 82, 112, 96, 3))
	for a in (165, 205, 245, 295, 335, 375):
		d = math.radians(a)
		g.circle(64 + math.cos(d) * 36, 58 + math.sin(d) * 36, 3.4, ERASE)


@glyph("HorseHead")
def _horse_head(g):
	# A horse's head and neck in profile, facing left.
	g.poly([(104, 122), (100, 84), (90, 50), (82, 30), (86, 12), (76, 24), (70, 22), (60, 32), (40, 58), (22, 76),
			(16, 88), (22, 96), (36, 98), (52, 90), (64, 94), (70, 104), (74, 122)])
	g.circle(52, 46, 4, ERASE)
	g.cutline(qbez((84, 34), (96, 70), (100, 104)))
	g.cutline([(22, 84), (28, 86)])


@glyph("CowHead")
def _cow_head(g):
	# A cow's head from the front: broad brow, horns curving up, ears out, a pale muzzle.
	g.line(qbez((40, 40), (18, 36), (16, 14)), 9)
	g.line(qbez((88, 40), (110, 36), (112, 14)), 9)
	g.layer()
	g.poly(teardrop(20, 52, 9, 4, 46))
	g.poly(teardrop(108, 52, 9, 124, 46))
	g.layer()
	g.poly(rrect(36, 32, 92, 100, 20))
	g.layer()
	g.poly(rrect(40, 88, 88, 120, 14))
	g.circle(54, 104, 4, ERASE)
	g.circle(74, 104, 4, ERASE)
	g.circle(50, 58, 4, ERASE)
	g.circle(78, 58, 4, ERASE)


@glyph("LlamaHead")
def _llama_head(g):
	# A llama: a long upright neck, a small head facing left, tall curved ears.
	g.poly([(70, 124), (72, 60), (74, 40), (70, 26), (58, 24), (34, 34), (26, 44), (30, 52), (48, 52), (56, 58), (52, 124)])
	g.poly(teardrop(66, 14, 5, 62, 30))
	g.poly(teardrop(76, 12, 5, 72, 30))
	g.circle(50, 36, 3.5, ERASE)
	g.cutline([(28, 46), (34, 46)])


@glyph("FrogMount")
def _frog(g):
	# A giant frog from the front: a wide body, two big eyes on top, the mouth's line.
	g.poly(arc(64, 84, 52, 180, 360, ry=40) + [(116, 84), (100, 112), (28, 112), (12, 84)])
	g.layer()
	g.circle(38, 44, 16)
	g.circle(90, 44, 16)
	g.circle(38, 44, 6, ERASE)
	g.circle(90, 44, 6, ERASE)
	g.cutline(qbez((26, 82), (64, 100), (102, 82)))


@glyph("DragonHead")
def _dragon_head(g):
	# A dragon's head in profile, facing left: long snout, swept horns, a wing behind.
	wing(g)
	g.layer()
	g.poly([(110, 122), (104, 90), (90, 62), (80, 50), (60, 46), (26, 56), (12, 66), (16, 74), (40, 74), (30, 82),
			(46, 86), (66, 80), (78, 92), (84, 122)])
	g.line(qbez((80, 50), (96, 30), (116, 26)), 7)
	g.line(qbez((72, 48), (80, 30), (96, 20)), 6)
	g.circle(58, 58, 4, ERASE)
	g.cutline([(16, 70), (36, 70)])


@glyph("SeeInvisible")
def _see_invisible(g):
	# An open eye with rays: what is hidden, seen.
	g.poly(qbez((14, 74), (64, 30), (114, 74)) + qbez((114, 74), (64, 118), (14, 74)))
	g.circle(64, 74, 20, ERASE)
	g.circle(64, 74, 11)
	g.layer()
	for a in (-150, -120, -90, -60, -30):
		d = math.radians(a)
		g.line([(64 + math.cos(d) * 44, 70 + math.sin(d) * 44), (64 + math.cos(d) * 60, 70 + math.sin(d) * 60)], 7)


@glyph("DrainLife")
def _drain_life(g):
	# A drop drawn off along a curve back toward the caster.
	droplet(g, 88, 44, 24)
	g.layer()
	pts = qbez((70, 74), (40, 96), (18, 76))
	g.line(pts, 8)
	g.poly(arrowhead((18, 76), angle(pts[-3], (18, 76)), 22, 24))


@glyph("Ricochet")
def _ricochet(g):
	# A shot glancing off a wall: in, off the wall, and away.
	g.poly(rrect(98, 8, 116, 120, 4))
	g.cutline([(107, 20), (107, 108)])
	g.layer()
	g.line([(12, 108), (90, 64)], 8)
	g.poly(arrowhead((22, 16), angle((90, 64), (22, 16)), 24, 24))
	g.line([(90, 64), lerp((90, 64), (22, 16), 0.72)], 8)
	g.circle(90, 64, 9)


# ---- starting abilities ---------------------------------------------------------------------

@glyph("Cleave")
def _cleave(g):
	# A sword at the end of the wide arc it has cut.
	path = arc(38, 92, 74, -100, 8)
	g.poly(tapered(path, 2, 20))
	g.layer()
	sword(g, (22, 34), (102, 112), blade=14, guard=34)


@glyph("Lunge")
def _lunge(g):
	# The point first, and the air behind it.
	for y, x0, x1 in ((22, 6, 40), (106, 6, 40), (64, 4, 14)):
		g.line([(x0, y), (x1, y)], 7)
	g.layer()
	sword(g, (30, 64), (124, 64), blade=18, guard=46)


@glyph("PommelStrike")
def _pommel_strike(g):
	# The sword turned round: its pommel lands.
	g.poly(star(36, 92, 34, 15, 8, rot=-90.0 + 22.5))
	g.layer()
	g.line([(40, 88), (66, 62)], 11)
	g.circle(39, 89, 11)
	g.line([(50, 46), (82, 78)], 10)
	g.poly([(63, 57), (71, 65), (118, 18), (118, 10), (110, 10)])
	g.cutline([(74, 54), (106, 22)])


@glyph("Rend")
def _rend(g):
	# Three torn cuts, and what runs from them.
	for off in (-26, 0, 26):
		o = off * 0.7071
		path = qbez((26 + o, 88 + o), (48 + o, 56 + o), (84 + o, 32 + o))
		g.poly(tapered(path, 2, 13))
	g.layer()
	droplet(g, 38, 106, 11)
	droplet(g, 78, 104, 8)


@glyph("Bleeding")
def _bleeding(g):
	droplet(g, 50, 74, 28)
	g.cutline(arc(50, 74, 16, 110, 170))
	g.layer()
	droplet(g, 98, 50, 13)
	droplet(g, 98, 102, 10)


@glyph("Dazed")
def _dazed(g):
	# A head, and a star going round it.
	g.circle(64, 78, 32)
	for x in (52, 76):
		g.cutline([(x - 5, 72), (x + 5, 82)])
		g.cutline([(x + 5, 72), (x - 5, 82)])
	g.layer()
	g.line(circle_pts(64, 38, 48, 16), 6, closed=True)
	g.layer()
	g.poly(star(100, 28, 18, 8, 5))
	g.poly(star(34, 26, 13, 6, 5))


@glyph("EmberDart")
def _ember_dart(g):
	# A dart whose flight is fire.
	with g.at(place(36, 92, 0.62, -135)):
		flame(g, inner=False)
	g.layer()
	g.line([(36, 92), (92, 36)], 9)
	g.poly([(118, 10), (104, 52), (76, 24)])
	g.cutline([(110, 18), (90, 38)])


@glyph("EmberOrb")
def _ember_orb(g):
	g.circle(64, 72, 40)
	with g.at(place(64, 74, 0.5)):
		g.cutline(teardrop(64, 84, 28, 60, 10, -10), closed=True)
	g.layer()
	for x, y, r in ((22, 28, 7), (64, 14, 8), (106, 28, 7)):
		g.circle(x, y, r)


@glyph("FrostShard")
def _frost_shard(g):
	# A long splinter of ice, with two smaller beside it.
	def shard(p0, p1, w):
		a = math.radians(angle(p0, p1))
		ux, uy = math.cos(a), math.sin(a)
		vx, vy = -uy * w, ux * w
		mid = lerp(p0, p1, 0.62)
		low = lerp(p0, p1, 0.12)
		g.poly([p0, (low[0] + vx * 0.7, low[1] + vy * 0.7), (mid[0] + vx, mid[1] + vy), p1, (mid[0] - vx, mid[1] - vy), (low[0] - vx * 0.7, low[1] - vy * 0.7)])
		g.cutline([lerp(p0, p1, 0.06), (mid[0] - vx * 0.2, mid[1] - vy * 0.2), p1])
	shard((8, 76), (58, 26), 9)
	shard((52, 120), (102, 70), 9)
	g.layer()
	shard((20, 108), (118, 10), 16)


@glyph("StoneSpike")
def _stone_spike(g):
	# Rock driven up out of the ground.
	g.poly([(14, 112), (24, 52), (46, 112)])
	g.poly([(84, 112), (106, 46), (116, 112)])
	g.layer()
	g.poly([(34, 114), (58, 34), (66, 10), (78, 48), (96, 114)])
	g.cutline([(66, 12), (60, 60), (70, 84), (62, 112)])
	g.layer()
	g.poly(rrect(6, 106, 122, 118, 5))


@glyph("GalePalm")
def _gale_palm(g):
	# Three gusts, curling at the end.
	def gust(y, x0, x1, r, up):
		s = -1 if up else 1
		a0, a1 = (90, -150) if up else (-90, 150)
		g.line([(x0, y), (x1, y)] + arc(x1, y + s * r, r, a0, a1), 9)
	gust(54, 10, 74, 19, True)
	gust(72, 24, 98, 13, True)
	gust(90, 10, 66, 14, False)


@glyph("GraveSiphon")
def _grave_siphon(g):
	# A skull, drinking.
	g.circle(64, 50, 40)
	g.poly(rrect(42, 70, 86, 102, 8))
	g.circle(48, 54, 11, ERASE)
	g.circle(80, 54, 11, ERASE)
	g.poly([(64, 66), (57, 80), (71, 80)], ERASE)
	for x in (54, 64, 74):
		g.cutline([(x, 88), (x, 101)])
	g.layer()
	droplet(g, 18, 104, 10)
	droplet(g, 110, 104, 10)


@glyph("ForwardMotion")
def _forward_motion(g):
	# What makes a thing fly on.
	g.circle(38, 64, 20)
	g.layer()
	arrow(g, (62, 64), (122, 64), w=13, head=32, headw=44, fletch=False)
	for y in (30, 98):
		g.line([(34, y), (86, y)], 7)


@glyph("ClumsyBlow")
def _clumsy_blow(g):
	# A club, swung wide.
	g.poly(tapered(arc(30, 100, 78, -92, -28), 2, 10))
	g.layer()
	g.poly(tapered([(20, 110), (96, 34)], 9, 34))
	g.circle(96, 34, 17)
	g.cutline([(74, 44), (84, 54)])
	g.cutline([(88, 30), (98, 40)])


# ---- weather -------------------------------------------------------------------------------

@glyph("Snowflake")
def _snowflake(g):
	snowflake(g)


@glyph("FrozenDrop")
def _frozen_drop(g):
	droplet(g, 64, 78, 38)
	with g.at(place(64, 84, 0.42)):
		for k in range(6):
			a = math.radians(k * 60 - 90)
			g.cutline([(64, 64), (64 + math.cos(a) * 50, 64 + math.sin(a) * 50)], 3)


@glyph("Droplets")
def _droplets(g):
	droplet(g, 72, 82, 30)
	g.cutline(arc(72, 82, 18, 110, 170))
	g.layer()
	droplet(g, 30, 52, 14)
	g.layer()
	droplet(g, 104, 30, 11)


# ---- travel (issue #241) ---------------------------------------------------------------------

def pennant(g):
	"""A swallowtail pennant on a pole planted in a cairn stone: a marked spot."""
	g.line([(40, 104), (40, 12)], 8)
	g.poly([(44, 14), (110, 24), (88, 40), (110, 56), (44, 56)])
	g.cutline(circle_pts(66, 35, 8), closed=True)
	g.layer()
	g.poly(rrect(20, 100, 60, 118, 6))


def arch_pts(x0, x1, y0, y1):
	"""A round-topped doorway from x0..x1, crown at y0, sill at y1."""
	r = (x1 - x0) / 2
	cx = x0 + r
	return [(x0, y1)] + arc(cx, y0 + r, r, 180, 360, 40) + [(x1, y1)]


@glyph("PortalHome")
def _portal_home(g):
	g.poly(arch_pts(18, 110, 10, 118))
	g.cutline(arch_pts(28, 100, 20, 118)[1:-1])
	g.layer()
	g.poly([(40, 112), (40, 82), (64, 60), (88, 82), (88, 112)])
	g.cutline([(64, 112), (64, 96)])
	g.cutline([(56, 96), (72, 96)])


@glyph("Mark")
def _mark(g):
	pennant(g)


@glyph("Recall")
def _recall(g):
	with g.at(place(80, 60, 0.7)):
		pennant(g)
	g.layer()
	path = arc(64, 66, 50, 248, 128, 40)
	g.poly(tapered(path, 3, 11))
	d = angle(path[-2], path[-1])
	end = path[-1]
	g.poly(arrowhead((end[0] + math.cos(math.radians(d)) * 18, end[1] + math.sin(math.radians(d)) * 18), d, 26, 28))


@glyph("RecallHome")
def _recall_home(g):
	"""Recall's return arrow about a house in place of the pennant."""
	g.poly([(44, 100), (44, 70), (34, 70), (70, 36), (106, 70), (96, 70), (96, 100)])
	g.cutline([(62, 99), (62, 80), (78, 80), (78, 99)])
	g.layer()
	path = arc(64, 66, 50, 248, 128, 40)
	g.poly(tapered(path, 3, 11))
	d = angle(path[-2], path[-1])
	end = path[-1]
	g.poly(arrowhead((end[0] + math.cos(math.radians(d)) * 18, end[1] + math.sin(math.radians(d)) * 18), d, 26, 28))


@glyph("Gate")
def _gate(g):
	pts = []
	for i in range(60):
		t = i / 59
		a = math.radians(-90 + t * 600)
		r = 4 + t * 26
		pts.append((64 + math.cos(a) * r, 76 + math.sin(a) * r))
	g.line(pts, 6)
	g.layer()
	g.poly(rrect(14, 30, 34, 118, 3))
	g.poly(rrect(94, 30, 114, 118, 3))
	g.layer()
	g.poly(rrect(6, 12, 122, 32, 4))
	g.cutline([(44, 12), (44, 32)])
	g.cutline([(84, 12), (84, 32)])


@glyph("CallToArms")
def _call_to_arms(g):
	g.line([(64, 116), (64, 8)], 8)
	g.layer()
	g.line([(34, 18), (94, 18)], 7)
	g.poly([(40, 20), (88, 20), (88, 80), (64, 66), (40, 80)])
	g.cutline([(52, 34), (64, 46), (76, 34)])
	g.cutline([(52, 48), (64, 60), (76, 48)])
	g.layer()
	for side in (-1, 1):
		g.line([(64 - side * 58, 104), (64 - side * 30, 104)], 8)
		g.poly(arrowhead((64 - side * 12, 104), 0 if side > 0 else 180, 22, 24))


# =============================================================================================
# Which template wears which icon (paths under Assets/Templates/Entity, without ".asset")
# =============================================================================================

# ---- ability event (effect) icons ------------------------------------------------------------
#
# An event is a component crafted onto an ability (General Goods sells them). Its icon is the glyph of what it does, drawn
# small at top left (main_with_badge), with a badge at bottom right for WHEN it fires, so an effect never reads as the
# ability it came from and the hit and the burst of one area spell tell apart.

def _badge_hit(g):
	g.poly(star(64, 64, 60, 26, 8, rot=-90.0 + 22.5))


def _badge_spawn(g):
	g.line(circle_pts(64, 64, 46), 13, closed=True)
	g.layer()
	g.circle(64, 64, 20)


def _badge_tick(g):
	hourglass(g)


def _badge_stop(g):
	pts = [(64 + 58 * math.cos(math.radians(22.5 + 45 * k)), 64 + 58 * math.sin(math.radians(22.5 + 45 * k))) for k in range(8)]
	g.poly(pts)
	g.cutline([(34, 64), (94, 64)], w=CUT * 3)


def _badge_fx(g):
	# An eye: effects only, something you see and nothing else (a sparkle blended into glyphs that already sparkle).
	g.poly(qbez((6, 64), (64, 4), (122, 64)) + qbez((122, 64), (64, 124), (6, 64)))
	g.circle(64, 64, 26, ERASE)
	g.circle(64, 64, 15)


def _badge_summon(g):
	GLYPHS["LesserFireElemental"](g)


def _badge_arrow(deg):
	def draw(g):
		d = math.radians(deg)
		dx, dy = math.cos(d), math.sin(d)
		arrow(g, (64 - 50 * dx, 64 - 50 * dy), (64 + 54 * dx, 64 + 54 * dy), w=14, head=40, headw=46, fletch=False)
	return draw


def _badge_bounce(g):
	# A path that turns sharply back: the object goes on, turned.
	g.line([(10, 110), (64, 30), (118, 110)], 16)
	g.poly(arrowhead((118, 110), angle((64, 30), (118, 110)), 40, 44))


def _badge_split(g):
	# One path becoming two.
	g.line([(64, 120), (64, 66)], 16)
	for end in ((18, 14), (110, 14)):
		g.line([(64, 66), lerp((64, 66), end, 0.7)], 14)
		g.poly(arrowhead(end, angle((64, 66), end), 36, 40))


def _badge_above(g):
	for y in (30, 70):
		g.poly([(64, y - 22), (114, y + 26), (92, y + 34), (64, y + 8), (36, y + 34), (14, y + 26)])


EVENT_BADGES = {
	"Hit": _badge_hit,
	"Spawn": _badge_spawn,
	"Tick": _badge_tick,
	"Stop": _badge_stop,
	"FX": _badge_fx,
	"Summon": _badge_summon,
	"Front": _badge_arrow(-90),
	"Behind": _badge_arrow(90),
	"Left": _badge_arrow(180),
	"Right": _badge_arrow(0),
	"Above": _badge_above,
	"Bounce": _badge_bounce,
	"Split": _badge_split,
}


def event_glyph(main, trigger):
	"""Registers (once) and names the effect glyph: `main` small at top left, the `trigger` badge at bottom right."""
	name = "{}{}Effect".format(main, trigger)
	if name not in GLYPHS:
		def draw(g, main=main, trigger=trigger):
			main_with_badge(g, GLYPHS[main])
			badge(g, EVENT_BADGES[trigger])
		GLYPHS[name] = draw
	return name


EVENT_ICONS = {
	# Mounts (issue #109): the Mount ability's own event, and the Dismount effect crafted onto an attack.
	"Mounts/Events/Mount Event": ("Horseshoe", "Hit"),
	"Mounts/Events/Dismount": ("Horseshoe", "Stop"),
	# Hit: what it does to the body it strikes.
	"Abilities/Events/Hit/Fire Damage/Lesser Fire Damage": ("Flame", "Hit"),
	"Abilities/Events/Buff/Event/Minor Increase Armor Event": ("Cuirass", "Hit"),
	"Abilities/Events/Buff/Event/Minor Movement Speed Event": ("WingedBoot", "Hit"),
	"Abilities/Events/Hit/Heal/Lesser Heal Impact": ("HealMote", "Hit"),
	"Abilities/Events/Hit/Heal/Lesser Heal Self Event": ("HealSelf", "Hit"),
	"Abilities/Events/Hit/Area/Area Lesser Heal Event": ("HealArea", "Hit"),
	"Abilities/Events/Hit/Area/Area Lesser Fire Event": ("FireRing", "Hit"),
	"Abilities/Events/Hit/Area/Area Minor Armor Event": ("CuirassArea", "Hit"),
	"Abilities/Events/Hit/Area/Area Minor Movement Speed Event": ("WingedBootArea", "Hit"),
	"Abilities/Events/Hit/Area/Area Knockback Event": ("KnockbackBurst", "Hit"),
	"Abilities/Events/Movement/Short Charge Impact": ("Charge", "Hit"),
	"Abilities/Events/Control/Root Impact": ("Roots", "Hit"),
	"Abilities/Events/Hit/Blink/Shadowstep Strike": ("Shadowstep", "Hit"),
	"Abilities/Events/Hit/Blink/Blink Bolt Impact": ("BlinkBolt", "Hit"),
	"Abilities/Events/Hit/Dispel/Dispel Magic Purge": ("Strip", "Hit"),
	"Abilities/Events/Hit/Dispel/Dispel Magic Cleanse": ("Cleanse", "Hit"),
	"Abilities/Events/Hit/Dispel/Self Dispel Magic Event": ("ShatterSelf", "Hit"),
	# Spawn: fires as the ability object appears (an area's blast, a rush, a teleport).
	"Abilities/Events/Spawn/Area/Area Lesser Heal Burst": ("HealArea", "Spawn"),
	"Abilities/Events/Spawn/Area/Area Lesser Fire Burst": ("FireRing", "Spawn"),
	"Abilities/Events/Spawn/Area/Area Minor Armor Burst": ("CuirassArea", "Spawn"),
	"Abilities/Events/Spawn/Area/Area Minor Movement Speed Burst": ("WingedBootArea", "Spawn"),
	"Abilities/Events/Spawn/Area/Area Knockback Burst": ("KnockbackBurst", "Spawn"),
	"Abilities/Events/Movement/Short Charge Rush Event": ("Charge", "Spawn"),
	"Abilities/Events/Movement/Lesser Teleport Event": ("Teleport", "Spawn"),
	# Tick, stop, effects-only, summon.
	"Abilities/Events/Movement/Short Charge Follow Event": ("Charge", "Tick"),
	"Abilities/Events/Movement/Short Charge Stop Event": ("Charge", "Stop"),
	"Abilities/Events/Destroy/Heal Impact FX Event": ("HealMote", "FX"),
	"Abilities/Events/Control/Root Impact FX Event": ("Roots", "FX"),
	"Abilities/Events/Destroy/Arcane Impact FX Event": ("BlinkBolt", "FX"),
	"Abilities/Events/Summon/Teach Pet Lesser Heal": ("HealMote", "Summon"),
	"Abilities/Events/Summon/Teach Pet Lesser Fireball": ("Fireball", "Summon"),
	# Blink on hit: where it puts you, relative to what was struck.
	"Abilities/Events/Hit/Blink/Blink On Hit - In Front": ("Teleport", "Front"),
	"Abilities/Events/Hit/Blink/Blink On Hit - Behind": ("Teleport", "Behind"),
	"Abilities/Events/Hit/Blink/Blink On Hit - Left": ("Teleport", "Left"),
	"Abilities/Events/Hit/Blink/Blink On Hit - Right": ("Teleport", "Right"),
	"Abilities/Events/Hit/Blink/Blink On Hit - Above": ("Teleport", "Above"),
	# Crowd control, over time, projectile behaviour and defence.
	"Abilities/Events/Control/Stunning Blow Impact": ("Slam", "Hit"),
	"Abilities/Events/Control/Freezing Bolt Impact": ("FrostBolt", "Hit"),
	"Abilities/Events/Destroy/Frost Impact FX Event": ("FrostBolt", "FX"),
	"Abilities/Events/Control/Mesmerize Impact": ("Mesmerize", "Hit"),
	"Abilities/Events/Destroy/Mesmerize Impact FX Event": ("Mesmerize", "FX"),
	"Abilities/Events/Hit/Over Time/Ignite Impact": ("Ignite", "Hit"),
	"Abilities/Events/Destroy/Ignite Impact FX Event": ("Ignite", "FX"),
	"Abilities/Events/Hit/Over Time/Rejuvenate Impact": ("HealOverTime", "Hit"),
	"Abilities/Events/Hit/Over Time/Rejuvenate Self Event": ("HealOverTimeSelf", "Hit"),
	"Abilities/Events/Destroy/Rejuvenate Impact FX Event": ("HealOverTime", "FX"),
	"Abilities/Events/Hit/Projectile/Ricochet Shot Impact": ("Ricochet", "Hit"),
	"Abilities/Events/Hit/Projectile/Ricochet Bounce Event": ("Ricochet", "Bounce"),
	"Abilities/Events/Hit/Projectile/Forked Bolt Impact": ("Fork", "Hit"),
	"Abilities/Events/Hit/Projectile/Fork Split Event": ("Fork", "Split"),
	"Abilities/Events/Destroy/Forked Bolt FX Event": ("Fork", "FX"),
	"Abilities/Events/Hit/Projectile/Chain Lightning Strike": ("ChainLightning", "Hit"),
	"Abilities/Events/Hit/Projectile/Chain Lightning Arcs": ("ChainLightning", "FX"),
	"Abilities/Events/Defense/Deflect Event": ("Deflect", "Hit"),
	# Bases and effects: the riders split from their bases.
	"Abilities/Events/Control/Stun": ("Stun", "Tick"),
	"Abilities/Events/Control/Freeze": ("Snowflake", "Hit"),
	"Abilities/Events/Hit/Over Time/Burn": ("Flame", "Tick"),
	# Stealth, skirmish, utility.
	"Abilities/Events/Summon/Pet Regeneration": ("HealOverTime", "Summon"),
	"Abilities/Events/Hit/Stealth/Invisibility Event": ("Invisible", "Hit"),
	"Abilities/Events/Hit/Stealth/See Invisible Event": ("SeeInvisible", "Hit"),
	"Abilities/Events/Hit/Stealth/Backstab": ("Dagger", "Behind"),
	"Abilities/Events/Hit/Melee/Stab Impact": ("Dagger", "Hit"),
	"Abilities/Events/Hit/Melee/Swipe Strike": ("ClawStrike", "Hit"),
	"Abilities/Events/Spawn/Area/Swipe Burst": ("ClawStrike", "Spawn"),
	"Abilities/Events/Hit/Melee/Light Strike Impact": ("Fist", "Hit"),
	"Abilities/Events/Hit/Melee/Interrupt": ("Interrupt", "Hit"),
	"Abilities/Events/Hit/Melee/Hamstring": ("Snail", "Hit"),
	"Abilities/Events/Hit/Utility/Provoke Event": ("Taunt", "Hit"),
	"Abilities/Events/Hit/Utility/Arcane Ward Event": ("AbsorbBubble", "Hit"),
	"Abilities/Events/Hit/Projectile/Piercing Arrow Impact": ("Pierce", "Hit"),
	"Abilities/Events/Hit/Projectile/Crossbow Shot Event": ("Bolt", "Spawn"),
	"Abilities/Events/Hit/Projectile/Crossbow Shot Impact": ("Bolt", "Hit"),
	"Abilities/Events/Hit/Projectile/Drain Life Impact": ("DrainLife", "Hit"),
	"Abilities/Events/Hit/Projectile/Lifesteal": ("HeartHeal", "Hit"),
	"Abilities/Events/Destroy/Drain Life FX Event": ("DrainLife", "FX"),
	"Abilities/Events/Hit/Beam/Searing Beam Pulse": ("Beam", "Spawn"),
	"Abilities/Events/Hit/Beam/Searing Beam Burn": ("Beam", "Hit"),
	# The starting abilities' own effects, and the part that makes a hanging orb fly.
	"Abilities/Events/Hit/Starting/Cleave Strike": ("Cleave", "Hit"),
	"Abilities/Events/Hit/Starting/Lunge Strike": ("Lunge", "Hit"),
	"Abilities/Events/Hit/Starting/Pommel Strike Impact": ("PommelStrike", "Hit"),
	"Abilities/Events/Hit/Starting/Rend Impact": ("Rend", "Hit"),
	"Abilities/Events/Hit/Starting/Ember Dart Impact": ("EmberDart", "Hit"),
	"Abilities/Events/Hit/Starting/Frost Shard Impact": ("FrostShard", "Hit"),
	"Abilities/Events/Hit/Starting/Stone Spike Impact": ("StoneSpike", "Hit"),
	"Abilities/Events/Hit/Starting/Gale Palm Impact": ("GalePalm", "Hit"),
	"Abilities/Events/Hit/Starting/Grave Siphon Impact": ("GraveSiphon", "Hit"),
	"Abilities/Events/Hit/Starting/Clumsy Blow Impact": ("ClumsyBlow", "Hit"),
	"Abilities/Events/Hit/Starting/Ember Orb Impact": ("EmberOrb", "Hit"),
	"Abilities/Events/Spawn/Area/Cleave Burst": ("Cleave", "Spawn"),
	"Abilities/Events/Spawn/Area/Stone Spike Burst": ("StoneSpike", "Spawn"),
	"Abilities/Events/Spawn/Area/Gale Palm Burst": ("GalePalm", "Spawn"),
	"Abilities/Events/Movement/Lunge Rush Event": ("Lunge", "Spawn"),
	"Abilities/Events/Move/Forward Motion": ("ForwardMotion", "Tick"),
}


TEMPLATE_ICONS = {
	# Abilities
	"Abilities/Types/Punch": "Fist",
	"Abilities/Types/Lesser Flame": "Flame",
	"Abilities/Types/Lesser Fireball": "Fireball",
	"Abilities/Types/Area/Area Knockback": "KnockbackBurst",
	"Abilities/Types/Area/Area Lesser Fire": "FireRing",
	"Abilities/Types/Area/Area Lesser Heal": "HealArea",
	"Abilities/Types/Area/Area Minor Armor": "CuirassArea",
	"Abilities/Types/Area/Area Minor Movement Speed": "WingedBootArea",
	"Abilities/Types/Blink/Blink Bolt": "BlinkBolt",
	"Abilities/Types/Blink/Shadowstep": "Shadowstep",
	"Abilities/Types/Control/Root": "Roots",
	"Abilities/Types/Dispel/Dispel Magic": "Shatter",
	"Abilities/Types/Dispel/Self Dispel Magic": "ShatterSelf",
	"Abilities/Types/Heal/Lesser Heal": "HealMote",
	"Abilities/Types/Heal/Lesser Heal Self": "HealSelf",
	"Abilities/Types/Movement/Lesser Teleport": "Teleport",
	"Abilities/Types/Movement/Short Charge": "Charge",
	"Abilities/Types/Orc/Orc Firebolt": "Firebolt",
	"Abilities/Types/Orc/Orc Slam": "Slam",
	"Abilities/Types/Orc/Orc War Cry": "WarHorn",
	"Abilities/Types/Summons/Summon Fire Elemental": "FireElemental",
	"Abilities/Types/Summons/Summon Lesser Fire Elemental": "LesserFireElemental",
	"Abilities/Types/Buffs/Armor/Self Minor Armor": "Cuirass",
	"Abilities/Types/Buffs/Movement Speed/Self Minor Movement Speed": "WingedBoot",
	"Abilities/Types/Control/Stunning Blow": "Stun",
	"Abilities/Types/Control/Freezing Bolt": "FrostBolt",
	"Abilities/Types/Control/Mesmerize": "Mesmerize",
	"Abilities/Types/Over Time/Ignite": "Ignite",
	"Abilities/Types/Over Time/Rejuvenate": "HealOverTime",
	"Abilities/Types/Over Time/Rejuvenate Self": "HealOverTimeSelf",
	"Abilities/Types/Projectile/Ricochet Shot": "Ricochet",
	"Abilities/Types/Projectile/Forked Bolt": "Fork",
	"Abilities/Types/Projectile/Chain Lightning": "ChainLightning",
	"Abilities/Types/Defense/Shield Block": "Shield",
	"Abilities/Types/Defense/Deflect": "Deflect",
	"Abilities/Types/Stealth/Invisibility": "Invisible",
	"Abilities/Types/Stealth/See Invisible": "SeeInvisible",
	"Abilities/Types/Melee/Stab": "Dagger",
	"Abilities/Types/Melee/Swipe": "ClawStrike",
	"Abilities/Types/Melee/Disrupting Strike": "Interrupt",
	"Abilities/Types/Melee/Hamstring": "Snail",
	"Abilities/Types/Utility/Provoke": "Taunt",
	"Abilities/Types/Utility/Arcane Ward": "AbsorbBubble",
	"Abilities/Types/Projectile/Piercing Arrow": "Pierce",
	"Abilities/Types/Projectile/Crossbow Shot": "Bolt",
	"Abilities/Types/Projectile/Drain Life": "DrainLife",
	"Abilities/Types/Beam/Searing Beam": "Beam",
	# The choice of a first ability, and the two abilities only the tutorial uses.
	"Abilities/Types/Starting/Cleave": "Cleave",
	"Abilities/Types/Starting/Lunge": "Lunge",
	"Abilities/Types/Starting/Pommel Strike": "PommelStrike",
	"Abilities/Types/Starting/Rend": "Rend",
	"Abilities/Types/Starting/Ember Dart": "EmberDart",
	"Abilities/Types/Starting/Frost Shard": "FrostShard",
	"Abilities/Types/Starting/Stone Spike": "StoneSpike",
	"Abilities/Types/Starting/Gale Palm": "GalePalm",
	"Abilities/Types/Starting/Grave Siphon": "GraveSiphon",
	"Abilities/Types/Starting/Ember Orb": "EmberOrb",
	"Abilities/Types/Starting/Clumsy Blow": "ClumsyBlow",
	# Buffs and debuffs (an ability and the effect it leaves share an icon)
	"Buffs/Minor Increase Armor": "Cuirass",
	"Buffs/Minor Increase Move Speed": "WingedBoot",
	"Buffs/Root": "Roots",
	"Buffs/Stunned": "Stun",
	"Buffs/Frozen": "FrostBolt",
	"Buffs/Mesmerized": "Mesmerize",
	"Buffs/Burning": "Ignite",
	"Buffs/Rejuvenation": "HealOverTime",
	"Buffs/Deflecting": "Deflect",
	"Buffs/Invisible": "Invisible",
	"Buffs/See Invisible": "SeeInvisible",
	"Buffs/Hamstrung": "Snail",
	"Buffs/Dazed": "Dazed",
	"Buffs/Bleeding": "Bleeding",
	"Buffs/Frostbitten": "FrostShard",
	"Buffs/Arcane Ward": "AbsorbBubble",
	"Buffs/Pet Regeneration": "HealOverTimeSummonEffect",
	"Buffs/Weather/Campfire Warmth": "Campfire",
	"Buffs/Weather/Chilled": "Snowflake",
	"Buffs/Weather/Hypothermic": "FrozenDrop",
	"Buffs/Weather/Soaked": "Droplets",
	# Mounts (issue #109): the ability and the mounts it rides.
	"Mounts/Abilities/Mount": "Horseshoe",
	"Mounts/Mounts/Cow": "CowHead",
	"Mounts/Mounts/Llama": "LlamaHead",
	"Mounts/Mounts/Horse": "HorseHead",
	"Mounts/Mounts/Giant Frog": "FrogMount",
	"Mounts/Mounts/Dragon": "DragonHead",
	# Travel spells (issue #241).
	"Travel/Abilities/Portal to Bind": "PortalHome",
	"Travel/Abilities/Mark": "Mark",
	"Travel/Abilities/Recall": "Recall",
	"Travel/Abilities/Recall to Home": "RecallHome",
	"Travel/Abilities/Gate": "Gate",
	"Travel/Abilities/Call to Arms": "CallToArms",
}
TEMPLATE_ICONS.update({rel: event_glyph(main, trigger) for rel, (main, trigger) in EVENT_ICONS.items()})


# =============================================================================================
# Output
# =============================================================================================

def used_glyphs():
	return sorted(set(TEMPLATE_ICONS.values()))


def render_all(names):
	images = {}
	for name in names:
		g = Icon()
		GLYPHS[name](g)
		images[name] = render(g)
	return images


def contact_sheet(images, path, cell=150):
	names = sorted(images)
	cols = 8
	rows = (len(names) + cols - 1) // cols
	sheet = Image.new("RGBA", (cols * cell * 2, rows * cell), (44, 48, 58, 255))
	draw = ImageDraw.Draw(sheet)
	for i, name in enumerate(names):
		x, y = (i % cols) * cell * 2, (i // cols) * cell
		big = images[name]
		sheet.alpha_composite(big, (x + 4, y + 4))
		small = big.resize((48, 48), Image.LANCZOS)
		sheet.alpha_composite(small, (x + 136, y + 10))
		small24 = big.resize((24, 24), Image.LANCZOS)
		sheet.alpha_composite(small24, (x + 136, y + 66))
		draw.text((x + 136, y + 100), name[:18], fill=(220, 220, 220, 255))
	sheet.save(path)


META_TEMPLATE = """fileFormatVersion: 2
guid: {guid}
TextureImporter:
  internalIDToNameTable: []
  externalObjects: {{}}
  serializedVersion: 13
  mipmaps:
    mipMapMode: 0
    enableMipMap: 1
    sRGBTexture: 1
    linearTexture: 0
    fadeOut: 0
    borderMipMap: 0
    mipMapsPreserveCoverage: 0
    alphaTestReferenceValue: 0.5
    mipMapFadeDistanceStart: 1
    mipMapFadeDistanceEnd: 3
  bumpmap:
    convertToNormalMap: 0
    externalNormalMap: 0
    heightScale: 0.25
    normalMapFilter: 0
    flipGreenChannel: 0
  isReadable: 0
  streamingMipmaps: 0
  streamingMipmapsPriority: 0
  vTOnly: 0
  ignoreMipmapLimit: 0
  grayScaleToAlpha: 0
  generateCubemap: 6
  cubemapConvolution: 0
  seamlessCubemap: 0
  textureFormat: 1
  maxTextureSize: 2048
  textureSettings:
    serializedVersion: 2
    filterMode: 1
    aniso: 1
    mipBias: 0
    wrapU: 1
    wrapV: 1
    wrapW: 1
  nPOTScale: 0
  lightmap: 0
  compressionQuality: 50
  spriteMode: 1
  spriteExtrude: 1
  spriteMeshType: 0
  alignment: 0
  spritePivot: {{x: 0.5, y: 0.5}}
  spritePixelsToUnits: 100
  spriteBorder: {{x: 0, y: 0, z: 0, w: 0}}
  spriteGenerateFallbackPhysicsShape: 0
  alphaUsage: 1
  alphaIsTransparency: 1
  spriteTessellationMethod: 0
  spriteTessellationDetail: -1
  spriteGeometrySubdivision: -1
  textureType: 8
  textureShape: 1
  singleChannelComponent: 0
  flipbookRows: 1
  flipbookColumns: 1
  maxTextureSizeSet: 0
  compressionQualitySet: 0
  textureFormatSet: 0
  ignorePngGamma: 0
  applyGammaDecoding: 0
  swizzle: 50462976
  cookieLightType: 0
  platformSettings:
  - serializedVersion: 4
    buildTarget: DefaultTexturePlatform
    maxTextureSize: 2048
    resizeAlgorithm: 0
    textureFormat: -1
    textureCompression: 2
    compressionQuality: 50
    crunchedCompression: 0
    allowsAlphaSplitting: 0
    overridden: 0
    ignorePlatformSupport: 0
    androidETC2FallbackOverride: 0
    forceMaximumCompressionQuality_BC6H_BC7: 0
  spriteSheet:
    serializedVersion: 2
    sprites: []
    outline: []
    customData:
    physicsShape: []
    bones: []
    spriteID: {sprite_id}
    internalID: 0
    vertices: []
    indices:
    edges: []
    weights: []
    secondaryTextures: []
    spriteCustomMetadata:
      entries: []
    nameFileIdTable: {{}}
  mipmapLimitGroupName:
  pSDRemoveMatte: 0
  userData:
  assetBundleName:
  assetBundleVariant:
"""


def stable_guid(name):
	return hashlib.md5(("FishMMO.AbilityIcon/" + name).encode()).hexdigest()


def read_guid(meta_path):
	with open(meta_path, encoding="utf-8") as f:
		m = re.search(r"^guid: ([0-9a-f]{32})", f.read(), re.M)
	return m.group(1) if m else None


def assign(names):
	guids = {}
	for name in names:
		png = os.path.join(UNITY_DIR, ICON_FOLDER, name + ".png")
		meta = png + ".meta"
		if not os.path.exists(meta):
			guid = stable_guid(name)
			sprite_id = hashlib.md5(("FishMMO.AbilityIcon.Sprite/" + name).encode()).hexdigest()
			with open(meta, "w", encoding="utf-8", newline="\n") as f:
				f.write(META_TEMPLATE.format(guid=guid, sprite_id=sprite_id))
		guids[name] = read_guid(meta)

	folder_meta = os.path.join(UNITY_DIR, ICON_FOLDER) + ".meta"
	if not os.path.exists(folder_meta):
		with open(folder_meta, "w", encoding="utf-8", newline="\n") as f:
			f.write("fileFormatVersion: 2\nguid: {}\nfolderAsset: yes\nDefaultImporter:\n  externalObjects: {{}}\n"
				"  userData: \n  assetBundleName: \n  assetBundleVariant: \n".format(stable_guid("<folder>")))

	# Addressable entries: one per sprite, address = file name, label = group name (the smart-group convention).
	group_path = os.path.join(UNITY_DIR, GROUP_FILE)
	with open(group_path, encoding="utf-8") as f:
		group = f.read()
	added = 0
	block = ""
	for name in names:
		guid = guids[name]
		if "m_GUID: " + guid in group:
			continue
		block += ("  - m_GUID: {}\n    m_Address: {}\n    m_ReadOnly: 0\n    m_SerializedLabels:\n    - {}\n"
			"    FlaggedDuringContentUpdateRestriction: 0\n    m_FolderGuid: \n").format(guid, "AbilityIcon_" + name, GROUP_LABEL)
		added += 1
	if block:
		anchor = "  m_SerializeEntries:\n"
		if anchor not in group:
			sys.exit("Could not find m_SerializeEntries in " + GROUP_FILE)
		group = group.replace(anchor, anchor + block, 1)
		with open(group_path, "w", encoding="utf-8", newline="\n") as f:
			f.write(group)

	# Template icons.
	changed = 0
	missing = []
	pattern = re.compile(r"(\n  icon:\n    m_AssetGUID: )([0-9a-f]*)(\n    m_SubObjectName: )[^\n]*(\n    m_SubObjectType: )[^\n]*")
	for rel, name in TEMPLATE_ICONS.items():
		path = template_path(rel)
		if not os.path.exists(path):
			missing.append(rel)
			continue
		with open(path, encoding="utf-8") as f:
			text = f.read()
		new, n = pattern.subn(lambda m: m.group(1) + guids[name] + m.group(3) + m.group(4), text, count=1)
		if n == 0:
			# Ability EVENTS (AbilityEvent : Trigger) hold a direct Sprite, not an AssetReference: `icon: {fileID: ...}`.
			# A single-mode sprite is file id 21300000 in its texture (asked of Unity).
			new, n = re.subn(r"\n  icon: \{fileID: [^\n]*\}\n",
				"\n  icon: {{fileID: 21300000, guid: {}, type: 3}}\n".format(guids[name]), text, count=1)
		if n == 0:
			missing.append(rel + " (no icon field)")
			continue
		if new != text:
			with open(path, "w", encoding="utf-8", newline="\n") as f:
				f.write(new)
			changed += 1
	print("assign: {} addressable entries added, {} templates updated".format(added, changed))
	for m in missing:
		print("  not found: " + m)


def main():
	ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
	ap.add_argument("--sheet", help="write a contact sheet PNG here")
	ap.add_argument("--only", nargs="*", help="render only these glyphs (no PNGs written into the project)")
	ap.add_argument("--assign", action="store_true", help="write metas, addressable entries and template icons")
	args = ap.parse_args()

	unknown = [n for n in used_glyphs() if n not in GLYPHS]
	if unknown:
		sys.exit("TEMPLATE_ICONS names glyphs that do not exist: " + ", ".join(unknown))

	names = args.only if args.only else used_glyphs()
	images = render_all(names)
	if args.sheet:
		contact_sheet(images, args.sheet)
	if args.only:
		return
	out = os.path.join(UNITY_DIR, ICON_FOLDER)
	os.makedirs(out, exist_ok=True)
	for name, im in images.items():
		im.save(os.path.join(out, name + ".png"), optimize=True)
	print("wrote {} icons to {}".format(len(images), ICON_FOLDER))
	if args.assign:
		assign(names)


if __name__ == "__main__":
	main()
