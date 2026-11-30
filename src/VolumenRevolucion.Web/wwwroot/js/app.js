// =====================================================================
//  ContourVol — lógica de la interfaz.
//  Toda la matemática se ejecuta en el servidor C# (/api/...);
//  este archivo solo captura datos, llama a la API y dibuja resultados.
// =====================================================================
"use strict";

const $ = (id) => document.getElementById(id);
const PESO_USBC_G = 1587.6;        // 3 lb 8 oz (USBC), en gramos
const COL = { lag: "#fb7185", new: "#fbbf24", spl: "#22d3ee", vio: "#a78bfa", ok: "#34d399", txt: "#e5e9f5", tenue: "#94a3b8" };

const estado = {
  fuente: "pino",
  conjuntos: {},          // datos originales por id
  nodos: [],              // [{z, r}] que se están analizando
  volumenPino: null,      // volumen de referencia del pino USBC (spline convergido)
  imagen: null,           // {img, ancho, alto}
  perfil: null,           // respuesta de /api/imagen
  ultimo: null,           // último resultado de /api/analizar
  pestana: "interp",
};

// ---------- Utilidades de formato ----------
const fmt = (v, d = 3) => (v === null || v === undefined || Number.isNaN(v)) ? "—"
  : (!Number.isFinite(v) ? "∞" : Number(v).toLocaleString("es-MX", { minimumFractionDigits: d, maximumFractionDigits: d }));
const fmtE = (v) => (v === null || Number.isNaN(v) || v === "NaN") ? "—" : (v === 0 ? "0" : Number(v).toExponential(2));
const fmtPct = (v) => (Math.abs(v) < 1e-3 && v !== 0 ? fmtE(v) : fmt(v, 4)) + " %";
const num = (v) => (typeof v === "string" ? Number(v) : v);

function debounce(fn, ms) { let t; return (...a) => { clearTimeout(t); t = setTimeout(() => fn(...a), ms); }; }
// Recalcula 150 ms después del último cambio (evita saturar el servidor al mover un control)
let _tAnalisis;
function analizarPronto() { clearTimeout(_tAnalisis); _tAnalisis = setTimeout(analizar, 150); }

async function api(url, cuerpo) {
  const r = await fetch(url, cuerpo ? { method: "POST", headers: { "Content-Type": "application/json" }, body: JSON.stringify(cuerpo) } : undefined);
  const j = await r.json().catch(() => ({}));
  if (!r.ok) throw new Error(j.error || `Error ${r.status}`);
  return j;
}
function aviso(msg) { const a = $("aviso"); a.hidden = !msg; a.textContent = msg || ""; }

// =====================================================================
//  Tabla editable de nodos
// =====================================================================
function pintarTablaNodos() {
  const cuerpo = $("cuerpoNodos");
  cuerpo.innerHTML = "";
  estado.nodos.forEach((n, i) => {
    const tr = document.createElement("tr");
    tr.innerHTML = `<td>${i}</td>
      <td><input type="number" step="0.01" value="${+n.z.toFixed(4)}" data-i="${i}" data-k="z"></td>
      <td><input type="number" step="0.01" value="${+n.r.toFixed(4)}" data-i="${i}" data-k="r"></td>
      <td><button title="Eliminar nodo" data-del="${i}">✕</button></td>`;
    cuerpo.appendChild(tr);
  });
}
$("cuerpoNodos").addEventListener("input", (e) => {
  const t = e.target; if (!t.dataset.k) return;
  const v = parseFloat(t.value); if (Number.isNaN(v)) return;
  estado.nodos[+t.dataset.i][t.dataset.k] = v;
  analizarPronto();
});
$("cuerpoNodos").addEventListener("click", (e) => {
  const i = e.target.dataset.del; if (i === undefined) return;
  if (estado.nodos.length <= 4) { aviso("Se necesitan al menos 4 nodos."); return; }
  estado.nodos.splice(+i, 1); pintarTablaNodos(); analizar();
});
$("btnAgregar").addEventListener("click", () => {
  // Inserta un nodo a la mitad del tramo más largo
  const n = estado.nodos; let k = 0, max = -1;
  for (let i = 0; i < n.length - 1; i++) { const d = n[i + 1].z - n[i].z; if (d > max) { max = d; k = i; } }
  n.splice(k + 1, 0, { z: (n[k].z + n[k + 1].z) / 2, r: (n[k].r + n[k + 1].r) / 2 });
  pintarTablaNodos(); analizar();
});
$("btnRestaurar").addEventListener("click", () => cambiarFuente(estado.fuente, true));

