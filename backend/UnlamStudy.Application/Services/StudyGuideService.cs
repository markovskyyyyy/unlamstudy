using UnlamStudy.Application.Abstractions.Persistence;
using UnlamStudy.Application.Abstractions.Services;
using UnlamStudy.Application.Dtos.Guides;
using UnlamStudy.Domain.Entities;
using UnlamStudy.Domain.Enums;
using UnlamStudy.Domain.Exceptions;
using UnlamStudy.Domain.Guides;

namespace UnlamStudy.Application.Services;

/// <inheritdoc cref="IStudyGuideService" />
public class StudyGuideService : IStudyGuideService
{
    /// <summary>Puntos de reputación otorgados al autor de una guía aprobada.</summary>
    public const int ReputationPointsPerApprovedGuide = 10;

    private readonly IStudyGuideRepository _guideRepository;
    private readonly IUserRepository _userRepository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IContributionQuotaService _contributionQuotaService;

    public StudyGuideService(
        IStudyGuideRepository guideRepository,
        IUserRepository userRepository,
        IUnitOfWork unitOfWork,
        IContributionQuotaService contributionQuotaService)
    {
        _guideRepository = guideRepository ?? throw new ArgumentNullException(nameof(guideRepository));
        _userRepository = userRepository ?? throw new ArgumentNullException(nameof(userRepository));
        _unitOfWork = unitOfWork ?? throw new ArgumentNullException(nameof(unitOfWork));
        _contributionQuotaService = contributionQuotaService
            ?? throw new ArgumentNullException(nameof(contributionQuotaService));
    }

    public async Task<StudyGuideSummaryDto> ImportAsync(
        CreateStudyGuideDto request,
        Guid uploadedById,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (request.SubjectId == Guid.Empty)
        {
            throw new DomainException("Tenés que indicar la materia de la guía.");
        }

        var imported = GuideJson.Parse(request.Content);
        var title = string.IsNullOrWhiteSpace(imported.Title) ? "Guía sin título" : imported.Title;

        var guide = new StudyGuide(
            Guid.NewGuid(),
            request.SubjectId,
            title,
            imported.Description,
            imported.Document,
            uploadedById);

        await _contributionQuotaService.EnsureCanContributeAsync(uploadedById, cancellationToken);

        await _guideRepository.AddAsync(guide, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return ToSummary(guide);
    }

    public async Task<StudyGuideSummaryDto> UpdateAsync(
        Guid id,
        UpdateStudyGuideDto request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var guide = await GetGuideOrThrowAsync(id, cancellationToken);
        var imported = GuideJson.Parse(request.Content);
        var title = string.IsNullOrWhiteSpace(imported.Title) ? guide.Title : imported.Title;

        guide.ReplaceDocument(title, imported.Description, imported.Document);

        _guideRepository.Update(guide);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return ToSummary(guide);
    }

    public async Task<IReadOnlyList<StudyGuideSummaryDto>> GetApprovedBySubjectAsync(
        Guid subjectId,
        CancellationToken cancellationToken = default)
    {
        var guides = await _guideRepository.GetBySubjectAsync(subjectId, cancellationToken);

        return guides
            .Where(guide => guide.IsApproved)
            .OrderByDescending(guide => guide.UpdatedAt ?? guide.CreatedAt)
            .Select(ToSummary)
            .ToList();
    }

    public async Task<StudyGuideDetailDto> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var guide = await GetGuideOrThrowAsync(id, cancellationToken);
        return ToDetail(guide);
    }

    public async Task<StudyGuideSourceDto> GetSourceAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var guide = await GetGuideOrThrowAsync(id, cancellationToken);

