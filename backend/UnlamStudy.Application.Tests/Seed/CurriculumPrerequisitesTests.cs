using FluentAssertions;
using UnlamStudy.Application.Seed;

namespace UnlamStudy.Application.Tests.Seed;

public class CurriculumPrerequisitesTests
{
    [Fact]
    public void RequiredBySubjectCode_ShouldCoverAll63SubjectsWith100Edges()
    {
        var allSubjects = CurriculumSubjects.Create();
        var allCodes = allSubjects.Select(subject => subject.Code).ToHashSet(StringComparer.OrdinalIgnoreCase);

        CurriculumPrerequisites.RequiredBySubjectCode.Should().HaveCount(63);
        CurriculumPrerequisites.RequiredBySubjectCode.Keys.Should().BeEquivalentTo(allCodes);

        var totalEdges = CurriculumPrerequisites.RequiredBySubjectCode.Values.Sum(list => list.Count);
        totalEdges.Should().Be(100);
    }

    [Fact]
    public void RequiredBySubjectCode_ShouldReferenceOnlyValidUniqueCodesWithoutSelfLoops()
    {
        var allCodes = CurriculumSubjects.Create()
            .Select(subject => subject.Code)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        foreach (var (subjectCode, prerequisites) in CurriculumPrerequisites.RequiredBySubjectCode)
        {
            prerequisites.Should().OnlyHaveUniqueItems($"la materia {subjectCode} no debe repetir correlativas");
            prerequisites.Should().NotContain(subjectCode, $"la materia {subjectCode} no puede requerirse a sí misma");

            foreach (var required in prerequisites)
            {
                allCodes.Should().Contain(required, $"la correlativa {required} de {subjectCode} debe existir en el plan");
            }
        }
    }

    [Fact]
    public void RequiredBySubjectCode_ShouldFormAcyclicGraph()
    {
        // 0 = unvisited, 1 = visiting, 2 = visited
        var state = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

        bool HasCycle(string code)
        {
            state[code] = 1;

            foreach (var prerequisite in CurriculumPrerequisites.RequiredBySubjectCode[code])
            {
                var prerequisiteState = state.GetValueOrDefault(prerequisite);
                if (prerequisiteState == 1)
                {
                    return true;
                }

                if (prerequisiteState == 0 && HasCycle(prerequisite))
                {
                    return true;
                }
            }

            state[code] = 2;
            return false;
        }

        foreach (var code in CurriculumPrerequisites.RequiredBySubjectCode.Keys)
        {
            if (state.GetValueOrDefault(code) == 0)
            {
                HasCycle(code).Should().BeFalse($"el grafo de correlativas no debe tener ciclos (desde {code})");
            }
        }
    }

    [Theory]
    [InlineData("03621")]
    [InlineData("03622")]
    [InlineData("03623")]
    [InlineData("03624")]
    [InlineData("03625")]
    [InlineData("03626")]
    [InlineData("03627")]
    [InlineData("03632")]
    [InlineData("00901")]
    [InlineData("00911")]
    public void EntrySubjects_ShouldHaveNoPrerequisites(string code)
    {
        CurriculumPrerequisites.RequiredBySubjectCode[code].Should().BeEmpty();
    }

    [Fact]
    public void KeyPlanSubjects_ShouldMatchOfficialPlan2023Prerequisites()
    {
        CurriculumPrerequisites.RequiredBySubjectCode["03680"].Should().BeEquivalentTo(new[]
        {
            "03638", "03636", "03635", "03632", "03630", "03626", "03625", "03624", "03623", "03621"
        });
        CurriculumPrerequisites.RequiredBySubjectCode["03671"].Should().BeEquivalentTo(new[]
        {
            "03656", "03659", "03660", "03667"
        });
        CurriculumPrerequisites.RequiredBySubjectCode["03672"].Should().BeEquivalentTo(new[] { "03652", "03653", "03661" });
        CurriculumPrerequisites.RequiredBySubjectCode["03673"].Should().BeEquivalentTo(new[] { "03652", "03653", "03661" });
        CurriculumPrerequisites.RequiredBySubjectCode["03674"].Should().BeEquivalentTo(new[] { "03652", "03653", "03661" });
        CurriculumPrerequisites.RequiredBySubjectCode["00902"].Should().Equal("00901");
        CurriculumPrerequisites.RequiredBySubjectCode["00903"].Should().Equal("00902");
        CurriculumPrerequisites.RequiredBySubjectCode["00904"].Should().Equal("00903");
        CurriculumPrerequisites.RequiredBySubjectCode["00912"].Should().Equal("00911");
    }

    [Theory]
    [InlineData("03672")]
    [InlineData("03673")]
    [InlineData("03674")]
    public void ElectiveSlots_ShouldExposeAllFiveOfficialElectiveOptions(string code)
    {
        var options = CurriculumPrerequisites.GetElectiveOptionsForSubject(code);

        options.Should().HaveCount(5);
        options.Should().OnlyContain(option => option.WeeklyHours == 4);
        options.Select(option => option.Key).Should().OnlyHaveUniqueItems();
        CurriculumPrerequisites.FindElectiveOption("informatica-biomedica")!.Name
            .Should().Be("Informática Biomédica y Tecnologías de la Salud");
        CurriculumPrerequisites.FindElectiveOption("vision-artificial")!.Name
            .Should().Be("Visión Artificial");
        options.Select(option => option.Name).Should().BeEquivalentTo(new[]
        {
            "Lenguaje Orientado a Negocios",
            "Tecnologías en Seguridad",
            "Redes Móviles e IoT",
            "Informática Biomédica y Tecnologías de la Salud",
            "Visión Artificial"
        });
    }

    [Fact]
    public void NonElectiveSubjects_ShouldReturnEmptyElectiveOptions()
    {
        CurriculumPrerequisites.GetElectiveOptionsForSubject("03621").Should().BeEmpty();
        CurriculumPrerequisites.GetElectiveOptionsForSubject("03671").Should().BeEmpty();
    }
}