// =====================================================================
//  Fuente de datos
// =====================================================================
function cargarConjunto(id) {
  const c = estado.conjuntos[id];
  estado.nodos = c.z.map((z, i) => ({ z, r: c.r[i] }));
  $("fuenteDatos").textContent = `Fuente: ${c.fuente}. Unidades: ${c.unidad}.`;
}

function cambiarFuente(f, restaurar = false) {
  estado.fuente = f;
  document.querySelectorAll(".fuente").forEach((b) => b.classList.toggle("activo", b.dataset.fuente === f));
  $("secImagen").hidden = f !== "imagen";
  acomodarControles(f === "imagen");
  if (f === "pino") {
    cargarConjunto("pino-usbc");
    if (!restaurar) $("volRef").value = "";
    $("densidad").value = "0.705";
  } else if (f === "validacion") {
    cargarConjunto("validacion");
    $("volRef").value = (Math.PI * (4.5 * Math.PI + 8)).toFixed(6);
    $("densidad").value = "";
  } else {
    $("fuenteDatos").textContent = "Nodos extraídos del contorno de la imagen (cm).";
    if (estado.perfil) { usarNodosImagen(); }
    else { estado.nodos = []; pintarTablaNodos(); limpiar(); return; }
  }
  pintarTablaNodos();
  analizar();
}
document.querySelectorAll(".fuente").forEach((b) => b.addEventListener("click", () => cambiarFuente(b.dataset.fuente)));

// =====================================================================
//  Imagen → contorno (procesado en C#)
// =====================================================================
function cargarImagen(src) {
  const img = new Image();
  img.onload = () => { estado.imagen = { img }; procesarImagen(); };
  img.onerror = () => aviso("No se pudo leer la imagen.");
  img.src = src;
}
$("archivoImagen").addEventListener("change", (e) => {
  const f = e.target.files[0]; if (!f) return;
  const lector = new FileReader(); lector.onload = () => cargarImagen(lector.result); lector.readAsDataURL(f);
});
const zona = $("zonaSoltar");
["dragenter", "dragover"].forEach((ev) => zona.addEventListener(ev, (e) => { e.preventDefault(); zona.classList.add("sobre"); }));
["dragleave", "drop"].forEach((ev) => zona.addEventListener(ev, (e) => { e.preventDefault(); zona.classList.remove("sobre"); }));
zona.addEventListener("drop", (e) => {
  const f = e.dataTransfer.files[0]; if (!f) return;
  const lector = new FileReader(); lector.onload = () => cargarImagen(lector.result); lector.readAsDataURL(f);
});
$("btnEjemplo").addEventListener("click", () => { $("alturaReal").value = "38.1"; cargarImagen("img/pino_silueta_usbc.png"); });

async function procesarImagen() {
  if (!estado.imagen) return;
  const img = estado.imagen.img;
  // Se reduce la imagen a máx. 1000 px por lado para que el envío sea ligero
  const esc = Math.min(1, 1000 / img.naturalHeight, 1000 / img.naturalWidth);
  const w = Math.max(10, Math.round(img.naturalWidth * esc)), h = Math.max(10, Math.round(img.naturalHeight * esc));
  const c = document.createElement("canvas"); c.width = w; c.height = h;
  const ctx = c.getContext("2d"); ctx.drawImage(img, 0, 0, w, h);
  const rgba = ctx.getImageData(0, 0, w, h).data;
  let bin = ""; const trozo = 0x8000;
  for (let i = 0; i < rgba.length; i += trozo) bin += String.fromCharCode.apply(null, rgba.subarray(i, i + trozo));
  estado.imagen.ancho = w; estado.imagen.alto = h; estado.imagen.canvas = c;
  try {
    estado.perfil = await api("/api/imagen", {
      ancho: w, alto: h, rgbaBase64: btoa(bin),
      alturaReal: parseFloat($("alturaReal").value) || 1,
      umbral: $("umbralAuto").checked ? null : +$("umbral").value,
      nodos: +$("nodosImg").value,
    });
    aviso("");
    if (estado.fuente !== "imagen") cambiarFuente("imagen"); else { usarNodosImagen(); pintarTablaNodos(); analizar(); }
  } catch (err) { aviso("Imagen: " + err.message); }
}
const procesarPronto = debounce(procesarImagen, 200);

