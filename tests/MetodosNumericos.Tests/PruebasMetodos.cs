using MetodosNumericos.Analisis;
using MetodosNumericos.Datos;
using MetodosNumericos.Diferenciacion;
using MetodosNumericos.Errores;
using MetodosNumericos.Integracion;
using MetodosNumericos.Interpolacion;
using MetodosNumericos.Vision;

namespace MetodosNumericos.Tests;

public class PruebasInterpolacion
{
    private static readonly double[] X = [0, 1, 2, 3, 4];

    [Fact]
    public void LagrangeYNewtonReproducenPolinomioExacto()
    {
        // Un polinomio de grado 3 debe reproducirse exactamente con 5 nodos
        Func<double, double> p = x => 2 * x * x * x - x + 1;
        var y = X.Select(p).ToArray();
        var l = new Lagrange(X, y);
        var n = new NewtonDiferenciasDivididas(X, y);
        foreach (var x in new[] { 0.3, 1.7, 2.5, 3.9 })
        {
            Assert.Equal(p(x), l.Evaluar(x), 10);
            Assert.Equal(p(x), n.Evaluar(x), 10);
        }
    }

    [Fact]
    public void NewtonDiferenciasDivididasCoeficientesConocidos()
    {
        // f = x²: f[x0]=0, f[x0,x1]=1, f[x0,x1,x2]=1, resto 0
        var n = new NewtonDiferenciasDivididas([0, 1, 2, 3], [0, 1, 4, 9]);
        Assert.Equal(new[] { 0.0, 1.0, 1.0, 0.0 }, n.Coeficientes.Select(c => Math.Round(c, 12)).ToArray());
    }

    [Fact]
    public void SplinePasaPorNodosYEsNaturalEnExtremos()
    {
        double[] y = [1, 3, 2, 5, 4];
        var s = new SplineCubicoNatural(X, y);
        for (int i = 0; i < X.Length; i++) Assert.Equal(y[i], s.Evaluar(X[i]), 12);
        Assert.Equal(0, s.SegundaDerivada(X[0]), 10);
        Assert.Equal(0, s.SegundaDerivada(X[^1]), 10);
        // Continuidad de S' y S'' en un nodo interior
        Assert.Equal(s.PrimeraDerivada(2 - 1e-9), s.PrimeraDerivada(2 + 1e-9), 6);
        Assert.Equal(s.SegundaDerivada(2 - 1e-9), s.SegundaDerivada(2 + 1e-9), 6);
    }

    [Fact]
    public void RungeElPolinomioOscilaYElSplineNo()
    {
        // Función de Runge 1/(1+25x²) con 15 nodos equiespaciados en [-1, 1]
        int n = 15;
        var x = Enumerable.Range(0, n).Select(i => -1 + 2.0 * i / (n - 1)).ToArray();
        Func<double, double> f = t => 1 / (1 + 25 * t * t);
        var y = x.Select(f).ToArray();
        var l = new Lagrange(x, y);
        var s = new SplineCubicoNatural(x, y);
        double errL = 0, errS = 0;
        for (int i = 0; i <= 1000; i++)
        {
            double t = -1 + 2.0 * i / 1000;
            errL = Math.Max(errL, Math.Abs(l.Evaluar(t) - f(t)));
            errS = Math.Max(errS, Math.Abs(s.Evaluar(t) - f(t)));
        }
        Assert.True(errL > 1.0, $"Lagrange debería oscilar (error {errL})");
        Assert.True(errS < 0.05, $"El spline no debería oscilar (error {errS})");
    }

    [Fact]
    public void NodosRepetidosLanzanExcepcion()
        => Assert.Throws<ArgumentException>(() => new Lagrange([0, 1, 1], [0, 1, 2]));
}

