"""Generate the original color and height maps for the Christmas forest in Blender."""
from pathlib import Path

import bpy
import numpy as np


OUTPUT = Path(__file__).resolve().parents[1] / "assets" / "christmas"
WIDTH, HEIGHT = 512, 768
V, U = np.mgrid[0:HEIGHT, 0:WIDTH].astype(np.float32)
U /= WIDTH
V /= HEIGHT


def periodic_noise(rng, columns, rows, u=U, v=V):
    grid = rng.random((rows, columns), dtype=np.float32)
    x, y = u * columns, v * rows
    left, bottom = np.floor(x).astype(int), np.floor(y).astype(int)
    tx, ty = x - left, y - bottom
    tx, ty = tx * tx * (3 - 2 * tx), ty * ty * (3 - 2 * ty)
    a = grid[bottom % rows, left % columns] * (1 - tx)
    a += grid[bottom % rows, (left + 1) % columns] * tx
    b = grid[(bottom + 1) % rows, left % columns] * (1 - tx)
    b += grid[(bottom + 1) % rows, (left + 1) % columns] * tx
    return a * (1 - ty) + b * ty


def paint(ridge, low, high, flecks):
    mix = np.clip(ridge, 0, 1)[:, :, None]
    return np.asarray(low) / 255 * (1 - mix) + np.asarray(high) / 255 * mix + flecks[:, :, None]


def sequoia():
    rng = np.random.default_rng(32289)
    sway = U + .024 * (periodic_noise(rng, 8, 4) - .5)
    channels = np.ones_like(U)
    for n in range(26):
        offset = (n + rng.uniform(-.41, .41)) / 26
        lean = sway + .008 * np.sin(2 * np.pi * V + rng.uniform(0, 2 * np.pi))
        width = rng.uniform(.0024, .0070) * (.72 + .28 * np.cos(2 * np.pi * V + n))
        distance = (lean - offset + .5) % 1 - .5
        channels = np.minimum(channels, 1 - np.exp(-(distance / width) ** 2))
    slabs = periodic_noise(rng, 22, 9, sway, V)
    strings = periodic_noise(rng, 118, 32, sway, V)
    splinters = periodic_noise(rng, 208, 121, sway, V)
    height = .09 + .52 * channels + .22 * slabs + .115 * strings + .06 * splinters
    color = paint(.13 + .62 * channels + .25 * slabs + .20 * (strings - .5),
                  (38, 25, 24), (151, 95, 69), .10 * (splinters - .55))
    return color, height


def cedar():
    rng = np.random.default_rng(2167)
    u = U + .022 * (periodic_noise(rng, 15, 12) - .5) + .008 * (periodic_noise(rng, 39, 27) - .5)
    v = V + .048 * (periodic_noise(rng, 18, 15) - .5)
    # The mature trunks have longer vertical fractures interrupted by narrow cross-cracks.
    columns, rows = 25, 14
    centers = rng.uniform(.12, .88, (rows, columns, 2))
    x, y = u * columns, v * rows
    col, row = np.floor(x).astype(int), np.floor(y).astype(int)
    first, second = np.full_like(U, np.inf), np.full_like(U, np.inf)
    tone = np.zeros_like(U)
    for dy in (-1, 0, 1):
        for dx in (-1, 0, 1):
            a, b = col + dx, row + dy
            center = centers[b % rows, a % columns]
            distance = ((x - a - center[:, :, 0]) * 1.15) ** 2 + (y - b - center[:, :, 1]) ** 2
            nearer = distance < first
            tone = np.where(nearer, center[:, :, 0], tone)
            second = np.where(nearer, first, np.minimum(distance, second))
            first = np.minimum(distance, first)
    patches = periodic_noise(rng, 12, 11)
    chips = np.exp(-((second - first) * 8.4) ** 2) * np.clip((patches - .27) * 1.0, 0, .55)
    furrows = np.zeros_like(U)
    for n in range(28):
        offset = (n + rng.uniform(-.36, .36)) / 28
        phase = rng.uniform(0, 2 * np.pi)
        distance = (u + .006 * np.sin(v * 2 * np.pi + phase) - offset + .5) % 1 - .5
        width = rng.uniform(.0010, .0031) * (.90 + .30 * np.sin(2 * np.pi * V * 3 + phase))
        broken = np.clip(.36 + 1.10 * np.sin(2 * np.pi * V + phase) ** 2, 0, 1)
        furrows = np.maximum(furrows, broken * np.exp(-(distance / width) ** 2))
    depth = np.maximum(chips, furrows)
    grain = .60 * periodic_noise(rng, 88, 115, u, v) + .40 * periodic_noise(rng, 172, 230, u, v)
    weather = periodic_noise(rng, 32, 42, u, v)
    lichen = np.maximum(0, patches - .56) * (1 - depth) * grain
    exposed = np.exp(-((depth - .42) * 5) ** 2) * patches
    height = .18 + .40 * (1 - depth) + .13 * tone + .29 * grain * (1 - depth)
    color = paint(.70 - .64 * depth + .12 * tone + .13 * weather,
                  (31, 28, 26), (135, 135, 127), .28 * (grain - .5) + .15 * (weather - .5))
    return color + exposed[:, :, None] * (.076, .028, .002) + lichen[:, :, None] * (.07, .12, .033), height


def save(name, data, is_height=False):
    rgba = np.ones((HEIGHT, WIDTH, 4), dtype=np.float32)
    rgba[:, :, :3] = np.clip(data[:, :, None] if is_height else data, 0, 1)
    image = bpy.data.images.new(name, WIDTH, HEIGHT, alpha=False)
    image.colorspace_settings.name = "Non-Color" if is_height else "sRGB"
    image.pixels.foreach_set(rgba.ravel())
    image.filepath_raw = str(OUTPUT / (name + ".png"))
    image.file_format = "PNG"
    image.save()
    bpy.data.images.remove(image)


for species, make_maps in (("sequoia", sequoia), ("cedar", cedar)):
    albedo, relief = make_maps()
    save(species + "-bark", albedo)
    save(species + "-bark-height", relief, is_height=True)
