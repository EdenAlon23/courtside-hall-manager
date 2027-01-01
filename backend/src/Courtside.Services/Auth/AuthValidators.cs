using Courtside.Core.Dtos;
using Courtside.Core.Entities;
using Courtside.Services.Validation;

using FluentValidation;

namespace Courtside.Services.Auth;

internal sealed class RegisterRequestValidator : AbstractValidator<RegisterRequest>
{
    public const int MinPasswordLength = 10;

    // Short list of the most common passwords; enough to block the obvious ones without a large dependency.
    private static readonly HashSet<string> CommonPasswords = new(StringComparer.OrdinalIgnoreCase)
    {
        "1234567890", "12345678910", "qwertyuiop", "password12", "password123", "1q2w3e4r5t",
        "qwerty1234", "iloveyou12", "abcdefghij", "0123456789", "1111111111", "aaaaaaaaaa",
    };

    internal static bool IsCommon(string? password) => password is not null && CommonPasswords.Contains(password);

    public RegisterRequestValidator()
    {
        RuleFor(r => r.FullName).NotEmpty().MaximumLength(100);
        RuleFor(r => r.Email).NotEmpty().EmailAddress().MaximumLength(254);
        // The domain is what makes an account a demo account, so only the seeder may create one.
        RuleFor(r => r.Email)
            .Must(e => !AuthService.NormalizeEmail(e).EndsWith(User.SharedDemoDomain, StringComparison.Ordinal))
            .When(r => r.Email is not null)
            .WithMessage(_ => ServerText.Localize(ServerText.EmailNotAllowed));
        RuleFor(r => r.Password)
            .NotEmpty()
            .MinimumLength(MinPasswordLength)
            .MaximumLength(128)
            .Must(p => !IsCommon(p)).WithMessage(_ => ServerText.Localize("Password is too common."));
        RuleFor(r => r.Phone)
            .Must(p => PhoneNumbers.NormalizeIsraeli(p) is not null)
            .When(r => !string.IsNullOrWhiteSpace(r.Phone))
            .WithMessage(_ => ServerText.Localize("Phone must be a valid Israeli number."));
        RuleFor(r => r.AcceptedPrivacyPolicy).Equal(true).WithMessage(_ => ServerText.Localize(ServerText.PrivacyNotAccepted));
    }
}

internal sealed class DeleteAccountRequestValidator : AbstractValidator<DeleteAccountRequest>
{
    public DeleteAccountRequestValidator() => RuleFor(r => r.Password).NotEmpty().MaximumLength(128);
}

internal sealed class LoginRequestValidator : AbstractValidator<LoginRequest>
{
    public LoginRequestValidator()
    {
        RuleFor(r => r.Email).NotEmpty().MaximumLength(254);
        RuleFor(r => r.Password).NotEmpty().MaximumLength(128);
    }
}

internal sealed class UpdateProfileRequestValidator : AbstractValidator<UpdateProfileRequest>
{
    public UpdateProfileRequestValidator()
    {
        RuleFor(r => r.FullName).NotEmpty().MaximumLength(100);
        RuleFor(r => r.Phone)
            .Must(p => PhoneNumbers.NormalizeIsraeli(p) is not null)
            .When(r => !string.IsNullOrWhiteSpace(r.Phone))
            .WithMessage(_ => ServerText.Localize("Phone must be a valid Israeli number."));
    }
}

internal sealed class ChangePasswordRequestValidator : AbstractValidator<ChangePasswordRequest>
{
    public ChangePasswordRequestValidator()
    {
        RuleFor(r => r.CurrentPassword).NotEmpty().MaximumLength(128);
        RuleFor(r => r.NewPassword)
            .NotEmpty()
            .MinimumLength(RegisterRequestValidator.MinPasswordLength)
            .MaximumLength(128)
            .Must(p => !RegisterRequestValidator.IsCommon(p)).WithMessage(_ => ServerText.Localize("Password is too common."))
            .NotEqual(r => r.CurrentPassword).WithMessage(_ => ServerText.Localize("The new password must be different from the current one."));
    }
}
