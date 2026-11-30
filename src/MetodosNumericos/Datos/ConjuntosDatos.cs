namespace MetodosNumericos.Datos;

/// <summary>Conjunto de nodos discretos (z_i, r_i) con su procedencia documentada.</summary>
public sealed record ConjuntoDatos(
    string Id,
    string Nombre,
    string Fuente,
    string Unidad,
    double[] Z,
    double[] R,
    double? VolumenReferencia,
    string? DescripcionReferencia);

/// <summary>
/// Datos reales incluidos en el prototipo.
/// </summary>
public static class ConjuntosDatos
{
    public const double CmPorPulgada = 2.54;

    /// <summary>
    /// Pino de boliche reglamentario (tenpin) según la United States Bowling Congress (USBC),
    /// "Equipment Specifications and Certifications Manual", sección "USBC Tenpin Specifications –
    /// Bowling Pin Dimensions", pág. 21 (actualizado 11/26).
    /// Diámetros nominales medidos a alturas fijas sobre la base (tolerancia ±0.031 in).
    /// Altura total nominal 15.000 in. La punta (z = 15 in) tiene radio 0 por ser el vértice del
    /// arco superior de radio 1.273 in (pág. 22).
    /// Los valores se convierten de pulgadas a centímetros (1 in = 2.54 cm) y de diámetro a radio.
    /// </summary>
    public static ConjuntoDatos PinoBoliche()
    {
        // Altura sobre la base (in) y diámetro (in) tal como aparecen en la tabla USBC
        double[] alturaIn = [0, 0.75, 2.25, 3.375, 4.5, 5.875, 7.25, 8.625, 9.375, 10.0, 10.875, 11.75, 12.625, 13.5, 15.0];
        double[] diametroIn = [2.031, 2.828, 3.906, 4.510, 4.766, 4.563, 3.703, 2.472, 1.965, 1.797, 1.870, 2.094, 2.406, 2.547, 0.0];

        var z = alturaIn.Select(v => v * CmPorPulgada).ToArray();
        var r = diametroIn.Select(d => d / 2.0 * CmPorPulgada).ToArray();
        return new ConjuntoDatos(
            "pino-usbc",
            "Pino de boliche reglamentario (USBC)",
            "USBC, Equipment Specifications and Certifications Manual, \"Bowling Pin Dimensions\", p. 21",
            "cm",
            z, r,
            null, null);
    }

    /// <summary>
    /// Caso de validación con solución analítica conocida (no es un dato experimental):
    /// perfil r(z) = 2 + sen(z), 0 ≤ z ≤ π  ⇒  V = π∫(4 + 4 sen z + sen² z) dz = π(9π/2 + 8) exactamente.
    /// (Se usa [0, π] y no un periodo completo porque en funciones periódicas el trapecio converge
    /// anormalmente rápido y no se apreciaría el orden teórico.)
    /// Sirve para comprobar el código contra un valor exacto.
    /// </summary>
    public static ConjuntoDatos Validacion(int nodos = 9)
    {
        var z = new double[nodos]; var r = new double[nodos];
        for (int i = 0; i < nodos; i++)
        {
            z[i] = Math.PI * i / (nodos - 1);
            r[i] = 2 + Math.Sin(z[i]);
        }
        return new ConjuntoDatos(
            "validacion",
            "Validación analítica r(z) = 2 + sen(z)",
            "Función de prueba con volumen exacto V = π(9π/2 + 8)",
            "u",
            z, r,
            Math.PI * (4.5 * Math.PI + 8),
            "Valor exacto π(9π/2 + 8) (solución analítica)");
    }

    public static IReadOnlyList<ConjuntoDatos> Todos() => [PinoBoliche(), Validacion()];
}