function usarNodosImagen() {
  const p = estado.perfil;
  estado.nodos = p.nodosZ.map((z, i) => ({ z, r: p.nodosR[i] }));
  dibujarContorno();
}

function dibujarContorno() {
  const lz = $("lienzo"), ctx = lz.getContext("2d");
  const im = estado.imagen, p = estado.perfil?.perfil;
  if (!im || !p) return;
  const esc = Math.min(lz.width / im.ancho, lz.height / im.alto);
  const ox = (lz.width - im.ancho * esc) / 2, oy = (lz.height - im.alto * esc) / 2;
  ctx.clearRect(0, 0, lz.width, lz.height);
  ctx.globalAlpha = 0.55; ctx.drawImage(im.canvas, ox, oy, im.ancho * esc, im.alto * esc); ctx.globalAlpha = 1;
  const X = (x) => ox + x * esc, Y = (y) => oy + y * esc;
  // Contorno izquierdo y derecho
  ctx.lineWidth = 2; ctx.strokeStyle = COL.spl; ctx.beginPath();
  p.filas.forEach((f, i) => (i ? ctx.lineTo(X(p.izquierda[i]), Y(f)) : ctx.moveTo(X(p.izquierda[i]), Y(f))));
  ctx.stroke(); ctx.beginPath();
  p.filas.forEach((f, i) => (i ? ctx.lineTo(X(p.derecha[i] + 1), Y(f)) : ctx.moveTo(X(p.derecha[i] + 1), Y(f))));
  ctx.stroke();
  // Eje de revolución
  ctx.setLineDash([6, 5]); ctx.strokeStyle = COL.vio; ctx.beginPath();
  ctx.moveTo(X(p.ejeX + 0.5), Y(p.filaSuperior)); ctx.lineTo(X(p.ejeX + 0.5), Y(p.filaInferior + 1)); ctx.stroke(); ctx.setLineDash([]);
  // Nodos muestreados
  ctx.fillStyle = "#fff";
  estado.perfil.nodosZ.forEach((z, i) => {
    const fila = p.filaInferior + 1 - z / p.escalaPorPixel;
    const r = estado.perfil.nodosR[i] / p.escalaPorPixel;
    [p.ejeX + 0.5 - r, p.ejeX + 0.5 + r].forEach((x) => { ctx.beginPath(); ctx.arc(X(x), Y(fila), 3, 0, 7); ctx.fill(); });
  });
  $("infoImagen").innerHTML = `${im.ancho}×${im.alto} px · umbral ${p.umbral} · objeto ${p.objetoOscuro ? "oscuro" : "claro"} · ` +
    `${p.filaInferior - p.filaSuperior + 1} px de alto → escala <b>${fmt(p.escalaPorPixel * 10, 3)} mm/px</b>`;
}

$("nodosImg").addEventListener("input", (e) => { $("nodosImgVal").textContent = e.target.value; procesarPronto(); });
$("alturaReal").addEventListener("input", procesarPronto);
$("umbralAuto").addEventListener("change", (e) => {
  $("umbral").disabled = e.target.checked;
  $("umbralVal").textContent = e.target.checked ? "automático (Otsu)" : $("umbral").value;
  procesarPronto();
});
$("umbral").addEventListener("input", (e) => { $("umbralVal").textContent = e.target.value; procesarPronto(); });

// =====================================================================
//  Parámetros numéricos
// =====================================================================
$("subint").addEventListener("input", (e) => { $("subintVal").textContent = e.target.value; analizarPronto(); });
$("paso").addEventListener("input", (e) => { $("pasoVal").textContent = (+e.target.value).toFixed(2); analizarPronto(); });
["esquema", "volRef", "densidad"].forEach((id) => $(id).addEventListener("input", analizarPronto));
$("regla").addEventListener("change", () => estado.ultimo && pintar(estado.ultimo));
$("btnRefPino").addEventListener("click", () => {
  if (estado.volumenPino) { $("volRef").value = estado.volumenPino.toFixed(2); analizar(); }
});

