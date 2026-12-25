using FluentAssertions;
using UnlamStudy.Domain.Entities;
using UnlamStudy.Domain.Enums;
using UnlamStudy.Domain.Exceptions;

namespace UnlamStudy.Domain.Tests.Entities;

public class SubjectVoteTests
{
    [Fact]
    public void ForSubject_WithValidData_ShouldCreateVoteWithoutElectiveKey()
    {
        var id = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var subjectId = Guid.NewGuid();
        var timestamp = new DateTime(2026, 12, 25, 12, 0, 0, DateTimeKind.Utc);

        var vote = SubjectVote.ForSubject(
            id,
            userId,
            subjectId,
            difficulty: 4,
            RecommendedModality.Cuatrimestre,
            timestamp);

        vote.Id.Should().Be(id);
        vote.UserId.Should().Be(userId);
        vote.SubjectId.Should().Be(subjectId);
        vote.ElectiveKey.Should().BeNull();
        vote.Difficulty.Should().Be(4);
        vote.RecommendedModality.Should().Be(RecommendedModality.Cuatrimestre);
        vote.CreatedAt.Should().Be(timestamp);
        vote.UpdatedAt.Should().Be(timestamp);
    }

    [Fact]
    public void ForElective_ShouldNormalizeKeyAndLeaveSubjectIdNull()
    {
        var vote = SubjectVote.ForElective(
            Guid.NewGuid(),
            Guid.NewGuid(),
            "  Vision-Artificial  ",
            difficulty: 5,
            RecommendedModality.Verano);

        vote.SubjectId.Should().BeNull();
        vote.ElectiveKey.Should().Be("vision-artificial");
        vote.Difficulty.Should().Be(5);
        vote.RecommendedModality.Should().Be(RecommendedModality.Verano);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(7)]
    [InlineData(-2)]
    public void ForSubject_WithDifficultyOutOfRange_ShouldThrowDomainException(int difficulty)
    {
        var act = () => SubjectVote.ForSubject(
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            difficulty,
            RecommendedModality.Cuatrimestre);

        act.Should().Throw<DomainException>().WithMessage("*entre 1*6*");
    }

    [Fact]
    public void ForSubject_WithInvalidModality_ShouldThrowDomainException()
    {
        var act = () => SubjectVote.ForSubject(
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            difficulty: 3,
            (RecommendedModality)99);

        act.Should().Throw<DomainException>().WithMessage("*modalidad*");
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void ForElective_WithEmptyKey_ShouldThrowDomainException(string key)
    {
        var act = () => SubjectVote.ForElective(
            Guid.NewGuid(),
            Guid.NewGuid(),
            key,
            difficulty: 3,
            RecommendedModality.Libre);

        act.Should().Throw<DomainException>().WithMessage("*electiva*");
    }

    [Fact]
    public void ForSubject_WithEmptyIds_ShouldThrowDomainException()
    {
        var valid = Guid.NewGuid();

        FluentActions.Invoking(() => SubjectVote.ForSubject(Guid.Empty, valid, valid, 3, RecommendedModality.Cuatrimestre))
            .Should().Throw<DomainException>();
        FluentActions.Invoking(() => SubjectVote.ForSubject(valid, Guid.Empty, valid, 3, RecommendedModality.Cuatrimestre))
            .Should().Throw<DomainException>();
        FluentActions.Invoking(() => SubjectVote.ForSubject(valid, valid, Guid.Empty, 3, RecommendedModality.Cuatrimestre))
            .Should().Throw<DomainException>();
    }

    [Fact]
    public void Update_ShouldChangeValuesAndUpdatedAtKeepingCreatedAt()
    {
        var createdAt = new DateTime(2026, 12, 20, 10, 0, 0, DateTimeKind.Utc);
        var updatedAt = new DateTime(2026, 12, 25, 14, 0, 0, DateTimeKind.Utc);
        var vote = SubjectVote.ForSubject(
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            difficulty: 2,
            RecommendedModality.Libre,
            createdAt);

        vote.Update(6, RecommendedModality.Verano, updatedAt);

        vote.Difficulty.Should().Be(6);
        vote.RecommendedModality.Should().Be(RecommendedModality.Verano);
        vote.CreatedAt.Should().Be(createdAt);
        vote.UpdatedAt.Should().Be(updatedAt);
    }
}
