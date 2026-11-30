// =====================================================================
//  VolumenRevolucion.Web — servidor ASP.NET Core (C#, .NET 8)
//  Expone los algoritmos de la biblioteca MetodosNumericos mediante una
//  API REST y sirve la interfaz web (carpeta wwwroot).
//
//  Endpoints:
//    GET  /api/conjuntos  → datos reales incluidos (pino USBC) y caso de validación
//    POST /api/analizar   → interpolación + derivadas + volumen + errores
//    POST /api/imagen     → extracción de contorno de una imagen (RGBA)
// =====================================================================
using System.Text.Json.Serialization;
using MetodosNumericos.Analisis;
using MetodosNumericos.Datos;
using MetodosNumericos.Diferenciacion;
using MetodosNumericos.Vision;

var builder = WebApplication.CreateBuilder(args);
builder.Services.ConfigureHttpJsonOptions(o =>
{
    // Permite enviar NaN/Infinito (p. ej. radio de curvatura infinito en un tramo recto)
    o.SerializerOptions.NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals;
    o.SerializerOptions.Converters.Add(new JsonStringEnumConverter());
});
// Imágenes de hasta ~800×800 px en RGBA codificadas en base64
builder.WebHost.ConfigureKestrel(k => k.Limits.MaxRequestBodySize = 20 * 1024 * 1024);

var app = builder.Build();
app.UseDefaultFiles();
app.UseStaticFiles();

app.MapGet("/api/conjuntos", () => ConjuntosDatos.Todos());

app.MapPost("/api/analizar", (SolicitudAnalisis s) =>
{
    try
    {
        if (s.Z is null || s.R is null || s.Z.Length != s.R.Length)
            return Results.BadRequest(new { error = "Los vectores z y r deben tener el mismo tamaño." });
        if (s.Z.Length < 4)
            return Results.BadRequest(new { error = "Se requieren al menos 4 nodos." });
        if (s.Z.Length > 60)
            return Results.BadRequest(new { error = "Máximo 60 nodos (el polinomio de grado alto se vuelve inestable)." });
        var op = new OpcionesAnalisis
        {
            Subintervalos = Math.Clamp(s.Subintervalos, 2, 5000),
            PasoDerivada = s.PasoDerivada,
            Esquema = s.Esquema,
            VolumenReferencia = s.VolumenReferencia is > 0 ? s.VolumenReferencia : null,
            DescripcionReferencia = s.DescripcionReferencia,
            Densidad = s.Densidad is > 0 ? s.Densidad : null
        };
        return Results.Ok(AnalizadorPerfil.Analizar(s.Z, s.R, op));
    }
    catch (ArgumentException ex) { return Results.BadRequest(new { error = ex.Message }); }
});

app.MapPost("/api/imagen", (SolicitudImagen s) =>
{
    try
    {
        var rgba = Convert.FromBase64String(s.RgbaBase64);
        var gris = ExtractorContorno.EscalaGrises(rgba, s.Ancho, s.Alto);
        var perfil = ExtractorContorno.Extraer(gris, s.Ancho, s.Alto, s.AlturaReal, s.Umbral);
        double altura = perfil.Z[^1] + perfil.EscalaPorPixel * 0.5;
        var (zn, rn) = ExtractorContorno.MuestrearNodos(perfil.Z, perfil.R, Math.Clamp(s.Nodos, 4, 60), altura);
        return Results.Ok(new { perfil, nodosZ = zn, nodosR = rn, altura });
    }
    catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or FormatException)
    {
        return Results.BadRequest(new { error = ex.Message });
    }
});

app.Run();

/// <summary>Cuerpo de POST /api/analizar.</summary>
public sealed record SolicitudAnalisis(double[] Z, double[] R, int Subintervalos, double PasoDerivada,
    EsquemaDiferencia Esquema, double? VolumenReferencia, string? DescripcionReferencia, double? Densidad);

/// <summary>Cuerpo de POST /api/imagen.</summary>
public sealed record SolicitudImagen(int Ancho, int Alto, string RgbaBase64, double AlturaReal, int? Umbral, int Nodos);