// =====================================================================
//  Análisis (llamada a C#)
// =====================================================================
async function analizar() {
  if (estado.nodos.length < 4) { limpiar(); return; }
  const ref = parseFloat($("volRef").value), dens = parseFloat($("densidad").value);
  try {
    const res = await api("/api/analizar", {
      z: estado.nodos.map((n) => n.z), r: estado.nodos.map((n) => n.r),
      subintervalos: +$("subint").value, pasoDerivada: +$("paso").value, esquema: $("esquema").value,
      volumenReferencia: Number.isFinite(ref) && ref > 0 ? ref : null,
      descripcionReferencia: estado.fuente === "validacion" ? "Valor exacto π(9π/2 + 8) (solución analítica)"
        : (Number.isFinite(ref) && ref > 0 ? "Volumen de referencia ingresado" : null),
      densidad: Number.isFinite(dens) && dens > 0 ? dens : null,
    });
    estado.ultimo = res; aviso(""); pintar(res);
  } catch (err) { aviso(err.message); }
}

function limpiar() {
  ["kpiVol", "kpiErr", "kpiRunge", "kpiMasa"].forEach((id) => ($(id).textContent = "—"));
  ["kpiVolMl", "kpiRef", "kpiRungeZ", "kpiMasaErr"].forEach((id) => ($(id).textContent = ""));
}

// =====================================================================
//  Dibujo de resultados
// =====================================================================
const baseLayout = (extra = {}) => Object.assign({
  paper_bgcolor: "rgba(0,0,0,0)", plot_bgcolor: "rgba(0,0,0,0)",
  font: { color: COL.txt, family: "Segoe UI, system-ui, sans-serif", size: 12 },
  margin: { l: 60, r: 20, t: 46, b: 50 },
  legend: { orientation: "h", y: -0.18, x: 0 },
  hoverlabel: { bgcolor: "#111827" },
}, extra);
const eje = (titulo, extra = {}) => Object.assign({ title: { text: titulo }, gridcolor: "rgba(148,163,184,.12)", zerolinecolor: "rgba(148,163,184,.3)" }, extra);
const cfg = { responsive: true, displaylogo: false, modeBarButtonsToRemove: ["lasso2d", "select2d"] };

function pintar(res) {
  const reglaSel = $("regla").value;
  const filaSel = res.volumenes.find((v) => v.interpolante.startsWith("Spline") && v.regla === reglaSel);
  const u = estado.fuente === "validacion" ? "u" : "cm";

  // ---- Indicadores ----
  $("kpiRegla").textContent = reglaSel;
  $("kpiVol").textContent = `${fmt(filaSel.volumen, 2)} ${u}³`;
  $("kpiVolMl").textContent = u === "cm" ? `≈ ${fmt(filaSel.volumen, 1)} mL · n = ${filaSel.n}, h = ${fmt(filaSel.h, 4)} cm` : `n = ${filaSel.n}`;
  $("kpiErr").textContent = fmtPct(filaSel.errorRelativoPct);
  $("kpiRef").textContent = `vs ${fmt(res.volumenReferencia, 2)} ${u}³ · ${res.descripcionReferencia}`;
  $("kpiRunge").textContent = `${fmt(res.oscilacionMaxRunge, 3)} ${u}`;
  $("kpiRungeZ").textContent = `máx |P(z) − S(z)| en z = ${fmt(res.zOscilacionMax, 2)} · polinomio grado ${res.gradoPolinomio}`;
  if (res.masaEstimada) {
    $("kpiMasa").textContent = `${fmt(res.masaEstimada, 1)} g`;
    $("kpiMasaErr").textContent = estado.fuente === "validacion" ? "" :
      `vs peso reglamentario USBC 1 587.6 g → ${fmt((res.masaEstimada - PESO_USBC_G) / PESO_USBC_G * 100, 2)} %`;
  } else { $("kpiMasa").textContent = "—"; $("kpiMasaErr").textContent = "Ingresa una densidad"; }

  pintarInterpolacion(res, u);
  pintarDerivadas(res, u);
  pintarVolumen(res, u, reglaSel);
  pintarErrores(res, u, reglaSel);
}

