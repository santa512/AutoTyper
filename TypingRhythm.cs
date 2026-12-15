namespace AutoTyper;

// A run shares a tempo for short stretches, with smaller variations on individual keys.
internal sealed class TypingRhythm(Random random)
{
    private int _remaining;
    private double _tempo;

    internal int BeforeCharacter(string text, int index, double pace, double rhythm)
    {
        const double baseline = 90;
        if (rhythm == 0) return (int)Math.Round(baseline / pace);
        char current = text[index];
        char previous = index == 0 ? '\0' : text[index - 1];
        if (_remaining == 0 || previous == '\n')
        {
            _remaining = random.Next(4, 15);
            _tempo = random.NextDouble() * 1.35 - 0.55;
        }
        _remaining--;
        double key = baseline * (1 + rhythm * (_tempo + (random.NextDouble() - 0.5) * 0.52));
        if (char.IsUpper(current) || char.IsDigit(current)) key += rhythm * random.Next(24, 100);

        // Pause once after a run of blank lines. Don't stall mid-decimal or mid-URL.
        int pause = 0;
        if (previous == '\n' && current != '\n')
        {
            bool paragraph = index >= 2 && text[index - 2] == '\n';
            pause = paragraph || random.NextDouble() < 0.28
                ? random.Next(1900, 4301) : random.Next(380, 1051);
        }
        else if (current is not ('\n' or '\t'))
        {
            if (char.IsWhiteSpace(current))
            {
                if (previous is '.' or '!' or '?' or '…') pause = random.Next(310, 1051);
                else if (previous is ',' or ';' or ':') pause = random.Next(100, 391);
            }
            else if (previous is '。' or '！' or '？') pause = random.Next(310, 1051);
            else if (previous == ' ')
                pause = random.NextDouble() < 0.09 ? random.Next(380, 1201) : random.Next(20, 111);
        }
        // Thinking time changes less with typing speed than physical keystrokes do.
        return Math.Clamp((int)Math.Round(key / pace + pause * Math.Sqrt(rhythm / pace)), 18, 6500);
    }

    internal bool ShouldMistype(string text, int index, double chance)
    {
        if (chance <= 0 || !char.IsAsciiLetter(text[index])) return false;
        // Shift half of the penultimate letter's odds to the final letter.
        // Single-letter words keep the configured chance.
        bool last = index + 1 == text.Length || !char.IsAsciiLetter(text[index + 1]);
        if (last && index > 0 && char.IsAsciiLetter(text[index - 1])) chance *= 1.5;
        else if (!last && (index + 2 == text.Length || !char.IsAsciiLetter(text[index + 2]))) chance *= 0.5;
        return random.NextDouble() < chance;
    }

    internal int CorrectionDueAt(string text, int typoIndex)
    {
        // Usually catch the last keystroke. Never backspace across a word or field boundary.
        int end = typoIndex + 1;
        int extra = random.Next(100) switch { < 75 => 0, < 95 => 1, _ => 2 };
        while (extra-- > 0 && end < text.Length && char.IsAsciiLetter(text[end])) end++;
        return end;
    }

    internal int NoticeTypo(double rhythm, ReadOnlySpan<char> remaining)
    {
        // A last correction shouldn't leave the progress bar sitting at 100%.
        foreach (char c in remaining)
            if (!char.IsWhiteSpace(c) && !char.IsPunctuation(c))
                return Variation(2100, random.NextDouble() < 0.20 ? random.Next(3500, 5101) : random.Next(1450, 3201), rhythm);
        return Variation(950, random.Next(650, 1451), rhythm);
    }

    internal int CorrectionKey(double pace, double rhythm) =>
        (int)Math.Round(Variation(130, random.Next(75, 221), rhythm) / pace);

    internal int BeforeReplacement(double rhythm) => Variation(410, random.Next(230, 831), rhythm);

    private static int Variation(int steady, int sample, double rhythm) =>
        (int)Math.Round(steady + (sample - steady) * Math.Sqrt(rhythm));
}
