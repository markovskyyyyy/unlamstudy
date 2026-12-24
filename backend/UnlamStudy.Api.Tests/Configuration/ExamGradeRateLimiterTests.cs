using System.Net;
using System.Threading.RateLimiting;
using FluentAssertions;
using Microsoft.AspNetCore.Http;
using UnlamStudy.Api.Configuration;

namespace UnlamStudy.Api.Tests.Configuration;

public class ExamGradeRateLimiterTests
{
    [Fact]
    public void CreatePartition_WhenRemoteIpExists_ShouldUseIpAsPartitionKey()
    {
        var context = new DefaultHttpContext();
        context.Connection.RemoteIpAddress = IPAddress.Parse("203.0.113.10");

        var partition = ExamGradeRateLimiter.CreatePartition(context);

        partition.PartitionKey.Should().Be("203.0.113.10");
    }

    [Fact]
    public void CreatePartition_WhenRemoteIpIsMissing_ShouldUseAnonymousPartition()
    {
        var context = new DefaultHttpContext();
        context.Connection.RemoteIpAddress = null;

        var partition = ExamGradeRateLimiter.CreatePartition(context);

        partition.PartitionKey.Should().Be("anonymous");
    }

    [Fact]
    public void CreatePartition_WithDifferentIps_ShouldUseDifferentPartitionKeys()
    {
        var first = new DefaultHttpContext();
        first.Connection.RemoteIpAddress = IPAddress.Parse("198.51.100.1");
        var second = new DefaultHttpContext();
        second.Connection.RemoteIpAddress = IPAddress.Parse("198.51.100.2");

        ExamGradeRateLimiter.CreatePartition(first).PartitionKey
            .Should().NotBe(ExamGradeRateLimiter.CreatePartition(second).PartitionKey);
    }

    [Fact]
    public void CreateLimiter_WhenPermitLimitIsReached_ShouldRejectAdditionalAttempts()
    {
        using var limiter = CreateLimiter("198.51.100.7");

        for (var attempt = 0; attempt < ExamGradeRateLimiter.PermitLimitPerIp; attempt++)
        {
            using var lease = limiter.AttemptAcquire(1);
            lease.IsAcquired.Should().BeTrue($"attempt {attempt + 1} should be allowed");
        }

        using var rejected = limiter.AttemptAcquire(1);

        rejected.IsAcquired.Should().BeFalse();
        rejected.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter).Should().BeTrue();
        retryAfter.Should().BeGreaterThan(TimeSpan.Zero);
    }

    [Fact]
    public void CreateLimiter_WhenConcurrencyLimitIsReached_ShouldRejectWithoutQueueing()
    {
        using var limiter = CreateLimiter("198.51.100.8");
        using var first = limiter.AttemptAcquire(1);
        using var second = limiter.AttemptAcquire(1);

        first.IsAcquired.Should().BeTrue();
        second.IsAcquired.Should().BeTrue();

        using var third = limiter.AttemptAcquire(1);

        third.IsAcquired.Should().BeFalse();
    }

    private static RateLimiter CreateLimiter(string ip)
    {
        var context = new DefaultHttpContext();
        context.Connection.RemoteIpAddress = IPAddress.Parse(ip);
        var partition = ExamGradeRateLimiter.CreatePartition(context);

        return partition.Factory(partition.PartitionKey);
    }
}
