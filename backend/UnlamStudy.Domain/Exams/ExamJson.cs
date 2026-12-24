using System.Text.Json;
using System.Text.Json.Nodes;
using UnlamStudy.Domain.Enums;
using UnlamStudy.Domain.Exceptions;

namespace UnlamStudy.Domain.Exams;

/// <summary>Resultado de interpretar el JSON de un examen subido por un alumno.</summary>
public sealed record ImportedExam(
    ExamType Type,
    string Title,
    string Description,
    int Model,
    ExamDocument Document);

/// <summary>
/// Lector/escritor del JSON de exámenes.
/// <see cref="Parse"/> es tolerante (acepta alias y formatos alternativos, incluido el formato
/// "de desarrollo" con 'ejercicios' e 'incisos' para materias como matemática);
/// <see cref="ExamDocument.ToJson"/> emite la forma canónica, que vuelve a parsearse sin pérdida.
/// </summary>
public static class ExamJson
{
    public const int MaxJsonLength = 1_000_000;
    public const int MaxTitleLength = 200;
    public const int MaxDescriptionLength = 1000;
    public const int MaxSections = 50;
    public const int MaxItemsPerSection = 200;
    public const int MaxTotalItems = 500;
    public const int MaxSectionIdLength = 80;
    public const int MaxInstructionLength = 4000;
    public const int MaxPassageLength = 50_000;
    public const int MaxOptions = 20;
    public const int MaxOptionLength = 1000;
    public const int MaxTextLength = 20_000;
    public const int MaxSteps = 100;
    public const int MaxStepLength = 4000;
    public const int MaxDialogueTurns = 200;
    public const int MaxScaleBands = 50;

    private const string DefaultExerciseTitle = "Práctica de desarrollo";

    private const string DefaultExerciseDescription =
        "Ejercicios de desarrollo: resolvé cada inciso, compará con la resolución y autoevaluáte.";

    private const string DefaultExerciseInstruction =
        "Resolvé cada inciso y después compará con la resolución.";

    public static ImportedExam Parse(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            throw new DomainException("El examen está vacío: se esperaba un objeto JSON.");
        }

        if (json.Length > MaxJsonLength)
        {
            throw new DomainException(
                $"El JSON del examen no puede superar los {MaxJsonLength} caracteres.");
        }

        JsonDocument parsed;
        try
        {
            parsed = JsonDocument.Parse(json);
        }
        catch (JsonException ex)
        {
            throw new DomainException($"El JSON del examen no es válido: {ex.Message}");
        }

        using (parsed)
        {
            var root = parsed.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                throw new DomainException("El examen debe ser un objeto JSON con 'secciones' o 'ejercicios'.");
            }

            // Formato "de desarrollo" (matemática, física, etc.): en lugar de secciones con ítems
            // y respuestas cortas, trae ejercicios con incisos y sus resoluciones para autoevaluar.
            var exerciseFormat =
                !HasAnyProperty(root, "secciones", "sections") && HasAnyProperty(root, "ejercicios", "problemas");

            var type = MapExamType(GetString(root, "tipo", "type"));
            var title = (GetString(root, "evaluacion", "titulo", "title", "nombre")
                ?? (exerciseFormat ? DefaultExerciseTitle : string.Empty)).Trim();
            var description = (GetString(root, "descripcion", "description")
                ?? (exerciseFormat ? DefaultExerciseDescription : string.Empty)).Trim();

            ValidateMaxLength(title, MaxTitleLength, "El título del examen");
            ValidateMaxLength(description, MaxDescriptionLength, "La descripción del examen");

            var model = GetInt(root, "modelo", "model") ?? 0;
            var scale = ParseScale(root);
            var sections = ParseSections(root);

            var document = new ExamDocument(sections, scale);

