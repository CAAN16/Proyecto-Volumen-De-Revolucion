using MetodosNumericos.Diferenciacion;
using MetodosNumericos.Errores;
using MetodosNumericos.Integracion;
using MetodosNumericos.Interpolacion;

namespace MetodosNumericos.Analisis;

/// <summary>Parámetros que el usuario puede modificar en vivo desde la interfaz.</summary>
public sealed class OpcionesAnalisis
{
    /// <summary>Número de subintervalos n para las reglas de integración.</summary>
    public int Subintervalos { get; set; } = 12;
    /// <summary>Paso h para las diferencias finitas (en unidades de z).</summary>
    public double PasoDerivada { get; set; } = 0.1;
    /// <summary>Esquema de diferencias finitas para r'(z).</summary>
    public EsquemaDiferencia Esquema { get; set; } = EsquemaDiferencia.Centrada;
    /// <summary>Volumen de referencia externo (medido o teórico). null = usar el valor convergido.</summary>
    public double? VolumenReferencia { get; set; }
    public string? DescripcionReferencia { get; set; }
    /// <summary>Densidad del material (g/cm³) para estimar la masa. Opcional.</summary>
    public double? Densidad { get; set; }
    /// <summary>Puntos de la malla fina usada para graficar.</summary>
    public int PuntosGrafica { get; set; } = 400;
}

public sealed record FilaVolumen(string Interpolante, string Regla, int N, double H, double Volumen,
    double ErrorRelativoPct, double? EstimacionRichardson);

public sealed record FilaConvergencia(int N, double H, double ErrorTrapecio, double ErrorSimpson13,
    double ErrorSimpson38, double OrdenTrapecio, double OrdenSimpson13, double OrdenSimpson38);

public sealed record PuntoCritico(string Tipo, double Z, double R, double DerivadaFD, double DerivadaSpline,
    double SegundaFD, double SegundaSpline, double Curvatura, double RadioCurvatura, double ErrorDerivadaPct);

public sealed class ResultadoAnalisis
{
    public double[] NodosZ { get; init; } = [];
    public double[] NodosR { get; init; } = [];
    public int GradoPolinomio { get; init; }

    // Curvas reconstruidas (Unidad 5)
    public double[] MallaZ { get; init; } = [];
    public double[] Lagrange { get; init; } = [];
    public double[] Newton { get; init; } = [];
    public double[] Spline { get; init; } = [];
    public double DiferenciaMaxNewtonLagrange { get; init; }
    public double OscilacionMaxRunge { get; init; }
    public double ZOscilacionMax { get; init; }
    public double SobrepasoMaxPolinomio { get; init; }
    public double RmsePolinomioVsSpline { get; init; }
    public double[] CoeficientesNewton { get; init; } = [];

    // Derivadas (Unidad 4)
    public string Esquema { get; init; } = "";
    public double PasoH { get; init; }
    public double[] DerivZ { get; init; } = [];
    public double[] DerivFD { get; init; } = [];
    public double[] DerivSpline { get; init; } = [];
    public double[] SegundaFD { get; init; } = [];
    public double[] Curvatura { get; init; } = [];
    public double ErrorMaxDerivada { get; init; }
    public List<PuntoCritico> PuntosCriticos { get; init; } = [];

    // Volúmenes (Unidad 4)
    public double VolumenReferencia { get; init; }
    public string DescripcionReferencia { get; init; } = "";
    public double VolumenDiscretoDirecto { get; init; }
    public double ErrorDiscretoDirectoPct { get; init; }
    public List<FilaVolumen> Volumenes { get; init; } = [];
    public List<FilaConvergencia> Convergencia { get; init; } = [];
    public double? MasaEstimada { get; init; }
    public double AreaPerfil { get; init; }
}

