using Pali.Core;
using Xunit;

namespace Pali.Tests;

public sealed class ConversationViewportTests
{
    [Fact] public void LongAnswerStartsAtItsBeginningRatherThanItsLastParagraph()
    {
        // 1,200 pixels of prior chat, followed by an answer taller than the viewport.
        var offset = ConversationViewport.OffsetForTurn(true, 1200, 3200, 600);
        Assert.Equal(1200, offset);
        Assert.InRange(1200 + 40 - offset, 0, 600); // First text line is visible.
        Assert.True(offset + 600 < 3200); // The end is intentionally below the viewport.
    }
    [Fact] public void ShortAnswerRemainsCompletelyReadableAtTheBottom()
    {
        var offset = ConversationViewport.OffsetForTurn(true, 1200, 1400, 600);
        Assert.InRange(1200 - offset, 0, 600);
        Assert.InRange(1400 - offset, 0, 600);
    }
    [Fact] public void FirstAnswerBeginsAtTheTop()
        => Assert.Equal(0, ConversationViewport.OffsetForTurn(true, 0, 2000, 600));
    [Fact] public void SentQuestionStaysVisibleAtTheEndWhileWaiting()
        => Assert.Equal(2600, ConversationViewport.OffsetForTurn(false, 1200, 3200, 600));
    [Fact] public void ConversationShorterThanTheViewportDoesNotScroll()
        => Assert.Equal(0, ConversationViewport.OffsetForTurn(true, 100, 400, 600));
}
