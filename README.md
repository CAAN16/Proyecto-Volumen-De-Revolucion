# ContourVol: volumen de objetos irregulares con métodos numéricos

Prototipo de software (Opción B) del **Proyecto Integrador de Métodos Numéricos**.
Toma un objeto con simetría de revolución, ya sea desde una **tabla de mediciones reales** o desde una **imagen**, y:

1. **Reconstruye su perfil continuo** r(z) con **Lagrange**, **Newton (diferencias divididas)** y **spline cúbico natural**, y compara el **fenómeno de Runge** (Unidad 5).
2. **Calcula la pendiente r′(z), r″(z) y la curvatura κ(z)** con **diferencias finitas** hacia adelante, hacia atrás y centradas, y localiza los puntos críticos: diámetro mayor y cuello (Unidad 4).
3. **Calcula el volumen de revolución** V = π∫r(z)²dz con **Trapecio compuesto**, **Simpson 1/3** y **Simpson 3/8** (Unidad 4).
4. **Cuantifica el error relativo porcentual** contra un valor de referencia, estima el error de truncamiento (Richardson) y muestra el **orden de convergencia** observado.

Todos los algoritmos numéricos y de visión están **programados desde cero en C#**, sin librerías matemáticas ni OpenCV.

Autor: **Carlos Alexis Abrego Nuñez** · Docente: **Jorge Avalos Carrillo** · ITSUR, Ingeniería en Sistemas Computacionales · Noviembre 2026.

---

## Requisitos

