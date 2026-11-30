namespace MetodosNumericos.Interpolacion;

/// <summary>
/// Contrato común de todos los métodos de interpolación (Unidad 5).
/// Un interpolador recibe nodos discretos (x_i, y_i) y construye una
/// función continua P(x) que pasa exactamente por ellos.
/// </summary>
public interface IInterpolador
{
    /// <summary>Nombre legible del método (se muestra en la interfaz).</summary>
    string Nombre { get; }

    /// <summary>Evalúa la función interpolante en x.</summary>
    double Evaluar(double x);
}

/// <summary>Utilidades de validación compartidas por los interpoladores.</summary>
internal static class ValidacionNodos
{
    /// <summary>
    /// Verifica que haya al menos <paramref name="minimo"/> nodos, que x e y
    /// tengan el mismo tamaño y que las abscisas sean estrictamente crecientes
    /// (condición necesaria para que el polinomio interpolante sea único).
    /// </summary>
    public static void Validar(double[] x, double[] y, int minimo)
    {
        ArgumentNullException.ThrowIfNull(x);
        ArgumentNullException.ThrowIfNull(y);
        if (x.Length != y.Length)
            throw new ArgumentException("x e y deben tener el mismo número de elementos.");
        if (x.Length < minimo)
            throw new ArgumentException($"Se requieren al menos {minimo} nodos.");
        for (int i = 1; i < x.Length; i++)
            if (!(x[i] > x[i - 1]))
                throw new ArgumentException("Las abscisas deben ser estrictamente crecientes (sin repetidos).");
    }
}