/// <summary>
/// Orquesta el flujo matemático completo del prototipo:
///   nodos discretos → interpolación (Lagrange, Newton, spline) → derivadas por
///   diferencias finitas y curvatura → volumen de revolución con Trapecio,
///   Simpson 1/3 y Simpson 3/8 → análisis de error relativo y convergencia.
/// </summary>
public static class AnalizadorPerfil
{
    public static ResultadoAnalisis Analizar(double[] z, double[] r, OpcionesAnalisis op)
    {
        // Ordenar los nodos por z por si el usuario los editó desordenados
        var orden = Enumerable.Range(0, z.Length).OrderBy(i => z[i]).ToArray();
        z = orden.Select(i => z[i]).ToArray();
        r = orden.Select(i => r[i]).ToArray();

        var lagrange = new Lagrange(z, r);
        var newton = new NewtonDiferenciasDivididas(z, r);
        var spline = new SplineCubicoNatural(z, r);
        double a = z[0], b = z[^1];

        // ---------- 1. Reconstrucción continua y fenómeno de Runge ----------
        int m = Math.Clamp(op.PuntosGrafica, 50, 2000);
        var malla = new double[m]; var vl = new double[m]; var vn = new double[m]; var vs = new double[m];
        double difNL = 0, osc = 0, zOsc = a;
        double rMin = r.Min(), rMax = r.Max(), sobrepaso = 0;
        for (int i = 0; i < m; i++)
        {
            double x = a + (b - a) * i / (m - 1);
            malla[i] = x; vl[i] = lagrange.Evaluar(x); vn[i] = newton.Evaluar(x); vs[i] = spline.Evaluar(x);
            difNL = Math.Max(difNL, Math.Abs(vl[i] - vn[i]));
            double d = Math.Abs(vl[i] - vs[i]);
            if (d > osc) { osc = d; zOsc = x; }
            sobrepaso = Math.Max(sobrepaso, Math.Max(vl[i] - rMax, rMin - vl[i]));
        }

        // ---------- 2. Diferenciación numérica ----------
        double h = op.PasoDerivada;
        if (!(h > 0)) h = (b - a) / 100;
        h = Math.Min(h, (b - a) / 10);
        int nd = (int)Math.Round((b - a) / h);
        h = (b - a) / nd; // h exacto que divide [a, b]
        var zd = new double[nd + 1]; var yd = new double[nd + 1];
        for (int i = 0; i <= nd; i++) { zd[i] = a + i * h; yd[i] = spline.Evaluar(zd[i]); }
        var d1 = DiferenciasFinitas.PrimeraDerivadaDiscreta(yd, h, op.Esquema);
        var d2 = DiferenciasFinitas.SegundaDerivadaDiscreta(yd, h);
        var d1s = zd.Select(spline.PrimeraDerivada).ToArray();
        var kappa = new double[nd + 1];
        double errDer = 0;
        for (int i = 0; i <= nd; i++)
        {
            kappa[i] = DiferenciasFinitas.Curvatura(d1[i], d2[i]);
            errDer = Math.Max(errDer, Math.Abs(d1[i] - d1s[i]));
        }

        // Puntos críticos: donde r'(z) cambia de signo (máximos = "panza", mínimos = "cuello")
        var criticos = new List<PuntoCritico>();
        for (int i = 1; i < nd - 1; i++)
        {
            if (Math.Sign(d1[i]) == Math.Sign(d1[i + 1]) || d1[i] == 0 && d1[i + 1] == 0) continue;
            // refinamiento lineal del cruce por cero
            double t = d1[i] / (d1[i] - d1[i + 1]);
            double zc = zd[i] + t * h;
            double rc = spline.Evaluar(zc);
            double dfd = DiferenciasFinitas.PrimeraDerivada(spline.Evaluar, zc, h, op.Esquema);
            double d2fd = DiferenciasFinitas.SegundaDerivada(spline.Evaluar, zc, h);
            double ds = spline.PrimeraDerivada(zc), d2s = spline.SegundaDerivada(zc);
            double k = DiferenciasFinitas.Curvatura(dfd, d2fd);
            criticos.Add(new PuntoCritico(d1[i] > 0 ? "Máximo (diámetro mayor)" : "Mínimo (cuello)",
                zc, rc, dfd, ds, d2fd, d2s, k, k > 0 ? 1 / k : double.PositiveInfinity,
                Math.Abs(d2s) > 1e-12 ? Math.Abs(d2fd - d2s) / Math.Abs(d2s) * 100 : 0));
        }

        // ---------- 3. Integración numérica: volumen de revolución ----------
        // Referencia: externa si existe; si no, spline + Simpson 1/3 con n muy grande (valor convergido).
        double vConvergido = IntegracionNumerica.VolumenRevolucion(spline.Evaluar, a, b, 20000, ReglaIntegracion.Simpson13);
        double vRef = op.VolumenReferencia ?? vConvergido;
        string descRef = op.VolumenReferencia.HasValue
            ? (op.DescripcionReferencia ?? "Valor de referencia proporcionado")
            : "Spline + Simpson 1/3 con n = 20 000 (valor convergido)";

        // Volumen directo con los nodos discretos (sin interpolar): trapecio no uniforme sobre π r²
        double vDirecto = Math.PI * IntegracionNumerica.TrapecioDiscreto(z, r.Select(v => v * v).ToArray());

        var tabla = new List<FilaVolumen>();
        var interpolantes = new (string nombre, Func<double, double> f)[]
        {
            ($"Polinomio Lagrange/Newton (grado {z.Length - 1})", lagrange.Evaluar),
            ("Spline cúbico natural", spline.Evaluar)
        };
        foreach (var (nombre, f) in interpolantes)
            foreach (ReglaIntegracion regla in Enum.GetValues<ReglaIntegracion>())
            {
                int n = IntegracionNumerica.AjustarN(op.Subintervalos, regla);
                double v = IntegracionNumerica.VolumenRevolucion(f, a, b, n, regla);
                // Estimación de Richardson del error de truncamiento: (V_2n − V_n)/(2^p − 1)
                double v2 = IntegracionNumerica.VolumenRevolucion(f, a, b, 2 * n, regla);
                int p = regla == ReglaIntegracion.Trapecio ? 2 : 4;
                double rich = Math.Abs(v2 - v) / (Math.Pow(2, p) - 1);
                tabla.Add(new FilaVolumen(nombre, NombreRegla(regla), n, (b - a) / n, v,
                    AnalisisError.RelativoPorcentual(v, vRef), rich));
            }

        // ---------- 4. Convergencia (error de truncamiento vs n) sobre el spline ----------
        // Se compara contra el valor convergido del MISMO integrando, así el error que se
        // mide es sólo el de la regla de integración (truncamiento) y se observa su orden.
        var conv = new List<FilaConvergencia>();
        double eT0 = double.NaN, eS0 = double.NaN, e8 = double.NaN;
        foreach (int n in new[] { 6, 12, 24, 48, 96, 192, 384, 768 })
        {
            double eT = AnalisisError.RelativoPorcentual(IntegracionNumerica.VolumenRevolucion(spline.Evaluar, a, b, n, ReglaIntegracion.Trapecio), vConvergido);
            double eS = AnalisisError.RelativoPorcentual(IntegracionNumerica.VolumenRevolucion(spline.Evaluar, a, b, n, ReglaIntegracion.Simpson13), vConvergido);
            double e3 = AnalisisError.RelativoPorcentual(IntegracionNumerica.VolumenRevolucion(spline.Evaluar, a, b, n, ReglaIntegracion.Simpson38), vConvergido);
            conv.Add(new FilaConvergencia(n, (b - a) / n, eT, eS, e3,
                AnalisisError.OrdenObservado(eT0, eT), AnalisisError.OrdenObservado(eS0, eS), AnalisisError.OrdenObservado(e8, e3)));
            eT0 = eT; eS0 = eS; e8 = e3;
        }

        int nPerfil = IntegracionNumerica.AjustarN(Math.Max(op.Subintervalos, 2), ReglaIntegracion.Simpson13);
        double area = 2 * IntegracionNumerica.Simpson13(spline.Evaluar, a, b, nPerfil);

        return new ResultadoAnalisis
        {
            NodosZ = z, NodosR = r, GradoPolinomio = z.Length - 1,
            MallaZ = malla, Lagrange = vl, Newton = vn, Spline = vs,
            DiferenciaMaxNewtonLagrange = difNL, OscilacionMaxRunge = osc, ZOscilacionMax = zOsc,
            SobrepasoMaxPolinomio = Math.Max(0, sobrepaso),
            RmsePolinomioVsSpline = AnalisisError.Rmse(vl, vs),
            CoeficientesNewton = newton.Coeficientes,
            Esquema = op.Esquema.ToString(), PasoH = h,
            DerivZ = zd, DerivFD = d1, DerivSpline = d1s, SegundaFD = d2, Curvatura = kappa,
            ErrorMaxDerivada = errDer, PuntosCriticos = criticos,
            VolumenReferencia = vRef, DescripcionReferencia = descRef,
            VolumenDiscretoDirecto = vDirecto, ErrorDiscretoDirectoPct = AnalisisError.RelativoPorcentual(vDirecto, vRef),
            Volumenes = tabla, Convergencia = conv,
            MasaEstimada = op.Densidad.HasValue ? op.Densidad * vConvergido : null,
            AreaPerfil = area
        };
    }

    public static string NombreRegla(ReglaIntegracion r) => r switch
    {
        ReglaIntegracion.Trapecio => "Trapecio compuesto",
        ReglaIntegracion.Simpson13 => "Simpson 1/3",
        _ => "Simpson 3/8"
    };
}