function pintarInterpolacion(res, u) {
  const rmax = Math.max(...res.nodosR);
  const trazas = [
    { x: res.mallaZ, y: res.spline.map((v) => -v), name: "Silueta (espejo)", line: { color: "rgba(34,211,238,.25)", width: 1.5 }, hoverinfo: "skip", fill: "tonexty", fillcolor: "rgba(34,211,238,.04)", showlegend: false },
    { x: res.mallaZ, y: res.lagrange, name: `Lagrange (grado ${res.gradoPolinomio})`, line: { color: COL.lag, width: 2.5 } },
    { x: res.mallaZ, y: res.newton, name: "Newton (dif. divididas)", line: { color: COL.new, width: 2, dash: "dash" } },
    { x: res.mallaZ, y: res.spline, name: "Spline cúbico natural", line: { color: COL.spl, width: 3 } },
    { x: res.nodosZ, y: res.nodosR, name: "Nodos medidos", mode: "markers", marker: { color: "#fff", size: 9, line: { color: COL.spl, width: 2 } } },
  ];
  // Primera traza fantasma para el relleno de la silueta
  trazas.unshift({ x: res.mallaZ, y: res.spline, line: { width: 0 }, hoverinfo: "skip", showlegend: false });
  Plotly.react("gInterp", trazas, baseLayout({
    title: { text: "Reconstrucción del perfil r(z): polinomio vs. spline", x: 0.02 },
    xaxis: eje(`Altura z (${u})`), yaxis: eje(`Radio r (${u})`, { range: [-rmax * 1.25, rmax * 2.0] }),
  }), cfg);

  const v = (prefijo) => res.volumenes.find((x) => x.interpolante.startsWith(prefijo) && x.regla === "Simpson 1/3");
  $("tInterp").innerHTML = `
    <tr><th>Indicador</th><th>Polinomio (Lagrange/Newton)</th><th>Spline cúbico</th></tr>
    <tr><td>Grado / tramos</td><td class="n">${res.gradoPolinomio}</td><td class="n">${res.nodosZ.length - 1} cúbicos</td></tr>
    <tr><td>Pasa por todos los nodos</td><td class="n">Sí</td><td class="n">Sí</td></tr>
    <tr><td>Sobrepaso fuera del rango de datos</td><td class="n">${fmt(res.sobrepasoMaxPolinomio, 4)} ${u}</td><td class="n">—</td></tr>
    <tr><td>Desviación máx. |P − S|</td><td class="n" colspan="2">${fmt(res.oscilacionMaxRunge, 4)} ${u} en z = ${fmt(res.zOscilacionMax, 2)}</td></tr>
    <tr><td>RMSE entre curvas</td><td class="n" colspan="2">${fmt(res.rmsePolinomioVsSpline, 4)} ${u}</td></tr>
    <tr><td>máx |Lagrange − Newton|</td><td class="n" colspan="2">${fmtE(res.diferenciaMaxNewtonLagrange)} ${u} (mismo polinomio)</td></tr>
    <tr><td>Volumen (Simpson 1/3)</td><td class="n">${fmt(v("Polinomio").volumen, 2)} ${u}³</td><td class="n">${fmt(v("Spline").volumen, 2)} ${u}³</td></tr>`;
}

