using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using uchat_server.Domain.Common;
using uchat_server.Domain.Messages;

namespace uchat_server.Infrastructure.Persistence.Configurations;

internal sealed class MessageConfiguration : IEntityTypeConfiguration<Message>
{
    public void Configure(EntityTypeBuilder<Message> builder)
    {
        builder.HasKey(m => m.Id);
        builder.HasIndex(m => new { m.ChatId, m.Id });
        builder.Property(m => m.Content).HasMaxLength(DomainConstraints.MessageMaxLength).IsRequired();
        builder.Ignore(m => m.DomainEvents);
    }
}
