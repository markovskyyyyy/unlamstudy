using FluentAssertions;
using UnlamStudy.Domain.Enums;
using UnlamStudy.Domain.Exceptions;
using UnlamStudy.Domain.Exams;

namespace UnlamStudy.Domain.Tests.Exams;

public class ExamJsonTests
{
    private const string CanonicalJson = """
    {
      "evaluacion": "Práctica Extra - Mid-Term exam I",
      "descripcion": "Equality, Diversity and Inclusion",
      "tipo": "parcial_1",
      "modelo": 1,
      "escala": "unlam_ingles",
      "secciones": [
        {
          "id": "a",
          "tipo": "cloze_choice",
          "instruccion": "Complete the blanks with the appropriate option.",
          "puntos": 3,
          "texto": "The University of Nottingham …(1)… a community where everyone …(2)…",
          "items": [
            { "n": 1, "opciones": ["are", "is", "am"], "respuesta": "is" },
            { "n": 2, "opciones": ["can contribute", "will contribute", "contributes"], "respuesta": "can contribute" }
          ]
        },
        {
          "id": "b",
          "tipo": "matching",
          "instruccion": "Match the columns. There is an extra option.",
          "puntos": 3,
          "opciones": ["a leading journal editor.", "born in 1819.", "an extra distractor."],
          "items": [
            { "n": 1, "origen": "She became", "respuesta": "a leading journal editor." },
            { "n": 2, "origen": "She was born", "respuesta": "born in 1819." }
          ]
        },
        {
          "id": "c",
          "tipo": "unscramble",
          "instruccion": "Unjumble the following questions.",
          "puntos": 6,
          "items": [
            { "tokens": ["does", "it", "happen", "in", "argentine", "universities"], "respuesta": "Does it happen in Argentine universities?" }
          ]
        },
        {
          "id": "d",
          "tipo": "dialogue",
          "instruccion": "Complete the dialogue.",
          "puntos": 2,
          "banco": ["Where is there gender bias?", "How do you know that?"],
          "guion": [
            { "rol": "A", "texto": "In your opinion, are universities inclusive?" },
            { "rol": "B", "texto": "Well, for example, there is gender bias." },
            { "rol": "A", "hueco": true, "respuesta": "Where is there gender bias?" },
            { "rol": "A", "hueco": true, "respuesta": "How do you know that?" }
          ]
        },
        {
          "id": "e",
          "tipo": "open",
          "instruccion": "Complete with ideas.",
          "puntos": 6,
          "autoevaluacion": true,
          "items": [
            { "enunciado": "State-run universities …", "modelo": "are sometimes more inclusive." }
          ]
        }
      ]
    }
    """;

    [Fact]
    public void Parse_ShouldExtractMetadataAndSections()
    {
        var imported = ExamJson.Parse(CanonicalJson);

        imported.Type.Should().Be(ExamType.Parcial1);
        imported.Title.Should().Be("Práctica Extra - Mid-Term exam I");
        imported.Model.Should().Be(1);
        imported.Document.Sections.Should().HaveCount(5);
        imported.Document.Scale.Name.Should().Be(GradeScale.EnglishName);
        imported.Document.ItemCount.Should().Be(8);
    }

    [Fact]
    public void Parse_ShouldAssignSequentialItemKeys()
    {
        var imported = ExamJson.Parse(CanonicalJson);

        imported.Document.Items.Select(item => item.Key)
            .Should().BeEquivalentTo(new[] { "a:1", "a:2", "b:1", "b:2", "c:1", "d:1", "d:2", "e:1" });
    }

    [Fact]
    public void Parse_ShouldMarkOnlyOpenSectionAsSelfAssessed()
    {
        var imported = ExamJson.Parse(CanonicalJson);

        var open = imported.Document.Sections.Single(section => section.Id == "e");
        open.Items.Should().OnlyContain(item => item.SelfAssessed);
        imported.Document.Items.Count(item => item.SelfAssessed).Should().Be(1);
    }

