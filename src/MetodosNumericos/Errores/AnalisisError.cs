namespace MetodosNumericos.Errores;

/// <summary>Medidas de error usadas en el análisis de resultados.</summary>
public static class AnalisisError
{
    /// <summary>Error absoluto |v_aprox − v_ref|.</summary>
    public static double Absoluto(double aproximado, double referencia) => Math.Abs(aproximado - referencia);

    /// <summary>Error relativo porcentual: |v_aprox − v_ref| / |v_ref| × 100.</summary>
    public static double RelativoPorcentual(double aproximado, double referencia)
    {
        if (referencia == 0) throw new DivideByZeroException("El valor de referencia no puede ser 0.");
        return Math.Abs(aproximado - referencia) / Math.Abs(referencia) * 100.0;
    }

    /// <summary>
    /// Orden de convergencia observado al duplicar n (reducir h a la mitad):
    ///   p ≈ log2( E(h) / E(h/2) )
    /// Para Trapecio se espera p ≈ 2 y para Simpson p ≈ 4.
    /// </summary>
    public static double OrdenObservado(double errorH, double errorMitad)
        => (errorH > 0 && errorMitad > 0) ? Math.Log2(errorH / errorMitad) : double.NaN;

    /// <summary>Raíz del error cuadrático medio entre dos series.</summary>
    public static double Rmse(double[] a, double[] b)
    {
        if (a.Length != b.Length || a.Length == 0) throw new ArgumentException("Series de distinto tamaño.");
        double s = 0;
        for (int i = 0; i < a.Length; i++) s += (a[i] - b[i]) * (a[i] - b[i]);
        return Math.Sqrt(s / a.Length);
    }
}
