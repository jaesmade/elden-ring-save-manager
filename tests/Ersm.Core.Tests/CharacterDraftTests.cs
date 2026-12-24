namespace Ersm.Core.Tests;

public class CharacterDraftTests
{
    [Fact]
    public void BaseClassesHaveConsistentLevels()
    {
        Assert.Equal(10, StartingClass.BaseClasses.Select(c => c.Name).Distinct().Count());
        Assert.Equal(12, StartingClass.All.Select(c => c.Name).Distinct().Count());
        foreach (var c in StartingClass.All)
        {
            Assert.Equal(79 + c.Level, c.Vigor + c.Mind + c.Endurance + c.Strength +
                c.Dexterity + c.Intelligence + c.Faith + c.Arcane);
            Assert.NotEmpty(c.Gear);
        }
    }

    [Fact]
    public void CountsUtf16UnitsAndRejectsBrokenNames()
    {
        string limit = new string('界', 14) + "🌙";
        Assert.Null(CharacterDraft.NameError(limit));
        foreach (var name in new[] { limit + "a", limit[..15], "", "  ", "A\0B", "A\nB" })
            Assert.NotNull(CharacterDraft.NameError(name));
    }

    [Fact]
    public void SummaryIncludesSelectedOptions()
    {
        var draft = new CharacterDraft(10, "星", StartingClass.BaseClasses.Single(c => c.Name == "Wretch"),
            "Type B", "Loner", "Golden Seed") { Age = "Mature" };
        Assert.Contains("Slot 10 · 星 · Wretch · Level 1", draft.Summary);
        Assert.Contains("Type B · Loner · Mature · Keepsake: Golden Seed", draft.Summary);
        Assert.Contains("Club", draft.Summary);
    }
}
