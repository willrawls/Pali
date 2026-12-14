namespace Pali.Core;

public static class ConversationViewport
{
    public static double TrailingSpace(double viewportHeight, double lastTurnHeight)
        => Math.Max(0, viewportHeight - lastTurnHeight);

    public static double OffsetForTop(double turnTop, double extentHeight, double viewportHeight)
        => Math.Clamp(turnTop, 0, Math.Max(0, extentHeight - viewportHeight));

    public static int? FindPrompt(IReadOnlyList<Turn> turns, int currentTurn, int direction)
    {
        if (direction is not (-1 or 1)) throw new ArgumentOutOfRangeException(nameof(direction));
        for (var i = Math.Clamp(currentTurn, -1, turns.Count) + direction; i >= 0 && i < turns.Count; i += direction)
            if (turns[i].Role == "user") return i;
        return null;
    }
}
