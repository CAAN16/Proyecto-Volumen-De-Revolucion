namespace MetodosNumericos.Interpolacion;

/// <summary>
/// Polinomio de interpolación de Lagrange de grado n (n + 1 nodos).
///
///   P(x) = Σ_{i=0..n} y_i · L_i(x),   L_i(x) = Π_{j≠i} (x − x_j) / (x_i − x_j)
///
/// Cada L_i vale 1 en x_i y 0 en los demás nodos, por lo que P(x_i) = y_i.
/// Con muchos nodos equiespaciados el polinomio oscila cerca de los extremos
/// (fenómeno de Runge), que es justo lo que el prototipo permite observar.
/// </summary>
public sealed class Lagrange : IInterpolador
{
    private readonly double[] _x;
    private readonly double[] _y;

    public string Nombre => "Lagrange";

    /// <summary>Grado del polinomio (número de nodos − 1).</summary>
    public int Grado => _x.Length - 1;

    public Lagrange(double[] x, double[] y)
    {
        ValidacionNodos.Validar(x, y, 2);
        _x = (double[])x.Clone();
        _y = (double[])y.Clone();
    }

    public double Evaluar(double x)
    {
        int n = _x.Length;
        double suma = 0.0;
        for (int i = 0; i < n; i++)
        {
            // Polinomio base L_i(x)
            double li = 1.0;
            for (int j = 0; j < n; j++)
            {
                if (j == i) continue;
                li *= (x - _x[j]) / (_x[i] - _x[j]);
            }
            suma += _y[i] * li;
        }
        return suma;
    }
}