function pintarDerivadas(res, u) {
  const nombreEsq = { Centrada: "centrada", Adelante: "hacia adelante", Atras: "hacia atrás" }[res.esquema];
  const lineas = res.puntosCriticos.map((p) => ({ type: "line", x0: p.z, x1: p.z, yref: "paper", y0: 0, y1: 1, line: { color: "rgba(167,139,250,.5)", dash: "dot" } }));
  Plotly.react("gDeriv", [
    { x: res.derivZ, y: res.derivSpline, name: "r′(z) analítica del spline", line: { color: COL.spl, width: 3 } },
    { x: res.derivZ, y: res.derivFD, name: `r′(z) dif. finitas ${nombreEsq}`, mode: "lines+markers", marker: { size: 4 }, line: { color: COL.new, width: 1.5 } },
    { x: res.derivZ, y: res.curvatura, name: "Curvatura κ(z)", xaxis: "x2", yaxis: "y2", line: { color: COL.vio, width: 2 }, fill: "tozeroy", fillcolor: "rgba(167,139,250,.12)" },
    { x: res.puntosCriticos.map((p) => p.z), y: res.puntosCriticos.map((p) => p.curvatura), xaxis: "x2", yaxis: "y2", mode: "markers", name: "Puntos críticos", marker: { color: COL.lag, size: 10, symbol: "diamond" } },
  ], baseLayout({
    title: { text: `Pendiente r′(z) y curvatura κ(z) · h = ${fmt(res.pasoH, 4)} ${u}`, x: 0.02 },
    grid: { rows: 2, columns: 1, subplots: [["xy"], ["x2y2"]], roworder: "top to bottom" },
    xaxis: eje(""), yaxis: eje("dr/dz"), xaxis2: eje(`Altura z (${u})`, { matches: "x" }), yaxis2: eje(`κ (1/${u})`),
    shapes: lineas,
  }), cfg);

  $("tCriticos").innerHTML = `<tr><th>Tipo</th><th>z (${u})</th><th>r (${u})</th><th>r′ dif. finitas</th><th>r″ dif. finitas</th><th>r″ spline</th><th>κ (1/${u})</th><th>Radio de curvatura (${u})</th></tr>` +
    (res.puntosCriticos.length ? res.puntosCriticos.map((p) => `<tr><td><span class="etq ${p.tipo.startsWith("Máx") ? "spl" : "lag"}">${p.tipo}</span></td>
      <td class="n">${fmt(p.z, 3)}</td><td class="n">${fmt(p.r, 3)}</td><td class="n">${fmtE(num(p.derivadaFD))}</td>
      <td class="n">${fmt(p.segundaFD, 4)}</td><td class="n">${fmt(p.segundaSpline, 4)}</td><td class="n">${fmt(p.curvatura, 4)}</td><td class="n">${fmt(num(p.radioCurvatura), 3)}</td></tr>`).join("")
      : `<tr><td colspan="8">El perfil es monótono: no hay puntos críticos interiores.</td></tr>`) +
    `<tr><td colspan="8" class="nota">Error máx. |r′<sub>DF</sub> − r′<sub>spline</sub>| en toda la malla: ${fmtE(res.errorMaxDerivada)}</td></tr>`;
}

function pintarVolumen(res, u, reglaSel) {
  // Superficie de revolución: x = r cosθ, y = r sinθ, z
  const pasos = Math.max(1, Math.floor(res.mallaZ.length / 140));
  const zs = res.mallaZ.filter((_, i) => i % pasos === 0), rs = res.spline.filter((_, i) => i % pasos === 0);
  const th = Array.from({ length: 61 }, (_, j) => (2 * Math.PI * j) / 60);
  const X = zs.map((_, i) => th.map((t) => Math.max(rs[i], 0) * Math.cos(t)));
  const Y = zs.map((_, i) => th.map((t) => Math.max(rs[i], 0) * Math.sin(t)));
  const Z = zs.map((z) => th.map(() => z));
  const C = zs.map((_, i) => th.map(() => rs[i]));
  const rmax = Math.max(...rs), zmax = zs[zs.length - 1];
  Plotly.react("g3d", [{
    type: "surface", x: X, y: Y, z: Z, surfacecolor: C, showscale: false,
    colorscale: [[0, "#1e1b4b"], [0.45, "#6d28d9"], [0.75, "#22d3ee"], [1, "#e0fbff"]],
    lighting: { ambient: 0.55, diffuse: 0.8, specular: 0.35, roughness: 0.4 }, lightposition: { x: 100, y: 200, z: 300 },
    hovertemplate: `z = %{z:.2f} ${u}<extra></extra>`,
  }], baseLayout({
    title: { text: "Sólido de revolución (spline) · arrastra para girar", x: 0.02 },
    margin: { l: 0, r: 0, t: 46, b: 0 },
    scene: {
      aspectmode: "manual", aspectratio: { x: (2 * rmax) / zmax * 1.6, y: (2 * rmax) / zmax * 1.6, z: 1.6 },
      xaxis: { visible: false }, yaxis: { visible: false }, zaxis: { title: `z (${u})`, gridcolor: "rgba(148,163,184,.2)" },
      camera: { eye: { x: 1.6, y: 1.2, z: 0.5 } }, bgcolor: "rgba(0,0,0,0)",
    },
  }), cfg);

  const etiquetas = res.volumenes.map((v) => `${v.interpolante.startsWith("Spline") ? "Spline" : "Polinomio"} · ${v.regla}`);
  Plotly.react("gBarras", [
    { type: "bar", x: etiquetas, y: res.volumenes.map((v) => v.volumen), text: res.volumenes.map((v) => fmt(v.errorRelativoPct, 3) + " %"),
      textposition: "outside", marker: { color: res.volumenes.map((v) => (v.interpolante.startsWith("Spline") ? COL.spl : COL.lag)), opacity: 0.85 },
      hovertemplate: `%{x}<br>V = %{y:.3f} ${u}³<br>error = %{text}<extra></extra>`, name: "Volumen" },
  ], baseLayout({
    title: { text: "Volumen por método (etiqueta = error relativo %)", x: 0.02 },
    xaxis: eje("", { tickangle: -25 }), yaxis: eje(`V (${u}³)`, { range: [Math.min(...res.volumenes.map((v) => v.volumen), res.volumenReferencia) * 0.9, Math.max(...res.volumenes.map((v) => v.volumen), res.volumenReferencia) * 1.06] }),
    margin: { l: 60, r: 20, t: 46, b: 110 }, showlegend: false,
    shapes: [{ type: "line", xref: "paper", x0: 0, x1: 1, y0: res.volumenReferencia, y1: res.volumenReferencia, line: { color: COL.ok, dash: "dash", width: 2 } }],
    annotations: [{ xref: "paper", x: 1, y: res.volumenReferencia, yanchor: "bottom", xanchor: "right", text: "Referencia", showarrow: false, font: { color: COL.ok } }],
  }), cfg);

  $("tVol").innerHTML = `<tr><th>Interpolante</th><th>Regla</th><th>n</th><th>h (${u})</th><th>Volumen (${u}³)</th><th>Error relativo %</th><th>Error de truncamiento estimado (Richardson)</th></tr>` +
    res.volumenes.map((v) => `<tr class="${v.interpolante.startsWith("Spline") && v.regla === reglaSel ? "destacada" : ""}">
      <td><span class="etq ${v.interpolante.startsWith("Spline") ? "spl" : "lag"}">${v.interpolante}</span></td><td>${v.regla}</td>
      <td class="n">${v.n}</td><td class="n">${fmt(v.h, 4)}</td><td class="n">${fmt(v.volumen, 4)}</td>
      <td class="n">${fmtPct(v.errorRelativoPct)}</td><td class="n">${fmtE(v.estimacionRichardson)} ${u}³</td></tr>`).join("") +
    `<tr><td colspan="4">Directo sobre los nodos (trapecio no uniforme, sin interpolar)</td><td class="n">${fmt(res.volumenDiscretoDirecto, 4)}</td><td class="n">${fmtPct(res.errorDiscretoDirectoPct)}</td><td></td></tr>`;
}

