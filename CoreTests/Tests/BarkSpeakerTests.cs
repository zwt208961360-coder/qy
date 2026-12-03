using System.Collections.Generic;
using Xunit;

namespace Qingyun.Core.Tests
{
    /// <summary>别的章节不应冒出不在场的林霜(第二章台词兜底)。</summary>
    public class BarkSpeakerTests
    {
        sealed class BEv : SimEvents { public readonly List<string> Who = new List<string>(); public override void Bark(string who, string text) => Who.Add(who); }

        static StoryLines Ch2()
        {
            var s = new StoryLines();
            s.Barks["hurt"] = new List<DialogueLine> { new DialogueLine("林霜", "稳住！") };
            s.Barks["win_minion"] = new List<DialogueLine> { new DialogueLine("林霜", "好！") };
            return s;
        }

        [Fact] public void Absent_speaker_never_barks()
        {
            var (sim, p, _) = H.World(3); var ev = new BEv(); sim.Events = ev; sim.Story2 = Ch2();
            sim.Mode = GameMode.Fight;
            Assert.False(sim.BarkKey("hurt", true)); Assert.False(sim.BarkKey("win_minion", true));
            Assert.DoesNotContain("林霜", ev.Who);
        }

        [Fact] public void Present_speaker_still_barks()
        {
            var (sim, p, _) = H.World(3); var ev = new BEv(); sim.Events = ev; sim.Story2 = Ch2();
            sim.Mode = GameMode.Fight;
            sim.CreateActor(new ActorSpec { Kind = "lin", Name = "林霜", Team = Team.Player, Realm = 2, HbR = .5f, X = 0, Z = 5 });
            Assert.True(sim.BarkKey("hurt", true)); Assert.Contains("林霜", ev.Who);
        }
    }
}