public class PruebasDiferenciacion
{
    [Fact]
    public void OrdenesDeError()
    {
        Func<double, double> f = Math.Sin;
        double x = 1.0, exacta = Math.Cos(1.0);
        double eAd1 = Math.Abs(DiferenciasFinitas.PrimeraDerivada(f, x, 0.01, EsquemaDiferencia.Adelante) - exacta);
        double eAd2 = Math.Abs(DiferenciasFinitas.PrimeraDerivada(f, x, 0.005, EsquemaDiferencia.Adelante) - exacta);
        double eCe1 = Math.Abs(DiferenciasFinitas.PrimeraDerivada(f, x, 0.01, EsquemaDiferencia.Centrada) - exacta);
        double eCe2 = Math.Abs(DiferenciasFinitas.PrimeraDerivada(f, x, 0.005, EsquemaDiferencia.Centrada) - exacta);
        Assert.InRange(AnalisisError.OrdenObservado(eAd1, eAd2), 0.9, 1.1);   // O(h)
        Assert.InRange(AnalisisError.OrdenObservado(eCe1, eCe2), 1.9, 2.1);   // O(h²)
        Assert.Equal(-Math.Sin(1.0), DiferenciasFinitas.SegundaDerivada(f, x, 1e-3), 5);
    }

    [Fact]
    public void DerivadaDiscretaDeParabola()
    {
        // y = x² en malla h = 0.5 → las fórmulas O(h²) son exactas para parábolas
        double h = 0.5;
        var y = Enumerable.Range(0, 9).Select(i => Math.Pow(i * h, 2)).ToArray();
        var d = DiferenciasFinitas.PrimeraDerivadaDiscreta(y, h, EsquemaDiferencia.Centrada);
        for (int i = 0; i < y.Length; i++) Assert.Equal(2 * i * h, d[i], 10);
        var d2 = DiferenciasFinitas.SegundaDerivadaDiscreta(y, h);
        Assert.All(d2, v => Assert.Equal(2.0, v, 10));
    }

    [Fact]
    public void CurvaturaDeCirculo()
    {
        // Circunferencia de radio 2 en su punto más alto: y' = 0, y'' = −1/2 → κ = 1/2
        Assert.Equal(0.5, DiferenciasFinitas.Curvatura(0, -0.5), 12);
    }
}

public class PruebasIntegracion
{
    [Fact]
    public void ReglasExactasSegunGrado()
    {
        // Trapecio exacto para rectas; Simpson exacto hasta cúbicas
        Assert.Equal(4.0, IntegracionNumerica.Trapecio(x => 2 * x, 0, 2, 3), 12);
        Assert.Equal(4.0, IntegracionNumerica.Simpson13(x => x * x * x, 0, 2, 2), 12);
        Assert.Equal(4.0, IntegracionNumerica.Simpson38(x => x * x * x, 0, 2, 3), 12);
    }

    [Fact]
    public void OrdenesDeConvergencia()
    {
        double exacta = 2.0; // ∫_0^π sen x dx
        double t1 = Math.Abs(IntegracionNumerica.Trapecio(Math.Sin, 0, Math.PI, 16) - exacta);
        double t2 = Math.Abs(IntegracionNumerica.Trapecio(Math.Sin, 0, Math.PI, 32) - exacta);
        double s1 = Math.Abs(IntegracionNumerica.Simpson13(Math.Sin, 0, Math.PI, 16) - exacta);
        double s2 = Math.Abs(IntegracionNumerica.Simpson13(Math.Sin, 0, Math.PI, 32) - exacta);
        double e1 = Math.Abs(IntegracionNumerica.Simpson38(Math.Sin, 0, Math.PI, 15) - exacta);
        double e2 = Math.Abs(IntegracionNumerica.Simpson38(Math.Sin, 0, Math.PI, 30) - exacta);
        Assert.InRange(AnalisisError.OrdenObservado(t1, t2), 1.95, 2.05);
        Assert.InRange(AnalisisError.OrdenObservado(s1, s2), 3.9, 4.1);
        Assert.InRange(AnalisisError.OrdenObservado(e1, e2), 3.9, 4.1);
    }