function pintarErrores(res, u, reglaSel) {
  const c = res.convergencia, limpio = (a) => a.map((v) => (v > 0 ? v : null));
  Plotly.react("gConv", [
    { x: c.map((f) => f.n), y: limpio(c.map((f) => f.errorTrapecio)), name: "Trapecio", mode: "lines+markers", line: { color: COL.new, width: 2.5 } },
    { x: c.map((f) => f.n), y: limpio(c.map((f) => f.errorSimpson13)), name: "Simpson 1/3", mode: "lines+markers", line: { color: COL.spl, width: 2.5 } },
    { x: c.map((f) => f.n), y: limpio(c.map((f) => f.errorSimpson38)), name: "Simpson 3/8", mode: "lines+markers", line: { color: COL.vio, width: 2.5, dash: "dot" } },
  ], baseLayout({
    title: { text: "Error relativo % vs n (escala log-log)", x: 0.02 },
    xaxis: eje("Subintervalos n", { type: "log" }), yaxis: eje("Error relativo %", { type: "log", exponentformat: "power" }),
  }), cfg);

  $("tConv").innerHTML = `<tr><th>n</th><th>h</th><th>Trapecio %</th><th>p</th><th>Simpson 1/3 %</th><th>p</th><th>Simpson 3/8 %</th><th>p</th></tr>` +
    c.map((f) => `<tr><td class="n">${f.n}</td><td class="n">${fmt(f.h, 4)}</td><td class="n">${fmtE(f.errorTrapecio)}</td><td class="n">${fmt(num(f.ordenTrapecio), 2)}</td>
      <td class="n">${fmtE(f.errorSimpson13)}</td><td class="n">${fmt(num(f.ordenSimpson13), 2)}</td><td class="n">${fmtE(f.errorSimpson38)}</td><td class="n">${fmt(num(f.ordenSimpson38), 2)}</td></tr>`).join("");

  const sel = (pre, regla) => res.volumenes.find((v) => v.interpolante.startsWith(pre) && v.regla === regla);
  const filas = [
    ["Valor de referencia", `${fmt(res.volumenReferencia, 4)} ${u}³`, res.descripcionReferencia],
    ["Spline + " + reglaSel, `${fmt(sel("Spline", reglaSel).volumen, 4)} ${u}³`, fmtPct(sel("Spline", reglaSel).errorRelativoPct)],
    ["Polinomio + " + reglaSel, `${fmt(sel("Polinomio", reglaSel).volumen, 4)} ${u}³`, fmtPct(sel("Polinomio", reglaSel).errorRelativoPct)],
    ["Trapecio directo sobre nodos", `${fmt(res.volumenDiscretoDirecto, 4)} ${u}³`, fmtPct(res.errorDiscretoDirectoPct)],
    ["Lagrange vs Newton (máx. diferencia)", `${fmtE(res.diferenciaMaxNewtonLagrange)} ${u}`, "Error de redondeo: son el mismo polinomio"],
    ["Diferencias finitas vs derivada analítica", fmtE(res.errorMaxDerivada), `Error de truncamiento del esquema ${res.esquema.toLowerCase()} con h = ${fmt(res.pasoH, 4)}`],
    ["Área del perfil (2∫r dz, Simpson 1/3)", `${fmt(res.areaPerfil, 3)} ${u}²`, "Área de la silueta proyectada"],
  ];
  if (res.masaEstimada && estado.fuente !== "validacion")
    filas.push(["Masa = ρ·V vs peso USBC (1 587.6 g)", `${fmt(res.masaEstimada, 1)} g`, fmtPct(Math.abs(res.masaEstimada - PESO_USBC_G) / PESO_USBC_G * 100)]);
  $("tResumen").innerHTML = `<tr><th>Concepto</th><th>Valor</th><th>Error relativo / comentario</th></tr>` +
    filas.map((f) => `<tr><td>${f[0]}</td><td class="n">${f[1]}</td><td>${f[2]}</td></tr>`).join("");
}

