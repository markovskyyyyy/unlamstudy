using System.Text.Json;
using UnlamStudy.Domain.Exceptions;
using UnlamStudy.Domain.Exams;

namespace UnlamStudy.Domain.Guides;

/// <summary>Resultado de interpretar el JSON de una guía de estudio subida por un usuario.</summary>
public sealed record ImportedGuide(string Title, string Description, GuideDocument Document);

/// <summary>
/// Lector del JSON de guías de estudio. Es tolerante: acepta alias de propiedades
/// y formatos alternativos (por ejemplo, el contenido como un único texto).
/// La forma canónica que emite <see cref="GuideSerializer.ToJson(GuideDocument)"/>
/// vuelve a interpretarse sin pérdida.
/// </summary>
public static class GuideJson
{
    public const int MaxJsonLength = 1_000_000;
    public const int MaxTitleLength = 200;
    public const int MaxDescriptionLength = 1000;
    public const int MaxTopics = 50;
    public const int MaxBlocksPerTopic = 200;
    public const int MaxListItems = 100;
    public const int MaxQuestionsPerTopic = 100;
    public const int MaxOptions = 20;
    public const int MaxOptionLength = 1000;
    public const int MaxTextLength = 20_000;

    public static ImportedGuide Parse(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            throw new DomainException("La guía está vacía: se esperaba un objeto JSON.");
        }

        if (json.Length > MaxJsonLength)
        {
            throw new DomainException(
                $"El JSON de la guía no puede superar los {MaxJsonLength} caracteres.");
        }

        JsonDocument parsed;
        try
        {
            parsed = JsonDocument.Parse(json);
        }
        catch (JsonException ex)
        {
            throw new DomainException($"El JSON de la guía no es válido: {ex.Message}");
        }

        using (parsed)
        {
            var root = parsed.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                throw new DomainException("La guía debe ser un objeto JSON con al menos la propiedad 'temas'.");
            }

            var title = (GetString(root, "titulo", "title", "nombre", "guia") ?? string.Empty).Trim();
            var description = (GetString(root, "descripcion", "description") ?? string.Empty).Trim();

            ValidateMaxLength(title, MaxTitleLength, "El título de la guía");
            ValidateMaxLength(description, MaxDescriptionLength, "La descripción de la guía");

            var topics = ParseTopics(root);

