namespace UnlamStudy.Api.Configuration;

/// <summary>Tamaños máximos de body por endpoint de carga/escritura.</summary>
public static class RequestSizeLimits
{
    /// <summary>Enlace externo heredado: título, URL y metadatos acotados.</summary>
    public const long ResourceCreate = 64 * 1024;

    /// <summary>Apunte Markdown o propuesta de edición: 30.000 caracteres + escape JSON.</summary>
    public const long NoteContent = 256 * 1024;

    /// <summary>Importación de examen/guía: el parser además limita el JSON a 1.000.000 de caracteres.</summary>
    public const long ExamOrGuideImport = 2 * 1024 * 1024;

    /// <summary>Corrección o intento de examen: hasta 200 respuestas cortas.</summary>
    public const long ExamAnswers = 512 * 1024;

    /// <summary>Propuesta de estructura de unidades: hasta 100 unidades.</summary>
    public const long UnitProposal = 128 * 1024;
}
