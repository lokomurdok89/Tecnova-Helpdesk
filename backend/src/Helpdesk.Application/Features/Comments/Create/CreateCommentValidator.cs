using FluentValidation;
using Helpdesk.Domain.Tickets;

namespace Helpdesk.Application.Features.Comments.Create;

public sealed class CreateCommentValidator : AbstractValidator<CreateCommentCommand>
{
    public CreateCommentValidator() =>
        RuleFor(command => command.Comment)
            .Must(CommentText.IsValid)
            .WithMessage($"El comentario debe tener entre {CommentText.MinLength} y {CommentText.MaxLength} caracteres.");
}