    [Theory]
    [InlineData("options")]
    [InlineData("opciones")]
    public void Parse_ShouldAcceptOptionAliases(string optionKey)
    {
        var json = $$"""
        { "secciones": [ { "id": "a", "tipo": "multiple_choice",
          "items": [ { "n": 1, "{{optionKey}}": ["meet", "met", "meets"], "respuesta": "met" } ] } ] }
        """;

        var imported = ExamJson.Parse(json);

        imported.Document.Sections.Single().Items.Single().Options.Should().Contain("met");
    }

    [Fact]
    public void Parse_ShouldAcceptStringItemsInUnscramble()
    {
        var json = """
        { "secciones": [ { "id": "c", "tipo": "unscramble",
          "preguntas_desordenadas": [ "What did she do?" ] } ] }
        """;

        var imported = ExamJson.Parse(json);

        imported.Document.Sections.Single().Items.Single().Expected.Should().Be("What did she do?");
    }

    [Fact]
    public void Parse_WhenAnswerNotAmongOptions_ShouldThrow()
    {
        var json = """
        { "secciones": [ { "id": "a", "tipo": "multiple_choice",
          "items": [ { "n": 1, "opciones": ["meet", "met"], "respuesta": "meets" } ] } ] }
        """;

        var act = () => ExamJson.Parse(json);

        act.Should().Throw<DomainException>().WithMessage("*no figura entre las opciones*");
    }

    [Fact]
    public void Parse_WhenAnswerMissing_ShouldThrow()
    {
        var json = """
        { "secciones": [ { "id": "a", "tipo": "multiple_choice", "items": [ { "n": 1, "opciones": ["a", "b"] } ] } ] }
        """;

        var act = () => ExamJson.Parse(json);

        act.Should().Throw<DomainException>().WithMessage("*sin 'respuesta'*");
    }

    [Fact]
    public void Parse_WithInvalidJson_ShouldThrow()
    {
        var act = () => ExamJson.Parse("{ not json");

        act.Should().Throw<DomainException>().WithMessage("*no es válido*");
    }

    [Fact]
    public void Parse_WithoutSections_ShouldThrow()
    {
        var act = () => ExamJson.Parse("""{ "evaluacion": "x" }""");

        act.Should().Throw<DomainException>().WithMessage("*secciones*");
    }

    [Fact]
    public void Parse_WithExercisesFormat_ShouldBuildOpenSectionsWithIncisos()
    {
        var json = """
        {
          "titulo": "Práctica de matemática",
          "tipo": "parcial_1",
          "ejercicios": [
            {
              "numero": 1,
              "enunciado": "Sean los vectores u = (2, -1, -2) y v = (k - 1, -k, -2).",
              "incisos": [
                {
                  "inciso": "a",
                  "descripcion": "Hallar k para que ||proj_v u|| = 4/3.",
                  "solucion": "k = 2/7 o k = -22/7."
                },
                { "inciso": "b", "descripcion": "Hallar ||w|| si (w - 2v) es ortogonal a (w + 2v)." }
              ]
            },
            {
              "numero": 2,
              "enunciado": "Dados los puntos A, B y C.",
              "incisos": [
                { "descripcion": "Hallar el área del triángulo ABC.", "respuesta": "Área = √6/2." }
              ]
            }
          ]
        }
        """;

        var imported = ExamJson.Parse(json);

        imported.Title.Should().Be("Práctica de matemática");
        imported.Type.Should().Be(ExamType.Parcial1);

        var sections = imported.Document.Sections;
        sections.Should().HaveCount(2);
        sections.Should().OnlyContain(section => section.Type == ExamSectionType.Open);
        sections.Should().OnlyContain(section => section.Items.All(item => item.SelfAssessed));

        var first = sections[0];
        first.Id.Should().Be("1");
        first.Passage.Should().Be("Sean los vectores u = (2, -1, -2) y v = (k - 1, -k, -2).");
        first.Items.Select(item => item.Key).Should().Equal("1:1", "1:2");
        first.Items[0].Prompt.Should().Be("a) Hallar k para que ||proj_v u|| = 4/3.");
        first.Items[0].Expected.Should().Be("k = 2/7 o k = -22/7.");
        first.Items[1].Prompt.Should().Be("b) Hallar ||w|| si (w - 2v) es ortogonal a (w + 2v).");
        first.Items[1].Expected.Should().BeEmpty();

        var second = sections[1];
        second.Items.Single().Prompt.Should().Be("Hallar el área del triángulo ABC.");
        second.Items.Single().Expected.Should().Be("Área = √6/2.");
    }