            return new ImportedExam(type, title, description, model, document);
        }
    }

    /// <summary>Interpreta la forma canónica persistida (solo escala + secciones).</summary>
    public static ExamDocument ParseDocument(string? json) => Parse(json).Document;

    private static GradeScale ParseScale(JsonElement root)
    {
        if (!TryGetProperty(root, new[] { "escala", "scale", "escala_notas" }, out var scale))
        {
            return GradeScale.Percentage;
        }

        if (scale.ValueKind == JsonValueKind.String)
        {
            return GradeScale.FromName(scale.GetString());
        }

        if (scale.ValueKind == JsonValueKind.Object &&
            TryGetProperty(scale, new[] { "bandas", "bands", "tramos" }, out var bands) &&
            bands.ValueKind == JsonValueKind.Array)
        {
            if (bands.GetArrayLength() > MaxScaleBands)
            {
                throw new DomainException(
                    $"La escala no puede tener más de {MaxScaleBands} bandas.");
            }

            var parsedBands = new List<GradeBand>();
            foreach (var band in bands.EnumerateArray())
            {
                var min = GetInt(band, "min", "desde", "desde_pct") ?? 0;
                var max = GetInt(band, "max", "hasta", "hasta_pct") ?? 100;
                var grade = GetInt(band, "nota", "grade", "valor") ?? 0;
                parsedBands.Add(new GradeBand(min, max, grade));
            }

            if (parsedBands.Count > 0)
            {
                var name = GetString(scale, "nombre", "name") ?? "personalizada";
                var description = GetString(scale, "descripcion", "description") ?? "Escala personalizada.";
                return new GradeScale(name, description, parsedBands);
            }
        }

        return GradeScale.Percentage;
    }

    private static IReadOnlyList<ExamSection> ParseSections(JsonElement root)
    {
        if (!TryGetProperty(root, new[] { "secciones", "sections" }, out var sectionsElement))
        {
            if (TryGetProperty(root, new[] { "ejercicios", "problemas" }, out var exercisesElement))
            {
                return ParseExerciseSections(exercisesElement);
            }

            throw new DomainException("El examen no contiene 'secciones' ni 'ejercicios'.");
        }

        var sections = new List<ExamSection>();

        if (sectionsElement.ValueKind == JsonValueKind.Array)
        {
            if (sectionsElement.GetArrayLength() > MaxSections)
            {
                throw new DomainException(
                    $"El examen no puede tener más de {MaxSections} secciones.");
            }

            var index = 0;
            foreach (var element in sectionsElement.EnumerateArray())
            {
                index++;
                sections.Add(ParseSection(element, DefaultSectionId(index)));
            }
        }
        else if (sectionsElement.ValueKind == JsonValueKind.Object)
        {
            foreach (var property in sectionsElement.EnumerateObject())
            {
                if (sections.Count >= MaxSections)
                {
                    throw new DomainException(
                        $"El examen no puede tener más de {MaxSections} secciones.");
                }

                sections.Add(ParseSection(property.Value, property.Name));
            }
        }
        else
        {
            throw new DomainException("'secciones' debe ser un arreglo o un objeto de secciones.");
        }

        if (sections.Count == 0)
        {
            throw new DomainException("El examen no contiene secciones válidas.");
        }

        EnsureTotalItems(sections);

        return sections;
    }

    private static ExamSection ParseSection(JsonElement element, string fallbackId)
    {
        if (element.ValueKind != JsonValueKind.Object)
        {
            throw new DomainException("Cada sección debe ser un objeto JSON.");
        }

        var id = GetString(element, "id", "seccion", "section", "letra") ?? fallbackId;
        var instruction = GetString(element, "instruccion", "instruction", "consigna") ?? string.Empty;
        var points = GetInt(element, "puntos", "points", "puntos_por_item", "pointsPerItem") ?? 1;
        var passage = GetString(element, "texto", "text", "passage", "lectura");
        var type = MapSectionType(GetString(element, "tipo", "type")) ?? InferSectionType(element);
        var options = GetStringArray(element, "opciones", "options", "banco", "bank", "destinos", "opciones_derecha");

        ValidateMaxLength(id, MaxSectionIdLength, "El id de la sección");
        ValidateMaxLength(instruction, MaxInstructionLength, "La instrucción de la sección");
        ValidateMaxLength(passage, MaxPassageLength, "El texto de apoyo de la sección");
        ValidateOptions(options, $"La sección '{id}'");

        if (type == ExamSectionType.Dialogue)
        {
            return ParseDialogueSection(element, id, instruction, points, options);
        }

        var items = ParseItems(element, id, type, points, passage, options);

        if (items.Count == 0)
        {
            throw new DomainException($"La sección '{id}' no contiene ítems válidos para el tipo '{type}'.");
        }

        return new ExamSection(id, type, instruction, items, passage, options);
    }

    private static IReadOnlyList<ExamItem> ParseItems(
        JsonElement element,
        string sectionId,
        ExamSectionType type,
        int points,
        string? passage,
        IReadOnlyList<string> options)
    {
        var items = new List<ExamItem>();

        switch (type)
        {
            case ExamSectionType.MultipleChoice:
            case ExamSectionType.ClozeChoice:
            {
                foreach (var raw in EnumerateItems(element, "items", "preguntas", "huecos"))
                {
                    var itemOptions = GetStringArray(raw, "opciones", "options", "alternativas");
                    var answer = GetString(raw, "respuesta", "answer", "correcta", "opcion_correcta");
                    if (string.IsNullOrWhiteSpace(answer))
                    {
                        throw new DomainException(
                            $"En la sección '{sectionId}' (opción múltiple) hay un ítem sin 'respuesta'.");
                    }

                    if (itemOptions.Count > 0 &&
                        !itemOptions.Any(option => AnswerNormalizer.Matches(option, answer)))
                    {
                        throw new DomainException(
                            $"En la sección '{sectionId}' la respuesta '{answer}' no figura entre las opciones.");
                    }

                    var prompt = GetString(raw, "enunciado", "prompt", "texto", "consigna");
                    AddItem(items, sectionId, BuildItem(sectionId, items.Count, prompt, itemOptions, answer, points));
                }

                break;
            }

            case ExamSectionType.Cloze:
            {
                foreach (var raw in EnumerateItems(element, "items", "respuestas", "answers", "huecos"))
                {
                    var answer = raw.ValueKind == JsonValueKind.String
                        ? raw.GetString()
                        : GetString(raw, "respuesta", "answer", "correcta");

                    if (string.IsNullOrWhiteSpace(answer))
                    {
                        throw new DomainException($"En la sección '{sectionId}' (cloze) hay un hueco sin respuesta.");
                    }

                    AddItem(items, sectionId, BuildItem(sectionId, items.Count, null, null, answer!, points));
                }

                break;
            }

            case ExamSectionType.Matching:
            {
                var pairs = EnumerateItems(element, "items", "parejas", "pairs", "pares").ToList();
                var destinos = new List<string>(options);
                if (destinos.Count == 0)
                {
                    destinos.AddRange(pairs
                        .Select(pair => GetString(pair, "destino", "respuesta", "right", "answer") ?? string.Empty)
                        .Where(value => !string.IsNullOrWhiteSpace(value)));
                    var distractors = GetStringArray(element, "distractores", "extras");
                    ValidateOptions(distractors, $"La sección '{sectionId}'");
                    destinos.AddRange(distractors);
                }

                ValidateOptions(destinos, $"La sección '{sectionId}'");

                foreach (var raw in pairs)
                {
                    var origen = GetString(raw, "origen", "left", "prompt", "enunciado") ?? string.Empty;
                    var destino = GetString(raw, "destino", "respuesta", "right", "answer");
                    if (string.IsNullOrWhiteSpace(destino))
                    {
                        throw new DomainException($"En la sección '{sectionId}' (matching) hay una pareja sin destino.");
                    }

                    AddItem(items, sectionId, BuildItem(sectionId, items.Count, origen, null, destino!, points));
                }

                break;
            }

            case ExamSectionType.Unscramble:
            {
                foreach (var raw in EnumerateItems(element, "items", "preguntas_desordenadas", "oraciones", "preguntas"))
                {
                    if (raw.ValueKind == JsonValueKind.String)
                    {
                        var sentence = raw.GetString();
                        if (string.IsNullOrWhiteSpace(sentence))
                        {
                            throw new DomainException($"En la sección '{sectionId}' (unscramble) hay un ítem vacío.");
                        }

                        AddItem(items, sectionId, BuildItem(sectionId, items.Count, null, null, sentence!, points));
                        continue;
                    }

                    var tokens = GetStringArray(raw, "tokens", "palabras", "wordBank", "palabras_desordenadas");
                    ValidateOptions(tokens, $"La sección '{sectionId}'");
                    var answer = GetString(raw, "respuesta", "answer", "orden", "oracion")
                        ?? (tokens.Count > 0 ? string.Join(' ', tokens) : null);
                    if (string.IsNullOrWhiteSpace(answer))
                    {
                        throw new DomainException($"En la sección '{sectionId}' (unscramble) hay un ítem sin respuesta.");
                    }

                    var prompt = tokens.Count > 0 ? string.Join(' ', tokens) : null;
                    AddItem(items, sectionId, BuildItem(sectionId, items.Count, prompt, null, answer!, points));
                }

                break;
            }

            case ExamSectionType.Open:
            {
                foreach (var raw in EnumerateItems(element, "items", "consignas", "ideas", "preguntas"))
                {
                    if (raw.ValueKind == JsonValueKind.String)
                    {
                        var consigna = raw.GetString() ?? string.Empty;
                        AddItem(items, sectionId, BuildItem(sectionId, items.Count, consigna, null, string.Empty, points, true));
                        continue;
                    }

                    var prompt = GetString(raw, "enunciado", "consigna", "texto", "prompt");
                    var model = GetString(
                        raw, "modelo", "solucion", "resolucion", "resolucion_detallada", "desarrollo",
                        "respuesta", "model", "answer") ?? string.Empty;
                    var (steps, finalAnswer) = ReadResolution(raw, model);
                    if (model.Length == 0 && steps.Count > 0)
                    {
                        model = string.Join("\n\n", steps);
                    }

                    AddItem(items, sectionId, BuildItem(
                        sectionId, items.Count, prompt, null, model, points, true, steps, finalAnswer));
                }

                break;
            }
        }

        return items;
    }

    private static ExamSection ParseDialogueSection(
        JsonElement element,
        string id,
        string instruction,
        int points,
        IReadOnlyList<string> options)
    {
        var turns = new List<DialogueTurn>();
        var items = new List<ExamItem>();

        foreach (var raw in EnumerateItems(element, "guion", "dialogo", "turnos", "script"))
        {
            if (turns.Count >= MaxDialogueTurns)
            {
                throw new DomainException(
                    $"La sección '{id}' (diálogo) no puede tener más de {MaxDialogueTurns} turnos.");
            }

            var speaker = GetString(raw, "rol", "speaker", "who", "estudiante") ?? "A";
            var text = GetString(raw, "texto", "text", "line", "linea") ?? string.Empty;
            var answer = GetString(raw, "respuesta", "answer", "pregunta");
            var isBlank = GetBool(raw, "hueco", "blank") ?? !string.IsNullOrWhiteSpace(answer);

            ValidateMaxLength(speaker, MaxTitleLength, "El hablante del diálogo");
            ValidateMaxLength(text, MaxTextLength, "El texto del diálogo");
            ValidateMaxLength(answer, MaxTextLength, "La respuesta del diálogo");

            if (isBlank)
            {
                if (string.IsNullOrWhiteSpace(answer))
                {
                    throw new DomainException($"En la sección '{id}' (diálogo) hay un hueco sin respuesta.");
                }

                var key = $"{id}:{items.Count + 1}";
                AddItem(items, id, new ExamItem(key, null, null, answer!, points));
                turns.Add(new DialogueTurn(speaker, text, key));
                continue;
            }

            turns.Add(new DialogueTurn(speaker, text));
        }

        if (items.Count == 0)
        {
            throw new DomainException($"La sección '{id}' (diálogo) no contiene huecos a completar.");
        }

        var bank = options.Count > 0
            ? options
            : items.Select(item => item.Expected).Distinct().ToList();

        return new ExamSection(id, ExamSectionType.Dialogue, instruction, items, null, bank, turns);
    }

    /// <summary>
    /// Formato "de desarrollo": cada ejercicio es una sección abierta con su enunciado como texto
    /// de apoyo y cada inciso un ítem autoevaluado que puede incluir su resolución ("solucion").
    /// </summary>
    private static IReadOnlyList<ExamSection> ParseExerciseSections(JsonElement element)
    {
        if (element.ValueKind != JsonValueKind.Array)
        {
            throw new DomainException("'ejercicios' debe ser un arreglo de ejercicios.");
        }

        var sections = new List<ExamSection>();
        var index = 0;

        foreach (var exercise in element.EnumerateArray())
        {
            index++;

            if (sections.Count >= MaxSections)
            {
                throw new DomainException(
                    $"El examen no puede tener más de {MaxSections} secciones.");
            }

            if (exercise.ValueKind != JsonValueKind.Object)
            {
                throw new DomainException("Cada ejercicio debe ser un objeto JSON con 'enunciado' e 'incisos'.");
            }

            var id = (GetString(exercise, "numero", "n", "id", "ejercicio") ?? string.Empty).Trim();
            if (id.Length == 0)
            {
                id = index.ToString();
            }

            ValidateMaxLength(id, MaxSectionIdLength, "El id de la sección");

            var passage = GetString(exercise, "enunciado", "consigna", "texto", "descripcion");
            var points = GetInt(exercise, "puntos", "points") ?? 1;
            var instruction = GetString(exercise, "instruccion", "instruction") ?? DefaultExerciseInstruction;
            ValidateMaxLength(passage, MaxPassageLength, "El texto de apoyo de la sección");
            ValidateMaxLength(instruction, MaxInstructionLength, "La instrucción de la sección");
            var items = new List<ExamItem>();

            if (TryGetProperty(exercise, new[] { "incisos", "partes" }, out var incisosElement) &&
                incisosElement.ValueKind != JsonValueKind.Array)
            {
                throw new DomainException($"Los incisos del ejercicio '{id}' deben ser un arreglo.");
            }

            foreach (var raw in EnumerateItems(exercise, "incisos", "partes", "items"))
            {
                if (raw.ValueKind == JsonValueKind.String)
                {
                    AddItem(items, id, BuildItem(id, items.Count, raw.GetString(), null, string.Empty, points, true));
                    continue;
                }

                var label = GetString(raw, "inciso", "letra", "etiqueta", "label");
                var prompt = GetString(raw, "descripcion", "enunciado", "consigna", "texto", "prompt");
                var solution = GetString(
                    raw, "solucion", "resolucion", "resolucion_detallada", "modelo", "desarrollo", "respuesta")
                    ?? string.Empty;
                var itemPoints = GetInt(raw, "puntos", "points") ?? points;
                var (steps, finalAnswer) = ReadResolution(raw, solution);
                if (solution.Length == 0 && steps.Count > 0)
                {
                    solution = string.Join("\n\n", steps);
                }

                AddItem(items, id, BuildItem(
                    id, items.Count, CombineInciso(label, prompt), null, solution, itemPoints, true, steps, finalAnswer));
            }

            if (items.Count == 0)
            {
                var solution = GetString(
                    exercise, "solucion", "resolucion", "resolucion_detallada", "modelo", "respuesta")
                    ?? string.Empty;
                var (steps, finalAnswer) = ReadResolution(exercise, solution);
                if (solution.Length == 0 && steps.Count > 0)
                {
                    solution = string.Join("\n\n", steps);
                }

                AddItem(items, id, BuildItem(id, 0, null, null, solution, points, true, steps, finalAnswer));
            }

            sections.Add(new ExamSection(id, ExamSectionType.Open, instruction, items, passage));
        }

        if (sections.Count == 0)
        {
            throw new DomainException("El examen no contiene ejercicios válidos.");
        }

        EnsureTotalItems(sections);

        return sections;
    }

    private static string? CombineInciso(string? label, string? prompt)
    {
        var cleanLabel = label?.Trim();
        var cleanPrompt = prompt?.Trim();

        if (string.IsNullOrWhiteSpace(cleanLabel))
        {
            return string.IsNullOrWhiteSpace(cleanPrompt) ? null : cleanPrompt;
        }

        return string.IsNullOrWhiteSpace(cleanPrompt) ? $"{cleanLabel})" : $"{cleanLabel}) {cleanPrompt}";
    }

    /// <summary>
    /// Interpreta el desarrollo de un ítem autoevaluado: los pasos explícitos ("pasos") o los
    /// separados del texto de la resolución ("Paso 1:", "Paso 2:", ...), y la respuesta final
    /// explícita ("respuesta_final", "resultado") o la última línea "Respuesta final: ...".
    /// </summary>
    private static (IReadOnlyList<string> Steps, string? Answer) ReadResolution(JsonElement raw, string model)
    {
        var explicitSteps = GetStringArray(raw, "pasos", "steps");
        string? answer = GetString(raw, "respuesta_final", "resultado_final", "resultado", "answer_final");
        var source = model;

        var (extracted, remaining) = ExamResolution.ExtractFinalAnswer(source);
        if (extracted is not null)
        {
            source = remaining;
            answer ??= extracted;
        }

        if (explicitSteps.Count > MaxSteps)
        {
            throw new DomainException(
                $"La resolución no puede tener más de {MaxSteps} pasos.");
        }

        var steps = explicitSteps.Count > 0
            ? explicitSteps
                .SelectMany(step => ExamResolution.SplitSteps(step) is { Count: > 0 } split
                    ? split
                    : new[] { ExamResolution.CleanStep(step) })
                .Where(step => step.Length > 0)
                .ToList()
            : ExamResolution.SplitSteps(source);

        if (steps.Count > MaxSteps)
        {
            throw new DomainException(
                $"La resolución no puede tener más de {MaxSteps} pasos.");
        }

        if (steps.Any(step => step.Length > MaxStepLength))
        {
            throw new DomainException(
                $"Cada paso de la resolución no puede superar los {MaxStepLength} caracteres.");
        }

        ValidateMaxLength(answer, MaxTextLength, "La respuesta final del ítem");

        return (steps, answer);
    }

    private static ExamItem BuildItem(
        string sectionId,
        int index,
        string? prompt,
        IReadOnlyList<string>? options,
        string answer,
        int points,
        bool selfAssessed = false,
        IReadOnlyList<string>? steps = null,
        string? finalAnswer = null)
    {
        ValidateMaxLength(prompt, MaxTextLength, "El enunciado del ítem");
        ValidateMaxLength(answer, MaxTextLength, "La respuesta del ítem");
        ValidateMaxLength(finalAnswer, MaxTextLength, "La respuesta final del ítem");

        if (options is not null)
        {
            ValidateOptions(options, "Un ítem");
        }

        if (steps is not null)
        {
            if (steps.Count > MaxSteps)
            {
                throw new DomainException(
                    $"La resolución no puede tener más de {MaxSteps} pasos.");
            }

            if (steps.Any(step => (step?.Length ?? 0) > MaxStepLength))
            {
                throw new DomainException(
                    $"Cada paso de la resolución no puede superar los {MaxStepLength} caracteres.");
            }
        }

        return new ExamItem(
            $"{sectionId}:{index + 1}",
            prompt,
            options,
            answer,
            points,
            selfAssessed,
            steps,
            finalAnswer);
    }

    private static void AddItem(List<ExamItem> items, string sectionId, ExamItem item)
    {
        if (items.Count >= MaxItemsPerSection)
        {
            throw new DomainException(
                $"La sección '{sectionId}' no puede tener más de {MaxItemsPerSection} ítems.");
        }

        items.Add(item);
    }

    private static void EnsureTotalItems(IReadOnlyList<ExamSection> sections)
    {
        if (sections.Sum(section => section.Items.Count) > MaxTotalItems)
        {
            throw new DomainException(
                $"El examen no puede tener más de {MaxTotalItems} ítems en total.");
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

    private static ExamSectionType? MapSectionType(string? raw) => (raw ?? string.Empty).Trim().ToLowerInvariant() switch
    {
        "multiple_choice" or "multiple-choice" or "multiplechoice" or "opciones_multiples" or "choice"
            or "eleccion_multiple" => ExamSectionType.MultipleChoice,
        "cloze_choice" or "cloze-choice" or "cloze_con_opciones" or "completar_opciones"
            => ExamSectionType.ClozeChoice,
        "cloze" or "texto_cloze" or "completar" or "complete" => ExamSectionType.Cloze,
        "matching" or "emparejamiento" or "match" or "pares" or "relacionar" => ExamSectionType.Matching,
        "unscramble" or "unjumble" or "preguntas_desordenadas" or "ordenar" or "scramble"
            => ExamSectionType.Unscramble,
        "dialogue" or "dialogo" or "conversation" => ExamSectionType.Dialogue,
        "open" or "open_ended" or "ideas" or "abiertas" or "abierto" => ExamSectionType.Open,
        _ => null
    };

    private static ExamSectionType InferSectionType(JsonElement element)
    {
        if (HasAnyProperty(element, "guion", "dialogo", "turnos", "script")) return ExamSectionType.Dialogue;
        if (HasAnyProperty(element, "parejas", "pairs", "pares")) return ExamSectionType.Matching;
        if (HasAnyProperty(element, "consignas", "ideas")) return ExamSectionType.Open;
        if (HasAnyProperty(element, "huecos")) return ExamSectionType.ClozeChoice;
        if (HasAnyProperty(element, "texto", "text") && HasAnyProperty(element, "respuestas", "answers"))
            return ExamSectionType.Cloze;
        return ExamSectionType.MultipleChoice;
    }

    private static ExamType MapExamType(string? raw) => (raw ?? string.Empty).Trim().ToLowerInvariant() switch
    {
        "parcial_1" or "parcial1" or "parcial 1" or "p1" or "1" or "mid-term" or "midterm" or "mid_term"
            => ExamType.Parcial1,
        "parcial_2" or "parcial2" or "parcial 2" or "p2" or "2" => ExamType.Parcial2,
        "recuperatorio" or "recuperacion" or "recu" => ExamType.Recuperatorio,
        "final" => ExamType.Final,
        _ => ExamType.Practica
    };

    private static string DefaultSectionId(int index)
    {
        // 1 -> "a", 2 -> "b", ...
        var letter = (char)('a' + ((index - 1) % 26));
        return index <= 26 ? letter.ToString() : index.ToString();
    }

    private static IEnumerable<JsonElement> EnumerateItems(JsonElement element, params string[] names)
    {
        if (TryGetProperty(element, names, out var value) && value.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in value.EnumerateArray())
            {
                yield return item;
            }
        }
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

    private static bool? GetBool(JsonElement element, params string[] names)
    {
        if (!TryGetProperty(element, names, out var value))
        {
            return null;
        }

        return value.ValueKind switch
        {
            JsonValueKind.True => true,
            JsonValueKind.False => false,
            JsonValueKind.String when bool.TryParse(value.GetString(), out var parsed) => parsed,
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
