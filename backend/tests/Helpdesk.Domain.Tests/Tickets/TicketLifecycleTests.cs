using Helpdesk.Domain.Tickets;
using Xunit;

namespace Helpdesk.Domain.Tests.Tickets;

public sealed class TicketLifecycleTests
{
    private const string Creator = "user-42";
    private const int TicketId = 100;
    private static readonly DateTimeOffset CreatedAt = new(2026, 12, 10, 10, 0, 0, TimeSpan.FromHours(-5));
    private static readonly DateTimeOffset ChangedAt = CreatedAt.AddMinutes(15);

    [Theory]
    [InlineData(TicketPriority.Low)]
    [InlineData(TicketPriority.Medium)]
    [InlineData(TicketPriority.High)]
    [InlineData(TicketPriority.Critical)]
    public void CreateStartsOpenWithoutHistory(TicketPriority priority)
    {
        var ticket = Ticket.Create("Printer offline", "The printer is not responding.", priority, Creator, CreatedAt);

        Assert.Equal(TicketStatus.Open, ticket.Status);
        Assert.Equal(0, ticket.LastStatusSequence);
        Assert.Equal(priority, ticket.Priority);
        Assert.Equal(Creator, ticket.CreatedBy);
        Assert.Equal(CreatedAt.ToUniversalTime(), ticket.CreatedAt);
        Assert.Equal(TimeSpan.Zero, ticket.CreatedAt.Offset);
        Assert.Equal(ticket.CreatedAt, ticket.UpdatedAt);
        Assert.Equal(TimeSpan.Zero, ticket.UpdatedAt.Offset);
    }

    [Theory]
    [InlineData(5, 10)]
    [InlineData(120, 2000)]
    public void CreateAcceptsRequiredLengthBoundaries(int titleLength, int descriptionLength)
    {
        var ticket = Ticket.Create(new string('a', titleLength), new string('b', descriptionLength),
            TicketPriority.Low, Creator, CreatedAt);

        Assert.Equal(titleLength, ticket.Title.Length);
        Assert.Equal(descriptionLength, ticket.Description.Length);
    }

    [Theory]
    [InlineData(4, 10, "title")]
    [InlineData(121, 10, "title")]
    [InlineData(5, 9, "description")]
    [InlineData(5, 2001, "description")]
    public void CreateRejectsLengthsOutsideContract(int titleLength, int descriptionLength, string parameter)
    {
        Assert.Throws<ArgumentOutOfRangeException>(parameter, () => Ticket.Create(
            new string('a', titleLength), new string('b', descriptionLength), TicketPriority.Low, Creator, CreatedAt));
    }

    [Theory]
    [InlineData(TicketStatus.Open, TicketStatus.InProgress, 0, 1)]
    [InlineData(TicketStatus.Open, TicketStatus.Resolved, 0, 2)]
    [InlineData(TicketStatus.Open, TicketStatus.Closed, 0, 3)]
    [InlineData(TicketStatus.InProgress, TicketStatus.Resolved, 1, 1)]
    [InlineData(TicketStatus.InProgress, TicketStatus.Closed, 1, 2)]
    [InlineData(TicketStatus.Resolved, TicketStatus.Closed, 2, 1)]
    public void AdvanceRecordsEveryStepInOrderWithRequestMetadata(
        TicketStatus origin, TicketStatus destination, int previousSequence, int expectedSteps)
    {
        var ticket = Restore(origin, previousSequence);
        TicketStatus[] route = [TicketStatus.Open, TicketStatus.InProgress, TicketStatus.Resolved, TicketStatus.Closed];
        int start = Array.IndexOf(route, origin);

        var transitions = ticket.ChangeStatus(destination, Creator, ChangedAt);

        Assert.Equal(expectedSteps, transitions.Count);
        Assert.Equal(destination, ticket.Status);
        Assert.Equal(previousSequence + expectedSteps, ticket.LastStatusSequence);
        Assert.Equal(ChangedAt.ToUniversalTime(), ticket.UpdatedAt);
        Assert.Equal(TimeSpan.Zero, ticket.UpdatedAt.Offset);
        for (var index = 0; index < transitions.Count; index++)
        {
            var transition = transitions[index];
            Assert.Equal(TicketId, transition.TicketId);
            Assert.Equal(previousSequence + index + 1, transition.Sequence);
            Assert.Equal(route[start + index], transition.FromStatus);
            Assert.Equal(route[start + index + 1], transition.ToStatus);
            Assert.Equal(ticket.UpdatedAt, transition.ChangedAt);
            Assert.Equal(TimeSpan.Zero, transition.ChangedAt.Offset);
            Assert.Equal(Creator, transition.ChangedBy);
        }
    }

    [Theory]
    [InlineData(TicketStatus.Open, 0)]
    [InlineData(TicketStatus.InProgress, 1)]
    [InlineData(TicketStatus.Resolved, 2)]
    [InlineData(TicketStatus.Closed, 3)]
    public void RepeatingCurrentStatusDoesNotWriteHistoryOrChangeTimestamp(TicketStatus status, int sequence)
    {
        var ticket = Restore(status, sequence);
        var before = ticket.UpdatedAt;

        var transitions = ticket.ChangeStatus(status, Creator, ChangedAt);

        Assert.Empty(transitions);
        Assert.Equal(status, ticket.Status);
        Assert.Equal(sequence, ticket.LastStatusSequence);
        Assert.Equal(before, ticket.UpdatedAt);
    }

