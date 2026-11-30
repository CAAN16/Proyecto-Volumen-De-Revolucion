namespace MetodosNumericos.Vision;

/// <summary>Resultado de extraer el perfil de un objeto de revolución a partir de una imagen.</summary>
public sealed class PerfilExtraido
{
    /// <summary>Umbral de Otsu calculado (0–255).</summary>
    public int Umbral { get; init; }
    /// <summary>true si el objeto es más oscuro que el fondo.</summary>
    public bool ObjetoOscuro { get; init; }
    /// <summary>Fila superior e inferior del objeto (px).</summary>
    public int FilaSuperior { get; init; }
    public int FilaInferior { get; init; }
    /// <summary>Columna del eje de simetría estimado (px).</summary>
    public double EjeX { get; init; }
    /// <summary>Escala de conversión (unidades reales por píxel).</summary>
    public double EscalaPorPixel { get; init; }
    /// <summary>Contorno izquierdo y derecho por fila (px), para dibujarlo sobre la imagen.</summary>
    public int[] Filas { get; init; } = [];
    public int[] Izquierda { get; init; } = [];
    public int[] Derecha { get; init; } = [];
    /// <summary>Perfil completo en unidades reales: altura z desde la base y radio r.</summary>
    public double[] Z { get; init; } = [];
    public double[] R { get; init; } = [];
    /// <summary>Número de píxeles del objeto (componente conexa más grande).</summary>
    public int PixelesObjeto { get; init; }
}

/// <summary>
/// Visión artificial básica programada desde cero (sin OpenCV):
///  1. Escala de grises (luminancia ITU-R BT.601).
///  2. Umbralización automática por el método de Otsu.
///  3. Polaridad: el fondo es la clase que domina en el borde de la imagen.
///  4. Componente conexa más grande (BFS, vecindad 4) para eliminar ruido.
///  5. Relleno de huecos por fila (brillos, etiquetas) entre el borde izquierdo y derecho.
///  6. Por cada fila: borde izquierdo/derecho → radio = (der − izq + 1) / 2.
///  7. Conversión píxel → unidad real con una dimensión conocida (altura real).
/// El objeto debe estar de pie (eje de revolución vertical) sobre fondo uniforme.
/// </summary>
public static class ExtractorContorno
{
    /// <summary>
    /// Convierte una imagen RGBA (4 bytes por píxel, como la entrega un canvas HTML)
    /// a escala de grises con Y = 0.299 R + 0.587 G + 0.114 B.
    /// Los píxeles transparentes se consideran blancos (fondo).
    /// </summary>
    public static byte[] EscalaGrises(byte[] rgba, int ancho, int alto)
    {
        if (rgba.Length != ancho * alto * 4) throw new ArgumentException("Tamaño RGBA inválido.");
        var g = new byte[ancho * alto];
        for (int i = 0, p = 0; i < g.Length; i++, p += 4)
        {
            double a = rgba[p + 3] / 255.0;
            double y = 0.299 * rgba[p] + 0.587 * rgba[p + 1] + 0.114 * rgba[p + 2];
            g[i] = (byte)Math.Clamp(Math.Round(y * a + 255 * (1 - a)), 0, 255);
        }
        return g;
    }

    /// <summary>
    /// Umbral de Otsu: elige t que maximiza la varianza entre clases
    ///   σ_B²(t) = ω_0(t) ω_1(t) [μ_0(t) − μ_1(t)]²
    /// usando el histograma de 256 niveles.
    /// </summary>
    public static int UmbralOtsu(byte[] gris)
    {
        var hist = new long[256];
        foreach (var v in gris) hist[v]++;
        long total = gris.Length;
        double sumaTotal = 0;
        for (int i = 0; i < 256; i++) sumaTotal += i * (double)hist[i];

        double sumaFondo = 0, mejorVar = -1;
        long pesoFondo = 0;
        int mejorT = 127;
        for (int t = 0; t < 256; t++)
        {
            pesoFondo += hist[t];
            if (pesoFondo == 0) continue;
            long pesoFrente = total - pesoFondo;
            if (pesoFrente == 0) break;
            sumaFondo += t * (double)hist[t];
            double m0 = sumaFondo / pesoFondo;
            double m1 = (sumaTotal - sumaFondo) / pesoFrente;
            double varEntre = (double)pesoFondo * pesoFrente * (m0 - m1) * (m0 - m1);
            if (varEntre > mejorVar) { mejorVar = varEntre; mejorT = t; }
        }
        return mejorT;
    }

