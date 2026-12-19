using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using uchat_server.Domain.Attachments;
using uchat_server.Domain.Common;

namespace uchat_server.Infrastructure.Persistence.Configurations;

internal sealed class AttachmentConfiguration : IEntityTypeConfiguration<Attachment>
{
    public void Configure(EntityTypeBuilder<Attachment> builder)
    {
        builder.HasKey(a => a.Id);
        builder.HasIndex(a => a.ChatId);
        builder.Property(a => a.ContentType)
            .HasMaxLength(DomainConstraints.AttachmentContentTypeMaxLength)
            .IsRequired();
        builder.Ignore(a => a.DomainEvents);
    }
}