    [Fact]
    public void Parse_WithDetailedResolution_ShouldBuildProgressiveStepsAndFinalAnswer()
    {
        var json = """
        {
          "ejercicios": [
            {
              "numero": 1,
              "enunciado": "Ejercicio con desarrollo.",
              "incisos": [
                {
                  "inciso": "a",
                  "descripcion": "Hallar x.",
                  "resolucion_detallada": "Paso 1: Se plantea la ecuación.\nPaso 2: Se resuelve.\nRespuesta final: x = 2."
                }
              ]
            }
          ]
        }
        """;

        var imported = ExamJson.Parse(json);

        var item = imported.Document.Sections.Single().Items.Single();
        item.Key.Should().Be("1:1");
        item.Steps.Should().Equal("Se plantea la ecuación.", "Se resuelve.");
        item.Answer.Should().Be("x = 2.");
        // El texto completo se conserva como modelo (fallback y respuesta esperada al corregir).
        item.Expected.Should().Contain("Paso 1: Se plantea la ecuación.");
    }

    [Fact]
    public void Parse_WithExplicitSteps_ShouldPreferThemOverTheText()
    {
        var json = """
        {
          "ejercicios": [
            {
              "incisos": [
                {
                  "inciso": "a",
                  "descripcion": "Calcular.",
                  "pasos": ["Paso 1: Primero.", "Segundo sin prefijo."],
                  "respuesta_final": "det = 0"
                }
              ]
            }
          ]
        }
        """;

        var item = ExamJson.Parse(json).Document.Sections.Single().Items.Single();

        item.Steps.Should().Equal("Primero.", "Segundo sin prefijo.");
        item.Answer.Should().Be("det = 0");
        item.Expected.Should().Be("Primero.\n\nSegundo sin prefijo.");
    }

    [Fact]
    public void Parse_WithExercisesFormatAndNoMetadata_ShouldUseDefaults()
    {
        var json = """
        { "ejercicios": [ { "enunciado": "Resolver.", "incisos": [ { "inciso": "a", "descripcion": "Calcular." } ] } ] }
        """;

        var imported = ExamJson.Parse(json);

        imported.Title.Should().Be("Práctica de desarrollo");
        imported.Description.Should().NotBeNullOrWhiteSpace();
        imported.Document.Sections.Should().ContainSingle().Which.Id.Should().Be("1");
        imported.Document.Sections[0].Items.Single().Prompt.Should().Be("a) Calcular.");
    }

    [Fact]
    public void Parse_WhenExercisesIsNotArray_ShouldThrow()
    {
        var act = () => ExamJson.Parse("""{ "ejercicios": 5 }""");

        act.Should().Throw<DomainException>().WithMessage("*'ejercicios' debe ser un arreglo*");
    }

