using System.Text;

/**
 * Writes a vote count the way it is chalked on the results board: a tally in blocks
 * of five ("||||| ||||| |||" for 13). From a threshold on the tally would run off the
 * board, so the number is written instead.
 */
public static class VoteTally
{
    public const int BlockSize = 5;

    public const char Stroke = '|';

    /// <summary>
    /// The tally for count, or the plain number once count reaches numberThreshold
    /// (0 or less: always a tally). No votes are written as "0".
    /// </summary>
    public static string Format(int count, int numberThreshold)
    {
        if (count <= 0)
        {
            return "0";
        }

        if (numberThreshold > 0 && count >= numberThreshold)
        {
            return count.ToString();
        }

        var text = new StringBuilder(count + count / BlockSize);
        for (int stroke = 0; stroke < count; stroke++)
        {
            if (stroke > 0 && stroke % BlockSize == 0)
            {
                text.Append(' ');
            }

            text.Append(Stroke);
        }

        return text.ToString();
    }
}
