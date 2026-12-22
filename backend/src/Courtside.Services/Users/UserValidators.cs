using Courtside.Core.Dtos;

using FluentValidation;

namespace Courtside.Services.Users;

internal sealed class ConnectPlayerRequestValidator : AbstractValidator<ConnectPlayerRequest>
{
    public ConnectPlayerRequestValidator() => RuleFor(r => r.PlayerId).NotEmpty();
}
