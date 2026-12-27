"""Bake the northern lights and stars for the two stereo sky samples.
Run from the project root with Python 3, numpy and Pillow.
"""
from pathlib import Path
from math import tau
import numpy as np
from PIL import Image

W, H = 3072, 768
rng = np.random.default_rng(51098)
sky = np.zeros((H, W, 4), dtype=np.float32)


def wave(t, frequencies):
    return sum(np.sin(t * f + rng.uniform(0, tau)) * a for f, a in frequencies)


def deposit(index, x, y, power):
    """Bilinear splat, with longitude wrapping."""
    u = np.floor(x).astype(int)
    v = np.floor(y).astype(int)
    for i, fx in ((0, 1 - x + u), (1, x - u)):
        for j, fy in ((0, 1 - y + v), (1, y - v)):
            np.add.at(sky[:, :, index], ((v+j).clip(0, H-1), (u+i) % W), fx*fy*power)


def ribbon(phase, radius, amount):
    # Sample a wrinkled sheet in the horizontal plane. Folds that cross a
    # sightline several times contribute independently, like a transparent gas.
    n = W * 5
    t = np.arange(n) * tau/n + phase
    r = radius * (1 + wave(t, [(2, .24), (3, .105), (6, .087), (11, .041),
                               (17, .033), (25, .017), (47, .009), (79, .005)]))
    angle = t + wave(t, [(7, .063), (12, .028), (19, .021), (33, .011), (58, .004)])
    x, z = r*np.sin(angle), r*np.cos(angle)
    density = np.exp(wave(t, [(4, .53), (8, .38), (12, .35), (25, .21), (38, .15),
                               (72, .10), (203, .14), (384, .12), (531, .13)]))
    density *= rng.uniform(.38, 1.62, n)
    bottom = .97 + wave(t, [(4, .039), (10, .034), (16, .011), (55, .006)])
    stretch = 1 + .3*np.cos(5*t + phase) + .22*np.sin(17*t - phase)
    count = 464
    for step in range(count):
        h = .72 + (step + rng.uniform(-.45, .45, n)) * 2.38/count
        hx = x + .19*(h-1)
        hz = z - .24*(h-1)
        d = np.hypot(hx, hz)
        u = (np.arctan2(hx, hz)/tau + .5)*W - .5
        v = (1 - np.arctan2(h, d)*4/tau)*H - .5
        y = (h - bottom)/stretch
        green = np.exp(-np.maximum(0., y)*4.6) / (1 + np.exp(-y*60))
        violet = np.exp(-((y - .62)/.46)**2) * .22
        fringe = np.exp(-((y + .018)/.028)**2)*.17
        fac = density * amount * (W/n) * (H*4/tau) * (2.38/count) * d/(h*h+d*d)
        for index, band in enumerate((violet*.63 + fringe + .017*green,
                                      green + violet*.18, violet + green*.48 + fringe*.76)):
            deposit(index, u, v, band * fac)


ribbon(2., 3.52, .19)
ribbon(.7, 1.87, .46)
ribbon(4.8, 1.1, .12)
# A luminous halo, not a uniform blur. The narrow core preserves the rays.
base = sky[:, :, :3]
halo = base.copy()
for offset in (1, 2, 4, 8, 14, 25, 39):
    for axis in (0, 1):
        halo = .5*halo + .25*(np.roll(halo, offset, axis) + np.roll(halo, -offset, axis))
    if offset == 1:
        base[:] = .32*base + .68*halo
    if offset in (8, 39):
        base[:] += halo*.22

# The alpha channel is a separate, stationary star field, distributed by solid angle.
n = 6900
x = rng.uniform(0, W, n)
lat = np.arcsin(rng.uniform(.018, 1, n))
y = (1 - lat*4/tau)*H
size = rng.power(.44, n)
for a in range(-4, 5):
    for b in range(-2, 3):
        luma = (.035 + .88*size**4) * np.exp(-((a*np.cos(lat))**2+b*b)/(.13+.42*size))
        deposit(3, x+a, y+b, luma)
base[:] = np.sqrt(1.0-np.exp(-base*.77))
lut = np.rint(np.clip(sky, 0., 1.)*255).astype('uint8')
target = Path("Assets/Snowscape/Weather/Polar.png")
Image.fromarray(lut).save(target, compress_level=9)
