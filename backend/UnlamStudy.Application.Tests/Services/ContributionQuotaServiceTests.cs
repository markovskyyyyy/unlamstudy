using FluentAssertions;
using Moq;
using UnlamStudy.Application.Abstractions.Persistence;
using UnlamStudy.Application.Services;
using UnlamStudy.Domain.Exceptions;

namespace UnlamStudy.Application.Tests.Services;

public class ContributionQuotaServiceTests
{
    private static readonly Guid UserId = Guid.NewGuid();
    private static readonly DateTimeOffset Now = new(2026, 12, 23, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task EnsureCanContributeAsync_WhenUnderLimit_ShouldQueryLast24HoursAndNotThrow()
    {
        var repository = new Mock<IContributionQuotaRepository>();
        DateTime? capturedSince = null;
        repository
            .Setup(r => r.CountContributionsSinceAsync(UserId, It.IsAny<DateTime>(), It.IsAny<CancellationToken>()))
            .Callback<Guid, DateTime, CancellationToken>((_, since, _) => capturedSince = since)
            .ReturnsAsync(ContributionQuotaService.MaxContributionsPerDay - 1);
        var sut = new ContributionQuotaService(repository.Object, new FixedTimeProvider(Now));

        var act = () => sut.EnsureCanContributeAsync(UserId);

        await act.Should().NotThrowAsync();
        capturedSince.Should().Be(Now.UtcDateTime.AddHours(-24));
    }

    [Fact]
    public async Task EnsureCanContributeAsync_WhenLimitReached_ShouldThrowRateLimitException()
    {
        var repository = new Mock<IContributionQuotaRepository>();
        repository
            .Setup(r => r.CountContributionsSinceAsync(UserId, It.IsAny<DateTime>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(ContributionQuotaService.MaxContributionsPerDay);
        var sut = new ContributionQuotaService(repository.Object, new FixedTimeProvider(Now));

        var act = () => sut.EnsureCanContributeAsync(UserId);

        var exception = await act.Should().ThrowAsync<RateLimitException>()
            .WithMessage($"*{ContributionQuotaService.MaxContributionsPerDay} aportes*");
        exception.Which.RetryAfterSeconds.Should().Be(ContributionQuotaService.RetryAfterSeconds);
    }

    [Fact]
    public async Task EnsureCanContributeAsync_WhenUserIdIsEmpty_ShouldThrowDomainExceptionWithoutQuerying()
    {
        var repository = new Mock<IContributionQuotaRepository>();
        var sut = new ContributionQuotaService(repository.Object, new FixedTimeProvider(Now));

        var act = () => sut.EnsureCanContributeAsync(Guid.Empty);

        await act.Should().ThrowAsync<DomainException>().WithMessage("*autor*");
        repository.Verify(
            r => r.CountContributionsSinceAsync(It.IsAny<Guid>(), It.IsAny<DateTime>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    private sealed class FixedTimeProvider : TimeProvider
    {
        private readonly DateTimeOffset _now;

        public FixedTimeProvider(DateTimeOffset now)
        {
            _now = now;
        }

        public override DateTimeOffset GetUtcNow() => _now;
    }
}