// ---------- Distribución de tarjetas ----------
// En el modo imagen la columna izquierda es muy larga: los parámetros numéricos y la
// referencia se mueven debajo de los resultados para ocupar el espacio libre.
function acomodarControles(modoImagen) {
  const zona = $("zonaControles"), panel = document.querySelector(".panel");
  const tarjetas = [$("secParametros"), $("secReferencia")];
  if (modoImagen) tarjetas.forEach((t) => zona.appendChild(t));
  else tarjetas.forEach((t) => panel.appendChild(t));
  zona.hidden = !modoImagen;
  $("numDatos").textContent = modoImagen ? "2" : "1";
  if (modoImagen) { $("secParametros").querySelector(".num").textContent = "3"; $("secReferencia").querySelector(".num").textContent = "4"; }
  else { $("secParametros").querySelector(".num").textContent = "2"; $("secReferencia").querySelector(".num").textContent = "3"; }
}

// Ajusta la altura de la tabla de nodos para que la columna izquierda termine
// al mismo nivel que las tarjetas de resultados.

// ---------- Pestañas ----------
document.querySelectorAll(".pestana").forEach((b) => b.addEventListener("click", () => {
  document.querySelectorAll(".pestana").forEach((x) => x.classList.toggle("activo", x === b));
  document.querySelectorAll(".vista").forEach((v) => v.classList.toggle("activo", v.id === "p-" + b.dataset.p));
  estado.pestana = b.dataset.p;
  // Plotly necesita recalcular tamaño cuando la gráfica se vuelve visible
  document.querySelectorAll(`#p-${b.dataset.p} .plot`).forEach((g) => Plotly.Plots.resize(g));
}));

// =====================================================================
//  Inicio
// =====================================================================
(async function iniciar() {
  try {
    const lista = await api("/api/conjuntos");
    lista.forEach((c) => (estado.conjuntos[c.id] = c));
    const p = estado.conjuntos["pino-usbc"];
    const ref = await api("/api/analizar", { z: p.z, r: p.r, subintervalos: 12, pasoDerivada: 0.1, esquema: "Centrada" });
    estado.volumenPino = ref.volumenReferencia;
    cambiarFuente("pino");
  } catch (err) { aviso("No se pudo conectar con el servidor C#: " + err.message); }
})();
