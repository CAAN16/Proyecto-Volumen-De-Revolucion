namespace MetodosNumericos.Interpolacion;

/// <summary>
/// Interpolación segmentada con spline cúbico natural.
///
/// En cada tramo [x_i, x_{i+1}] se usa un polinomio cúbico
///   S_i(x) = a_i + b_i (x−x_i) + c_i (x−x_i)² + d_i (x−x_i)³
/// imponiendo continuidad de S, S' y S'' en los nodos interiores y la
/// condición "natural" S''(x_0) = S''(x_n) = 0.
///
/// Esto produce un sistema tridiagonal para los c_i:
///   h_{i−1} c_{i−1} + 2(h_{i−1}+h_i) c_i + h_i c_{i+1}
///        = 3[(a_{i+1}−a_i)/h_i − (a_i−a_{i−1})/h_{i−1}]
/// que se resuelve con el algoritmo de Thomas (eliminación gaussiana
/// especializada, O(n)). Como el grado no crece con el número de nodos,
/// el spline NO presenta el fenómeno de Runge.
/// </summary>
public sealed class SplineCubicoNatural : IInterpolador
{
    private readonly double[] _x;
    public double[] A { get; }
    public double[] B { get; }
    public double[] C { get; }
    public double[] D { get; }

    public string Nombre => "Spline cúbico natural";

    public SplineCubicoNatural(double[] x, double[] y)
    {
        ValidacionNodos.Validar(x, y, 3);
        int n = x.Length - 1; // número de tramos
        _x = (double[])x.Clone();
        A = (double[])y.Clone();
        B = new double[n];
        C = new double[n + 1];
        D = new double[n];

        var h = new double[n];
        for (int i = 0; i < n; i++) h[i] = x[i + 1] - x[i];

        // --- Sistema tridiagonal (diagonales inferior l, principal m, superior u) ---
        var l = new double[n + 1];
        var m = new double[n + 1];
        var u = new double[n + 1];
        var r = new double[n + 1];
        m[0] = 1.0; m[n] = 1.0;           // condiciones naturales: c_0 = c_n = 0
        for (int i = 1; i < n; i++)
        {
            l[i] = h[i - 1];
            m[i] = 2.0 * (h[i - 1] + h[i]);
            u[i] = h[i];
            r[i] = 3.0 * ((A[i + 1] - A[i]) / h[i] - (A[i] - A[i - 1]) / h[i - 1]);
        }

        var solucion = AlgoritmoThomas(l, m, u, r);
        Array.Copy(solucion, C, n + 1);

        // --- Coeficientes restantes de cada tramo ---
        for (int i = 0; i < n; i++)
        {
            B[i] = (A[i + 1] - A[i]) / h[i] - h[i] * (2.0 * C[i] + C[i + 1]) / 3.0;
            D[i] = (C[i + 1] - C[i]) / (3.0 * h[i]);
        }
    }

    /// <summary>
    /// Resuelve un sistema tridiagonal T·z = r (algoritmo de Thomas).
    /// l = subdiagonal (l[0] no se usa), m = diagonal, u = superdiagonal (u[n] no se usa).
    /// </summary>
    public static double[] AlgoritmoThomas(double[] l, double[] m, double[] u, double[] r)
    {
        int n = m.Length;
        var cp = new double[n];
        var dp = new double[n];
        cp[0] = u[0] / m[0];
        dp[0] = r[0] / m[0];
        for (int i = 1; i < n; i++)
        {
            double den = m[i] - l[i] * cp[i - 1];
            cp[i] = i < n - 1 ? u[i] / den : 0.0;
            dp[i] = (r[i] - l[i] * dp[i - 1]) / den;
        }
        var z = new double[n];
        z[n - 1] = dp[n - 1];
        for (int i = n - 2; i >= 0; i--) z[i] = dp[i] - cp[i] * z[i + 1];
        return z;
    }

    /// <summary>Índice del tramo que contiene a x (búsqueda binaria).</summary>
    private int Tramo(double x)
    {
        int n = _x.Length - 1;
        if (x <= _x[0]) return 0;
        if (x >= _x[n]) return n - 1;
        int lo = 0, hi = n;
        while (hi - lo > 1)
        {
            int mid = (lo + hi) / 2;
            if (x >= _x[mid]) lo = mid; else hi = mid;
        }
        return lo;
    }

    public double Evaluar(double x)
    {
        int i = Tramo(x);
        double dx = x - _x[i];
        return A[i] + dx * (B[i] + dx * (C[i] + dx * D[i]));
    }

    /// <summary>Derivada analítica S'(x); sirve para validar las diferencias finitas.</summary>
    public double PrimeraDerivada(double x)
    {
        int i = Tramo(x);
        double dx = x - _x[i];
        return B[i] + dx * (2.0 * C[i] + 3.0 * D[i] * dx);
    }

    /// <summary>Segunda derivada analítica S''(x).</summary>
    public double SegundaDerivada(double x)
    {
        int i = Tramo(x);
        double dx = x - _x[i];
        return 2.0 * C[i] + 6.0 * D[i] * dx;
    }
}