    [Fact]
    public void VolumenDeCilindroYCono()
    {
        // Cilindro r = 3, H = 5 → 45π ;  cono r = z, H = 3 → 9π
        Assert.Equal(45 * Math.PI, IntegracionNumerica.VolumenRevolucion(_ => 3, 0, 5, 4, ReglaIntegracion.Trapecio), 9);
        Assert.Equal(9 * Math.PI, IntegracionNumerica.VolumenRevolucion(z => z, 0, 3, 6, ReglaIntegracion.Simpson13), 9);
    }

    [Fact]
    public void NInvalidoLanzaExcepcion()
    {
        Assert.Throws<ArgumentException>(() => IntegracionNumerica.Simpson13(Math.Sin, 0, 1, 3));
        Assert.Throws<ArgumentException>(() => IntegracionNumerica.Simpson38(Math.Sin, 0, 1, 4));
        Assert.Equal(6, IntegracionNumerica.AjustarN(5, ReglaIntegracion.Simpson13));
        Assert.Equal(6, IntegracionNumerica.AjustarN(4, ReglaIntegracion.Simpson38));
    }
}

public class PruebasAnalisisYVision
{
    [Fact]
    public void ValidacionAnaliticaVolumen()
    {
        var d = ConjuntosDatos.Validacion(25);
        var res = AnalizadorPerfil.Analizar(d.Z, d.R, new OpcionesAnalisis
        {
            Subintervalos = 48, VolumenReferencia = d.VolumenReferencia
        });
        var spline = res.Volumenes.Single(v => v.Interpolante.StartsWith("Spline") && v.Regla == "Simpson 1/3");
        Assert.True(spline.ErrorRelativoPct < 0.5, $"Error {spline.ErrorRelativoPct}%");
    }

    [Fact]
    public void PinoBolicheVolumenCoherente()
    {
        var d = ConjuntosDatos.PinoBoliche();
        var res = AnalizadorPerfil.Analizar(d.Z, d.R, new OpcionesAnalisis { Subintervalos = 30 });
        // ≈ 126.6 in³ ≈ 2075 cm³ ; dos puntos críticos (panza y cuello)
        Assert.InRange(res.VolumenReferencia, 2000, 2150);
        Assert.Contains(res.PuntosCriticos, p => p.Tipo.StartsWith("Máximo"));
        Assert.Contains(res.PuntosCriticos, p => p.Tipo.StartsWith("Mínimo"));
        Assert.True(res.DiferenciaMaxNewtonLagrange < 1e-6);
    }

    [Fact]
    public void ExtraeContornoDeSiluetaSintetica()
    {
        // Imagen de prueba: rectángulo negro de 20 px de ancho y 80 px de alto sobre fondo blanco
        int w = 60, h = 100;
        var g = Enumerable.Repeat((byte)255, w * h).ToArray();
        for (int y = 10; y < 90; y++) for (int x = 20; x < 40; x++) g[y * w + x] = 0;
        var p = ExtractorContorno.Extraer(g, w, h, alturaReal: 8.0);
        Assert.True(p.ObjetoOscuro);
        Assert.Equal(10, p.FilaSuperior);
        Assert.Equal(89, p.FilaInferior);
        Assert.Equal(0.1, p.EscalaPorPixel, 9);
        Assert.All(p.R, r => Assert.Equal(1.0, r, 9)); // 20 px / 2 × 0.1
        Assert.Equal(29.5, p.EjeX, 9);
    }

    [Fact]
    public void OtsuSeparaDosNiveles()
    {
        var g = new byte[200];
        for (int i = 0; i < 100; i++) g[i] = 30;
        for (int i = 100; i < 200; i++) g[i] = 220;
        int t = ExtractorContorno.UmbralOtsu(g);
        Assert.InRange(t, 30, 219);
    }
}
