using System.Text.RegularExpressions;
using GutenStructure.Localisation;
using Meitou.Data.Gameplay.Ai;

namespace CloseRanks.Tests;

/// <summary>
/// The call-out lines (docs/close-ranks.md "Call-outs"): 340 in all, each naming its member once or more, in the project's dialogue style.
/// </summary>
public class BarksTests
{
    /// <summary>
    /// Every line of every list.
    /// </summary>
    static IEnumerable<string> All() =>
        Enum.GetValues<BarkKind>().SelectMany(k => Barks.Lines(k, hive: false).Concat(Barks.Lines(k, hive: true)));

    /// <summary>
    /// A line spoken in the first person.
    /// </summary>
    static bool FirstPerson(string line) => Regex.IsMatch(line, @"\b(I|I'm|I'll|I've|I'd|me|my|mine)\b");

    [Fact]
    public void There_are_340_lines_and_none_twice()
    {
        var all = All().ToList();

        Assert.Equal(340, all.Count);
        Assert.Equal(all.Count, all.Distinct().Count());
    }

    [Fact]
    public void Every_kind_has_lines_for_hivers_and_everyone_else()
    {
        foreach (var kind in Enum.GetValues<BarkKind>())
        {
            Assert.NotEmpty(Barks.Lines(kind, hive: false));
            Assert.NotEmpty(Barks.Lines(kind, hive: true));
        }
    }

    [Fact]
    public void Every_line_names_its_member_and_has_no_dashes_or_semicolons()
    {
        foreach (string line in All())
        {
            Assert.Contains(Barks.NameToken, line);
            Assert.DoesNotMatch(@"[;–—]|-", line);
        }
    }

    [Fact]
    public void Hivers_never_say_I_and_mostly_speak_of_themselves_as_this_one()
    {
        var hive = Enum.GetValues<BarkKind>().SelectMany(k => Barks.Lines(k, hive: true)).ToList();
        int thisOne = hive.Count(l => l.Contains("this one", StringComparison.OrdinalIgnoreCase));

        Assert.All(hive, l => Assert.False(FirstPerson(l), l));
        Assert.True(thisOne * 10 >= hive.Count * 9, $"{thisOne} of {hive.Count}");
    }

    [Fact]
    public void About_a_fifth_of_the_other_lines_are_I_or_me()
    {
        var common = Enum.GetValues<BarkKind>().SelectMany(k => Barks.Lines(k, hive: false)).ToList();
        double share = common.Count(FirstPerson) / (double)common.Count;

        Assert.InRange(share, 0.17, 0.25);
    }

    [Fact]
    public void A_line_names_the_member_and_the_same_seed_picks_the_same_line()
    {
        string line = Barks.Line(BarkKind.Stop, hive: false, 42, "Ruka");

        Assert.Contains("Ruka", line);
        Assert.DoesNotContain(Barks.NameToken, line);
        Assert.Equal(line, Barks.Line(BarkKind.Stop, hive: false, 42, "Ruka"));
    }

    [Fact]
    public void Every_line_is_translated_into_every_Kenshi_language_and_keeps_its_member()
    {
        foreach (string code in ModText.Languages)
        {
            var catalogue = ModText.Catalogue(code);
            foreach (string line in All())
            {
                Assert.True(catalogue.TryGetValue(line, out string? translated), $"{code}: {line}");
                Assert.Contains(Barks.NameToken, translated);
                Assert.DoesNotMatch(@"[;；—]", translated);
            }
        }
    }

    [Theory]
    [InlineData(TaskType.JobMedic, BarkKind.Bandage)]
    [InlineData(TaskType.FirstAidOrder, BarkKind.Bandage)]
    [InlineData(TaskType.SplintJob, BarkKind.Splint)]
    [InlineData(TaskType.SplintOrder, BarkKind.Splint)]
    [InlineData(TaskType.FindAndRescueIfTheresBeds, BarkKind.Rescue)]
    public void Care_tasks_call_out_their_kind(TaskType row, BarkKind kind) => Assert.Equal(kind, Barks.OfCare(row));

    [Fact]
    public void There_are_40_pace_lines() =>
        Assert.Equal(40, Barks.Lines(BarkKind.Pace, hive: false).Count + Barks.Lines(BarkKind.Pace, hive: true).Count);

    [Fact]
    public void Other_tasks_call_out_nothing() => Assert.Null(Barks.OfCare(TaskType.Bodyguard));

    [Theory]
    [InlineData("Hive Soldier Drone", true)]
    [InlineData("Southern Hive Worker Drone", true)]
    [InlineData("Greenlander", false)]
    [InlineData(null, false)]
    public void Hive_races_speak_as_hivers(string? race, bool hive) => Assert.Equal(hive, Barks.Hiver(race));
}
