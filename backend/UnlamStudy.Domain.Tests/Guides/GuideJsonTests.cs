using FluentAssertions;
using UnlamStudy.Domain.Exceptions;
using UnlamStudy.Domain.Guides;

namespace UnlamStudy.Domain.Tests.Guides;

public class GuideJsonTests
{
    private const string CanonicalJson = """
    {
      "titulo": "Resumen integrador",
      "descripcion": "Ocho temas con lectura y preguntas.",
      "temas": [
        {
          "numero": 1,
          "titulo": "Clasificación de organizaciones",
          "contenido": [
            { "tipo": "subtitulo", "texto": "Según su finalidad" },
            { "tipo": "parrafo", "texto": "Las organizaciones pueden tener fines de lucro o no." },
            { "tipo": "lista", "items": ["S.R.L.", "S.A.", "U.T.E."] }
          ],
          "verdadero_falso": [
            { "enunciado": "Las ONG reparten excedentes.", "respuesta": false, "explicacion": "No los reparten." },
            { "enunciado": "La S.A. es una sociedad de capitales.", "respuesta": true, "explicacion": "Correcto." }
          ],
          "multiple_choice": [
            {
              "enunciado": "¿Qué sector integra la industria?",
              "opciones": ["Primario", "Secundario", "Terciario"],
              "respuesta": "Secundario",
              "explicacion": "Es el sector secundario."
            }
          ]
        },
        {
          "numero": 2,
          "titulo": "Trámites",
          "contenido": [
            { "tipo": "parrafo", "texto": "Los trámites se gestionan en el SIU." }
          ],
          "verdadero_falso": [
            { "enunciado": "El trámite es presencial.", "respuesta": false, "explicacion": "Es online." }
          ]
        }
      ]
    }
    """;

    [Fact]
    public void Parse_ShouldExtractMetadataTopicsAndBlocks()
    {
        var imported = GuideJson.Parse(CanonicalJson);

        imported.Title.Should().Be("Resumen integrador");
        imported.Description.Should().Be("Ocho temas con lectura y preguntas.");
        imported.Document.TopicCount.Should().Be(2);
        imported.Document.QuestionCount.Should().Be(4);

        var first = imported.Document.FindTopic(1)!;
        first.Title.Should().Be("Clasificación de organizaciones");
        first.Content.Should().HaveCount(3);
        first.Content[0].Type.Should().Be(GuideBlockType.Heading);
        first.Content[0].Text.Should().Be("Según su finalidad");
        first.Content[1].Type.Should().Be(GuideBlockType.Paragraph);
        first.Content[2].Type.Should().Be(GuideBlockType.List);
        first.Content[2].Items.Should().Equal("S.R.L.", "S.A.", "U.T.E.");
        first.TrueFalse.Should().HaveCount(2);
        first.TrueFalse[0].Answer.Should().BeFalse();
        first.MultipleChoice.Single().CorrectOption.Should().Be("Secundario");
    }

    [Fact]
    public void Parse_ShouldAcceptPropertyAliases()
    {
        var json = """
        {
          "title": "Alias",
          "topics": [
            {
              "n": 3,
              "nombre": "Tema con alias",
              "content": "Lectura en un único texto.",
              "truefalse": [
                { "statement": "Es un alias.", "answer": "verdadero", "feedback": "Sí lo es." }
              ],
              "multiple": [
                { "pregunta": "¿Cuál?", "opciones": ["A", "B"], "respuesta": "A", "justificacion": "Porque sí." }
              ]
            }
          ]
        }
        """;

        var imported = GuideJson.Parse(json);

        imported.Title.Should().Be("Alias");
        var topic = imported.Document.FindTopic(3)!;
        topic.Title.Should().Be("Tema con alias");
        topic.Content.Should().ContainSingle().Which.Type.Should().Be(GuideBlockType.Paragraph);
        topic.TrueFalse.Single().Answer.Should().BeTrue();
        topic.MultipleChoice.Single().CorrectOption.Should().Be("A");
    }

    [Fact]
    public void Parse_ShouldAcceptTopicsAsObjectKeyedByNumber()
    {
        var json = """
        {
          "temas": {
            "5": {
              "titulo": "Tema cinco",
              "contenido": ["Primer párrafo.", "Segundo párrafo."],
              "verdadero_falso": [ { "enunciado": "Afirmación.", "respuesta": true } ]
            }
          }
        }
        """;

        var imported = GuideJson.Parse(json);

        var topic = imported.Document.FindTopic(5)!;
        topic.Content.Should().HaveCount(2);
        topic.TrueFalse.Single().Statement.Should().Be("Afirmación.");
    }

    [Fact]
    public void Parse_ShouldAcceptMultipleChoiceByIndex()
    {
        var json = """
        {
          "temas": [
            {
              "titulo": "Tema",
              "contenido": "Texto.",
              "multiple_choice": [
                { "enunciado": "¿Cuál?", "opciones": ["A", "B"], "indice": 1 }
              ]
            }
          ]
        }
        """;

        var imported = GuideJson.Parse(json);

        imported.Document.FindTopic(1)!.MultipleChoice.Single().CorrectOption.Should().Be("B");
    }

