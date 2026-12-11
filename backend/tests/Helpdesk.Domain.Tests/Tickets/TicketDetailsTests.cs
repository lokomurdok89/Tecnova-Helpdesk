using Helpdesk.Domain.Tickets;
using Xunit;

namespace Helpdesk.Domain.Tests.Tickets;

public sealed class TicketDetailsTests
{
    private static readonly DateTimeOffset Created = new(2026, 12, 10, 10, 0, 0, TimeSpan.FromHours(-5));
    private static readonly DateTimeOffset Changed = Created.AddMinutes(30);

    [Fact]
    public void UpdateDetailsChangesOnlyEditableFieldsAndUtcUpdatedAt()
    {
        var ticket = Ticket.Restore(42, "Printer offline", "The printer is not responding.", TicketPriority.Low,
            TicketStatus.Resolved, Created, Created.AddMinutes(15), "owner", 2);

        Assert.True(ticket.UpdateDetails("Printer repaired", "The printer is now responding.", TicketPriority.High, Changed));

        Assert.Equal("Printer repaired", ticket.Title);
        Assert.Equal("The printer is now responding.", ticket.Description);
        Assert.Equal(TicketPriority.High, ticket.Priority);
        Assert.Equal(42, ticket.Id);
        Assert.Equal("owner", ticket.CreatedBy);
        Assert.Equal(TicketStatus.Resolved, ticket.Status);
        Assert.Equal(2, ticket.LastStatusSequence);
        Assert.Equal(Created.ToUniversalTime(), ticket.CreatedAt);
        Assert.Equal(Changed.ToUniversalTime(), ticket.UpdatedAt);
        Assert.Equal(TimeSpan.Zero, ticket.UpdatedAt.Offset);
    }

    [Fact]
    public void UnchangedDetailsPreserveUpdatedAt()
    {
        var ticket = CreateTicket();

        Assert.False(ticket.UpdateDetails(ticket.Title, ticket.Description, ticket.Priority, Changed));
        Assert.Equal(Created.ToUniversalTime(), ticket.UpdatedAt);
    }

    [Theory]
    [InlineData("    ", "Valid description", TicketPriority.Low, "title")]
    [InlineData("Valid title", "          ", TicketPriority.Low, "description")]
    [InlineData("Valid title", "Valid description", (TicketPriority)99, "priority")]
    public void InvalidDetailsDoNotPartiallyMutateTicket(string title, string description, TicketPriority priority, string field)
    {
        var ticket = CreateTicket();

        Assert.Throws<ArgumentOutOfRangeException>(field, () => ticket.UpdateDetails(title, description, priority, Changed));
        Assert.Equal("Printer offline", ticket.Title);
        Assert.Equal("The printer is not responding.", ticket.Description);
        Assert.Equal(TicketPriority.Low, ticket.Priority);
        Assert.Equal(Created.ToUniversalTime(), ticket.UpdatedAt);
    }

    private static Ticket CreateTicket() =>
        Ticket.Create("Printer offline", "The printer is not responding.", TicketPriority.Low, "owner", Created);
}