        return new StudyGuideSourceDto(
            guide.Id,
            guide.SubjectId,
            guide.Title,
            guide.Description,
            guide.Status,
            GuideSerializer.ToJson(guide.Title, guide.Description, guide.Document));
    }

    public Task<StudyGuideSummaryDto> ApproveAsync(
        Guid id,
        Guid reviewerId,
        CancellationToken cancellationToken = default) =>
        ChangeStatusAsync(id, approve: true, reason: null, reviewerId, cancellationToken);

    public Task<StudyGuideSummaryDto> RejectAsync(Guid id, CancellationToken cancellationToken = default) =>
        ChangeStatusAsync(id, approve: false, reason: null, reviewerId: null, cancellationToken);

    public Task<StudyGuideSummaryDto> RejectAsync(Guid id, string? reason, CancellationToken cancellationToken = default) =>
        ChangeStatusAsync(id, approve: false, reason, reviewerId: null, cancellationToken);

    public async Task<IReadOnlyList<StudyGuideSummaryDto>> GetPendingAsync(
        CancellationToken cancellationToken = default)
    {
        var guides = await _guideRepository.GetByStatusAsync(GuideStatus.Pending, cancellationToken);

        return guides
            .OrderByDescending(guide => guide.CreatedAt)
            .Select(ToSummary)
            .ToList();
    }

    public async Task<GuideCheckResultDto> CheckAnswerAsync(
        Guid id,
        CheckGuideAnswerDto request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var guide = await GetGuideOrThrowAsync(id, cancellationToken);
        var result = guide.Document.CheckAnswer(request.TopicNumber, request.Block, request.Index, request.Answer);

        return new GuideCheckResultDto(result.Correct, result.CorrectAnswer, result.Explanation);
    }

    private async Task<StudyGuide> GetGuideOrThrowAsync(Guid id, CancellationToken cancellationToken) =>
        await _guideRepository.GetByIdAsync(id, cancellationToken)
        ?? throw new KeyNotFoundException("No se encontró la guía solicitada.");

    private async Task<StudyGuideSummaryDto> ChangeStatusAsync(
        Guid id,
        bool approve,
        string? reason,
        Guid? reviewerId,
        CancellationToken cancellationToken)
    {
        var guide = await GetGuideOrThrowAsync(id, cancellationToken);

        if (approve)
        {
            if (reviewerId is null || reviewerId == Guid.Empty)
            {
                throw new DomainException("La aprobación debe indicar quién la revisó.");
            }

            if (guide.UploadedById == reviewerId)
            {
                throw new DomainException("No podés aprobar tu propia guía de estudio.");
            }

            guide.Approve();
            await GrantReputationAsync(guide.UploadedById, cancellationToken);
        }
        else
        {
            guide.Reject(reason);
        }

        _guideRepository.Update(guide);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return ToSummary(guide);
    }

    private async Task GrantReputationAsync(Guid userId, CancellationToken cancellationToken)
    {
        var user = await _userRepository.GetByIdAsync(userId, cancellationToken);
        user?.AddReputationPoints(ReputationPointsPerApprovedGuide);
    }

    private static StudyGuideSummaryDto ToSummary(StudyGuide guide) => new(
        guide.Id,
        guide.SubjectId,
        guide.Title,
        guide.Description,
        guide.Status,
        guide.UploadedById,
        guide.CreatedAt,
        guide.UpdatedAt,
        guide.TopicCount,
        guide.QuestionCount);

    private static StudyGuideDetailDto ToDetail(StudyGuide guide) => new(
        guide.Id,
        guide.SubjectId,
        guide.Title,
        guide.Description,
        guide.Status,
        guide.UploadedById,
        guide.CreatedAt,
        guide.UpdatedAt,
        guide.Document.Topics.Select(ToTopicDto).ToList());

    private static GuideTopicDto ToTopicDto(GuideTopic topic) => new(
        topic.Number,
        topic.Title,
        topic.Content
            .Select(block => new GuideBlockDto(block.Type, block.Text, block.Items))
            .ToList(),
        topic.TrueFalse
            .Select(question => new TrueFalseQuestionDto(question.Statement))
            .ToList(),
        topic.MultipleChoice
            .Select(question => new MultipleChoiceQuestionDto(question.Prompt, question.Options))
            .ToList());
}