            return new ImportedGuide(title, description, new GuideDocument(topics));
        }
    }

    /// <summary>Interpreta la forma canónica persistida (temas con contenido y preguntas).</summary>
    public static GuideDocument ParseDocument(string? json) => Parse(json).Document;

    private static IReadOnlyList<GuideTopic> ParseTopics(JsonElement root)
    {
        if (!TryGetProperty(root, new[] { "temas", "topics", "unidades" }, out var element))
        {
            throw new DomainException("La guía no contiene 'temas'.");
        }

        var topics = new List<GuideTopic>();

        if (element.ValueKind == JsonValueKind.Array)
        {
            if (element.GetArrayLength() > MaxTopics)
            {
                throw new DomainException(
                    $"La guía no puede tener más de {MaxTopics} temas.");
            }

            var index = 0;
            foreach (var raw in element.EnumerateArray())
            {
                index++;
                topics.Add(ParseTopic(raw, index));
            }
        }
        else if (element.ValueKind == JsonValueKind.Object)
        {
            foreach (var property in element.EnumerateObject())
            {
                if (topics.Count >= MaxTopics)
                {
                    throw new DomainException(
                        $"La guía no puede tener más de {MaxTopics} temas.");
                }

                var number = int.TryParse(property.Name, out var parsedNumber) ? parsedNumber : topics.Count + 1;
                topics.Add(ParseTopic(property.Value, number));
            }
        }
        else
        {
            throw new DomainException("'temas' debe ser un arreglo o un objeto de temas.");
        }

        if (topics.Count == 0)
        {
            throw new DomainException("La guía no contiene temas válidos.");
        }

        return topics;
    }

    private static GuideTopic ParseTopic(JsonElement element, int fallbackNumber)
    {
        if (element.ValueKind != JsonValueKind.Object)
        {
            throw new DomainException("Cada tema de la guía debe ser un objeto JSON.");
        }

        var number = GetInt(element, "numero", "number", "n", "orden", "indice") ?? fallbackNumber;
        var title = GetString(element, "titulo", "title", "nombre", "tema") ?? string.Empty;
        ValidateMaxLength(title, MaxTitleLength, "El título del tema");

        var content = ParseContent(element);
        var trueFalse = ParseTrueFalse(element);
        var multipleChoice = ParseMultipleChoice(element);

        return new GuideTopic(number, title, content, trueFalse, multipleChoice);
    }

    private static IReadOnlyList<GuideBlock> ParseContent(JsonElement element)
    {
        if (!TryGetProperty(
                element,
                new[] { "contenido", "content", "lectura", "resumen", "apuntes", "texto" },
                out var value))
        {
            throw new DomainException("Cada tema de la guía debe incluir su material de lectura en 'contenido'.");
        }

        var blocks = new List<GuideBlock>();

        switch (value.ValueKind)
        {
            case JsonValueKind.String:
                var rawText = value.GetString() ?? string.Empty;
                ValidateMaxLength(rawText, MaxTextLength, "El contenido de un tema");
                AddBlock(blocks, GuideBlock.Paragraph(rawText));
                break;

            case JsonValueKind.Array:
                foreach (var raw in value.EnumerateArray())
                {
                    if (raw.ValueKind == JsonValueKind.String)
                    {
                        var paragraph = raw.GetString();
                        if (!string.IsNullOrWhiteSpace(paragraph))
                        {
                            ValidateMaxLength(paragraph, MaxTextLength, "El contenido de un tema");
                            AddBlock(blocks, GuideBlock.Paragraph(paragraph));
                        }

                        continue;
                    }

                    if (raw.ValueKind != JsonValueKind.Object)
                    {
                        continue;
                    }

                    var items = GetStringArray(raw, "items", "elementos", "vinetas", "bullets", "puntos");
                    var type = MapBlockType(GetString(raw, "tipo", "type")) ?? InferBlockType(raw, items);
                    var text = GetString(raw, "texto", "text");

                    if (type == GuideBlockType.List)
                    {
                        ValidateTextList(items, MaxListItems, "Una lista de la guía");
                        AddBlock(blocks, GuideBlock.Bullets(items));
                    }
                    else if (!string.IsNullOrWhiteSpace(text))
                    {
                        ValidateMaxLength(text, MaxTextLength, "El contenido de un tema");
                        AddBlock(blocks, type == GuideBlockType.Heading
                            ? GuideBlock.Heading(text)
                            : GuideBlock.Paragraph(text));
                    }
                }

                break;

            default:
                throw new DomainException("'contenido' debe ser un texto o un arreglo de bloques.");
        }

        return blocks;
    }

    private static IReadOnlyList<TrueFalseQuestion> ParseTrueFalse(JsonElement element)
    {
        var questions = new List<TrueFalseQuestion>();

        if (!TryGetProperty(
                element,
                new[] { "verdadero_falso", "verdaderoFalso", "truefalse", "true_false", "vf", "booleanas" },
                out var value) ||
            value.ValueKind != JsonValueKind.Array)
        {
            return questions;
        }

        var index = 0;
        foreach (var raw in value.EnumerateArray())
        {
            index++;

            if (questions.Count >= MaxQuestionsPerTopic)
            {
                throw new DomainException(
                    $"Un tema no puede tener más de {MaxQuestionsPerTopic} preguntas de Verdadero/Falso.");
            }

            if (raw.ValueKind != JsonValueKind.Object)
            {
                throw new DomainException("Cada pregunta de Verdadero/Falso debe ser un objeto JSON.");
            }

            var statement = GetString(raw, "enunciado", "afirmacion", "statement", "pregunta", "texto", "consigna")
                ?? string.Empty;
            var answer = GetTrueFalse(raw, "respuesta", "answer", "correcta", "valor", "es_verdadero")
                ?? throw new DomainException(
                    $"El ítem {index} de Verdadero/Falso no indica 'respuesta' (true/false).");
            var explanation = GetString(raw, "explicacion", "explanation", "feedback", "justificacion", "porque");

            ValidateMaxLength(statement, MaxTextLength, "El enunciado de Verdadero/Falso");
            ValidateMaxLength(explanation, MaxTextLength, "La explicación de Verdadero/Falso");

            questions.Add(new TrueFalseQuestion(statement, answer, explanation));
        }

        return questions;
    }

    private static IReadOnlyList<MultipleChoiceQuestion> ParseMultipleChoice(JsonElement element)
    {
        var questions = new List<MultipleChoiceQuestion>();

        if (!TryGetProperty(
                element,
                new[] { "multiple_choice", "multipleChoice", "multiple", "mc", "opciones_multiples", "eleccion_multiple" },
                out var value) ||
            value.ValueKind != JsonValueKind.Array)
        {
            return questions;
        }

        var index = 0;
        foreach (var raw in value.EnumerateArray())
        {
            index++;

            if (questions.Count >= MaxQuestionsPerTopic)
            {
                throw new DomainException(
                    $"Un tema no puede tener más de {MaxQuestionsPerTopic} preguntas de Multiple Choice.");
            }

            if (raw.ValueKind != JsonValueKind.Object)
            {
                throw new DomainException("Cada pregunta de Multiple Choice debe ser un objeto JSON.");
            }

            var prompt = GetString(raw, "enunciado", "pregunta", "prompt", "consigna", "texto") ?? string.Empty;
            var options = GetStringArray(raw, "opciones", "options", "alternativas");
            var explanation = GetString(raw, "explicacion", "explanation", "feedback", "justificacion", "porque");
            var correctIndex = GetInt(raw, "indice", "index", "correcta_indice");
            var answer = GetString(raw, "respuesta", "answer", "correcta", "opcion_correcta");

            ValidateMaxLength(prompt, MaxTextLength, "El enunciado de Multiple Choice");
            ValidateMaxLength(explanation, MaxTextLength, "La explicación de Multiple Choice");
            ValidateMaxLength(answer, MaxTextLength, "La respuesta de Multiple Choice");
            ValidateOptions(options, "Una pregunta de Multiple Choice");

            if (correctIndex is null && string.IsNullOrWhiteSpace(answer))
            {
                throw new DomainException($"La pregunta {index} de Multiple Choice no indica 'respuesta'.");
            }

            correctIndex ??= ResolveOptionIndex(options, answer!);

            questions.Add(new MultipleChoiceQuestion(prompt, options, correctIndex.Value, explanation));
        }

        return questions;
    }

    /// <summary>Busca la opción respondida por texto; si no coincide, intenta interpretarla como índice.</summary>
    private static int ResolveOptionIndex(IReadOnlyList<string> options, string answer)
    {
        for (var index = 0; index < options.Count; index++)
        {
            if (AnswerNormalizer.Matches(options[index], answer))
            {
                return index;
            }
        }

        if (int.TryParse(answer.Trim(), out var numeric))
        {
            return numeric;
        }

        throw new DomainException($"La respuesta '{answer}' no figura entre las opciones de la pregunta.");
    }

    private static void AddBlock(List<GuideBlock> blocks, GuideBlock block)
    {
        if (blocks.Count >= MaxBlocksPerTopic)
        {
            throw new DomainException(
                $"Un tema no puede tener más de {MaxBlocksPerTopic} bloques de contenido.");
        }

        blocks.Add(block);
    }

    private static void ValidateTextList(IReadOnlyList<string> values, int maxCount, string label)
    {
        if (values.Count > maxCount)
        {
            throw new DomainException($"{label} no puede tener más de {maxCount} elementos.");
        }

        if (values.Any(value => (value?.Length ?? 0) > MaxTextLength))
        {
            throw new DomainException(
                $"{label} tiene un elemento que supera los {MaxTextLength} caracteres.");
        }
    }

    private static void ValidateOptions(IReadOnlyList<string> options, string context)
    {
        if (options.Count > MaxOptions)
        {
            throw new DomainException($"{context} no puede tener más de {MaxOptions} opciones.");
        }

        if (options.Any(option => (option?.Length ?? 0) > MaxOptionLength))
        {
            throw new DomainException(
                $"{context} tiene una opción que supera los {MaxOptionLength} caracteres.");
        }
    }

    private static void ValidateMaxLength(string? value, int maxLength, string label)
    {
        if ((value?.Length ?? 0) > maxLength)
        {
            throw new DomainException($"{label} no puede superar los {maxLength} caracteres.");
        }
    }

    private static GuideBlockType? MapBlockType(string? raw) => (raw ?? string.Empty).Trim().ToLowerInvariant() switch
    {
        "subtitulo" or "heading" or "titulo" or "encabezado" => GuideBlockType.Heading,
        "parrafo" or "paragraph" or "texto" or "p" => GuideBlockType.Paragraph,
        "lista" or "list" or "bullets" or "vinetas" or "viñetas" => GuideBlockType.List,
        _ => null
    };

    private static GuideBlockType InferBlockType(JsonElement element, IReadOnlyList<string> items)
    {
        if (items.Count > 0 && !HasAnyProperty(element, "texto", "text"))
        {
            return GuideBlockType.List;
        }

        return GuideBlockType.Paragraph;
    }

    private static bool? GetTrueFalse(JsonElement element, params string[] names)
    {
        if (!TryGetProperty(element, names, out var value))
        {
            return null;
        }

        return value.ValueKind switch
        {
            JsonValueKind.True => true,
            JsonValueKind.False => false,
            JsonValueKind.Number when value.TryGetInt32(out var number) => number != 0,
            JsonValueKind.String => GuideAnswerParser.TryParseTrueFalse(value.GetString()),
            _ => null
        };
    }

    private static bool HasAnyProperty(JsonElement element, params string[] names) =>
        names.Any(name => TryGetProperty(element, new[] { name }, out _));

    private static bool TryGetProperty(JsonElement element, string[] names, out JsonElement value)
    {
        value = default;
        if (element.ValueKind != JsonValueKind.Object)
        {
            return false;
        }

        foreach (var name in names)
        {
            if (element.TryGetProperty(name, out value))
            {
                return true;
            }

            foreach (var property in element.EnumerateObject())
            {
                if (string.Equals(property.Name, name, StringComparison.OrdinalIgnoreCase))
                {
                    value = property.Value;
                    return true;
                }
            }
        }

        return false;
    }

    private static string? GetString(JsonElement element, params string[] names)
    {
        if (!TryGetProperty(element, names, out var value))
        {
            return null;
        }

        return value.ValueKind switch
        {
            JsonValueKind.String => value.GetString(),
            JsonValueKind.Number => value.ToString(),
            JsonValueKind.True => "true",
            JsonValueKind.False => "false",
            _ => null
        };
    }

    private static int? GetInt(JsonElement element, params string[] names)
    {
        if (!TryGetProperty(element, names, out var value))
        {
            return null;
        }

        return value.ValueKind switch
        {
            JsonValueKind.Number when value.TryGetInt32(out var number) => number,
            JsonValueKind.String when int.TryParse(value.GetString(), out var parsed) => parsed,
            _ => null
        };
    }

    private static IReadOnlyList<string> GetStringArray(JsonElement element, params string[] names)
    {
        if (!TryGetProperty(element, names, out var value))
        {
            return Array.Empty<string>();
        }

        if (value.ValueKind == JsonValueKind.String)
        {
            var single = value.GetString();
            return string.IsNullOrWhiteSpace(single) ? Array.Empty<string>() : new[] { single };
        }

        if (value.ValueKind != JsonValueKind.Array)
        {
            return Array.Empty<string>();
        }

        return value.EnumerateArray()
            .Select(item => item.ValueKind == JsonValueKind.String ? item.GetString() : item.ToString())
            .Where(item => !string.IsNullOrWhiteSpace(item))
            .Select(item => item!)
            .ToList();
    }
}
