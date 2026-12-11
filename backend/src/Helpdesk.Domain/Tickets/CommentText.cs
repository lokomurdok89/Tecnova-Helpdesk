namespace Helpdesk.Domain.Tickets;

public sealed class CommentText
{
    public const int MinLength = 2;
    public const int MaxLength = 1000;

    public CommentText(string value)
    {
        if (!IsValid(value))
        {
            throw new ArgumentException("Invalid comment text length or content.", nameof(value));
        }

        Value = value;
    }

    public string Value { get; }

    public static bool IsValid(string? value) =>
        !string.IsNullOrWhiteSpace(value) && value.Length is >= MinLength and <= MaxLength;
}