    [Fact]
    public void Parse_WithEmptyJson_ShouldThrow()
    {
        var act = () => GuideJson.Parse("  ");

        act.Should().Throw<DomainException>().WithMessage("*vacía*");
    }

    [Fact]
    public void Parse_WithInvalidJson_ShouldThrow()
    {
        var act = () => GuideJson.Parse("{ not json");

        act.Should().Throw<DomainException>().WithMessage("*no es válido*");
    }

    [Fact]
    public void Parse_WithoutTopics_ShouldThrow()
    {
        var act = () => GuideJson.Parse("""{ "titulo": "x" }""");

        act.Should().Throw<DomainException>().WithMessage("*temas*");
    }

    [Fact]
    public void Parse_WhenTopicWithoutContent_ShouldThrow()
    {
        var json = """
        { "temas": [ { "titulo": "Tema", "verdadero_falso": [ { "enunciado": "x", "respuesta": true } ] } ] }
        """;

        var act = () => GuideJson.Parse(json);

        act.Should().Throw<DomainException>().WithMessage("*contenido*");
    }

    [Fact]
    public void Parse_WhenTrueFalseWithoutAnswer_ShouldThrow()
    {
        var json = """
        { "temas": [ { "titulo": "Tema", "contenido": "x", "verdadero_falso": [ { "enunciado": "x" } ] } ] }
        """;

        var act = () => GuideJson.Parse(json);

        act.Should().Throw<DomainException>().WithMessage("*Verdadero/Falso no indica 'respuesta'*");
    }

    [Fact]
    public void Parse_WhenMultipleChoiceWithoutAnswer_ShouldThrow()
    {
        var json = """
        { "temas": [ { "titulo": "Tema", "contenido": "x",
          "multiple_choice": [ { "enunciado": "x", "opciones": ["a", "b"] } ] } ] }
        """;

        var act = () => GuideJson.Parse(json);

        act.Should().Throw<DomainException>().WithMessage("*no indica 'respuesta'*");
    }

    [Fact]
    public void Parse_WhenAnswerNotAmongOptions_ShouldThrow()
    {
        var json = """
        { "temas": [ { "titulo": "Tema", "contenido": "x",
          "multiple_choice": [ { "enunciado": "x", "opciones": ["a", "b"], "respuesta": "c" } ] } ] }
        """;

        var act = () => GuideJson.Parse(json);

        act.Should().Throw<DomainException>().WithMessage("*no figura entre las opciones*");
    }

    [Fact]
    public void Serialize_AndParse_ShouldRoundTrip()
    {
        var imported = GuideJson.Parse(CanonicalJson);

        var json = GuideSerializer.ToJson(imported.Title, imported.Description, imported.Document);
        var roundTripped = GuideJson.ParseDocument(json);

        roundTripped.TopicCount.Should().Be(imported.Document.TopicCount);
        roundTripped.QuestionCount.Should().Be(imported.Document.QuestionCount);

        // La corrección debe arrojar el mismo resultado tras el round-trip.
        var before = imported.Document.CheckAnswer(1, GuideQuizKind.TrueFalse, 0, "falso");
        var after = roundTripped.CheckAnswer(1, GuideQuizKind.TrueFalse, 0, "falso");
        after.Should().Be(before);

        var mcBefore = imported.Document.CheckAnswer(1, GuideQuizKind.MultipleChoice, 0, "Secundario");
        var mcAfter = roundTripped.CheckAnswer(1, GuideQuizKind.MultipleChoice, 0, "Secundario");
        mcAfter.Should().Be(mcBefore);
    }

    [Fact]
    public void Parse_WhenJsonExceedsMaximumLength_ShouldThrow()
    {
        var json = "{" + new string(' ', GuideJson.MaxJsonLength) + "}";

        var act = () => GuideJson.Parse(json);

        act.Should().Throw<DomainException>().WithMessage("*no puede superar*");
    }

    [Fact]
    public void Parse_WhenTitleExceedsMaximumLength_ShouldThrow()
    {
        var json = $$"""
        { "titulo": "{{new string('x', GuideJson.MaxTitleLength + 1)}}",
          "temas": [ { "titulo": "Tema", "contenido": "x" } ] }
        """;

        var act = () => GuideJson.Parse(json);

        act.Should().Throw<DomainException>().WithMessage("*título de la guía*");
    }

    [Fact]
    public void Parse_WhenDescriptionExceedsMaximumLength_ShouldThrow()
    {
        var json = $$"""
        { "descripcion": "{{new string('x', GuideJson.MaxDescriptionLength + 1)}}",
          "temas": [ { "titulo": "Tema", "contenido": "x" } ] }
        """;

        var act = () => GuideJson.Parse(json);

        act.Should().Throw<DomainException>().WithMessage("*descripción de la guía*");
    }

