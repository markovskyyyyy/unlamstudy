namespace UnlamStudy.Application.Seed;

/// <summary>Definición de una materia electiva disponible para cubrir Electiva I/II/III.</summary>
public record ElectiveOptionDefinition(string Key, string Code, string Name, int WeeklyHours);

/// <summary>
/// Correlatividades oficiales del Plan 2023 de Ingeniería en Informática (UNLaM)
/// y listado de electivas posibles para los espacios Electiva I, II y III.
/// </summary>
public static class CurriculumPrerequisites
{
    public static readonly IReadOnlySet<string> ElectiveSlotCodes =
        new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "03672",
            "03673",
            "03674"
        };

    public static readonly IReadOnlyList<ElectiveOptionDefinition> ElectiveOptions =
        new List<ElectiveOptionDefinition>
        {
            new("lenguaje-orientado-a-negocios", "03677", "Lenguaje Orientado a Negocios", 4),
            new("tecnologias-en-seguridad", "03678", "Tecnologías en Seguridad", 4),
            new("redes-moviles-e-iot", "03599", "Redes Móviles e IoT", 4),
            new("informatica-biomedica", "03679", "Informática Biomédica y Tecnologías de la Salud", 4),
            new("vision-artificial", "03679", "Visión Artificial", 4)
        };

    /// <summary>
    /// Mapa materia -> códigos de materias correlativas previas requeridas.
    /// Incluye las 63 materias del plan (100 relaciones en total).
    /// </summary>
    public static readonly IReadOnlyDictionary<string, IReadOnlyList<string>> RequiredBySubjectCode =
        new Dictionary<string, IReadOnlyList<string>>(StringComparer.OrdinalIgnoreCase)
        {
            // 1.º año (14 materias, 4 aristas)
            ["03621"] = Array.Empty<string>(),
            ["03622"] = Array.Empty<string>(),
            ["03623"] = Array.Empty<string>(),
            ["03624"] = Array.Empty<string>(),
            ["03625"] = Array.Empty<string>(),
            ["03626"] = Array.Empty<string>(),
            ["00901"] = Array.Empty<string>(),
            ["00911"] = Array.Empty<string>(),
            ["03627"] = Array.Empty<string>(),
            ["03628"] = new[] { "03622" },
            ["03629"] = new[] { "03623" },
            ["03630"] = new[] { "03624" },
            ["03631"] = new[] { "03625" },
            ["03632"] = Array.Empty<string>(),

            // 2.º año (17 materias, 30 aristas)
            ["00902"] = new[] { "00901" },
            ["00912"] = new[] { "00911" },
            ["03633"] = new[] { "03622" },
            ["03634"] = new[] { "03628" },
            ["03635"] = new[] { "03629", "03621" },
            ["03636"] = new[] { "03629", "03621" },
            ["03637"] = new[] { "03630" },
            ["03638"] = new[] { "03631" },
            ["03676"] = new[] { "03626" },
            ["00903"] = new[] { "00902" },
            ["03639"] = new[] { "03633" },
            ["03640"] = new[] { "03635" },
            ["03641"] = new[] { "03635", "03636" },
            ["03642"] = new[] { "03637", "03626" },
            ["03643"] = new[] { "03638" },
            ["03644"] = new[] { "03632" },
            ["03680"] = new[] { "03638", "03636", "03635", "03632", "03630", "03626", "03625", "03624", "03623", "03621" },

            // 3.º año (13 materias, 25 aristas)
            ["00904"] = new[] { "00903" },
            ["03645"] = new[] { "03627" },
            ["03646"] = new[] { "03640", "03633" },
            ["03647"] = new[] { "03642" },
            ["03648"] = new[] { "03635", "03636", "03642" },
            ["03649"] = new[] { "03629", "03638" },
            ["03650"] = new[] { "03643", "03638", "03635" },
            ["03675"] = new[] { "03636", "03640", "03642" },
            ["03651"] = new[] { "03645", "03639", "03621" },
            ["03652"] = new[] { "03641", "03646" },
            ["03653"] = new[] { "03648" },
            ["03654"] = new[] { "03643", "03649" },
            ["03655"] = new[] { "03650" },

            // 4.º año (12 materias, 23 aristas)
            ["03656"] = new[] { "03651" },
            ["03657"] = new[] { "03646" },
            ["03658"] = new[] { "03646", "03649" },
            ["03659"] = new[] { "03644", "03647", "03648" },
            ["03660"] = new[] { "03634", "03654" },
            ["03661"] = new[] { "03651", "03650", "03644" },
            ["03662"] = new[] { "03651" },
            ["03663"] = new[] { "03657" },
            ["03664"] = new[] { "03651", "03646" },
            ["03665"] = new[] { "03653", "03659" },
            ["03666"] = new[] { "03655", "03652", "03649" },
            ["03667"] = new[] { "03642", "03661" },

            // 5.º año (7 materias, 18 aristas)
            ["03668"] = new[] { "03664", "03656" },
            ["03669"] = new[] { "03661" },
            ["03670"] = new[] { "03664", "03656" },
            ["03671"] = new[] { "03656", "03659", "03660", "03667" },
            ["03672"] = new[] { "03652", "03653", "03661" },
            ["03673"] = new[] { "03652", "03653", "03661" },
            ["03674"] = new[] { "03652", "03653", "03661" }
        };

    /// <summary>Indica si el código corresponde a un espacio curricular de electiva (I, II o III).</summary>
    public static bool IsElectiveSlot(string subjectCode) =>
        ElectiveSlotCodes.Contains(subjectCode);

    /// <summary>Busca una electiva oficial por su clave canónica única.</summary>
    public static ElectiveOptionDefinition? FindElectiveOption(string? electiveKey)
    {
        if (string.IsNullOrWhiteSpace(electiveKey))
        {
            return null;
        }

        var normalized = electiveKey.Trim();
        return ElectiveOptions.FirstOrDefault(
            option => string.Equals(option.Key, normalized, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>
    /// Devuelve las 5 opciones de electivas si el código corresponde a Electiva I, II o III.
    /// </summary>
    public static IReadOnlyList<ElectiveOptionDefinition> GetElectiveOptionsForSubject(string subjectCode) =>
        ElectiveSlotCodes.Contains(subjectCode)
            ? ElectiveOptions
            : Array.Empty<ElectiveOptionDefinition>();
}