    [Fact]
    public void Serialize_AndParse_WithExercisesFormat_ShouldPreserveResolutions()
    {
        var json = """
        {
          "ejercicios": [
            {
              "numero": 1,
              "enunciado": "Primer enunciado.",
              "incisos": [
                { "inciso": "a", "descripcion": "Inciso a.", "solucion": "Solución a." },
                { "inciso": "b", "descripcion": "Inciso b.", "solucion": "Solución b." }
              ]
            }
          ]
        }
        """;

        var imported = ExamJson.Parse(json);
        var roundTripped = ExamJson.ParseDocument(ExamSerializer.ToJson(imported.Document));

        roundTripped.Sections.Should().ContainSingle();
        roundTripped.Sections[0].Passage.Should().Be("Primer enunciado.");
        roundTripped.Items.Select(item => item.Key).Should().Equal("1:1", "1:2");
        roundTripped.Items.Select(item => item.Prompt).Should().Equal("a) Inciso a.", "b) Inciso b.");
        roundTripped.Items.Select(item => item.Expected).Should().Equal("Solución a.", "Solución b.");
        roundTripped.Items.Should().OnlyContain(item => item.SelfAssessed);
    }

    [Fact]
    public void Serialize_AndParse_WithStepsAndFinalAnswer_ShouldRoundTrip()
    {
        var json = """
        {
          "ejercicios": [
            {
              "numero": 1,
              "enunciado": "Enunciado.",
              "incisos": [
                {
                  "inciso": "a",
                  "descripcion": "Calcular x.",
                  "pasos": ["Primero.", "Segundo."],
                  "respuesta_final": "x = 2"
                }
              ]
            }
          ]
        }
        """;

        var imported = ExamJson.Parse(json);
        var roundTripped = ExamJson.ParseDocument(ExamSerializer.ToJson(imported.Document));

        var item = roundTripped.Sections.Single().Items.Single();
        item.Prompt.Should().Be("a) Calcular x.");
        item.Steps.Should().Equal("Primero.", "Segundo.");
        item.Answer.Should().Be("x = 2");
        item.Expected.Should().Be("Primero.\n\nSegundo.");
    }

    [Fact]
    public void Serialize_AndParse_ShouldRoundTrip()
    {
        var imported = ExamJson.Parse(CanonicalJson);

        var json = ExamSerializer.ToJson(imported.Document);
        var roundTripped = ExamJson.ParseDocument(json);

        roundTripped.ItemCount.Should().Be(imported.Document.ItemCount);
        roundTripped.Scale.Name.Should().Be(imported.Document.Scale.Name);
        roundTripped.Sections.Select(section => section.Id)
            .Should().Equal(imported.Document.Sections.Select(section => section.Id));

        // La corrección debe arrojar el mismo resultado tras el round-trip.
        var answers = new[]
        {
            new ExamAnswer("a:1", "is"),
            new ExamAnswer("b:1", "a leading journal editor."),
            new ExamAnswer("c:1", "does it happen in argentine universities")
        };
        var before = imported.Document.Grade(answers);
        var after = roundTripped.Grade(answers);
        after.Score.Should().Be(before.Score);
        after.Percentage.Should().Be(before.Percentage);
    }

    [Fact]
    public void Parse_ShouldSupportCustomBands()
    {
        var json = """
        { "escala": { "bandas": [ { "min": 0, "max": 59, "nota": 2 }, { "min": 60, "max": 100, "nota": 8 } ] },
          "secciones": [ { "id": "a", "tipo": "multiple_choice",
            "items": [ { "n": 1, "opciones": ["a", "b"], "respuesta": "a" } ] } ] }
        """;

        var imported = ExamJson.Parse(json);

        imported.Document.Scale.IsBandBased.Should().BeTrue();
        imported.Document.Scale.GradeFor(70).Should().Be(8);
    }

    [Fact]
    public void Parse_WhenJsonExceedsMaximumLength_ShouldThrow()
    {
        var json = "{" + new string(' ', ExamJson.MaxJsonLength) + "}";

        var act = () => ExamJson.Parse(json);

        act.Should().Throw<DomainException>().WithMessage("*no puede superar*");
    }

