using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using uchat_server.Domain.Common;
using uchat_server.Domain.Messages;

namespace uchat_server.Infrastructure.Persistence.Configurations;

internal sealed class MessageReactionConfiguration : IEntityTypeConfiguration<MessageReaction>
{
    public void Configure(EntityTypeBuilder<MessageReaction> builder)
    {
        builder.HasKey(r => new { r.MessageId, r.UserId, r.Emoji });
        builder.HasIndex(r => r.MessageId);
        builder.Property(r => r.Emoji).HasMaxLength(DomainConstraints.ReactionEmojiMaxLength).IsRequired();
    }
}