    [Fact]
    public void Parse_WhenTooManyTopics_ShouldThrow()
    {
        var topics = string.Join(", ", Enumerable.Range(0, GuideJson.MaxTopics + 1)
            .Select(index => $$"""{ "titulo": "Tema {{index}}", "contenido": "x" }"""));
        var json = $$"""{ "temas": [ {{topics}} ] }""";

        var act = () => GuideJson.Parse(json);

        act.Should().Throw<DomainException>().WithMessage("*más de 50 temas*");
    }

    [Fact]
    public void Parse_WhenTopicHasTooManyBlocks_ShouldThrow()
    {
        var blocks = string.Join(", ", Enumerable.Repeat("\"Párrafo.\"", GuideJson.MaxBlocksPerTopic + 1));
        var json = $$"""
        { "temas": [ { "titulo": "Tema", "contenido": [ {{blocks}} ] } ] }
        """;

        var act = () => GuideJson.Parse(json);

        act.Should().Throw<DomainException>().WithMessage("*más de 200 bloques*");
    }

    [Fact]
    public void Parse_WhenListHasTooManyItems_ShouldThrow()
    {
        var items = string.Join(", ", Enumerable.Range(0, GuideJson.MaxListItems + 1).Select(index => $"\"Ítem {index}\""));
        var json = $$"""
        { "temas": [ { "titulo": "Tema", "contenido": [
          { "tipo": "lista", "items": [ {{items}} ] } ] } ] }
        """;

        var act = () => GuideJson.Parse(json);

        act.Should().Throw<DomainException>().WithMessage("*más de 100 elementos*");
    }

    [Fact]
    public void Parse_WhenTopicHasTooManyTrueFalseQuestions_ShouldThrow()
    {
        var questions = string.Join(", ", Enumerable.Repeat("""{ "enunciado": "x", "respuesta": true }""", GuideJson.MaxQuestionsPerTopic + 1));
        var json = $$"""
        { "temas": [ { "titulo": "Tema", "contenido": "x",
          "verdadero_falso": [ {{questions}} ] } ] }
        """;

        var act = () => GuideJson.Parse(json);

        act.Should().Throw<DomainException>().WithMessage("*más de 100 preguntas de Verdadero/Falso*");
    }

    [Fact]
    public void Parse_WhenTopicHasTooManyMultipleChoiceQuestions_ShouldThrow()
    {
        var questions = string.Join(", ", Enumerable.Repeat(
            """{ "enunciado": "x", "opciones": ["a", "b"], "respuesta": "a" }""",
            GuideJson.MaxQuestionsPerTopic + 1));
        var json = $$"""
        { "temas": [ { "titulo": "Tema", "contenido": "x",
          "multiple_choice": [ {{questions}} ] } ] }
        """;

        var act = () => GuideJson.Parse(json);

        act.Should().Throw<DomainException>().WithMessage("*más de 100 preguntas de Multiple Choice*");
    }

    [Fact]
    public void Parse_WhenQuestionHasTooManyOptions_ShouldThrow()
    {
        var options = string.Join(", ", Enumerable.Range(0, GuideJson.MaxOptions + 1).Select(index => $"\"o{index}\""));
        var json = $$"""
        { "temas": [ { "titulo": "Tema", "contenido": "x",
          "multiple_choice": [ { "enunciado": "x", "opciones": [ {{options}} ], "respuesta": "o0" } ] } ] }
        """;

        var act = () => GuideJson.Parse(json);

        act.Should().Throw<DomainException>().WithMessage("*más de 20 opciones*");
    }

    [Fact]
    public void Parse_WhenOptionExceedsMaximumLength_ShouldThrow()
    {
        var json = $$"""
        { "temas": [ { "titulo": "Tema", "contenido": "x",
          "multiple_choice": [ { "enunciado": "x",
            "opciones": [ "a", "{{new string('b', GuideJson.MaxOptionLength + 1)}}" ], "respuesta": "a" } ] } ] }
        """;

        var act = () => GuideJson.Parse(json);

        act.Should().Throw<DomainException>().WithMessage("*supera los 1000 caracteres*");
    }

    [Fact]
    public void Parse_WhenContentTextExceedsMaximumLength_ShouldThrow()
    {
        var json = $$"""
        { "temas": [ { "titulo": "Tema", "contenido": "{{new string('x', GuideJson.MaxTextLength + 1)}}" } ] }
        """;

        var act = () => GuideJson.Parse(json);

        act.Should().Throw<DomainException>().WithMessage("*contenido de un tema*");
    }

    [Fact]
    public void Parse_WhenQuestionTextExceedsMaximumLength_ShouldThrow()
    {
        var json = $$"""
        { "temas": [ { "titulo": "Tema", "contenido": "x",
          "verdadero_falso": [ { "enunciado": "{{new string('x', GuideJson.MaxTextLength + 1)}}", "respuesta": true } ] } ] }
        """;

        var act = () => GuideJson.Parse(json);

        act.Should().Throw<DomainException>().WithMessage("*enunciado de Verdadero/Falso*");
    }
}