    [Fact]
    public void Parse_WhenTitleExceedsMaximumLength_ShouldThrow()
    {
        var json = $$"""
        {
          "evaluacion": "{{new string('x', ExamJson.MaxTitleLength + 1)}}",
          "secciones": [ { "id": "a", "items": [ { "respuesta": "a" } ] } ]
        }
        """;

        var act = () => ExamJson.Parse(json);

        act.Should().Throw<DomainException>().WithMessage("*título del examen*");
    }

    [Fact]
    public void Parse_WhenDescriptionExceedsMaximumLength_ShouldThrow()
    {
        var json = $$"""
        {
          "descripcion": "{{new string('x', ExamJson.MaxDescriptionLength + 1)}}",
          "secciones": [ { "id": "a", "items": [ { "respuesta": "a" } ] } ]
        }
        """;

        var act = () => ExamJson.Parse(json);

        act.Should().Throw<DomainException>().WithMessage("*descripción del examen*");
    }

    [Fact]
    public void Parse_WhenTooManySections_ShouldThrow()
    {
        var sections = string.Join(", ", Enumerable.Range(0, ExamJson.MaxSections + 1)
            .Select(index => $$"""{ "id": "s{{index}}", "items": [ { "respuesta": "a" } ] }"""));
        var json = $$"""{ "secciones": [ {{sections}} ] }""";

        var act = () => ExamJson.Parse(json);

        act.Should().Throw<DomainException>().WithMessage("*más de 50 secciones*");
    }

    [Fact]
    public void Parse_WhenSectionHasTooManyItems_ShouldThrow()
    {
        var items = string.Join(", ", Enumerable.Repeat("""{ "respuesta": "a" }""", ExamJson.MaxItemsPerSection + 1));
        var json = $$"""{ "secciones": [ { "id": "a", "items": [ {{items}} ] } ] }""";

        var act = () => ExamJson.Parse(json);

        act.Should().Throw<DomainException>().WithMessage("*no puede tener más de 200 ítems*");
    }

    [Fact]
    public void Parse_WhenExamHasTooManyItemsInTotal_ShouldThrow()
    {
        static string Section(string id, int count) =>
            $$"""{ "id": "{{id}}", "items": [ {{string.Join(", ", Enumerable.Repeat("""{ "respuesta": "a" }""", count))}} ] }""";

        var json = $$"""
        {
          "secciones": [
            {{Section("a", 200)}},
            {{Section("b", 200)}},
            {{Section("c", 101)}}
          ]
        }
        """;

        var act = () => ExamJson.Parse(json);

        act.Should().Throw<DomainException>().WithMessage("*más de 500 ítems en total*");
    }

    [Fact]
    public void Parse_WhenSectionIdExceedsMaximumLength_ShouldThrow()
    {
        var json = $$"""
        {
          "secciones": [ { "id": "{{new string('a', ExamJson.MaxSectionIdLength + 1)}}",
            "items": [ { "respuesta": "a" } ] } ]
        }
        """;

        var act = () => ExamJson.Parse(json);

        act.Should().Throw<DomainException>().WithMessage("*id de la sección*");
    }

    [Fact]
    public void Parse_WhenInstructionExceedsMaximumLength_ShouldThrow()
    {
        var json = $$"""
        {
          "secciones": [ { "id": "a",
            "instruccion": "{{new string('x', ExamJson.MaxInstructionLength + 1)}}",
            "items": [ { "respuesta": "a" } ] } ]
        }
        """;

        var act = () => ExamJson.Parse(json);

        act.Should().Throw<DomainException>().WithMessage("*instrucción de la sección*");
    }

    [Fact]
    public void Parse_WhenPassageExceedsMaximumLength_ShouldThrow()
    {
        var json = $$"""
        {
          "secciones": [ { "id": "a",
            "texto": "{{new string('x', ExamJson.MaxPassageLength + 1)}}",
            "items": [ { "respuesta": "a" } ] } ]
        }
        """;

        var act = () => ExamJson.Parse(json);

        act.Should().Throw<DomainException>().WithMessage("*texto de apoyo de la sección*");
    }

