using FluentAssertions;
using Microsoft.Extensions.Logging;
using Moq;
using UnlamStudy.Application.Abstractions.Diagnostics;
using UnlamStudy.Application.Abstractions.Persistence;
using UnlamStudy.Application.Abstractions.Security;
using UnlamStudy.Application.Abstractions.Services;
using UnlamStudy.Application.Dtos.Auth;
using UnlamStudy.Application.Services;
using UnlamStudy.Application.Settings;
using UnlamStudy.Application.Tests.TestDoubles;
using UnlamStudy.Domain.Entities;
using UnlamStudy.Domain.Enums;
using UnlamStudy.Domain.Exceptions;

namespace UnlamStudy.Application.Tests.Services;

public class AuthServiceTests
{
    private const string ValidEmail = "juan.perez@alumno.unlam.edu.ar";
    private const string ValidPassword = "secret12345";
    private const string HashedPassword = "bcrypt-hash";
    private const string Token = "jwt-token";
    private const string ChallengeId = "challenge-id";
    private const string Code = "123456";

    private readonly Mock<IUserRepository> _users = new();
    private readonly Mock<IAuthChallengeRepository> _challenges = new();
    private readonly Mock<IPasswordHasher> _hasher = new();
    private readonly Mock<IJwtTokenGenerator> _tokenGenerator = new();
    private readonly Mock<ISecureTokenGenerator> _secureTokens = new();
    private readonly Mock<IEmailSender> _emailSender = new();
    private readonly Mock<IUnitOfWork> _unitOfWork = new();
    private readonly TestTimeProvider _time = new();

    private readonly OtpSettings _otp = new()
    {
        HmacKey = "test-otp-key-with-at-least-32-characters",
        CodeLifetimeMinutes = 10,
        MaxAttempts = 5,
        ResendCooldownSeconds = 60,
        SendWindowMinutes = 15,
        MaxSendsPerWindow = 3,
        MaxSendsPerDay = 10,
        MaxSendsPerMinutePerIp = 10,
        LoginVerificationIntervalDays = 30
    };

