using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using uchat_server.Domain.Common;
using uchat_server.Domain.Users;

namespace uchat_server.Infrastructure.Persistence.Configurations;

internal sealed class UserConfiguration : IEntityTypeConfiguration<User>
{
    public void Configure(EntityTypeBuilder<User> builder)
    {
        builder.HasKey(u => u.Id);
        builder.Property(u => u.PasswordHash).HasMaxLength(DomainConstraints.PasswordHashMaxLength).IsRequired();
        builder.Property(u => u.PublicKey).HasMaxLength(DomainConstraints.PublicKeyMaxLength).IsRequired();
        builder.Property(u => u.EncryptedPrivateKey).HasMaxLength(DomainConstraints.EncryptedPrivateKeyMaxLength).IsRequired();
        builder.Ignore(u => u.DomainEvents);
    }
}
