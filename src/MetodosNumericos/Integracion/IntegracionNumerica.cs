namespace MetodosNumericos.Integracion;

/// <summary>Reglas de Newton–Cotes compuestas disponibles.</summary>
public enum ReglaIntegracion
{
    /// <summary>Trapecio compuesto, error O(h²).</summary>
    Trapecio,
    /// <summary>Simpson 1/3 compuesto (n par), error O(h⁴).</summary>
    Simpson13,
    /// <summary>Simpson 3/8 compuesto (n múltiplo de 3), error O(h⁴).</summary>
    Simpson38
}

/// <summary>
/// Integración numérica (Unidad 4) con fórmulas cerradas de Newton–Cotes compuestas.
/// Todas trabajan con n subintervalos de ancho h = (b − a) / n.
/// </summary>
public static class IntegracionNumerica
{
    /// <summary>
    /// Trapecio compuesto:
    ///   ∫ f ≈ h/2 [f_0 + 2(f_1 + ... + f_{n−1}) + f_n]
    /// Error de truncamiento: E = −(b−a) h² f''(ξ) / 12.
    /// </summary>
    public static double Trapecio(Func<double, double> f, double a, double b, int n)
    {
        if (n < 1) throw new ArgumentException("n debe ser ≥ 1.");
        double h = (b - a) / n;
        double suma = 0.5 * (f(a) + f(b));
        for (int i = 1; i < n; i++) suma += f(a + i * h);
        return h * suma;
    }

    /// <summary>
    /// Simpson 1/3 compuesto (n par):
    ///   ∫ f ≈ h/3 [f_0 + 4Σ f_impares + 2Σ f_pares + f_n]
    /// Error de truncamiento: E = −(b−a) h⁴ f⁽⁴⁾(ξ) / 180.
    /// </summary>
    public static double Simpson13(Func<double, double> f, double a, double b, int n)
    {
        if (n < 2 || n % 2 != 0) throw new ArgumentException("Simpson 1/3 requiere n par (n ≥ 2).");
        double h = (b - a) / n;
        double suma = f(a) + f(b);
        for (int i = 1; i < n; i++) suma += (i % 2 == 1 ? 4.0 : 2.0) * f(a + i * h);
        return h / 3.0 * suma;
    }

    /// <summary>
    /// Simpson 3/8 compuesto (n múltiplo de 3):
    ///   ∫ f ≈ 3h/8 [f_0 + 3f_1 + 3f_2 + 2f_3 + 3f_4 + ... + f_n]
    /// Error de truncamiento: E = −(b−a) h⁴ f⁽⁴⁾(ξ) / 80.
    /// </summary>
    public static double Simpson38(Func<double, double> f, double a, double b, int n)
    {
        if (n < 3 || n % 3 != 0) throw new ArgumentException("Simpson 3/8 requiere n múltiplo de 3 (n ≥ 3).");
        double h = (b - a) / n;
        double suma = f(a) + f(b);
        for (int i = 1; i < n; i++) suma += (i % 3 == 0 ? 2.0 : 3.0) * f(a + i * h);
        return 3.0 * h / 8.0 * suma;
    }

    /// <summary>Aplica la regla indicada.</summary>
    public static double Integrar(Func<double, double> f, double a, double b, int n, ReglaIntegracion regla) => regla switch
    {
        ReglaIntegracion.Trapecio => Trapecio(f, a, b, n),
        ReglaIntegracion.Simpson13 => Simpson13(f, a, b, n),
        ReglaIntegracion.Simpson38 => Simpson38(f, a, b, n),
        _ => throw new ArgumentOutOfRangeException(nameof(regla))
    };

    /// <summary>Ajusta n al valor válido más cercano hacia arriba para la regla.</summary>
    public static int AjustarN(int n, ReglaIntegracion regla)
    {
        n = Math.Max(n, 1);
        return regla switch
        {
            ReglaIntegracion.Simpson13 => n % 2 == 0 ? n : n + 1,
            ReglaIntegracion.Simpson38 => n % 3 == 0 ? n : n + (3 - n % 3),
            _ => n
        };
    }

    /// <summary>
    /// Trapecio para datos discretos NO equiespaciados (directamente sobre las
    /// mediciones, sin interpolar): Σ (x_{i+1} − x_i)(y_i + y_{i+1}) / 2.
    /// </summary>
    public static double TrapecioDiscreto(double[] x, double[] y)
    {
        if (x.Length != y.Length || x.Length < 2) throw new ArgumentException("Datos inválidos.");
        double s = 0;
        for (int i = 0; i < x.Length - 1; i++) s += (x[i + 1] - x[i]) * (y[i] + y[i + 1]) / 2.0;
        return s;
    }

    /// <summary>
    /// Volumen de un sólido de revolución por el método de discos:
    ///   V = π ∫_a^b [r(z)]² dz
    /// donde r(z) es el radio del perfil a la altura z.
    /// </summary>
    public static double VolumenRevolucion(Func<double, double> radio, double a, double b, int n, ReglaIntegracion regla)
        => Math.PI * Integrar(z => { double r = radio(z); return r * r; }, a, b, n, regla);
}
