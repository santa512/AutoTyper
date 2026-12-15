using AutoTyper;

var rhythm = new TypingRhythm(new Random(37));
int[] Samples(Func<int> sample) => Enumerable.Range(0, 1000).Select(_ => sample()).ToArray();
int BeforeLast(string text, double pace = 1, double variation = .5) =>
    rhythm.BeforeCharacter(text, text.Length - 1, pace, variation);

var letters = Samples(() => BeforeLast("word"));
var lines = Samples(() => BeforeLast("line\na"));
var paragraphs = Samples(() => BeforeLast("end\n\na"));
var sentences = Samples(() => BeforeLast("end. "));
Require(letters.Min() < 70 && letters.Max() > 115, "Default rhythm varies within words");
Require(lines.Count(ms => ms > 1300) is > 100 and < 450, "Long pauses occur only sometimes after a line");
Require(paragraphs.Min() > 1300 && BeforeLast("end\n\n") < 200, "Paragraph pauses occur once after blank lines");
Require(sentences.Average() > letters.Average() * 3 && BeforeLast("1.5") < 200, "Sentence breaks pause, decimals do not");
Require(BeforeLast("line\na", 1, 0) == BeforeLast("word", 1, 0), "Zero rhythm is steady across breaks");
Require(Samples(() => BeforeLast("abcd", 2)).Average() < letters.Average() * .6, "Pace still controls typing speed");
var corrections = Samples(() => rhythm.CorrectionDueAt("abcdefghi", 0));
Require(corrections.Count(i => i == 1) is > 700 and < 800 && corrections.All(i => i is >= 1 and <= 3),
    "Most fixes replace only the last key and none backspace through more than three letters");
Require(rhythm.CorrectionDueAt("final", 4) == 5, "The final typo is corrected before completion");
int[] typos = new int[4];
for (int run = 0; run < 100_000; run++)
    for (int i = 0; i < typos.Length; i++)
        if (rhythm.ShouldMistype("word ", i, .10)) typos[i]++;
Require(typos[3] > 1.4 * typos[0] && typos.Sum() is > 39000 and < 41000,
    "Word endings receive more mistakes without inflating the overall rate");
Require(!rhythm.ShouldMistype("word", 3, 0) && !rhythm.ShouldMistype("!", 0, 1),
    "Zero mistakes and punctuation stay untouched");
Console.WriteLine($"Single-key fixes: {corrections.Count(i => i == 1)}/1000. Mistakes by letter in 'word': {string.Join(", ", typos)}");
foreach (string sample in new[] { "a", "ab\nnext", "ab\tfield", "ab emoji", "ab😀", "ab.cd", "abé" })
    Require(Samples(() => rhythm.CorrectionDueAt(sample, 0)).All(i => i >= 1 && i <= Math.Min(2, sample.Length)),
        "Corrections stay within the word and never cross a field or a line");
var notice = Samples(() => rhythm.NoticeTypo(.5, " next"));
Require(notice.Average() > 2100 && notice.Max() > 3500, "Corrections include visible hesitation");
foreach (string tail in new[] { "", ".", "!?\n", "…  " })
{
    var last = Samples(() => rhythm.NoticeTypo(1, tail));
    Require(last.Min() >= 650 && last.Max() <= 1450 && last.Average() < notice.Average() * .6,
        "The final correction is quicker, including before trailing punctuation and whitespace");
}
Require(rhythm.NoticeTypo(0, " — 2") == 2100 && rhythm.NoticeTypo(0, "") == 950,
    "Steady typing distinguishes a final correction from one before more content");
Console.WriteLine($"Default timing in ms: keys {letters.Min()}–{letters.Max()}, line breaks {lines.Min()}–{lines.Max()}, typo recognition {notice.Min()}–{notice.Max()}");
Console.WriteLine("Typing rhythm checks passed.");

static void Require(bool condition, string message)
{
    if (!condition) throw new Exception(message);
}