- Windows 10/11, macOS o Linux
- **.NET 8 SDK** ([descarga](https://dotnet.microsoft.com/download/dotnet/8.0))
- Opcional: **Visual Studio 2022** (17.8 o superior) con la carga de trabajo "ASP.NET y desarrollo web"
- Un navegador moderno (Edge, Chrome o Firefox)

No necesitas conexión a internet: la librería de gráficas (Plotly) va incluida en `wwwroot/lib`.

## Cómo ejecutarlo

### Opción A: Visual Studio 2022
1. Abre `VolumenRevolucion.sln`.
2. En el Explorador de soluciones, haz clic derecho en **VolumenRevolucion.Web** y elige **Establecer como proyecto de inicio**.
3. Pulsa **F5** (o el botón ▶ `http`). Se abrirá el navegador en `http://localhost:5270`.

### Opción B: Terminal (PowerShell o CMD)
```powershell
cd VolumenRevolucion
dotnet run --project src/VolumenRevolucion.Web
```
Después abre **http://localhost:5270** en el navegador. Para detenerlo, presiona `Ctrl + C`.

### Ejecutar las pruebas unitarias
```powershell
dotnet test
```
Son 16 pruebas. Comprueban, por ejemplo, que Lagrange y Newton reproducen polinomios exactos, que el spline es natural y tiene S′ y S″ continuas, que el polinomio oscila con la función de Runge y el spline no, los órdenes O(h) y O(h²) de las diferencias finitas, los órdenes O(h²) y O(h⁴) de Trapecio y Simpson, los volúmenes de un cilindro y un cono, y el extractor de contorno sobre una silueta conocida.

## Cómo se usa

| Zona | Qué hace |
|---|---|
| **Fuente de datos** (arriba a la derecha) | 🎳 *Pino USBC*: datos reales de la norma. 🖼️ *Desde imagen*: extrae el contorno de una foto. 🧪 *Validación*: función con volumen exacto conocido. |
| **1 · Datos discretos** | Tabla editable de nodos (z, r). Cualquier cambio recalcula todo en vivo. Puedes agregar, eliminar o restaurar nodos. |
| **1 · Imagen del objeto** | Arrastra una foto (objeto de pie, fondo uniforme) e indica su **altura real** para la escala px→cm. Puedes cambiar los **nodos muestreados** (4 a 40) y el **umbral**. |
| **2 · Parámetros numéricos** | Subintervalos *n*, regla destacada, paso *h* y esquema de diferencias finitas. |
| **3 · Referencia y material** | Volumen real de referencia para el error %, y densidad para estimar la masa. |
| Pestañas ①–④ | Interpolación y Runge · derivadas y curvatura · sólido 3D y volúmenes · convergencia y resumen de errores. |

**Para la defensa en vivo:** edita un valor de la tabla, mueve el control de *nodos muestreados* a 30 (aparece el fenómeno de Runge), cambia *n* o *h*, cambia el esquema de diferencias, o sube otra imagen.

## Datos reales utilizados

**Pino de boliche reglamentario.** United States Bowling Congress (USBC), *Equipment Specifications and Certifications Manual*, sección *USBC Tenpin Specifications – Bowling Pin Dimensions*, p. 21; arco superior de radio 1.273 in en la p. 22.
<https://bowl.com/getmedia/7b8b2ee2-cd3a-4fe1-ba31-1389d8fc9bbf/es_manual.pdf>

| Altura sobre la base (in) | 0 | 0.75 | 2.25 | 3.375 | 4.5 | 5.875 | 7.25 | 8.625 | 9.375 | 10 | 10.875 | 11.75 | 12.625 | 13.5 | 15 |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| Diámetro (in) | 2.031 | 2.828 | 3.906 | 4.510 | 4.766 | 4.563 | 3.703 | 2.472 | 1.965 | 1.797 | 1.870 | 2.094 | 2.406 | 2.547 | 0 (punta) |

- Tolerancia de cada diámetro: ±0.031 in. Altura total: 15.000 in. Peso: 3 lb 8 oz (1 587.6 g).
- El programa convierte a **cm** (×2.54) y a **radio** (÷2).
- **Densidad del arce duro** (*sugar maple*), material del pino: ≈ 0.705 g/cm³ al 12 % de humedad (USDA Forest Products Laboratory, *Wood Handbook*). Se usa como comprobación física: masa = ρ·V contra el peso reglamentario.

`wwwroot/img/pino_silueta_usbc.png` **no es una fotografía**: es una silueta dibujada con la misma tabla USBC (`herramientas/generar_silueta.py`). Sirve para probar el extractor con una geometría conocida. En la demostración puedes subir cualquier foto real de un pino, una botella o un jarrón.

## Estructura del código

```
VolumenRevolucion.sln
├─ src/MetodosNumericos/            ← biblioteca con TODOS los algoritmos (C#)
│  ├─ Interpolacion/
│  │  ├─ Lagrange.cs                    polinomio de Lagrange
│  │  ├─ NewtonDiferenciasDivididas.cs  tabla de diferencias divididas + forma anidada
│  │  └─ SplineCubicoNatural.cs         sistema tridiagonal + algoritmo de Thomas
│  ├─ Diferenciacion/DiferenciasFinitas.cs   adelante / atrás / centrada, 2ª derivada, curvatura
│  ├─ Integracion/IntegracionNumerica.cs     Trapecio, Simpson 1/3, Simpson 3/8, volumen π∫r²dz
│  ├─ Errores/AnalisisError.cs               error relativo %, orden observado, RMSE
│  ├─ Vision/ExtractorContorno.cs            grises, Otsu, componente conexa (BFS), contorno, escala
│  ├─ Datos/ConjuntosDatos.cs                tabla USBC y caso de validación
│  └─ Analisis/AnalizadorPerfil.cs           orquesta el flujo completo
├─ src/VolumenRevolucion.Web/       ← servidor ASP.NET Core + interfaz
│  ├─ Program.cs                    API REST: /api/conjuntos, /api/analizar, /api/imagen
│  └─ wwwroot/                      index.html, css/estilos.css, js/app.js, lib/plotly.min.js
├─ tests/MetodosNumericos.Tests/    ← 16 pruebas unitarias (xUnit)
└─ herramientas/generar_silueta.py  ← genera la silueta de prueba
```

La interfaz (JavaScript) **no hace cálculos numéricos**: solo envía los datos al servidor C# y dibuja lo que este devuelve.

## Relación con la rúbrica

| Criterio | Dónde se cumple |
|---|---|
| 1. Modelado y adquisición de datos (15 %) | Tabla oficial USBC con fuente, variables z y r en cm; imagen con escala px→cm; validación analítica |
| 2. Interpolación (25 %) | `Lagrange.cs`, `NewtonDiferenciasDivididas.cs`, `SplineCubicoNatural.cs`; pestaña ① con Runge, sobrepaso, RMSE y volumen por método |
| 3. Diferenciación e integración (25 %) | `DiferenciasFinitas.cs`, `IntegracionNumerica.cs`; pestañas ② y ③ con *h* y *n* ajustables |
| 4. Funcionalidad y calidad de código (20 %) | Recalcula en vivo, interfaz con gráficas comparativas y 3D, código modular y comentado, pruebas |
| 5. Errores, reporte y defensa (15 %) | Pestaña ④: error relativo %, Richardson, orden de convergencia, comparación con el peso real |
