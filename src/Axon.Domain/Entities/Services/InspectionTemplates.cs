namespace Axon.Domain.Entities.Services;

// Plantillas fijas de inspección por tipo de equipo (v1). Configurables por
// negocio en v2. Cada punto es (clave, etiqueta); el "genérico" no trae puntos
// (los servicios sin equipo no llevan ficha o la arman libre).
// Ver Anexo A de REQUISITOS-servicios-tecnicos.
public static class InspectionTemplates
{
    public const string Celular = "celular";
    public const string Computador = "computador";
    public const string Tv = "tv";
    public const string Consola = "consola";
    public const string Generico = "generico";

    private static readonly Dictionary<string, IReadOnlyList<(string Key, string Label)>> ByType =
        new(StringComparer.OrdinalIgnoreCase)
        {
            [Celular] = new[]
            {
                ("enciende", "Enciende"), ("pantalla", "Pantalla/Táctil"), ("bateria", "Batería/Carga"),
                ("camaras", "Cámaras"), ("audio", "Altavoz/Micrófono"), ("botones", "Botones"),
                ("senal", "Señal/SIM"), ("conectividad", "WiFi/Bluetooth"), ("biometria", "Huella/Face ID"),
                ("humedad", "Humedad")
            },
            [Computador] = new[]
            {
                ("enciende", "Enciende/POST"), ("pantalla", "Pantalla"), ("teclado", "Teclado"),
                ("touchpad", "Touchpad"), ("bateria", "Batería/Carga"), ("usb", "Puertos USB"),
                ("audio", "Audio"), ("wifi", "WiFi"), ("almacenamiento", "Almacenamiento"),
                ("temperatura", "Temperatura")
            },
            [Tv] = new[]
            {
                ("encendido", "Encendido"), ("imagen", "Imagen"), ("sonido", "Sonido"),
                ("hdmi1", "HDMI 1"), ("hdmi2", "HDMI 2"), ("hdmi3", "HDMI 3"), ("hdmi4", "HDMI 4"),
                ("antena", "Antena/TV"), ("usb", "USB"), ("av", "AV"), ("control", "Control remoto")
            },
            [Consola] = new[]
            {
                ("enciende", "Enciende"), ("video", "Video/HDMI"), ("audio", "Audio"),
                ("lector", "Lector de discos"), ("puertos", "Puertos/controles"),
                ("temperatura", "Temperatura"), ("red", "Red"), ("almacenamiento", "Almacenamiento")
            },
            [Generico] = Array.Empty<(string, string)>()
        };

    public static IReadOnlyCollection<string> AllTypes => ByType.Keys;

    public static bool IsKnownType(string? equipmentType) =>
        equipmentType is not null && ByType.ContainsKey(equipmentType);

    // Puntos de la plantilla para un tipo de equipo. Tipo desconocido o nulo =>
    // sin puntos (ficha vacía, se puede llenar manual más adelante).
    public static IReadOnlyList<(string Key, string Label)> PointsFor(string? equipmentType)
    {
        if (equipmentType is not null && ByType.TryGetValue(equipmentType, out var points))
        {
            return points;
        }

        return Array.Empty<(string, string)>();
    }
}
