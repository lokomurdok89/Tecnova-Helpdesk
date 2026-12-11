using Helpdesk.Domain.Tickets;
using Xunit;

namespace Helpdesk.Domain.Tests.Tickets;

public sealed class CommentTextTests
{
    [Theory]
    [InlineData(2)]
    [InlineData(1000)]
    public void AcceptsInclusiveLimitsAndPreservesText(int length)
    {
        var text = " " + new string('á', length - 1);
        Assert.True(CommentText.IsValid(text));
        Assert.Equal(text, new CommentText(text).Value);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" \t")]
    [InlineData("x")]
    public void RejectsMissingBlankOrTooShortText(string? text)
    {
        Assert.False(CommentText.IsValid(text));
        Assert.Throws<ArgumentException>(() => new CommentText(text!));
    }

    [Fact]
    public void RejectsTextAboveMaximum() =>
        Assert.Throws<ArgumentException>(() => new CommentText(new string('x', 1001)));
}
