using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using uchat_server.Domain.Chats;
using uchat_server.Domain.Common;

namespace uchat_server.Infrastructure.Persistence.Configurations;

internal sealed class ChatConfiguration : IEntityTypeConfiguration<Chat>
{
    public void Configure(EntityTypeBuilder<Chat> builder)
    {
        builder.HasKey(c => c.Id);
        builder.Property(c => c.KeyExchangeInitiatorUserId);
        builder.Property(c => c.KeyExchangePayload)
               .HasMaxLength(DomainConstraints.KeyExchangePayloadMaxLength);
        builder.HasMany(c => c.Members)
               .WithOne()
               .HasForeignKey(m => m.ChatId)
               .OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(c => c.Members).UsePropertyAccessMode(PropertyAccessMode.Field);
        builder.Ignore(c => c.DomainEvents);
    }
}