    /// <summary>
    /// Extrae el perfil de revolución.
    /// </summary>
    /// <param name="gris">Imagen en escala de grises (fila por fila).</param>
    /// <param name="alturaReal">Altura real conocida del objeto (p. ej. 38.1 cm) para la escala.</param>
    /// <param name="umbralManual">Umbral manual opcional (0–255); null = Otsu.</param>
    public static PerfilExtraido Extraer(byte[] gris, int ancho, int alto, double alturaReal, int? umbralManual = null)
    {
        if (gris.Length != ancho * alto) throw new ArgumentException("Tamaño de imagen inválido.");
        if (alturaReal <= 0) throw new ArgumentException("La altura real debe ser positiva.");

        int t = umbralManual ?? UmbralOtsu(gris);

        // --- Polaridad: la clase mayoritaria en el borde es el fondo ---
        long oscurosBorde = 0, borde = 0;
        for (int x = 0; x < ancho; x++) { Contar(x, 0); Contar(x, alto - 1); }
        for (int y = 0; y < alto; y++) { Contar(0, y); Contar(ancho - 1, y); }
        void Contar(int x, int y) { borde++; if (gris[y * ancho + x] <= t) oscurosBorde++; }
        bool objetoOscuro = oscurosBorde * 2 < borde;

        var mascara = new bool[ancho * alto];
        for (int i = 0; i < mascara.Length; i++)
            mascara[i] = objetoOscuro ? gris[i] <= t : gris[i] > t;

        // --- Componente conexa más grande (BFS) ---
        var etiqueta = new int[ancho * alto];
        int mejorEtiqueta = 0, mejorTam = 0, actual = 0;
        var cola = new int[ancho * alto];
        for (int inicio = 0; inicio < mascara.Length; inicio++)
        {
            if (!mascara[inicio] || etiqueta[inicio] != 0) continue;
            actual++;
            int cab = 0, fin = 0, tam = 0;
            cola[fin++] = inicio; etiqueta[inicio] = actual;
            while (cab < fin)
            {
                int p = cola[cab++]; tam++;
                int px = p % ancho, py = p / ancho;
                if (px > 0) Visitar(p - 1);
                if (px < ancho - 1) Visitar(p + 1);
                if (py > 0) Visitar(p - ancho);
                if (py < alto - 1) Visitar(p + ancho);
            }
            if (tam > mejorTam) { mejorTam = tam; mejorEtiqueta = actual; }

            void Visitar(int q)
            {
                if (mascara[q] && etiqueta[q] == 0) { etiqueta[q] = actual; cola[fin++] = q; }
            }
        }
        if (mejorTam == 0) throw new InvalidOperationException("No se detectó ningún objeto en la imagen.");

        // --- Bordes izquierdo/derecho por fila ---
        var filas = new List<int>(); var izq = new List<int>(); var der = new List<int>();
        for (int y = 0; y < alto; y++)
        {
            int l = -1, r = -1;
            for (int x = 0; x < ancho; x++)
                if (etiqueta[y * ancho + x] == mejorEtiqueta) { if (l < 0) l = x; r = x; }
            if (l >= 0) { filas.Add(y); izq.Add(l); der.Add(r); }
        }
        int sup = filas[0], inf = filas[^1];
        int altoPx = inf - sup + 1;
        if (altoPx < 10) throw new InvalidOperationException("El objeto detectado es demasiado pequeño.");

        // Eje de simetría: mediana de los puntos medios (robusta ante ruido)
        var medios = new double[filas.Count];
        for (int i = 0; i < medios.Length; i++) medios[i] = (izq[i] + der[i]) / 2.0;
        Array.Sort(medios);
        double eje = medios[medios.Length / 2];

        // --- Conversión a unidades reales (z se mide desde la base hacia arriba) ---
        double escala = alturaReal / altoPx;
        int m = filas.Count;
        var z = new double[m]; var rr = new double[m];
        for (int k = 0; k < m; k++)
        {
            int idx = m - 1 - k;                 // de la base (abajo) hacia la punta (arriba)
            z[k] = (inf - filas[idx] + 0.5) * escala;
            rr[k] = (der[idx] - izq[idx] + 1) / 2.0 * escala;
        }

        return new PerfilExtraido
        {
            Umbral = t,
            ObjetoOscuro = objetoOscuro,
            FilaSuperior = sup,
            FilaInferior = inf,
            EjeX = eje,
            EscalaPorPixel = escala,
            Filas = filas.ToArray(),
            Izquierda = izq.ToArray(),
            Derecha = der.ToArray(),
            Z = z,
            R = rr,
            PixelesObjeto = mejorTam
        };
    }

    /// <summary>
    /// Toma n nodos equiespaciados en altura a partir del perfil denso
    /// (interpolación lineal entre filas) y agrega los extremos z = 0 y z = H.
    /// Esos nodos discretos son la entrada de los métodos de interpolación.
    /// </summary>
    public static (double[] z, double[] r) MuestrearNodos(double[] zPerfil, double[] rPerfil, int nodos, double alturaTotal)
    {
        if (nodos < 3) throw new ArgumentException("Se requieren al menos 3 nodos.");
        var zs = new double[nodos]; var rs = new double[nodos];
        for (int i = 0; i < nodos; i++)
        {
            double zi = alturaTotal * i / (nodos - 1);
            zs[i] = zi;
            rs[i] = InterpolarLineal(zPerfil, rPerfil, zi);
        }
        return (zs, rs);
    }

    private static double InterpolarLineal(double[] x, double[] y, double xi)
    {
        if (xi <= x[0]) return y[0];
        if (xi >= x[^1]) return y[^1];
        int lo = 0, hi = x.Length - 1;
        while (hi - lo > 1) { int mid = (lo + hi) / 2; if (x[mid] <= xi) lo = mid; else hi = mid; }
        double t = (xi - x[lo]) / (x[hi] - x[lo]);
        return y[lo] + t * (y[hi] - y[lo]);
    }
}
