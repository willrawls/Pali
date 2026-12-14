using Pali.Core;
using Xunit;
namespace Pali.Tests;

public sealed class ConversationViewportTests
{
    private static readonly Turn[] Chat = [new("user", "First prompt"), new("assistant", "First reply"), new("user", "Second prompt"), new("assistant", "Second reply"), new("user", "Last prompt"), new("assistant", "Last reply")];
    [Fact] public void LongReplyStartsAtItsBeginning()
        => Assert.Equal(1200, ConversationViewport.OffsetForTop(1200, 3200, 600));
    [Fact] public void ShortReplyCanAlsoAppearAtTheTop()
    {
        var trailing = ConversationViewport.TrailingSpace(600, 200);
        Assert.Equal(1200, ConversationViewport.OffsetForTop(1200, 1400 + trailing, 600));
    }
    [Fact] public void WaitingAndCompletedReplyUseTheSameTopPosition()
    {
        var waiting = ConversationViewport.OffsetForTop(1200, 1260 + ConversationViewport.TrailingSpace(600, 60), 600);
        var completed = ConversationViewport.OffsetForTop(1200, 4200, 600);
        Assert.Equal(1200, waiting); Assert.Equal(waiting, completed);
    }
    [Fact] public void LongReplyNeedsNoExtraBlankPage()
        => Assert.Equal(0, ConversationViewport.TrailingSpace(600, 2000));
    [Fact] public void EmptyConversationDoesNotScroll()
        => Assert.Equal(0, ConversationViewport.OffsetForTop(0, 400, 600));
    [Fact] public void UpFromLatestReplySelectsLatestPrompt()
        => Assert.Equal(4, ConversationViewport.FindPrompt(Chat, 5, -1));
    [Fact] public void RepeatedUpSkipsReplies()
    {
        Assert.Equal(2, ConversationViewport.FindPrompt(Chat, 4, -1));
        Assert.Equal(0, ConversationViewport.FindPrompt(Chat, 2, -1));
        Assert.Null(ConversationViewport.FindPrompt(Chat, 0, -1));
    }
    [Fact] public void DownMovesToTheNextPromptAndStopsAtTheLast()
    {
        Assert.Equal(2, ConversationViewport.FindPrompt(Chat, 0, 1));
        Assert.Equal(4, ConversationViewport.FindPrompt(Chat, 2, 1));
        Assert.Null(ConversationViewport.FindPrompt(Chat, 4, 1));
        Assert.Null(ConversationViewport.FindPrompt(Chat, 5, 1));
    }
    [Fact] public void UpWorksWhileTheNewReplyIsPending()
        => Assert.Equal(4, ConversationViewport.FindPrompt(Chat[..5], 5, -1));
    [Fact] public void EmptyHistoryHasNoPromptTargets()
    {
        Assert.Null(ConversationViewport.FindPrompt([], 0, -1));
        Assert.Null(ConversationViewport.FindPrompt([], -1, 1));
    }
}
