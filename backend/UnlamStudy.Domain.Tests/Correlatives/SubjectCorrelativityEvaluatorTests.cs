using FluentAssertions;
using UnlamStudy.Domain.Correlatives;
using UnlamStudy.Domain.Enums;

namespace UnlamStudy.Domain.Tests.Correlatives;

public class SubjectCorrelativityEvaluatorTests
{
    [Fact]
    public void Evaluate_WithoutPrerequisitesAndNotTaken_ShouldBeAvailable()
    {
        var subjectId = Guid.NewGuid();

        var result = SubjectCorrelativityEvaluator.Evaluate(
            subjectId,
            Array.Empty<Guid>(),
            new HashSet<Guid>(),
            new HashSet<Guid>());

        result.Status.Should().Be(SubjectAcademicStatus.Available);
        result.MissingPrerequisiteIds.Should().BeEmpty();
    }

    [Fact]
    public void Evaluate_WhenAllPrerequisitesApproved_ShouldBeAvailable()
    {
        var subjectId = Guid.NewGuid();
        var prereqA = Guid.NewGuid();
        var prereqB = Guid.NewGuid();

        var result = SubjectCorrelativityEvaluator.Evaluate(
            subjectId,
            new[] { prereqA, prereqB },
            new HashSet<Guid> { prereqA, prereqB },
            new HashSet<Guid>());

        result.Status.Should().Be(SubjectAcademicStatus.Available);
        result.MissingPrerequisiteIds.Should().BeEmpty();
    }

    [Fact]
    public void Evaluate_WhenSomePrerequisitesMissing_ShouldBeBlockedWithMissingIds()
    {
        var subjectId = Guid.NewGuid();
        var prereqA = Guid.NewGuid();
        var prereqB = Guid.NewGuid();
        var prereqC = Guid.NewGuid();

        var result = SubjectCorrelativityEvaluator.Evaluate(
            subjectId,
            new[] { prereqA, prereqB, prereqC },
            new HashSet<Guid> { prereqA },
            new HashSet<Guid>());

        result.Status.Should().Be(SubjectAcademicStatus.Blocked);
        result.MissingPrerequisiteIds.Should().BeEquivalentTo(new[] { prereqB, prereqC });
    }

    [Fact]
    public void Evaluate_WhenPrerequisiteIsOnlyInProgress_ShouldRemainBlocked()
    {
        var subjectId = Guid.NewGuid();
        var prereqId = Guid.NewGuid();

        var result = SubjectCorrelativityEvaluator.Evaluate(
            subjectId,
            new[] { prereqId },
            new HashSet<Guid>(),
            new HashSet<Guid> { prereqId });

        result.Status.Should().Be(SubjectAcademicStatus.Blocked);
        result.MissingPrerequisiteIds.Should().ContainSingle().Which.Should().Be(prereqId);
    }

    [Fact]
    public void Evaluate_WhenSubjectIsAlreadyApproved_ShouldBeApprovedWithoutMissing()
    {
        var subjectId = Guid.NewGuid();
        var prereqId = Guid.NewGuid();

        var result = SubjectCorrelativityEvaluator.Evaluate(
            subjectId,
            new[] { prereqId },
            new HashSet<Guid> { subjectId },
            new HashSet<Guid>());

        result.Status.Should().Be(SubjectAcademicStatus.Approved);
        result.MissingPrerequisiteIds.Should().BeEmpty();
    }

    [Fact]
    public void Evaluate_WhenSubjectIsInProgressWithAllPrerequisitesApproved_ShouldBeInProgressWithoutMissing()
    {
        var subjectId = Guid.NewGuid();
        var prereqId = Guid.NewGuid();

        var result = SubjectCorrelativityEvaluator.Evaluate(
            subjectId,
            new[] { prereqId },
            new HashSet<Guid> { prereqId },
            new HashSet<Guid> { subjectId });

        result.Status.Should().Be(SubjectAcademicStatus.InProgress);
        result.MissingPrerequisiteIds.Should().BeEmpty();
    }

    [Fact]
    public void Evaluate_WhenSubjectIsInProgressWithMissingPrerequisite_ShouldReportMissing()
    {
        var subjectId = Guid.NewGuid();
        var prereqId = Guid.NewGuid();

        var result = SubjectCorrelativityEvaluator.Evaluate(
            subjectId,
            new[] { prereqId },
            new HashSet<Guid>(),
            new HashSet<Guid> { subjectId });

        result.Status.Should().Be(SubjectAcademicStatus.InProgress);
        result.MissingPrerequisiteIds.Should().ContainSingle().Which.Should().Be(prereqId);
    }

    [Fact]
    public void Evaluate_ShouldDeduplicatePrerequisitesAndIgnoreEmptyOrSelfIds()
    {
        var subjectId = Guid.NewGuid();
        var prereqId = Guid.NewGuid();

        var result = SubjectCorrelativityEvaluator.Evaluate(
            subjectId,
            new[] { Guid.Empty, subjectId, prereqId, prereqId },
            new HashSet<Guid>(),
            new HashSet<Guid>());

        result.Status.Should().Be(SubjectAcademicStatus.Blocked);
        result.MissingPrerequisiteIds.Should().ContainSingle().Which.Should().Be(prereqId);
    }
}
