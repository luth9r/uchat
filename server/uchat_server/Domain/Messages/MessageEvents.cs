using uchat_server.Domain.Common;

namespace uchat_server.Domain.Messages;

public sealed record MessageSentDomainEvent(Guid MessageId, Guid ChatId, Guid SenderId, DateTime SentAtUtc)
    : IDomainEvent;

public sealed record MessageEditedDomainEvent(Guid MessageId, Guid ChatId)
    : IDomainEvent;

public sealed record MessageDeletedDomainEvent(Guid MessageId, Guid ChatId)
    : IDomainEvent;

public sealed record MessageReactionUpdatedDomainEvent(Guid MessageId, Guid ChatId)
    : IDomainEvent;
