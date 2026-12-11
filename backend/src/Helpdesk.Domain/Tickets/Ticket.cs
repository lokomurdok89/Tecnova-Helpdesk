namespace Helpdesk.Domain.Tickets;

public sealed class Ticket
{
    public const int MinTitleLength = 5;
    public const int MaxTitleLength = 120;
    public const int MinDescriptionLength = 10;
    public const int MaxDescriptionLength = 2000;

    private Ticket(string title, string description, TicketPriority priority, string createdBy, DateTimeOffset createdAt)
    {
        ValidateDetails(title, description, priority);
        ArgumentException.ThrowIfNullOrWhiteSpace(createdBy);

        Title = title;
        Description = description;
        Priority = priority;
        CreatedBy = createdBy;
        CreatedAt = createdAt.ToUniversalTime();
        UpdatedAt = CreatedAt;
    }

    public int Id { get; private init; }
    public string Title { get; private set; }
    public string Description { get; private set; }
    public TicketPriority Priority { get; private set; }
    public TicketStatus Status { get; private set; } = TicketStatus.Open;
    public DateTimeOffset CreatedAt { get; }
    public DateTimeOffset UpdatedAt { get; private set; }
    public string CreatedBy { get; }
    public int LastStatusSequence { get; private set; }
    public string? SupportUserId { get; private set; }

    public void AssignSupport(string? userId) => SupportUserId = userId;

    public static Ticket Create(
        string title, string description, TicketPriority priority, string createdBy, DateTimeOffset createdAt) =>
        new(title, description, priority, createdBy, createdAt);

    public bool UpdateDetails(string title, string description, TicketPriority priority, DateTimeOffset updatedAt)
    {
        ValidateDetails(title, description, priority);
        if (Title == title && Description == description && Priority == priority)
        {
            return false;
        }

        Title = title;
        Description = description;
        Priority = priority;
        UpdatedAt = updatedAt.ToUniversalTime();
        return true;
    }

    // Reconstitutes a ticket from trusted persisted data, not from a client request.
    public static Ticket Restore(
        int id,
        string title,
        string description,
        TicketPriority priority,
        TicketStatus status,
        DateTimeOffset createdAt,
        DateTimeOffset updatedAt,
        string createdBy,
        int lastStatusSequence)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(id);
        ArgumentOutOfRangeException.ThrowIfNegative(lastStatusSequence);

        if (!Enum.IsDefined(status))
        {
            throw new ArgumentOutOfRangeException(nameof(status));
        }

        if ((status == TicketStatus.Open) != (lastStatusSequence == 0))
        {
            throw new ArgumentException("Only an open ticket has no status transitions.", nameof(lastStatusSequence));
        }

        return new Ticket(title, description, priority, createdBy, createdAt)
        {
            Id = id,
            Status = status,
            UpdatedAt = updatedAt.ToUniversalTime(),
            LastStatusSequence = lastStatusSequence
        };
    }

    // Returns only the new history entries; the caller persists them with this ticket.
    public IReadOnlyList<TicketStatusTransition> ChangeStatus(
        TicketStatus destination, string changedBy, DateTimeOffset changedAt)
    {
        if (!Enum.IsDefined(destination))
        {
            throw new ArgumentOutOfRangeException(nameof(destination));
        }

        if (destination == Status)
        {
            return [];
        }

        if (Status == TicketStatus.Closed || destination == TicketStatus.Open)
        {
            throw new InvalidTicketStatusTransitionException(Status, destination);
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(changedBy);
        if (Id == 0)
        {
            throw new InvalidOperationException("A ticket must have a persisted identifier before changing status.");
        }

        var timestamp = changedAt.ToUniversalTime();
        var current = Status;
        var sequence = LastStatusSequence;
        var transitions = new List<TicketStatusTransition>();

        while (current != destination)
        {
            var next = current switch
            {
                TicketStatus.Open => TicketStatus.InProgress,
                TicketStatus.InProgress => TicketStatus.Resolved,
                TicketStatus.Resolved when destination == TicketStatus.InProgress => TicketStatus.InProgress,
                TicketStatus.Resolved => TicketStatus.Closed,
                _ => throw new InvalidTicketStatusTransitionException(Status, destination)
            };

            sequence = checked(sequence + 1);
            transitions.Add(new TicketStatusTransition(Id, sequence, current, next, timestamp, changedBy));
            current = next;
        }

        Status = destination;
        UpdatedAt = timestamp;
        LastStatusSequence = sequence;

        return transitions.AsReadOnly();
    }

    private static void ValidateDetails(string title, string description, TicketPriority priority)
    {
        ArgumentNullException.ThrowIfNull(title);
        ArgumentNullException.ThrowIfNull(description);

        if (title.Length is < MinTitleLength or > MaxTitleLength || string.IsNullOrWhiteSpace(title))
        {
            throw new ArgumentOutOfRangeException(nameof(title));
        }

        if (description.Length is < MinDescriptionLength or > MaxDescriptionLength || string.IsNullOrWhiteSpace(description))
        {
            throw new ArgumentOutOfRangeException(nameof(description));
        }

        if (!Enum.IsDefined(priority))
        {
            throw new ArgumentOutOfRangeException(nameof(priority));
        }
    }
}
