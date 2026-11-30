"""
Genera la imagen de prueba wwwroot/img/pino_silueta_usbc.png.

NO es una fotografía: es una silueta dibujada a partir de la tabla de diámetros
de la USBC (Equipment Specifications and Certifications Manual, p. 21), unida con
segmentos rectos entre estaciones y con la cabeza como arco de radio 1.273 in (p. 22).
Sirve para comprobar el extractor de contorno (con una geometría conocida) cuando no
se dispone de una foto. Escala: 40 px por pulgada (15 in -> 600 px de alto).

Uso:  python generar_silueta.py
"""
import math
from pathlib import Path
from PIL import Image, ImageDraw

PX_IN = 40
z = [0, 0.75, 2.25, 3.375, 4.5, 5.875, 7.25, 8.625, 9.375, 10.0, 10.875, 11.75, 12.625, 13.5]
d = [2.031, 2.828, 3.906, 4.510, 4.766, 4.563, 3.703, 2.472, 1.965, 1.797, 1.870, 2.094, 2.406, 2.547]
R_ARCO, H = 1.273, 15.0

# Cabeza: arco circular de radio 1.273 in con vértice en z = 15 in
zc = H - R_ARCO
for k in range(1, 21):
    zz = 13.5 + (H - 13.5) * k / 20
    r = math.sqrt(max(R_ARCO**2 - (zz - zc) ** 2, 0)) if zz >= zc else None
    if r is not None:
        z.append(zz); d.append(2 * r)

W, M = 320, 20                         # ancho y margen en px
alto = int(H * PX_IN) + 2 * M
img = Image.new("RGB", (W, alto), (245, 245, 240))
cx = W / 2
izq = [(cx - di / 2 * PX_IN, alto - M - zi * PX_IN) for zi, di in zip(z, d)]
der = [(cx + di / 2 * PX_IN, alto - M - zi * PX_IN) for zi, di in zip(z, d)]
ImageDraw.Draw(img).polygon(izq + der[::-1], fill=(25, 28, 40))
salida = Path(__file__).resolve().parent.parent / "src/VolumenRevolucion.Web/wwwroot/img/pino_silueta_usbc.png"
img.save(salida)
print("Guardada", salida, img.size)
