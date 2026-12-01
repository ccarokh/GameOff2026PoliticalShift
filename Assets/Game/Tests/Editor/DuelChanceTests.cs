using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using PoliticalShift.Duels;
using UnityEditor;

/// <summary>
/// How likely each duel runs (#3684): 1 for the usual ones, which keep their order exactly;
/// Zlaude against ChatGBT 10 % per round of the order - when its turn comes it may be skipped.
/// </summary>
public class DuelChanceTests
{
    private static Func<float> Random(int seed)
    {
        var random = new System.Random(seed);
        return () => (float)random.NextDouble();
    }

    [Test]
    public void AllAtOne_TheOrderIsExactlyAsBefore()
    {
        var plain = new DuelRotation();
        var chanced = new DuelRotation();
        Func<float> a = Random(7), b = Random(7);
        plain.Begin(8, a, 0);
        chanced.Begin(8, b, 0, _ => 1f);
        for (int day = 0; day < 200; day++)
        {
            Assert.AreEqual(plain.Duel, chanced.Duel, $"day {day}");
            Assert.AreEqual(plain.Target, chanced.Target, $"day {day}");
            plain.Advance(8, a);
            chanced.Advance(8, b, _ => 1f);
        }
    }

    [Test]
    public void ARareDuel_RunsInAboutOneRoundInTen_TheOthersInEvery()
    {
        const int count = 8, rare = 7, days = 20000;
        var rotation = new DuelRotation();
        Func<float> random = Random(3684);
        Func<int, float> chance = i => i == rare ? 0.1f : 1f;
        rotation.Begin(count, random, 0, chance);
        var runs = new int[count];
        int previous = -1;
        for (int day = 0; day < days; day++)
        {
            runs[rotation.Duel]++;
            Assert.AreNotEqual(previous, rotation.Duel, $"day {day}: never the same twice in a row");
            previous = rotation.Duel;
            rotation.Advance(count, random, chance);
        }

        float rounds = (float)runs.Where((r, i) => i != rare).Average();
        Assert.That(runs[rare] / rounds, Is.InRange(0.07f, 0.13f), $"the rare one in {runs[rare]} of {rounds:0} rounds");
        Assert.That(runs.Where((r, i) => i != rare).Max() - runs.Where((r, i) => i != rare).Min(), Is.LessThan(rounds * 0.02f + 2), "the others run every round");
    }

    [Test]
    public void ADuelAtZero_NeverRuns_TheOpeningOneAlways()
    {
        var rotation = new DuelRotation();
        Func<float> random = Random(1);
        rotation.Begin(5, random, 2, i => i == 2 ? 0f : 1f);
        Assert.AreEqual(2, rotation.Duel, "the campaign's opening duel runs whatever its chance");
        for (int day = 0; day < 500; day++)
        {
            rotation.Advance(5, random, i => i == 3 ? 0f : 1f);
            Assert.AreNotEqual(3, rotation.Duel, $"day {day}");
        }
    }

    [Test]
    public void TheSettings_ZlaudeAgainstChatGBT_OneInTen_TheRestAlways()
    {
        var settings = AssetDatabase.LoadAssetAtPath<GameSettings>("Assets/Config/Game/GameSettings.asset");
        Assert.IsNotNull(settings);
        foreach (Duel duel in settings.Duels)
            Assert.AreEqual(duel.Id == "zlaude-chatgbt" ? 0.1f : 1f, duel.Chance, 1e-6f, duel.Id);
        Assert.IsTrue(settings.Duels.Any(d => d.Id == "zlaude-chatgbt"));
    }
}
