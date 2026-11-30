namespace MetodosNumericos.Interpolacion;

/// <summary>
/// Polinomio de interpolación de Newton con diferencias divididas.
///
///   P(x) = f[x0] + f[x0,x1](x−x0) + f[x0,x1,x2](x−x0)(x−x1) + ...
///
/// Las diferencias divididas se calculan con la recurrencia
///   f[x_i..x_{i+k}] = (f[x_{i+1}..x_{i+k}] − f[x_i..x_{i+k−1}]) / (x_{i+k} − x_i)
///
/// Matemáticamente es el MISMO polinomio que el de Lagrange (es único para
/// n + 1 nodos distintos); solo cambia la forma de construirlo y evaluarlo.
/// La evaluación usa la forma anidada (tipo Horner), O(n) por punto.
/// </summary>
public sealed class NewtonDiferenciasDivididas : IInterpolador
{
    private readonly double[] _x;

    /// <summary>Coeficientes b_k = f[x0..xk] (diagonal superior de la tabla).</summary>
    public double[] Coeficientes { get; }

    /// <summary>
    /// Tabla completa de diferencias divididas: Tabla[i][k] = f[x_i .. x_{i+k}].
    /// Se expone para mostrarla en el reporte técnico.
    /// </summary>
    public double[][] Tabla { get; }

    public string Nombre => "Newton (dif. divididas)";

    public NewtonDiferenciasDivididas(double[] x, double[] y)
    {
        ValidacionNodos.Validar(x, y, 2);
        _x = (double[])x.Clone();
        int n = x.Length;

        // Tabla triangular: columna 0 = f(x_i)
        Tabla = new double[n][];
        for (int i = 0; i < n; i++)
        {
            Tabla[i] = new double[n - i];
            Tabla[i][0] = y[i];
        }
        for (int k = 1; k < n; k++)
            for (int i = 0; i < n - k; i++)
                Tabla[i][k] = (Tabla[i + 1][k - 1] - Tabla[i][k - 1]) / (_x[i + k] - _x[i]);

        Coeficientes = new double[n];
        for (int k = 0; k < n; k++) Coeficientes[k] = Tabla[0][k];
    }

    public double Evaluar(double x)
    {
        // Forma anidada: P = b0 + (x−x0)(b1 + (x−x1)(b2 + ...))
        int n = Coeficientes.Length;
        double p = Coeficientes[n - 1];
        for (int k = n - 2; k >= 0; k--)
            p = Coeficientes[k] + (x - _x[k]) * p;
        return p;
    }
}