    [Fact]
    public void Parse_WhenItemHasTooManyOptions_ShouldThrow()
    {
        var options = string.Join(", ", Enumerable.Range(0, ExamJson.MaxOptions + 1).Select(index => $"\"o{index}\""));
        var json = $$"""
        {
          "secciones": [ { "id": "a", "items": [ { "opciones": [ {{options}} ], "respuesta": "o0" } ] } ]
        }
        """;

        var act = () => ExamJson.Parse(json);

        act.Should().Throw<DomainException>().WithMessage("*más de 20 opciones*");
    }

    [Fact]
    public void Parse_WhenOptionExceedsMaximumLength_ShouldThrow()
    {
        var json = $$"""
        {
          "secciones": [ { "id": "a", "items": [ {
            "opciones": ["a", "{{new string('b', ExamJson.MaxOptionLength + 1)}}"], "respuesta": "a" } ] } ]
        }
        """;

        var act = () => ExamJson.Parse(json);

        act.Should().Throw<DomainException>().WithMessage("*supera los 1000 caracteres*");
    }

    [Fact]
    public void Parse_WhenItemPromptExceedsMaximumLength_ShouldThrow()
    {
        var json = $$"""
        {
          "secciones": [ { "id": "a", "items": [ {
            "enunciado": "{{new string('x', ExamJson.MaxTextLength + 1)}}", "respuesta": "a" } ] } ]
        }
        """;

        var act = () => ExamJson.Parse(json);

        act.Should().Throw<DomainException>().WithMessage("*enunciado del ítem*");
    }

    [Fact]
    public void Parse_WhenResolutionHasTooManySteps_ShouldThrow()
    {
        var steps = string.Join(", ", Enumerable.Repeat("\"Paso.\"", ExamJson.MaxSteps + 1));
        var json = $$"""
        {
          "secciones": [ { "id": "e", "tipo": "open",
            "items": [ { "enunciado": "Resolver.", "pasos": [ {{steps}} ] } ] } ]
        }
        """;

        var act = () => ExamJson.Parse(json);

        act.Should().Throw<DomainException>().WithMessage("*más de 100 pasos*");
    }

    [Fact]
    public void Parse_WhenResolutionStepExceedsMaximumLength_ShouldThrow()
    {
        var json = $$"""
        {
          "secciones": [ { "id": "e", "tipo": "open",
            "items": [ { "enunciado": "Resolver.",
              "pasos": [ "{{new string('p', ExamJson.MaxStepLength + 1)}}" ] } ] } ]
        }
        """;

        var act = () => ExamJson.Parse(json);

        act.Should().Throw<DomainException>().WithMessage("*paso de la resolución*");
    }

    [Fact]
    public void Parse_WhenDialogueHasTooManyTurns_ShouldThrow()
    {
        var turns = string.Join(", ", Enumerable.Repeat("""{ "texto": "Hola." }""", ExamJson.MaxDialogueTurns + 1));
        var json = $$"""
        {
          "secciones": [ { "id": "d", "tipo": "dialogo", "guion": [ {{turns}} ] } ]
        }
        """;

        var act = () => ExamJson.Parse(json);

        act.Should().Throw<DomainException>().WithMessage("*más de 200 turnos*");
    }

    [Fact]
    public void Parse_WhenScaleHasTooManyBands_ShouldThrow()
    {
        var bands = string.Join(", ", Enumerable.Repeat("""{ "min": 0, "max": 100, "nota": 10 }""", ExamJson.MaxScaleBands + 1));
        var json = $$"""
        {
          "escala": { "bandas": [ {{bands}} ] },
          "secciones": [ { "id": "a", "items": [ { "respuesta": "a" } ] } ]
        }
        """;

        var act = () => ExamJson.Parse(json);

        act.Should().Throw<DomainException>().WithMessage("*más de 50 bandas*");
    }
}
