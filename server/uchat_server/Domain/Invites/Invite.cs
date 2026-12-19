using System.Security.Cryptography;
using uchat.Contracts;
using uchat_server.Domain.Common;

namespace uchat_server.Domain.Invites;

public static class InviteErrors
{
    public static readonly Error EmptyCode =
        Error.Validation("Invite.EmptyCode", "Invite code must not be empty.");

    public static readonly Error CodeTooLong =
        Error.Validation("Invite.CodeTooLong", $"Invite code must not exceed {DomainConstraints.InviteCodeMaxLength} characters.");

    public static readonly Error InvalidExpiration =
        Error.Validation("Invite.InvalidExpiration", "Invite expiration must be in the future.");

    public static readonly Error MissingIssuer =
        Error.Validation("Invite.MissingIssuer", "Direct chat invite requires an issuer user.");

    public static readonly Error EmptyConsumer =
        Error.Validation("Invite.EmptyConsumer", "Consumer user id must not be empty.");

    public static readonly Error NotFound =
        Error.NotFound("Invite.NotFound", "Invite was not found.");

    public static readonly Error AlreadyUsed =
        Error.Conflict("Invite.AlreadyUsed", "Invite has already been used.");

    public static readonly Error Expired =
        Error.Conflict("Invite.Expired", "Invite has expired.");

    public static readonly Error CannotAcceptOwnInvite =
        Error.Conflict("Invite.CannotAcceptOwnInvite", "Issuer cannot consume their own direct chat invite.");

    public static readonly Error DailyLimitReached =
        Error.Conflict("Invite.DailyLimitReached", "Daily registration invite limit reached.");

    public static readonly Error InvalidType =
        Error.Validation("Invite.InvalidType", "Invite type is invalid.");
}

public sealed class Invite : Entity
{
    private Invite()
    {
    }

    private Invite(string code, InviteType type, Guid? issuerUserId, DateTime expiresAtUtc)
    {
        Code = code;
        Type = type;
        IssuerUserId = issuerUserId;
        ExpiresAtUtc = expiresAtUtc;
    }

    public string Code { get; private set; } = string.Empty;
    public InviteType Type { get; private set; }
    public Guid? IssuerUserId { get; private set; }
    public Guid? ConsumedByUserId { get; private set; }
    public DateTime ExpiresAtUtc { get; private set; }
    public bool IsConsumed { get; private set; }

    public static Result<Invite> Create(
        InviteType type,
        Guid? issuerUserId,
        DateTime expiresAtUtc,
        DateTime utcNow) =>
        Create(GenerateCode(), type, issuerUserId, expiresAtUtc, utcNow);

    public static Result<Invite> Create(
        string code,
        InviteType type,
        Guid? issuerUserId,
        DateTime expiresAtUtc,
        DateTime utcNow)
    {
        Result<string> validCode = Ensure.Text(code, InviteErrors.EmptyCode)
            .MaxLength(DomainConstraints.InviteCodeMaxLength, InviteErrors.CodeTooLong);

        if (validCode.IsFailure)
        {
            return validCode.Error;
        }

        if (expiresAtUtc <= utcNow)
        {
            return InviteErrors.InvalidExpiration;
        }

        var issuerError = type switch
        {
            InviteType.DirectChat when !issuerUserId.HasValue || issuerUserId.Value == Guid.Empty => InviteErrors.MissingIssuer,
            InviteType.Registration when issuerUserId.HasValue && issuerUserId.Value == Guid.Empty => InviteErrors.MissingIssuer,
            InviteType.DirectChat or InviteType.Registration => null,
            _ => InviteErrors.InvalidType,
        };

        if (issuerError is not null)
        {
            return issuerError;
        }

        return new Invite(validCode.Value, type, issuerUserId, expiresAtUtc);
    }

    public Result Consume(Guid consumerUserId, DateTime utcNow)
    {
        if (consumerUserId == Guid.Empty)
        {
            return InviteErrors.EmptyConsumer;
        }

        if (IsConsumed)
        {
            return InviteErrors.AlreadyUsed;
        }

        if (IsExpiredAt(utcNow))
        {
            return InviteErrors.Expired;
        }

        if (Type == InviteType.DirectChat && IssuerUserId == consumerUserId)
        {
            return InviteErrors.CannotAcceptOwnInvite;
        }

        ConsumedByUserId = consumerUserId;
        IsConsumed = true;
        return Result.Success();
    }

    public bool IsExpiredAt(DateTime utcNow) => utcNow >= ExpiresAtUtc;

    private static string GenerateCode() =>
        Convert.ToHexString(RandomNumberGenerator.GetBytes(8));
}