    [Fact]
    public void ReopenedTicketContinuesItsSequenceAfterRestorationAndPreservesPreviousSteps()
    {
        var ticket = Restore(TicketStatus.Open, 0);
        var initial = ticket.ChangeStatus(TicketStatus.Resolved, Creator, ChangedAt);
        var restored = Ticket.Restore(ticket.Id, ticket.Title, ticket.Description, ticket.Priority, ticket.Status,
            ticket.CreatedAt, ticket.UpdatedAt, ticket.CreatedBy, ticket.LastStatusSequence);

        var reopenedAt = ChangedAt.AddMinutes(10);
        var reopened = Assert.Single(restored.ChangeStatus(TicketStatus.InProgress, Creator, reopenedAt));
        var closedAt = ChangedAt.AddMinutes(20);
        var finished = restored.ChangeStatus(TicketStatus.Closed, Creator, closedAt);
        var repeated = restored.ChangeStatus(TicketStatus.Closed, Creator, closedAt.AddMinutes(10));

        Assert.Equal(new TicketStatusTransition(TicketId, 2, TicketStatus.InProgress, TicketStatus.Resolved,
            ChangedAt.ToUniversalTime(), Creator), initial[1]);
        Assert.Equal(new TicketStatusTransition(TicketId, 3, TicketStatus.Resolved, TicketStatus.InProgress,
            reopenedAt.ToUniversalTime(), Creator), reopened);
        Assert.Equal(2, finished.Count);
        Assert.Equal(new TicketStatusTransition(TicketId, 4, TicketStatus.InProgress, TicketStatus.Resolved,
            closedAt.ToUniversalTime(), Creator), finished[0]);
        Assert.Equal(new TicketStatusTransition(TicketId, 5, TicketStatus.Resolved, TicketStatus.Closed,
            closedAt.ToUniversalTime(), Creator), finished[1]);
        Assert.Empty(repeated);
        Assert.Equal(TicketStatus.Closed, restored.Status);
        Assert.Equal(5, restored.LastStatusSequence);
        Assert.Equal(closedAt.ToUniversalTime(), restored.UpdatedAt);
    }

    [Fact]
    public void SequencesAreScopedToTheTicket()
    {
        var first = Restore(TicketStatus.Open, 0);
        var second = Restore(TicketStatus.Open, 0, TicketId + 1);

        var firstSteps = first.ChangeStatus(TicketStatus.Closed, Creator, ChangedAt);
        var secondStep = Assert.Single(second.ChangeStatus(TicketStatus.InProgress, Creator, ChangedAt));

        Assert.Equal(3, firstSteps[^1].Sequence);
        Assert.Equal(1, secondStep.Sequence);
        Assert.Equal(second.Id, secondStep.TicketId);
    }

    [Theory]
    [InlineData(TicketStatus.InProgress, TicketStatus.Open, 1)]
    [InlineData(TicketStatus.Resolved, TicketStatus.Open, 2)]
    [InlineData(TicketStatus.Closed, TicketStatus.Open, 3)]
    [InlineData(TicketStatus.Closed, TicketStatus.InProgress, 3)]
    [InlineData(TicketStatus.Closed, TicketStatus.Resolved, 3)]
    public void RejectedTransitionLeavesTicketUnchanged(
        TicketStatus status, TicketStatus destination, int sequence)
    {
        var ticket = Restore(status, sequence);
        var before = ticket.UpdatedAt;

        var error = Assert.Throws<InvalidTicketStatusTransitionException>(() =>
            ticket.ChangeStatus(destination, Creator, ChangedAt));

        Assert.Equal(status, error.FromStatus);
        Assert.Equal(destination, error.ToStatus);
        Assert.Equal(status, ticket.Status);
        Assert.Equal(sequence, ticket.LastStatusSequence);
        Assert.Equal(before, ticket.UpdatedAt);
    }

    [Fact]
    public void UnrecognizedDestinationDoesNotChangeTicket()
    {
        var ticket = Restore(TicketStatus.Open, 0);
        var before = ticket.UpdatedAt;

        Assert.Throws<ArgumentOutOfRangeException>("destination", () =>
            ticket.ChangeStatus((TicketStatus)999, Creator, ChangedAt));

        Assert.Equal(TicketStatus.Open, ticket.Status);
        Assert.Equal(0, ticket.LastStatusSequence);
        Assert.Equal(before, ticket.UpdatedAt);
    }

    private static Ticket Restore(TicketStatus status, int sequence, int id = TicketId) =>
        Ticket.Restore(id, "Printer offline", "The printer is not responding.", TicketPriority.High, status,
            CreatedAt, sequence == 0 ? CreatedAt : CreatedAt.AddMinutes(5), Creator, sequence);
}
