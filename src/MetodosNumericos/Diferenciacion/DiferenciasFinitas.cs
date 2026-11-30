namespace MetodosNumericos.Diferenciacion;

/// <summary>Tipo de esquema de diferencias finitas para la primera derivada.</summary>
public enum EsquemaDiferencia
{
    /// <summary>f'(x) ≈ [f(x+h) − f(x)] / h, error O(h)</summary>
    Adelante,
    /// <summary>f'(x) ≈ [f(x) − f(x−h)] / h, error O(h)</summary>
    Atras,
    /// <summary>f'(x) ≈ [f(x+h) − f(x−h)] / (2h), error O(h²)</summary>
    Centrada
}

/// <summary>
/// Diferenciación numérica por diferencias finitas (Unidad 4).
/// Las fórmulas se obtienen truncando la serie de Taylor:
///   f(x ± h) = f(x) ± h f'(x) + h²/2 f''(x) ± h³/6 f'''(x) + ...
/// </summary>
public static class DiferenciasFinitas
{
    /// <summary>Primera derivada de una función continua con el esquema indicado.</summary>
    public static double PrimeraDerivada(Func<double, double> f, double x, double h, EsquemaDiferencia esquema)
    {
        if (h <= 0) throw new ArgumentException("El paso h debe ser positivo.");
        return esquema switch
        {
            EsquemaDiferencia.Adelante => (f(x + h) - f(x)) / h,
            EsquemaDiferencia.Atras => (f(x) - f(x - h)) / h,
            EsquemaDiferencia.Centrada => (f(x + h) - f(x - h)) / (2.0 * h),
            _ => throw new ArgumentOutOfRangeException(nameof(esquema))
        };
    }

    /// <summary>Segunda derivada centrada: [f(x+h) − 2f(x) + f(x−h)] / h², error O(h²).</summary>
    public static double SegundaDerivada(Func<double, double> f, double x, double h)
    {
        if (h <= 0) throw new ArgumentException("El paso h debe ser positivo.");
        return (f(x + h) - 2.0 * f(x) + f(x - h)) / (h * h);
    }

    /// <summary>
    /// Primera derivada en TODOS los puntos de una malla uniforme y_0..y_n (paso h),
    /// trabajando directamente con datos discretos:
    ///  • interior: el esquema elegido;
    ///  • fronteras: donde el esquema necesita un punto que no existe se usa
    ///    la fórmula de 3 puntos de orden O(h²):
    ///       y'_0 ≈ (−3y_0 + 4y_1 − y_2) / 2h,   y'_n ≈ (3y_n − 4y_{n−1} + y_{n−2}) / 2h
    /// </summary>
    public static double[] PrimeraDerivadaDiscreta(double[] y, double h, EsquemaDiferencia esquema)
    {
        int n = y.Length;
        if (n < 3) throw new ArgumentException("Se requieren al menos 3 puntos.");
        var d = new double[n];
        for (int i = 0; i < n; i++)
        {
            bool primero = i == 0, ultimo = i == n - 1;
            if (primero && esquema != EsquemaDiferencia.Adelante)
                d[i] = (-3 * y[0] + 4 * y[1] - y[2]) / (2 * h);
            else if (ultimo && esquema != EsquemaDiferencia.Atras)
                d[i] = (3 * y[n - 1] - 4 * y[n - 2] + y[n - 3]) / (2 * h);
            else d[i] = esquema switch
            {
                EsquemaDiferencia.Adelante => (y[i + 1] - y[i]) / h,
                EsquemaDiferencia.Atras => (y[i] - y[i - 1]) / h,
                _ => (y[i + 1] - y[i - 1]) / (2 * h)
            };
        }
        return d;
    }

    /// <summary>
    /// Segunda derivada discreta (centrada en el interior; en los extremos se
    /// usa la fórmula de 4 puntos O(h²): (2y_0 − 5y_1 + 4y_2 − y_3)/h²).
    /// </summary>
    public static double[] SegundaDerivadaDiscreta(double[] y, double h)
    {
        int n = y.Length;
        if (n < 4) throw new ArgumentException("Se requieren al menos 4 puntos.");
        var d = new double[n];
        double h2 = h * h;
        for (int i = 1; i < n - 1; i++) d[i] = (y[i + 1] - 2 * y[i] + y[i - 1]) / h2;
        d[0] = (2 * y[0] - 5 * y[1] + 4 * y[2] - y[3]) / h2;
        d[n - 1] = (2 * y[n - 1] - 5 * y[n - 2] + 4 * y[n - 3] - y[n - 4]) / h2;
        return d;
    }

    /// <summary>
    /// Curvatura de una curva plana y = r(z):  κ = |r''| / (1 + r'²)^{3/2}.
    /// Su inverso 1/κ es el radio de curvatura (en las mismas unidades que r).
    /// </summary>
    public static double Curvatura(double primera, double segunda)
        => Math.Abs(segunda) / Math.Pow(1.0 + primera * primera, 1.5);
}
