namespace Pali.Core;

/// <summary>Keeps the beginning of an answer readable instead of jumping to its end.</summary>
public static class ConversationViewport
{
    public static double OffsetForTurn(bool assistant, double turnTop, double extentHeight, double viewportHeight)
    {
        var maximum = Math.Max(0, extentHeight - viewportHeight);
        return assistant ? Math.Clamp(turnTop, 0, maximum) : maximum;
    }
}
