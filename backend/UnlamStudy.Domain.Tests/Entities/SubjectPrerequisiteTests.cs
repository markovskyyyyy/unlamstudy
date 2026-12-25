using FluentAssertions;
using UnlamStudy.Domain.Entities;
using UnlamStudy.Domain.Exceptions;

namespace UnlamStudy.Domain.Tests.Entities;

public class SubjectPrerequisiteTests
{
    [Fact]
    public void Constructor_WithValidIds_ShouldCreateRelation()
    {
        var id = Guid.NewGuid();
        var subjectId = Guid.NewGuid();
        var prerequisiteSubjectId = Guid.NewGuid();

        var relation = new SubjectPrerequisite(id, subjectId, prerequisiteSubjectId);

        relation.Id.Should().Be(id);
        relation.SubjectId.Should().Be(subjectId);
        relation.PrerequisiteSubjectId.Should().Be(prerequisiteSubjectId);
    }

    [Fact]
    public void Constructor_WithEmptyIds_ShouldThrowDomainException()
    {
        var validA = Guid.NewGuid();
        var validB = Guid.NewGuid();

        FluentActions.Invoking(() => new SubjectPrerequisite(Guid.Empty, validA, validB))
            .Should().Throw<DomainException>();
        FluentActions.Invoking(() => new SubjectPrerequisite(Guid.NewGuid(), Guid.Empty, validB))
            .Should().Throw<DomainException>();
        FluentActions.Invoking(() => new SubjectPrerequisite(Guid.NewGuid(), validA, Guid.Empty))
            .Should().Throw<DomainException>();
    }

    [Fact]
    public void Constructor_WithSameSubjectAndPrerequisite_ShouldThrowDomainException()
    {
        var subjectId = Guid.NewGuid();

        var act = () => new SubjectPrerequisite(Guid.NewGuid(), subjectId, subjectId);

        act.Should().Throw<DomainException>().WithMessage("*sí misma*");
    }
}
