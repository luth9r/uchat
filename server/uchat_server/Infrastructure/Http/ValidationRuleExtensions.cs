using FluentValidation;
using uchat_server.Domain.Common;

namespace uchat_server.Infrastructure.Http;

internal static class ValidationRuleExtensions
{
    public static IRuleBuilderOptions<T, string> ValidClientAuthHash<T>(this IRuleBuilder<T, string> ruleBuilder) =>
        ruleBuilder
            .NotEmpty()
            .MinimumLength(DomainConstraints.ClientAuthHashMinLength);
}
