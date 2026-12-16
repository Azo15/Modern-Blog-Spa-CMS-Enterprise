using BusinessLayer.CQRS.Commands;
using FluentValidation;

namespace BusinessLayer.ValidationRules;

public sealed class AnalyzeLogFileValidator : AbstractValidator<AnalyzeLogFileCommand>
{
    public AnalyzeLogFileValidator()
    {
        RuleFor(x => x.LogsDirectory).NotEmpty();
        RuleFor(x => x.FileName)
            .NotEmpty()
            .MaximumLength(120)
            .Must(name => !string.IsNullOrWhiteSpace(name) && !name.Contains("..") && !name.Contains('/') && !name.Contains('\\'))
            .WithMessage("Geçersiz log dosyası adı.");
        RuleFor(x => x.LevelFilter)
            .Must(x => x is "All" or "ErrorsAndWarnings" or "ErrorsOnly")
            .WithMessage("Geçersiz seviye filtresi.");
        RuleFor(x => x.MaxLines).InclusiveBetween(10, 400);
    }
}