    public AuthServiceTests()
    {
        _secureTokens.Setup(generator => generator.GenerateToken(It.IsAny<int>())).Returns(ChallengeId);
        _secureTokens.Setup(generator => generator.GenerateNumericCode(It.IsAny<int>())).Returns(Code);
        _secureTokens.Setup(generator => generator.ComputeOtpHash(It.IsAny<string>(), It.IsAny<string>()))
            .Returns("otp-hash");
        _secureTokens.Setup(generator => generator.VerifyOtp(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>()))
            .Returns(true);
        _tokenGenerator.Setup(generator => generator.GenerateToken(It.IsAny<User>(), It.IsAny<string>()))
            .Returns(Token);
        _unitOfWork.Setup(unit => unit.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);
        _unitOfWork
            .Setup(unit => unit.ExecuteInTransactionAsync(
                It.IsAny<Func<CancellationToken, Task>>(),
                It.IsAny<CancellationToken>()))
            .Returns<Func<CancellationToken, Task>, CancellationToken>((operation, token) => operation(token));
        _challenges
            .Setup(repository => repository.LockOtpQuotaAsync(
                It.IsAny<string>(),
                It.IsAny<string?>(),
                It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        _emailSender
            .Setup(sender => sender.SendOtpAsync(
                It.IsAny<string>(),
                It.IsAny<string>(),
                It.IsAny<DateTime>(),
                It.IsAny<AuthChallengePurpose>(),
                It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
    }

    private AuthService CreateSut(
        ILogger<AuthService>? logger = null,
        ITraceContext? traceContext = null) => new(
        _users.Object,
        _challenges.Object,
        _hasher.Object,
        _tokenGenerator.Object,
        _secureTokens.Object,
        _emailSender.Object,
        _unitOfWork.Object,
        _otp,
        _time,
        logger,
        traceContext);

    [Fact]
    public async Task RegisterAsync_WithValidData_ShouldCreateChallengeAndSendCode()
    {
        _hasher.Setup(hasher => hasher.Hash(ValidPassword)).Returns(HashedPassword);

        var result = await CreateSut().RegisterAsync(
            new RegisterRequestDto(ValidEmail, ValidPassword, "Juan Pérez"));

        result.ChallengeId.Should().Be(ChallengeId);
        result.Email.Should().Be(ValidEmail);
        result.ResendAfterSeconds.Should().Be(60);

        _challenges.Verify(
            repository => repository.AddAsync(
                It.Is<AuthChallenge>(challenge =>
                    challenge.Purpose == AuthChallengePurpose.Registration &&
                    challenge.Email == ValidEmail &&
                    challenge.PasswordHash == HashedPassword &&
                    challenge.FullName == "Juan Pérez"),
                It.IsAny<CancellationToken>()),
            Times.Once);
        _challenges.Verify(
            repository => repository.LockOtpQuotaAsync(
                ValidEmail,
                It.IsAny<string?>(),
                It.IsAny<CancellationToken>()),
            Times.Once);
        _emailSender.Verify(
            sender => sender.SendOtpAsync(
                ValidEmail,
                Code,
                It.IsAny<DateTime>(),
                AuthChallengePurpose.Registration,
                It.IsAny<CancellationToken>()),
            Times.Once);
        _users.Verify(repository => repository.AddAsync(It.IsAny<User>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task RegisterAsync_WithNonInstitutionalEmail_ShouldThrowAndNotSendCode()
    {
        var act = async () => await CreateSut().RegisterAsync(
            new RegisterRequestDto("juan@gmail.com", ValidPassword, "Juan"));

        await act.Should().ThrowAsync<DomainException>();
        _challenges.Verify(
            repository => repository.AddAsync(It.IsAny<AuthChallenge>(), It.IsAny<CancellationToken>()),
            Times.Never);
        _emailSender.Verify(
            sender => sender.SendOtpAsync(
                It.IsAny<string>(),
                It.IsAny<string>(),
                It.IsAny<DateTime>(),
                It.IsAny<AuthChallengePurpose>(),
                It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Theory]
    [InlineData("")]
    [InlineData("123456789")]
    public async Task RegisterAsync_WithWeakPassword_ShouldThrowDomainException(string password)
    {
        var act = async () => await CreateSut().RegisterAsync(
            new RegisterRequestDto(ValidEmail, password, "Juan"));

        await act.Should().ThrowAsync<DomainException>();
    }

    [Fact]
    public async Task LoginAsync_WithValidCredentials_ShouldCreateLoginChallenge()
    {
        var user = new User(Guid.NewGuid(), ValidEmail, HashedPassword, "Juan Pérez");
        _users.Setup(repository => repository.GetByEmailAsync(ValidEmail, It.IsAny<CancellationToken>()))
            .ReturnsAsync(user);
        _hasher.Setup(hasher => hasher.Verify(ValidPassword, HashedPassword)).Returns(true);

        var result = await CreateSut().LoginAsync(new LoginRequestDto(ValidEmail, ValidPassword));

        result.Challenge.Should().NotBeNull();
        result.Challenge!.ChallengeId.Should().Be(ChallengeId);
        result.Session.Should().BeNull();
        _challenges.Verify(
            repository => repository.AddAsync(
                It.Is<AuthChallenge>(challenge =>
                    challenge.Purpose == AuthChallengePurpose.Login &&
                    challenge.UserId == user.Id),
                It.IsAny<CancellationToken>()),
            Times.Once);
        _emailSender.Verify(
            sender => sender.SendOtpAsync(
                ValidEmail,
                Code,
                It.IsAny<DateTime>(),
                AuthChallengePurpose.Login,
                It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task LoginAsync_WhenLastVerificationIsRecent_ShouldReturnSessionWithoutOtp()
    {
        var user = new User(
            Guid.NewGuid(),
            ValidEmail,
            HashedPassword,
            "Juan Pérez",
            emailVerifiedAt: _time.UtcNow.UtcDateTime.AddDays(-29));
        _users.Setup(repository => repository.GetByEmailAsync(ValidEmail, It.IsAny<CancellationToken>()))
            .ReturnsAsync(user);
        _hasher.Setup(hasher => hasher.Verify(ValidPassword, HashedPassword)).Returns(true);

        var result = await CreateSut().LoginAsync(new LoginRequestDto(ValidEmail, ValidPassword));

        result.Session.Should().NotBeNull();
        result.Session!.Token.Should().Be(Token);
        result.Session.User.UserId.Should().Be(user.Id);
        result.Challenge.Should().BeNull();
        _challenges.Verify(
            repository => repository.AddAsync(It.IsAny<AuthChallenge>(), It.IsAny<CancellationToken>()),
            Times.Never);
        _emailSender.Verify(
            sender => sender.SendOtpAsync(
                It.IsAny<string>(),
                It.IsAny<string>(),
                It.IsAny<DateTime>(),
                It.IsAny<AuthChallengePurpose>(),
                It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task LoginAsync_WhenLastVerificationIsExpired_ShouldSendOtpAgain()
    {
        var user = new User(
            Guid.NewGuid(),
            ValidEmail,
            HashedPassword,
            "Juan Pérez",
            emailVerifiedAt: _time.UtcNow.UtcDateTime.AddDays(-31));
        _users.Setup(repository => repository.GetByEmailAsync(ValidEmail, It.IsAny<CancellationToken>()))
            .ReturnsAsync(user);
        _hasher.Setup(hasher => hasher.Verify(ValidPassword, HashedPassword)).Returns(true);

        var result = await CreateSut().LoginAsync(new LoginRequestDto(ValidEmail, ValidPassword));

        result.Challenge.Should().NotBeNull();
        result.Session.Should().BeNull();
        _emailSender.Verify(
            sender => sender.SendOtpAsync(
                ValidEmail,
                Code,
                It.IsAny<DateTime>(),
                AuthChallengePurpose.Login,
                It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task LoginAsync_WhenIntervalIsZero_ShouldAlwaysRequireOtp()
    {
        _otp.LoginVerificationIntervalDays = 0;
        var user = new User(
            Guid.NewGuid(),
            ValidEmail,
            HashedPassword,
            "Juan Pérez",
            emailVerifiedAt: _time.UtcNow.UtcDateTime);
        _users.Setup(repository => repository.GetByEmailAsync(ValidEmail, It.IsAny<CancellationToken>()))
            .ReturnsAsync(user);
        _hasher.Setup(hasher => hasher.Verify(ValidPassword, HashedPassword)).Returns(true);

        var result = await CreateSut().LoginAsync(new LoginRequestDto(ValidEmail, ValidPassword));

        result.Challenge.Should().NotBeNull();
        result.Session.Should().BeNull();
    }

    [Fact]
    public async Task LoginAsync_WithUnknownEmail_ShouldThrowUnauthorized()
    {
        _users.Setup(repository => repository.GetByEmailAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((User?)null);
        _hasher.Setup(hasher => hasher.Verify(It.IsAny<string>(), It.IsAny<string>())).Returns(false);

        var act = async () => await CreateSut().LoginAsync(
            new LoginRequestDto(ValidEmail, ValidPassword));

        await act.Should().ThrowAsync<UnauthorizedAccessException>();
        _challenges.Verify(
            repository => repository.AddAsync(It.IsAny<AuthChallenge>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task LoginAsync_WithWrongPassword_ShouldThrowUnauthorized()
    {
        var user = new User(Guid.NewGuid(), ValidEmail, HashedPassword, "Juan Pérez");
        _users.Setup(repository => repository.GetByEmailAsync(ValidEmail, It.IsAny<CancellationToken>()))
            .ReturnsAsync(user);
        _hasher.Setup(hasher => hasher.Verify(It.IsAny<string>(), HashedPassword)).Returns(false);

        var act = async () => await CreateSut().LoginAsync(
            new LoginRequestDto(ValidEmail, "wrong-password"));

        await act.Should().ThrowAsync<UnauthorizedAccessException>();
    }

    [Fact]
    public async Task LoginAsync_WithUnknownEmail_ShouldLogInternalReasonWithMaskedEmailAndTraceId()
    {
        _users.Setup(repository => repository.GetByEmailAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((User?)null);
        _hasher.Setup(hasher => hasher.Verify(It.IsAny<string>(), It.IsAny<string>())).Returns(false);
        var logger = new CapturingLogger<AuthService>();
        var traceContext = new Mock<ITraceContext>();
        traceContext.SetupGet(context => context.TraceId).Returns("trace-login-unknown");

        var act = async () => await CreateSut(logger, traceContext.Object).LoginAsync(
            new LoginRequestDto(ValidEmail, ValidPassword));

        var exception = (await act.Should().ThrowAsync<UnauthorizedAccessException>()).Which;
        exception.Message.Should().Be("Las credenciales ingresadas son inválidas.");

        var logs = string.Join(Environment.NewLine, logger.Entries.Select(entry => entry.Message));
        logs.Should().Contain("Inicio de sesión solicitado");
        logs.Should().Contain("TraceId=trace-login-unknown");
        logs.Should().Contain("Email=j***@alumno.unlam.edu.ar");
        logs.Should().Contain("Reason=UsuarioInexistente");
        logs.Should().NotContain(ValidEmail);
        logs.Should().NotContain(ValidPassword);
    }

    [Fact]
    public async Task LoginAsync_WithWrongPassword_ShouldLogDifferentInternalReasonButKeepGenericClientMessage()
    {
        var user = new User(Guid.NewGuid(), ValidEmail, HashedPassword, "Juan Pérez");
        _users.Setup(repository => repository.GetByEmailAsync(ValidEmail, It.IsAny<CancellationToken>()))
            .ReturnsAsync(user);
        _hasher.Setup(hasher => hasher.Verify(It.IsAny<string>(), HashedPassword)).Returns(false);
        var logger = new CapturingLogger<AuthService>();
        var traceContext = new Mock<ITraceContext>();
        traceContext.SetupGet(context => context.TraceId).Returns("trace-login-password");

        var act = async () => await CreateSut(logger, traceContext.Object).LoginAsync(
            new LoginRequestDto(ValidEmail, "wrong-password"));

        var exception = (await act.Should().ThrowAsync<UnauthorizedAccessException>()).Which;
        exception.Message.Should().Be("Las credenciales ingresadas son inválidas.");

        var logs = string.Join(Environment.NewLine, logger.Entries.Select(entry => entry.Message));
        logs.Should().Contain("TraceId=trace-login-password");
        logs.Should().Contain("Email=j***@alumno.unlam.edu.ar");
        logs.Should().Contain("Reason=ContrasenaIncorrecta");
        logs.Should().NotContain("UsuarioInexistente");
        logs.Should().NotContain(ValidEmail);
        logs.Should().NotContain("wrong-password");
        logger.Entries.Should().Contain(entry => entry.Level == LogLevel.Warning);
    }

    [Fact]
    public async Task RegisterAsync_WhenSendWindowLimitIsReached_ShouldLogRateLimitWithTraceIdAndMaskedEmail()
    {
        _hasher.Setup(hasher => hasher.Hash(ValidPassword)).Returns(HashedPassword);
        _challenges
            .Setup(repository => repository.CountRequestsByEmailSinceAsync(
                ValidEmail,
                It.IsAny<DateTime>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(_otp.MaxSendsPerWindow);
        var logger = new CapturingLogger<AuthService>();
        var traceContext = new Mock<ITraceContext>();
        traceContext.SetupGet(context => context.TraceId).Returns("trace-limit-window");

        var act = async () => await CreateSut(logger, traceContext.Object).RegisterAsync(
            new RegisterRequestDto(ValidEmail, ValidPassword, "Juan Pérez"));

        await act.Should().ThrowAsync<RateLimitException>();

        var logs = string.Join(Environment.NewLine, logger.Entries.Select(entry => entry.Message));
        logs.Should().Contain("Registro iniciado");
        logs.Should().Contain("TraceId=trace-limit-window");
        logs.Should().Contain("Email=j***@alumno.unlam.edu.ar");
        logs.Should().Contain("Rule=SendWindow");
        logs.Should().NotContain(ValidEmail);
        logger.Entries.Should().Contain(entry => entry.Level == LogLevel.Warning);
    }

    [Fact]
    public async Task RegisterAsync_WithValidData_ShouldLogStartAndOtpRecordWithoutFullEmailOrCode()
    {
        _hasher.Setup(hasher => hasher.Hash(ValidPassword)).Returns(HashedPassword);
        var logger = new CapturingLogger<AuthService>();
        var traceContext = new Mock<ITraceContext>();
        traceContext.SetupGet(context => context.TraceId).Returns("trace-register-ok");

        await CreateSut(logger, traceContext.Object).RegisterAsync(
            new RegisterRequestDto(ValidEmail, ValidPassword, "Juan Pérez"));

        var logs = string.Join(Environment.NewLine, logger.Entries.Select(entry => entry.Message));
        logs.Should().Contain("Registro iniciado");
        logs.Should().Contain("OtpRequestLogs");
        logs.Should().Contain("TraceId=trace-register-ok");
        logs.Should().Contain("Email=j***@alumno.unlam.edu.ar");
        logs.Should().NotContain(ValidEmail);
        logs.Should().NotContain(Code);
    }

    [Fact]
    public async Task VerifyRegistrationAsync_WithValidCode_ShouldCreateVerifiedUser()
    {
        var challenge = CreateChallenge(AuthChallengePurpose.Registration);
        _challenges.Setup(repository => repository.GetByIdForUpdateAsync(ChallengeId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(challenge);
        _users.Setup(repository => repository.GetByEmailAsync(ValidEmail, It.IsAny<CancellationToken>()))
            .ReturnsAsync((User?)null);

        var result = await CreateSut().VerifyRegistrationAsync(
            new VerifyOtpRequestDto(ChallengeId, Code));

        result.Token.Should().Be(Token);
        result.User.Email.Should().Be(ValidEmail);
        result.User.Role.Should().Be(nameof(UserRole.Student));
        challenge.IsConsumed.Should().BeTrue();
        _users.Verify(
            repository => repository.AddAsync(
                It.Is<User>(user => user.Email == ValidEmail && user.IsEmailVerified),
                It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task VerifyRegistrationAsync_WhenEmailAlreadyExists_ShouldConsumeCodeAndThrow()
    {
        var challenge = CreateChallenge(AuthChallengePurpose.Registration);
        _challenges.Setup(repository => repository.GetByIdForUpdateAsync(ChallengeId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(challenge);
        _users.Setup(repository => repository.GetByEmailAsync(ValidEmail, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new User(Guid.NewGuid(), ValidEmail, HashedPassword, "Ya existe"));

        var act = async () => await CreateSut().VerifyRegistrationAsync(
            new VerifyOtpRequestDto(ChallengeId, Code));

        await act.Should().ThrowAsync<DomainException>().WithMessage("*ya tiene una cuenta*");
        challenge.IsConsumed.Should().BeTrue();
        _users.Verify(repository => repository.AddAsync(It.IsAny<User>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task VerifyLoginAsync_WithValidCode_ShouldMarkEmailVerifiedAndReturnSession()
    {
        var user = new User(
            Guid.NewGuid(),
            ValidEmail,
            HashedPassword,
            "Juan Pérez",
            emailVerifiedAt: _time.UtcNow.UtcDateTime.AddMonths(-2));
        var challenge = CreateChallenge(AuthChallengePurpose.Login, user.Id);
        _challenges.Setup(repository => repository.GetByIdForUpdateAsync(ChallengeId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(challenge);
        _users.Setup(repository => repository.GetByIdAsync(user.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(user);

        var result = await CreateSut().VerifyLoginAsync(
            new VerifyOtpRequestDto(ChallengeId, Code));

        result.Token.Should().Be(Token);
        result.User.UserId.Should().Be(user.Id);
        user.IsEmailVerified.Should().BeTrue();
        user.EmailVerifiedAt.Should().Be(_time.UtcNow.UtcDateTime);
        challenge.IsConsumed.Should().BeTrue();
    }

    [Fact]
    public async Task VerifyLoginAsync_WithInvalidCode_ShouldIncrementAttemptsAndThrow()
    {
        var user = new User(Guid.NewGuid(), ValidEmail, HashedPassword, "Juan Pérez");
        var challenge = CreateChallenge(AuthChallengePurpose.Login, user.Id);
        _challenges.Setup(repository => repository.GetByIdForUpdateAsync(ChallengeId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(challenge);
        _secureTokens.Setup(generator => generator.VerifyOtp(
            It.IsAny<string>(),
            It.IsAny<string>(),
            It.IsAny<string>())).Returns(false);

        var act = async () => await CreateSut().VerifyLoginAsync(
            new VerifyOtpRequestDto(ChallengeId, "000000"));

        await act.Should().ThrowAsync<DomainException>();
        challenge.AttemptCount.Should().Be(1);
        challenge.IsConsumed.Should().BeFalse();
    }

    [Fact]
    public async Task ResendAsync_AfterCooldown_ShouldRotateCodeAndSendAgain()
    {
        var challenge = CreateChallenge(
            AuthChallengePurpose.Login,
            userId: Guid.NewGuid(),
            createdAt: _time.UtcNow.UtcDateTime.AddMinutes(-2));
        _challenges.Setup(repository => repository.GetByIdForUpdateAsync(ChallengeId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(challenge);

        var result = await CreateSut().ResendAsync(new ResendOtpRequestDto(ChallengeId));

        result.ChallengeId.Should().Be(ChallengeId);
        challenge.LastSentAt.Should().Be(_time.UtcNow.UtcDateTime);
        _emailSender.Verify(
            sender => sender.SendOtpAsync(
                ValidEmail,
                Code,
                It.IsAny<DateTime>(),
                AuthChallengePurpose.Login,
                It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task ResendAsync_DuringCooldown_ShouldThrowRateLimit()
    {
        var challenge = CreateChallenge(AuthChallengePurpose.Login, userId: Guid.NewGuid());
        _challenges.Setup(repository => repository.GetByIdForUpdateAsync(ChallengeId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(challenge);

        var act = async () => await CreateSut().ResendAsync(new ResendOtpRequestDto(ChallengeId));

        await act.Should().ThrowAsync<RateLimitException>();
    }

    [Fact]
    public async Task VerifyLoginAsync_WhenInvalidCode_ShouldPersistAttemptBeforeThrowing()
    {
        var user = new User(Guid.NewGuid(), ValidEmail, HashedPassword, "Juan Pérez");
        var challenge = CreateChallenge(AuthChallengePurpose.Login, user.Id);
        _challenges.Setup(repository => repository.GetByIdForUpdateAsync(ChallengeId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(challenge);
        _secureTokens.Setup(generator => generator.VerifyOtp(
            It.IsAny<string>(),
            It.IsAny<string>(),
            It.IsAny<string>())).Returns(false);

        var transactionFailed = false;
        _unitOfWork
            .Setup(unit => unit.ExecuteInTransactionAsync(
                It.IsAny<Func<CancellationToken, Task>>(),
                It.IsAny<CancellationToken>()))
            .Returns(async (Func<CancellationToken, Task> operation, CancellationToken token) =>
            {
                try
                {
                    await operation(token);
                }
                catch
                {
                    transactionFailed = true;
                    throw;
                }
            });

        var act = async () => await CreateSut().VerifyLoginAsync(
            new VerifyOtpRequestDto(ChallengeId, "000000"));

        await act.Should().ThrowAsync<DomainException>();
        transactionFailed.Should().BeFalse();
        challenge.AttemptCount.Should().Be(1);
        challenge.IsConsumed.Should().BeFalse();
    }

    [Fact]
    public async Task VerifyLoginAsync_WhenInvalidCodeReachesMaxAttempts_ShouldConsumeBeforeThrowing()
    {
        var user = new User(Guid.NewGuid(), ValidEmail, HashedPassword, "Juan Pérez");
        var challenge = CreateChallenge(AuthChallengePurpose.Login, user.Id);
        for (var attempt = 0; attempt < _otp.MaxAttempts - 1; attempt++)
        {
            challenge.RegisterFailedAttempt();
        }

        _challenges.Setup(repository => repository.GetByIdForUpdateAsync(ChallengeId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(challenge);
        _secureTokens.Setup(generator => generator.VerifyOtp(
            It.IsAny<string>(),
            It.IsAny<string>(),
            It.IsAny<string>())).Returns(false);

        var act = async () => await CreateSut().VerifyLoginAsync(
            new VerifyOtpRequestDto(ChallengeId, "000000"));

        await act.Should().ThrowAsync<DomainException>();
        challenge.AttemptCount.Should().Be(_otp.MaxAttempts);
        challenge.IsConsumed.Should().BeTrue();
    }

    [Fact]
    public async Task VerifyLoginAsync_WhenConcurrentConflict_ShouldThrowDomainException()
    {
        _unitOfWork
            .Setup(unit => unit.ExecuteInTransactionAsync(
                It.IsAny<Func<CancellationToken, Task>>(),
                It.IsAny<CancellationToken>()))
            .ThrowsAsync(new ConflictException("conflicto concurrente"));

        var act = async () => await CreateSut().VerifyLoginAsync(
            new VerifyOtpRequestDto(ChallengeId, Code));

        await act.Should().ThrowAsync<DomainException>()
            .WithMessage("El código es inválido o expiró. Pedí uno nuevo.");
    }

    [Fact]
    public async Task VerifyRegistrationAsync_WhenConcurrentConflict_ShouldThrowDomainException()
    {
        _unitOfWork
            .Setup(unit => unit.ExecuteInTransactionAsync(
                It.IsAny<Func<CancellationToken, Task>>(),
                It.IsAny<CancellationToken>()))
            .ThrowsAsync(new ConflictException("conflicto concurrente"));

        var act = async () => await CreateSut().VerifyRegistrationAsync(
            new VerifyOtpRequestDto(ChallengeId, Code));

        await act.Should().ThrowAsync<DomainException>()
            .WithMessage("El código es inválido o expiró. Pedí uno nuevo.");
    }

    [Fact]
    public async Task ResendAsync_WhenConcurrentConflict_ShouldThrowDomainException()
    {
        _unitOfWork
            .Setup(unit => unit.ExecuteInTransactionAsync(
                It.IsAny<Func<CancellationToken, Task>>(),
                It.IsAny<CancellationToken>()))
            .ThrowsAsync(new ConflictException("conflicto concurrente"));

        var act = async () => await CreateSut().ResendAsync(
            new ResendOtpRequestDto(ChallengeId));

        await act.Should().ThrowAsync<DomainException>()
            .WithMessage("El código es inválido o expiró. Pedí uno nuevo.");
    }

    [Fact]
    public async Task RegisterAsync_WithNullRequest_ShouldThrowArgumentNullException()
    {
        var act = async () => await CreateSut().RegisterAsync(null!);

        await act.Should().ThrowAsync<ArgumentNullException>();
    }

    private AuthChallenge CreateChallenge(
        AuthChallengePurpose purpose,
        Guid? userId = null,
        DateTime? createdAt = null)
    {
        var created = createdAt ?? _time.UtcNow.UtcDateTime;

        return new AuthChallenge(
            ChallengeId,
            purpose,
            ValidEmail,
            "otp-hash",
            created,
            created.AddMinutes(10),
            _otp.MaxAttempts,
            userId,
            purpose == AuthChallengePurpose.Registration ? HashedPassword : null,
            purpose == AuthChallengePurpose.Registration ? "Juan Pérez" : null);
    }

    private sealed class TestTimeProvider : TimeProvider
    {
        public DateTimeOffset UtcNow { get; set; } = DateTimeOffset.UtcNow;

        public override DateTimeOffset GetUtcNow() => UtcNow;
    }
}
