using FluentAssertions;
using Moq;
using UnlamStudy.Application.Abstractions.Persistence;
using UnlamStudy.Application.Abstractions.Services;
using UnlamStudy.Application.Dtos.Resources;
using UnlamStudy.Application.Services;
using UnlamStudy.Domain.Entities;
using UnlamStudy.Domain.Enums;
using UnlamStudy.Domain.Exceptions;

namespace UnlamStudy.Application.Tests.Services;

public class ResourceServiceTests
{
    private readonly Mock<IResourceRepository> _resources = new();
    private readonly Mock<ISubjectRepository> _subjects = new();
    private readonly Mock<IUserRepository> _users = new();
    private readonly Mock<IUnitOfWork> _unitOfWork = new();
    private readonly Mock<IContributionQuotaService> _contributionQuota = new();

    public ResourceServiceTests()
    {
        _contributionQuota
            .Setup(q => q.EnsureCanContributeAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
    }

    private ResourceService CreateSut() =>
        new(
            _resources.Object,
            _subjects.Object,
            _users.Object,
            _unitOfWork.Object,
            _contributionQuota.Object);

    private static Resource BuildResource(Guid unitId, Guid uploaderId) =>
        new(Guid.NewGuid(), unitId, "Resumen", "https://drive.google.com/x", ResourceType.Drive, uploaderId);

    private void SetupUnit(Guid unitId)
    {
        _subjects.Setup(r => r.GetUnitAsync(unitId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Unit(unitId, Guid.NewGuid(), 1, "Unidad"));
    }

    [Fact]
    public async Task CreateResourceAsync_ShouldPersistAsPendingAndReturnDto()
    {
        var unitId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        SetupUnit(unitId);
        _resources.Setup(r => r.GetByUnitAsync(unitId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Array.Empty<Resource>());
        var sut = CreateSut();

        var result = await sut.CreateResourceAsync(
            new CreateResourceDto(unitId, "Apunte", "https://drive.google.com/abc", ResourceType.Summary),
            userId);

        result.Status.Should().Be(ResourceStatus.Pending);
        result.UnitId.Should().Be(unitId);
        result.UploadedById.Should().Be(userId);

        _resources.Verify(
            r => r.AddAsync(It.Is<Resource>(x => x.Status == ResourceStatus.Pending), It.IsAny<CancellationToken>()),
            Times.Once);
        _unitOfWork.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task CreateResourceAsync_WhenContributionQuotaReached_ShouldThrowRateLimitAndNotPersist()
    {
        var unitId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        SetupUnit(unitId);
        _resources.Setup(r => r.GetByUnitAsync(unitId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Array.Empty<Resource>());
        _contributionQuota
            .Setup(q => q.EnsureCanContributeAsync(userId, It.IsAny<CancellationToken>()))
            .ThrowsAsync(new RateLimitException("Límite alcanzado.", 3600));
        var sut = CreateSut();

        var act = async () => await sut.CreateResourceAsync(
            new CreateResourceDto(unitId, "Apunte", "https://drive.google.com/abc", ResourceType.Summary),
            userId);

        await act.Should().ThrowAsync<RateLimitException>();
        _resources.Verify(r => r.AddAsync(It.IsAny<Resource>(), It.IsAny<CancellationToken>()), Times.Never);
        _unitOfWork.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task CreateResourceAsync_WithInvalidData_ShouldThrowAndNotPersist()
    {
        var unitId = Guid.NewGuid();
        SetupUnit(unitId);
        _resources.Setup(r => r.GetByUnitAsync(unitId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Array.Empty<Resource>());
        var sut = CreateSut();

        var act = async () => await sut.CreateResourceAsync(
            new CreateResourceDto(unitId, "Apunte", "   ", ResourceType.Summary),
            Guid.NewGuid());

        await act.Should().ThrowAsync<DomainException>();
        _resources.Verify(r => r.AddAsync(It.IsAny<Resource>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task CreateResourceAsync_WhenUnitDoesNotExist_ShouldThrow()
    {
        var unitId = Guid.NewGuid();
        _subjects.Setup(r => r.GetUnitAsync(unitId, It.IsAny<CancellationToken>()))
            .ReturnsAsync((Unit?)null);
        var sut = CreateSut();

        var act = async () => await sut.CreateResourceAsync(
            new CreateResourceDto(unitId, "Apunte", "https://drive.google.com/abc", ResourceType.Summary),
            Guid.NewGuid());

        await act.Should().ThrowAsync<DomainException>().WithMessage("*unidad*");
        _resources.Verify(r => r.AddAsync(It.IsAny<Resource>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task ApproveResourceAsync_ShouldApproveAndGrantTenReputationPoints()
    {
        var resource = BuildResource(Guid.NewGuid(), Guid.NewGuid());
        var uploader = new User(Guid.NewGuid(), "juan@alumno.unlam.edu.ar", "hash", "Juan");
        _resources.Setup(r => r.GetByIdAsync(resource.Id, It.IsAny<CancellationToken>())).ReturnsAsync(resource);
        _users.Setup(r => r.GetByIdAsync(resource.UploadedById, It.IsAny<CancellationToken>())).ReturnsAsync(uploader);

        var reviewerId = Guid.NewGuid();
        var sut = CreateSut();

        var result = await sut.ApproveResourceAsync(resource.Id, reviewerId);

        result.Status.Should().Be(ResourceStatus.Approved);
        uploader.ReputationPoints.Should().Be(ResourceService.ReputationPointsPerApprovedResource);
        _unitOfWork.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task ApproveResourceAsync_WhenReviewerIsUploader_ShouldThrowAndNotSave()
    {
        var resource = BuildResource(Guid.NewGuid(), Guid.NewGuid());
        _resources.Setup(r => r.GetByIdAsync(resource.Id, It.IsAny<CancellationToken>())).ReturnsAsync(resource);

        var sut = CreateSut();

        var act = async () => await sut.ApproveResourceAsync(resource.Id, resource.UploadedById);

        await act.Should().ThrowAsync<DomainException>().WithMessage("*propio*");
        resource.Status.Should().Be(ResourceStatus.Pending);
        _users.Verify(u => u.GetByIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
        _unitOfWork.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task ApproveResourceAsync_WhenAlreadyApproved_ShouldThrowAndNotSave()
    {
        var resource = BuildResource(Guid.NewGuid(), Guid.NewGuid());
        resource.Approve();
        _resources.Setup(r => r.GetByIdAsync(resource.Id, It.IsAny<CancellationToken>())).ReturnsAsync(resource);

        var sut = CreateSut();

        var act = async () => await sut.ApproveResourceAsync(resource.Id, Guid.NewGuid());

        await act.Should().ThrowAsync<DomainException>();
        _unitOfWork.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task ApproveResourceAsync_WhenResourceDoesNotExist_ShouldThrow()
    {
        _resources.Setup(r => r.GetByIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Resource?)null);

        var sut = CreateSut();

        var act = async () => await sut.ApproveResourceAsync(Guid.NewGuid(), Guid.NewGuid());

        await act.Should().ThrowAsync<KeyNotFoundException>();
    }

    [Fact]
    public async Task GetApprovedResourcesByUnitAsync_ShouldReturnOnlyApproved()
    {
        var unitId = Guid.NewGuid();
        var approved = BuildResource(unitId, Guid.NewGuid());
        approved.Approve();
        var pending = BuildResource(unitId, Guid.NewGuid());
        var rejected = BuildResource(unitId, Guid.NewGuid());
        rejected.Reject();

        _resources.Setup(r => r.GetByUnitAsync(unitId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new[] { approved, pending, rejected });

        var sut = CreateSut();

        var result = await sut.GetApprovedResourcesByUnitAsync(unitId);

        result.Should().ContainSingle().Which.Id.Should().Be(approved.Id);
    }

    [Fact]
    public async Task GetPendingResourcesAsync_ShouldQueryPendingStatus()
    {
        var pending = BuildResource(Guid.NewGuid(), Guid.NewGuid());
        _resources.Setup(r => r.GetByStatusAsync(ResourceStatus.Pending, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new[] { pending });

        var sut = CreateSut();

        var result = await sut.GetPendingResourcesAsync();

        result.Should().ContainSingle();
        _resources.Verify(r => r.GetByStatusAsync(ResourceStatus.Pending, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task RejectResourceAsync_ShouldChangeStatusToRejected()
    {
        var resource = BuildResource(Guid.NewGuid(), Guid.NewGuid());
        _resources.Setup(r => r.GetByIdAsync(resource.Id, It.IsAny<CancellationToken>())).ReturnsAsync(resource);

        var sut = CreateSut();

        var result = await sut.RejectResourceAsync(resource.Id);

        result.Status.Should().Be(ResourceStatus.Rejected);
        _unitOfWork.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }
}
